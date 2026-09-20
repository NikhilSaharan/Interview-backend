using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NijexExe.Forms;

namespace NijexExe.Native;

/// <summary>
/// COM-visible bridge exposed directly to JavaScript via WebView2.CoreWebView2.AddHostObjectToScript.
/// Allows frontend JavaScript to trigger instant GDI screen capture, native speech, app exit, and minimize.
/// </summary>
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.AutoDual)]
public class NativeHostBridge
{
    private readonly StealthOverlayForm _owner_form;

    public NativeHostBridge(StealthOverlayForm ownerForm)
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
    /// Starts zero-latency native Windows SAPI speech dictation.
    /// </summary>
    public void StartSpeech()
    {
        _owner_form.StartSpeech();
    }

    /// <summary>
    /// Stops native Windows SAPI speech dictation.
    /// </summary>
    public void StopSpeech()
    {
        _owner_form.StopSpeech();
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
