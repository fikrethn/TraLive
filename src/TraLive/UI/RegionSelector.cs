using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using TraLive.Infrastructure;

namespace TraLive.UI;

public static class RegionSelector
{
    public static Task<CaptureRegion?> SelectAsync(Localization text)
    {
        var completion = new TaskCompletionSource<CaptureRegion?>();
        var windows = new List<SelectionWindow>();
        void Finish(CaptureRegion? region)
        {
            if (!completion.TrySetResult(region)) return;
            foreach (var window in windows) window.Close();
        }
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            windows.Add(new SelectionWindow(screen, text, Finish));
        foreach (var window in windows) window.Show();
        Native.GetCursorPos(out var cursor);
        windows.FirstOrDefault(w => w.Screen.Bounds.Contains(cursor.X, cursor.Y))?.Activate();
        return completion.Task;
    }
    private sealed class SelectionWindow : Window
    {
        public System.Windows.Forms.Screen Screen { get; }
        private readonly Canvas _canvas = new();
        private readonly Rectangle _box = new() { Stroke = new SolidColorBrush(Color.FromRgb(92, 224, 188)), StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(35, 92, 224, 188)) };
        private readonly TextBlock _dimensions = new() { Foreground = Brushes.White, FontSize = 18 };
        private readonly Action<CaptureRegion?> _finish;
        private Native.Point _start;
        private CaptureRegion? _region;
        private bool _dragging;
        public SelectionWindow(System.Windows.Forms.Screen screen, Localization text, Action<CaptureRegion?> finish)
        {
            Screen = screen; _finish = finish; Title = "TraLive · " + text["SelectRegion"];
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(80, 8, 12, 20)); Topmost = true; ShowInTaskbar = true; Cursor = Cursors.Cross;
            Content = _canvas; _canvas.Children.Add(_box);
            var hint = new Border { Background = new SolidColorBrush(Color.FromRgb(18, 26, 42)), CornerRadius = new(12), Padding = new(20), Child = new TextBlock { Text = text["SelectHint"], Foreground = Brushes.White, FontSize = 17 } };
            _canvas.Children.Add(hint); Canvas.SetLeft(hint, 28); Canvas.SetTop(hint, 28);
            _canvas.Children.Add(_dimensions); Canvas.SetLeft(_dimensions, 28); Canvas.SetTop(_dimensions, 98);
            SourceInitialized += (_, _) => Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height, 0x40);
            MouseLeftButtonDown += (_, _) => { Native.GetCursorPos(out _start); _dragging = true; CaptureMouse(); UpdateBox(); };
            MouseMove += (_, _) => { if (_dragging) UpdateBox(); };
            MouseLeftButtonUp += (_, _) => { if (_dragging) { UpdateBox(); _dragging = false; ReleaseMouseCapture(); } };
            KeyDown += (_, e) => { if (e.Key == Key.Escape) _finish(null); if (e.Key == Key.Enter && _region is { IsValid: true }) _finish(_region); };
        }
        private void UpdateBox()
        {
            Native.GetCursorPos(out var end);
            end.X = Math.Clamp(end.X, Screen.Bounds.Left, Screen.Bounds.Right);
            end.Y = Math.Clamp(end.Y, Screen.Bounds.Top, Screen.Bounds.Bottom);
            int x = Math.Min(_start.X, end.X), y = Math.Min(_start.Y, end.Y), w = Math.Abs(end.X - _start.X), h = Math.Abs(end.Y - _start.Y);
            _region = new(x, y, w, h, Screen.DeviceName);
            var origin = PointFromScreen(new Point(x, y));
            var bottom = PointFromScreen(new Point(x + w, y + h));
            Canvas.SetLeft(_box, origin.X); Canvas.SetTop(_box, origin.Y);
            _box.Width = Math.Max(0, bottom.X - origin.X); _box.Height = Math.Max(0, bottom.Y - origin.Y);
            _dimensions.Text = $"{w} × {h} px";
        }
    }
}
