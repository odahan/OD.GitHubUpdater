using System.Runtime.InteropServices;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Minimal Windows message for failures that happen after the host has closed. It uses the
/// system API directly, with no WPF or Windows Forms dependency, as required for the auxiliary
/// process. It is a no-op on other platforms and never throws.
/// </summary>
internal static class WindowsMessage
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    /// <summary>Shows a blocking error box. Safe to call on any thread of a Windows process.</summary>
    internal static void ShowError(string caption, string message)
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            MessageBoxW(IntPtr.Zero, message, caption, MbOk | MbIconError);
        }
        catch
        {
            // A missing or restricted desktop must not turn a diagnostic into a crash.
        }
    }
}
