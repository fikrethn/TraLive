using System.Drawing;
using System.Drawing.Imaging;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using TraLive.Infrastructure;

namespace TraLive;

/// <summary>Opt-in local diagnostics. Uses synthetic text and an in-process HTTP stub; never a real API key.</summary>
internal static class Diagnostics
{
    public static async Task<int> RunAsync(string? modelArchive = null)
    {
        var checks = new List<object>(); int failures = 0;
        async Task Check(string name, Func<Task> action)
        {
            try { await action(); checks.Add(new { name, passed = true }); }
            catch (Exception ex) { failures++; checks.Add(new { name, passed = false, error = ex.ToString() }); }
        }
        static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        var temp = Path.Combine(Path.GetTempPath(), "TraLive-tests-" + Guid.NewGuid().ToString("N"));
        await Check("Ten interface languages load complete translations", () =>
        {
            var l = new UI.Localization();
            foreach (var language in UI.Localization.Languages) { l.Language = language.Code; Assert(l["Headline"] != "Headline" && l["Download"] != "Download" || language.Code == "en", "Missing locale"); }
            return Task.CompletedTask;
        });
        using var modelHttp = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = modelArchive is null ? new ByteArrayContent([]) : new StreamContent(File.OpenRead(modelArchive)) })));
        var modelStore = new LanguageModelStore(modelHttp, Path.Combine(temp, "languages"));
        var englishTurkish = modelStore.Catalog.Route("en", "tr").Single();
        if (modelArchive is not null)
        {
            await Check("Local package installation and manifest", async () =>
            { await modelStore.InstallAsync(englishTurkish, null, CancellationToken.None); Assert(modelStore.Ready("en", "tr"), "Not ready"); Assert(modelStore.ListInstalled().Single().Bytes > 100_000_000, "Incomplete model"); });
            await Check("Cancelled install preserves existing model", async () =>
            {
                using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                try { await modelStore.InstallAsync(englishTurkish, null, cancelled.Token); throw new InvalidOperationException("Not cancelled"); } catch (OperationCanceledException) { }
                Assert(modelStore.Ready("en", "tr"), "Installed model lost");
            });
            await Check("Package rename and independent local translation", async () =>
            {
                modelStore.Rename("en_tr", "My Turkish"); Assert(modelStore.Installed("en_tr")?.Name == "My Turkish", "Rename");
                using var translator = new LocalTranslationService(modelStore); using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                var result = await translator.TranslateAsync("You need to get out of here.", new(), timeout.Token);
                Assert(result.Contains("Buradan", StringComparison.OrdinalIgnoreCase), "Actual translation: " + result);
            });
        }
        await Check("Unsafe package paths rejected", () =>
        {
            foreach (var id in new[] { "", "../outside", "en_tr.old", "C:\\elsewhere" })
            { try { modelStore.DirectoryFor(id); throw new InvalidOperationException("Unsafe id accepted"); } catch (ServiceException) { } }
            var archive = Path.Combine(temp, "unsafe.zip"); Directory.CreateDirectory(temp);
            using (var zip = System.IO.Compression.ZipFile.Open(archive, System.IO.Compression.ZipArchiveMode.Create))
            {
                using (var writer = new StreamWriter(zip.CreateEntry("package/metadata.json").Open())) writer.Write("{\"from_code\":\"en\",\"to_code\":\"tr\"}");
                using (var writer = new StreamWriter(zip.CreateEntry("package/../outside.txt").Open())) writer.Write("test");
            }
            try { LanguageModelStore.ExtractValidated(archive, Path.Combine(temp, "stage"), englishTurkish, CancellationToken.None); throw new InvalidOperationException("Traversal accepted"); } catch (ServiceException) { }
            Assert(!File.Exists(Path.Combine(temp, "outside.txt")), "Traversal wrote a file"); return Task.CompletedTask;
        });
        await Check("Settings roundtrip and validation", () =>
        {
            var store = new SettingsStore(temp); var s = new AppSettings { IntervalMs = 1, FontSize = 900, Region = new(-1920, 100, 700, 160, "secondary") };
            store.Save(s); var loaded = store.Load(); Assert(loaded.IntervalMs == 100 && loaded.FontSize == 72 && loaded.Region?.X == -1920, "roundtrip");
            File.WriteAllText(Path.Combine(temp, "settings.json"), "{broken"); Assert(store.Load().IntervalMs == 500, "corrupt recovery"); return Task.CompletedTask;
        });
        await Check("DPAPI secret roundtrip and deletion", () =>
        {
            var store = new SecretStore(temp); store.Write("Microsoft Translator", "synthetic-test-key");
            Assert(store.Read("Microsoft Translator") == "synthetic-test-key", "roundtrip");
            Assert(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(temp, "azure.key"))).Contains("synthetic-test-key"), "plaintext secret");
            store.Write("Microsoft Translator", ""); Assert(store.Read("Microsoft Translator") == "", "deletion"); return Task.CompletedTask;
        });
        await Check("Azure request and response", async () =>
        {
            using var http = new HttpClient(new StubHandler(async request =>
            {
                Assert(request.RequestUri!.Host == "api.cognitive.microsofttranslator.com", "host");
                Assert(request.Headers.Contains("Ocp-Apim-Subscription-Key"), "auth header");
                Assert(request.RequestUri.Query.Contains("to=tr"), "target");
                Assert((await request.Content!.ReadAsStringAsync()).Contains("Hello"), "body");
                return new(HttpStatusCode.OK) { Content = new StringContent("[{\"translations\":[{\"text\":\"Merhaba\"}]}]") };
            }));
            var service = new TranslationServices(http, new TestSecrets()); Assert(await service.TranslateAsync("Hello", new(), CancellationToken.None) == "Merhaba", "result");
        });
        await Check("Provider error mapping", async () =>
        {
            foreach (var (status, expected) in new[] { (401, "InvalidKey"), (429, "RateLimited"), (500, "TranslationFailed") })
            {
                using var http = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status))));
                try { await new TranslationServices(http, new TestSecrets()).TranslateAsync("Hello", new(), CancellationToken.None); throw new InvalidOperationException("No error"); }
                catch (ServiceException ex) { Assert(ex.Code == expected, "wrong error"); }
            }
        });
        await Check("DeepL request and response", async () =>
        {
            using var http = new HttpClient(new StubHandler(async request =>
            {
                Assert(request.RequestUri!.Host == "api-free.deepl.com", "host"); Assert(request.Headers.Contains("Authorization"), "auth");
                Assert((await request.Content!.ReadAsStringAsync()).Contains("TR"), "target");
                return new(HttpStatusCode.OK) { Content = new StringContent("{\"translations\":[{\"text\":\"Merhaba\"}]}") };
            }));
            Assert(await new TranslationServices(http, new TestSecrets()).TranslateAsync("Hello", new() { Provider = "DeepL" }, CancellationToken.None) == "Merhaba", "result");
        });
        await Check("Windows OCR synthetic English image", async () =>
        {
            var ocr = new WindowsOcrService(); Assert(ocr.Languages.Count > 0, "No OCR packs installed");
            using var bitmap = new Bitmap(900, 140, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            { graphics.Clear(Color.White); using var font = new Font("Arial", 30); graphics.DrawString("You need to get out of here.", font, Brushes.Black, 20, 35); }
            using var frame = new BitmapFrame((Bitmap)bitmap.Clone(), "synthetic");
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            foreach (var mode in Enum.GetValues<ProcessingMode>())
            {
                var result = await ocr.RecognizeAsync(frame, "en-US", mode, cts.Token);
                Assert(TextNormalizer.Normalize(result.Text).Contains("get out of here", StringComparison.OrdinalIgnoreCase), "OCR text: " + result.Text);
                Assert(result.Boxes.Count > 0 && result.Confidence is null, "OCR metadata");
            }
        });
        await Check("Screen capture produces disposable frame", () =>
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            using var frame = new ScreenCapture().Capture(new(b.X, b.Y, 64, 64, "test")); Assert(frame.Fingerprint.Length == 64, "hash"); return Task.CompletedTask;
        });
        await Check("Small outlined subtitle OCR on a game-like background", async () =>
        {
            using var bitmap = new Bitmap(900, 110, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                using var gradient = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 900, 110), Color.FromArgb(36, 65, 49), Color.FromArgb(120, 115, 92), 15);
                graphics.FillRectangle(gradient, 0, 0, 900, 110);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var path = new System.Drawing.Drawing2D.GraphicsPath();
                using var family = new FontFamily("Arial");
                path.AddString("Get in the car and drive to the bank.", family, (int)FontStyle.Bold, 22, new PointF(25, 40), StringFormat.GenericDefault);
                using var outline = new Pen(Color.Black, 3) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
                graphics.DrawPath(outline, path); graphics.FillPath(Brushes.White, path);
            }
            using var frame = new BitmapFrame((Bitmap)bitmap.Clone(), "game-subtitle");
            foreach (var mode in new[] { ProcessingMode.Balanced, ProcessingMode.Quality })
            {
                var result = await new WindowsOcrService().RecognizeAsync(frame, "en-US", mode, CancellationToken.None);
                Assert(TextNormalizer.Normalize(result.Text).Contains("drive to the bank", StringComparison.OrdinalIgnoreCase), "Subtitle OCR: " + result.Text);
            }
        });
        await Check("Overlay restores topmost order without taking focus", async () =>
        {
            var overlay = new UI.OverlayWindow();
            var competing = new System.Windows.Window { Title = "TraLive z-order fixture", Width = 400, Height = 100, ShowActivated = false, Topmost = true };
            try
            {
                overlay.Show("Overlay test", new()); competing.Show();
                await Task.Delay(800);
                var handle = new System.Windows.Interop.WindowInteropHelper(overlay).Handle;
                var other = new System.Windows.Interop.WindowInteropHelper(competing).Handle;
                var above = Native.GetWindow(other, 3); // GW_HWNDPREV
                bool found = false;
                for (int i = 0; i < 100 && above != IntPtr.Zero; i++, above = Native.GetWindow(above, 3)) if (above == handle) { found = true; break; }
                Assert(found, "Overlay lost its topmost position");
                var focus = Native.GetForegroundWindow();
                using var keeper = new TopmostKeeper(overlay); keeper.Raise();
                Assert(Native.GetForegroundWindow() == focus, "Focus stolen");
                Assert((Native.GetWindowLong(handle, -20) & 0x08000020) == 0x08000020, "Click-through/no-activate style");
            }
            finally { overlay.Close(); competing.Close(); }
        });
        await Check(modelArchive is null ? "Live capture to OCR to stub to overlay and stop" : "Live capture to OCR to local model to overlay and stop", async () =>
        {
            var label = new System.Windows.Controls.TextBlock { Text = "You need to get out of here.", FontSize = 32, Foreground = System.Windows.Media.Brushes.Black, Background = System.Windows.Media.Brushes.White, Padding = new System.Windows.Thickness(25), VerticalAlignment = System.Windows.VerticalAlignment.Center };
            var fixture = new System.Windows.Window { Title = "TraLive synthetic OCR test", Width = 1000, Height = 220, Left = 40, Top = 40, Topmost = true, Background = System.Windows.Media.Brushes.White, Content = label };
            var overlay = new UI.OverlayWindow();
            try
            {
                fixture.Show(); fixture.UpdateLayout(); await Task.Delay(200);
                var p = label.PointToScreen(new System.Windows.Point(0, 0));
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(label);
                var settings = new AppSettings { OcrLanguage = "en-US", IntervalMs = 100, Region = new((int)p.X, (int)p.Y, (int)(label.ActualWidth * dpi.DpiScaleX), (int)(label.ActualHeight * dpi.DpiScaleY), "fixture") };
                using var http = new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[{\"translations\":[{\"text\":\"Buradan çıkman gerekiyor.\"}]}]") })));
                using var local = new LocalTranslationService(modelStore);
                ITranslationService service = modelArchive is null ? new TranslationServices(http, new TestSecrets()) : local;
                var pipeline = new TranslationPipeline(new ScreenCapture(), new WindowsOcrService(), service, new(), new TestLog());
                int translated = 0;
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                await Task.Run(() => pipeline.RunAsync(settings, update => System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    if (update.Stage == "Translated") { if (modelArchive is not null) Assert(update.Translation.Contains("Buradan", StringComparison.OrdinalIgnoreCase), "Unexpected local result"); overlay.Show(update.Translation, settings); translated++; cts.Cancel(); }
                }), cts.Token));
                Assert(translated == 1 && overlay.IsVisible, "Pipeline did not display overlay");
                overlay.Hide(); Assert(!overlay.IsVisible, "Overlay did not stop");
            }
            finally { overlay.Close(); fixture.Close(); }
        });
        if (modelArchive is not null) await Check("Delete model and clear readiness", async () => { await modelStore.DeleteAsync("en_tr", CancellationToken.None); Assert(!modelStore.Ready("en", "tr") && modelStore.ListInstalled().Count == 0, "Delete failed"); });
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (IOException) { }
        var output = Path.Combine(AppContext.BaseDirectory, "self-test-results.json");
        File.WriteAllText(output, JsonSerializer.Serialize(new { passed = failures == 0, checks }, new JsonSerializerOptions { WriteIndented = true }));
        return failures == 0 ? 0 : 1;
    }
    private sealed class TestSecrets : ISecretStore { public string Read(string provider) => "synthetic-key"; public void Write(string provider, string secret) => throw new NotSupportedException(); }
    private sealed class TestLog : IAppLog { public void Write(string level, string eventName, Exception? exception = null) { } }
    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => handler(request); }
}
