using System;
using System.Collections.Generic;

namespace JblQuantumAudioSwitch
{
    internal enum JblLinkProtocol
    {
        HidV1,
        HidV3,
        Probe
    }

    internal sealed class JblHeadsetModel
    {
        public string Name { get; set; }
        public string[] NameTokens { get; set; }
        public ushort[] ProductIds { get; set; }
        public JblLinkProtocol Protocol { get; set; }
        public int PreferredInterface { get; set; }

        public bool HasProduct(ushort productId)
        {
            if (ProductIds == null)
            {
                return false;
            }

            for (int i = 0; i < ProductIds.Length; i++)
            {
                if (ProductIds[i] == productId)
                {
                    return true;
                }
            }

            return false;
        }

        public bool MatchesName(string deviceName)
        {
            JblHeadsetModel best = JblModels.FindModelByName(deviceName);
            return best != null && string.Equals(best.Name, Name, StringComparison.Ordinal);
        }

        public int LongestTokenMatch(string deviceName)
        {
            string normalized = JblModels.Normalize(deviceName);
            if (string.IsNullOrEmpty(normalized) || NameTokens == null)
            {
                return 0;
            }

            int best = 0;
            for (int i = 0; i < NameTokens.Length; i++)
            {
                string token = JblModels.Normalize(NameTokens[i]);
                if (!string.IsNullOrEmpty(token)
                    && token.Length > best
                    && normalized.IndexOf(token, StringComparison.Ordinal) >= 0)
                {
                    best = token.Length;
                }
            }

            return best;
        }
    }

    internal static class JblModels
    {
        public const ushort VendorId = 0x0ECB;

        private static readonly JblHeadsetModel[] Catalog = new JblHeadsetModel[]
        {
            Model("JBL Quantum 350 Wireless", JblLinkProtocol.HidV1, 3, "Quantum 350", "Quantum350", 0x2047, 0x206B, 0x20B2),
            Model("JBL Quantum 360 Wireless", JblLinkProtocol.HidV1, 5, "Quantum 360", "Quantum360", 0x2115),
            Model("JBL Quantum 360P Wireless", JblLinkProtocol.HidV1, 5, "Quantum 360P", "Quantum360P", 0x20AB),
            Model("JBL Quantum 360X Wireless", JblLinkProtocol.HidV1, 5, "Quantum 360X", "Quantum360X", 0x20A5, 0x2142),
            Model("JBL Quantum 600", JblLinkProtocol.HidV1, 5, "Quantum 600", "Quantum600", 0x1F46, 0x203C),
            Model("JBL Quantum 610 Wireless", JblLinkProtocol.HidV1, 5, "Quantum 610", "Quantum610", 0x205C),
            Model("JBL Quantum 800", JblLinkProtocol.HidV1, 5, "Quantum 800", "Quantum800", 0x1F47, 0x203E),
            Model("JBL Quantum 810 Wireless", JblLinkProtocol.HidV1, 5, "Quantum 810", "Quantum810", 0x2069, 0x206A),
            Model("JBL Quantum 910 Wireless", JblLinkProtocol.HidV1, 5, "Quantum 910", "Quantum910", 0x2088, 0x209C),
            Model("JBL Quantum 910P Wireless", JblLinkProtocol.HidV1, 5, "Quantum 910P", "Quantum910P", 0x20A2, 0x20A4),
            Model("JBL Quantum 910X Wireless", JblLinkProtocol.HidV1, 5, "Quantum 910X", "Quantum910X", 0x209D, 0x209F, 0x2147, 0x214A),
            Model("JBL Quantum One", JblLinkProtocol.Probe, 5, "Quantum One", "QuantumOne", 0x1F48, 0x203A, 0x20C2),
            Model("JBL Quantum 520 Wireless", JblLinkProtocol.HidV3, 5, "Quantum 520", "Quantum520", 0x218D, 0x218E),
            Model("JBL Quantum 520X Wireless", JblLinkProtocol.HidV3, 5, "Quantum 520X", "Quantum520X", 0x21A7, 0x21A9),
            Model("JBL Quantum 650 Wireless", JblLinkProtocol.HidV3, 5, "Quantum 650", "Quantum650", 0x2125, 0x2126),
            Model("JBL Quantum 650X Wireless", JblLinkProtocol.HidV3, 5, "Quantum 650X", "Quantum650X", 0x213B, 0x213D),
            Model("JBL Quantum 850 Wireless", JblLinkProtocol.HidV3, 5, "Quantum 850", "Quantum850", 0x219A, 0x219B, 0x219C),
            Model("JBL Quantum 950 Wireless", JblLinkProtocol.HidV3, 5, "Quantum 950", "Quantum950", 0x2127, 0x2128, 0x2129),
            Model("JBL Quantum 950X Wireless", JblLinkProtocol.HidV3, 5, "Quantum 950X", "Quantum950X", 0x213E, 0x2140, 0x2141)
        };

        public static JblHeadsetModel ActiveModel { get; set; }

        public static IList<JblHeadsetModel> All
        {
            get { return Catalog; }
        }

        public static JblHeadsetModel FindByProductId(ushort productId)
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Catalog[i].HasProduct(productId))
                {
                    return Catalog[i];
                }
            }

            return null;
        }

        public static bool IsKnownHeadsetProduct(ushort productId)
        {
            return FindByProductId(productId) != null;
        }

        public static bool IsCandidate(ushort vendorId, ushort productId, ushort usagePage)
        {
            if (vendorId != VendorId)
            {
                return false;
            }

            if (IsKnownHeadsetProduct(productId))
            {
                return true;
            }

            return usagePage == JblProtocol.VendorUsagePage || usagePage == JblProtocol.HidV1UsagePage;
        }

        public static bool IsHeadsetName(string name)
        {
            string normalized = Normalize(name);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            if (normalized.IndexOf("quantum", StringComparison.Ordinal) < 0)
            {
                return false;
            }

            return normalized.IndexOf("jbl", StringComparison.Ordinal) >= 0
                || normalized.IndexOf("quantumone", StringComparison.Ordinal) >= 0
                || FindModelByName(name) != null;
        }

        public static bool MatchesActiveModel(string name)
        {
            if (!IsHeadsetName(name))
            {
                return false;
            }

            if (ActiveModel == null)
            {
                return true;
            }

            return ActiveModel.MatchesName(name) || FindModelByName(name) == null;
        }

        public static JblHeadsetModel FindModelByName(string name)
        {
            JblHeadsetModel best = null;
            int bestLength = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                int length = Catalog[i].LongestTokenMatch(name);
                if (length > bestLength)
                {
                    best = Catalog[i];
                    bestLength = length;
                }
            }

            return best;
        }

        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            char[] buffer = new char[value.Length];
            int length = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsLetterOrDigit(c))
                {
                    buffer[length++] = char.ToLowerInvariant(c);
                }
            }

            return new string(buffer, 0, length);
        }

        private static JblHeadsetModel Model(
            string name,
            JblLinkProtocol protocol,
            int preferredInterface,
            string tokenA,
            string tokenB,
            params ushort[] productIds)
        {
            return new JblHeadsetModel
            {
                Name = name,
                Protocol = protocol,
                PreferredInterface = preferredInterface,
                NameTokens = new string[] { tokenA, tokenB },
                ProductIds = productIds
            };
        }
    }
}
