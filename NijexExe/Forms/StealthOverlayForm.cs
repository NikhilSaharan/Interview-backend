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
using Microsoft.Web.WebView2.Core;
using System.IO;
using NijexExe.Licensing;
using NijexExe.Native;

namespace NijexExe.Forms;

/// <summary>
/// Main stealth overlay form hosting the web copilot.
/// Includes draggable top bar with Minimize / Close (X) buttons,
/// silent native GDI screen capture, Alt-Tab isolation, and Ctrl+Shift+Space toggle.
/// </summary>
public class StealthOverlayForm : Form
{
    
    

    // -- Win32 P/Invoke for smooth window drag, resize, and stealth --
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION        = 0x02;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_LAYERED    = 0x00080000;
    private const int WM_NCHITTEST     = 0x0084;
    private const int HTLEFT           = 10;
    private const int HTRIGHT          = 11;
    private const int HTTOP            = 12;
    private const int HTTOPLEFT        = 13;
    private const int HTTOPRIGHT       = 14;
    private const int HTBOTTOM         = 15;
    private const int HTBOTTOMLEFT     = 16;
    private const int HTBOTTOMRIGHT    = 17;
    private const int RESIZE_EDGE_GRIP   = 6;
    private const int RESIZE_CORNER_GRIP = 14;

    // -- Controls & Fields --
    private readonly string _target_url;
    private readonly Panel _top_bar;
    private readonly Button _btn_maximize;
    private readonly WebView2 _web_view;
    private readonly System.Windows.Forms.Timer _heartbeat_timer;
    private GlobalHotkey? _hotkey;
    private bool _is_revoked_handled = false;
    private bool _is_maximized = false;
    private Rectangle _saved_normal_bounds;


    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(6) };

    /// <summary>
    /// Initializes a new instance of the StealthOverlayForm class.
    /// </summary>
    public StealthOverlayForm(string targetUrl)
    {
        _target_url = targetUrl;

        // -- Window properties --
        Text              = "";                            // Empty title -> hidden from EnumWindows
        ShowInTaskbar     = false;                         // Hidden from taskbar
        FormBorderStyle   = FormBorderStyle.None;          // Borderless with custom top bar & edge resize
        Padding           = new Padding(5);                // Exposed 5px outer rim for OS edge/corner resize
        TopMost           = true;
        Width             = 480;
        Height            = 820;
        MinimumSize       = new Size(340, 420);
        StartPosition     = FormStartPosition.Manual;
        Location          = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 35);
        _saved_normal_bounds = new Rectangle(Location, Size);
        BackColor         = Color.FromArgb(15, 23, 42);
        ForeColor         = Color.White;
        AllowTransparency = true;
        Opacity           = 0.75; // Matches default 25% see-through & enables live OS opacity
        DoubleBuffered    = true;
        SetStyle(ControlStyles.ResizeRedraw, true);

        // -- Custom Top Draggable Bar (with Minimize, Maximize, and Close X) --
        _top_bar = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 32,
            BackColor = Color.FromArgb(11, 17, 30),
            Cursor    = Cursors.Default
        };
        _top_bar.MouseDown += _HandleTopBarMouseDown;

        // Discrete Drag Label on left
        var drag_label = new Label
        {
            Text      = ":::  NJ",
            Font      = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            ForeColor = Color.FromArgb(100, 116, 139),
            Location  = new Point(10, 7),
            AutoSize  = true,
            Cursor    = Cursors.Default
        };
        drag_label.MouseDown += _HandleTopBarMouseDown;
        _top_bar.Controls.Add(drag_label);

        // Close (X) Button
        var btn_close = new Button
        {
            Text      = "\u2715",
            Font      = new Font("Segoe UI", 10.0f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            BackColor = Color.Transparent,
            FlatStyle = FlatStyle.Flat,
            Size      = new Size(38, 32),
            Dock      = DockStyle.Right,
            Cursor    = Cursors.Default
        };
        btn_close.FlatAppearance.BorderSize = 0;
        btn_close.FlatAppearance.MouseOverBackColor = Color.FromArgb(225, 29, 72); // Red on hover
        btn_close.MouseEnter += (s, e) => btn_close.ForeColor = Color.White;
        btn_close.MouseLeave += (s, e) => btn_close.ForeColor = Color.FromArgb(148, 163, 184);
        btn_close.Click += (s, e) => Application.Exit();
        _top_bar.Controls.Add(btn_close);

        // Maximize / Restore Button
        _btn_maximize = new Button
        {
            Text      = "\u25A1",
            Font      = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            BackColor = Color.Transparent,
            FlatStyle = FlatStyle.Flat,
            Size      = new Size(36, 32),
            Dock      = DockStyle.Right,
            Cursor    = Cursors.Default
        };
        _btn_maximize.FlatAppearance.BorderSize = 0;
        _btn_maximize.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59);
        _btn_maximize.MouseEnter += (s, e) => _btn_maximize.ForeColor = Color.White;
        _btn_maximize.MouseLeave += (s, e) => _btn_maximize.ForeColor = Color.FromArgb(148, 163, 184);
        _btn_maximize.Click += (s, e) => _ToggleMaximize();
        _top_bar.Controls.Add(_btn_maximize);

        // Minimize (-) Button
        var btn_min = new Button
        {
            Text      = "\u2014",
            Font      = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184),
            BackColor = Color.Transparent,
            FlatStyle = FlatStyle.Flat,
            Size      = new Size(36, 32),
            Dock      = DockStyle.Right,
            Cursor    = Cursors.Default
        };
        btn_min.FlatAppearance.BorderSize = 0;
        btn_min.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59);
        btn_min.MouseEnter += (s, e) => btn_min.ForeColor = Color.White;
        btn_min.MouseLeave += (s, e) => btn_min.ForeColor = Color.FromArgb(148, 163, 184);
        btn_min.Click += (s, e) => WindowState = FormWindowState.Minimized;
        _top_bar.Controls.Add(btn_min);

        // -- WebView2 Browser --
        _web_view = new WebView2
        {
            Dock                   = DockStyle.Fill,
            BackColor              = Color.FromArgb(8, 12, 20),
            DefaultBackgroundColor = Color.FromArgb(8, 12, 20)
        };

        // Add controls to Form (WebView first, then top bar)
        Controls.Add(_web_view);
        Controls.Add(_top_bar);

        // -- Cloud heartbeat timer --
        _heartbeat_timer = new System.Windows.Forms.Timer { Interval = 120000 };
        _heartbeat_timer.Tick += (s, e) => Task.Run(_SendHeartbeatAsync);


        // -- Event wiring --
        HandleCreated += (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);
            _hotkey = new GlobalHotkey(Handle);
        };

        Shown += async (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);

            // Initial heartbeat + start timer
            _ = Task.Run(_SendHeartbeatAsync);
            _heartbeat_timer.Start();

            // Initialize WebView2 with microphone permissions and WebSpeech API support
            try
            {
                var envOptions = new CoreWebView2EnvironmentOptions
                {
                    AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required --use-fake-ui-for-media-stream --enable-features=msSpeechRecognition,SpeechRecognition,WebSpeechAPI --enable-speech-dispatcher"
                };
                var env = await CoreWebView2Environment.CreateAsync(null, null, envOptions);
                await _web_view.EnsureCoreWebView2Async(env);

                _web_view.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web_view.CoreWebView2.Settings.AreDevToolsEnabled = false;

                // Proactively grant Microphone permission in the profile for the target origin
                try
                {
                    string origin = new Uri(_target_url).GetLeftPart(UriPartial.Authority);
                    await _web_view.CoreWebView2.Profile.SetPermissionStateAsync(
                        CoreWebView2PermissionKind.Microphone,
                        origin,
                        CoreWebView2PermissionState.Allow
                    );
                }
                catch { }

                // Grant all requested permissions automatically (Microphone, Camera, Notifications, etc.)
                _web_view.CoreWebView2.PermissionRequested += (sender, args) =>
                {
                    args.State = CoreWebView2PermissionState.Allow;
                    args.SavesInProfile = true;
                    args.Handled = true;
                };

                // 0. Register direct COM-visible NativeHostBridge for instant synchronous/async screen capture
                _web_view.CoreWebView2.AddHostObjectToScript("nativeHost", new NativeHostBridge(this));

                // 1. Inject native desktop flag & override getDisplayMedia at DOM creation
                await _web_view.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                    window.__IS_NATIVE_DESKTOP_EXE__ = true;
                    if (navigator && navigator.mediaDevices) {
                        navigator.mediaDevices.getDisplayMedia = undefined;
                    }

                ");

                // 3. Native Message Bridge (Silent Screen Capture, Resize, Opacity & Window Commands)
                _web_view.CoreWebView2.WebMessageReceived += (sender, args) =>
                {
                    _HandleWebMessage(args);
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

    private void _HandleWebMessage(CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            using JsonDocument? doc = _ParseWebMessageDocument(args);
            if (doc == null || doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            var root = doc.RootElement;
            string? type = root.TryGetProperty("type", out var tProp) ? tProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(type))
            {
                return;
            }

            string? reqId = root.TryGetProperty("requestId", out var rProp) ? rProp.GetString() : null;

            switch (type)
            {
                case "NATIVE_SCREEN_CAPTURE_REQUEST":
                {
                    string base64 = ScreenCaptureHelper.CaptureOptimizedScreen();
                    var resp = new
                    {
                        type = "NATIVE_SCREEN_CAPTURE_RESPONSE",
                        requestId = reqId,
                        base64
                    };
                    _web_view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(resp));
                    break;
                }

                case "SET_WINDOW_OPACITY":
                {
                    double nextOpacity = Opacity;
                    if (root.TryGetProperty("transparency", out var trProp) && trProp.TryGetDouble(out double transp))
                    {
                        nextOpacity = Math.Clamp(1.0 - (transp / 100.0), 0.15, 1.0);
                    }
                    else if (root.TryGetProperty("opacity", out var opProp) && opProp.TryGetDouble(out double rawOp))
                    {
                        nextOpacity = Math.Clamp(rawOp, 0.15, 1.0);
                    }

                    Invoke(new Action(() =>
                    {
                        Opacity = nextOpacity;
                        WindowAffinity.EnableStealthMode(Handle);
                    }));
                    break;
                }

                case "START_WINDOW_RESIZE":
                {
                    int hitTest = HTBOTTOMRIGHT;
                    if (root.TryGetProperty("hitTest", out var htProp) && htProp.TryGetInt32(out int parsedHt))
                    {
                        if (parsedHt >= HTLEFT && parsedHt <= HTBOTTOMRIGHT)
                        {
                            hitTest = parsedHt;
                        }
                    }

                    Invoke(new Action(() =>
                    {
                        if (_is_maximized)
                        {
                            _ToggleMaximize();
                        }
                        ReleaseCapture();
                        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)hitTest, IntPtr.Zero);
                    }));
                    break;
                }

                case "RESIZE_APP_WINDOW":
                {
                    int targetW = Width;
                    int targetH = Height;
                    if (root.TryGetProperty("width", out var wProp) && wProp.TryGetInt32(out int w)) targetW = w;
                    if (root.TryGetProperty("height", out var hProp) && hProp.TryGetInt32(out int h)) targetH = h;

                    Invoke(new Action(() =>
                    {
                        if (_is_maximized)
                        {
                            _is_maximized = false;
                            _btn_maximize.Text = "\u25A1";
                        }

                        var workArea = Screen.FromHandle(Handle).WorkingArea;
                        int clampedW = Math.Clamp(targetW, MinimumSize.Width, workArea.Width);
                        int clampedH = Math.Clamp(targetH, MinimumSize.Height, workArea.Height);
                        Size = new Size(clampedW, clampedH);
                        _saved_normal_bounds = Bounds;
                    }));
                    break;
                }

                case "TOGGLE_MAXIMIZE_APP":
                    Invoke(new Action(_ToggleMaximize));
                    break;

                case "CLOSE_APP_REQUEST":
                    Invoke(new Action(Application.Exit));
                    break;

                case "MINIMIZE_APP_REQUEST":
                    Invoke(new Action(() => WindowState = FormWindowState.Minimized));
                    break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WebMessageReceived Error] {ex.Message}");
        }
    }

    private static JsonDocument? _ParseWebMessageDocument(CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            var doc = JsonDocument.Parse(args.WebMessageAsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                return doc;
            }
            if (doc.RootElement.ValueKind == JsonValueKind.String)
            {
                string? inner = doc.RootElement.GetString();
                doc.Dispose();
                if (!string.IsNullOrWhiteSpace(inner))
                {
                    return JsonDocument.Parse(inner);
                }
            }
            doc.Dispose();
        }
        catch { }

        try
        {
            string rawStr = args.TryGetWebMessageAsString();
            if (!string.IsNullOrWhiteSpace(rawStr))
            {
                return JsonDocument.Parse(rawStr);
            }
        }
        catch { }

        return null;
    }

    private void _ToggleMaximize()
    {
        var workArea = Screen.FromHandle(Handle).WorkingArea;
        if (!_is_maximized)
        {
            _saved_normal_bounds = Bounds;
            Padding = Padding.Empty;
            Bounds = workArea;
            _is_maximized = true;
            _btn_maximize.Text = "\u2752";
        }
        else
        {
            Padding = new Padding(5);
            Bounds = _saved_normal_bounds.Width >= MinimumSize.Width && _saved_normal_bounds.Height >= MinimumSize.Height
                ? _saved_normal_bounds
                : new Rectangle(workArea.Width - 500, 35, 480, 820);
            _is_maximized = false;
            _btn_maximize.Text = "\u25A1";
        }

        WindowAffinity.EnableStealthMode(Handle);
        if (_web_view.CoreWebView2 != null)
        {
            try
            {
                _web_view.CoreWebView2.PostWebMessageAsJson(
                    JsonSerializer.Serialize(new { type = "WINDOW_MAXIMIZED_STATE", maximized = _is_maximized })
                );
            }
            catch { }
        }
    }

    /// <summary>
    /// Handles mouse drag on the top title bar to move or double-click maximize the window smoothly.
    /// </summary>
    private void _HandleTopBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        if (e.Clicks >= 2)
        {
            _ToggleMaximize();
            return;
        }

        if (_is_maximized)
        {
            _ToggleMaximize();
        }

        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!_is_maximized && Padding.Left > 0)
        {
            using var pen = new Pen(Color.FromArgb(71, 85, 105), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    // -- Alt-Tab stealth: WS_EX_TOOLWINDOW & WS_EX_LAYERED --
    /// <summary>
    /// Applies WS_EX_TOOLWINDOW so the window is excluded from Alt-Tab
    /// and WS_EX_LAYERED so live transparency never recreates the HWND.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_LAYERED;
            return cp;
        }
    }

    // -- Global hotkey handler (Ctrl+Shift+Space) & border resize --
    /// <summary>
    /// Intercepts Windows messages to handle global hotkey and 8-direction edge/corner resizing.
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

        // Native 8-direction border & corner resize on the exposed 5px outer rim
        if (m.Msg == WM_NCHITTEST && !_is_maximized)
        {
            base.WndProc(ref m);

            long lParam = m.LParam.ToInt64();
            int screenX = unchecked((short)(lParam & 0xFFFF));
            int screenY = unchecked((short)((lParam >> 16) & 0xFFFF));
            Point cursorPos = PointToClient(new Point(screenX, screenY));

            bool atLeft   = cursorPos.X <= RESIZE_EDGE_GRIP;
            bool atRight  = cursorPos.X >= ClientSize.Width - RESIZE_EDGE_GRIP;
            bool atTop    = cursorPos.Y <= RESIZE_EDGE_GRIP;
            bool atBottom = cursorPos.Y >= ClientSize.Height - RESIZE_EDGE_GRIP;

            bool nearLeft   = cursorPos.X <= RESIZE_CORNER_GRIP;
            bool nearRight  = cursorPos.X >= ClientSize.Width - RESIZE_CORNER_GRIP;
            bool nearTop    = cursorPos.Y <= RESIZE_CORNER_GRIP;
            bool nearBottom = cursorPos.Y >= ClientSize.Height - RESIZE_CORNER_GRIP;

            if ((atTop && nearLeft) || (nearTop && atLeft))       { m.Result = (IntPtr)HTTOPLEFT; return; }
            if ((atTop && nearRight) || (nearTop && atRight))     { m.Result = (IntPtr)HTTOPRIGHT; return; }
            if ((atBottom && nearLeft) || (nearBottom && atLeft)) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
            if ((atBottom && nearRight) || (nearBottom && atRight)){ m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
            if (atLeft)   { m.Result = (IntPtr)HTLEFT; return; }
            if (atRight)  { m.Result = (IntPtr)HTRIGHT; return; }
            if (atTop)    { m.Result = (IntPtr)HTTOP; return; }
            if (atBottom) { m.Result = (IntPtr)HTBOTTOM; return; }
            return;
        }

        base.WndProc(ref m);
    }

    // -- Cloud heartbeat & remote revocation --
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
                            $"[ACCESS REVOKED]\n\nReason: {reason}\n\nThis application will now close.",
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



