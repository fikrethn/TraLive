using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TraLive.Infrastructure;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    public static void ExcludeCapture(Window window) => SetWindowDisplayAffinity(new WindowInteropHelper(window).Handle, 0x11);
}

public sealed class GlobalHotkeys : IDisposable
{
    private readonly HwndSource _source;
    public event Action<int>? Pressed;
    public GlobalHotkeys(Window window)
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!;
        _source.AddHook(Hook);
    }
    public void Configure(string toggle, string region)
    {
        var first = Parse(toggle); var second = Parse(region);
        if (first == second) throw new ServiceException("HotkeyFailed");
        Native.UnregisterHotKey(_source.Handle, 1); Native.UnregisterHotKey(_source.Handle, 2);
        if (!Native.RegisterHotKey(_source.Handle, 1, first.Mod | 0x4000, first.Key)) throw new ServiceException("HotkeyFailed");
        if (!Native.RegisterHotKey(_source.Handle, 2, second.Mod | 0x4000, second.Key))
        { Native.UnregisterHotKey(_source.Handle, 1); throw new ServiceException("HotkeyFailed"); }
    }
    private static (uint Mod, uint Key) Parse(string text)
    {
        uint mod = 0; Key key = Key.None;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": case "control": mod |= 2; break;
                case "shift": mod |= 4; break;
                case "alt": mod |= 1; break;
                case "win": mod |= 8; break;
                default: if (key != Key.None || !Enum.TryParse(part, true, out key)) throw new ServiceException("HotkeyFailed"); break;
            }
        }
        if (mod == 0 || key == Key.None || KeyInterop.VirtualKeyFromKey(key) == 0) throw new ServiceException("HotkeyFailed");
        return (mod, (uint)KeyInterop.VirtualKeyFromKey(key));
    }
    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    { if (msg == 0x312) { handled = true; Pressed?.Invoke(wParam.ToInt32()); } return IntPtr.Zero; }
    public void Dispose() { Native.UnregisterHotKey(_source.Handle, 1); Native.UnregisterHotKey(_source.Handle, 2); _source.RemoveHook(Hook); }
}
