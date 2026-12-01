using System;
using System.Collections.Generic;

namespace PauseOnDisconnect.Core
{
    /// <summary>Windows audio endpoint roles that can have their own default device.</summary>
    public enum EndpointRole
    {
        Console = 0,
        Multimedia = 1,
        Communications = 2
    }

    public enum DecisionKind
    {
        None,
        Pause,
        Resume
    }

    /// <summary>What to do after an audio event, with the reason written to the log.</summary>
    public sealed class Decision
    {
        public static readonly Decision Nothing = new Decision(DecisionKind.None, "no action", null);

        public Decision(DecisionKind kind, string reason, string deviceId)
        {
            Kind = kind;
            Reason = reason;
            DeviceId = deviceId;
        }

        public DecisionKind Kind { get; private set; }
        public string Reason { get; private set; }
        public string DeviceId { get; private set; }

        public override string ToString()
        {
            return Kind + ": " + Reason;
        }
    }

    /// <summary>
    /// Decides when media must pause. Pure logic: no Windows APIs, no clock of its own, so every
    /// rule is covered by tests that replay a sequence of events.
    ///
    /// Rule: pause only when the output that is (or was a moment ago) the default for playback
    /// stops being available. Switching the default output by hand leaves the old device present,
    /// so it never pauses. A device that was not in use (a sleeping monitor's HDMI audio, a
    /// microphone) never pauses either.
    /// </summary>
    public sealed class DisconnectPolicy
    {
        private readonly PolicyOptions options;
        private readonly Dictionary<EndpointRole, string> current = new Dictionary<EndpointRole, string>();
        private readonly Dictionary<EndpointRole, string> previous = new Dictionary<EndpointRole, string>();
        private readonly Dictionary<EndpointRole, DateTime> changedAt = new Dictionary<EndpointRole, DateTime>();
        private DateTime lastPause = DateTime.MinValue;
        private string pausedFor;
        private DateTime pausedAt = DateTime.MinValue;
        private string inUseBeforeSuspend;

        public DisconnectPolicy(PolicyOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            this.options = options;
        }

        public PolicyOptions Options
        {
            get { return options; }
        }

        /// <summary>The device currently used for media (multimedia role, falling back to console).</summary>
        public string DeviceInUse
        {
            get { return Get(current, EndpointRole.Multimedia) ?? Get(current, EndpointRole.Console); }
        }

        /// <summary>Replaces the known defaults with a fresh snapshot (start-up, resume, health check).</summary>
        public void Snapshot(string consoleId, string multimediaId)
        {
            current[EndpointRole.Console] = consoleId;
            current[EndpointRole.Multimedia] = multimediaId;
        }

        /// <summary>Records that Windows changed the default render device for a role.</summary>
        public void OnDefaultChanged(EndpointRole role, string deviceId, DateTime at)
        {
            if (role == EndpointRole.Communications) return; // calls (Teams) use their own role
            string old = Get(current, role);
            if (old == deviceId) return;
            previous[role] = old;
            changedAt[role] = at;
            current[role] = deviceId;
        }

        /// <summary>
        /// A render device became unplugged or not present, or was removed. A device disabled in the
        /// Sound control panel is a deliberate choice, like a manual switch, so it does not pause.
        /// </summary>
        public Decision OnRenderDeviceLost(string deviceId, DateTime at, bool disabledByUser = false)
        {
            if (string.IsNullOrEmpty(deviceId)) return Decision.Nothing;
            if (!options.Enabled) return new Decision(DecisionKind.None, "monitor turned off by the user", deviceId);
            if (disabledByUser) return new Decision(DecisionKind.None, "device disabled by the user", deviceId);
            if (!WasInUse(deviceId, at)) return new Decision(DecisionKind.None, "device was not in use", deviceId);
            return PauseFor(deviceId, at, "output in use was disconnected");
        }

        /// <summary>Remembers the output in use, so the state after waking up can be compared.</summary>
        public void OnSuspending()
        {
            inUseBeforeSuspend = DeviceInUse;
        }

        /// <summary>
        /// Called after resume, once the defaults were read again. Events may be lost while desktop
        /// apps are frozen in standby, so this re-checks: if the output used before sleeping is gone,
        /// media would otherwise continue on the speakers.
        /// </summary>
        public Decision OnResumed(bool deviceBeforeSuspendIsActive, DateTime at)
        {
            string device = inUseBeforeSuspend;
            inUseBeforeSuspend = null;
            if (device == null) return Decision.Nothing;
            if (!options.Enabled) return new Decision(DecisionKind.None, "monitor turned off by the user", device);
            if (deviceBeforeSuspendIsActive) return new Decision(DecisionKind.None, "output still connected after resume", device);
            return PauseFor(device, at, "output in use before sleep is gone after resume");
        }

        /// <summary>The device remembered at suspend time, if any.</summary>
        public string DeviceBeforeSuspend
        {
            get { return inUseBeforeSuspend; }
        }

        private Decision PauseFor(string deviceId, DateTime at, string reason)
        {
            if (at - lastPause < options.PauseCooldown)
                return new Decision(DecisionKind.None, "already paused for this disconnection", deviceId);
            lastPause = at;
            pausedFor = deviceId;
            pausedAt = at;
            return new Decision(DecisionKind.Pause, reason, deviceId);
        }

        /// <summary>A render device became active again.</summary>
        public Decision OnRenderDeviceRestored(string deviceId, DateTime at)
        {
            if (pausedFor == null || deviceId != pausedFor) return Decision.Nothing;
            TimeSpan window = options.ResumeWindow;
            bool inWindow = window > TimeSpan.Zero && at - pausedAt <= window;
            pausedFor = null;
            if (!options.Enabled || !inWindow) return Decision.Nothing;
            return new Decision(DecisionKind.Resume, "same output came back within the resume window", deviceId);
        }

        /// <summary>Forget a pending resume (the user played or paused something themselves).</summary>
        public void ForgetPendingResume()
        {
            pausedFor = null;
        }

        private bool WasInUse(string deviceId, DateTime at)
        {
            foreach (EndpointRole role in new[] { EndpointRole.Console, EndpointRole.Multimedia })
            {
                if (deviceId == Get(current, role)) return true;
                DateTime when;
                if (Get(previous, role) == deviceId && changedAt.TryGetValue(role, out when)
                    && at - when <= options.SwitchGrace)
                {
                    return true; // Windows moved the default away a moment before reporting the loss
                }
            }
            return false;
        }

        private static string Get(Dictionary<EndpointRole, string> map, EndpointRole role)
        {
            string value;
            return map.TryGetValue(role, out value) ? value : null;
        }
    }

    public sealed class PolicyOptions
    {
        public PolicyOptions()
        {
            Enabled = true;
            SwitchGrace = TimeSpan.FromSeconds(3);
            PauseCooldown = TimeSpan.FromSeconds(2);
            ResumeWindow = TimeSpan.Zero;
        }

        public bool Enabled { get; set; }
        public TimeSpan SwitchGrace { get; set; }
        public TimeSpan PauseCooldown { get; set; }
        public TimeSpan ResumeWindow { get; set; }
    }

    /// <summary>Helpers about Core Audio endpoint IDs, kept here so they can be tested.</summary>
    public static class EndpointId
    {
        // Render endpoints look like "{0.0.0.00000000}.{guid}", capture ones "{0.0.1.00000000}.{guid}".
        public static bool IsRender(string id)
        {
            return id != null && id.StartsWith("{0.0.0.", StringComparison.Ordinal);
        }

        /// <summary>Short, non-identifying label for logs when device names are turned off.</summary>
        public static string Anonymize(string id)
        {
            if (string.IsNullOrEmpty(id)) return "(none)";
            int hash = 17;
            foreach (char c in id) hash = unchecked(hash * 31 + c);
            return "device-" + (hash & 0xFFFF).ToString("x4");
        }
    }
}
