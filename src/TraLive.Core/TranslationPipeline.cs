using System.Diagnostics;

namespace TraLive.Core;

public sealed record PipelineUpdate(string Stage, string Original = "", string Translation = "", long LatencyMs = 0, bool CacheHit = false);

/// <summary>Capture/OCR continues during inference. Only the latest stable subtitle can be displayed.</summary>
public sealed class TranslationPipeline(IScreenCaptureService capture, IOcrService ocr, ITranslationService translation, TranslationCache cache, IAppLog log)
{
    public async Task RunAsync(AppSettings settings, Action<PipelineUpdate> report, CancellationToken token)
    {
        if (settings.Region is not { IsValid: true } region) throw new ServiceException("InvalidRegion");
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var stop = lifetime.Token;
        var gate = new object();
        var subtitles = new SubtitleBuffer(settings.SubtitleSettleMs, settings.SubtitleHoldMs);
        void Failure(Exception ex)
        {
            log.Write("Error", "PipelineFailure", ex);
            var code = ex is ServiceException known ? known.Code : "ProcessingFailed";
            lock (gate) report(new(code));
            if (code is "InvalidKey" or "MissingKey" or "OcrUnavailable" or "InvalidRegion" or "ModelsMissing" or "ModelLoadFailed" or "RuntimeMissing") lifetime.Cancel();
        }
        async Task CaptureAsync()
        {
            string? fingerprint = null; string raw = ""; int failures = 0;
            while (!stop.IsCancellationRequested)
            {
                var timer = Stopwatch.StartNew();
                try
                {
                    using var frame = capture.Capture(region);
                    if (frame.Fingerprint != fingerprint)
                    {
                        var result = await ocr.RecognizeAsync(frame, settings.OcrLanguage, settings.ProcessingMode, stop);
                        raw = TextNormalizer.Normalize(result.Text);
                        fingerprint = frame.Fingerprint;
                    }
                    lock (gate) { if (subtitles.Observe(raw, Environment.TickCount64)) report(new("NoText")); }
                    failures = 0;
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception ex) { failures++; Failure(ex); }
                var delay = failures == 0 ? Math.Max(40, settings.IntervalMs - (int)timer.ElapsedMilliseconds) : Math.Min(5000, failures * 500);
                await Task.Delay(delay, stop);
            }
        }
        async Task TranslateAsync()
        {
            int failures = 0;
            while (!stop.IsCancellationRequested)
            {
                SubtitleCandidate? candidate;
                lock (gate) candidate = subtitles.Ready(Environment.TickCount64);
                if (candidate is null) { await Task.Delay(40, stop); continue; }
                var timer = Stopwatch.StartNew();
                try
                {
                    var key = TranslationCache.Key(settings.Provider, settings.SourceLanguage, settings.TargetLanguage, candidate.Text);
                    string translated = "";
                    var hit = settings.CacheEnabled && cache.TryGet(key, out translated);
                    if (!hit)
                    {
                        lock (gate) report(new("Translating"));
                        translated = await translation.TranslateAsync(candidate.Text, settings, stop);
                        stop.ThrowIfCancellationRequested();
                        if (settings.CacheEnabled) cache.Set(key, translated, settings.CacheCapacity);
                    }
                    lock (gate)
                    {
                        if (subtitles.IsCurrent(candidate))
                        {
                            subtitles.Commit(candidate, Environment.TickCount64);
                            report(new("Translated", candidate.Text, translated, timer.ElapsedMilliseconds, hit));
                        }
                    }
                    failures = 0;
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception ex) { failures++; Failure(ex); await Task.Delay(Math.Min(5000, failures * 500), stop); }
            }
        }
        async Task Guard(Func<Task> worker)
        {
            try { await worker(); }
            catch { lifetime.Cancel(); throw; }
        }
        // Start both workers on the pool, including synchronous capture and OCR preparation.
        try { await Task.WhenAll(Task.Run(() => Guard(CaptureAsync), stop), Task.Run(() => Guard(TranslateAsync), stop)); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
}
