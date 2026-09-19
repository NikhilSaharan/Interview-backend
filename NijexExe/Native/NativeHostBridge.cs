using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NijexExe.Native;

/// <summary>
/// COM-visible bridge exposed directly to JavaScript via WebView2.CoreWebView2.AddHostObjectToScript.
/// Allows frontend JavaScript to trigger instant GDI screen capture, app exit, and minimize.
/// </summary>
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.AutoDual)]
public class NativeHostBridge
{
    private readonly Form _owner_form;

    public NativeHostBridge(Form ownerForm)
    {
        _owner_form = ownerForm;
    }

    /// <summary>
    /// Captures the primary display invisibly via Windows GDI CopyFromScreen API.
    /// Returns optimized JPEG data URL string.
    /// </summary>
    public string CaptureScreen()
    {
        return ScreenCaptureHelper.CaptureOptimizedScreen();
    }

    /// <summary>
    /// Cleanly closes and exits the entire application.
    /// </summary>
    public void CloseApp()
    {
        _owner_form.Invoke(new Action(() => Application.Exit()));
    }

    /// <summary>
    /// Minimizes the application window.
    /// </summary>
    public void MinimizeApp()
    {
        _owner_form.Invoke(new Action(() => _owner_form.WindowState = FormWindowState.Minimized));
    }
}
