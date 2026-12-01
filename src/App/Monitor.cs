using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using PauseOnDisconnect.Core;
using PauseOnDisconnect.Platform;

namespace PauseOnDisconnect.App
{
    /// <summary>
    /// Owns the audio watcher and the policy. Everything runs on one MTA worker thread that drains the
    /// event queue, so the policy needs no locks and COM objects never cross apartments.
    /// </summary>
    public sealed class Monitor : IDisposable
    {
        private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(60);

        private readonly AudioWatcher watcher = new AudioWatcher();
        private readonly Logger log;
        private readonly DisconnectPolicy policy;
        private readonly List<string> pausedByUs = new List<string>();
        private Settings settings;
        private SessionFilter filter;
        private Thread worker;
        private Timer health;
        private string lastInUse;

        public Monitor(Settings settings, Logger log)
        {
            this.settings = settings;
            this.log = log;
            policy = new DisconnectPolicy(settings.ToPolicyOptions());
            filter = new SessionFilter(settings.IgnoredApps);
        }

        /// <summary>Raised on the worker thread with the friendly name of the output in use.</summary>
        public event Action<string> DeviceInUseChanged;

        /// <summary>Raised on the worker thread after media was paused, with the device name.</summary>
        public event Action<string> MediaPaused;

        public void Start()
        {
            worker = new Thread(Run) { IsBackground = true, Name = "audio-monitor" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
            health = new Timer(delegate { Post(AudioEventKind.Resync, "health check"); }, null, HealthInterval, HealthInterval);
        }

        public void Post(AudioEventKind kind, string reason)
        {
            watcher.Post(new AudioEvent(kind) { Reason = reason });
        }

        public void ApplySettings(Settings newSettings)
        {
            settings = newSettings;
            Post(AudioEventKind.ReloadSettings, "settings changed");
        }

        public void Dispose()
        {
            if (health != null) health.Dispose();
            Post(AudioEventKind.Stop, "exit");
            if (worker != null) worker.Join(TimeSpan.FromSeconds(3));
            watcher.Dispose();
        }

        private void Run()
        {
            try
            {
                Connect("start");
            }
            catch (Exception ex)
            {
                log.Info("could not reach the audio service yet: " + ex.Message);
            }

            foreach (AudioEvent e in watcher.Queue.GetConsumingEnumerable())
            {
                if (e.Kind == AudioEventKind.Stop) break;
                try
                {
                    Handle(e);
                }
                catch (Exception ex)
                {
                    log.Info("error handling " + e.Kind + ": " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            watcher.Disconnect();
        }

        private void Handle(AudioEvent e)
        {
            switch (e.Kind)
            {
                case AudioEventKind.DefaultChanged:
                    if (e.Role == EndpointRole.Communications) return;
                    policy.OnDefaultChanged(e.Role, e.DeviceId, e.At);
                    if (e.Role == EndpointRole.Multimedia) PublishInUse("default output changed");
                    return;

                case AudioEventKind.StateChanged:
                case AudioEventKind.Removed:
                    if (!EndpointId.IsRender(e.DeviceId)) return;
                    if (e.Kind == AudioEventKind.StateChanged && e.State == AudioWatcher.DeviceStateActive)
                    {
                        Execute(policy.OnRenderDeviceRestored(e.DeviceId, e.At), "device connected: " + Name(e.DeviceId));
                        return;
                    }
                    bool disabled = e.Kind == AudioEventKind.StateChanged && e.State == DeviceStateDisabled;
                    Execute(policy.OnRenderDeviceLost(e.DeviceId, e.At, disabled),
                        "device " + Describe(e) + ": " + Name(e.DeviceId));
                    return;

                case AudioEventKind.Suspending:
                    policy.OnSuspending();
                    log.Info("system is going to sleep; output in use: " + Name(policy.DeviceBeforeSuspend));
                    return;

                case AudioEventKind.Resumed:
                    string before = policy.DeviceBeforeSuspend;
                    Connect("resume"); // registrations may not survive standby: register again
                    bool active = before != null && watcher.GetState(before) == AudioWatcher.DeviceStateActive;
                    Execute(policy.OnResumed(active, DateTime.Now), "system resumed");
                    return;

                case AudioEventKind.Resync:
                    if (!watcher.IsConnected)
                    {
                        Connect("retry");
                        return;
                    }
                    try
                    {
                        Snapshot();
                    }
                    catch (COMException ex)
                    {
                        log.Info("audio service connection lost (" + ex.Message.Trim() + "), reconnecting");
                        Connect("reconnect");
                    }
                    return;

                case AudioEventKind.ReloadSettings:
                    PolicyOptions o = settings.ToPolicyOptions();
                    policy.Options.Enabled = o.Enabled;
                    policy.Options.SwitchGrace = o.SwitchGrace;
                    policy.Options.PauseCooldown = o.PauseCooldown;
                    policy.Options.ResumeWindow = o.ResumeWindow;
                    filter = new SessionFilter(settings.IgnoredApps);
                    log.Info("settings applied: enabled=" + o.Enabled + ", resume window=" + o.ResumeWindow.TotalSeconds + " s, ignored=" + string.Join(",", settings.IgnoredApps));
                    return;

                case AudioEventKind.PauseNow:
                    log.Info("pause requested from the menu");
                    Pause(null);
                    return;
            }
        }

        private const int DeviceStateDisabled = 2;

        private static string Describe(AudioEvent e)
        {
            if (e.Kind == AudioEventKind.Removed) return "removed";
            switch (e.State)
            {
                case 2: return "disabled";
                case 4: return "not present";
                case 8: return "unplugged";
                default: return "state " + e.State;
            }
        }

        private void Execute(Decision decision, string what)
        {
            if (decision.Kind == DecisionKind.None && decision.Reason == Decision.Nothing.Reason) return;
            log.Info(what + " -> " + decision);
            if (decision.Kind == DecisionKind.Pause) Pause(decision.DeviceId);
            else if (decision.Kind == DecisionKind.Resume)
            {
                MediaSessions.ResumeOurs(filter, pausedByUs, log.Info);
                pausedByUs.Clear();
            }
        }

        private void Pause(string deviceId)
        {
            pausedByUs.Clear();
            pausedByUs.AddRange(MediaSessions.PausePlaying(filter, log.Info));
            if (pausedByUs.Count == 0)
            {
                log.Info("  nothing was playing");
                return;
            }
            Action<string> handler = MediaPaused;
            if (handler != null && deviceId != null) handler(Name(deviceId));
        }

        private void Connect(string reason)
        {
            watcher.Connect();
            Snapshot();
            log.Info("listening to audio devices (" + reason + "); output in use: " + Name(policy.DeviceInUse));
        }

        private void Snapshot()
        {
            string console, multimedia;
            watcher.TryGetDefault(EndpointRole.Console, out console);
            watcher.TryGetDefault(EndpointRole.Multimedia, out multimedia);
            policy.Snapshot(console, multimedia);
            PublishInUse(null);
        }

        private void PublishInUse(string reason)
        {
            string name = Name(policy.DeviceInUse);
            if (name == lastInUse) return;
            if (reason != null) log.Info(reason + ": " + (lastInUse ?? Strings.NoOutput) + " -> " + name);
            lastInUse = name;
            Action<string> handler = DeviceInUseChanged;
            if (handler != null) handler(name);
        }

        private string Name(string id)
        {
            if (id == null) return Strings.NoOutput;
            if (!settings.LogDeviceNames) return EndpointId.Anonymize(id);
            return watcher.FriendlyName(id) ?? EndpointId.Anonymize(id);
        }
    }
}
