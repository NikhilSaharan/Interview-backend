using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

namespace InterviewBackend.Services;

public interface IStealthWindowManager
{
    bool LaunchStealthWindow(string url = "http://localhost:5173/popup.html");
    bool IsStealthWindowOpen();
    void CloseStealthWindow();
}

public class StealthWindowManager : IStealthWindowManager
{
    private static Form? _activeForm;
    private static Thread? _uiThread;
    private readonly ILogger<StealthWindowManager> _logger;

    // Win32 API to exclude window from screen capture (Zoom, Teams, Meet, OBS)
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    private const uint WDA_NONE = 0x00000000;
    private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011; // Windows 10 (2004+) & Windows 11

    public StealthWindowManager(ILogger<StealthWindowManager> logger)
    {
        _logger = logger;
    }

    public bool IsStealthWindowOpen()
    {
        return _activeForm != null && !_activeForm.IsDisposed && _activeForm.Visible;
    }

    public void CloseStealthWindow()
    {
        if (_activeForm != null && !_activeForm.IsDisposed)
        {
            _activeForm.Invoke(new Action(() => _activeForm.Close()));
            _activeForm = null;
        }
    }

    public bool LaunchStealthWindow(string url = "http://localhost:5173/popup.html")
    {
        if (IsStealthWindowOpen())
        {
            _activeForm?.Invoke(new Action(() =>
            {
                _activeForm.BringToFront();
                _activeForm.Focus();
            }));
            return true;
        }

        _uiThread = new Thread(() =>
        {
            try
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var form = new Form
                {
                    Text = "🛡️ DSA Mentor — Stealth Copilot (Invisible to Screen Share)",
                    Width = 480,
                    Height = 780,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(Screen.PrimaryScreen!.WorkingArea.Width - 500, 60),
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
                    // Apply OS-level capture exclusion
                    uint result = SetWindowDisplayAffinity(form.Handle, WDA_EXCLUDEFROMCAPTURE);
                    _logger.LogInformation("Applied WDA_EXCLUDEFROMCAPTURE to Stealth Window. Result: {Result}", result);
                };

                form.Shown += async (s, e) =>
                {
                    try
                    {
                        // Ensure capture exclusion is applied
                        SetWindowDisplayAffinity(form.Handle, WDA_EXCLUDEFROMCAPTURE);
                        
                        await webView.EnsureCoreWebView2Async();
                        webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                        webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
                        webView.Source = new Uri(url);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error initializing WebView2 in Stealth Window");
                    }
                };

                form.FormClosed += (s, e) =>
                {
                    _activeForm = null;
                };

                _activeForm = form;
                Application.Run(form);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to run Stealth Window Form");
            }
        });

        _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.IsBackground = true;
        _uiThread.Start();

        return true;
    }
}
