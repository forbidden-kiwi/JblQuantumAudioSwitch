using System;
using System.Collections.Generic;

namespace JblQuantumAudioSwitch
{
    internal sealed class AudioSwitcher
    {
        private readonly AppConfig _config;
        private string _rememberedPlaybackId;
        private string _rememberedPlaybackName;
        private string _rememberedCommunicationId;
        private string _rememberedRecordingId;
        private string _rememberedRecordingName;
        private HeadsetPowerState _applied = HeadsetPowerState.Unknown;

        public AudioSwitcher(AppConfig config)
        {
            _config = config;
        }

        public string LastAction { get; private set; }

        public void Apply(HeadsetPowerState state)
        {
            if (state == HeadsetPowerState.Unknown)
            {
                return;
            }

            if (state == HeadsetPowerState.On)
            {
                ApplyHeadset();
                _applied = HeadsetPowerState.On;
                return;
            }

            ApplyFallback();
            _applied = state;
        }

        public void ForceHeadset()
        {
            ApplyHeadset();
            _applied = HeadsetPowerState.On;
        }

        public void ForceFallback()
        {
            ApplyFallback();
            _applied = HeadsetPowerState.Off;
        }

        private void ApplyHeadset()
        {
            RememberCurrentIfNeeded();

            bool changed = false;
            if (_config.SwitchPlayback)
            {
                AudioEndpoint game = WaitForEndpoint(CoreAudio.FindHeadsetPlayback);
                if (game != null)
                {
                    changed |= SetPlayback(game);
                }
                else
                {
                    Logger.Warn("Headset playback endpoint not found.");
                }
            }

            if (_config.SwitchCommunication)
            {
                AudioEndpoint chat = WaitForEndpoint(CoreAudio.FindHeadsetChatPlayback);
                if (chat != null)
                {
                    changed |= CoreAudio.SetDefaultCommunicationPlayback(chat.Id);
                    Logger.Info("Communication playback -> " + chat.Name);
                }
            }

            if (_config.SwitchRecording)
            {
                AudioEndpoint mic = WaitForEndpoint(CoreAudio.FindHeadsetRecording);
                if (mic != null)
                {
                    changed |= SetRecording(mic);
                }
                else
                {
                    Logger.Warn("Headset recording endpoint not found.");
                }
            }

            LastAction = changed
                ? "Audio auf das JBL-Headset umgeschaltet"
                : "Headset ist aktiv, Windows-Standard war bereits gesetzt";
        }

        private void ApplyFallback()
        {
            bool changed = false;
            List<AudioEndpoint> playback = CoreAudio.ListPlayback(true);
            List<AudioEndpoint> recording = CoreAudio.ListRecording(true);

            if (_config.SwitchPlayback)
            {
                AudioEndpoint target = ResolveFallbackPlayback(playback);
                if (target != null)
                {
                    changed |= SetPlayback(target);
                }
            }

            if (_config.SwitchCommunication)
            {
                AudioEndpoint target = ResolveFallbackPlayback(playback);
                if (target != null)
                {
                    changed |= CoreAudio.SetDefaultCommunicationPlayback(target.Id);
                }
            }

            if (_config.SwitchRecording)
            {
                AudioEndpoint target = ResolveFallbackRecording(recording);
                if (target != null)
                {
                    changed |= SetRecording(target);
                }
            }

            LastAction = changed
                ? "Audio auf Standardgerät zurückgeschaltet"
                : "Standardgerät war bereits aktiv";
        }

        private void RememberCurrentIfNeeded()
        {
            AudioEndpoint playback = CoreAudio.GetDefaultPlayback(1);
            if (playback != null && !JblProtocol.IsAnyHeadsetName(playback.Name))
            {
                _rememberedPlaybackId = playback.Id;
                _rememberedPlaybackName = playback.Name;
            }

            AudioEndpoint communication = CoreAudio.GetDefaultPlayback(2);
            if (communication != null && !JblProtocol.IsAnyHeadsetName(communication.Name))
            {
                _rememberedCommunicationId = communication.Id;
            }

            AudioEndpoint recording = CoreAudio.GetDefaultRecording(1);
            if (recording != null && !JblProtocol.IsAnyHeadsetName(recording.Name))
            {
                _rememberedRecordingId = recording.Id;
                _rememberedRecordingName = recording.Name;
            }
        }

        private AudioEndpoint ResolveFallbackPlayback(List<AudioEndpoint> playback)
        {
            AudioEndpoint configured = CoreAudio.FindById(playback, _config.FallbackPlaybackId);
            if (configured != null && configured.IsActive)
            {
                return configured;
            }

            AudioEndpoint remembered = CoreAudio.FindById(playback, _rememberedPlaybackId);
            if (remembered != null && remembered.IsActive)
            {
                return remembered;
            }

            return CoreAudio.FindFirstNonHeadset(playback);
        }

        private AudioEndpoint ResolveFallbackRecording(List<AudioEndpoint> recording)
        {
            AudioEndpoint configured = CoreAudio.FindById(recording, _config.FallbackRecordingId);
            if (configured != null && configured.IsActive)
            {
                return configured;
            }

            AudioEndpoint remembered = CoreAudio.FindById(recording, _rememberedRecordingId);
            if (remembered != null && remembered.IsActive)
            {
                return remembered;
            }

            return CoreAudio.FindFirstNonHeadset(recording);
        }

        private static bool SetPlayback(AudioEndpoint device)
        {
            AudioEndpoint current = CoreAudio.GetDefaultPlayback(1);
            if (current != null && string.Equals(current.Id, device.Id, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            bool ok = CoreAudio.SetDefaultPlayback(device.Id, false);
            Logger.Info("Playback -> " + device.Name + " (" + ok + ")");
            return ok;
        }

        private static bool SetRecording(AudioEndpoint device)
        {
            AudioEndpoint current = CoreAudio.GetDefaultRecording(1);
            if (current != null && string.Equals(current.Id, device.Id, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            bool ok = CoreAudio.SetDefaultRecording(device.Id, true);
            Logger.Info("Recording -> " + device.Name + " (" + ok + ")");
            return ok;
        }

        private static AudioEndpoint WaitForEndpoint(Func<AudioEndpoint> finder)
        {
            for (int i = 0; i < 8; i++)
            {
                AudioEndpoint endpoint = finder();
                if (endpoint != null)
                {
                    return endpoint;
                }
                System.Threading.Thread.Sleep(250);
            }

            return finder();
        }
    }
}
