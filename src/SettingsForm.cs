using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace JblQuantumAudioSwitch
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppConfig _config;
        private readonly ComboBox _playback;
        private readonly ComboBox _recording;
        private readonly CheckBox _switchPlayback;
        private readonly CheckBox _switchCommunication;
        private readonly CheckBox _switchRecording;
        private readonly CheckBox _autoStart;
        private readonly CheckBox _notifications;

        public SettingsForm(AppConfig config)
        {
            _config = config;

            Text = "JBL Quantum – Audio-Umschalter";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 360);
            Font = new Font("Segoe UI", 9F);

            Label intro = new Label();
            intro.Text = "Wenn das JBL-Headset eingeschaltet wird, wechselt Windows darauf. Beim Ausschalten geht es zurück auf das hier gewählte Gerät.";
            intro.Location = new Point(16, 16);
            intro.Size = new Size(488, 40);

            Label playbackLabel = new Label();
            playbackLabel.Text = "Standard-Wiedergabe (Headset aus)";
            playbackLabel.Location = new Point(16, 68);
            playbackLabel.AutoSize = true;

            _playback = new ComboBox();
            _playback.DropDownStyle = ComboBoxStyle.DropDownList;
            _playback.Location = new Point(16, 90);
            _playback.Size = new Size(488, 24);

            Label recordingLabel = new Label();
            recordingLabel.Text = "Standard-Aufnahme (Headset aus)";
            recordingLabel.Location = new Point(16, 126);
            recordingLabel.AutoSize = true;

            _recording = new ComboBox();
            _recording.DropDownStyle = ComboBoxStyle.DropDownList;
            _recording.Location = new Point(16, 148);
            _recording.Size = new Size(488, 24);

            _switchPlayback = new CheckBox();
            _switchPlayback.Text = "Wiedergabe automatisch umschalten";
            _switchPlayback.Location = new Point(16, 188);
            _switchPlayback.AutoSize = true;
            _switchPlayback.Checked = config.SwitchPlayback;

            _switchCommunication = new CheckBox();
            _switchCommunication.Text = "Kommunikationsgerät (Chat) automatisch umschalten";
            _switchCommunication.Location = new Point(16, 214);
            _switchCommunication.AutoSize = true;
            _switchCommunication.Checked = config.SwitchCommunication;

            _switchRecording = new CheckBox();
            _switchRecording.Text = "Mikrofon automatisch umschalten";
            _switchRecording.Location = new Point(16, 240);
            _switchRecording.AutoSize = true;
            _switchRecording.Checked = config.SwitchRecording;

            _autoStart = new CheckBox();
            _autoStart.Text = "Mit Windows starten";
            _autoStart.Location = new Point(16, 266);
            _autoStart.AutoSize = true;
            _autoStart.Checked = config.AutoStart || AutoStart.IsEnabled();

            _notifications = new CheckBox();
            _notifications.Text = "Kurze Hinweise anzeigen";
            _notifications.Location = new Point(16, 292);
            _notifications.AutoSize = true;
            _notifications.Checked = config.ShowNotifications;

            Button save = new Button();
            save.Text = "Speichern";
            save.Location = new Point(328, 322);
            save.Size = new Size(84, 26);
            save.Click += OnSave;

            Button cancel = new Button();
            cancel.Text = "Abbrechen";
            cancel.Location = new Point(420, 322);
            cancel.Size = new Size(84, 26);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(intro);
            Controls.Add(playbackLabel);
            Controls.Add(_playback);
            Controls.Add(recordingLabel);
            Controls.Add(_recording);
            Controls.Add(_switchPlayback);
            Controls.Add(_switchCommunication);
            Controls.Add(_switchRecording);
            Controls.Add(_autoStart);
            Controls.Add(_notifications);
            Controls.Add(save);
            Controls.Add(cancel);

            LoadDevices();
        }

        private void LoadDevices()
        {
            FillCombo(_playback, CoreAudio.ListPlayback(true), _config.FallbackPlaybackId);
            FillCombo(_recording, CoreAudio.ListRecording(true), _config.FallbackRecordingId);
        }

        private static void FillCombo(ComboBox combo, List<AudioEndpoint> devices, string selectedId)
        {
            combo.Items.Clear();
            combo.Items.Add(new AudioEndpoint { Id = "", Name = "Automatisch (zuletzt verwendetes Gerät)" });

            int selected = 0;
            for (int i = 0; i < devices.Count; i++)
            {
                AudioEndpoint device = devices[i];
                if (JblProtocol.IsAnyHeadsetName(device.Name))
                {
                    continue;
                }

                combo.Items.Add(device);
                if (!string.IsNullOrEmpty(selectedId)
                    && string.Equals(device.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                {
                    selected = combo.Items.Count - 1;
                }
            }

            combo.SelectedIndex = selected;
        }

        private void OnSave(object sender, EventArgs e)
        {
            AudioEndpoint playback = _playback.SelectedItem as AudioEndpoint;
            AudioEndpoint recording = _recording.SelectedItem as AudioEndpoint;

            _config.FallbackPlaybackId = playback != null ? playback.Id : "";
            _config.FallbackPlaybackName = playback != null ? playback.Name : "";
            _config.FallbackRecordingId = recording != null ? recording.Id : "";
            _config.FallbackRecordingName = recording != null ? recording.Name : "";
            _config.SwitchPlayback = _switchPlayback.Checked;
            _config.SwitchCommunication = _switchCommunication.Checked;
            _config.SwitchRecording = _switchRecording.Checked;
            _config.AutoStart = _autoStart.Checked;
            _config.ShowNotifications = _notifications.Checked;
            _config.Save();
            AutoStart.SetEnabled(_config.AutoStart);

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
