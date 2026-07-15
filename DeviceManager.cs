using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace QibixResetTool
{
    public class DeviceInfo
    {
        public string InstanceId { get; set; }
        public string Description { get; set; }
        public string ComPort { get; set; }
        public string HardwareId { get; set; }
        public string Status { get; set; }
        public string Vid { get; set; }
        public string Pid { get; set; }

        public override string ToString()
        {
            if (!string.IsNullOrEmpty(ComPort))
                return $"{Description} ({ComPort})";
            return Description;
        }
    }

    public class DeviceManager
    {
        // Default Qibix MDB-USB VID/PID combinations (used as fallback if config file not found)
        // VID: 0x16D0 (Qibixx)
        // PID: 0x0BD7 (MDB-USB interface)
        // Format: "VID_XXXX&PID_YYYY" or just VID for vendor-only matching
        private static readonly string[] DEFAULT_VID_PID_PATTERNS = new string[]
        {
            "VID_16D0&PID_0BD7"  // Qibixx MDB-USB interface
        };

        private static string[] _qibixVidPidPatterns = null;
        private static AppConfig _config = null;

        private const int RESET_WAIT_SECONDS = 5;

        /// <summary>
        /// Initialize DeviceManager by loading configuration
        /// </summary>
        static DeviceManager()
        {
            LoadConfiguration();
        }

        /// <summary>
        /// Loads VID/PID patterns from configuration file
        /// </summary>
        private static void LoadConfiguration()
        {
            try
            {
                _config = AppConfig.Load();
                if (_config != null && _config.VidPidPatterns != null && _config.VidPidPatterns.Count > 0)
                {
                    _qibixVidPidPatterns = _config.VidPidPatterns.ToArray();
                    Logger.LogInfo($"Loaded {_qibixVidPidPatterns.Length} VID/PID pattern(s) from configuration");
                }
                else
                {
                    _qibixVidPidPatterns = DEFAULT_VID_PID_PATTERNS;
                    Logger.LogWarning("Using default VID/PID patterns (configuration file not found or empty)");
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error loading configuration: {ex.Message}");
                _qibixVidPidPatterns = DEFAULT_VID_PID_PATTERNS;
                Logger.LogWarning("Using default VID/PID patterns due to configuration error");
            }
        }

        /// <summary>
        /// Gets the current VID/PID patterns (from config or defaults)
        /// </summary>
        private static string[] QIBIX_VID_PID_PATTERNS
        {
            get
            {
                if (_qibixVidPidPatterns == null)
                {
                    LoadConfiguration();
                }
                return _qibixVidPidPatterns ?? DEFAULT_VID_PID_PATTERNS;
            }
        }

        /// <summary>
        /// Extracts VID (Vendor ID) from Hardware ID string
        /// Hardware ID format: USB\VID_1234&PID_5678 or similar
        /// </summary>
        private static string ExtractVid(string hardwareId)
        {
            if (string.IsNullOrEmpty(hardwareId))
                return null;

            int vidIndex = hardwareId.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
            if (vidIndex < 0)
                return null;

            int start = vidIndex + 4; // After "VID_"
            int end = hardwareId.IndexOf('&', start);
            if (end < 0)
                end = hardwareId.IndexOf('\\', start);
            if (end < 0)
                end = hardwareId.Length;

            if (end > start && end - start == 4) // VID is always 4 hex digits
            {
                return hardwareId.Substring(start, 4).ToUpperInvariant();
            }

            return null;
        }

        /// <summary>
        /// Extracts PID (Product ID) from Hardware ID string
        /// Hardware ID format: USB\VID_1234&PID_5678 or similar
        /// </summary>
        private static string ExtractPid(string hardwareId)
        {
            if (string.IsNullOrEmpty(hardwareId))
                return null;

            int pidIndex = hardwareId.IndexOf("PID_", StringComparison.OrdinalIgnoreCase);
            if (pidIndex < 0)
                return null;

            int start = pidIndex + 4; // After "PID_"
            int end = hardwareId.IndexOf('&', start);
            if (end < 0)
                end = hardwareId.IndexOf('\\', start);
            if (end < 0)
                end = hardwareId.Length;

            if (end > start && end - start == 4) // PID is always 4 hex digits
            {
                return hardwareId.Substring(start, 4).ToUpperInvariant();
            }

            return null;
        }

        /// <summary>
        /// Checks if a device matches Qibix VID/PID patterns
        /// Only validates by VID/PID - no fallback methods
        /// </summary>
        private static bool IsQibixDevice(DeviceInfo device)
        {
            if (device == null || string.IsNullOrEmpty(device.HardwareId))
                return false;

            string vid = device.Vid;
            string pid = device.Pid;

            // Validate against configured VID/PID patterns
            if (QIBIX_VID_PID_PATTERNS.Length == 0)
            {
                Logger.LogError("QIBIX_VID_PID_PATTERNS is not configured. No devices will be detected.");
                return false;
            }

            foreach (var pattern in QIBIX_VID_PID_PATTERNS)
            {
                // Match full VID&PID pattern (format: "VID_XXXX&PID_YYYY")
                if (pattern.Contains("&") && pattern.Contains("VID_") && pattern.Contains("PID_"))
                {
                    string patternVid = ExtractVid(pattern);
                    string patternPid = ExtractPid(pattern);

                    if (patternVid != null && patternPid != null &&
                        vid != null && pid != null &&
                        vid.Equals(patternVid, StringComparison.OrdinalIgnoreCase) &&
                        pid.Equals(patternPid, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                // Match VID only pattern (format: "VID_XXXX")
                else if (pattern.StartsWith("VID_", StringComparison.OrdinalIgnoreCase) && !pattern.Contains("&"))
                {
                    string patternVid = pattern.Substring(4).Trim();
                    if (vid != null && vid.Equals(patternVid, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static List<DeviceInfo> GetComPortDevices()
        {
            var devices = new List<DeviceInfo>();

            try
            {
                // Query for COM port devices
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_PnPEntity WHERE PNPClass = 'Ports'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        try
                        {
                            var deviceId = obj["PNPDeviceID"]?.ToString() ?? "";
                            var description = obj["Name"]?.ToString() ?? "Unknown Device";
                            var status = obj["Status"]?.ToString() ?? "Unknown";

                            // Extract COM port from name
                            string comPort = null;
                            if (description.Contains("(COM"))
                            {
                                int start = description.IndexOf("(COM");
                                int end = description.IndexOf(")", start);
                                if (end > start)
                                {
                                    comPort = description.Substring(start + 1, end - start - 1);
                                }
                            }

                            // Get Hardware ID
                            string hardwareId = "";
                            if (obj["HardwareID"] != null)
                            {
                                var hwIds = (string[])obj["HardwareID"];
                                if (hwIds != null && hwIds.Length > 0)
                                {
                                    hardwareId = hwIds[0];
                                }
                            }

                            // Extract VID and PID from Hardware ID
                            string vid = ExtractVid(hardwareId);
                            string pid = ExtractPid(hardwareId);

                            devices.Add(new DeviceInfo
                            {
                                InstanceId = deviceId,
                                Description = description,
                                ComPort = comPort,
                                HardwareId = hardwareId,
                                Status = status,
                                Vid = vid,
                                Pid = pid
                            });
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError($"Error processing device: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error enumerating devices: {ex.Message}");
            }

            return devices.OrderBy(d => d.ComPort).ToList();
        }

        public static List<DeviceInfo> GetQibixDevices()
        {
            var allDevices = GetComPortDevices();

            // Filter for Qibix devices using VID/PID identification only
            // Returns only devices that match the configured VID/PID patterns
            var qibixDevices = allDevices.Where(IsQibixDevice).ToList();

            // Validate that patterns are configured
            if (QIBIX_VID_PID_PATTERNS.Length == 0)
            {
                Logger.LogError("QIBIX_VID_PID_PATTERNS is not configured. No Qibix devices will be detected.");
                return new List<DeviceInfo>(); // Return empty list instead of all devices
            }

            Logger.LogDebug($"Found {qibixDevices.Count} Qibix device(s) matching VID/PID patterns");

            return qibixDevices;
        }

        public static async Task<bool> ResetDevice(DeviceInfo device, IProgress<string> progress = null)
        {
            if (device == null || string.IsNullOrEmpty(device.InstanceId))
            {
                Logger.LogError("ResetDevice called with null or invalid device");
                return false;
            }

            Logger.LogInfo($"Starting device reset: {device.Description} ({device.ComPort}) - VID:{device.Vid} PID:{device.Pid}");

            try
            {
                progress?.Report("Disabling device...");
                Logger.LogDebug("Disabling device...");

                // Disable device
                if (!DisableDevice(device.InstanceId))
                {
                    Logger.LogError("Failed to disable device");
                    progress?.Report("Failed to disable device");
                    return false;
                }

                Logger.LogInfo($"Device disabled, waiting {RESET_WAIT_SECONDS} seconds...");
                progress?.Report($"Waiting {RESET_WAIT_SECONDS} seconds...");
                await Task.Delay(TimeSpan.FromSeconds(RESET_WAIT_SECONDS));

                progress?.Report("Enabling device...");
                Logger.LogDebug("Enabling device...");

                // Enable device
                if (!EnableDevice(device.InstanceId))
                {
                    Logger.LogError("Failed to enable device");
                    progress?.Report("Failed to enable device");
                    return false;
                }

                Logger.LogInfo("Device reset completed successfully");
                progress?.Report("Device reset complete");
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Device reset error: {ex.Message}");
                progress?.Report($"Error: {ex.Message}");
                return false;
            }
        }

        public static bool IsDeviceEnabled(DeviceInfo device)
        {
            if (device == null || string.IsNullOrEmpty(device.InstanceId))
                return false;

            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID = '{device.InstanceId.Replace("\\", "\\\\")}'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        var status = obj["Status"]?.ToString() ?? "";
                        return status.Equals("OK", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error checking device enabled state: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Checks if device exists and is accessible
        /// Returns true if device exists, false if missing or in error state
        /// </summary>
        public static bool IsDevicePresent(DeviceInfo device)
        {
            if (device == null || string.IsNullOrEmpty(device.InstanceId))
                return false;

            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID = '{device.InstanceId.Replace("\\", "\\\\")}'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        var status = obj["Status"]?.ToString() ?? "";
                        // Device exists if we can query it, even if status is not OK
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error checking device presence: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// Checks if device is in an error state (missing, disabled, or error status)
        /// </summary>
        public static bool IsDeviceInErrorState(DeviceInfo device)
        {
            if (device == null || string.IsNullOrEmpty(device.InstanceId))
                return true; // Missing device is an error state

            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID = '{device.InstanceId.Replace("\\", "\\\\")}'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        var status = obj["Status"]?.ToString() ?? "";
                        // Error state if status is not "OK"
                        return !status.Equals("OK", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error checking device error state: {ex.Message}");
            }

            // If we can't query the device, it's considered in error state
            return true;
        }

        private static bool DisableDevice(string instanceId)
        {
            return SetDeviceState(instanceId, false);
        }

        private static bool EnableDevice(string instanceId)
        {
            return SetDeviceState(instanceId, true);
        }

        private static bool SetDeviceState(string instanceId, bool enable)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    $"SELECT * FROM Win32_PnPEntity WHERE PNPDeviceID = '{instanceId.Replace("\\", "\\\\")}'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        if (enable)
                        {
                            var result = obj.InvokeMethod("Enable", null);
                            return result != null && (uint)result == 0;
                        }
                        else
                        {
                            var result = obj.InvokeMethod("Disable", null);
                            return result != null && (uint)result == 0;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error setting device state: {ex.Message}");
                return false;
            }

            return false;
        }
    }
}
