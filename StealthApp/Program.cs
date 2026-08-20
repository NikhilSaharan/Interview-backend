using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace StealthApp;

static class Program
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var form = new Form
        {
            Text = "🛡️ DSA Mentor — Stealth Copilot (100% Invisible to Screen Share)",
            Width = 480,
            Height = 800,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 40),
            TopMost = true,
            ShowInTaskbar = true,
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.White,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimumSize = new Size(380, 500)
        };

        var webView = new WebView2
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(8, 12, 20)
        };

        form.Controls.Add(webView);

        form.HandleCreated += (s, e) =>
        {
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
                webView.Source = new Uri("http://localhost:5173/popup.html");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Please ensure frontend is running at http://localhost:5173\n\nError: " + ex.Message, "DSA Mentor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        Application.Run(form);
    }
}
