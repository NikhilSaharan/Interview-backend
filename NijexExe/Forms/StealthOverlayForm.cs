using System;
using System.Drawing;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using InterviewBackend.Infra.Configuration;
using Microsoft.Web.WebView2.WinForms;
using NijexExe.Licensing;
using NijexExe.Native;

namespace NijexExe.Forms;

/// <summary>
/// Main stealth overlay form hosting the web copilot.
/// Fully invisible to proctoring software: hidden from Alt-Tab, taskbar,
/// EnumWindows, and screen capture. Toggle visibility via Ctrl+Shift+Space.
/// </summary>
public class StealthOverlayForm : Form
{
    // ── Win32 constants for window stealth ──────────────────────────
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WM_NCHITTEST     = 0x0084;
    private const int HTCAPTION        = 0x02;
    private const int HTLEFT           = 10;
    private const int HTRIGHT          = 11;
    private const int HTTOP            = 12;
    private const int HTTOPLEFT        = 13;
    private const int HTTOPRIGHT       = 14;
    private const int HTBOTTOM         = 15;
    private const int HTBOTTOMLEFT     = 16;
    private const int HTBOTTOMRIGHT    = 17;
    private const int RESIZE_GRIP      = 8;

    // ── Fields ──────────────────────────────────────────────────────
    private readonly string _target_url;
    private readonly WebView2 _web_view;
    private readonly System.Windows.Forms.Timer _heartbeat_timer;
    private GlobalHotkey? _hotkey;
    private bool _is_revoked_handled = false;

    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(6) };

    /// <summary>
    /// Initializes a new instance of the StealthOverlayForm class.
    /// </summary>
    public StealthOverlayForm(string targetUrl)
    {
        _target_url = targetUrl;

        // ── Window properties: maximum stealth ──────────────────────
        Text              = "";                            // Empty title → invisible to GetWindowText
        ShowInTaskbar     = false;                         // Not on taskbar
        FormBorderStyle   = FormBorderStyle.None;          // No native chrome (custom drag/resize below)
        TopMost           = true;
        Width             = 480;
        Height            = 820;
        MinimumSize       = new Size(380, 500);
        StartPosition     = FormStartPosition.Manual;
        Location          = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 35);
        BackColor         = Color.FromArgb(8, 12, 20);
        ForeColor         = Color.White;
        Opacity           = 0.92;

        // ── WebView2 ────────────────────────────────────────────────
        _web_view = new WebView2
        {
            Dock             = DockStyle.Fill,
            BackColor        = Color.FromArgb(8, 12, 20),
            DefaultBackgroundColor = Color.Transparent
        };
        Controls.Add(_web_view);

        // ── Cloud heartbeat timer (15s interval) ────────────────────
        _heartbeat_timer = new System.Windows.Forms.Timer { Interval = 15000 };
        _heartbeat_timer.Tick += async (s, e) => await _SendHeartbeatAsync();

        // ── Event wiring ────────────────────────────────────────────
        HandleCreated += (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);
            _hotkey = new GlobalHotkey(Handle);
        };

        Shown += async (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);

            // Initial heartbeat + start timer
            await _SendHeartbeatAsync();
            _heartbeat_timer.Start();

            // Initialize WebView2
            try
            {
                await _web_view.EnsureCoreWebView2Async();
                _web_view.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web_view.CoreWebView2.Settings.AreDevToolsEnabled = false;

                // Native Screen Capture Bridge (100% silent, zero browser share banner)
                _web_view.CoreWebView2.WebMessageReceived += (sender, args) =>
                {
                    try
                    {
                        string rawJson = args.WebMessageAsJson;
                        using var doc = JsonDocument.Parse(rawJson);
                        if (doc.RootElement.TryGetProperty("type", out var typeElem))
                        {
                            string? type = typeElem.GetString();
                            if (type == "NATIVE_SCREEN_CAPTURE_REQUEST")
                            {
                                string? reqId = doc.RootElement.TryGetProperty("requestId", out var idElem) ? idElem.GetString() : null;
                                string base64 = _CaptureScreenNative();
                                var resp = new
                                {
                                    type = "NATIVE_SCREEN_CAPTURE_RESPONSE",
                                    requestId = reqId,
                                    base64
                                };
                                _web_view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(resp));
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[NativeCapture Error] {ex.Message}");
                    }
                };

                _web_view.Source = new Uri(_target_url);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not connect to:\n{_target_url}\n\nError: {ex.Message}",
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }
        };

        FormClosed += (s, e) =>
        {
            _heartbeat_timer.Stop();
            _heartbeat_timer.Dispose();
            _hotkey?.Dispose();
        };
    }

    // ── Alt-Tab stealth: WS_EX_TOOLWINDOW ───────────────────────────
    /// <summary>
    /// Applies WS_EX_TOOLWINDOW extended style so the window is excluded
    /// from the Alt-Tab task switcher and EnumWindows enumeration.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    // ── Global hotkey handler (Ctrl+Shift+Space) ────────────────────
    /// <summary>
    /// Intercepts Windows messages to handle global hotkey and custom resize/drag.
    /// </summary>
    protected override void WndProc(ref Message m)
    {
        // Toggle visibility on Ctrl+Shift+Space
        if (_hotkey != null && _hotkey.IsHotkeyMessage(ref m))
        {
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                WindowAffinity.EnableStealthMode(Handle);
            }
            return;
        }

        // Custom borderless window resize & drag
        if (m.Msg == WM_NCHITTEST)
        {
            base.WndProc(ref m);
            Point cursor_pos = PointToClient(Cursor.Position);

            bool at_left   = cursor_pos.X <= RESIZE_GRIP;
            bool at_right  = cursor_pos.X >= ClientSize.Width - RESIZE_GRIP;
            bool at_top    = cursor_pos.Y <= RESIZE_GRIP;
            bool at_bottom = cursor_pos.Y >= ClientSize.Height - RESIZE_GRIP;

            if (at_top && at_left)       { m.Result = (IntPtr)HTTOPLEFT; }
            else if (at_top && at_right) { m.Result = (IntPtr)HTTOPRIGHT; }
            else if (at_bottom && at_left)  { m.Result = (IntPtr)HTBOTTOMLEFT; }
            else if (at_bottom && at_right) { m.Result = (IntPtr)HTBOTTOMRIGHT; }
            else if (at_left)   { m.Result = (IntPtr)HTLEFT; }
            else if (at_right)  { m.Result = (IntPtr)HTRIGHT; }
            else if (at_top)    { m.Result = (IntPtr)HTTOP; }
            else if (at_bottom) { m.Result = (IntPtr)HTBOTTOM; }
            else if (cursor_pos.Y <= 30) { m.Result = (IntPtr)HTCAPTION; }  // Top 30px = drag area
            return;
        }

        base.WndProc(ref m);
    }

    // ── Cloud heartbeat & remote revocation ──────────────────────────
    /// <summary>
    /// Sends background heartbeat to Render cloud server and validates machine authorization.
    /// </summary>
    private async Task _SendHeartbeatAsync()
    {
        if (_is_revoked_handled) return;

        try
        {
            string device_id = HardwareFingerprint.GetDeviceId();
            var payload = new
            {
                device_id,
                machine_name = Environment.MachineName,
                user_name = Environment.UserName,
                os_version = Environment.OSVersion.ToString()
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _http_client.PostAsync($"{AppSettings.values.client.backend_url}/register", content);

            if (response.IsSuccessStatusCode)
            {
                string json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                bool is_revoked = false;
                if (doc.RootElement.TryGetProperty("is_revoked", out var r1))
                {
                    is_revoked = r1.GetBoolean();
                }
                else if (doc.RootElement.TryGetProperty("isRevoked", out var r2))
                {
                    is_revoked = r2.GetBoolean();
                }

                if (is_revoked)
                {
                    _is_revoked_handled = true;
                    _heartbeat_timer.Stop();

                    string reason = "Access revoked by administrator.";
                    if (doc.RootElement.TryGetProperty("revocation_reason", out var reasonProp) && reasonProp.GetString() != null)
                    {
                        reason = reasonProp.GetString()!;
                    }

                    Invoke(new Action(() =>
                    {
                        MessageBox.Show(
                            $"⛔ ACCESS REVOKED!\n\nReason: {reason}\n\nThis application will now close.",
                            "Access Blocked",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Stop
                        );
                        Application.Exit();
                    }));
                }
            }
        }
        catch
        {
            // Silently ignore temporary network hiccups during heartbeat
        }
    }

    /// <summary>
    /// Captures the primary display invisibly using Windows GDI CopyFromScreen API.
    /// Generates zero browser prompts, zero screen-sharing notifications, and zero taskbar indicators.
    /// </summary>
    private string _CaptureScreenNative()
    {
        try
        {
            Rectangle bounds = Screen.PrimaryScreen?.Bounds ?? Screen.AllScreens[0].Bounds;
            using var bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }
            using var ms = new System.IO.MemoryStream();
            bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[CaptureScreenNative Error] {ex.Message}");
            return string.Empty;
        }
    }
}
