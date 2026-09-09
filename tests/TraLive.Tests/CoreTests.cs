using TraLive.Core;
using Xunit;

namespace TraLive.Tests;

public sealed class TextNormalizationTests
{
    [Theory]
    [InlineData("You   need   to\nget out of here.", "You need to get out of here.")]
    [InlineData("Hello\nHello\nworld", "Hello world")]
    [InlineData("  \t\r\n", "")]
    [InlineData("... ! --", "")]
    [InlineData("I", "")]
    [InlineData("你", "你")]
    [InlineData("Go!", "Go!")]
    [InlineData("Hello\u200B world", "Hello world")]
    [InlineData("No no no!", "No no no!")]
    public void NormalizesWithoutDestroyingMeaning(string input, string expected) => Assert.Equal(expected, TextNormalizer.Normalize(input));
    [Fact] public void LimitsRequestLength() => Assert.Equal(5000, TextNormalizer.Normalize(new string('a', 6000)).Length);
}
public sealed class TextChangeDetectionTests
{
    [Fact] public void OnlyCommittedTextSuppressesRetry()
    { var d = new TextChangeDetector(); Assert.True(d.HasChanged("Hello")); Assert.True(d.HasChanged("Hello")); d.Commit("Hello"); Assert.False(d.HasChanged("Hello")); Assert.True(d.HasChanged("hello")); d.Reset(); Assert.True(d.HasChanged("Hello")); }
}
public sealed class TranslationCacheTests
{
    [Fact] public void EvictsLeastRecentlyUsed()
    { var c = new TranslationCache(); c.Set("a", "A", 2); c.Set("b", "B", 2); Assert.True(c.TryGet("a", out _)); c.Set("c", "C", 2); Assert.False(c.TryGet("b", out _)); Assert.True(c.TryGet("a", out var v)); Assert.Equal("A", v); Assert.Equal(2, c.Count); }
    [Fact] public void PartitionsByProviderAndLanguages()
    { Assert.NotEqual(TranslationCache.Key("Azure", "en", "tr", "Hello"), TranslationCache.Key("Azure", "en", "de", "Hello")); Assert.NotEqual(TranslationCache.Key("Azure", "en", "tr", "Hello"), TranslationCache.Key("DeepL", "en", "tr", "Hello")); }
    [Fact] public void UpdatesExistingEntryAndClears()
    { var c = new TranslationCache(); c.Set("a", "old", 2); c.Set("a", "new", 2); Assert.True(c.TryGet("a", out var v)); Assert.Equal("new", v); Assert.Equal(1, c.Count); c.Clear(); Assert.Equal(0, c.Count); }
}
public sealed class SettingsTests
{
    [Fact] public void PrivacyDefaultsAreConservative() { var s = new AppSettings(); Assert.False(s.HistoryEnabled); Assert.False(s.StartWithWindows); Assert.Equal(500, s.IntervalMs); }
    [Fact] public void RejectsInvalidRegionAndClampsNumbers() { var s = new AppSettings { Region = new(0, 0, -1, 100, ""), IntervalMs = -1, FontSize = double.NaN }; s.Validate(); Assert.Null(s.Region); Assert.Equal(100, s.IntervalMs); Assert.Equal(26, s.FontSize); }
    [Fact] public void AcceptsNegativeMonitorCoordinates() => Assert.True(new CaptureRegion(-1920, -200, 1200, 200, "secondary").IsValid);
}
public sealed class PipelineTests
{
    [Fact] public async Task UnchangedImageSkipsOcrAndTranslation()
    {
        var capture = new FakeCapture("a", "a", "a"); var ocr = new Ocr("Hello"); var translator = new Translator();
        using var cts = new CancellationTokenSource(420);
        await new TranslationPipeline(capture, ocr, translator, new(), new Log()).RunAsync(Settings(), _ => { }, cts.Token);
        Assert.True(capture.Calls >= 2); Assert.Equal(1, ocr.Calls); Assert.Equal(1, translator.Calls); Assert.Equal(capture.Calls, capture.Disposed);
    }
    [Fact] public async Task ChangedImageWithSameTextSkipsTranslation()
    {
        var capture = new FakeCapture("a", "b", "c"); var ocr = new Ocr("Hello"); var translator = new Translator();
        using var cts = new CancellationTokenSource(420);
        await new TranslationPipeline(capture, ocr, translator, new(), new Log()).RunAsync(Settings(), _ => { }, cts.Token);
        Assert.Equal(3, ocr.Calls); Assert.Equal(1, translator.Calls);
    }
    [Fact] public async Task ReturningTextUsesCacheAfterBlank()
    {
        var capture = new FakeCapture("a", "b", "c"); var ocr = new Ocr("Hello", "", "Hello"); var translator = new Translator(); var updates = new List<PipelineUpdate>();
        using var cts = new CancellationTokenSource(420);
        await new TranslationPipeline(capture, ocr, translator, new(), new Log()).RunAsync(Settings(), updates.Add, cts.Token);
        Assert.Equal(1, translator.Calls); Assert.Contains(updates, u => u.Stage == "NoText"); Assert.Contains(updates, u => u.CacheHit);
    }
    [Fact] public async Task TransientFailureRetriesSameFrame()
    {
        var capture = new FakeCapture("a"); var ocr = new Ocr("Hello"); var translator = new Translator { FailFirst = true };
        using var cts = new CancellationTokenSource(4500);
        await new TranslationPipeline(capture, ocr, translator, new(), new Log()).RunAsync(Settings(), u => { if (u.Stage == "Translated") cts.Cancel(); }, cts.Token);
        Assert.Equal(2, translator.Calls); Assert.Equal(1, ocr.Calls);
    }
    [Fact] public async Task CancellationStopsInFlightRequestAndDisposesFrame()
    {
        var capture = new FakeCapture("a"); var translator = new BlockingTranslator(); using var cts = new CancellationTokenSource(150);
        await new TranslationPipeline(capture, new Ocr("Hello"), translator, new(), new Log()).RunAsync(Settings(), _ => { }, cts.Token);
        Assert.True(translator.Cancelled); Assert.Equal(capture.Calls, capture.Disposed);
    }
    private static AppSettings Settings() => new() { Region = new(0, 0, 100, 100, "test"), IntervalMs = 100, SubtitleSettleMs = 0, SubtitleHoldMs = 0 };
    private sealed class FakeCapture(params string[] hashes) : IScreenCaptureService
    {
        public int Calls, Disposed;
        public ICaptureFrame Capture(CaptureRegion region) { var hash = hashes[Math.Min(Calls++, hashes.Length - 1)]; return new Frame(hash, () => Disposed++); }
    }
    private sealed class Frame(string hash, Action dispose) : ICaptureFrame { public string Fingerprint => hash; public void Dispose() => dispose(); }
    private sealed class Ocr(params string[] texts) : IOcrService
    {
        public int Calls; public IReadOnlyList<LanguageChoice> Languages => [];
        public Task<OcrText> RecognizeAsync(ICaptureFrame frame, string language, ProcessingMode mode, CancellationToken token) => Task.FromResult(new OcrText(texts[Math.Min(Calls++, texts.Length - 1)], null, []));
    }
    private sealed class Translator : ITranslationService
    {
        public int Calls; public bool FailFirst;
        public Task<string> TranslateAsync(string text, AppSettings settings, CancellationToken token) { Calls++; if (FailFirst && Calls == 1) throw new ServiceException("NetworkError"); return Task.FromResult("Merhaba"); }
    }
    private sealed class BlockingTranslator : ITranslationService
    {
        public bool Cancelled;
        public async Task<string> TranslateAsync(string text, AppSettings settings, CancellationToken token) { try { await Task.Delay(10000, token); } catch (OperationCanceledException) { Cancelled = true; throw; } return ""; }
    }
    private sealed class Log : IAppLog { public void Write(string level, string eventName, Exception? exception = null) { } }
}
