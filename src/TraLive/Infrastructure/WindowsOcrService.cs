using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace TraLive.Infrastructure;

public sealed class WindowsOcrService : IOcrService
{
    public IReadOnlyList<LanguageChoice> Languages { get; } = OcrEngine.AvailableRecognizerLanguages.Select(l => new LanguageChoice(l.LanguageTag, l.NativeName)).ToList();
    private OcrEngine? _engine;
    private string? _language;
    public async Task<OcrText> RecognizeAsync(ICaptureFrame frame, string language, ProcessingMode mode, CancellationToken token)
    {
        if (frame is not BitmapFrame source) throw new ArgumentException("Unsupported frame type");
        token.ThrowIfCancellationRequested();
        if (_engine is null || _language != language)
        {
            _engine = OcrEngine.TryCreateFromLanguage(new Language(language)) ?? throw new ServiceException("OcrUnavailable");
            _language = language;
        }
        using var image = Prepare(source.Bitmap, mode);
        using var encoded = new MemoryStream();
        image.Save(encoded, ImageFormat.Bmp);
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(encoded.ToArray()); await writer.StoreAsync().AsTask(token); await writer.FlushAsync().AsTask(token);
        }
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token);
        var result = await _engine.RecognizeAsync(bitmap).AsTask(token);
        double sx = (double)source.Bitmap.Width / image.Width, sy = (double)source.Bitmap.Height / image.Height;
        return new(string.Join("\n", result.Lines.Select(l => l.Text)), null,
            result.Lines.SelectMany(l => l.Words).Select(w => new WordBox(w.Text, w.BoundingRect.X * sx, w.BoundingRect.Y * sy, w.BoundingRect.Width * sx, w.BoundingRect.Height * sy)).ToList());
    }
    private static Bitmap Prepare(Bitmap source, ProcessingMode mode)
    {
        // Small anti-aliased game subtitles benefit from scaling before recognition.
        double scale = mode switch { ProcessingMode.Quality => 2, ProcessingMode.Balanced => 1.5, _ => 1 };
        scale = Math.Min(scale, (double)OcrEngine.MaxImageDimension / Math.Max(source.Width, source.Height));
        var target = new Bitmap(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)), PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(target);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var attributes = new ImageAttributes();
        if (mode != ProcessingMode.Fast)
        {
            // Preserve faint glyph edges; strong contrast clipping previously removed strokes.
            float c = 1f, offset = 0f;
            attributes.SetColorMatrix(new ColorMatrix(new[] {
                new[] {.299f*c,.299f*c,.299f*c,0,0}, new[] {.587f*c,.587f*c,.587f*c,0,0},
                new[] {.114f*c,.114f*c,.114f*c,0,0}, new[] {0f,0,0,1,0}, new[] {offset,offset,offset,0,1} }));
        }
        graphics.DrawImage(source, new Rectangle(0, 0, target.Width, target.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        return target;
    }
}
