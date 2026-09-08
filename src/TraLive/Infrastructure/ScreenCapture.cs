using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace TraLive.Infrastructure;

public sealed class BitmapFrame(Bitmap bitmap, string fingerprint) : ICaptureFrame
{
    public Bitmap Bitmap { get; } = bitmap;
    public string Fingerprint { get; } = fingerprint;
    public void Dispose() => Bitmap.Dispose();
}
public sealed class ScreenCapture : IScreenCaptureService
{
    public ICaptureFrame Capture(CaptureRegion region)
    {
        if (!region.IsValid) throw new ServiceException("InvalidRegion");
        var bounds = new Rectangle(region.X, region.Y, region.Width, region.Height);
        if (!System.Windows.Forms.Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(bounds))) throw new ServiceException("InvalidRegion");
        var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
        try
        {
            using (var graphics = Graphics.FromImage(bitmap)) graphics.CopyFromScreen(region.X, region.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            string hash;
            try
            {
                var bytes = new byte[Math.Abs(data.Stride) * data.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                hash = Convert.ToHexString(SHA256.HashData(bytes));
            }
            finally { bitmap.UnlockBits(data); }
            return new BitmapFrame(bitmap, hash);
        }
        catch { bitmap.Dispose(); throw; }
    }
}
