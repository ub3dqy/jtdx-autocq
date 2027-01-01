using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using JtdxAutoCq;

static class NewOperatorToolsTests
{
    static readonly DateTime Noon = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    static void Require(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }

    internal static void RunAll(Action<string, Action> run)
    {
        run("PSK Reporter selects recent FT8 and FT4 reports for this sender", Reporter);
        run("JTDX decoding measures FT8 and FT4 boundaries in either arrival order", Decoding);
        run("Session record round trips and compares commands with an isolated engine", Trace);
        run("Halt timing separates UDP, log delivery, PTT Off and confirmed hardware RX across retries", StopTimes);
        run("Halt timing ignores stale, unrelated and duplicate log entries and expires missing replies", MissingStop);
        run("Stop diagnostics survive XML and do not replay extra commands or retain post-stop radio traffic", StopTrace);
    }

    static void StopTimes()
    {
        var log=new List<string>();
        var timing=new HaltTiming(log.Add);
        var start=Noon.AddMilliseconds(795);
        string reply=Native(start.AddMilliseconds(7352),"Halt Tx triggered at TX: UDP request 14.074 MHz  FT8: K1ABC W1AW RR73");
        timing.Sent(100,start.AddTicks(3910),true,true);
        timing.Receive(100,300);
        timing.Sent(850,start.AddMilliseconds(750),true,true);
        timing.Tick(2099);
        Require(log.Count==0,"Stale RX or warning before two seconds.");
        timing.Tick(2100);
        timing.Tick(3500);
        timing.Line(reply,start.AddMilliseconds(7410),7510);
        timing.Line(reply,start.AddMilliseconds(7450),7550);
        timing.Sent(7600,start.AddMilliseconds(7500),false,true);
        timing.Line(Native(start.AddMilliseconds(7743),"handle_transceiver_update PTT Off Split Off s.frequency:14074000 s.tx_frequency:0"),
            start.AddMilliseconds(7900),8000);
        Require(log.Count==3 && log[0].Contains("жду") && log[1].Contains("7352 мс от первой") && log[1].Contains("58 мс") &&
            log[2].Contains("PTT Off через 7743 мс"),String.Join(" / ",log));
        timing.Receive(8400,8600);
        timing.Receive(8800,9000);
        timing.Tick(40000);
        Require(log.Count==4 && log[3].Contains("RX по CI-V через 8500 мс"),"Missing or duplicated radio confirmation.");
    }

    static void MissingStop()
    {
        var log=new List<string>();
        var t=new HaltTiming(log.Add);
        const string reply="Halt Tx triggered at RX: UDP request ";
        t.Sent(10,Noon,false,false);
        t.Line(Native(Noon,reply),Noon.AddMilliseconds(9),19);
        t.Tick(40000);
        Require(log.Count==0,"Routine RX stops must stay quiet.");
        t.Sent(50000,Noon,false,false);
        t.Line(Native(Noon.AddMilliseconds(-1),reply),Noon,50000);
        t.Line(Native(Noon.AddSeconds(1),reply),Noon,50000);
        t.Line(Native(Noon,"Halt Tx triggered at TX: user input"),Noon,50000);
        t.Line(Native(Noon,"decode "+reply),Noon,50000);
        t.Line(Native(Noon,reply),Noon.AddSeconds(5),50000);
        t.Line(Native(Noon.AddMilliseconds(4),reply),Noon.AddMilliseconds(804),50804);
        Require(log.Count==1 && log[0].Contains("через 4 мс") && log[0].Contains("800 мс"),"Wrong marker or lag.");
        t.Sent(60000,Noon,true,true);
        t.Tick(90000);
        t.Line(Native(Noon.AddSeconds(3),reply),Noon.AddSeconds(31),91000);
        t.Receive(92000,92050);
        Require(log.Count==2 && log[1].Contains("30 с") && log[1].Contains("PTT Off") && log[1].Contains("RX по CI-V"),"Unbounded wait.");
        t.Sent(100000,Noon,true,true);
        t.Line(Native(Noon.AddSeconds(1),"JTDX v2.2.160 Transmitting 14.074 MHz + 500Hz FT4: CQ W1AW"),Noon.AddSeconds(1),101000);
        t.Receive(102000,102010);
        Require(log.Count==3 && log[2].Contains("следующей передачи"),"RX attributed to previous TX.");
    }

    static void StopTrace()
    {
        var records=new SessionTraceBuffer();
        var status=new RadioStatus { Mode="FT8", Frequency=14074000, DeCall="K1ABC" };
        var now=DateTime.UtcNow;
        records.Start(now,status,new AutoCqOptions(),false,"Автомат CQ");
        records.Add(new TraceFrame { Kind=TraceEvent.Stop, AtUtc=now, Connected=true, Text="Стоп" });
        records.Add(new TraceFrame { Kind=TraceEvent.Command, AtUtc=now, Text="Стоп TX" });
        records.Stop();
        records.Add(new TraceFrame { Kind=TraceEvent.Native, AtUtc=now.AddSeconds(1), Text="unexpected" });
        records.Timing(now.AddSeconds(7),"HaltTX · JTDX PTT Off");
        records.Timing(now.AddSeconds(35),"expired");
        string path=Path.Combine(TestWorkspace.Create(),"stop.xml");
        records.Snapshot().Save(path);
        var trace=SessionTrace.Read(path);
        Require(trace.Frames.Length==3 && trace.Frames.Last().Timing && trace.Frames.Last().Text.Contains("PTT Off"),"Wrong stop record.");
        Require(trace.Replay(trace.Options,call=>"K").StartsWith("Расхождений в командах нет"),"Diagnostic rows changed the replay.");
        records.Start(now.AddMinutes(1),status,new AutoCqOptions(),false,"Автомат CQ");
        Require(records.Snapshot().Frames.Length==0,"Old timings leaked to new session.");
    }

    static void Reporter()
    {
        long current = (long)(Noon - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        Func<string, string, long, string, string> item = (sender, mode, time, snr) =>
            String.Format(CultureInfo.InvariantCulture,
                "<receptionReport senderCallsign='{0}' mode='{1}' flowStartSeconds='{2}' receiverCallsign='JA1AAA' receiverLocator='pm95ab' frequency='14074000' {3}/>",
                sender, mode, time, snr);
        string xml = "<receptionReports>" + item("K1ABC", "FT4", current - 10, "sNR='-11'")
            + item("K1ABC", "FT8", current - 15, "")
            + item("K2ABC", "FT8", current - 20, "") + item("K1ABC", "FT8", current - 3601, "")
            + item("K1ABC", "FT8", current + 120, "") + item("K1ABC", "CW", current - 25, "") + "</receptionReports>";
        using (var input = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            ReceptionReport[] reports = PskReporter.Parse(input, "K1ABC", Noon);
            Require(reports.Length == 2 && reports[0].Mode == "FT4" && reports[0].Band == "20m"
                && reports[0].Grid == "PM95AB" && reports[0].Snr == -11
                && reports[1].Mode == "FT8" && !reports[1].Snr.HasValue, "Unexpected reports.");
        }
    }

    static string Native(DateTime time, string message)
    {
        return time.ToString("yyyyMMdd_HHmmss.fff", CultureInfo.InvariantCulture) + "(0)  " + message;
    }

    static void Decoding()
    {
        foreach (string mode in new[] { "FT8", "FT4" })
        {
            var diagnostics = new DecodeDiagnostics();
            TimeSpan period = TimeSpan.FromSeconds(mode == "FT8" ? 15 : 7.5);
            DateTime finish = Noon + period + TimeSpan.FromMilliseconds(120);
            var status = new RadioStatus { Frequency = 14074000, Mode = mode, Decoding = true };
            diagnostics.Status(status, finish.AddMilliseconds(-700));
            var decoded = new DecodedMessage { IsNew = true, Milliseconds = (uint)Noon.TimeOfDay.TotalMilliseconds,
                Mode = mode == "FT8" ? "~" : "+" };
            diagnostics.Decode(decoded, finish.AddMilliseconds(-30));
            diagnostics.Line(Native(finish, "Decoding finished"), finish);
            DateTime next = Noon + period + period;
            DateTime early = next + period - TimeSpan.FromMilliseconds(420);
            diagnostics.Line(Native(early, "Decoding finished"), early);
            decoded.Milliseconds = (uint)next.TimeOfDay.TotalMilliseconds;
            diagnostics.Decode(decoded, early.AddMilliseconds(50));
            diagnostics.Line(Native(early.AddMilliseconds(100), "Lost audio blocks: 6"), early.AddMilliseconds(100));
            DecodeSample[] rows = diagnostics.Samples(early.AddSeconds(1));
            Require(rows.Length == 3 && rows[0].Duration == 700 && rows[0].FromBoundary == 120
                && rows[1].FromBoundary == -420 && !rows[1].Duration.HasValue && rows[2].LostBlocks == 6,
                mode + " decode measurements differed.");
            Require(diagnostics.Samples(early.AddMinutes(6)).Length == 0, "The rolling period did not expire.");
        }
    }

    static void Trace()
    {
        var trace = new SessionTrace {
            FirstStatus = new RadioStatus { Mode = "FT8", Frequency = 14074000, DeCall = "K1ABC" },
            StartUtc = Noon, Options = new AutoCqOptions(),
            Frames = new[] {
                new TraceFrame { AtUtc = Noon.AddSeconds(2), Kind = TraceEvent.Timer, Connected = true },
                new TraceFrame { AtUtc = Noon.AddSeconds(2), Kind = TraceEvent.Command, Text = "Общий вызов" }
            }
        };
        string path = Path.Combine(TestWorkspace.Create(), "session.xml");
        trace.Save(path);
        SessionTrace opened = SessionTrace.Read(path);
        string result = opened.Replay(opened.Options, call => "K");
        Require(result.StartsWith("Расхождений в командах нет") && result.Contains("— 1."), result);
        var changed = opened.Options.Copy();
        changed.MonitorEnabled = true;
        changed.MonitorCalls = new[] { "JA1AAA" };
        Require(opened.Replay(changed, call => "K").StartsWith("Первое расхождение"), "Changed profile was not detected.");
    }
}
