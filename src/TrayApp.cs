using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JblQuantumAudioSwitch
{
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _tray;
        private readonly Control _marshal;
        private readonly AppConfig _config;
        private readonly AudioSwitcher _switcher;
        private readonly JblHidMonitor _monitor;
        private readonly Icon _iconOn;
        private readonly Icon _iconOff;
        private HeadsetPowerState _lastApplied = HeadsetPowerState.Unknown;
        private ushort _lastAppliedProductId;
        private SettingsForm _settings;

        public TrayApp()
        {
            _config = AppConfig.Load();
            _switcher = new AudioSwitcher(_config);
            _monitor = new JblHidMonitor();
            _iconOn = CreateIcon(Color.FromArgb(46, 160, 67));
            _iconOff = CreateIcon(Color.FromArgb(180, 70, 70));

            _marshal = new Control();
            IntPtr unused = _marshal.Handle;

            _tray = new NotifyIcon();
            _tray.Icon = _iconOff;
            _tray.Visible = true;
            _tray.Text = "JBL Quantum Audio";
            _tray.ContextMenuStrip = BuildMenu();
            _tray.DoubleClick += delegate { ShowSettings(); };

            _monitor.StatusChanged += OnStatusChanged;
            _monitor.Start();

            if (string.IsNullOrEmpty(_config.FallbackPlaybackId) && !System.IO.File.Exists(AppConfig.FilePath))
            {
                ShowSettings();
            }
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Status aktualisieren", null, delegate { RefreshStatus(); });
            menu.Items.Add("Jetzt auf Headset", null, delegate { ForceHeadset(); });
            menu.Items.Add("Jetzt auf Standardgerät", null, delegate { _switcher.ForceFallback(); Notify(_switcher.LastAction); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Einstellungen", null, delegate { ShowSettings(); });
            menu.Items.Add("Beenden", null, delegate { Exit(); });
            return menu;
        }

        private void OnStatusChanged(HeadsetStatus status)
        {
            if (_marshal.IsHandleCreated && _marshal.InvokeRequired)
            {
                _marshal.BeginInvoke(new Action<HeadsetStatus>(OnStatusChanged), status);
                return;
            }

            UpdateTray(status);

            HeadsetPowerState applyState = status.State;
            if (applyState == HeadsetPowerState.NoDongle)
            {
                applyState = HeadsetPowerState.Off;
            }

            if (applyState == HeadsetPowerState.Unknown
                || (applyState == _lastApplied && status.ProductId == _lastAppliedProductId))
            {
                return;
            }

            if (status.ProductId != 0)
            {
                JblModels.ActiveModel = JblModels.FindByProductId(status.ProductId);
            }
            else if (applyState != HeadsetPowerState.On)
            {
                JblModels.ActiveModel = null;
            }

            _switcher.Apply(applyState);
            _lastApplied = applyState;
            _lastAppliedProductId = status.ProductId;
            Notify(_switcher.LastAction);
        }

        private void ForceHeadset()
        {
            HeadsetStatus status = _monitor.Current;
            if (status.ProductId != 0)
            {
                JblModels.ActiveModel = JblModels.FindByProductId(status.ProductId);
            }

            _switcher.ForceHeadset();
            Notify(_switcher.LastAction);
        }

        private void RefreshStatus()
        {
            UpdateTray(_monitor.Current);
        }

        private void UpdateTray(HeadsetStatus status)
        {
            string model = string.IsNullOrEmpty(status.ModelName) ? "JBL Quantum" : status.ModelName;
            string text = model + ": " + Describe(status);
            if (text.Length > 63)
            {
                text = text.Substring(0, 63);
            }

            _tray.Text = text;
            _tray.Icon = status.State == HeadsetPowerState.On ? _iconOn : _iconOff;
        }

        private void ShowSettings()
        {
            if (_settings != null && !_settings.IsDisposed)
            {
                _settings.Activate();
                return;
            }

            _settings = new SettingsForm(_config);
            _settings.FormClosed += delegate { _settings = null; };
            _settings.Show();
        }

        private void Notify(string message)
        {
            if (!_config.ShowNotifications || string.IsNullOrEmpty(message))
            {
                return;
            }

            _tray.BalloonTipTitle = "JBL Quantum";
            _tray.BalloonTipText = message;
            _tray.ShowBalloonTip(2500);
        }

        private void Exit()
        {
            _monitor.StatusChanged -= OnStatusChanged;
            _monitor.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            _iconOn.Dispose();
            _iconOff.Dispose();
            _marshal.Dispose();
            ExitThread();
        }

        private static string Describe(HeadsetStatus status)
        {
            switch (status.State)
            {
                case HeadsetPowerState.On:
                    return "Ein";
                case HeadsetPowerState.Off:
                    return "Aus";
                case HeadsetPowerState.NoDongle:
                    return "Keine Basisstation";
                default:
                    return "Unbekannt";
            }
        }

        private static Icon CreateIcon(Color color)
        {
            Bitmap bitmap = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (Pen pen = new Pen(color, 2))
                using (SolidBrush brush = new SolidBrush(color))
                {
                    g.DrawArc(pen, 2, 2, 12, 10, 200, 140);
                    g.FillRectangle(brush, 2, 8, 3, 5);
                    g.FillRectangle(brush, 11, 8, 3, 5);
                }
            }

            IntPtr handle = bitmap.GetHicon();
            Icon icon = Icon.FromHandle(handle);
            Icon clone = (Icon)icon.Clone();
            bitmap.Dispose();
            return clone;
        }
    }
}
