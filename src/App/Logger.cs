using System;
using System.Globalization;
using System.IO;

namespace PauseOnDisconnect.App
{
    /// <summary>Plain-text log with one rotation, kept under %LOCALAPPDATA%. Never sent anywhere.</summary>
    public sealed class Logger
    {
        private const long MaxBytes = 512 * 1024;
        private readonly object gate = new object();
        private readonly string path;

        public Logger(string path)
        {
            this.path = path;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
        }

        public string FilePath
        {
            get { return path; }
        }

        public void Info(string message)
        {
            lock (gate)
            {
                try
                {
                    var info = new FileInfo(path);
                    if (info.Exists && info.Length > MaxBytes)
                    {
                        string old = path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                    File.AppendAllText(path, stamp + "  " + message + Environment.NewLine);
                }
                catch (IOException)
                {
                    // logging must never take the monitor down
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
