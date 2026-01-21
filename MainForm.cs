using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QibixResetTool
{
    public partial class MainForm : Form
    {
        private ComboBox deviceComboBox;
        private Button resetButton;
        private Label statusLabel;
        private CheckBox selfHealingCheckBox;
        private System.Windows.Forms.Timer selfHealingTimer;
        private System.Windows.Forms.Timer refreshTimer;
        private FileSystemWatcher fileWatcher;
        private bool isResetting = false;
        private DeviceInfo selectedDevice;

        public MainForm()
        {
            InitializeComponent();
            SetupFileWatcher();
            RefreshDeviceList();
        }

        private void InitializeComponent()
        {
            this.Text = "Qibix MDB Device Reset Tool";
            this.Size = new Size(400, 250);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;

            // Device dropdown
            var deviceLabel = new Label
            {
                Text = "Device:",
                Location = new Point(20, 20),
                Size = new Size(60, 20)
            };
            this.Controls.Add(deviceLabel);

            deviceComboBox = new ComboBox
            {
                Location = new Point(85, 18),
                Size = new Size(280, 25),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            deviceComboBox.SelectedIndexChanged += DeviceComboBox_SelectedIndexChanged;
            this.Controls.Add(deviceComboBox);

            // Reset button
            resetButton = new Button
            {
                Text = "Reset Device",
                Location = new Point(20, 60),
                Size = new Size(345, 35),
                Enabled = false
            };
            resetButton.Click += ResetButton_Click;
            this.Controls.Add(resetButton);

            // Status label
            statusLabel = new Label
            {
                Text = "Status: Ready",
                Location = new Point(20, 110),
                Size = new Size(345, 20)
            };
            this.Controls.Add(statusLabel);

            // Self-healing checkbox
            selfHealingCheckBox = new CheckBox
            {
                Text = "Enable self-healing",
                Location = new Point(20, 140),
                Size = new Size(200, 20)
            };
            selfHealingCheckBox.CheckedChanged += SelfHealingCheckBox_CheckedChanged;
            this.Controls.Add(selfHealingCheckBox);

            // Self-healing timer
            selfHealingTimer = new System.Windows.Forms.Timer
            {
                Interval = 60000 // 60 seconds
            };
            selfHealingTimer.Tick += SelfHealingTimer_Tick;

            // Refresh timer (to update device list periodically)
            refreshTimer = new System.Windows.Forms.Timer
            {
                Interval = 5000 // 5 seconds
            };
            refreshTimer.Tick += RefreshTimer_Tick;
            refreshTimer.Start();
        }

        private void DeviceComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (deviceComboBox.SelectedItem is DeviceInfo device)
            {
                selectedDevice = device;
                resetButton.Enabled = !isResetting && device != null;
                UpdateStatus($"Device selected: {device}");
            }
        }

        private async void ResetButton_Click(object sender, EventArgs e)
        {
            if (isResetting || selectedDevice == null)
                return;

            isResetting = true;
            resetButton.Enabled = false;
            deviceComboBox.Enabled = false;

            var progress = new Progress<string>(status => UpdateStatus(status));

            bool success = await DeviceManager.ResetDevice(selectedDevice, progress);

            isResetting = false;
            resetButton.Enabled = selectedDevice != null;
            deviceComboBox.Enabled = true;

            if (success)
            {
                // Refresh device list after reset
                await Task.Delay(2000);
                RefreshDeviceList();
            }
        }

        private void UpdateStatus(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string>(UpdateStatus), message);
                return;
            }

            statusLabel.Text = $"Status: {message}";
            Application.DoEvents();
        }

        private void RefreshDeviceList()
        {
            try
            {
                var devices = DeviceManager.GetQibixDevices();
                var currentSelection = deviceComboBox.SelectedItem as DeviceInfo;

                deviceComboBox.Items.Clear();
                foreach (var device in devices)
                {
                    deviceComboBox.Items.Add(device);
                }

                // Try to restore previous selection
                if (currentSelection != null)
                {
                    var match = devices.FirstOrDefault(d => d.InstanceId == currentSelection.InstanceId);
                    if (match != null)
                    {
                        deviceComboBox.SelectedItem = match;
                        selectedDevice = match;
                    }
                }

                // Auto-select if only one device
                if (deviceComboBox.Items.Count == 1)
                {
                    deviceComboBox.SelectedIndex = 0;
                }
                else if (deviceComboBox.Items.Count > 0 && deviceComboBox.SelectedIndex == -1)
                {
                    deviceComboBox.SelectedIndex = 0;
                }

                resetButton.Enabled = !isResetting && deviceComboBox.SelectedItem != null;
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error refreshing devices: {ex.Message}");
            }
        }

        private void RefreshTimer_Tick(object sender, EventArgs e)
        {
            if (!isResetting)
            {
                RefreshDeviceList();
            }
        }

        private void SelfHealingCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (selfHealingCheckBox.Checked)
            {
                selfHealingTimer.Start();
            }
            else
            {
                selfHealingTimer.Stop();
            }
        }

        private async void SelfHealingTimer_Tick(object sender, EventArgs e)
        {
            if (isResetting || selectedDevice == null)
                return;

            try
            {
                bool isEnabled = DeviceManager.IsDeviceEnabled(selectedDevice);
                if (!isEnabled)
                {
                    UpdateStatus("Device not responding, performing auto-reset...");
                    isResetting = true;
                    resetButton.Enabled = false;

                    var progress = new Progress<string>(status => UpdateStatus(status));
                    await DeviceManager.ResetDevice(selectedDevice, progress);

                    isResetting = false;
                    resetButton.Enabled = selectedDevice != null;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Self-healing error: {ex.Message}");
            }
        }

        private void SetupFileWatcher()
        {
            try
            {
                string watchPath = @"C:\Qibix";
                string watchFile = Path.Combine(watchPath, "reset.flag");

                // Create directory if it doesn't exist
                if (!Directory.Exists(watchPath))
                {
                    try
                    {
                        Directory.CreateDirectory(watchPath);
                    }
                    catch
                    {
                        // May fail if no permissions, that's okay
                    }
                }

                fileWatcher = new FileSystemWatcher(watchPath)
                {
                    Filter = "reset.flag",
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime
                };

                fileWatcher.Created += FileWatcher_Created;
                fileWatcher.EnableRaisingEvents = true;

                // Check if file already exists
                if (File.Exists(watchFile))
                {
                    Task.Run(async () => await HandleResetFile(watchFile));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"File watcher setup error: {ex.Message}");
            }
        }

        private void FileWatcher_Created(object sender, FileSystemEventArgs e)
        {
            Task.Run(async () => await HandleResetFile(e.FullPath));
        }

        private async Task HandleResetFile(string filePath)
        {
            // Wait a moment for file to be fully written
            await Task.Delay(500);

            try
            {
                if (File.Exists(filePath))
                {
                    if (InvokeRequired)
                    {
                        Invoke(new Action(async () => await PerformFileTriggeredReset(filePath)));
                    }
                    else
                    {
                        await PerformFileTriggeredReset(filePath);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error handling reset file: {ex.Message}");
            }
        }

        private async Task PerformFileTriggeredReset(string filePath)
        {
            if (isResetting || selectedDevice == null)
            {
                // Delete file even if we can't reset
                try { File.Delete(filePath); } catch { }
                return;
            }

            isResetting = true;
            resetButton.Enabled = false;
            deviceComboBox.Enabled = false;

            UpdateStatus("Remote trigger detected, resetting device...");

            var progress = new Progress<string>(status => UpdateStatus(status));
            await DeviceManager.ResetDevice(selectedDevice, progress);

            // Delete the trigger file
            try
            {
                File.Delete(filePath);
            }
            catch { }

            isResetting = false;
            resetButton.Enabled = selectedDevice != null;
            deviceComboBox.Enabled = true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            selfHealingTimer?.Stop();
            refreshTimer?.Stop();
            fileWatcher?.Dispose();
            base.OnFormClosing(e);
        }
    }
}
