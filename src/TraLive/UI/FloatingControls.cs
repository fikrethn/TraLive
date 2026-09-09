using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TraLive.Infrastructure;

namespace TraLive.UI;

public sealed class FloatingControls : Window
{
    private readonly MainViewModel _vm;
    private readonly Action _open, _exit;
    private Button _toggle = new();
    public FloatingControls(MainViewModel vm, Action open, Action exit)
    {
        _vm = vm; _open = open; _exit = exit; DataContext = vm; Title = "TraLive · Mini";
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
        Topmost = true; ShowInTaskbar = true; ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight; FontFamily = new("Segoe UI Variable, Segoe UI"); FontSize = 13;
        _ = new TopmostKeeper(this);
        SourceInitialized += (_, _) =>
        {
            Native.ExcludeCapture(this);
            var handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x08000000);
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(vm.Settings.MenuX, vm.Settings.MenuY)).WorkingArea;
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), Math.Clamp(vm.Settings.MenuX, screen.Left, Math.Max(screen.Left, screen.Right - 400)), Math.Clamp(vm.Settings.MenuY, screen.Top, Math.Max(screen.Top, screen.Bottom - 70)), 0, 0, 0x11);
        };
        vm.PropertyChanged += OnStateChanged; Closed += (_, _) => vm.PropertyChanged -= OnStateChanged; Rebuild();
    }
    private void OnStateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    { _toggle.Content = _vm.IsRunning ? "Ⅱ" : "▶"; _toggle.ToolTip = _vm.L[_vm.IsRunning ? "Stop" : "Start"]; System.Windows.Automation.AutomationProperties.SetName(_toggle, (string)_toggle.ToolTip); _toggle.IsEnabled = _vm.IsRunning || _vm.CanConfigure; }
    public void Rebuild()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var grip = Ui.Text("⠿", 21, "#8D9CB0", new(5, 0, 10, 0)); grip.VerticalAlignment = VerticalAlignment.Center; grip.Cursor = Cursors.SizeAll;
        grip.MouseLeftButtonDown += (_, _) => { DragMove(); Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var rect); _vm.Settings.MenuX = rect.Left; _vm.Settings.MenuY = rect.Top; if (_vm.CanConfigure) _vm.Save(false); }; row.Children.Add(grip);
        var open = Ui.Button("TraLive", _open); open.Background = Brushes.Transparent; open.Foreground = Brushes.White; open.Padding = new(6, 8, 6, 8); open.ToolTip = _vm.L["Open"]; row.Children.Add(open);
        _toggle = Ui.Button(_vm.IsRunning ? "Ⅱ" : "▶", () => { if (_vm.IsRunning) _ = _vm.StopAsync(); else _ = _vm.StartAsync(); }, true); _toggle.Padding = new(13, 8, 13, 8); row.Children.Add(_toggle);
        var area = Ui.Command("▧", _vm.SelectCommand); area.ToolTip = _vm.L["SelectRegion"]; System.Windows.Automation.AutomationProperties.SetName(area, _vm.L["SelectRegion"]); area.Padding = new(13, 8, 13, 8); row.Children.Add(area);
        var exit = Ui.Button("×", _exit); exit.ToolTip = _vm.L["Exit"]; System.Windows.Automation.AutomationProperties.SetName(exit, _vm.L["Exit"]); exit.Background = Brushes.Transparent; exit.Foreground = Ui.Brush("#D6DFEB"); exit.Padding = new(10, 7, 10, 7); row.Children.Add(exit);
        var content = new StackPanel(); content.Children.Add(row);
        var status = Ui.Bound(nameof(MainViewModel.Status), 11, "#CBD5E1"); status.MaxWidth = 300; status.Margin = new(8, 5, 8, 2); content.Children.Add(status);
        Content = new Border { Background = Ui.Brush("#182334"), BorderBrush = Ui.Brush("#344257"), BorderThickness = new(1), CornerRadius = new(11), Padding = new(8), Child = content };
        OnStateChanged(this, new(null));
    }
}
