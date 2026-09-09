using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TraLive.Infrastructure;

/// <summary>Restores z-order after another window becomes topmost, without taking game keyboard focus.</summary>
internal sealed class TopmostKeeper : IDisposable
{
    private readonly Window _window;
    private readonly DispatcherTimer _timer;
    public TopmostKeeper(Window window)
    {
        _window = window;
        _timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher) { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += Tick;
        window.IsVisibleChanged += VisibilityChanged;
        window.Closed += Closed;
    }
    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    { if (_window.IsVisible) { Raise(); _timer.Start(); } else _timer.Stop(); }
    private void Tick(object? sender, EventArgs e) => Raise();
    internal void Raise()
    {
        if (!_window.IsVisible) return;
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle != IntPtr.Zero) Native.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // NOSIZE | NOMOVE | NOACTIVATE
    }
    private void Closed(object? sender, EventArgs e) => Dispose();
    public void Dispose() { _timer.Stop(); _timer.Tick -= Tick; _window.IsVisibleChanged -= VisibilityChanged; _window.Closed -= Closed; }
}
