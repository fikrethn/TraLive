namespace TraLive.Core;

public interface ICaptureFrame : IDisposable { string Fingerprint { get; } }
public interface IScreenCaptureService { ICaptureFrame Capture(CaptureRegion region); }
public interface IOcrService
{
    IReadOnlyList<LanguageChoice> Languages { get; }
    Task<OcrText> RecognizeAsync(ICaptureFrame frame, string language, ProcessingMode mode, CancellationToken token);
}
public interface ITranslationService { Task<string> TranslateAsync(string text, AppSettings settings, CancellationToken token); }
public interface ISettingsService { AppSettings Load(); void Save(AppSettings settings); }
public interface ISecretStore { string Read(string provider); void Write(string provider, string secret); }
public interface IHistoryService { IReadOnlyList<HistoryEntry> Load(); void Add(HistoryEntry entry); void Clear(); }
public interface IAppLog { void Write(string level, string eventName, Exception? exception = null); }
public interface IOverlayService { void Show(string text, AppSettings settings); void Hide(); }
