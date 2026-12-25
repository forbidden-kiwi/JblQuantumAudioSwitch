using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace JblQuantumAudioSwitch
{
    internal sealed class AppConfig
    {
        public string FallbackPlaybackId { get; set; }
        public string FallbackPlaybackName { get; set; }
        public string FallbackRecordingId { get; set; }
        public string FallbackRecordingName { get; set; }
        public bool SwitchPlayback { get; set; }
        public bool SwitchCommunication { get; set; }
        public bool SwitchRecording { get; set; }
        public bool AutoStart { get; set; }
        public bool ShowNotifications { get; set; }
        public int PollIntervalMs { get; set; }

        public AppConfig()
        {
            SwitchPlayback = true;
            SwitchCommunication = true;
            SwitchRecording = true;
            ShowNotifications = true;
            PollIntervalMs = 750;
        }

        public static string FilePath
        {
            get { return Path.Combine(Logger.DirectoryPath, "config.json"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new AppConfig();
                }

                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig config = serializer.Deserialize<AppConfig>(json);
                if (config == null)
                {
                    return new AppConfig();
                }

                if (config.PollIntervalMs < 300)
                {
                    config.PollIntervalMs = 750;
                }

                return config;
            }
            catch (Exception ex)
            {
                Logger.Warn("Config load failed: " + ex.Message);
                return new AppConfig();
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Logger.DirectoryPath);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            File.WriteAllText(FilePath, serializer.Serialize(this), Encoding.UTF8);
        }
    }
}
