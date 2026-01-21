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

        public override string ToString()
        {
            if (!string.IsNullOrEmpty(ComPort))
                return $"{Description} ({ComPort})";
            return Description;
        }
    }

    public class DeviceManager
    {
        private const string QIBIX_VID_PID_PATTERN = "VID_"; // We'll search for Qibix devices
        private const int RESET_WAIT_SECONDS = 5;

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

                            devices.Add(new DeviceInfo
                            {
                                InstanceId = deviceId,
                                Description = description,
                                ComPort = comPort,
                                HardwareId = hardwareId,
                                Status = status
                            });
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error enumerating devices: {ex.Message}");
            }

            return devices.OrderBy(d => d.ComPort).ToList();
        }

        public static List<DeviceInfo> GetQibixDevices()
        {
            var allDevices = GetComPortDevices();
            
            // Filter for Qibix devices - you may need to adjust this based on actual VID/PID
            // For now, we'll return all COM devices and let user select, or search for "Qibix" in description
            var qibixDevices = allDevices.Where(d => 
                d.Description.Contains("Qibix", StringComparison.OrdinalIgnoreCase) ||
                d.HardwareId.Contains("Qibix", StringComparison.OrdinalIgnoreCase)
            ).ToList();

            // If no Qibix-specific devices found, return all COM devices
            return qibixDevices.Count > 0 ? qibixDevices : allDevices;
        }

        public static async Task<bool> ResetDevice(DeviceInfo device, IProgress<string> progress = null)
        {
            if (device == null || string.IsNullOrEmpty(device.InstanceId))
                return false;

            try
            {
                progress?.Report("Disabling device...");
                
                // Disable device
                if (!DisableDevice(device.InstanceId))
                {
                    progress?.Report("Failed to disable device");
                    return false;
                }

                progress?.Report($"Waiting {RESET_WAIT_SECONDS} seconds...");
                await Task.Delay(TimeSpan.FromSeconds(RESET_WAIT_SECONDS));

                progress?.Report("Enabling device...");
                
                // Enable device
                if (!EnableDevice(device.InstanceId))
                {
                    progress?.Report("Failed to enable device");
                    return false;
                }

                progress?.Report("Device reset complete");
                return true;
            }
            catch (Exception ex)
            {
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
            catch { }

            return false;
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
                System.Diagnostics.Debug.WriteLine($"Error setting device state: {ex.Message}");
                return false;
            }

            return false;
        }
    }
}
