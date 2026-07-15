using System;
using System.Security.Principal;
using System.Windows.Forms;

namespace QibixResetTool
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // Initialize logger first
            Logger.Initialize();

            // Validate administrator privileges
            if (!IsRunningAsAdministrator())
            {
                Logger.LogWarning("Application started without administrator privileges");
                MessageBox.Show(
                    "This application requires administrator privileges to manage devices.\n\n" +
                    "Please run this application as Administrator.",
                    "Administrator Privileges Required",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            Logger.LogInfo("Application started with administrator privileges");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        /// <summary>
        /// Checks if the application is running with administrator privileges
        /// </summary>
        private static bool IsRunningAsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex)
            {
                // Log error but don't fail - assume no admin if check fails
                try
                {
                    Logger.LogWarning($"Could not verify administrator privileges: {ex.Message}");
                }
                catch
                {
                    // Logger might not be initialized yet, ignore
                }
                return false;
            }
        }
    }
}
