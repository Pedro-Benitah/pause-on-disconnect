using System.Globalization;

namespace PauseOnDisconnect.App
{
    /// <summary>User-facing text in Portuguese (Brazil) or English, picked from the Windows UI language.</summary>
    internal static class Strings
    {
        private static readonly bool Pt = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";

        public static string InUse(string device) { return (Pt ? "Saída em uso: " : "Output in use: ") + device; }
        public static string NoOutput { get { return Pt ? "nenhuma" : "none"; } }
        public static string Enabled { get { return Pt ? "Pausar ao desconectar" : "Pause on disconnect"; } }
        public static string ResumeOnReconnect(int seconds) { return Pt ? "Retomar se reconectar em até " + seconds + " s" : "Resume if reconnected within " + seconds + " s"; }
        public static string Notifications { get { return Pt ? "Avisar quando pausar" : "Notify when pausing"; } }
        public static string StartWithWindows { get { return Pt ? "Iniciar com o Windows" : "Start with Windows"; } }
        public static string PauseNow { get { return Pt ? "Pausar mídia agora" : "Pause media now"; } }
        public static string OpenSettings { get { return Pt ? "Abrir configurações" : "Open settings"; } }
        public static string OpenLog { get { return Pt ? "Abrir log" : "Open log"; } }
        public static string About { get { return Pt ? "Sobre" : "About"; } }
        public static string Exit { get { return Pt ? "Sair" : "Exit"; } }
        public static string MonitorOff { get { return Pt ? "monitor desligado" : "monitor off"; } }
        public static string PausedTitle { get { return Pt ? "Mídia pausada" : "Media paused"; } }
        public static string PausedBody(string device) { return Pt ? device + " foi desconectado." : device + " was disconnected."; }
        public static string AlreadyRunning { get { return Pt ? "Já está rodando na bandeja do sistema." : "Already running in the notification area."; } }
        public static string AboutBody(string version)
        {
            return "Pause on Disconnect " + version + "\n\n" + (Pt
                ? "Pausa a mídia quando a saída de áudio em uso é desconectada. Sem rede e sem telemetria."
                : "Pauses media when the audio output in use is disconnected. No network, no telemetry.")
                + "\n\n" + Program.RepositoryUrl;
        }
    }
}
