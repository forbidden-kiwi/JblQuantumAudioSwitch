using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace JblQuantumAudioSwitch
{
    internal sealed class AudioEndpoint
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsCapture { get; set; }
        public bool IsActive { get; set; }

        public override string ToString()
        {
            return Name ?? Id ?? "(unbekannt)";
        }
    }

    internal static class CoreAudio
    {
        private const int ERender = 0;
        private const int ECapture = 1;
        private const int DeviceStateActive = 0x00000001;
        private const int DeviceStateMaskAll = 0x0000000F;
        private const int StgmRead = 0;
        private const int EConsole = 0;
        private const int EMultimedia = 1;
        private const int ECommunications = 2;

        public static List<AudioEndpoint> ListPlayback(bool activeOnly)
        {
            return ListEndpoints(ERender, activeOnly);
        }

        public static List<AudioEndpoint> ListRecording(bool activeOnly)
        {
            return ListEndpoints(ECapture, activeOnly);
        }

        public static AudioEndpoint GetDefaultPlayback(int role)
        {
            return GetDefault(ERender, role);
        }

        public static AudioEndpoint GetDefaultRecording(int role)
        {
            return GetDefault(ECapture, role);
        }

        public static bool SetDefaultPlayback(string deviceId, bool communications)
        {
            bool ok = SetDefault(deviceId, EConsole) && SetDefault(deviceId, EMultimedia);
            if (communications)
            {
                ok = SetDefault(deviceId, ECommunications) && ok;
            }
            return ok;
        }

        public static bool SetDefaultCommunicationPlayback(string deviceId)
        {
            return SetDefault(deviceId, ECommunications);
        }

        public static bool SetDefaultRecording(string deviceId, bool communications)
        {
            bool ok = SetDefault(deviceId, EConsole) && SetDefault(deviceId, EMultimedia);
            if (communications)
            {
                ok = SetDefault(deviceId, ECommunications) && ok;
            }
            return ok;
        }

        public static AudioEndpoint FindById(IList<AudioEndpoint> devices, string id)
        {
            if (string.IsNullOrEmpty(id) || devices == null)
            {
                return null;
            }

            for (int i = 0; i < devices.Count; i++)
            {
                if (string.Equals(devices[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return devices[i];
                }
            }

            return null;
        }

        public static AudioEndpoint FindHeadsetPlayback()
        {
            List<AudioEndpoint> devices = ListPlayback(true);
            AudioEndpoint game = null;
            AudioEndpoint other = null;
            for (int i = 0; i < devices.Count; i++)
            {
                AudioEndpoint device = devices[i];
                if (!JblProtocol.IsHeadsetName(device.Name))
                {
                    continue;
                }

                if (JblProtocol.IsGameName(device.Name))
                {
                    game = device;
                    break;
                }

                if (!JblProtocol.IsChatName(device.Name) && other == null)
                {
                    other = device;
                }
            }

            return game ?? other;
        }

        public static AudioEndpoint FindHeadsetChatPlayback()
        {
            List<AudioEndpoint> devices = ListPlayback(true);
            for (int i = 0; i < devices.Count; i++)
            {
                if (JblProtocol.IsChatName(devices[i].Name))
                {
                    return devices[i];
                }
            }

            return FindHeadsetPlayback();
        }

        public static AudioEndpoint FindHeadsetRecording()
        {
            List<AudioEndpoint> devices = ListRecording(true);
            AudioEndpoint chat = null;
            AudioEndpoint other = null;
            for (int i = 0; i < devices.Count; i++)
            {
                AudioEndpoint device = devices[i];
                if (!JblProtocol.IsHeadsetName(device.Name))
                {
                    continue;
                }

                if (JblProtocol.IsChatName(device.Name))
                {
                    chat = device;
                    break;
                }

                if (other == null)
                {
                    other = device;
                }
            }

            return chat ?? other;
        }

        public static AudioEndpoint FindFirstNonHeadset(IList<AudioEndpoint> devices)
        {
            if (devices == null)
            {
                return null;
            }

            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].IsActive && !JblProtocol.IsAnyHeadsetName(devices[i].Name))
                {
                    return devices[i];
                }
            }

            return null;
        }

        public static bool HeadsetEndpointActive()
        {
            return FindHeadsetPlayback() != null;
        }

        private static List<AudioEndpoint> ListEndpoints(int dataFlow, bool activeOnly)
        {
            List<AudioEndpoint> result = new List<AudioEndpoint>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection collection = null;

            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                int mask = activeOnly ? DeviceStateActive : DeviceStateMaskAll;
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(dataFlow, mask, out collection));

                uint count;
                Marshal.ThrowExceptionForHR(collection.GetCount(out count));
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device;
                    Marshal.ThrowExceptionForHR(collection.Item(i, out device));
                    try
                    {
                        AudioEndpoint endpoint = ReadEndpoint(device, dataFlow == ECapture);
                        if (endpoint != null)
                        {
                            result.Add(endpoint);
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(device);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("Audio enumeration failed: " + ex.Message);
            }
            finally
            {
                if (collection != null)
                {
                    Marshal.ReleaseComObject(collection);
                }
                if (enumerator != null)
                {
                    Marshal.ReleaseComObject(enumerator);
                }
            }

            return result;
        }

        private static AudioEndpoint GetDefault(int dataFlow, int role)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                int hr = enumerator.GetDefaultAudioEndpoint(dataFlow, role, out device);
                if (hr != 0 || device == null)
                {
                    return null;
                }

                return ReadEndpoint(device, dataFlow == ECapture);
            }
            catch (Exception ex)
            {
                Logger.Warn("Default audio endpoint lookup failed: " + ex.Message);
                return null;
            }
            finally
            {
                if (device != null)
                {
                    Marshal.ReleaseComObject(device);
                }
                if (enumerator != null)
                {
                    Marshal.ReleaseComObject(enumerator);
                }
            }
        }

        private static AudioEndpoint ReadEndpoint(IMMDevice device, bool capture)
        {
            string id;
            Marshal.ThrowExceptionForHR(device.GetId(out id));

            int state;
            Marshal.ThrowExceptionForHR(device.GetState(out state));

            string name = ReadFriendlyName(device) ?? id;
            return new AudioEndpoint
            {
                Id = id,
                Name = name,
                IsCapture = capture,
                IsActive = (state & DeviceStateActive) != 0
            };
        }

        private static string ReadFriendlyName(IMMDevice device)
        {
            IPropertyStore store = null;
            try
            {
                Marshal.ThrowExceptionForHR(device.OpenPropertyStore(StgmRead, out store));
                PROPERTYKEY key = new PROPERTYKEY();
                key.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
                key.pid = 14;

                PROPVARIANT value;
                Marshal.ThrowExceptionForHR(store.GetValue(ref key, out value));
                try
                {
                    if (value.vt == 31 && value.pointerValue != IntPtr.Zero)
                    {
                        return Marshal.PtrToStringUni(value.pointerValue);
                    }
                }
                finally
                {
                    PropVariantClear(ref value);
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (store != null)
                {
                    Marshal.ReleaseComObject(store);
                }
            }

            return null;
        }

        private static bool SetDefault(string deviceId, int role)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return false;
            }

            object client = null;
            try
            {
                client = new PolicyConfigClientCom();
                IPolicyConfig policy = client as IPolicyConfig;
                if (policy != null)
                {
                    int hr = policy.SetDefaultEndpoint(deviceId, role);
                    if (hr == 0)
                    {
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("IPolicyConfig failed: " + ex.Message);
            }
            finally
            {
                if (client != null)
                {
                    Marshal.ReleaseComObject(client);
                }
            }

            client = null;
            try
            {
                client = new PolicyConfigClientCom();
                IPolicyConfigVista vista = client as IPolicyConfigVista;
                if (vista != null)
                {
                    return vista.SetDefaultEndpoint(deviceId, role) == 0;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("IPolicyConfigVista failed: " + ex.Message);
            }
            finally
            {
                if (client != null)
                {
                    Marshal.ReleaseComObject(client);
                }
            }

            return false;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom
        {
        }

        [ComImport]
        [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        private class PolicyConfigClientCom
        {
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr pClient);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr pClient);
        }

        [ComImport]
        [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint pcDevices);
            [PreserveSig] int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig] int GetState(out int pdwState);
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint cProps);
            [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT propvar);
            [PreserveSig] int Commit();
        }

        [ComImport]
        [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
            [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
            [PreserveSig] int ResetDeviceFormat(IntPtr a);
            [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
            [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
            [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
            [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
            [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
            [PreserveSig] int GetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
            [PreserveSig] int SetPropertyValue(IntPtr a, int b, IntPtr c, IntPtr d);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
            [PreserveSig] int SetEndpointVisibility(IntPtr a, int b);
        }

        [ComImport]
        [Guid("568B9108-44BF-40B4-9006-86AFE5B5A620")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfigVista
        {
            [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
            [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
            [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
            [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
            [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
            [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
            [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
            [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
            [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
            [PreserveSig] int SetEndpointVisibility(IntPtr a, int b);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public int pid;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pointerValue;
        }
    }
}
