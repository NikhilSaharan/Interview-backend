using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace StealthApp;

static class Program
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    // Production Live Frontend URL (Deployed on Vercel)
    private const string LIVE_FRONTEND_URL = "https://interview-frontend-swart.vercel.app/popup.html";

    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // 1. Admin Key Generator Mode
        if (args.Any(a => a.Equals("--admin", StringComparison.OrdinalIgnoreCase) || a.Equals("--keygen", StringComparison.OrdinalIgnoreCase)))
        {
            Application.Run(new AdminKeygenForm());
            return;
        }

        // 2. Hardware-Locked License Verification
        if (!LicenseManager.IsActivated(out string? errorReason))
        {
            if (!string.IsNullOrWhiteSpace(errorReason) && errorReason.Contains("REVOKED"))
            {
                MessageBox.Show(errorReason, "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using var activationDialog = new ActivationForm();
            if (activationDialog.ShowDialog() != DialogResult.OK)
            {
                return;
            }
        }

        // Target URL: Default to live Vercel popup, or override via argument/environment variable
        string targetUrl = LIVE_FRONTEND_URL;
        var urlArg = args.FirstOrDefault(a => a.StartsWith("http", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(urlArg))
        {
            targetUrl = urlArg.Trim();
        }
        else
        {
            string? envUrl = Environment.GetEnvironmentVariable("DSA_MENTOR_URL");
            if (!string.IsNullOrWhiteSpace(envUrl))
            {
                targetUrl = envUrl.Trim();
            }
        }

        // 3. Launch Translucent, Hardware-Protected Stealth Window
        var form = new Form
        {
            Text = "🛡️ DSA Mentor — Translucent Stealth Copilot (100% Invisible to Screen Share)",
            Width = 480,
            Height = 820,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 35),
            TopMost = true,
            ShowInTaskbar = true,
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.White,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimumSize = new Size(380, 500),
            Opacity = 0.90 // Translucent see-through window
        };

        var webView = new WebView2
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(8, 12, 20),
            DefaultBackgroundColor = Color.Transparent
        };

        form.Controls.Add(webView);

        form.HandleCreated += (s, e) =>
        {
            // Apply Windows OS level capture exclusion (100% invisible to Zoom, Teams, Meet, OBS)
            SetWindowDisplayAffinity(form.Handle, WDA_EXCLUDEFROMCAPTURE);
        };

        form.Shown += async (s, e) =>
        {
            SetWindowDisplayAffinity(form.Handle, WDA_EXCLUDEFROMCAPTURE);
            try
            {
                await webView.EnsureCoreWebView2Async();
                webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
                webView.Source = new Uri(targetUrl);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not connect to:\n{targetUrl}\n\nError: {ex.Message}", "DSA Mentor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        Application.Run(form);
    }
}
