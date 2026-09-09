using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TraLive.Infrastructure;

public sealed class LocalTranslationService(LanguageModelStore models) : ITranslationService, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1);
    private Process? _process;
    private string? _activeModel;
    public static string RuntimeRoot => Path.Combine(AppContext.BaseDirectory, "runtime");
    public static bool RuntimeAvailable => File.Exists(Path.Combine(RuntimeRoot, "python", "python.exe"));
    public async Task<string> TranslateAsync(string text, AppSettings settings, CancellationToken token)
    {
        var route = models.Catalog.Route(settings.SourceLanguage, settings.TargetLanguage);
        if (settings.SourceLanguage == settings.TargetLanguage) return text;
        if (route.Count == 0 || !models.Ready(settings.SourceLanguage, settings.TargetLanguage)) throw new ServiceException("ModelsMissing");
        await _gate.WaitAsync(token);
        try
        {
            foreach (var model in route)
            {
                token.ThrowIfCancellationRequested();
                EnsureWorker(model.Id);
                await _process!.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { text, quality = settings.ProcessingMode.ToString() }).AsMemory(), token);
                await _process.StandardInput.FlushAsync(token);
                var line = await _process.StandardOutput.ReadLineAsync(token);
                if (line is null) throw new ServiceException("ModelLoadFailed");
                using var result = JsonDocument.Parse(line);
                if (result.RootElement.TryGetProperty("error", out var error)) throw new ServiceException(error.GetString() == "ModelLoadFailed" ? "ModelLoadFailed" : "LocalTranslationFailed");
                text = result.RootElement.GetProperty("text").GetString() ?? "";
                if (string.IsNullOrWhiteSpace(text)) throw new ServiceException("LocalTranslationFailed");
            }
            return text;
        }
        catch { Reset(); throw; }
        finally { _gate.Release(); }
    }
    private void EnsureWorker(string id)
    {
        if (_activeModel == id && _process is { HasExited: false }) return;
        Reset();
        if (!RuntimeAvailable) throw new ServiceException("RuntimeMissing");
        var start = new ProcessStartInfo(Path.Combine(RuntimeRoot, "python", "python.exe"))
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8 };
        start.ArgumentList.Add("-I"); start.ArgumentList.Add("-u"); start.ArgumentList.Add(Path.Combine(RuntimeRoot, "translate.py")); start.ArgumentList.Add(models.DirectoryFor(id));
        _process = Process.Start(start) ?? throw new ServiceException("RuntimeMissing");
        _process.ErrorDataReceived += (_, _) => { }; _process.BeginErrorReadLine(); _activeModel = id;
    }
    public void Reset()
    {
        if (_process is { } process) { try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { } process.Dispose(); }
        _process = null; _activeModel = null;
    }
    public void Dispose() { Reset(); _gate.Dispose(); }
}
