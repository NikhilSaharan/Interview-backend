using System.Runtime.InteropServices;

namespace InterviewBackend.Services;

public interface IStealthWindowManager
{
    bool LaunchStealthWindow(string url = "http://localhost:5173/popup.html");
    bool IsStealthWindowOpen();
    void CloseStealthWindow();
}

public class StealthWindowManager : IStealthWindowManager
{
    private readonly ILogger<StealthWindowManager> _logger;

    public StealthWindowManager(ILogger<StealthWindowManager> logger)
    {
        _logger = logger;
    }

    public bool IsStealthWindowOpen()
    {
        return false;
    }

    public void CloseStealthWindow()
    {
    }

    public bool LaunchStealthWindow(string url = "http://localhost:5173/popup.html")
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                // On Windows: Launch native stealth app if present
                var stealthExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StealthApp.exe");
                if (File.Exists(stealthExe))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = stealthExe,
                        UseShellExecute = true
                    });
                    _logger.LogInformation("Launched Windows Native Stealth App: {Path}", stealthExe);
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not launch native stealth window process");
            }
        }
        else
        {
            _logger.LogInformation("Stealth Window Manager running on Linux/Docker container (headless mode)");
        }
        return false;
    }
}
