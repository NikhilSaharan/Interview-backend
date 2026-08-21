using System;
using System.Runtime.InteropServices;

namespace NijexExe.Native;

/// <summary>
/// Win32 API interop for window capture exclusion (screen-share stealth mode).
/// </summary>
public static class WindowAffinity
{
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    /// <summary>
    /// Applies screen capture exclusion to the specified window handle.
    /// Prevents Zoom, Google Meet, Microsoft Teams, and OBS from capturing the window contents.
    /// </summary>
    public static bool EnableStealthMode(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return false;
        }

        uint result = SetWindowDisplayAffinity(windowHandle, WDA_EXCLUDEFROMCAPTURE);
        bool success = result != 0;
        return success;
    }
}
