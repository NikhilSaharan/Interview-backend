using System;
using System.Drawing;
using System.IO;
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
    /// Returns JPEG data URL string.
    /// </summary>
    public string CaptureScreen()
    {
        try
        {
            Rectangle bounds = Screen.PrimaryScreen?.Bounds ?? Screen.AllScreens[0].Bounds;
            using var bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }
            using var ms = new MemoryStream();
            bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NativeHostBridge.CaptureScreen Error] {ex.Message}");
            return string.Empty;
        }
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
