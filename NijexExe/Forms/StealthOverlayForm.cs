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
    // -- Win32 P/Invoke for smooth window drag and stealth --
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION        = 0x02;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WM_NCHITTEST     = 0x0084;
    private const int HTLEFT           = 10;
    private const int HTRIGHT          = 11;
    private const int HTTOP            = 12;
    private const int HTTOPLEFT        = 13;
    private const int HTTOPRIGHT       = 14;
    private const int HTBOTTOM         = 15;
    private const int HTBOTTOMLEFT     = 16;
    private const int HTBOTTOMRIGHT    = 17;
    private const int RESIZE_GRIP      = 6;

    // -- Controls & Fields --
    private readonly string _target_url;
    private readonly Panel _top_bar;
    private readonly WebView2 _web_view;
    private readonly System.Windows.Forms.Timer _heartbeat_timer;
    private readonly NativeSpeechService _speech_service;
    private GlobalHotkey? _hotkey;
    private bool _is_revoked_handled = false;

    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(6) };

    /// <summary>
    /// Initializes a new instance of the StealthOverlayForm class.
    /// </summary>
    public StealthOverlayForm(string targetUrl)
    {
        _target_url = targetUrl;
        _speech_service = new NativeSpeechService(_OnSpeechResult, _OnSpeechError);

        // -- Window properties --
        Text              = "";                            // Empty title -> hidden from EnumWindows
        ShowInTaskbar     = false;                         // Hidden from taskbar
        FormBorderStyle   = FormBorderStyle.None;          // Borderless with custom top bar & resize
        TopMost           = true;
        Width             = 480;
        Height            = 820;
        MinimumSize       = new Size(360, 480);
        StartPosition     = FormStartPosition.Manual;
        Location          = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 35);
        BackColor         = Color.FromArgb(8, 12, 20);
        ForeColor         = Color.White;
        Opacity           = 1.0; // 1.0 enables full DirectComposition GPU acceleration (fixes lag)

        // -- Custom Top Draggable Bar (with Close X and Minimize) --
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
            ForeColor = Color.FromArgb(71, 85, 105),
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
                    AdditionalBrowserArguments = "--enable-features=SpeechRecognition,WebSpeechAPI --use-fake-ui-for-media-stream --enable-speech-dispatcher"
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

                // 1. Inject native desktop flag, media override, and native speech recognition polyfill at DOM creation
                await _web_view.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                    window.__IS_NATIVE_DESKTOP_EXE__ = true;
                    if (navigator && navigator.mediaDevices) {
                        navigator.mediaDevices.getDisplayMedia = undefined;
                    }

                    (function() {
                        class NativeSpeechRecognition {
                            constructor() {
                                this.continuous = true;
                                this.interimResults = true;
                                this.lang = 'en-US';
                                this.maxAlternatives = 1;
                                this.onstart = null;
                                this.onresult = null;
                                this.onerror = null;
                                this.onend = null;
                                this.grammars = null;
                                this._listening = false;

                                this._handler = (e) => {
                                    let data = e.data;
                                    if (typeof data === 'string') {
                                        try { data = JSON.parse(data); } catch(err) { return; }
                                    }
                                    if (!data || !this._listening) return;

                                    if (data.type === 'SPEECH_RECOGNITION_RESULT') {
                                        if (this.onresult && data.text) {
                                            const alt = { transcript: data.text, confidence: 0.95 };
                                            const resItem = [alt];
                                            resItem.isFinal = !!data.isFinal;
                                            const fakeEvent = {
                                                resultIndex: 0,
                                                results: [resItem]
                                            };
                                            try { this.onresult(fakeEvent); } catch(err) { }
                                        }
                                    } else if (data.type === 'SPEECH_RECOGNITION_ERROR') {
                                        if (this.onerror) {
                                            try { this.onerror({ error: data.error || 'audio-capture' }); } catch(err) { }
                                        }
                                    }
                                };
                            }

                            start() {
                                if (this._listening) return;
                                this._listening = true;
                                window.chrome.webview.addEventListener('message', this._handler);
                                window.chrome.webview.postMessage({ type: 'START_SPEECH_RECOGNITION' });
                                if (this.onstart) {
                                    setTimeout(() => {
                                        if (this._listening && this.onstart) {
                                            try { this.onstart(); } catch(err) { }
                                        }
                                    }, 50);
                                }
                            }

                            stop() {
                                if (!this._listening) return;
                                this._listening = false;
                                window.chrome.webview.postMessage({ type: 'STOP_SPEECH_RECOGNITION' });
                                window.chrome.webview.removeEventListener('message', this._handler);
                                if (this.onend) {
                                    setTimeout(() => {
                                        if (this.onend) {
                                            try { this.onend(); } catch(err) { }
                                        }
                                    }, 50);
                                }
                            }

                            abort() {
                                this.stop();
                            }
                        }

                        window.SpeechRecognition = NativeSpeechRecognition;
                        window.webkitSpeechRecognition = NativeSpeechRecognition;
                    })();
                ");

                // 3. Native Message Bridge (Silent Screen Capture, Window Commands & Speech Recognition)
                _web_view.CoreWebView2.WebMessageReceived += (sender, args) =>
                {
                    try
                    {
                        string? type = null;
                        string? reqId = null;

                        // 1. Try JSON parsing
                        try
                        {
                            using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                            if (doc.RootElement.ValueKind == JsonValueKind.Object)
                            {
                                if (doc.RootElement.TryGetProperty("type", out var tProp))
                                    type = tProp.GetString();
                                if (doc.RootElement.TryGetProperty("requestId", out var rProp))
                                    reqId = rProp.GetString();
                            }
                            else if (doc.RootElement.ValueKind == JsonValueKind.String)
                            {
                                using var innerDoc = JsonDocument.Parse(doc.RootElement.GetString()!);
                                if (innerDoc.RootElement.TryGetProperty("type", out var tProp))
                                    type = tProp.GetString();
                                if (innerDoc.RootElement.TryGetProperty("requestId", out var rProp))
                                    reqId = rProp.GetString();
                            }
                        }
                        catch { }

                        // 2. Try raw string parsing
                        if (string.IsNullOrEmpty(type))
                        {
                            try
                            {
                                string rawStr = args.TryGetWebMessageAsString();
                                if (!string.IsNullOrEmpty(rawStr))
                                {
                                    using var doc = JsonDocument.Parse(rawStr);
                                    if (doc.RootElement.TryGetProperty("type", out var tProp))
                                        type = tProp.GetString();
                                    if (doc.RootElement.TryGetProperty("requestId", out var rProp))
                                        reqId = rProp.GetString();
                                }
                            }
                            catch { }
                        }

                        if (type == "START_SPEECH_RECOGNITION")
                        {
                            _speech_service.Start();
                        }
                        else if (type == "STOP_SPEECH_RECOGNITION")
                        {
                            _speech_service.Stop();
                        }
                        else if (type == "NATIVE_SCREEN_CAPTURE_REQUEST")
                        {
                            string base64 = ScreenCaptureHelper.CaptureOptimizedScreen();
                            var resp = new
                            {
                                type = "NATIVE_SCREEN_CAPTURE_RESPONSE",
                                requestId = reqId,
                                base64
                            };
                            string jsonResp = JsonSerializer.Serialize(resp);
                            _web_view.CoreWebView2.PostWebMessageAsJson(jsonResp);
                        }
                        else if (type == "CLOSE_APP_REQUEST")
                        {
                            Invoke(new Action(() => Application.Exit()));
                        }
                        else if (type == "MINIMIZE_APP_REQUEST")
                        {
                            Invoke(new Action(() => WindowState = FormWindowState.Minimized));
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[WebMessageReceived Error] {ex.Message}");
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
            _speech_service.Dispose();
            _heartbeat_timer.Stop();
            _heartbeat_timer.Dispose();
            _hotkey?.Dispose();
        };
    }

    private void _OnSpeechResult(string text, bool isFinal)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => _OnSpeechResult(text, isFinal)));
            return;
        }

        try
        {
            var msg = new
            {
                type = "SPEECH_RECOGNITION_RESULT",
                text,
                isFinal
            };
            _web_view.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(msg));
        }
        catch { }
    }

    private void _OnSpeechError(string error)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => _OnSpeechError(error)));
            return;
        }

        try
        {
            var msg = new
            {
                type = "SPEECH_RECOGNITION_ERROR",
                error
            };
            _web_view.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(msg));
        }
        catch { }
    }

    /// <summary>
    /// Handles mouse drag on the top title bar to move the window smoothly.
    /// </summary>
    private void _HandleTopBarMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }
    }

    // -- Alt-Tab stealth: WS_EX_TOOLWINDOW --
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

    // -- Global hotkey handler (Ctrl+Shift+Space) & border resize --
    /// <summary>
    /// Intercepts Windows messages to handle global hotkey and edge resizing.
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



