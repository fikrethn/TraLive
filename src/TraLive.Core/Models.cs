namespace TraLive.Core;

public sealed record CaptureRegion(int X, int Y, int Width, int Height, string Monitor)
{
    public bool IsValid => Width >= 16 && Height >= 16 && Width <= 16384 && Height <= 16384 && (long)Width * Height <= 40_000_000;
    public override string ToString() => $"{Width} × {Height} px · ({X}, {Y})";
}
public sealed record LanguageChoice(string Code, string Name) { public override string ToString() => Name; }
public sealed record WordBox(string Text, double X, double Y, double Width, double Height);
public sealed record OcrText(string Text, double? Confidence, IReadOnlyList<WordBox> Boxes);
public sealed record HistoryEntry(DateTimeOffset Time, string Original, string Translation, string Target);
public enum ProcessingMode { Fast, Balanced, Quality }
public enum OverlayPosition { SubtitleRelative, Fixed }
public sealed class AppSettings
{
    public int Version { get; set; } = 2;
    public string UiLanguage { get; set; } = "en";
    public bool WelcomeCompleted { get; set; }
    public string SourceLanguage { get; set; } = "en";
    public bool ShowFloatingMenu { get; set; } = true;
    public int MenuX { get; set; } = 80;
    public int MenuY { get; set; } = 80;
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "tr";
    public string Provider { get; set; } = "Local";
    public string AzureRegion { get; set; } = "";
    public bool DeepLFree { get; set; } = true;
    public CaptureRegion? Region { get; set; }
    public int IntervalMs { get; set; } = 500;
    public int SubtitleSettleMs { get; set; } = 350;
    public int SubtitleHoldMs { get; set; } = 900;
    public ProcessingMode ProcessingMode { get; set; } = ProcessingMode.Balanced;
    public bool CacheEnabled { get; set; } = true;
    public int CacheCapacity { get; set; } = 500;
    public bool HistoryEnabled { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool LoggingEnabled { get; set; } = true;
    public string LogLevel { get; set; } = "Information";
    public string ToggleHotkey { get; set; } = "Ctrl+Shift+L";
    public string RegionHotkey { get; set; } = "Ctrl+Shift+R";
    public string FontFamily { get; set; } = "Segoe UI Variable";
    public double FontSize { get; set; } = 26;
    public double BackgroundOpacity { get; set; } = .86;
    public string TextColor { get; set; } = "#FFFFFF";
    public string BackgroundColor { get; set; } = "#111827";
    public double Padding { get; set; } = 20;
    public double CornerRadius { get; set; } = 16;
    public double MaxWidth { get; set; } = 820;
    public string Alignment { get; set; } = "Center";
    public OverlayPosition Position { get; set; }
    public int FixedX { get; set; } = 100;
    public int FixedY { get; set; } = 100;
    public bool SetupCompleted { get; set; }

    public void Validate()
    {
        IntervalMs = Math.Clamp(IntervalMs, 100, 5000);
        SubtitleSettleMs = Math.Clamp(SubtitleSettleMs, 0, 1500);
        SubtitleHoldMs = Math.Clamp(SubtitleHoldMs, 0, 5000);
        CacheCapacity = Math.Clamp(CacheCapacity, 10, 5000);
        FontSize = double.IsFinite(FontSize) ? Math.Clamp(FontSize, 12, 72) : 26;
        BackgroundOpacity = double.IsFinite(BackgroundOpacity) ? Math.Clamp(BackgroundOpacity, .1, 1) : .86;
        Padding = double.IsFinite(Padding) ? Math.Clamp(Padding, 0, 60) : 20;
        CornerRadius = double.IsFinite(CornerRadius) ? Math.Clamp(CornerRadius, 0, 40) : 16;
        MaxWidth = double.IsFinite(MaxWidth) ? Math.Clamp(MaxWidth, 200, 2000) : 820;
        if (Region is { IsValid: false }) Region = null;
        if (UiLanguage is not ("tr" or "en" or "de" or "fr" or "es" or "it" or "pt" or "ru" or "ar" or "ja")) UiLanguage = "en";
        if (Provider is not ("Local" or "Microsoft Translator" or "DeepL")) Provider = "Local";
        if (string.IsNullOrWhiteSpace(SourceLanguage)) SourceLanguage = "en";
        if (string.IsNullOrWhiteSpace(OcrLanguage)) OcrLanguage = "en-US";
        if (string.IsNullOrWhiteSpace(TargetLanguage)) TargetLanguage = "tr";
        if (!Enum.IsDefined(ProcessingMode)) ProcessingMode = ProcessingMode.Balanced;
        if (!Enum.IsDefined(Position)) Position = OverlayPosition.SubtitleRelative;
    }
}
public sealed class ServiceException(string code) : Exception(code) { public string Code { get; } = code; }
