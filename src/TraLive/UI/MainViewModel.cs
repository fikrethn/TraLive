using System.ComponentModel;
using System.Text.Json;
using System.Windows.Input;
using TraLive.Infrastructure;

namespace TraLive.UI;

public sealed class ActionCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => execute();
    public event EventHandler? CanExecuteChanged { add => CommandManager.RequerySuggested += value; remove => CommandManager.RequerySuggested -= value; }
}
public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ISettingsService _store;
    private readonly IHistoryService _history;
    private readonly LocalTranslationService _translator;
    private readonly TranslationPipeline _pipeline;
    private readonly IOverlayService _overlay;
    private readonly IAppLog _log;
    private CancellationTokenSource? _cancellation, _operationCancellation, _sizeCancellation;
    private Task? _run, _operation;
    private Task _historyWrites = Task.CompletedTask;
    private bool _running, _busy;
    private string _status = "Ready", _original = "", _translated = "", _downloadLabel = "", _sizeLabel = "";
    private double _downloadPercent;
    public Localization L { get; }
    public AppSettings Settings { get; }
    public IOcrService Ocr { get; }
    public TranslationCache Cache { get; }
    public LanguageModelStore Models { get; }
    public bool IsRunning => _running;
    public bool IsBusy => _busy;
    public bool CanConfigure => !_running && !_busy;
    public string Status => L[_status];
    public string Original => _original;
    public string Translated => _translated.Length == 0 ? L["EmptyTranslation"] : _translated;
    public string RegionLabel => Settings.Region?.ToString() ?? L["NoRegion"];
    public string DownloadLabel => _downloadLabel;
    public double DownloadPercent => _downloadPercent;
    public string DownloadSize => PairReady ? "" : _sizeLabel;
    public string SourceLanguage { get => Settings.SourceLanguage; set { if (value is null || value == Settings.SourceLanguage) return; Settings.SourceLanguage = value; PairChanged(); } }
    public string TargetLanguage { get => Settings.TargetLanguage; set { if (value is null || value == Settings.TargetLanguage) return; Settings.TargetLanguage = value; PairChanged(); } }
    public bool PairReady => Models.Ready(SourceLanguage, TargetLanguage);
    public bool OcrReady => ResolveOcrLanguage() is not null;
    public string OcrLabel => L[OcrReady ? "OcrReady" : "OcrUnavailable"];
    public IReadOnlyList<LanguageChoice> TranslationLanguages => Models.Catalog.Languages;
    public string PairLabel => SourceLanguage.ToUpperInvariant() + " → " + TargetLanguage.ToUpperInvariant();
    public string PairStatus => L[SourceLanguage == TargetLanguage ? "SameLanguage" : PairReady ? "ModelsReady" : Models.Catalog.Route(SourceLanguage, TargetLanguage).Count == 0 ? "NoRoute" : "ModelsMissing"];
    public string RouteLabel => string.Join("  +  ", Models.Catalog.Route(SourceLanguage, TargetLanguage).Select(m => m.Name));
    public bool UsesPivot => Models.Catalog.Route(SourceLanguage, TargetLanguage).Count == 2;
    public IReadOnlyList<InstalledLanguage> InstalledModels => Models.ListInstalled();
    public string StorageLabel => FormatBytes(InstalledModels.Sum(m => m.Bytes));
    public static string FormatBytes(long bytes) => bytes >= 1_000_000_000 ? $"{bytes / 1_000_000_000d:0.00} GB" : $"{bytes / 1_000_000d:0.#} MB";
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? RebuildRequested;
    public event Action? SettingsApplied;
    public event Action<bool>? SelectingRegion;
    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand SelectCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand CancelCommand { get; }
    public MainViewModel(AppSettings settings, Localization localization, ISettingsService store, IHistoryService history,
        IOcrService ocr, LocalTranslationService translator, LanguageModelStore models, TranslationCache cache, TranslationPipeline pipeline, IOverlayService overlay, IAppLog log)
    {
        Settings = settings; L = localization; _store = store; _history = history; Ocr = ocr; Models = models;
        _translator = translator; Cache = cache; _pipeline = pipeline; _overlay = overlay; _log = log;
        StartCommand = new ActionCommand(() => _ = StartAsync(), () => CanConfigure);
        StopCommand = new ActionCommand(() => _ = StopAsync(), () => IsRunning);
        SelectCommand = new ActionCommand(() => _ = SelectAsync(), () => CanConfigure);
        DownloadCommand = new ActionCommand(() => _ = DownloadPairAsync(), () => CanConfigure && SourceLanguage != TargetLanguage && Models.Catalog.Route(SourceLanguage, TargetLanguage).Count > 0 && !PairReady);
        CancelCommand = new ActionCommand(() => _operationCancellation?.Cancel(), () => IsBusy);
    }
    public string? ResolveOcrLanguage()
    {
        var code = SourceLanguage == "zt" ? "zh-Hant" : SourceLanguage;
        return Ocr.Languages.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase) || l.Code.StartsWith(code + "-", StringComparison.OrdinalIgnoreCase))?.Code;
    }
    public void Refresh() { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); CommandManager.InvalidateRequerySuggested(); }
    public void SetStatus(string code) { _status = code; Refresh(); }
    private void Fail(string code, Exception ex) { _log.Write("Error", code, ex); SetStatus(code); }
    public void PairChanged() { _sizeLabel = ""; Refresh(); _ = EstimateSizeAsync(); }
    public async Task EstimateSizeAsync()
    {
        _sizeCancellation?.Cancel(); _sizeCancellation?.Dispose(); _sizeCancellation = new(TimeSpan.FromSeconds(15)); var token = _sizeCancellation.Token;
        var pending = Models.Catalog.Route(SourceLanguage, TargetLanguage).Where(m => Models.Installed(m.Id) is null).ToList();
        try
        {
            var sizes = await Task.WhenAll(pending.Select(m => Models.GetDownloadSizeAsync(m, token)));
            if (token.IsCancellationRequested) return;
            _sizeLabel = sizes.Length > 0 && sizes.All(s => s.HasValue) ? FormatBytes(sizes.Sum(s => s!.Value)) : ""; Refresh();
        }
        catch (Exception ex) when (ex is OperationCanceledException or System.Net.Http.HttpRequestException) { }
    }
    public async Task StartAsync()
    {
        if (!CanConfigure) return;
        if (!PairReady) { SetStatus(SourceLanguage == TargetLanguage ? "SameLanguage" : "ModelsMissing"); return; }
        if (Settings.Region is not { IsValid: true }) { SetStatus("InvalidRegion"); return; }
        var ocrCode = ResolveOcrLanguage();
        if (ocrCode is null) { SetStatus("OcrUnavailable"); return; }
        Settings.OcrLanguage = ocrCode;
        if (!Save(false)) return;
        var snapshot = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(Settings))!;
        _cancellation = new(); var token = _cancellation.Token; _running = true; SetStatus("Running");
        _run = Task.Run(() => _pipeline.RunAsync(snapshot, update => System.Windows.Application.Current.Dispatcher.Invoke(() => ApplyUpdate(update, snapshot)), token), token);
        try { await _run; }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Fail(ex is ServiceException known ? known.Code : "ProcessingFailed", ex); }
        finally { _overlay.Hide(); _translator.Reset(); _running = false; _cancellation.Dispose(); _cancellation = null; Refresh(); }
    }
    private void ApplyUpdate(PipelineUpdate update, AppSettings snapshot)
    {
        if (_cancellation?.IsCancellationRequested != false) return;
        _status = update.Stage;
        if (update.Stage == "Translated")
        {
            _original = update.Original; _translated = update.Translation; _overlay.Show(update.Translation, snapshot);
            if (snapshot.HistoryEnabled)
            {
                var entry = new HistoryEntry(DateTimeOffset.Now, update.Original, update.Translation, snapshot.TargetLanguage);
                _historyWrites = _historyWrites.ContinueWith(_ => { try { _history.Add(entry); } catch (Exception ex) { _log.Write("Warning", "HistoryWriteFailed", ex); } }, TaskScheduler.Default);
            }
        }
        else if (update.Stage == "NoText") _overlay.Hide();
        Refresh();
    }
    public async Task StopAsync()
    {
        _cancellation?.Cancel();
        if (_run is { } run) { try { await run; } catch (OperationCanceledException) { } catch (Exception ex) { _log.Write("Warning", "StopFailure", ex); } }
        await _historyWrites; _overlay.Hide(); SetStatus("Stopped");
    }
    public async Task ShutdownAsync()
    {
        _sizeCancellation?.Cancel(); _operationCancellation?.Cancel(); await StopAsync();
        if (_operation is { } operation) { try { await operation; } catch (OperationCanceledException) { } catch (Exception ex) { _log.Write("Warning", "OperationCancelled", ex); } }
        _translator.Reset();
    }
    public async Task SelectAsync()
    {
        if (!CanConfigure) return;
        _busy = true; Refresh(); SelectingRegion?.Invoke(true);
        var window = System.Windows.Application.Current.MainWindow; bool visible = window.IsVisible; window.Hide();
        try { var region = await RegionSelector.SelectAsync(L); if (region is not null) { Settings.Region = region; _store.Save(Settings); SetStatus("Ready"); } }
        catch (Exception ex) { Fail("ProcessingFailed", ex); }
        finally { if (visible) { window.Show(); window.Activate(); } _busy = false; SelectingRegion?.Invoke(false); Refresh(); }
    }
    public bool Save(bool rebuild = true)
    {
        try
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(Settings.TextColor ?? "", "^#[0-9a-fA-F]{6}$") || !System.Text.RegularExpressions.Regex.IsMatch(Settings.BackgroundColor ?? "", "^#[0-9a-fA-F]{6}$")) { SetStatus("ColorInvalid"); return false; }
            Settings.Validate(); Settings.Provider = "Local"; SettingsApplied?.Invoke(); _store.Save(Settings); L.Language = Settings.UiLanguage;
            if (!Settings.CacheEnabled) Cache.Clear();
            if (rebuild) { SetStatus("Saved"); RebuildRequested?.Invoke(); } return true;
        }
        catch (ServiceException ex) { Fail(ex.Code, ex); return false; }
        catch (Exception ex) { Fail("SaveFailed", ex); return false; }
    }
    private async Task RunOperationAsync(Func<CancellationToken, Task> action)
    {
        if (!CanConfigure) return;
        _busy = true; _operationCancellation = new(); var token = _operationCancellation.Token; Refresh();
        try { _operation = action(token); await _operation; }
        catch (OperationCanceledException) { SetStatus("Cancelled"); }
        catch (Exception ex) { Fail(ex is ServiceException known ? known.Code : "DownloadFailed", ex); }
        finally { _busy = false; _operation = null; _operationCancellation.Dispose(); _operationCancellation = null; _downloadLabel = ""; _downloadPercent = 0; Refresh(); }
    }
    public Task DownloadPairAsync() => RunOperationAsync(async token =>
    {
        var route = Models.Catalog.Route(SourceLanguage, TargetLanguage); _store.Save(Settings);
        foreach (var model in route) if (Models.Installed(model.Id) is null) await DownloadAsync(model, token);
        SetStatus("Downloaded");
    });
    private Task DownloadAsync(LanguageModel model, CancellationToken token)
    {
        _translator.Reset(); Cache.Clear();
        return Models.InstallAsync(model, new Progress<DownloadProgress>(p => { _downloadPercent = p.Percent; _downloadLabel = L[p.Stage] + " · " + p.Model + " · " + FormatBytes(p.Received) + (p.Total is { } size ? " / " + FormatBytes(size) : ""); Refresh(); }), token);
    }
    public Task ReinstallAsync(string id) => RunOperationAsync(async token =>
    {
        var model = Models.Catalog.Models.FirstOrDefault(m => m.Id == id) ?? throw new ServiceException("NoRoute");
        await DownloadAsync(model, token); SetStatus("Downloaded");
    });
    public Task DeleteAsync(string id) => RunOperationAsync(async token => { _translator.Reset(); Cache.Clear(); await Models.DeleteAsync(id, token); SetStatus("Deleted"); });
    public void Rename(string id, string name) { if (!CanConfigure) return; try { Models.Rename(id, name); SetStatus("Saved"); } catch (Exception ex) { Fail("NameInvalid", ex); } }
    public Task RefreshCatalogAsync() => RunOperationAsync(async token => { await Models.RefreshCatalogAsync(token); SetStatus("Ready"); });
    public void ClearHistory() { if (!CanConfigure) return; try { _history.Clear(); SetStatus("Saved"); } catch (Exception ex) { Fail("SaveFailed", ex); } }
    public IReadOnlyList<HistoryEntry> ReadHistory() => _history.Load();
    public Task TestAsync() => RunOperationAsync(async token =>
    {
        if (!PairReady) throw new ServiceException("ModelsMissing");
        // Test text is editable in the UI; never send data to a cloud provider.
        _original = TestText; SetStatus("Translating");
        _translated = await _translator.TranslateAsync(TestText, Settings, token); _translator.Reset(); SetStatus("Ready");
    });
    public string TestText { get; set; } = "Hello, welcome to TraLive.";
    public void ApplyGamePreset()
    {
        if (!CanConfigure) return;
        Settings.IntervalMs = 200; Settings.SubtitleSettleMs = 400; Settings.SubtitleHoldMs = 1200;
        Settings.ProcessingMode = ProcessingMode.Quality; Settings.ShowFloatingMenu = true;
        Settings.Position = OverlayPosition.SubtitleRelative; Settings.MaxWidth = 900;
        Settings.FontSize = 26; Settings.Padding = 16; Settings.CornerRadius = 8;
        Save();
    }
}
