using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace JblQuantumAudioSwitch
{
    internal enum HeadsetPowerState
    {
        Unknown,
        On,
        Off,
        NoDongle
    }

    internal sealed class HeadsetStatus
    {
        public HeadsetPowerState State { get; set; }
        public string Detail { get; set; }
        public string ModelName { get; set; }
        public ushort ProductId { get; set; }
        public bool HidAvailable { get; set; }
    }

    internal sealed class DongleSession
    {
        public string Path;
        public SafeFileHandle Handle;
        public ushort ProductId;
        public int FeatureLength = 64;
        public int InputLength = 64;
        public JblLinkProtocol Protocol = JblLinkProtocol.Probe;
        public JblHeadsetModel Model;
        public int MissedAnswers;
        public bool? LastState;
        public HeadsetPowerState State = HeadsetPowerState.Unknown;
    }

    internal sealed class HidCollectionInfo
    {
        public string Path { get; set; }
        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        public ushort UsagePage { get; set; }
        public ushort Usage { get; set; }
        public int InterfaceNumber { get; set; }
        public ushort InputReportByteLength { get; set; }
        public ushort FeatureReportByteLength { get; set; }
        public JblHeadsetModel Model { get; set; }
    }

    internal sealed class JblHidMonitor : IDisposable
    {
        private readonly object _sync = new object();
        private readonly List<DongleSession> _sessions = new List<DongleSession>();
        private Thread _thread;
        private volatile bool _running;
        private ushort _activeProductId;
        private HeadsetStatus _status = new HeadsetStatus
        {
            State = HeadsetPowerState.Unknown,
            Detail = "Startet",
            ModelName = "JBL Quantum",
            HidAvailable = false
        };

        public event Action<HeadsetStatus> StatusChanged;

        public HeadsetStatus Current
        {
            get
            {
                lock (_sync)
                {
                    return Clone(_status);
                }
            }
        }

        public void Start()
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.Name = "JblHidMonitor";
            _thread.Start();
        }

        public void Dispose()
        {
            _running = false;
            CloseAllSessions();
            if (_thread != null && _thread.IsAlive)
            {
                _thread.Join(1500);
            }
        }

        public static List<HidCollectionInfo> EnumerateCollections()
        {
            List<HidCollectionInfo> result = new List<HidCollectionInfo>();
            Guid hidGuid = HidNative.HidInterfaceGuid;
            IntPtr infoSet = HidNative.SetupDiGetClassDevs(
                ref hidGuid,
                IntPtr.Zero,
                IntPtr.Zero,
                HidNative.DigcfPresent | HidNative.DigcfDeviceInterface);

            if (infoSet == IntPtr.Zero || infoSet == new IntPtr(-1))
            {
                return result;
            }

            try
            {
                int index = 0;
                while (true)
                {
                    HidNative.SpDeviceInterfaceData interfaceData = new HidNative.SpDeviceInterfaceData();
                    interfaceData.cbSize = Marshal.SizeOf(typeof(HidNative.SpDeviceInterfaceData));
                    if (!HidNative.SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref hidGuid, index, ref interfaceData))
                    {
                        break;
                    }

                    index++;
                    string path = GetDevicePath(infoSet, ref interfaceData);
                    if (string.IsNullOrEmpty(path))
                    {
                        continue;
                    }

                    SafeFileHandle handle = HidNative.OpenDevice(path, false);
                    if (handle.IsInvalid)
                    {
                        handle.Dispose();
                        continue;
                    }

                    try
                    {
                        HidNative.HiddAttributes attributes;
                        HidNative.HidpCaps caps;
                        if (!HidNative.TryGetCaps(handle, out attributes, out caps))
                        {
                            continue;
                        }

                        if (!JblModels.IsCandidate(attributes.VendorID, attributes.ProductID, caps.UsagePage))
                        {
                            continue;
                        }

                        result.Add(new HidCollectionInfo
                        {
                            Path = path,
                            VendorId = attributes.VendorID,
                            ProductId = attributes.ProductID,
                            UsagePage = caps.UsagePage,
                            Usage = caps.Usage,
                            InterfaceNumber = ParseInterfaceNumber(path),
                            InputReportByteLength = caps.InputReportByteLength,
                            FeatureReportByteLength = caps.FeatureReportByteLength,
                            Model = JblModels.FindByProductId(attributes.ProductID)
                        });
                    }
                    finally
                    {
                        handle.Dispose();
                    }
                }
            }
            finally
            {
                HidNative.SetupDiDestroyDeviceInfoList(infoSet);
            }

            return result;
        }

        public static bool TryQueryLinkState(out bool connected, out string detail)
        {
            connected = false;
            detail = null;
            List<HidCollectionInfo> collections = EnumerateCollections();
            if (collections.Count == 0)
            {
                detail = "Keine JBL-Quantum-HID-Schnittstelle gefunden.";
                return false;
            }

            List<HidCollectionInfo> chosen = ChooseCollections(collections);
            if (chosen.Count == 0)
            {
                detail = "Keine passende HID-Collection gefunden.";
                return false;
            }

            bool anyAnswer = false;
            bool anyOn = false;
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            for (int i = 0; i < chosen.Count; i++)
            {
                HidCollectionInfo item = chosen[i];
                string modelName = item.Model != null ? item.Model.Name : "JBL Quantum";
                using (SafeFileHandle handle = HidNative.OpenDevice(item.Path, true))
                {
                    if (handle.IsInvalid)
                    {
                        AppendDetail(text, modelName + ": HID-Gerät konnte nicht geöffnet werden");
                        continue;
                    }

                    bool state;
                    if (!QueryHandle(handle, item, ResolveProtocol(item), out state))
                    {
                        AppendDetail(text, modelName + ": keine Antwort auf die Link-Abfrage");
                        continue;
                    }

                    anyAnswer = true;
                    anyOn |= state;
                    if (state)
                    {
                        JblModels.ActiveModel = item.Model;
                    }

                    AppendDetail(text, modelName + (state ? " eingeschaltet" : " ausgeschaltet"));
                }
            }

            connected = anyOn;
            detail = text.Length > 0 ? text.ToString() : "Keine Antwort auf die Link-Abfrage.";
            return anyAnswer;
        }

        private static void AppendDetail(System.Text.StringBuilder text, string part)
        {
            if (text.Length > 0)
            {
                text.Append("; ");
            }

            text.Append(part);
        }

        private void Run()
        {
            while (_running)
            {
                try
                {
                    RefreshSessions();
                    if (_sessions.Count == 0)
                    {
                        Publish(ResolveWithoutHid());
                        Sleep(1000);
                        continue;
                    }

                    Publish(PollSessions());
                }
                catch (Exception ex)
                {
                    Logger.Warn("HID monitor error: " + ex.Message);
                    CloseAllSessions();
                    Publish(ResolveWithoutHid());
                }

                Sleep(750);
            }
        }

        private HeadsetStatus PollSessions()
        {
            DongleSession active = null;
            DongleSession firstOn = null;
            bool anyUnknown = false;
            System.Text.StringBuilder detail = new System.Text.StringBuilder();

            for (int i = 0; i < _sessions.Count; i++)
            {
                DongleSession session = _sessions[i];
                PollSession(session);
                string modelName = session.Model != null ? session.Model.Name : "JBL Quantum";
                AppendDetail(detail, modelName + " " + DescribeState(session.State));

                if (session.State == HeadsetPowerState.On)
                {
                    if (firstOn == null)
                    {
                        firstOn = session;
                    }

                    if (session.ProductId == _activeProductId)
                    {
                        active = session;
                    }
                }
                else if (session.State == HeadsetPowerState.Unknown)
                {
                    anyUnknown = true;
                }
            }

            if (active == null)
            {
                active = firstOn;
            }

            if (active != null)
            {
                _activeProductId = active.ProductId;
                JblModels.ActiveModel = active.Model;
                string modelName = active.Model != null ? active.Model.Name : "JBL Quantum";
                return new HeadsetStatus
                {
                    State = HeadsetPowerState.On,
                    Detail = detail.ToString(),
                    ModelName = modelName,
                    ProductId = active.ProductId,
                    HidAvailable = true
                };
            }

            if (anyUnknown)
            {
                return new HeadsetStatus
                {
                    State = HeadsetPowerState.Unknown,
                    Detail = detail.ToString(),
                    ModelName = "JBL Quantum",
                    HidAvailable = true
                };
            }

            _activeProductId = 0;
            JblModels.ActiveModel = null;
            return new HeadsetStatus
            {
                State = HeadsetPowerState.Off,
                Detail = detail.ToString(),
                ModelName = "JBL Quantum",
                HidAvailable = true
            };
        }

        private void PollSession(DongleSession session)
        {
            bool connected;
            if (QuerySession(session, out connected))
            {
                session.MissedAnswers = 0;
                session.LastState = connected;
                session.State = connected ? HeadsetPowerState.On : HeadsetPowerState.Off;
                return;
            }

            session.MissedAnswers++;
            if (session.LastState.HasValue && session.MissedAnswers < 4)
            {
                session.State = session.LastState.Value ? HeadsetPowerState.On : HeadsetPowerState.Off;
                return;
            }

            if (session.Protocol == JblLinkProtocol.HidV3 && session.MissedAnswers >= 4)
            {
                // HIDV3 dongles often stop answering once the headset is off.
                session.LastState = false;
                session.State = HeadsetPowerState.Off;
                return;
            }

            session.State = HeadsetPowerState.Unknown;
        }

        private static string DescribeState(HeadsetPowerState state)
        {
            if (state == HeadsetPowerState.On)
            {
                return "eingeschaltet";
            }

            if (state == HeadsetPowerState.Off)
            {
                return "ausgeschaltet";
            }

            return "Status unbekannt";
        }

        private HeadsetStatus ResolveWithoutHid()
        {
            List<HidCollectionInfo> collections = EnumerateCollections();
            if (collections.Count == 0)
            {
                bool endpointActive = false;
                try
                {
                    endpointActive = CoreAudio.HeadsetEndpointActive();
                }
                catch
                {
                    endpointActive = false;
                }

                if (endpointActive)
                {
                    return new HeadsetStatus
                    {
                        State = HeadsetPowerState.On,
                        Detail = "Headset über Windows-Audiogerät erkannt",
                        ModelName = "JBL Quantum",
                        HidAvailable = false
                    };
                }

                JblModels.ActiveModel = null;
                return new HeadsetStatus
                {
                    State = HeadsetPowerState.NoDongle,
                    Detail = "Kein JBL-Quantum-Dongle gefunden",
                    ModelName = "JBL Quantum",
                    HidAvailable = false
                };
            }

            return new HeadsetStatus
            {
                State = HeadsetPowerState.Unknown,
                Detail = "Dongle gefunden, Headset-Status noch unbekannt",
                ModelName = collections[0].Model != null ? collections[0].Model.Name : "JBL Quantum",
                HidAvailable = true
            };
        }

        private void RefreshSessions()
        {
            List<HidCollectionInfo> chosen = ChooseCollections(EnumerateCollections());
            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                DongleSession session = _sessions[i];
                bool stillPresent = false;
                for (int j = 0; j < chosen.Count; j++)
                {
                    if (string.Equals(chosen[j].Path, session.Path, StringComparison.OrdinalIgnoreCase))
                    {
                        stillPresent = true;
                        break;
                    }
                }

                if (!stillPresent || session.Handle == null || session.Handle.IsInvalid || session.Handle.IsClosed)
                {
                    CloseSession(session);
                    _sessions.RemoveAt(i);
                }
            }

            for (int i = 0; i < chosen.Count; i++)
            {
                HidCollectionInfo item = chosen[i];
                if (FindSession(item.Path) != null)
                {
                    continue;
                }

                SafeFileHandle handle = HidNative.OpenDevice(item.Path, true);
                if (handle.IsInvalid)
                {
                    handle.Dispose();
                    Logger.Warn("Could not open JBL HID collection: " + item.Path);
                    continue;
                }

                DongleSession session = new DongleSession();
                session.Handle = handle;
                session.Path = item.Path;
                session.ProductId = item.ProductId;
                session.FeatureLength = item.FeatureReportByteLength > 0 ? item.FeatureReportByteLength : 64;
                session.InputLength = item.InputReportByteLength > 0 ? item.InputReportByteLength : 64;
                session.Model = item.Model;
                session.Protocol = ResolveProtocol(item);
                _sessions.Add(session);
                Logger.Info("Opened JBL HID collection model=" + (session.Model != null ? session.Model.Name : "unknown")
                    + " protocol=" + session.Protocol
                    + " usagePage=0x" + item.UsagePage.ToString("X")
                    + " pid=0x" + item.ProductId.ToString("X")
                    + " path=" + item.Path);
            }
        }

        private DongleSession FindSession(string path)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (string.Equals(_sessions[i].Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    return _sessions[i];
                }
            }

            return null;
        }

        private static bool QuerySession(DongleSession session, out bool connected)
        {
            connected = false;
            if (session.Handle == null || session.Handle.IsInvalid)
            {
                return false;
            }

            HidCollectionInfo current = new HidCollectionInfo
            {
                Path = session.Path,
                ProductId = session.ProductId,
                FeatureReportByteLength = (ushort)session.FeatureLength,
                InputReportByteLength = (ushort)session.InputLength,
                Model = session.Model
            };
            return QueryHandle(session.Handle, current, session.Protocol, out connected);
        }

        private static bool QueryHandle(SafeFileHandle handle, HidCollectionInfo collection, JblLinkProtocol protocol, out bool connected)
        {
            connected = false;
            if (protocol == JblLinkProtocol.HidV1 || protocol == JblLinkProtocol.Probe)
            {
                if (TryQueryHidV1(handle, collection, out connected))
                {
                    return true;
                }

                if (protocol == JblLinkProtocol.HidV1)
                {
                    return false;
                }
            }

            return TryQueryHidV3(handle, collection, out connected);
        }

        private static bool TryQueryHidV1(SafeFileHandle handle, HidCollectionInfo collection, out bool connected)
        {
            connected = false;
            int featureLength = collection.FeatureReportByteLength > 0 ? collection.FeatureReportByteLength : 64;
            byte[] report;
            if (HidNative.TryGetFeature(handle, JblProtocol.HidV1LinkFeature, featureLength, out report)
                && JblProtocol.TryParseHidV1Link(report, out connected))
            {
                return true;
            }

            int inputLength = collection.InputReportByteLength > 0 ? collection.InputReportByteLength : 64;
            byte[] buffer = new byte[Math.Max(8, inputLength)];
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(200);
            while (DateTime.UtcNow < deadline)
            {
                int bytesRead;
                if (!HidNative.TryRead(handle, buffer, 80, out bytesRead))
                {
                    continue;
                }

                byte[] input = JblProtocol.NormalizeReport(buffer, bytesRead);
                if (JblProtocol.TryParseHidV1PowerEvent(input, out connected))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryQueryHidV3(SafeFileHandle handle, HidCollectionInfo collection, out bool connected)
        {
            connected = false;
            int featureLength = collection.FeatureReportByteLength > 0 ? collection.FeatureReportByteLength : 64;
            int inputLength = collection.InputReportByteLength > 0 ? collection.InputReportByteLength : 64;

            if (SendFeature(handle, JblProtocol.BuildLinkQuery(featureLength), featureLength))
            {
                if (ReadHidV3Answer(handle, inputLength, true, out connected))
                {
                    return true;
                }
            }

            if (SendFeature(handle, JblProtocol.BuildBatteryQuery(featureLength), featureLength))
            {
                bool ignored;
                if (ReadHidV3Answer(handle, inputLength, false, out ignored))
                {
                    connected = true;
                    return true;
                }
            }

            return false;
        }

        private static bool ReadHidV3Answer(SafeFileHandle handle, int inputLength, bool linkQuery, out bool connected)
        {
            connected = false;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(450);
            byte[] buffer = new byte[Math.Max(64, inputLength)];
            while (DateTime.UtcNow < deadline)
            {
                int bytesRead;
                if (!HidNative.TryRead(handle, buffer, 150, out bytesRead))
                {
                    continue;
                }

                byte[] report = JblProtocol.NormalizeReport(buffer, bytesRead);
                if (linkQuery && JblProtocol.TryParseLinkState(report, out connected))
                {
                    return true;
                }

                if (!linkQuery && JblProtocol.TryParseHidV3BatteryAnswer(report))
                {
                    connected = true;
                    return true;
                }
            }

            return false;
        }

        private void CloseAllSessions()
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                CloseSession(_sessions[i]);
            }

            _sessions.Clear();
        }

        private static void CloseSession(DongleSession session)
        {
            if (session == null || session.Handle == null)
            {
                return;
            }

            try
            {
                session.Handle.Dispose();
            }
            catch
            {
            }

            session.Handle = null;
        }

        private void Publish(HeadsetStatus status)
        {
            bool changed;
            lock (_sync)
            {
                changed = _status.State != status.State
                    || _status.HidAvailable != status.HidAvailable
                    || !string.Equals(_status.Detail, status.Detail, StringComparison.Ordinal)
                    || !string.Equals(_status.ModelName, status.ModelName, StringComparison.Ordinal);
                _status = Clone(status);
            }

            if (changed)
            {
                Logger.Info("Headset status: " + status.State + " (" + status.Detail + ")");
                Action<HeadsetStatus> handler = StatusChanged;
                if (handler != null)
                {
                    handler(Clone(status));
                }
            }
        }

        private void Sleep(int ms)
        {
            int waited = 0;
            while (_running && waited < ms)
            {
                Thread.Sleep(50);
                waited += 50;
            }
        }

        private static bool SendFeature(SafeFileHandle handle, byte[] query, int featureLength)
        {
            if (HidNative.HidD_SetFeature(handle, query, query.Length))
            {
                return true;
            }

            if (featureLength != 64)
            {
                return HidNative.HidD_SetFeature(handle, query, Math.Min(query.Length, 64));
            }

            return false;
        }

        private static List<HidCollectionInfo> ChooseCollections(List<HidCollectionInfo> collections)
        {
            List<HidCollectionInfo> chosen = new List<HidCollectionInfo>();
            if (collections == null || collections.Count == 0)
            {
                return chosen;
            }

            List<ushort> seen = new List<ushort>();
            for (int i = 0; i < collections.Count; i++)
            {
                ushort productId = collections[i].ProductId;
                if (seen.Contains(productId))
                {
                    continue;
                }

                seen.Add(productId);
                List<HidCollectionInfo> group = new List<HidCollectionInfo>();
                for (int j = 0; j < collections.Count; j++)
                {
                    if (collections[j].ProductId == productId)
                    {
                        group.Add(collections[j]);
                    }
                }

                HidCollectionInfo item = ChooseCollection(group);
                if (item != null)
                {
                    chosen.Add(item);
                }
            }

            return chosen;
        }

        private static HidCollectionInfo ChooseCollection(List<HidCollectionInfo> collections)
        {
            if (collections == null || collections.Count == 0)
            {
                return null;
            }

            HidCollectionInfo preferred = null;
            for (int i = 0; i < collections.Count; i++)
            {
                HidCollectionInfo candidate = collections[i];
                if (candidate.UsagePage == JblProtocol.VendorUsagePage)
                {
                    return candidate;
                }

                if (preferred == null && candidate.Model != null
                    && candidate.Model.PreferredInterface >= 0
                    && candidate.InterfaceNumber == candidate.Model.PreferredInterface)
                {
                    preferred = candidate;
                }

                if (preferred == null && candidate.UsagePage == JblProtocol.HidV1UsagePage)
                {
                    preferred = candidate;
                }
            }

            if (preferred != null)
            {
                return preferred;
            }

            for (int i = 0; i < collections.Count; i++)
            {
                HidCollectionInfo candidate = collections[i];
                using (SafeFileHandle handle = HidNative.OpenDevice(candidate.Path, true))
                {
                    if (handle.IsInvalid)
                    {
                        continue;
                    }

                    bool connected;
                    if (QueryHandle(handle, candidate, ResolveProtocol(candidate), out connected))
                    {
                        return candidate;
                    }
                }
            }

            return collections[0];
        }

        private static JblLinkProtocol ResolveProtocol(HidCollectionInfo collection)
        {
            if (collection.UsagePage == JblProtocol.VendorUsagePage)
            {
                return JblLinkProtocol.HidV3;
            }

            if (collection.Model != null)
            {
                return collection.Model.Protocol;
            }

            if (collection.UsagePage == JblProtocol.HidV1UsagePage)
            {
                return JblLinkProtocol.HidV1;
            }

            return JblLinkProtocol.Probe;
        }

        private static int ParseInterfaceNumber(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return -1;
            }

            int index = path.IndexOf("mi_", StringComparison.OrdinalIgnoreCase);
            if (index < 0 || index + 5 > path.Length)
            {
                return -1;
            }

            int value;
            if (int.TryParse(path.Substring(index + 3, 2), System.Globalization.NumberStyles.HexNumber, null, out value))
            {
                return value;
            }

            return -1;
        }

        private static string GetDevicePath(IntPtr infoSet, ref HidNative.SpDeviceInterfaceData interfaceData)
        {
            int required;
            HidNative.SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, IntPtr.Zero, 0, out required, IntPtr.Zero);
            if (required <= 0)
            {
                return null;
            }

            IntPtr detail = Marshal.AllocHGlobal(required);
            try
            {
                int cbSize = IntPtr.Size == 8 ? 8 : 6;
                Marshal.WriteInt32(detail, cbSize);
                if (!HidNative.SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, detail, required, out required, IntPtr.Zero))
                {
                    return null;
                }

                return Marshal.PtrToStringAuto(new IntPtr(detail.ToInt64() + 4));
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
            }
        }

        private static HeadsetStatus Clone(HeadsetStatus status)
        {
            return new HeadsetStatus
            {
                State = status.State,
                Detail = status.Detail,
                ModelName = status.ModelName,
                ProductId = status.ProductId,
                HidAvailable = status.HidAvailable
            };
        }
    }
}
