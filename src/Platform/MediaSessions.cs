using System;
using System.Collections.Generic;
using System.Threading;
using PauseOnDisconnect.Core;
using Windows.Foundation;
using Windows.Media.Control;

namespace PauseOnDisconnect.Platform
{
    /// <summary>
    /// Pauses and resumes apps through the System Media Transport Controls, one session at a time.
    /// The global play/pause key is never sent: it toggles whichever app Windows picks, which could
    /// be a call or something already paused.
    /// </summary>
    public sealed class MediaSessions
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        public sealed class SessionInfo
        {
            public string AppId;
            public string Status;
        }

        public static List<SessionInfo> List()
        {
            var result = new List<SessionInfo>();
            foreach (GlobalSystemMediaTransportControlsSession s in Manager().GetSessions())
            {
                result.Add(new SessionInfo { AppId = s.SourceAppUserModelId, Status = s.GetPlaybackInfo().PlaybackStatus.ToString() });
            }
            return result;
        }

        /// <summary>Pauses every playing session the filter allows. Returns the app ids paused.</summary>
        public static List<string> PausePlaying(SessionFilter filter, Action<string> log)
        {
            var paused = new List<string>();
            foreach (GlobalSystemMediaTransportControlsSession s in Manager().GetSessions())
            {
                string app = s.SourceAppUserModelId ?? string.Empty;
                bool playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (filter.IsIgnored(app))
                {
                    log("  kept " + app + " (ignored app)");
                    continue;
                }
                if (!filter.ShouldPause(app, playing)) continue;
                bool ok = Wait(s.TryPauseAsync());
                log("  paused " + app + ": " + (ok ? "ok" : "refused by the app"));
                if (ok) paused.Add(app);
            }
            return paused;
        }

        /// <summary>Resumes only the sessions this program paused that are still paused.</summary>
        public static void ResumeOurs(SessionFilter filter, ICollection<string> pausedByUs, Action<string> log)
        {
            foreach (GlobalSystemMediaTransportControlsSession s in Manager().GetSessions())
            {
                string app = s.SourceAppUserModelId ?? string.Empty;
                bool isPaused = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;
                if (!filter.ShouldResume(app, isPaused, pausedByUs)) continue;
                bool ok = Wait(s.TryPlayAsync());
                log("  resumed " + app + ": " + (ok ? "ok" : "refused by the app"));
            }
        }

        private static GlobalSystemMediaTransportControlsSessionManager Manager()
        {
            return Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
        }

        // System.Runtime.WindowsRuntime's AsTask() needs the SDK's union Windows.winmd at compile time;
        // waiting on Completed works with the split metadata that ships with Windows.
        private static T Wait<T>(IAsyncOperation<T> operation)
        {
            using (var done = new ManualResetEvent(false))
            {
                operation.Completed = delegate { done.Set(); };
                if (!done.WaitOne(Timeout)) throw new TimeoutException("media session did not answer in time");
            }
            return operation.GetResults();
        }
    }
}
