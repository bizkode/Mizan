using Mizan.Core.Settings;
using Mizan.Scale;

namespace Mizan.SelfCheck;

/// <summary>The serial side: how lines become weights, and that the Win32 port set-up still matches the original defaults.</summary>
static class ScaleChecks
{
    public static void Run()
    {
        Check.Section("Scale connection (no hardware needed)");

        Check.Run("default serial settings equal the original program: 9600 8N1, no flow control", () =>
        {
            var s = new SerialSettings();
            Assert.Equal(9600, s.BaudRate);
            Assert.Equal(8, s.DataBits);
            Assert.Equal(SerialParity.None, s.Parity);
            Assert.Equal(SerialStopBits.One, s.StopBits);
            Assert.Equal(SerialFlowControl.None, s.FlowControl);
            Assert.Equal(ModemLines.Auto, s.Lines);
            Assert.Equal("", s.PortName);
            Assert.Equal("9600 8N1", s.Describe());
        });

        Check.Run("Win32 DCB flags: default = binary + DTR + RTS enabled (0x1011), then DTR only, then none", () =>
        {
            var s = new SerialSettings();
            Assert.Equal(0x1011u, Win32Serial.BuildFlags(s, dtr: true, rts: true));
            Assert.Equal(0x0011u, Win32Serial.BuildFlags(s, dtr: true, rts: false));
            Assert.Equal(0x0001u, Win32Serial.BuildFlags(s, dtr: false, rts: false));
        });

        Check.Run("Win32 DCB flags for the new settings (parity check, RTS/CTS, DTR/DSR, XON/XOFF)", () =>
        {
            var even = new SerialSettings { Parity = SerialParity.Even };
            Assert.True((Win32Serial.BuildFlags(even, true, true) & 2u) != 0, "fParity");
            var rts = new SerialSettings { FlowControl = SerialFlowControl.RtsCts };
            uint f = Win32Serial.BuildFlags(rts, true, true);
            Assert.True((f & 4u) != 0, "fOutxCtsFlow");
            Assert.Equal(2u, (f >> 12) & 3u);
            var dsr = new SerialSettings { FlowControl = SerialFlowControl.DsrDtr };
            f = Win32Serial.BuildFlags(dsr, true, true);
            Assert.True((f & 8u) != 0, "fOutxDsrFlow");
            Assert.Equal(2u, (f >> 4) & 3u);
            var xon = new SerialSettings { FlowControl = SerialFlowControl.XonXoff };
            f = Win32Serial.BuildFlags(xon, true, true);
            Assert.True((f & (1u << 8)) != 0 && (f & (1u << 9)) != 0, "fOutX/fInX");
        });

        Check.Run("settings are corrected to values the Windows driver accepts", () =>
        {
            var s = new SerialSettings { BaudRate = 5, DataBits = 3, StopBits = (SerialStopBits)9, PortName = "  COM4 " }.Normalize();
            Assert.Equal(9600, s.BaudRate);
            Assert.Equal(8, s.DataBits);
            Assert.Equal(SerialStopBits.One, s.StopBits);
            Assert.Equal("COM4", s.PortName);
            Assert.Equal(SerialStopBits.OnePointFive, new SerialSettings { DataBits = 5, StopBits = SerialStopBits.Two }.Normalize().StopBits);
            Assert.Equal(SerialStopBits.One, new SerialSettings { DataBits = 8, StopBits = SerialStopBits.OnePointFive }.Normalize().StopBits);
            Assert.Equal("19200 7E2 RTS/CTS", new SerialSettings { BaudRate = 19200, DataBits = 7, Parity = SerialParity.Even, StopBits = SerialStopBits.Two, FlowControl = SerialFlowControl.RtsCts }.Describe());
        });

        Check.Run("weight extraction: classic fixed format, flagged lines, plain numbers, garbage", () =>
        {
            Assert.Equal("001250", ScaleProtocol.ExtractWeight("ST,GS,+001250"));   // the last 6 characters, as the original program did
            Assert.Equal("001250", ScaleProtocol.ExtractWeight("  001250"));
            Assert.Equal("1250", ScaleProtocol.ExtractWeight("1250"));
            Assert.Equal("+001250", ScaleProtocol.ExtractWeight("ST,GS,+001250kg"));   // first number when the line does not end in 6 digits
            Assert.Equal("12.5", ScaleProtocol.ExtractWeight("12.5 kg"));
            Assert.Equal("", ScaleProtocol.ExtractWeight("OL"));
            Assert.Equal("", ScaleProtocol.ExtractWeight("ERR"));
            Assert.Equal("", ScaleProtocol.ExtractWeight(null));
            Assert.True(ScaleProtocol.TryParseWeightKg("+001250", out double kg) && kg == 1250);
            Assert.False(ScaleProtocol.TryParseWeightKg("12a", out _));
        });

        Check.Run("motion flags, alibi numbers and the PRINT key", () =>
        {
            Assert.Equal(ScaleStability.Stable, ScaleProtocol.GetStability("ST,GS,+001250kg"));
            Assert.Equal(ScaleStability.Unstable, ScaleProtocol.GetStability("US,GS,+001250kg"));
            Assert.Equal(ScaleStability.Unknown, ScaleProtocol.GetStability("001250"));
            Assert.Equal(123L, ScaleProtocol.ExtractAlibi("ALIBI:123"));
            Assert.Equal(7L, ScaleProtocol.ExtractAlibi("alibi 7"));
            Assert.True(ScaleProtocol.ExtractAlibi("001250") == null);
            foreach (string p in new[] { "PRINT", "print\r", " P ", "<PRINT>", "CMD:PRINT", "prn" }) Assert.True(ScaleProtocol.IsPrintCommand(p), p);
            foreach (string p in new[] { "001250", "", "OL", "PRIZE" }) Assert.False(ScaleProtocol.IsPrintCommand(p), p);
        });

        Check.Run("stable only after enough identical readings over enough time; motion flag overrides", () =>
        {
            var t0 = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            var tr = new StableWeightTracker(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), 0);
            tr.Push(1000, ScaleStability.Unknown, t0);
            tr.Push(1000, ScaleStability.Unknown, t0.AddMilliseconds(400));
            Assert.False(tr.IsStable(t0.AddMilliseconds(400)), "only 2 samples");
            tr.Push(1000, ScaleStability.Unknown, t0.AddMilliseconds(800));
            Assert.False(tr.IsStable(t0.AddMilliseconds(800)), "hold time not reached");
            tr.Push(1000, ScaleStability.Unknown, t0.AddMilliseconds(1200));
            Assert.True(tr.IsStable(t0.AddMilliseconds(1200)));
            tr.Push(1001, ScaleStability.Unknown, t0.AddMilliseconds(1600));
            Assert.False(tr.IsStable(t0.AddMilliseconds(1600)), "value changed");
            tr.Push(1001, ScaleStability.Stable, t0.AddMilliseconds(1700));
            Assert.True(tr.IsStable(t0.AddMilliseconds(1700)), "ST flag wins");
            tr.Push(1001, ScaleStability.Unstable, t0.AddMilliseconds(1800));
            Assert.False(tr.IsStable(t0.AddMilliseconds(1800)), "US flag wins");
            Assert.True(tr.HasSignal(t0.AddMilliseconds(4000)));
            Assert.False(tr.HasSignal(t0.AddMilliseconds(5000)), "older than 3 s = no signal");
        });

        Check.Run("tolerance treats tiny jitter as the same weight", () =>
        {
            var t0 = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            var tr = new StableWeightTracker(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), 0.5);
            tr.Push(1000.0, ScaleStability.Unknown, t0);
            tr.Push(1000.4, ScaleStability.Unknown, t0.AddMilliseconds(600));
            tr.Push(999.8, ScaleStability.Unknown, t0.AddMilliseconds(1200));
            Assert.True(tr.IsStable(t0.AddMilliseconds(1200)));
        });

        Check.Run("ScaleConnection: split lines, partial lines, garbage, alibi, print-key debounce", () =>
        {
            DateTime clock = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            using var conn = new ScaleConnection(new SerialSettings(), new ScaleReadingSettings(), SerialLog.None, () => clock);
            var lines = new List<(string, bool)>();
            int prints = 0;
            conn.LineReceived += (l, ok) => lines.Add((l, ok));
            conn.PrintKeyPressed += () => prints++;

            conn.OnSerialData("ST,GS,+0012");                       // partial line: nothing yet
            Assert.Equal(0, lines.Count);
            conn.OnSerialData("50\r\n");
            Assert.Equal(1, lines.Count);
            ScaleReading r = conn.GetReading();
            Assert.True(r.HasSignal && r.IsStable && r.WeightKg == 1250, "weight 1250 stable via ST flag");
            Assert.True(r.CaptureProblemKey == null);

            conn.OnSerialData("US,GS,+001300\r");
            r = conn.GetReading();
            Assert.Equal("capture.moving", r.CaptureProblemKey ?? "");

            conn.OnSerialData("ERR\r");
            r = conn.GetReading();
            Assert.Equal("capture.no_signal", r.CaptureProblemKey ?? "");
            Assert.False(lines.Last().Item2, "garbage line is flagged invalid");

            conn.OnSerialData("ST,GS,+000000\r");
            Assert.Equal("capture.zero", conn.GetReading().CaptureProblemKey ?? "");

            conn.OnSerialData("ALIBI:55\rST,GS,+002000\r");
            Assert.Equal(55L, conn.GetReading().AlibiNr);
            conn.AcknowledgeCapture();
            Assert.True(conn.GetReading().AlibiNr == null, "alibi is used once");

            conn.OnSerialData("PRINT\r");
            conn.OnSerialData("PRINT\r");
            Assert.Equal(1, prints);                                   // bounce ignored
            clock = clock.AddSeconds(4);
            conn.OnSerialData("PRINT\r");
            Assert.Equal(2, prints);

            clock = clock.AddSeconds(10);
            Assert.False(conn.GetReading().HasSignal, "no data for a while = no signal");
        });

        Check.Run("natural COM port order and automatic port choice", () =>
        {
            var ports = new[] { "COM10", "COM2", "COM1" }.ToList();
            ports.Sort(PortCatalog.CompareNatural);
            Assert.Equal("COM1,COM2,COM10", string.Join(",", ports));
            Assert.Equal("COM2", PortCatalog.Pick(new[] { "COM1", "COM2" }, "COM2", null, null));
            Assert.Equal("COM7", PortCatalog.Pick(new[] { "COM1", "COM7" }, null, "COM7", null));
        });
    }
}
