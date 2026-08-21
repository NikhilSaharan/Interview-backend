using System;
using System.Drawing;
using System.Windows.Forms;
using NijexExe.Licensing;

namespace NijexExe.Forms;

/// <summary>
/// Hardware license activation modal for unregistered machines.
/// </summary>
public class ActivationForm : Form
{
    private readonly string _device_id;
    private TextBox _key_input = null!;
    private Label _error_label = null!;
    private Button _activate_btn = null!;

    public ActivationForm(string? initialError = null)
    {
        _device_id = HardwareFingerprint.GetDeviceId();
        _InitializeComponent(initialError);
    }

    private void _InitializeComponent(string? initialError)
    {
        Text = "🛡️ Nijex AI — Device Activation";
        Width = 440;
        Height = 460;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(8, 12, 20);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        var title_label = new Label
        {
            Text = "🔒 Device Activation Required",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            Location = new Point(24, 20),
            AutoSize = true
        };
        Controls.Add(title_label);

        var subtitle_label = new Label
        {
            Text = "This laptop is not authorized to run Nijex AI.\nPlease provide your unique Device ID to the Administrator.",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, 52),
            Size = new Size(376, 36)
        };
        Controls.Add(subtitle_label);

        var dev_header = new Label
        {
            Text = "YOUR HARDWARE DEVICE ID:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 98),
            AutoSize = true
        };
        Controls.Add(dev_header);

        var dev_box = new TextBox
        {
            Text = _device_id,
            ReadOnly = true,
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(52, 211, 153),
            Location = new Point(24, 118),
            Size = new Size(270, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(dev_box);

        var copy_btn = new Button
        {
            Text = "📋 Copy ID",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(302, 117),
            Size = new Size(98, 29),
            Cursor = Cursors.Hand
        };
        copy_btn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        copy_btn.Click += (s, e) =>
        {
            Clipboard.SetText(_device_id);
            copy_btn.Text = "✅ Copied!";
            var timer = new System.Windows.Forms.Timer { Interval = 1500 };
            timer.Tick += (ts, te) =>
            {
                copy_btn.Text = "📋 Copy ID";
                timer.Stop();
            };
            timer.Start();
        };
        Controls.Add(copy_btn);

        var key_header = new Label
        {
            Text = "ENTER LICENSE KEY:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 168),
            AutoSize = true
        };
        Controls.Add(key_header);

        _key_input = new TextBox
        {
            PlaceholderText = "NIJEX-XXXX-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.White,
            Location = new Point(24, 188),
            Size = new Size(376, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        _key_input.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                _HandleActivation();
            }
        };
        Controls.Add(_key_input);

        _error_label = new Label
        {
            Text = initialError ?? "",
            ForeColor = Color.FromArgb(244, 63, 94),
            Font = new Font("Segoe UI", 8.5f),
            Location = new Point(24, 226),
            Size = new Size(376, 40)
        };
        Controls.Add(_error_label);

        _activate_btn = new Button
        {
            Text = "⚡ Activate Machine",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(24, 276),
            Size = new Size(376, 42),
            Cursor = Cursors.Hand
        };
        _activate_btn.FlatAppearance.BorderSize = 0;
        _activate_btn.Click += (s, e) => _HandleActivation();
        Controls.Add(_activate_btn);

        var close_btn = new Button
        {
            Text = "Exit",
            Font = new Font("Segoe UI", 8.8f),
            BackColor = Color.Transparent,
            ForeColor = Color.FromArgb(148, 163, 184),
            FlatStyle = FlatStyle.Flat,
            Location = new Point(24, 330),
            Size = new Size(376, 30),
            Cursor = Cursors.Hand
        };
        close_btn.FlatAppearance.BorderSize = 0;
        close_btn.Click += (s, e) => Application.Exit();
        Controls.Add(close_btn);
    }

    private async void _HandleActivation()
    {
        string key = _key_input.Text.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            _error_label.Text = "Please enter a valid license key.";
            return;
        }

        _activate_btn.Enabled = false;
        _error_label.ForeColor = Color.FromArgb(148, 163, 184);
        _error_label.Text = "⏳ Verifying license key with cloud server...";

        bool success = await LicenseManager.VerifyAndActivateLicenseOnlineAsync(key);
        if (success)
        {
            MessageBox.Show(
                "✅ License activated successfully!\n\nNijex AI Copilot will now launch.",
                "Activation Success",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            _activate_btn.Enabled = true;
            _error_label.ForeColor = Color.FromArgb(244, 63, 94);
            _error_label.Text = "❌ Invalid License Key! Verification denied by cloud server.";
        }
    }
}
