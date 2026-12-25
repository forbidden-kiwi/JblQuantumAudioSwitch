using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace JblQuantumAudioSwitch
{
    internal static class HidNative
    {
        public static readonly Guid HidInterfaceGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

        public const int DigcfPresent = 0x00000002;
        public const int DigcfDeviceInterface = 0x00000010;
        public const uint GenericRead = 0x80000000;
        public const uint GenericWrite = 0x40000000;
        public const uint FileShareRead = 0x00000001;
        public const uint FileShareWrite = 0x00000002;
        public const uint OpenExisting = 3;
        public const uint FileFlagOverlapped = 0x40000000;
        public const int ErrorIoPending = 997;
        public const int WaitObject0 = 0;
        public const int WaitTimeout = 258;

        [StructLayout(LayoutKind.Sequential)]
        public struct HiddAttributes
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HidpCaps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SpDeviceInterfaceData
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NativeOverlapped
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public int Offset;
            public int OffsetHigh;
            public IntPtr EventHandle;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(
            ref Guid classGuid,
            IntPtr enumerator,
            IntPtr hwndParent,
            int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr deviceInfoSet,
            IntPtr deviceInfoData,
            ref Guid interfaceClassGuid,
            int memberIndex,
            ref SpDeviceInterfaceData deviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr deviceInfoSet,
            ref SpDeviceInterfaceData deviceInterfaceData,
            IntPtr deviceInterfaceDetailData,
            int deviceInterfaceDetailDataSize,
            out int requiredSize,
            IntPtr deviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetAttributes(SafeFileHandle hidDeviceObject, ref HiddAttributes attributes);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle hidDeviceObject, out IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern int HidP_GetCaps(IntPtr preparsedData, out HidpCaps capabilities);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetFeature(SafeFileHandle hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(SafeFileHandle hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(
            SafeFileHandle hFile,
            byte[] lpBuffer,
            int nNumberOfBytesToRead,
            out int lpNumberOfBytesRead,
            ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(
            SafeFileHandle hFile,
            ref NativeOverlapped lpOverlapped,
            out int lpNumberOfBytesTransferred,
            bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle hFile, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        public static SafeFileHandle OpenDevice(string path, bool writeAccess)
        {
            uint access = GenericRead;
            if (writeAccess)
            {
                access |= GenericWrite;
            }

            SafeFileHandle handle = CreateFile(
                path,
                access,
                FileShareRead | FileShareWrite,
                IntPtr.Zero,
                OpenExisting,
                FileFlagOverlapped,
                IntPtr.Zero);

            if (handle.IsInvalid && writeAccess)
            {
                handle.Dispose();
                handle = CreateFile(
                    path,
                    GenericRead,
                    FileShareRead | FileShareWrite,
                    IntPtr.Zero,
                    OpenExisting,
                    FileFlagOverlapped,
                    IntPtr.Zero);
            }

            return handle;
        }

        public static bool TryGetFeature(SafeFileHandle handle, byte reportId, int featureLength, out byte[] report)
        {
            report = null;
            int[] lengths = new int[]
            {
                Math.Max(2, featureLength),
                2,
                64
            };

            for (int i = 0; i < lengths.Length; i++)
            {
                int length = lengths[i];
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                {
                    if (lengths[j] == length)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    continue;
                }

                byte[] buffer = new byte[length];
                buffer[0] = reportId;
                if (!HidD_GetFeature(handle, buffer, buffer.Length))
                {
                    continue;
                }

                if (buffer[0] != reportId)
                {
                    continue;
                }

                report = buffer;
                return true;
            }

            return false;
        }

        public static bool TryGetCaps(SafeFileHandle handle, out HiddAttributes attributes, out HidpCaps caps)
        {
            attributes = new HiddAttributes();
            attributes.Size = Marshal.SizeOf(typeof(HiddAttributes));
            caps = new HidpCaps();

            if (!HidD_GetAttributes(handle, ref attributes))
            {
                return false;
            }

            IntPtr preparsed;
            if (!HidD_GetPreparsedData(handle, out preparsed))
            {
                return false;
            }

            try
            {
                return HidP_GetCaps(preparsed, out caps) == 0x00110000; // HIDP_STATUS_SUCCESS
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }
        }

        public static bool TryRead(SafeFileHandle handle, byte[] buffer, int timeoutMs, out int bytesRead)
        {
            bytesRead = 0;
            IntPtr evt = CreateEvent(IntPtr.Zero, true, false, null);
            if (evt == IntPtr.Zero)
            {
                return false;
            }

            NativeOverlapped overlapped = new NativeOverlapped();
            overlapped.EventHandle = evt;

            try
            {
                bool started = ReadFile(handle, buffer, buffer.Length, out bytesRead, ref overlapped);
                if (started)
                {
                    return bytesRead > 0;
                }

                int error = Marshal.GetLastWin32Error();
                if (error != ErrorIoPending)
                {
                    return false;
                }

                uint wait = WaitForSingleObject(evt, (uint)Math.Max(1, timeoutMs));
                if (wait == WaitTimeout)
                {
                    CancelIoEx(handle, IntPtr.Zero);
                    WaitForSingleObject(evt, 200);
                    return false;
                }

                if (wait != WaitObject0)
                {
                    CancelIoEx(handle, IntPtr.Zero);
                    return false;
                }

                return GetOverlappedResult(handle, ref overlapped, out bytesRead, false) && bytesRead > 0;
            }
            finally
            {
                CloseHandle(evt);
            }
        }
    }
}
