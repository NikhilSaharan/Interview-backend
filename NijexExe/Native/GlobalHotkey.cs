using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NijexExe.Native;

/// <summary>
/// System-wide global hotkey registration using Win32 RegisterHotKey API.
/// Works even when the application window is not focused or is hidden.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // Modifier key constants
    private const uint MOD_CTRL  = 0x0002;
    private const uint MOD_SHIFT = 0x0004;

    private readonly IntPtr _owner_handle;
    private readonly int _hotkey_id;
    private bool _is_disposed;

    /// <summary>
    /// Registers Ctrl+Shift+Space as a global system hotkey bound to the specified window.
    /// </summary>
    public GlobalHotkey(IntPtr ownerHandle, int hotkeyId = 9000)
    {
        _owner_handle = ownerHandle;
        _hotkey_id = hotkeyId;

        // Ctrl + Shift + Space (VK_SPACE = 0x20)
        bool registered = RegisterHotKey(_owner_handle, _hotkey_id, MOD_CTRL | MOD_SHIFT, 0x20);
        if (!registered)
        {
            System.Diagnostics.Debug.WriteLine($"[GlobalHotkey] Failed to register Ctrl+Shift+Space (id={_hotkey_id})");
        }
    }

    /// <summary>
    /// Checks whether the given Windows message is this hotkey firing.
    /// Call this from the owning Form's WndProc override.
    /// </summary>
    public bool IsHotkeyMessage(ref Message m)
    {
        return m.Msg == WM_HOTKEY && m.WParam.ToInt32() == _hotkey_id;
    }

    /// <summary>
    /// Unregisters the hotkey and releases the system-wide binding.
    /// </summary>
    public void Dispose()
    {
        if (!_is_disposed)
        {
            UnregisterHotKey(_owner_handle, _hotkey_id);
            _is_disposed = true;
        }
    }
}
