using System.Runtime.InteropServices;

namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Minimal Windows message for auxiliary update outcomes. It uses the
/// system API directly, with no WPF or Windows Forms dependency, as required for the auxiliary
/// process. It is a no-op on other platforms and never throws.
/// </summary>
internal static class WindowsMessage
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;
    private const uint MbIconInformation = 0x00000040;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    /// <summary>Shows a blocking Windows dialog. Safe to call on any thread of a Windows process.</summary>
    internal static void Show(string caption, string message, bool isError)
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            MessageBoxW(IntPtr.Zero, message, caption, MbOk | (isError ? MbIconError : MbIconInformation));
        }
        catch
        {
            // A missing or restricted desktop must not turn a diagnostic into a crash.
        }
    }
}
