using System.Net.Http;
using System.Windows;
using TraLive.Infrastructure;
using TraLive.UI;

namespace TraLive;

public partial class App : System.Windows.Application
{
    private Mutex? _mutex;
    private HttpClient? _http;
    private LocalTranslationService? _translator;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--self-test")) { var result = await Diagnostics.RunAsync(e.Args.SkipWhile(a => a != "--model-archive").Skip(1).FirstOrDefault()); Shutdown(result); return; }
        _mutex = new Mutex(true, "Local\\TraLive.Desktop", out var created);
        if (!created) { Shutdown(); return; }
        var store = new SettingsStore(); var settings = store.Load();
        var log = new AppLog(() => settings);
        DispatcherUnhandledException += (_, args) => { log.Write("Error", "UnhandledUiError", args.Exception); args.Handled = true; if (MainWindow?.DataContext is MainViewModel vm) vm.SetStatus("ProcessingFailed"); };
        var localization = new UI.Localization { Language = settings.UiLanguage };
        var history = new HistoryStore();
        var ocr = new WindowsOcrService(); var cache = new TranslationCache();
        _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var models = new LanguageModelStore(_http);
        var translator = _translator = new LocalTranslationService(models);
        var overlay = new OverlayWindow();
        var pipeline = new TranslationPipeline(new ScreenCapture(), ocr, translator, cache, log);
        var model = new MainViewModel(settings, localization, store, history, ocr, translator, models, cache, pipeline, overlay, log);
        var window = new MainWindow(model); MainWindow = window; window.Show();
        log.Write("Information", "ApplicationStarted");
    }
    protected override void OnExit(ExitEventArgs e) { _translator?.Dispose(); _http?.Dispose(); _mutex?.Dispose(); base.OnExit(e); }
}
