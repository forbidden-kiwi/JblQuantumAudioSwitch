using System;
using JblQuantumAudioSwitch;

internal static class ProtocolTests
{
    private static int _failures;

    private static int Main()
    {
        ParsesConnectedLinkAnswer();
        ParsesDisconnectedLinkEvent();
        RejectsShortAndForeignPackets();
        NormalizesLeadingReportId();
        BuildsLinkQuery();
        MatchesDeviceNames();
        ParsesHidV1LinkAndPower();
        RecognizesDongleModels();

        if (_failures > 0)
        {
            Console.Error.WriteLine(_failures + " test(s) failed.");
            return 1;
        }

        Console.WriteLine("All protocol tests passed.");
        return 0;
    }

    private static void ParsesConnectedLinkAnswer()
    {
        byte[] report = StatusPacket(0x01, 0x35, 0x00, 0x80);
        bool connected;
        AssertTrue("connected link answer is parsed", JblProtocol.TryParseLinkState(report, out connected));
        AssertTrue("connected link answer is on", connected);

        byte[] quantum650 = StatusPacket(0x01, 0x35, 0x00, 0xFF);
        AssertTrue("quantum 650 link answer is parsed", JblProtocol.TryParseLinkState(quantum650, out connected));
        AssertTrue("quantum 650 link value 0xFF is on", connected);
    }

    private static void ParsesDisconnectedLinkEvent()
    {
        byte[] report = StatusPacket(0x03, 0x35, 0x00, 0x00);
        bool connected;
        AssertTrue("disconnected link event is parsed", JblProtocol.TryParseLinkState(report, out connected));
        AssertTrue("disconnected link event is off", !connected);
    }

    private static void RejectsShortAndForeignPackets()
    {
        bool connected;
        AssertTrue("short packet is rejected", !JblProtocol.TryParseLinkState(new byte[] { 0x86, 0x00, 0xDD }, out connected));
        AssertTrue("foreign packet is rejected", !JblProtocol.TryParseLinkState(StatusPacket(0x03, 0x0D, 0x00, 0x55), out connected));
    }

    private static void NormalizesLeadingReportId()
    {
        byte[] raw = new byte[17];
        raw[0] = 0x00;
        byte[] packet = StatusPacket(0x01, 0x35, 0x00, 0x80);
        Buffer.BlockCopy(packet, 0, raw, 1, packet.Length);

        byte[] normalized = JblProtocol.NormalizeReport(raw, raw.Length);
        bool connected;
        AssertTrue("normalized packet keeps report id", normalized.Length >= 16 && normalized[0] == 0x86);
        AssertTrue("normalized connected packet parses", JblProtocol.TryParseLinkState(normalized, out connected) && connected);
    }

    private static void BuildsLinkQuery()
    {
        byte[] query = JblProtocol.BuildLinkQuery(64);
        AssertTrue("query length is 64", query.Length == 64);
        AssertTrue("query header", query[0] == 0x88 && query[1] == 0x00 && query[2] == 0xDD);
        AssertTrue("query is a GET", query[3] == 0x01);
        AssertTrue("query asks for link state", query[9] == 0x35 && query[10] == 0x00);
    }

        private static void MatchesDeviceNames()
        {
            JblModels.ActiveModel = null;
            AssertTrue("game endpoint matches", JblProtocol.IsGameName("JBL Quantum 950 Wireless Game"));
            AssertTrue("chat endpoint matches", JblProtocol.IsChatName("JBL Quantum 950 Wireless Chat"));
            AssertTrue("810 name without space matches", JblProtocol.IsAnyHeadsetName("JBL Quantum810 Wireless Chat"));
            AssertTrue("speakers are not the headset", !JblProtocol.IsAnyHeadsetName("Speakers (Realtek Audio)"));
            AssertTrue("game is not chat", !JblProtocol.IsChatName("JBL Quantum 950 Wireless Game"));
        }

        private static void ParsesHidV1LinkAndPower()
        {
            bool connected;
            AssertTrue("hidv1 link on", JblProtocol.TryParseHidV1Link(new byte[] { 0x68, 0x01 }, out connected) && connected);
            AssertTrue("hidv1 link off", JblProtocol.TryParseHidV1Link(new byte[] { 0x68, 0x00 }, out connected) && !connected);
            AssertTrue("hidv1 wrong report rejected", !JblProtocol.TryParseHidV1Link(new byte[] { 0x49, 0x01 }, out connected));
            AssertTrue("hidv1 power event on", JblProtocol.TryParseHidV1PowerEvent(new byte[] { 0x09, 0x01 }, out connected) && connected);
            AssertTrue("hidv1 power event off", JblProtocol.TryParseHidV1PowerEvent(new byte[] { 0x09, 0x00 }, out connected) && !connected);
        }

        private static void RecognizesDongleModels()
        {
            AssertTrue("950 pid is hidv3", JblModels.FindByProductId(0x2127) != null && JblModels.FindByProductId(0x2127).Protocol == JblLinkProtocol.HidV3);
            AssertTrue("810 pid is hidv1", JblModels.FindByProductId(0x2069) != null && JblModels.FindByProductId(0x2069).Protocol == JblLinkProtocol.HidV1);
            AssertTrue("350 pid is hidv1", JblModels.FindByProductId(0x206B) != null && JblModels.FindByProductId(0x206B).Protocol == JblLinkProtocol.HidV1);
            AssertTrue("wired 400 is not a dongle model", JblModels.FindByProductId(0x2039) == null);
            AssertTrue("650 name matches model", JblModels.FindByProductId(0x2125).MatchesName("JBL Quantum 650 Wireless Game"));
            AssertTrue("german 650 endpoint matches model", JblModels.FindByProductId(0x2125).MatchesName("Lautsprecher (JBL Quantum 650 Wireless Game)"));
            AssertTrue("950x is not treated as 950", JblModels.FindModelByName("JBL Quantum 950X Wireless Game").Name.IndexOf("950X", StringComparison.Ordinal) >= 0);

            JblModels.ActiveModel = JblModels.FindByProductId(0x2127);
            AssertTrue("active 950 ignores 650 endpoint", !JblProtocol.IsHeadsetName("Lautsprecher (JBL Quantum 650 Wireless Game)"));
            AssertTrue("active 950 matches 950 endpoint", JblProtocol.IsHeadsetName("Lautsprecher (JBL Quantum 950 Wireless Game)"));
            JblModels.ActiveModel = JblModels.FindByProductId(0x2125);
            AssertTrue("active 650 matches 650 endpoint", JblProtocol.IsGameName("Lautsprecher (JBL Quantum 650 Wireless Game)"));
            AssertTrue("active 650 matches 650 chat", JblProtocol.IsChatName("Mikrofon (JBL Quantum 650 Wireless Chat)"));
            JblModels.ActiveModel = null;
        }

    private static byte[] StatusPacket(byte category, byte codeA, byte codeB, byte value)
    {
        byte[] report = new byte[16];
        report[0] = 0x86;
        report[1] = 0x00;
        report[2] = 0xDD;
        report[3] = category;
        report[11] = codeA;
        report[12] = codeB;
        report[15] = value;
        return report;
    }

    private static void AssertTrue(string name, bool condition)
    {
        if (condition)
        {
            Console.WriteLine("PASS  " + name);
            return;
        }

        _failures++;
        Console.Error.WriteLine("FAIL  " + name);
    }
}
