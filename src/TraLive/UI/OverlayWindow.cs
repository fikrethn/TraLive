using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TraLive.Infrastructure;

namespace TraLive.UI;

public sealed class OverlayWindow : Window, IOverlayService
{
    private readonly Border _card;
    private readonly TextBlock _text;
    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; SizeToContent = SizeToContent.Height; Width = 820;
        _text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _card = new Border { Child = _text }; Content = _card;
        _ = new TopmostKeeper(this);
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x20 | 0x08000000 | 0x80);
            Native.ExcludeCapture(this);
        };
    }
    public static void StyleCard(Border card, TextBlock text, AppSettings settings)
    {
        var color = (Color)ColorConverter.ConvertFromString(settings.BackgroundColor);
        color.A = (byte)(settings.BackgroundOpacity * 255);
        card.Background = new SolidColorBrush(color); card.CornerRadius = new(settings.CornerRadius); card.Padding = new(settings.Padding);
        text.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.TextColor));
        text.FontFamily = new(settings.FontFamily); text.FontSize = settings.FontSize;
        text.TextAlignment = Enum.TryParse<TextAlignment>(settings.Alignment, out var alignment) ? alignment : TextAlignment.Center;
    }
    public void Show(string text, AppSettings settings)
    {
        _text.Text = text; StyleCard(_card, _text, settings);
        Width = settings.MaxWidth;
        if (!IsVisible) base.Show();
        var region = settings.Region;
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(settings.Position == OverlayPosition.Fixed ? settings.FixedX : region?.X ?? 0, settings.Position == OverlayPosition.Fixed ? settings.FixedY : region?.Y ?? 0));
        var area = screen.WorkingArea;
        var handle = new WindowInteropHelper(this).Handle;
        // Move to the destination monitor before reading its current DPI.
        Native.SetWindowPos(handle, new IntPtr(-1), area.X, area.Y, 0, 0, 0x11);
        var dpi = VisualTreeHelper.GetDpi(this);
        Width = Math.Min(settings.MaxWidth, area.Width / dpi.DpiScaleX - 24);
        MaxHeight = area.Height / dpi.DpiScaleY;
        UpdateLayout();
        int w = (int)(ActualWidth * dpi.DpiScaleX), h = (int)(ActualHeight * dpi.DpiScaleY);
        int x = settings.Position == OverlayPosition.Fixed ? settings.FixedX : (region?.X ?? area.X) + ((region?.Width ?? area.Width) - w) / 2;
        int y = settings.Position == OverlayPosition.Fixed ? settings.FixedY : (region?.Y ?? area.Y) + (region?.Height ?? 0) + 12;
        if (settings.Position == OverlayPosition.SubtitleRelative && y + h > area.Bottom) y = (region?.Y ?? area.Bottom) - h - 12;
        x = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - w)); y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - h));
        Native.SetWindowPos(handle, new IntPtr(-1), x, y, 0, 0, 0x11);
    }
    public static (int X, int Y)? PositionPreview(AppSettings settings, Localization text)
    {
        var label = new TextBlock { Text = text["PreviewText"], TextWrapping = TextWrapping.Wrap };
        var card = new Border { Child = label }; StyleCard(card, label, settings);
        var window = new Window { Title = "TraLive", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, Width = settings.MaxWidth, SizeToContent = SizeToContent.Height, Content = card, Cursor = Cursors.SizeAll };
        (int X, int Y)? result = null;
        window.MouseLeftButtonDown += (_, _) => window.DragMove();
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) window.Close();
            if (e.Key == Key.Enter) { Native.GetWindowRect(new WindowInteropHelper(window).Handle, out var rect); result = (rect.Left, rect.Top); window.Close(); }
        };
        window.SourceInitialized += (_, _) => Native.SetWindowPos(new WindowInteropHelper(window).Handle, new IntPtr(-1), settings.FixedX, settings.FixedY, 0, 0, 0x11);
        window.ShowDialog(); return result;
    }
}
