using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PauseOnDisconnect.Core
{
    /// <summary>User settings, read from settings.json. Invalid values fall back to safe defaults.</summary>
    public sealed class Settings
    {
        public const int MaxSeconds = 120;

        public Settings()
        {
            Enabled = true;
            SwitchGraceSeconds = 3;
            PauseCooldownSeconds = 2;
            ResumeOnReconnectSeconds = 0;
            IgnoredApps = new List<string> { "teams" };
            LogDeviceNames = true;
            ShowNotifications = true;
            Warnings = new List<string>();
        }

        public bool Enabled { get; set; }
        public int SwitchGraceSeconds { get; set; }
        public int PauseCooldownSeconds { get; set; }
        public int ResumeOnReconnectSeconds { get; set; }
        public List<string> IgnoredApps { get; set; }
        public bool LogDeviceNames { get; set; }
        public bool ShowNotifications { get; set; }

        /// <summary>Problems found while reading; each one was replaced by its default.</summary>
        public List<string> Warnings { get; private set; }

        /// <summary>True when the text was not valid JSON (every value is then a default).</summary>
        public bool Unreadable { get; private set; }

        public PolicyOptions ToPolicyOptions()
        {
            return new PolicyOptions
            {
                Enabled = Enabled,
                SwitchGrace = TimeSpan.FromSeconds(SwitchGraceSeconds),
                PauseCooldown = TimeSpan.FromSeconds(PauseCooldownSeconds),
                ResumeWindow = TimeSpan.FromSeconds(ResumeOnReconnectSeconds)
            };
        }

        public static Settings Parse(string json)
        {
            var result = new Settings();
            if (string.IsNullOrWhiteSpace(json)) return result;

            SettingsDto dto;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(SettingsDto));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    dto = (SettingsDto)serializer.ReadObject(stream);
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("settings.json is not valid JSON, using defaults (" + ex.GetType().Name + ")");
                return result;
            }
            if (dto == null) return result;

            if (dto.Enabled.HasValue) result.Enabled = dto.Enabled.Value;
            if (dto.LogDeviceNames.HasValue) result.LogDeviceNames = dto.LogDeviceNames.Value;
            if (dto.ShowNotifications.HasValue) result.ShowNotifications = dto.ShowNotifications.Value;
            result.SwitchGraceSeconds = Seconds(dto.SwitchGraceSeconds, "switchGraceSeconds", 0, result.SwitchGraceSeconds, result.Warnings);
            result.PauseCooldownSeconds = Seconds(dto.PauseCooldownSeconds, "pauseCooldownSeconds", 0, result.PauseCooldownSeconds, result.Warnings);
            result.ResumeOnReconnectSeconds = Seconds(dto.ResumeOnReconnectSeconds, "resumeOnReconnectSeconds", 0, result.ResumeOnReconnectSeconds, result.Warnings);
            if (dto.IgnoredApps != null)
            {
                var apps = new List<string>();
                foreach (string app in dto.IgnoredApps)
                {
                    if (!string.IsNullOrWhiteSpace(app)) apps.Add(app.Trim());
                }
                result.IgnoredApps = apps;
            }
            return result;
        }

        private static int Seconds(int? value, string name, int min, int fallback, List<string> warnings)
        {
            if (!value.HasValue) return fallback;
            if (value.Value < min || value.Value > MaxSeconds)
            {
                warnings.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0}={1} is outside {2}..{3}, using {4}", name, value.Value, min, MaxSeconds, fallback));
                return fallback;
            }
            return value.Value;
        }

        /// <summary>Readable JSON, written by hand so the file stays friendly to edit.</summary>
        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"enabled\": ").Append(Bool(Enabled)).Append(",\n");
            sb.Append("  \"switchGraceSeconds\": ").Append(SwitchGraceSeconds.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"pauseCooldownSeconds\": ").Append(PauseCooldownSeconds.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"resumeOnReconnectSeconds\": ").Append(ResumeOnReconnectSeconds.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"ignoredApps\": [");
            for (int i = 0; i < IgnoredApps.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(Escape(IgnoredApps[i])).Append('"');
            }
            sb.Append("],\n");
            sb.Append("  \"logDeviceNames\": ").Append(Bool(LogDeviceNames)).Append(",\n");
            sb.Append("  \"showNotifications\": ").Append(Bool(ShowNotifications)).Append("\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Escape(string value)
        {
            var sb = new StringBuilder();
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        [DataContract]
        private sealed class SettingsDto
        {
            [DataMember(Name = "enabled", IsRequired = false)] public bool? Enabled { get; set; }
            [DataMember(Name = "switchGraceSeconds", IsRequired = false)] public int? SwitchGraceSeconds { get; set; }
            [DataMember(Name = "pauseCooldownSeconds", IsRequired = false)] public int? PauseCooldownSeconds { get; set; }
            [DataMember(Name = "resumeOnReconnectSeconds", IsRequired = false)] public int? ResumeOnReconnectSeconds { get; set; }
            [DataMember(Name = "ignoredApps", IsRequired = false)] public List<string> IgnoredApps { get; set; }
            [DataMember(Name = "logDeviceNames", IsRequired = false)] public bool? LogDeviceNames { get; set; }
            [DataMember(Name = "showNotifications", IsRequired = false)] public bool? ShowNotifications { get; set; }
        }
    }
}
