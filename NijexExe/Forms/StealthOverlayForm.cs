using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using NijexExe.Native;

namespace NijexExe.Forms;

/// <summary>
/// Main translucent, screen-share protected floating overlay form hosting the web copilot.
/// </summary>
public class StealthOverlayForm : Form
{
    private readonly string _target_url;
    private readonly WebView2 _web_view;

    /// <summary>
    /// Initializes a new instance of the StealthOverlayForm class.
    /// </summary>
    public StealthOverlayForm(string targetUrl)
    {
        _target_url = targetUrl;

        Text = "🛡️ Nijex AI — Translucent Stealth Copilot (100% Invisible to Screen Share)";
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

        HandleCreated += (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);
        };

        Shown += async (s, e) =>
        {
            WindowAffinity.EnableStealthMode(Handle);
            try
            {
                await _web_view.EnsureCoreWebView2Async();
                _web_view.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web_view.CoreWebView2.Settings.AreDevToolsEnabled = false;
                _web_view.Source = new Uri(_target_url);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not connect to:\n{_target_url}\n\nError: {ex.Message}", "Nijex AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
    }
}
