using System;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using InterviewBackend.Infra.Configuration;
using NijexExe.Licensing;

namespace NijexExe.Forms;

/// <summary>
/// Master administrative control panel for generating machine licenses and monitoring connected laptops.
/// </summary>
public class AdminManagerForm : Form
{
    private static readonly HttpClient _http_client = new() { Timeout = TimeSpan.FromSeconds(10) };

    private TextBox _pin_input = null!;
    private TextBox _device_id_input = null!;
    private TextBox _output_key_box = null!;
    private Label _status_label = null!;
    private Button _copy_btn = null!;
    private DataGridView _devices_grid = null!;
    private Button _generate_btn = null!;
    private Button _refresh_devices_btn = null!;
    private Button _revoke_btn = null!;
    private Button _restore_btn = null!;
    private Label _devices_status_label = null!;

    public AdminManagerForm(string? prefillDeviceId = null)
    {
        _InitializeComponent(prefillDeviceId);
    }

    private void _InitializeComponent(string? prefillDeviceId)
    {
        Text = "👑 Nijex AI — Master Admin & Device Manager";
        Width = 760;
        Height = 680;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        // Header Title
        var header = new Label
        {
            Text = "👑 Nijex AI Admin & Device Manager",
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 16),
            AutoSize = true
        };
        Controls.Add(header);

        // Master PIN Input
        var pin_label = new Label
        {
            Text = "MASTER ADMIN PIN:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(129, 140, 248),
            Location = new Point(24, 48),
            AutoSize = true
        };
        Controls.Add(pin_label);

        _pin_input = new TextBox
        {
            Font = new Font("Consolas", 11f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.FromArgb(251, 191, 36),
            Location = new Point(24, 68),
            Size = new Size(180, 26),
            BorderStyle = BorderStyle.FixedSingle,
            PasswordChar = '•'
        };
        Controls.Add(_pin_input);

        // Target Device ID Input
        var dev_label = new Label
        {
            Text = "TARGET DEVICE ID (FROM CANDIDATE):",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(220, 48),
            AutoSize = true
        };
        Controls.Add(dev_label);

        _device_id_input = new TextBox
        {
            Text = prefillDeviceId ?? "",
            PlaceholderText = "DEV-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 11f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            Location = new Point(220, 68),
            Size = new Size(330, 26),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_device_id_input);

        _generate_btn = new Button
        {
            Text = "🔑 Generate Key",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(79, 70, 229),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(565, 66),
            Size = new Size(155, 29),
            Cursor = Cursors.Hand
        };
        _generate_btn.FlatAppearance.BorderSize = 0;
        _generate_btn.Click += (s, e) => _HandleKeyGeneration();
        Controls.Add(_generate_btn);

        // Generated Key Output
        var out_label = new Label
        {
            Text = "GENERATED LICENSE KEY:",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, 108),
            AutoSize = true
        };
        Controls.Add(out_label);

        _output_key_box = new TextBox
        {
            ReadOnly = true,
            PlaceholderText = "NIJEX-XXXX-XXXX-XXXX-XXXX",
            Font = new Font("Consolas", 12f, FontStyle.Bold),
            BackColor = Color.FromArgb(8, 12, 20),
            ForeColor = Color.FromArgb(52, 211, 153),
            Location = new Point(24, 128),
            Size = new Size(526, 29),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_output_key_box);

        _copy_btn = new Button
        {
            Text = "📋 Copy Key",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(565, 127),
            Size = new Size(155, 30),
            Cursor = Cursors.Hand,
            Enabled = false
        };
        _copy_btn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        _copy_btn.Click += (s, e) =>
        {
            if (!string.IsNullOrWhiteSpace(_output_key_box.Text))
            {
                Clipboard.SetText(_output_key_box.Text);
                _copy_btn.Text = "✅ Key Copied!";
                var timer = new System.Windows.Forms.Timer { Interval = 1500 };
                timer.Tick += (ts, te) =>
                {
                    _copy_btn.Text = "📋 Copy Key";
                    timer.Stop();
                };
                timer.Start();
            }
        };
        Controls.Add(_copy_btn);

        _status_label = new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(244, 63, 94),
            Location = new Point(24, 164),
            Size = new Size(696, 20)
        };
        Controls.Add(_status_label);

        // Divider Line
        var divider = new Panel
        {
            BackColor = Color.FromArgb(51, 65, 85),
            Location = new Point(24, 192),
            Size = new Size(696, 1)
        };
        Controls.Add(divider);

        // Section 2: Connected Laptops & Access Control Table
        var devices_header = new Label
        {
            Text = "💻 AUTHORIZED LAPTOPS & REMOTE ACCESS CONTROL",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(241, 245, 249),
            Location = new Point(24, 206),
            AutoSize = true
        };
        Controls.Add(devices_header);

        _refresh_devices_btn = new Button
        {
            Text = "🔄 Refresh Laptops List",
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(550, 202),
            Size = new Size(170, 28),
            Cursor = Cursors.Hand
        };
        _refresh_devices_btn.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
        _refresh_devices_btn.Click += async (s, e) => await _FetchDevicesListAsync();
        Controls.Add(_refresh_devices_btn);

        // DataGridView for devices
        _devices_grid = new DataGridView
        {
            Location = new Point(24, 238),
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

        _devices_grid.DefaultCellStyle.BackColor = Color.FromArgb(15, 23, 42);
        _devices_grid.DefaultCellStyle.ForeColor = Color.White;
        _devices_grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(79, 70, 229);
        _devices_grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _devices_grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
        _devices_grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
        _devices_grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _devices_grid.EnableHeadersVisualStyles = false;

        _devices_grid.Columns.Add("DeviceId", "Device ID");
        _devices_grid.Columns.Add("MachineName", "Machine / Laptop");
        _devices_grid.Columns.Add("UserName", "OS User");
        _devices_grid.Columns.Add("LastSeen", "Last Seen");
        _devices_grid.Columns.Add("Status", "Access Status");

        _devices_grid.Columns["DeviceId"].FillWeight = 120;
        _devices_grid.Columns["MachineName"].FillWeight = 110;
        _devices_grid.Columns["UserName"].FillWeight = 80;
        _devices_grid.Columns["LastSeen"].FillWeight = 90;
        _devices_grid.Columns["Status"].FillWeight = 80;

        _devices_grid.SelectionChanged += (s, e) =>
        {
            bool hasSelection = _devices_grid.SelectedRows.Count > 0;
            _revoke_btn.Enabled = hasSelection;
            _restore_btn.Enabled = hasSelection;

            if (hasSelection)
            {
                string? devId = _devices_grid.SelectedRows[0].Cells["DeviceId"].Value?.ToString();
                if (!string.IsNullOrWhiteSpace(devId))
                {
                    _device_id_input.Text = devId;
                }
            }
        };
        Controls.Add(_devices_grid);

        // Revoke & Restore Action Buttons
        _revoke_btn = new Button
        {
            Text = "🚫 REVOKE Access (Block)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(159, 18, 57),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(24, 532),
            Size = new Size(230, 36),
            Cursor = Cursors.Hand,
            Enabled = false
        };
        _revoke_btn.FlatAppearance.BorderSize = 0;
        _revoke_btn.Click += async (s, e) => await _HandleToggleAccessAsync(isRevoked: true);
        Controls.Add(_revoke_btn);

        _restore_btn = new Button
        {
            Text = "✅ RESTORE Access (Unblock)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(6, 95, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = new Point(265, 532),
            Size = new Size(230, 36),
            Cursor = Cursors.Hand,
            Enabled = false
        };
        _restore_btn.FlatAppearance.BorderSize = 0;
        _restore_btn.Click += async (s, e) => await _HandleToggleAccessAsync(isRevoked: false);
        Controls.Add(_restore_btn);

        _devices_status_label = new Label
        {
            Text = "ℹ️ Enter Master PIN and click 'Refresh' to inspect connected laptops.",
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, 580),
            Size = new Size(696, 24)
        };
        Controls.Add(_devices_status_label);
    }

    private async void _HandleKeyGeneration()
    {
        string pin = _pin_input.Text.Trim();
        string device_id = _device_id_input.Text.Trim();

        _status_label.Text = "";

        if (string.IsNullOrWhiteSpace(pin))
        {
            _status_label.Text = "❌ Master PIN is required.";
            return;
        }

        if (string.IsNullOrWhiteSpace(device_id))
        {
            _status_label.Text = "❌ Target Device ID is required.";
            return;
        }

        try
        {
            _generate_btn.Enabled = false;
            _status_label.ForeColor = Color.FromArgb(148, 163, 184);
            _status_label.Text = "⏳ Contacting Render cloud server...";

            string key = await LicenseManager.GenerateLicenseKeyOnlineAsync(device_id, pin);
            _output_key_box.Text = key;
            _copy_btn.Enabled = true;
            _status_label.ForeColor = Color.FromArgb(52, 211, 153);
            _status_label.Text = "✅ License Key generated successfully from Render Cloud!";
        }
        catch (Exception ex)
        {
            _status_label.ForeColor = Color.FromArgb(244, 63, 94);
            _status_label.Text = "❌ " + ex.Message;
        }
        finally
        {
            _generate_btn.Enabled = true;
        }
    }

    private async Task _FetchDevicesListAsync()
    {
        string pin = _pin_input.Text.Trim();
        if (string.IsNullOrWhiteSpace(pin))
        {
            _devices_status_label.Text = "⚠️ Please enter your Master PIN above first.";
            _devices_status_label.ForeColor = Color.FromArgb(244, 63, 94);
            return;
        }

        _refresh_devices_btn.Enabled = false;
        _refresh_devices_btn.Text = "⌛ Loading...";
        _devices_status_label.Text = "Connecting to cloud backend...";
        _devices_status_label.ForeColor = Color.FromArgb(148, 163, 184);

        try
        {
            string url = $"{AppSettings.values.client.backend_url}/list?pin={Uri.EscapeDataString(pin)}";
            var res = await _http_client.GetAsync(url);
            if (!res.IsSuccessStatusCode)
            {
                _devices_status_label.Text = "❌ Unauthorized: Master PIN is incorrect.";
                _devices_status_label.ForeColor = Color.FromArgb(244, 63, 94);
                return;
            }

            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            _devices_grid.Rows.Clear();
            int count = 0;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string devId = item.GetProperty("device_id").GetString() ?? "";
                string machine = item.GetProperty("machine_name").GetString() ?? "";
                string user = item.GetProperty("user_name").GetString() ?? "";
                string lastSeen = item.GetProperty("last_seen_at").GetDateTime().ToLocalTime().ToString("MMM dd, HH:mm");
                bool isRevoked = item.GetProperty("is_revoked").GetBoolean();

                string statusText = isRevoked ? "🔴 REVOKED" : "🟢 ACTIVE";
                int rowIndex = _devices_grid.Rows.Add(devId, machine, user, lastSeen, statusText);

                if (isRevoked)
                {
                    _devices_grid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(244, 63, 94);
                }
                else
                {
                    _devices_grid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(52, 211, 153);
                }
                count++;
            }

            _devices_status_label.Text = $"✅ Successfully loaded {count} registered laptop(s).";
            _devices_status_label.ForeColor = Color.FromArgb(52, 211, 153);
        }
        catch (Exception ex)
        {
            _devices_status_label.Text = "Connection Error: " + ex.Message;
            _devices_status_label.ForeColor = Color.FromArgb(244, 63, 94);
        }
        finally
        {
            _refresh_devices_btn.Enabled = true;
            _refresh_devices_btn.Text = "🔄 Refresh Laptops List";
        }
    }

    private async Task _HandleToggleAccessAsync(bool isRevoked)
    {
        string pin = _pin_input.Text.Trim();
        if (string.IsNullOrWhiteSpace(pin))
        {
            MessageBox.Show("Please enter your Master PIN.", "PIN Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_devices_grid.SelectedRows.Count == 0)
        {
            MessageBox.Show("Please select a laptop from the table first.", "Select Laptop", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string device_id = _devices_grid.SelectedRows[0].Cells["DeviceId"].Value?.ToString() ?? "";
        string machine_name = _devices_grid.SelectedRows[0].Cells["MachineName"].Value?.ToString() ?? "";

        string action_name = isRevoked ? "REVOKE (Block)" : "RESTORE (Unblock)";
        var confirm = MessageBox.Show(
            $"Are you sure you want to {action_name} access for:\n\nDevice: {device_id}\nLaptop: {machine_name}?",
            $"Confirm {action_name}",
            MessageBoxButtons.YesNo,
            isRevoked ? MessageBoxIcon.Warning : MessageBoxIcon.Question
        );

        if (confirm != DialogResult.Yes) return;

        try
        {
            var req_body = JsonSerializer.Serialize(new
            {
                pin,
                device_id,
                is_revoked = isRevoked,
                reason = isRevoked ? "Access revoked by Administrator" : null
            });
            var content = new StringContent(req_body, Encoding.UTF8, "application/json");
            var res = await _http_client.PostAsync($"{AppSettings.values.client.backend_url}/toggle-access", content);

            if (res.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    isRevoked 
                        ? $"🔴 Access REVOKED for {machine_name}!\n\nThis laptop will be blocked immediately." 
                        : $"🟢 Access RESTORED for {machine_name}!",
                    "Status Updated",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                await _FetchDevicesListAsync();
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
}
