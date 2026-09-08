using System.Diagnostics;

namespace TraLive.Core;

public sealed record PipelineUpdate(string Stage, string Original = "", string Translation = "", long LatencyMs = 0, bool CacheHit = false);

/// <summary>One serial, cancellable capture/OCR/translation loop; no overlapping requests.</summary>
public sealed class TranslationPipeline(IScreenCaptureService capture, IOcrService ocr, ITranslationService translation, TranslationCache cache, IAppLog log)
{
    public async Task RunAsync(AppSettings settings, Action<PipelineUpdate> report, CancellationToken token)
    {
        if (settings.Region is not { IsValid: true } region) throw new ServiceException("InvalidRegion");
        var detector = new TextChangeDetector();
        string? fingerprint = null;
        int failures = 0;
        while (!token.IsCancellationRequested)
        {
            var timer = Stopwatch.StartNew();
            try
            {
                using var frame = capture.Capture(region);
                if (frame.Fingerprint != fingerprint)
                {
                    report(new("OcrActive"));
                    var result = await ocr.RecognizeAsync(frame, settings.OcrLanguage, settings.ProcessingMode, token);
                    var text = TextNormalizer.Normalize(result.Text);
                    if (text.Length == 0)
                    {
                        detector.Reset(); report(new("NoText"));
                    }
                    else if (detector.HasChanged(text))
                    {
                        var key = TranslationCache.Key(settings.Provider, settings.OcrLanguage, settings.TargetLanguage, text);
                        string translated = "";
                        var hit = settings.CacheEnabled && cache.TryGet(key, out translated);
                        if (!hit)
                        {
                            report(new("Translating"));
                            translated = await translation.TranslateAsync(text, settings, token);
                            token.ThrowIfCancellationRequested();
                            if (settings.CacheEnabled) cache.Set(key, translated, settings.CacheCapacity);
                        }
                        detector.Commit(text);
                        report(new("Translated", text, translated, timer.ElapsedMilliseconds, hit));
                    }
                    fingerprint = frame.Fingerprint; // Commit only after successful processing: failures retry.
                    failures = 0;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                failures++;
                log.Write("Error", "PipelineFailure", ex);
                var code = ex is ServiceException known ? known.Code : "ProcessingFailed";
                report(new(code));
                if (code is "InvalidKey" or "MissingKey" or "OcrUnavailable" or "InvalidRegion" or "ModelsMissing" or "ModelLoadFailed" or "RuntimeMissing") return;
            }
            var delay = failures == 0 ? Math.Max(50, settings.IntervalMs - (int)timer.ElapsedMilliseconds) : Math.Min(30000, 1000 * (1 << Math.Min(failures, 5)));
            try { await Task.Delay(delay, token); } catch (OperationCanceledException) { break; }
        }
    }
}
