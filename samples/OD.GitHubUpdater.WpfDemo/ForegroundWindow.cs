using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OD.GitHubUpdater.WpfDemo;

/// <summary>
/// Brings an already running WPF window to the foreground. Windows blocks background
/// processes from stealing the foreground, so the foreground lock is temporarily lifted
/// and the input queue is attached to the current foreground thread before calling
/// SetForegroundWindow. As a last resort, the taskbar button flashes.
/// </summary>
internal static class ForegroundWindow
{
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int HWND_TOPMOST = -1;
    private const int HWND_NOTOPMOST = -2;
    private const uint SW_RESTORE = 0x0009;

    private const uint FLASHW_ALL = 0x00000003;
    private const uint FLASHW_TIMERNOFG = 0x0000000C;

    private const uint LSFW_UNLOCK = 2;

    internal static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        // Ensure the window is visible and restored.
        ShowWindow(handle, SW_RESTORE);
        BringWindowToTop(handle);

        var ownThread = GetCurrentThreadId();

        // Temporarily lift Windows' foreground lock so a background process is allowed
        // to call SetForegroundWindow.
        LockSetForegroundWindow(LSFW_UNLOCK);

        // Attach our input queue to the foreground thread: Windows then considers us
        // part of the current input chain and honours SetForegroundWindow.
        var foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero)
        {
            var foregroundThread = GetWindowThreadProcessId(foreground, out _);
            if (foregroundThread != ownThread && AttachThreadInput(ownThread, foregroundThread, true))
            {
                SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                SetWindowPos(handle, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                SetForegroundWindow(handle);
                AttachThreadInput(ownThread, foregroundThread, false);
            }
        }

        // Direct attempt as a fallback.
        if (GetForegroundWindow() != handle)
            SetForegroundWindow(handle);

        // If Windows still refuses the foreground, draw attention without stealing focus.
        if (GetForegroundWindow() != handle)
            FlashWindow(handle, 5, 0);
    }

    private static void FlashWindow(IntPtr handle, uint count, uint timeout)
    {
        var info = new FlashWindowInfo
        {
            cbSize = (uint)Marshal.SizeOf<FlashWindowInfo>(),
            hwnd = handle,
            dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG,
            uCount = count,
            dwTimeout = timeout,
        };
        FlashWindowEx(ref info);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashWindowInfo
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, uint nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, int hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern uint LockSetForegroundWindow(uint uLockCode);

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FlashWindowInfo pwfi);
}
