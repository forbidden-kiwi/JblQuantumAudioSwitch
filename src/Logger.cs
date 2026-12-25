using System;
using System.IO;
using System.Text;

namespace JblQuantumAudioSwitch
{
    internal static class Logger
    {
        private static readonly object Sync = new object();
        private static string _path;

        public static string DirectoryPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "JblQuantumAudioSwitch");
            }
        }

        public static void Initialize()
        {
            Directory.CreateDirectory(DirectoryPath);
            _path = Path.Combine(DirectoryPath, "switch.log");
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message)
        {
            Write("ERROR", message);
        }

        private static void Write(string level, string message)
        {
            try
            {
                if (_path == null)
                {
                    Initialize();
                }

                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    + " [" + level + "] " + message + Environment.NewLine;

                lock (Sync)
                {
                    File.AppendAllText(_path, line, Encoding.UTF8);
                    FileInfo info = new FileInfo(_path);
                    if (info.Exists && info.Length > 512 * 1024)
                    {
                        string backup = _path + ".1";
                        if (File.Exists(backup))
                        {
                            File.Delete(backup);
                        }
                        File.Move(_path, backup);
                    }
                }
            }
            catch
            {
                // Logging must never break audio switching.
            }
        }
    }
}
