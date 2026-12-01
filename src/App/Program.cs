using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using PauseOnDisconnect.Core;
using PauseOnDisconnect.Platform;

namespace PauseOnDisconnect.App
{
    public static class Program
    {
        public const string RepositoryUrl = "https://github.com/Pedro-Benitah/pause-on-disconnect";
        private const string InstanceName = @"Local\PauseOnDisconnect-5d8e9b1c";

        public static string DataDirectory
        {
            get
            {
                string custom = Environment.GetEnvironmentVariable("PAUSE_ON_DISCONNECT_HOME");
                if (!string.IsNullOrEmpty(custom)) return custom;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PauseOnDisconnect");
            }
        }

        public static string Version
        {
            get
            {
                var info = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                    Assembly.GetExecutingAssembly(), typeof(AssemblyInformationalVersionAttribute));
                return info != null ? info.InformationalVersion : "dev";
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            string command = args.Length > 0 ? args[0].ToLowerInvariant() : string.Empty;
            switch (command)
            {
                case "":
                    return RunTray();
                case "--version":
                    return Print(Version);
                case "--help":
                case "-h":
                case "/?":
                    return Print(Usage());
                case "--list-sessions":
                    return ListSessions();
                case "--pause-now":
                    return PauseNow();
                case "--exit":
                    return Signal("exit") ? 0 : 1;
                default:
                    Print("unknown option: " + args[0] + Environment.NewLine + Usage());
                    return 2;
            }
        }

        private static int RunTray()
        {
            bool first;
            using (var instance = new Mutex(true, InstanceName, out first))
            using (EventWaitHandle show = Event("show"))
            using (EventWaitHandle exit = Event("exit"))
            {
                if (!first)
                {
                    show.Set(); // the running copy shows its status instead of starting twice
                    return 0;
                }

                var log = new Logger(Path.Combine(DataDirectory, "logs", "pause-on-disconnect.log"));
                string settingsPath = Path.Combine(DataDirectory, "settings.json");
                Settings settings = SettingsStore.Load(settingsPath, log);
                if (!File.Exists(settingsPath)) SettingsStore.Save(settingsPath, settings);
                log.Info("Pause on Disconnect " + Version + " started (Windows " + Environment.OSVersion.Version + ")");

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => log.Info("UI error: " + e.Exception);
                Application.Run(new TrayApp(settings, settingsPath, log, show, exit));
                GC.KeepAlive(instance);
            }
            return 0;
        }

        private static int ListSessions()
        {
            var filter = new SessionFilter(SettingsStore.Load(Path.Combine(DataDirectory, "settings.json"), null).IgnoredApps);
            foreach (MediaSessions.SessionInfo s in MediaSessions.List())
            {
                Print(s.AppId + "  " + s.Status + (filter.IsIgnored(s.AppId) ? "  (ignored)" : string.Empty));
            }
            return 0;
        }

        private static int PauseNow()
        {
            var filter = new SessionFilter(SettingsStore.Load(Path.Combine(DataDirectory, "settings.json"), null).IgnoredApps);
            int count = MediaSessions.PausePlaying(filter, line => Print(line.Trim())).Count;
            Print(count + " session(s) paused");
            return 0;
        }

        private static bool Signal(string name)
        {
            EventWaitHandle handle;
            if (!EventWaitHandle.TryOpenExisting(InstanceName + "-" + name, out handle)) return false;
            using (handle) handle.Set();
            return true;
        }

        private static EventWaitHandle Event(string name)
        {
            return new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + "-" + name);
        }

        private static string Usage()
        {
            return "Pause on Disconnect " + Version + Environment.NewLine +
                   "  (no option)      run in the notification area" + Environment.NewLine +
                   "  --list-sessions  list media sessions Windows knows about" + Environment.NewLine +
                   "  --pause-now      pause what is playing (Teams and ignored apps excluded)" + Environment.NewLine +
                   "  --exit           ask the running copy to exit" + Environment.NewLine +
                   "  --version        print the version";
        }

        // A WinExe has no console; attach to the caller's so command-line options can print.
        private static bool consoleReady;

        private static int Print(string text)
        {
            if (!consoleReady)
            {
                consoleReady = true;
                if (AttachConsole(-1))
                {
                    var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                    Console.SetOut(stdout);
                    Console.WriteLine();
                }
            }
            Console.WriteLine(text);
            return 0;
        }

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);
    }

    /// <summary>Reads and writes settings.json; a broken file is reported and replaced by defaults.</summary>
    public static class SettingsStore
    {
        public static Settings Load(string path, Logger log)
        {
            string json = null;
            try
            {
                if (File.Exists(path)) json = File.ReadAllText(path);
            }
            catch (IOException ex)
            {
                if (log != null) log.Info("could not read settings: " + ex.Message);
            }
            Settings settings = Settings.Parse(json);
            if (log != null)
            {
                foreach (string warning in settings.Warnings) log.Info("settings: " + warning);
            }
            return settings;
        }

        /// <summary>
        /// Re-reads after the file changed. Returns null, keeping the current settings, while the file
        /// is locked or half-written by an editor, instead of falling back to defaults.
        /// </summary>
        public static Settings TryReload(string path, Logger log)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Settings settings = Settings.Parse(File.ReadAllText(path));
                    if (settings.Unreadable)
                    {
                        log.Info("settings.json is not valid JSON; keeping the current settings");
                        return null;
                    }
                    foreach (string warning in settings.Warnings) log.Info("settings: " + warning);
                    return settings;
                }
                catch (IOException)
                {
                    Thread.Sleep(150);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(150);
                }
            }
            return null;
        }

        public static void Save(string path, Settings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, settings.ToJson());
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
