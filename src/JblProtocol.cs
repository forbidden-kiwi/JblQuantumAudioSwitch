using System;

namespace JblQuantumAudioSwitch
{
    /// <summary>
    /// HID framing used by JBL Quantum wireless dongles.
    /// HIDV3 link state is feature 0x35. Bit 7 of the value is set while the headset is on
    /// (Quantum 950 reports 0x80, Quantum 650 reports 0xFF).
    /// HIDV1 link state is feature 0x68 with value 1 when the headset is on.
    /// </summary>
    internal static class JblProtocol
    {
        public const ushort VendorId = 0x0ECB;
        public const ushort VendorUsagePage = 0xFF12;
        public const ushort HidV1UsagePage = 0xFF13;
        public const byte InputReportId = 0x86;
        public const byte FeatureReportId = 0x88;
        public const byte CategoryGetAnswer = 0x01;
        public const byte CategorySetAck = 0x02;
        public const byte CategoryEvent = 0x03;
        public const byte LinkFeature = 0x35;
        public const byte BatteryFeature = 0x0D;
        public const byte LinkConnectedValue = 0x80;
        public const byte HidV1LinkFeature = 0x68;
        public const byte HidV1PowerReport = 0x09;

        public static bool IsSupportedProduct(ushort productId)
        {
            return JblModels.IsKnownHeadsetProduct(productId);
        }

        public static byte[] NormalizeReport(byte[] buffer, int bytesRead)
        {
            if (buffer == null || bytesRead <= 0)
            {
                return new byte[0];
            }

            int start = 0;
            int length = Math.Min(bytesRead, buffer.Length);

            // Windows prefixes a 0x00 report ID when the collection uses unnumbered reports.
            if (length >= 2 && buffer[0] == 0x00 && IsKnownReportId(buffer[1]))
            {
                start = 1;
                length -= 1;
            }

            byte[] report = new byte[length];
            Buffer.BlockCopy(buffer, start, report, 0, length);
            return report;
        }

        public static bool TryParseStatus(byte[] report, out byte category, out byte codeA, out byte codeB, out byte value)
        {
            category = 0;
            codeA = 0;
            codeB = 0;
            value = 0;

            if (report == null || report.Length < 16)
            {
                return false;
            }

            if (report[0] != InputReportId || report[1] != 0x00 || report[2] != 0xDD)
            {
                return false;
            }

            category = report[3];
            codeA = report[11];
            codeB = report[12];
            value = report[15];
            return true;
        }

        public static bool TryParseLinkState(byte[] report, out bool connected)
        {
            connected = false;
            byte category;
            byte codeA;
            byte codeB;
            byte value;
            if (!TryParseStatus(report, out category, out codeA, out codeB, out value))
            {
                return false;
            }

            if (codeA != LinkFeature || codeB != 0x00)
            {
                return false;
            }

            connected = (value & LinkConnectedValue) != 0;
            return true;
        }

        public static byte[] BuildGetFeature(byte codeA, byte codeB, int featureReportLength)
        {
            int length = Math.Max(64, featureReportLength);
            byte[] payload = new byte[length];
            payload[0] = FeatureReportId;
            payload[1] = 0x00;
            payload[2] = 0xDD;
            payload[3] = 0x01;
            payload[4] = 0x00;
            payload[5] = 0x01;
            payload[6] = 0x00;
            payload[7] = 0x02;
            payload[8] = 0x00;
            payload[9] = codeA;
            payload[10] = codeB;
            return payload;
        }

        public static byte[] BuildLinkQuery(int featureReportLength)
        {
            return BuildGetFeature(LinkFeature, 0x00, featureReportLength);
        }

        public static byte[] BuildBatteryQuery(int featureReportLength)
        {
            return BuildGetFeature(BatteryFeature, 0x00, featureReportLength);
        }

        public static bool TryParseHidV3BatteryAnswer(byte[] report)
        {
            byte category;
            byte codeA;
            byte codeB;
            byte value;
            if (!TryParseStatus(report, out category, out codeA, out codeB, out value))
            {
                return false;
            }

            return category == CategoryGetAnswer
                && codeA == BatteryFeature
                && codeB == 0x00
                && (value & 0x7F) <= 100;
        }

        public static bool TryParseHidV1Link(byte[] report, out bool connected)
        {
            connected = false;
            byte value;
            if (!TryParseHidV1Feature(report, HidV1LinkFeature, out value))
            {
                return false;
            }

            if (value != 0 && value != 1)
            {
                return false;
            }

            connected = value == 1;
            return true;
        }

        public static bool TryParseHidV1PowerEvent(byte[] report, out bool connected)
        {
            connected = false;
            if (report == null || report.Length < 2 || report[0] != HidV1PowerReport)
            {
                return false;
            }

            if (report[1] != 0 && report[1] != 1)
            {
                return false;
            }

            connected = report[1] == 1;
            return true;
        }

        public static bool TryParseHidV1Feature(byte[] report, byte reportId, out byte value)
        {
            value = 0;
            if (report == null || report.Length < 2 || report[0] != reportId)
            {
                return false;
            }

            value = report[1];
            return true;
        }

        public static bool IsHeadsetName(string name)
        {
            return JblModels.MatchesActiveModel(name);
        }

        public static bool IsAnyHeadsetName(string name)
        {
            return JblModels.IsHeadsetName(name);
        }

        public static bool IsChatName(string name)
        {
            return IsHeadsetName(name)
                && name.IndexOf("Chat", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsGameName(string name)
        {
            return IsHeadsetName(name)
                && name.IndexOf("Game", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsKnownReportId(byte reportId)
        {
            return reportId == InputReportId
                || reportId == HidV1PowerReport
                || reportId == 0x08
                || reportId == HidV1LinkFeature;
        }
    }
}
