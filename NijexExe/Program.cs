using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using InterviewBackend.Infra.Configuration;
using NijexExe.Forms;
using NijexExe.Licensing;

namespace NijexExe;

/// <summary>
/// Application entry point for Nijex Desktop Stealth Client.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 1. Initialize Strongly-Typed Configuration & Windows Forms environment
        AppSettings.Init();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // 2. Admin & Device Management Mode (via filename or --admin argument)
        string process_name = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
        bool is_admin_mode = process_name.Contains("Admin", StringComparison.OrdinalIgnoreCase)
            || args.Any(a => a.Equals("--admin", StringComparison.OrdinalIgnoreCase) || a.Equals("--keygen", StringComparison.OrdinalIgnoreCase));

        if (is_admin_mode)
        {
            Application.Run(new AdminManagerForm());
            return;
        }

        // 3. Hardware-Locked License Verification
        if (!LicenseManager.IsActivated(out string? error_reason))
        {
            if (!string.IsNullOrWhiteSpace(error_reason) && error_reason.Contains("REVOKED"))
            {
                MessageBox.Show(
                    "ACCESS HAS BEEN REVOKED BY THE ADMINISTRATOR!\n\nReason: {error_reason}\n\nContact the Administrator to restore machine access.",
                    "Access Blocked",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Stop
                );
                return;
            }

            var activation_form = new ActivationForm(error_reason);
            if (activation_form.ShowDialog() != DialogResult.OK)
            {
                return;
            }
        }

        // 4. Resolve Target Frontend URL from configuration, arguments, or environment (Hosted Vercel URL)
        string target_url = AppSettings.values.client.frontend_url;
        string? url_arg = args.FirstOrDefault(a => a.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("file://", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(url_arg))
        {
            target_url = url_arg.Trim();
        }
        else
        {
            string? env_url = Environment.GetEnvironmentVariable("NIJEX_APP_URL");
            if (!string.IsNullOrWhiteSpace(env_url))
            {
                target_url = env_url.Trim();
            }
            else
            {
                // Smart fallback: If local popup.html exists right next to exe, use file:// protocol
                string local_popup = Path.Combine(AppContext.BaseDirectory, "popup.html");
                if (File.Exists(local_popup))
                {
                    target_url = new Uri(local_popup).AbsoluteUri;
                }
            }
        }

        // 5. Launch Translucent, Screen-Share Protected Stealth Window
        var overlay_form = new StealthOverlayForm(target_url);
        Application.Run(overlay_form);
    }
}
