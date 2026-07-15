using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace QibixResetTool
{
    /// <summary>
    /// Application configuration for VID/PID patterns
    /// </summary>
    public class AppConfig
    {
        public List<string> VidPidPatterns { get; set; } = new List<string>();

        /// <summary>
        /// Loads configuration from JSON file, or returns default if file doesn't exist
        /// </summary>
        public static AppConfig Load(string configPath = null)
        {
            if (string.IsNullOrEmpty(configPath))
            {
                // Default to config.json in application directory
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                configPath = Path.Combine(appDir, "config.json");
            }

            try
            {
                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    var config = JsonSerializer.Deserialize<AppConfig>(json);
                    if (config != null && config.VidPidPatterns != null)
                    {
                        Logger.LogInfo($"Configuration loaded from {configPath} with {config.VidPidPatterns.Count} VID/PID patterns");
                        return config;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error loading configuration from {configPath}: {ex.Message}");
            }

            // Return default configuration
            var defaultConfig = new AppConfig
            {
                VidPidPatterns = new List<string> { "VID_16D0&PID_0BD7" } // Qibixx MDB-USB default
            };
            Logger.LogInfo("Using default configuration (VID_16D0&PID_0BD7)");

            // Try to save default configuration
            try
            {
                Save(defaultConfig, configPath);
            }
            catch (Exception ex)
            {
                Logger.LogError($"Could not save default configuration: {ex.Message}");
            }

            return defaultConfig;
        }

        /// <summary>
        /// Saves configuration to JSON file
        /// </summary>
        public static void Save(AppConfig config, string configPath = null)
        {
            if (string.IsNullOrEmpty(configPath))
            {
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                configPath = Path.Combine(appDir, "config.json");
            }

            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(config, options);
                File.WriteAllText(configPath, json);
                Logger.LogInfo($"Configuration saved to {configPath}");
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error saving configuration to {configPath}: {ex.Message}");
                throw;
            }
        }
    }
}
