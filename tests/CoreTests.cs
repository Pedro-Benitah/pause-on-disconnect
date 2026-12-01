using System;
using System.Collections.Generic;
using System.Reflection;
using PauseOnDisconnect.Core;

namespace PauseOnDisconnect.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    /// <summary>Minimal runner: no test framework, so the build needs only csc.exe.</summary>
    public static class Runner
    {
        public static int Main()
        {
            int passed = 0, failed = 0;
            foreach (MethodInfo test in typeof(CoreTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (test.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                try
                {
                    test.Invoke(null, null);
                    passed++;
                    Console.WriteLine("  ok    " + test.Name);
                }
                catch (TargetInvocationException ex)
                {
                    failed++;
                    Console.WriteLine("  FAIL  " + test.Name + ": " + ex.InnerException.Message);
                }
            }
            Console.WriteLine(string.Format("{0} passed, {1} failed", passed, failed));
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }

    public static class CoreTests
    {
        private const string Headset = "{0.0.0.00000000}.{headset}";
        private const string Speakers = "{0.0.0.00000000}.{speakers}";
        private const string Hdmi = "{0.0.0.00000000}.{hdmi}";
        private const string Mic = "{0.0.1.00000000}.{mic}";
        private static readonly DateTime T0 = new DateTime(2026, 12, 1, 12, 0, 0);

        private static DisconnectPolicy Policy(PolicyOptions options = null)
        {
            var policy = new DisconnectPolicy(options ?? new PolicyOptions());
            policy.Snapshot(Headset, Headset);
            return policy;
        }

        private static DateTime At(double seconds)
        {
            return T0.AddSeconds(seconds);
        }

        // ---- the rule the program exists for ----

        [Test]
        public static void Pauses_when_the_output_in_use_is_unplugged()
        {
            Equal(DecisionKind.Pause, Policy().OnRenderDeviceLost(Headset, At(0)).Kind);
        }

        [Test]
        public static void Pauses_when_Windows_moves_the_default_before_reporting_the_loss()
        {
            var p = Policy();
            p.OnDefaultChanged(EndpointRole.Console, Speakers, At(0));
            p.OnDefaultChanged(EndpointRole.Multimedia, Speakers, At(0));
            Equal(DecisionKind.Pause, p.OnRenderDeviceLost(Headset, At(0.4)).Kind);
        }

        [Test]
        public static void Manual_switch_never_pauses()
        {
            var p = Policy();
            p.OnDefaultChanged(EndpointRole.Console, Speakers, At(0));
            p.OnDefaultChanged(EndpointRole.Multimedia, Speakers, At(0));
            // the old device stays connected: no loss event at all, and nothing to decide
            Equal(Speakers, p.DeviceInUse);
        }

        [Test]
        public static void Device_switched_away_long_ago_does_not_pause_when_it_disconnects()
        {
            var p = Policy();
            p.OnDefaultChanged(EndpointRole.Console, Speakers, At(0));
            p.OnDefaultChanged(EndpointRole.Multimedia, Speakers, At(0));
            Equal(DecisionKind.None, p.OnRenderDeviceLost(Headset, At(60)).Kind);
        }

        [Test]
        public static void Unused_output_does_not_pause()
        {
            // e.g. the monitor goes to sleep and its HDMI audio disappears
            Equal(DecisionKind.None, Policy().OnRenderDeviceLost(Hdmi, At(0)).Kind);
        }

        [Test]
        public static void Communications_role_is_ignored()
        {
            var p = Policy();
            p.OnDefaultChanged(EndpointRole.Communications, Hdmi, At(0));
            Equal(DecisionKind.None, p.OnRenderDeviceLost(Hdmi, At(0.1)).Kind);
        }

        [Test]
        public static void A_burst_of_events_pauses_once()
        {
            var p = Policy();
            Equal(DecisionKind.Pause, p.OnRenderDeviceLost(Headset, At(0)).Kind);
            Equal(DecisionKind.None, p.OnRenderDeviceLost(Headset, At(0.2)).Kind);
            Equal(DecisionKind.None, p.OnRenderDeviceLost(Headset, At(1.5)).Kind);
        }

        [Test]
        public static void Disabled_monitor_does_nothing()
        {
            var p = Policy(new PolicyOptions { Enabled = false });
            Equal(DecisionKind.None, p.OnRenderDeviceLost(Headset, At(0)).Kind);
        }

        [Test]
        public static void Device_disabled_in_the_sound_panel_does_not_pause()
        {
            Equal(DecisionKind.None, Policy().OnRenderDeviceLost(Headset, At(0), true).Kind);
        }

        // ---- sleep and resume ----

        [Test]
        public static void Pauses_after_resume_when_the_output_used_before_sleep_is_gone()
        {
            var p = Policy();
            p.OnSuspending();
            p.Snapshot(Speakers, Speakers); // Windows fell back to the speakers while asleep
            Equal(DecisionKind.Pause, p.OnResumed(false, At(600)).Kind);
        }

        [Test]
        public static void Does_not_pause_after_resume_when_the_output_is_still_there()
        {
            var p = Policy();
            p.OnSuspending();
            Equal(DecisionKind.None, p.OnResumed(true, At(600)).Kind);
            Equal(null, p.DeviceBeforeSuspend);
        }

        [Test]
        public static void Resume_without_a_recorded_suspend_does_nothing()
        {
            Equal(DecisionKind.None, Policy().OnResumed(false, At(5)).Kind);
        }

        [Test]
        public static void Loss_reported_while_asleep_and_resume_check_pause_once()
        {
            var p = Policy();
            p.OnSuspending();
            Equal(DecisionKind.Pause, p.OnRenderDeviceLost(Headset, At(0)).Kind);
            Equal(DecisionKind.None, p.OnResumed(false, At(1)).Kind);
        }

        // ---- resume on reconnect (opt-in) ----

        [Test]
        public static void Reconnect_does_not_resume_by_default()
        {
            var p = Policy();
            p.OnRenderDeviceLost(Headset, At(0));
            Equal(DecisionKind.None, p.OnRenderDeviceRestored(Headset, At(2)).Kind);
        }

        [Test]
        public static void Reconnect_within_the_window_resumes_once()
        {
            var p = Policy(new PolicyOptions { ResumeWindow = TimeSpan.FromSeconds(10) });
            p.OnRenderDeviceLost(Headset, At(0));
            Equal(DecisionKind.Resume, p.OnRenderDeviceRestored(Headset, At(4)).Kind);
            Equal(DecisionKind.None, p.OnRenderDeviceRestored(Headset, At(5)).Kind);
        }

        [Test]
        public static void Reconnect_after_the_window_does_not_resume()
        {
            var p = Policy(new PolicyOptions { ResumeWindow = TimeSpan.FromSeconds(10) });
            p.OnRenderDeviceLost(Headset, At(0));
            Equal(DecisionKind.None, p.OnRenderDeviceRestored(Headset, At(30)).Kind);
        }

        [Test]
        public static void Another_device_arriving_does_not_resume()
        {
            var p = Policy(new PolicyOptions { ResumeWindow = TimeSpan.FromSeconds(10) });
            p.OnRenderDeviceLost(Headset, At(0));
            Equal(DecisionKind.None, p.OnRenderDeviceRestored(Speakers, At(2)).Kind);
        }

        // ---- endpoint ids ----

        [Test]
        public static void Only_render_endpoints_count()
        {
            True(EndpointId.IsRender(Headset), "headset is render");
            True(!EndpointId.IsRender(Mic), "microphone is capture");
            True(!EndpointId.IsRender(null), "null id");
        }

        [Test]
        public static void Anonymized_id_is_stable_and_hides_the_guid()
        {
            string a = EndpointId.Anonymize(Headset);
            Equal(a, EndpointId.Anonymize(Headset));
            True(!a.Contains("headset"), "label must not leak the id");
        }

        // ---- sessions ----

        [Test]
        public static void Teams_is_never_paused()
        {
            var f = new SessionFilter(new[] { "teams" });
            True(!f.ShouldPause("MSTeams_8wekyb3d8bbwe!MSTeams", true), "new Teams");
            True(!f.ShouldPause("com.squirrel.Teams.Teams", true), "classic Teams");
            True(f.ShouldPause("Spotify.exe", true), "Spotify");
            True(f.ShouldPause("Chrome", true), "browser");
            True(!f.ShouldPause("Spotify.exe", false), "already paused");
        }

        [Test]
        public static void Resume_touches_only_what_we_paused()
        {
            var f = new SessionFilter(new[] { "teams" });
            var ours = new HashSet<string> { "Spotify.exe" };
            True(f.ShouldResume("Spotify.exe", true, ours), "ours, still paused");
            True(!f.ShouldResume("Chrome", true, ours), "paused by the user");
            True(!f.ShouldResume("Spotify.exe", false, ours), "already playing again");
        }

        // ---- settings ----

        [Test]
        public static void Missing_or_broken_settings_use_safe_defaults()
        {
            Settings s = Settings.Parse("{ not json");
            True(s.Enabled, "enabled by default");
            Equal(1, s.Warnings.Count);
            Equal("teams", s.IgnoredApps[0]);
            Equal(0, Settings.Parse("").Warnings.Count);
        }

        [Test]
        public static void Out_of_range_values_are_replaced_and_reported()
        {
            Settings s = Settings.Parse("{\"switchGraceSeconds\": -5, \"resumeOnReconnectSeconds\": 999}");
            Equal(3, s.SwitchGraceSeconds);
            Equal(0, s.ResumeOnReconnectSeconds);
            Equal(2, s.Warnings.Count);
        }

        [Test]
        public static void Settings_round_trip()
        {
            var s = new Settings { Enabled = false, ResumeOnReconnectSeconds = 15, LogDeviceNames = false, ShowNotifications = false };
            s.IgnoredApps.Add("zoom \"x\"");
            Settings back = Settings.Parse(s.ToJson());
            True(!back.Enabled, "enabled");
            Equal(15, back.ResumeOnReconnectSeconds);
            True(!back.LogDeviceNames, "names");
            True(!back.ShowNotifications, "notifications");
            Equal("zoom \"x\"", back.IgnoredApps[1]);
            Equal(0, back.Warnings.Count);
        }

        private static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception("expected <" + expected + "> but got <" + actual + ">");
        }

        private static void True(bool condition, string what)
        {
            if (!condition) throw new Exception("expected true: " + what);
        }
    }
}
