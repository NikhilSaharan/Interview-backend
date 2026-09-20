using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NijexExe.Forms;

namespace NijexExe.Native;

/// <summary>
/// COM-visible bridge exposed directly to JavaScript via WebView2.CoreWebView2.AddHostObjectToScript.
/// Allows frontend JavaScript to trigger instant GDI screen capture, local Whisper AI transcription, and window commands.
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
    /// Transcribes audio WAV bytes locally using high-accuracy embedded Whisper AI on CPU.
    /// </summary>
    public string TranscribeAudio(string base64Wav)
    {
        return _owner_form.TranscribeAudioLocally(base64Wav);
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
