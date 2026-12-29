using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FmEditor;

// Window ownership only controls when the shortcut and auto-follow are active.
internal static class ProfileWindow
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);

    static int Owner(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out int id) == 0) return 0;
        return id;
    }

    public static int ForegroundProcess => Owner(GetForegroundWindow());

    public static nint Find(int pid)
    {
        using var game = Process.GetProcessById(pid);
        var window = game.MainWindowHandle;
        return window != 0 && Owner(window) == pid && !IsIconic(window) ? window : 0;
    }

    public static bool Visible(nint window, int pid) =>
        window != 0 && GetForegroundWindow() == window && Owner(window) == pid && !IsIconic(window);
}
