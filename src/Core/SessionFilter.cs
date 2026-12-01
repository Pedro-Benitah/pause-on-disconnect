using System;
using System.Collections.Generic;

namespace PauseOnDisconnect.Core
{
    /// <summary>Which media sessions may be paused or resumed. Pure logic, covered by tests.</summary>
    public sealed class SessionFilter
    {
        private readonly List<string> ignored = new List<string>();

        public SessionFilter(IEnumerable<string> ignoredApps)
        {
            if (ignoredApps == null) return;
            foreach (string app in ignoredApps)
            {
                if (!string.IsNullOrWhiteSpace(app)) ignored.Add(app.Trim().ToLowerInvariant());
            }
        }

        /// <summary>True when the app id (AUMID) matches the ignore list, e.g. Microsoft Teams.</summary>
        public bool IsIgnored(string appId)
        {
            string id = (appId ?? string.Empty).ToLowerInvariant();
            foreach (string part in ignored)
            {
                if (id.Contains(part)) return true;
            }
            return false;
        }

        public bool ShouldPause(string appId, bool isPlaying)
        {
            return isPlaying && !IsIgnored(appId);
        }

        /// <summary>Resume only what this program paused, and only if it is still paused.</summary>
        public bool ShouldResume(string appId, bool isPaused, ICollection<string> pausedByUs)
        {
            return isPaused && !IsIgnored(appId) && pausedByUs != null && pausedByUs.Contains(appId);
        }
    }
}
