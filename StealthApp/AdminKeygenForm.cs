using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StealthApp;

public class AdminKeygenForm : Form
{
    private TextBox _pinInput;
    private TextBox _deviceIdInput;
    private TextBox _outputKeyBox;
    private Label _statusLabel;
    private Button _copyBtn;
    private DataGridView _devicesGrid;
    private Button _refreshDevicesBtn;
    private Button _revokeBtn;
    private Button _restoreBtn;
    private Label _devicesStatusLabel;
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(10) };

    public AdminKeygenForm(string? prefillDeviceId = null)
    {
        InitializeComponent(prefillDeviceId);
    }

    private void InitializeComponent(string? prefillDeviceId)
    {
        Text = "👑 DSA Mentor — Master Admin & Device Manager";
        Width = 760;
        Height = 680;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        // Header Title
        var titleLabel = new Label
        {
            Text = "👑 DSA Mentor Admin & Device Manager",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            Location = new Point(24, 16),
            AutoSize = true
        };
        Controls.Add(titleLabel);

        // Master PIN Input
        var pinLabel = new Label
        {
            Text = "MASTER ADMIN PIN:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 52),
            AutoSize = true
        };
        Controls.Add(pinLabel);

        _pinInput = new TextBox
        {
            UseSystemPasswordChar = true,
            PlaceholderText = "••••••••",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.White,
            Location = new Point(24, 72),
            Size = new Size(220, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_pinInput);

        // Target Device ID Input
        var devLabel = new Label
        {
            Text = "TARGET USER'S DEVICE ID:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(260, 52),
            AutoSize = true
        };
        Controls.Add(devLabel);

        _deviceIdInput = new TextBox
        {
            Text = prefillDeviceId ?? "",
            PlaceholderText = "DEV-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.FromArgb(56, 189, 248),
            Location = new Point(260, 72),
            Size = new Size(320, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_deviceIdInput);

        // Generate Button
        var genBtn = new Button
        {
            Text = "⚡ Generate Key",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(99, 102, 241),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(590, 71),
            Size = new Size(130, 30),
            Cursor = Cursors.Hand
        };
        genBtn.FlatAppearance.BorderSize = 0;
        genBtn.Click += (s, e) => HandleGenerate();
        Controls.Add(genBtn);

        // Output Key Group
        var outLabel = new Label
        {
            Text = "GENERATED LICENSE KEY:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(52, 211, 153),
            Location = new Point(24, 114),
            AutoSize = true
        };
        Controls.Add(outLabel);

        _outputKeyBox = new TextBox
        {
            ReadOnly = true,
            PlaceholderText = "DSA-XXXX-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 11.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.FromArgb(52, 211, 153),
            Location = new Point(24, 134),
            Size = new Size(556, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_outputKeyBox);

        _copyBtn = new Button
        {
            Text = "📋 Copy Key",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(590, 133),
            Size = new Size(130, 30),
            Enabled = false,
            Cursor = Cursors.Hand
        };
        _copyBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        _copyBtn.Click += (s, e) =>
        {
            if (!string.IsNullOrWhiteSpace(_outputKeyBox.Text))
            {
                Clipboard.SetText(_outputKeyBox.Text);
                _copyBtn.Text = "✅ Copied!";
                _copyBtn.BackColor = Color.FromArgb(16, 185, 129);
                var timer = new System.Windows.Forms.Timer { Interval = 1500 };
                timer.Tick += (ts, te) =>
                {
                    _copyBtn.Text = "📋 Copy Key";
                    _copyBtn.BackColor = Color.FromArgb(30, 41, 59);
                    timer.Stop();
                };
                timer.Start();
            }
        };
        Controls.Add(_copyBtn);

        // Status Label for Keygen
        _statusLabel = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(244, 63, 94),
            Location = new Point(24, 168),
            Size = new Size(696, 20),
            Visible = false
        };
        Controls.Add(_statusLabel);

        // Divider
        var divider = new Panel
        {
            BackColor = Color.FromArgb(51, 65, 85),
            Location = new Point(24, 196),
            Size = new Size(696, 1)
        };
        Controls.Add(divider);

        // =====================================================================
        // Section 2: Connected Laptops & Access Control Table
        // =====================================================================

        var devicesHeader = new Label
        {
            Text = "💻 AUTHORIZED LAPTOPS & REMOTE ACCESS CONTROL",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            Location = new Point(24, 210),
            AutoSize = true
        };
        Controls.Add(devicesHeader);

        _refreshDevicesBtn = new Button
        {
            Text = "🔄 Refresh Laptops List",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(550, 206),
            Size = new Size(170, 28),
            Cursor = Cursors.Hand
        };
        _refreshDevicesBtn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        _refreshDevicesBtn.Click += async (s, e) => await FetchDevicesListAsync();
        Controls.Add(_refreshDevicesBtn);

        // DataGridView for devices
        _devicesGrid = new DataGridView
        {
            Location = new Point(24, 242),
            Size = new Size(696, 280),
            BackgroundColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.White,
            GridColor = Color.FromArgb(30, 41, 59),
            BorderStyle = BorderStyle.FixedSingle,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };

        _devicesGrid.DefaultCellStyle.BackColor = Color.FromArgb(15, 23, 42);
        _devicesGrid.DefaultCellStyle.ForeColor = Color.White;
        _devicesGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(79, 70, 229);
        _devicesGrid.DefaultCellStyle.SelectionForeColor = Color.White;
        _devicesGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
        _devicesGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
        _devicesGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _devicesGrid.EnableHeadersVisualStyles = false;

        _devicesGrid.Columns.Add("DeviceId", "Device ID");
        _devicesGrid.Columns.Add("MachineName", "Laptop Name");
        _devicesGrid.Columns.Add("UserName", "User");
        _devicesGrid.Columns.Add("LastSeen", "Last Active");
        _devicesGrid.Columns.Add("Status", "Status");

        _devicesGrid.SelectionChanged += (s, e) =>
        {
            if (_devicesGrid.SelectedRows.Count > 0)
            {
                var row = _devicesGrid.SelectedRows[0];
                _deviceIdInput.Text = row.Cells["DeviceId"].Value?.ToString() ?? "";
            }
        };

        Controls.Add(_devicesGrid);

        // Revoke Access Button
        _revokeBtn = new Button
        {
            Text = "🔴 Revoke Access (Block Laptop)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(225, 29, 72),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(24, 534),
            Size = new Size(260, 36),
            Cursor = Cursors.Hand
        };
        _revokeBtn.FlatAppearance.BorderSize = 0;
        _revokeBtn.Click += async (s, e) => await HandleToggleAccessAsync(isRevoked: true);
        Controls.Add(_revokeBtn);

        // Restore Access Button
        _restoreBtn = new Button
        {
            Text = "🟢 Restore Access (Unblock)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(296, 534),
            Size = new Size(240, 36),
            Cursor = Cursors.Hand
        };
        _restoreBtn.FlatAppearance.BorderSize = 0;
        _restoreBtn.Click += async (s, e) => await HandleToggleAccessAsync(isRevoked: false);
        Controls.Add(_restoreBtn);

        // Devices Status Label
        _devicesStatusLabel = new Label
        {
            Text = "Enter PIN and click 'Refresh Laptops List' to view all authorized machines.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, 580),
            Size = new Size(696, 24)
        };
        Controls.Add(_devicesStatusLabel);
    }

    private void HandleGenerate()
    {
        string pin = _pinInput.Text.Trim();
        string devId = _deviceIdInput.Text.Trim();

        if (string.IsNullOrWhiteSpace(pin))
        {
            ShowKeygenError("Please enter your Master PIN.");
            return;
        }

        if (string.IsNullOrWhiteSpace(devId))
        {
            ShowKeygenError("Please enter the user's Device ID.");
            return;
        }

        try
        {
            string licenseKey = LicenseManager.GenerateLicenseKey(devId, pin);
            _outputKeyBox.Text = licenseKey;
            _copyBtn.Enabled = true;
            _statusLabel.Text = "✅ License Key generated successfully!";
            _statusLabel.ForeColor = Color.FromArgb(52, 211, 153);
            _statusLabel.Visible = true;
        }
        catch (UnauthorizedAccessException)
        {
            ShowKeygenError("❌ Incorrect Master PIN! Access Denied.");
            _outputKeyBox.Text = "";
            _copyBtn.Enabled = false;
        }
        catch (Exception ex)
        {
            ShowKeygenError("Error: " + ex.Message);
        }
    }

    private async Task FetchDevicesListAsync()
    {
        string pin = _pinInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(pin))
        {
            _devicesStatusLabel.Text = "⚠️ Please enter your Master PIN above first.";
            _devicesStatusLabel.ForeColor = Color.FromArgb(244, 63, 94);
            return;
        }

        _refreshDevicesBtn.Enabled = false;
        _refreshDevicesBtn.Text = "⌛ Loading...";
        _devicesStatusLabel.Text = "Connecting to cloud backend...";
        _devicesStatusLabel.ForeColor = Color.FromArgb(148, 163, 184);

        try
        {
            string url = $"{LicenseManager.API_BASE_URL}/devices/admin-list?pin={Uri.EscapeDataString(pin)}";
            var res = await _httpClient.GetAsync(url);
            if (!res.IsSuccessStatusCode)
            {
                _devicesStatusLabel.Text = "❌ Unauthorized: Master PIN is incorrect.";
                _devicesStatusLabel.ForeColor = Color.FromArgb(244, 63, 94);
                return;
            }

            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            _devicesGrid.Rows.Clear();
            int count = 0;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string devId = item.GetProperty("deviceId").GetString() ?? "";
                string machine = item.GetProperty("machineName").GetString() ?? "";
                string user = item.GetProperty("userName").GetString() ?? "";
                string lastSeen = item.GetProperty("lastSeenAt").GetDateTime().ToLocalTime().ToString("MMM dd, HH:mm");
                bool isRevoked = item.GetProperty("isRevoked").GetBoolean();

                string statusText = isRevoked ? "🔴 REVOKED" : "🟢 ACTIVE";
                int rowIndex = _devicesGrid.Rows.Add(devId, machine, user, lastSeen, statusText);

                if (isRevoked)
                {
                    _devicesGrid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(244, 63, 94);
                }
                else
                {
                    _devicesGrid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(52, 211, 153);
                }
                count++;
            }

            _devicesStatusLabel.Text = $"✅ Successfully loaded {count} registered laptop(s).";
            _devicesStatusLabel.ForeColor = Color.FromArgb(52, 211, 153);
        }
        catch (Exception ex)
        {
            _devicesStatusLabel.Text = "Connection Error: " + ex.Message;
            _devicesStatusLabel.ForeColor = Color.FromArgb(244, 63, 94);
        }
        finally
        {
            _refreshDevicesBtn.Enabled = true;
            _refreshDevicesBtn.Text = "🔄 Refresh Laptops List";
        }
    }

    private async Task HandleToggleAccessAsync(bool isRevoked)
    {
        string pin = _pinInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(pin))
        {
            MessageBox.Show("Please enter your Master PIN.", "PIN Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_devicesGrid.SelectedRows.Count == 0)
        {
            MessageBox.Show("Please select a laptop from the table first.", "Select Laptop", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string deviceId = _devicesGrid.SelectedRows[0].Cells["DeviceId"].Value?.ToString() ?? "";
        string machineName = _devicesGrid.SelectedRows[0].Cells["MachineName"].Value?.ToString() ?? "";

        string actionName = isRevoked ? "REVOKE (Block)" : "RESTORE (Unblock)";
        var confirm = MessageBox.Show(
            $"Are you sure you want to {actionName} access for:\n\nDevice: {deviceId}\nLaptop: {machineName}?",
            $"Confirm {actionName}",
            MessageBoxButtons.YesNo,
            isRevoked ? MessageBoxIcon.Warning : MessageBoxIcon.Question
        );

        if (confirm != DialogResult.Yes) return;

        try
        {
            var reqBody = JsonSerializer.Serialize(new
            {
                pin,
                deviceId,
                isRevoked,
                reason = isRevoked ? "Access revoked by Administrator" : null
            });
            var content = new StringContent(reqBody, Encoding.UTF8, "application/json");
            var res = await _httpClient.PostAsync($"{LicenseManager.API_BASE_URL}/devices/admin-toggle-access", content);

            if (res.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    isRevoked 
                        ? $"🔴 Access REVOKED for {machineName}!\n\nThis laptop will be blocked immediately." 
                        : $"🟢 Access RESTORED for {machineName}!",
                    "Status Updated",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                await FetchDevicesListAsync();
            }
            else
            {
                MessageBox.Show("Failed to update status. Please check your Master PIN.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Network Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowKeygenError(string msg)
    {
        _statusLabel.Text = msg;
        _statusLabel.ForeColor = Color.FromArgb(244, 63, 94);
        _statusLabel.Visible = true;
    }
}
