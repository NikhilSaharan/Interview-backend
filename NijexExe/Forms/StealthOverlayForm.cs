using System;
using System.Drawing;
using System.Net.Http;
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
/// Main translucent, screen-share protected floating overlay form hosting the web copilot.
/// Includes background cloud heartbeat for real-time device monitoring and remote access revocation.
/// </summary>
public class StealthOverlayForm : Form
{
    private readonly string _target_url;
    private readonly WebView2 _web_view;
    private readonly System.Windows.Forms.Timer _heartbeat_timer;
    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(6) };
    private bool _is_revoked_handled = false;

    /// <summary>
    /// Initializes a new instance of the StealthOverlayForm class.
    /// </summary>
    public StealthOverlayForm(string targetUrl)
    {
        _target_url = targetUrl;

        Text = "NJ Stealth";
        Width = 480;
        Height = 820;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 35);
        TopMost = true;
        ShowInTaskbar = true;
        BackColor = Color.FromArgb(8, 12, 20);
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(380, 500);
        Opacity = 0.90;

        _web_view = new WebView2
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(8, 12, 20),
            DefaultBackgroundColor = Color.Transparent
        };

        Controls.Add(_web_view);

        // Configure periodic cloud heartbeat every 15 seconds
        _heartbeat_timer = new System.Windows.Forms.Timer
        {
            Interval = 15000
        };
        _heartbeat_timer.Tick += async (s, e) => await _SendHeartbeatAsync();

        HandleCreated += (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);
        };

        Shown += async (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);

            // 1. Send initial heartbeat immediately
            await _SendHeartbeatAsync();
            _heartbeat_timer.Start();

            // 2. Initialize WebView2
            try
            {
                await _web_view.EnsureCoreWebView2Async();
                _web_view.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web_view.CoreWebView2.Settings.AreDevToolsEnabled = false;
                _web_view.Source = new Uri(_target_url);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not connect to:\n{_target_url}\n\nError: {ex.Message}", "NJ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        FormClosed += (s, e) =>
        {
            _heartbeat_timer.Stop();
            _heartbeat_timer.Dispose();
        };
    }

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
                            "NJ — Access Blocked",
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
}
