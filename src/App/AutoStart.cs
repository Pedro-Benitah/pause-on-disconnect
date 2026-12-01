using System;
using System.Diagnostics;
using System.IO;

namespace PauseOnDisconnect.App
{
    /// <summary>
    /// Start-up is a per-user scheduled task created by install.ps1 (at logon, plus a watchdog when the
    /// PC wakes up). The menu only enables or disables that task; it never needs administrator rights.
    /// </summary>
    internal static class AutoStart
    {
        public const string TaskName = "PauseOnDisconnect";

        /// <summary>null when the task does not exist (portable use), otherwise whether it is enabled.</summary>
        public static bool? IsEnabled()
        {
            string output;
            if (Schtasks("/Query /TN \"" + TaskName + "\" /XML", out output) != 0) return null;
            return !output.Contains("<Enabled>false</Enabled>");
        }

        public static bool SetEnabled(bool enabled)
        {
            string ignored;
            return Schtasks("/Change /TN \"" + TaskName + "\" " + (enabled ? "/ENABLE" : "/DISABLE"), out ignored) == 0;
        }

        private static int Schtasks(string arguments, out string output)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try
            {
                using (Process p = Process.Start(info))
                {
                    output = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch (Exception)
            {
                output = string.Empty;
                return -1;
            }
        }
    }
}
