using TraLive.Core;
using Xunit;

namespace TraLive.Tests;

public sealed class SubtitleTests
{
    [Fact] public void WaitsForGrowingSentenceToSettle()
    {
        var b = new SubtitleBuffer(350, 900); b.Observe("You need", 0); Assert.Null(b.Ready(100));
        b.Observe("You need to", 200); b.Observe("You need to get out of here.", 400);
        Assert.Null(b.Ready(600)); Assert.Equal("You need to get out of here.", b.Ready(750)!.Text);
    }
    [Theory]
    [InlineData("Get in the car", "the car and drive away.", "Get in the car and drive away.")]
    [InlineData("Hello Michael.", "Go to the bank.", "Go to the bank.")]
    [InlineData("I need to go", "I need", "I need to go")]
    [InlineData("No no no!", "No no no!", "No no no!")]
    [InlineData("The price is 15.", "The price is 16.", "The price is 16.")]
    public void JoinsOnlySupportedContinuations(string before, string after, string expected) => Assert.Equal(expected, SubtitleBuffer.Join(before, after));
    [Fact] public void IgnoresSingleBlankButResetsAfterSustainedBlank()
    {
        var b = new SubtitleBuffer(100, 900); b.Observe("Hello", 0); var first = b.Ready(100)!; b.Commit(first, 100);
        Assert.False(b.Observe("", 200)); Assert.False(b.Observe("Hello", 400)); Assert.Null(b.Ready(600));
        Assert.False(b.Observe("", 700)); Assert.True(b.Observe("", 1600)); Assert.False(b.IsCurrent(first));
        b.Observe("Hello", 1700); Assert.NotNull(b.Ready(1800));
    }
    [Fact] public void CorrectedOcrInvalidatesOldResult()
    {
        var b = new SubtitleBuffer(100, 900); b.Observe("Go to the bark.", 0); var old = b.Ready(100)!;
        b.Observe("Go to the bank.", 120); Assert.False(b.IsCurrent(old)); Assert.Null(b.Ready(150)); Assert.NotNull(b.Ready(220));
    }
    [Fact] public void PersistentShorterTextEventuallyReplacesPreviousSentence()
    {
        var b = new SubtitleBuffer(100, 900); b.Observe("I need to go", 0); b.Observe("I need", 100);
        Assert.Equal("I need to go", b.Ready(250)!.Text);
        b.Observe("I need", 650); Assert.Equal("I need", b.Ready(750)!.Text);
    }
    [Fact] public void ContinuousTypingHasBoundedWait()
    {
        var b = new SubtitleBuffer(350, 900, 1000);
        for (int i = 0; i <= 10; i++) b.Observe("Hello " + new string('a', i + 1), i * 100);
        Assert.NotNull(b.Ready(1000));
    }
    [Fact] public async Task CaptureContinuesDuringInferenceAndStaleResultIsDropped()
    {
        var source = new Source(); var translator = new SlowTranslator(); var results = new List<PipelineUpdate>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var settings = new AppSettings { Region = new(0, 0, 100, 100, "test"), IntervalMs = 40, SubtitleSettleMs = 0, SubtitleHoldMs = 0 };
        var running = new TranslationPipeline(source, source, translator, new(), new Log()).RunAsync(settings, u => { if (u.Stage == "Translated") { results.Add(u); timeout.Cancel(); } }, timeout.Token);
        await translator.Started.Task.WaitAsync(timeout.Token);
        Volatile.Write(ref source.Text, "New subtitle.");
        await source.ReadNew.Task.WaitAsync(timeout.Token);
        translator.Release.TrySetResult();
        await running;
        Assert.Single(results); Assert.Equal("New subtitle.", results[0].Original); Assert.Equal(2, translator.Calls);
        Assert.Equal(source.Captured, source.Disposed);
    }
    private sealed class Source : IScreenCaptureService, IOcrService
    {
        public string Text = "Old subtitle."; public int Captured, Disposed;
        public TaskCompletionSource ReadNew = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<LanguageChoice> Languages => [];
        public ICaptureFrame Capture(CaptureRegion r) { Interlocked.Increment(ref Captured); var value = Volatile.Read(ref Text); return new Frame(value, () => { Interlocked.Increment(ref Disposed); if (value == "New subtitle.") ReadNew.TrySetResult(); }); }
        public Task<OcrText> RecognizeAsync(ICaptureFrame frame, string language, ProcessingMode mode, CancellationToken token)
        { return Task.FromResult(new OcrText(frame.Fingerprint, null, [])); }
    }
    private sealed class Frame(string text, Action dispose) : ICaptureFrame { public string Fingerprint => text; public void Dispose() => dispose(); }
    private sealed class SlowTranslator : ITranslationService
    {
        public int Calls;
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously), Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> TranslateAsync(string text, AppSettings s, CancellationToken token) { if (++Calls == 1) { Started.TrySetResult(); await Release.Task.WaitAsync(token); } return "Translated: " + text; }
    }
    private sealed class Log : IAppLog { public void Write(string level, string eventName, Exception? ex = null) { } }
}
