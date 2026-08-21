using System;
using System.Drawing;
using System.Windows.Forms;

namespace StealthApp;

public class ActivationForm : Form
{
    private readonly string _deviceId;
    private TextBox _keyInput;
    private Label _errorLabel;
    private Button _activateBtn;

    public ActivationForm()
    {
        _deviceId = HardwareFingerprint.GetDeviceId();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "🛡️ DSA Mentor — Device Activation";
        Width = 440;
        Height = 460;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(8, 12, 20);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        // Header Title
        var titleLabel = new Label
        {
            Text = "🔒 Device Activation Required",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            Location = new Point(24, 20),
            AutoSize = true
        };
        Controls.Add(titleLabel);

        // Subtitle
        var subtitleLabel = new Label
        {
            Text = "This app is hardware-locked to this laptop. Send your Device ID to the admin to get your License Key.",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, 52),
            Size = new Size(380, 36)
        };
        Controls.Add(subtitleLabel);

        // Device ID Group
        var devIdHeader = new Label
        {
            Text = "YOUR UNIQUE DEVICE ID:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 98),
            AutoSize = true
        };
        Controls.Add(devIdHeader);

        var devIdBox = new TextBox
        {
            Text = _deviceId,
            ReadOnly = true,
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(56, 189, 248),
            Location = new Point(24, 118),
            Size = new Size(270, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(devIdBox);

        var copyBtn = new Button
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
        copyBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        copyBtn.Click += (s, e) =>
        {
            Clipboard.SetText(_deviceId);
            copyBtn.Text = "✅ Copied!";
            copyBtn.BackColor = Color.FromArgb(16, 185, 129);
            var timer = new System.Windows.Forms.Timer { Interval = 1500 };
            timer.Tick += (ts, te) =>
            {
                copyBtn.Text = "📋 Copy ID";
                copyBtn.BackColor = Color.FromArgb(30, 41, 59);
                timer.Stop();
            };
            timer.Start();
        };
        Controls.Add(copyBtn);

        // License Key Group
        var keyHeader = new Label
        {
            Text = "ENTER LICENSE KEY:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 168),
            AutoSize = true
        };
        Controls.Add(keyHeader);

        _keyInput = new TextBox
        {
            PlaceholderText = "DSA-XXXX-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.White,
            Location = new Point(24, 188),
            Size = new Size(376, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        _keyInput.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                HandleActivation();
            }
        };
        Controls.Add(_keyInput);

        // Error Label
        _errorLabel = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(244, 63, 94),
            Location = new Point(24, 222),
            Size = new Size(376, 28),
            Visible = false
        };
        Controls.Add(_errorLabel);

        // Activate Button
        _activateBtn = new Button
        {
            Text = "🔓 Activate This Laptop",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(24, 258),
            Size = new Size(376, 42),
            Cursor = Cursors.Hand
        };
        _activateBtn.FlatAppearance.BorderSize = 0;
        _activateBtn.Click += (s, e) => HandleActivation();
        Controls.Add(_activateBtn);

        // Admin Link (For key generation)
        var adminLink = new LinkLabel
        {
            Text = "Admin Key Generator (PIN Required)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            LinkColor = Color.FromArgb(148, 163, 184),
            ActiveLinkColor = Color.FromArgb(129, 140, 248),
            Location = new Point(105, 330),
            AutoSize = true,
            Cursor = Cursors.Hand
        };
        adminLink.LinkClicked += (s, e) =>
        {
            using var adminForm = new AdminKeygenForm();
            adminForm.ShowDialog(this);
        };
        Controls.Add(adminLink);
    }

    private void HandleActivation()
    {
        string key = _keyInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            ShowError("Please enter your license key.");
            return;
        }

        if (LicenseManager.VerifyLicenseKey(_deviceId, key))
        {
            try
            {
                LicenseManager.SaveLicense(key);
                MessageBox.Show("✅ Device Activated Successfully!\n\nThis laptop is now permanently authorized.", "Activation Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                ShowError("Error saving license: " + ex.Message);
            }
        }
        else
        {
            ShowError("❌ Invalid Key! This license does NOT match this laptop.");
        }
    }

    private void ShowError(string msg)
    {
        _errorLabel.Text = msg;
        _errorLabel.Visible = true;
    }
}
