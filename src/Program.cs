using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JblQuantumAudioSwitch
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Logger.Initialize();

            if (HasArg(args, "--diagnose"))
            {
                if (!AttachConsole(-1))
                {
                    AllocConsole();
                }
                Diagnose.Run();
                return;
            }

            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\JblQuantumAudioSwitch", out created))
            {
                if (!created)
                {
                    MessageBox.Show(
                        "Der JBL Quantum Audio-Umschalter läuft bereits.",
                        "JBL Quantum",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }

        private static bool HasArg(string[] args, string name)
        {
            if (args == null)
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);
    }

    internal static class Diagnose
    {
        public static void Run()
        {
            System.Text.StringBuilder output = new System.Text.StringBuilder();
            Action<string> write = delegate(string line)
            {
                output.AppendLine(line);
                try { Console.WriteLine(line); } catch { }
            };

            write("JBL Quantum Audio-Umschalter – Diagnose");
            write("");
            write("HID-Collections:");

            List<HidCollectionInfo> collections = JblHidMonitor.EnumerateCollections();
            if (collections.Count == 0)
            {
                write("  (keine gefunden)");
            }
            for (int i = 0; i < collections.Count; i++)
            {
                HidCollectionInfo item = collections[i];
                write(string.Format(
                    "  VID=0x{0:X4} PID=0x{1:X4} UsagePage=0x{2:X4} Usage=0x{3:X4} IF={4} In={5} Feat={6} {7}",
                    item.VendorId,
                    item.ProductId,
                    item.UsagePage,
                    item.Usage,
                    item.InterfaceNumber,
                    item.InputReportByteLength,
                    item.FeatureReportByteLength,
                    item.Model != null ? item.Model.Name : "unbekanntes JBL-Gerät"));
                write("    " + item.Path);
            }

            write("");
            bool connected;
            string detail;
            if (JblHidMonitor.TryQueryLinkState(out connected, out detail))
            {
                write("Link-Status: " + (connected ? "mindestens ein Headset EIN" : "alle Headsets AUS") + " (" + detail + ")");
            }
            else
            {
                write("Link-Status: unbekannt (" + detail + ")");
            }

            write("");
            write("Wiedergabe:");
            PrintDevices(write, CoreAudio.ListPlayback(false));
            write("Aufnahme:");
            PrintDevices(write, CoreAudio.ListRecording(false));

            AudioEndpoint defaultPlayback = CoreAudio.GetDefaultPlayback(1);
            AudioEndpoint defaultRecording = CoreAudio.GetDefaultRecording(1);
            write("");
            write("Standard-Wiedergabe: " + (defaultPlayback != null ? defaultPlayback.Name : "(keine)"));
            write("Standard-Aufnahme: " + (defaultRecording != null ? defaultRecording.Name : "(keine)"));

            string path = System.IO.Path.Combine(Logger.DirectoryPath, "diagnose.txt");
            System.IO.File.WriteAllText(path, output.ToString());
        }

        private static void PrintDevices(Action<string> write, List<AudioEndpoint> devices)
        {
            if (devices.Count == 0)
            {
                write("  (keine)");
                return;
            }

            for (int i = 0; i < devices.Count; i++)
            {
                AudioEndpoint device = devices[i];
                write(string.Format("  [{0}] {1}", device.IsActive ? "aktiv" : "inaktiv", device.Name));
            }
        }
    }
}
