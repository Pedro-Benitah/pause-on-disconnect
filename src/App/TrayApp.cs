using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using PauseOnDisconnect.Core;
using PauseOnDisconnect.Platform;

namespace PauseOnDisconnect.App
{
    /// <summary>Notification-area icon and menu. No window; the UI thread only reacts to events.</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private const int DefaultResumeSeconds = 15;

        private readonly SynchronizationContext ui;
        private readonly Logger log;
        private readonly string settingsPath;
        private readonly Monitor monitor;
        private readonly PowerNotifications power;
        private readonly NotifyIcon tray;
        private readonly Icon iconOn;
        private readonly Icon iconOff;
        private readonly ToolStripMenuItem status;
        private readonly ToolStripMenuItem enabled;
        private readonly ToolStripMenuItem resume;
        private readonly ToolStripMenuItem notify;
        private readonly ToolStripMenuItem startup;
        private readonly FileSystemWatcher settingsWatcher;
        private Settings settings;
        private string inUse;

        public TrayApp(Settings settings, string settingsPath, Logger log, WaitHandle showSignal, WaitHandle exitSignal)
        {
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            this.settings = settings;
            this.settingsPath = settingsPath;
            this.log = log;
            inUse = Strings.NoOutput;

            iconOn = LoadIcon("icon-on.ico");
            iconOff = LoadIcon("icon-off.ico");

            status = new ToolStripMenuItem(Strings.InUse(inUse)) { Enabled = false };
            enabled = new ToolStripMenuItem(Strings.Enabled, null, delegate { Update(s => s.Enabled = !s.Enabled); });
            resume = new ToolStripMenuItem(Strings.ResumeOnReconnect(DefaultResumeSeconds), null, delegate
            {
                Update(s => s.ResumeOnReconnectSeconds = s.ResumeOnReconnectSeconds > 0 ? 0 : DefaultResumeSeconds);
            });
            notify = new ToolStripMenuItem(Strings.Notifications, null, delegate { Update(s => s.ShowNotifications = !s.ShowNotifications); });
            startup = new ToolStripMenuItem(Strings.StartWithWindows, null, delegate { ToggleStartup(); });

            var menu = new ContextMenuStrip();
            menu.Items.Add(status);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(enabled);
            menu.Items.Add(resume);
            menu.Items.Add(notify);
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Strings.PauseNow, null, delegate { monitor.Post(AudioEventKind.PauseNow, "menu"); });
            menu.Items.Add(Strings.OpenSettings, null, delegate { Open(settingsPath, true); });
            menu.Items.Add(Strings.OpenLog, null, delegate { Open(log.FilePath, false); });
            menu.Items.Add(Strings.About, null, delegate
            {
                MessageBox.Show(Strings.AboutBody(Program.Version), "Pause on Disconnect", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Strings.Exit, null, delegate { ExitThread(); });
            menu.Opening += delegate { RefreshStartupItem(); };

            tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (sender, e) => { if (e.Button == MouseButtons.Left) ShowStatus(null); };
            RefreshState();

            monitor = new Monitor(settings, log);
            monitor.DeviceInUseChanged += name => ui.Post(delegate { inUse = name; RefreshState(); }, null);
            monitor.MediaPaused += name => ui.Post(delegate
            {
                if (this.settings.ShowNotifications) tray.ShowBalloonTip(3000, Strings.PausedTitle, Strings.PausedBody(name), ToolTipIcon.None);
            }, null);
            monitor.Start();

            power = new PowerNotifications();
            power.Suspending += delegate { monitor.Post(AudioEventKind.Suspending, "suspend"); };
            power.Resumed += delegate { monitor.Post(AudioEventKind.Resumed, "resume"); };

            settingsWatcher = new FileSystemWatcher(Path.GetDirectoryName(settingsPath), Path.GetFileName(settingsPath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            settingsWatcher.Changed += delegate { ui.Post(delegate { ReloadFromDisk(); }, null); };

            Wait(showSignal, delegate { ShowStatus(Strings.AlreadyRunning); });
            Wait(exitSignal, delegate { ExitThread(); });
        }

        protected override void ExitThreadCore()
        {
            log.Info("exiting");
            settingsWatcher.Dispose();
            power.Dispose();
            monitor.Dispose();
            tray.Visible = false; // no ghost icon left behind
            tray.Dispose();
            base.ExitThreadCore();
        }

        private void Update(Action<Settings> change)
        {
            change(settings);
            SettingsStore.Save(settingsPath, settings);
            monitor.ApplySettings(settings);
            RefreshState();
        }

        private void ReloadFromDisk()
        {
            Settings fresh = SettingsStore.TryReload(settingsPath, log);
            if (fresh == null || fresh.ToJson() == settings.ToJson()) return;
            settings = fresh;
            monitor.ApplySettings(settings);
            RefreshState();
        }

        private void RefreshState()
        {
            status.Text = Strings.InUse(inUse);
            enabled.Checked = settings.Enabled;
            resume.Checked = settings.ResumeOnReconnectSeconds > 0;
            if (settings.ResumeOnReconnectSeconds > 0) resume.Text = Strings.ResumeOnReconnect(settings.ResumeOnReconnectSeconds);
            notify.Checked = settings.ShowNotifications;
            tray.Icon = settings.Enabled ? iconOn : iconOff;
            string text = "Pause on Disconnect - " + (settings.Enabled ? inUse : Strings.MonitorOff);
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text; // NotifyIcon limit
        }

        private void RefreshStartupItem()
        {
            bool? on = AutoStart.IsEnabled();
            startup.Visible = on.HasValue;
            startup.Checked = on.HasValue && on.Value;
        }

        private void ToggleStartup()
        {
            bool? on = AutoStart.IsEnabled();
            if (!on.HasValue) return;
            bool ok = AutoStart.SetEnabled(!on.Value);
            log.Info("start with Windows " + (!on.Value ? "enabled" : "disabled") + (ok ? "" : " (failed)"));
        }

        private void ShowStatus(string title)
        {
            tray.ShowBalloonTip(2500, title ?? "Pause on Disconnect", Strings.InUse(inUse), ToolTipIcon.None);
        }

        private void Wait(WaitHandle signal, Action action)
        {
            ThreadPool.RegisterWaitForSingleObject(signal, delegate { ui.Post(delegate { action(); }, null); }, null, -1, false);
        }

        private static void Open(string path, bool createIfMissing)
        {
            if (!File.Exists(path) && !createIfMissing) return;
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + path + "\"") { UseShellExecute = false });
        }

        private static Icon LoadIcon(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PauseOnDisconnect." + name))
            {
                return s != null ? new Icon(s, SystemInformation.SmallIconSize) : SystemIcons.Application;
            }
        }
    }
}
