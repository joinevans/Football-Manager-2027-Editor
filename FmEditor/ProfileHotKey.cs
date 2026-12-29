using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FmEditor;

internal sealed class ProfileHotKey : IDisposable
{
    const int Id = 0x2721, WmHotKey = 0x0312;
    const uint NoRepeat = 0x4000, F8 = 0x77;
    readonly Action invoke;
    HwndSource? source;
    public bool Registered => source != null;

    public ProfileHotKey(Window window, Action invoke)
    {
        this.invoke = invoke;
        try
        {
            var handle = new WindowInteropHelper(window).EnsureHandle();
            var host = HwndSource.FromHwnd(handle);
            if (host == null || host.IsDisposed) return;
            host.AddHook(OnMessage);
            if (!RegisterHotKey(handle, Id, NoRepeat, F8))
            {
                host.RemoveHook(OnMessage);
                return;
            }
            source = host;
            host.Disposed += OnDisposed;
        }
        catch (InvalidOperationException) { }
        catch (Win32Exception) { }
    }

    nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam == Id && source is { } host)
        {
            handled = true;
            // Return from the native message before navigating the WPF view.
            host.Dispatcher.BeginInvoke(() => { if (Registered) invoke(); });
        }
        return 0;
    }

    void OnDisposed(object? sender, EventArgs e) => Dispose();

    public void Dispose()
    {
        if (source is not { } host) return;
        source = null;
        host.Disposed -= OnDisposed;
        if (host.IsDisposed) return;
        UnregisterHotKey(host.Handle, Id);
        host.RemoveHook(OnMessage);
    }

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(nint hwnd, int id);
}
