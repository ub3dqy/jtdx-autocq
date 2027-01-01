using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Windows.Forms;
using JtdxAutoCq;

static class ProtectionTests
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    const int Dial=14074000;
    static readonly DateTime Utc=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
    static void Check(bool success)
    { if (!success) throw new Exception("Protection invariant failed"); }
    static void Set(object o,string name,object value)
    { o.GetType().GetField(name,Flags).SetValue(o,value); }
    static object Get(object o,string name)
    { return o.GetType().GetField(name,Flags).GetValue(o); }
    static bool Flag(object o,string name)
    { return (bool)o.GetType().GetProperty(name,Flags).GetValue(o,null); }
    static object Call(object o,string name,params object[] args)
    { return o.GetType().GetMethod(name,Flags).Invoke(o,args); }
    static MeterFrame Tx(int power,int ratio)
    { return new MeterFrame { Hertz=Dial,Tx=true,Mode="USB-D",Po=power,Swr=ratio,Setting=40 }; }
    static MeterFrame Rx() { return new MeterFrame { Hertz=Dial,Mode="USB-D" }; }
    static MeterHistory NewHistory()
    { return new MeterHistory { Guarding=true }; }

    internal sealed class RigDouble
    {
        internal readonly RemoteOmniRig Sink=new RemoteOmniRig();
        public int Status { get { return 4; } }
        public int Tx { get { return 0x400000; } }
        internal bool Keyed=true,Valid=true,CancelAfterPtt;
        internal int Off;
        internal RigDouble()
        {
            Set(Sink,"rig",this);
            Set(Sink,"valid",(Func<bool>)(()=>Valid));
        }
        public void SendCustomCommand(byte[] cmd,int length,string end)
        {
            string body=BitConverter.ToString(cmd,4,cmd.Length-5).Replace("-","");
            string reply;
            switch(body)
            {
                case "03": reply="03"+Icom7300.FrequencyBcd(Dial); break;
                case "1C00": reply=Keyed ? "1C0001" : "1C0000"; break;
                case "1C0000": Check(Keyed && Valid); ++Off; reply="FB"; break;
                default: throw new Exception("Unexpected write "+body);
            }
            var data=new List<byte>(cmd);
            data.AddRange(new byte[] {0xfe,0xfe,0xe0,0x94});
            for(int i=0;i<reply.Length;i+=2) data.Add(Convert.ToByte(reply.Substring(i,2),16));
            data.Add(0xfd);
            Check(length==data.Count);
            Sink.CustomReply(1,cmd,data.ToArray());
            if (body=="1C00" && CancelAfterPtt) Valid=false;
        }
    }

    static void Mode(string mode,string operation,bool lost=false,bool retune=false)
    {
        using (var form=new MainForm(true))
        {
            ((Timer)Get(form,"timer")).Stop();
            var engine=(AutoCqEngine)Get(form,"engine");
            var history=(MeterHistory)Get(form,"meterHistory");
            Set(form,"meterProfile",true);
            history.Guarding=history.Limits.StopTx=!retune;
            engine.Status.Mode=mode;
            engine.Options.MonitorEnabled=operation=="monitor";
            engine.Options.MonitorDxcc=new[] {"UA"};
            AwardSearch awards=null;
            ExpeditionSearch exp=null;
            if (operation=="awards")
            {
                var a=HamlogAward.Gunsmiths.Create();
                a.Selected=true;
                awards=new AwardSearch(new AwardCatalog { Programs=new List<AwardProgram> {a} },"K1ABC","20m",mode,engine.DxccForCall);
            }
            if (operation=="expeditions") exp=new ExpeditionSearch(new ExpeditionOptions(),new ExpeditionCatalog(),engine.DxccForCall);
            engine.Start(DateTime.UtcNow,awards,exp);
            engine.Status.Transmitting=engine.Status.TxEnabled=true;
            int halt=0;
            engine.RequestHalt=()=>++halt;
            RemoteLink link=null;
            if (operation=="remote")
            {
                link=new RemoteLink(new RemoteReply {owner="K1ABC",token=new string('a',64)},new[]{20},40);
                link.OwnerLease="lease";
                Set(form,"remote",link);
                Set(form,"remotePending","request");
                Set(form,"startingWithHistory",true);
            }
            Check(Get(form,"meters")==null);
            Call(form,"OnMeterFrame",Tx(65,79),0L,0L,Utc);
            Check(engine.Armed && halt==0);
            if (retune)
            {
                Call(form,"OnMeterContact",1L,1L,true,Dial+100000);
                Check(history.Trip.Contains("+100000 Гц") && engine.Status.Frequency==Dial);
            }
            else if (lost) Call(form,"LostDuringTx",1L);
            else Call(form,"OnMeterFrame",Tx(65,80),1L,1L,Utc);
            Check(!engine.Armed && halt==1 && history.Locked && !engine.Paused);
            Check(engine.Session.StopReason.Contains(retune ? "CI-V TX" : lost ? "Пропала связь" : "КСВ") && !Flag(form,"CanStartRadio"));
            Check(((AppPreferences)Get(form,"preferences")).IcomTrip==history.Trip);
            if (link!=null) Check(!link.Owned && link.Interlocked && Get(form,"remotePending")==null &&
                !(bool)Get(form,"startingWithHistory"));
            Call(form,"OnMeterFrame",Tx(65,100),2L,2L,Utc);
            Check(halt==1 && history.Locked);
            bool blocked=false;
            try { Call(form,"StartAutomation"); }
            catch (TargetInvocationException ex) { blocked=ex.InnerException is InvalidOperationException; }
            Check(blocked && !engine.Armed);
            long now=((Stopwatch)Get(form,"icomClock")).ElapsedMilliseconds+3;
            history.Accept(Rx(),now,now,Utc);
            Check(history.CanReset(now,true) && !history.CanReset(now,false) && !history.CanReset(now+3000,true));
            history.Acknowledge();
            Check(history.Locked);
        }
    }

    internal static void RunAll(Action<string,Action> run)
    {
        run("Meter timing separates COM, worker and UI delivery times without retaining private error text",delegate {
            var clock=new Stopwatch();
            var timing=new MeterTiming(clock,-700);
            timing.Step("OmniRig Status","1C00");
            Check(timing.Describe(2100).Contains("CI-V 1C00 · 2100 мс"));
            timing.Core();
            timing.Step("ответ","1516");
            timing.Failed(new TimeoutException("private"));
            timing.Completed();
            timing.Delivered(2500);
            string detail=timing.Describe(5000);
            Check(detail.Contains("окно AutoCQ · 2500 мс") && detail.Contains("замер за 700 мс") &&
                detail.Contains("1516 · TimeoutException") && !detail.Contains("private"));
        });
        run("Meter deadline logs pending OmniRig phase after Halt and accepts only a later RX sample in both guard modes",delegate {
            foreach (bool guard in new[]{false,true})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                Set(form,"usb",new UsbRecovery());
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=h.Limits.StopTx=guard;
                var engine=(AutoCqEngine)Get(form,"engine");
                var trace=(SessionTraceBuffer)Get(form,"sessionTrace");
                var halt=(HaltTiming)Get(form,"haltTiming");
                var now=DateTime.UtcNow;
                engine.Start(now);
                trace.Start(now,engine.Status,engine.Options,false,"Автомат CQ");
                engine.Status.Transmitting=engine.Status.TxEnabled=true;
                Call(form,"OnMeterFrame",Tx(65,40),0L,0L,Utc);
                var timing=new MeterTiming(new Stopwatch(),0);
                timing.Step("OmniRig Status","1C00");
                Set(form,"meterTiming",timing);
                Set(form,"pendingMeter",Get(form,"channel"));
                Set(form,"lastQsoUtc",now.AddSeconds(-2));
                int sent=0;
                engine.RequestHalt=delegate {
                    ++sent;
                    Check(!Array.Exists(trace.Snapshot().Frames,f=>f.Timing));
                    halt.Sent(3128,now,true,true);
                };
                Call(form,"CheckMeterDeadline",3128L);
                Check(!engine.Armed && sent==1 && !trace.Active && h.Locked==guard);
                var info=Array.FindAll(trace.Snapshot().Frames,f=>f.Timing);
                Check(info.Length==1 && info[0].Text.Contains("3128 мс") && info[0].Text.Contains("CI-V 1C00") &&
                    info[0].Text.Contains(guard ? "защита TX" : "контроль связи USB") && info[0].Text.Contains("запись QSO"));
                Call(form,"OnMeterFrame",Rx(),3100L,3300L,Utc);
                Check(Array.FindAll(trace.Snapshot().Frames,f=>f.Timing).Length==1);
                Call(form,"OnMeterFrame",Rx(),3800L,3900L,Utc);
                info=Array.FindAll(trace.Snapshot().Frames,f=>f.Timing);
                Check(info.Length==2 && info[1].Text.Contains("RX по CI-V через 772 мс") && !engine.Armed && sent==1);
            }
        });
        run("After Tune the IC-7300 must confirm RX on the same dial with a new poll and no alarm",delegate {
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                var e=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                var clock=(Stopwatch)Get(form,"icomClock");
                Func<bool> ready=()=>(bool)Call(form,"TuneReceiveConfirmed");
                e.Options.MonitorEnabled=true;
                e.Options.MonitorCalls=new[] {"W1AW"};
                e.Start(Utc);
                int halts=0;
                e.RequestHalt=()=>++halts;
                e.OnLine("20260101_000004.123(0)  Halt Tx triggered: tuning stopped",Utc.AddSeconds(4.2));
                Check(e.WaitingForTuneRx && !ready());
                e.OnLine("20260101_000004.400(0)  handle_transceiver_update PTT Off Split Off s.frequency:14074000 s.tx_frequency:0",
                    Utc.AddSeconds(4.5));
                long at=clock.ElapsedMilliseconds;
                Call(form,"OnMeterFrame",Rx(),at,at,Utc.AddSeconds(4.4));
                Check(!ready());
                h.SampleUtc=Utc.AddSeconds(4.6);
                Check(ready());
                h.Live.Tx=true;
                Check(!ready());
                h.Live.Tx=false;
                h.Checking=true;
                Check(!ready());
                h.Checking=false;
                h.Trip="latched";
                Check(!ready());
                h.ResetTrip();
                Check(ready());
                Call(form,"OnMeterContact",at+1,at+1,false,Dial+55);
                e.Tick(Utc.AddSeconds(5),true,true);
                Check(halts==1 && h.Locked && !e.Armed && !e.WaitingForTuneRx);
            }
        });
        foreach (string mode in new[] {"FT8","FT4"})
            foreach (string operation in new[] {"cq","monitor","awards","expeditions","remote"})
                run("Dial "+mode+" "+operation+" stops on the first CI-V contact even with Po/SWR disabled",
                    ()=>Mode(mode,operation,false,true));
        run("Dial guard ignores old and mixed data, stops an RX retune, and stays stopped on return",delegate {
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                var e=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                Set(form,"meterProfile",true);
                h.Limits.StopTx=false;
                int halts=0;
                e.RequestHalt=()=>++halts;
                Call(form,"OnMeterContact",1L,1L,false,Dial+10000);
                Check(!h.Locked && halts==0);
                Call(form,"OnMeterFrame",Rx(),2L,2L,Utc);
                e.Start(Utc);
                Call(form,"OnMeterContact",2L,3L,false,Dial+10000);
                Call(form,"OnMeterContact",3L,3003L,false,Dial+10000);
                Call(form,"OnMeterContact",4L,5L,true,0);
                Call(form,"OnMeterContact",6L,6L,true,Dial);
                Check(e.Armed && !h.Locked && halts==0);
                e.RequestPause(Utc.AddSeconds(1));
                Call(form,"OnMeterContact",7L,7L,false,Dial-1);
                Check(!e.Armed && !e.PauseRequested && h.Locked && h.Trip.Contains("-1 Гц") && halts==1);
                Check(!h.CanReset(8,true));
                Call(form,"OnMeterFrame",Rx(),9L,9L,Utc);
                e.Tick(Utc.AddSeconds(45),true);
                Check(!e.Armed && h.Locked && h.CanReset(10,true) && halts==1);
            }
        });
        run("A changed UDP dial cancels a paused session and Halt TX precedes the stop notice",delegate {
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                var e=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                e.Start(Utc);
                Call(e,"EnterPaused",Utc.AddSeconds(1));
                Check(e.Armed && e.Paused);
                string order="";
                e.RequestHalt=()=>order+="H";
                e.Notice=msg=>order+="N";
                var status=new RadioStatus { Frequency=Dial+55,Mode="FT8",DeCall="K1ABC",TxFirst=true };
                Call(form,"ObserveStatusDial",status);
                e.OnStatus(status,Utc.AddSeconds(2));
                Check(!e.Armed && !e.Paused && order=="HN" && h.Locked && h.Trip.Contains("+55 Гц"));
            }
        });
        run("Diagnose JTDX band choices separately from measured dial changes",delegate {
            int hz;
            string line="20260101_000000.100(0)  Band changed from bandComboBox, frequency: 7074000";
            Check(DialFrequency.BandRequest(line,out hz) && hz==7074000);
            Check(!DialFrequency.BandRequest("text "+line,out hz));
            Check(!DialFrequency.BandRequest(line+"0Hz",out hz));
            string source;
            Check(!DialFrequency.FromLog(line,out hz,out source));
        });
        run("Observe only complete CI-V dial writes delivered by OmniRig for the IC-7300",delegate {
            var log=new List<string>();
            var rig=new RemoteOmniRig {ObservedDial=log.Add};
            Action<int,string> receive=(n,hex)=>{
                var bytes=new byte[hex.Length/2];
                for(int i=0;i<bytes.Length;++i) bytes[i]=Convert.ToByte(hex.Substring(2*i,2),16);
                rig.CustomReply(n,bytes,new byte[0]);
            };
            string bcd=Icom7300.FrequencyBcd(Dial);
            receive(2,Icom7300.Frame("05"+bcd));
            receive(1,"FEFE95E005"+bcd+"FD");
            receive(1,Icom7300.Frame("03"));
            receive(1,Icom7300.Frame("2500"));
            receive(1,Icom7300.Frame("05FF00000000"));
            receive(1,Icom7300.Frame("050000000000"));
            receive(1,Icom7300.Frame("2502"+bcd));
            Check(log.Count==0);
            foreach (string op in new[]{"05","2500","2501"})
                receive(1,Icom7300.Frame(op+bcd));
            Check(log.Count==3 && log.TrueForAll(s=>s.Contains("14074000 Гц") && s.Contains("источник неизвестен")));
            Check(Get(rig,"received")==null);
        });
        run("Dial guard protects a manual JTDX transmission and cancels a pending session start",delegate {
            foreach (bool manual in new[] {false,true})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                var e=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Limits.StopTx=false;
                Set(form,"startingWithHistory",!manual);
                Set(form,"pendingDialHz",(ulong)Dial);
                e.Status.TxEnabled=e.Status.Transmitting=manual;
                int halt=0;
                e.RequestHalt=()=>++halt;
                var changed=manual ? Tx(50,12) : Rx();
                changed.Hertz-=10000;
                Call(form,"OnMeterFrame",changed,1L,1L,Utc);
                Check(h.Locked && halt==1 && !(bool)Get(form,"startingWithHistory") && !e.Armed);
            }
        });
        run("RC10 stale UDP dial is overridden by PTT Off and the FT8 or FT4 TX header",delegate {
            foreach(string header in new[] {
                "handle_transceiver_update PTT Off Split Off s.frequency:3673000 s.tx_frequency:0",
                "JTDX v2.2.160-32A-rc10 Transmitting 3.583 MHz + 2157Hz  FT8:  CQ K1ABC FN20",
                "Retransmitting 3,583001 MHz + 2850Hz FT4:  DL1AAA K1ABC -09"})
            using(var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                var e=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                Set(form,"meterProfile",true);
                h.Limits.StopTx=false;
                e.Status.Frequency=3573000;
                if(header.Contains("FT4")) e.Status.Mode="FT4";
                e.Start(Utc);
                int halts=0,cq=0;
                e.RequestHalt=()=>++halts;
                e.RequestCq=()=>++cq;
                Call(form,"ReadRadioLine","20251231_235959.900(0)  "+header);
                Call(form,"ReadRadioLine","20260101_000000.100(0)  handle_transceiver_update PTT Off Split On s.frequency:3673000 s.tx_frequency:0");
                Call(form,"ReadRadioLine","20260101_000000.200(0)  handle_transceiver_update PTT Off Split Off s.frequency:0 s.tx_frequency:0");
                Call(form,"ReadRadioLine","20260101_000000.300(0)  handle_transceiver_update PTT Off Split Off s.frequency:3573000 s.tx_frequency:14074000");
                Call(form,"ReadRadioLine","20260101_000000.400(0)  annotation "+header);
                Check(halts==0 && e.Armed);
                Call(form,"ReadRadioLine","20260101_000014.068(0)  "+header);
                e.Tick(Utc.AddSeconds(28),true);
                Check(halts==1 && !e.Armed && h.Locked && cq==0 && e.Status.Frequency==3573000);
                Check(h.Trip.Contains(header.Contains("PTT") ? "+100000 Гц" : header.Contains("FT4") ? "+10001 Гц" : "+10000 Гц"));
            }
        });
        run("A timely CI-V reply queued behind a slow UI keeps the query time and respects cancellation",delegate {
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Check(form.Handle!=IntPtr.Zero);
                var clock=(Stopwatch)Get(form,"icomClock");
                var lane=(OmniRigChannel)Get(form,"channel");
                Set(form,"pendingMeter",lane);
                int epoch=(int)Get(form,"meterEpoch");
                long sample=clock.ElapsedMilliseconds;
                var h=(MeterHistory)Get(form,"meterHistory");
                int deliveries=0;
                Action<long> receive=at=>{ ++deliveries; Call(form,"OnMeterFrame",Rx(),sample,at,Utc); };
                Call(form,"PostMeterResult",lane,epoch,sample,receive);
                // Delay only the UI callback beyond the 1100 ms I/O budget.
                System.Threading.Thread.Sleep(1150);
                Application.DoEvents();
                Check(deliveries==1 && h.Last==sample && h.Live!=null);
                Call(form,"PostMeterResult",lane,epoch,sample,receive); // actual late I/O
                Application.DoEvents();
                Check(deliveries==1);
                Call(form,"PostMeterResult",lane,epoch,clock.ElapsedMilliseconds,receive);
                Set(form,"meterEpoch",epoch+1);
                Application.DoEvents();
                Check(deliveries==1);
                Call(form,"PostMeterResult",lane,epoch+1,clock.ElapsedMilliseconds,receive);
                lane.Retired=true;
                Application.DoEvents();
                Check(deliveries==1 && !h.FreshRx(sample+3000));
            }
        });
        run("USB link watchdog retries a matching reply in warning-only monitoring without relaxing loss detection",delegate {
            foreach (string mode in new[]{"FT8","FT4"})
            foreach (string kind in new[]{"rx","tx","noReply","wrongDial","wrongPtt","timeout"})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                Set(form,"usb",new UsbRecovery());
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=h.Limits.StopTx=false;
                var engine=(AutoCqEngine)Get(form,"engine");
                engine.Options.MonitorEnabled=true;
                engine.Options.MonitorDxcc=new[] {"UA"};
                engine.Status.Mode=mode;
                engine.Start(DateTime.UtcNow);
                int halt=0;
                engine.RequestHalt=()=>++halt;
                bool tx=kind=="tx";
                engine.Status.Transmitting=engine.Status.TxEnabled=tx;
                Call(form,"OnMeterFrame",tx ? Tx(65,40) : Rx(),0L,0L,Utc);
                if (kind!="noReply") h.Contact(2900,tx || kind=="wrongPtt",kind=="wrongDial" ? Dial+55 : Dial);
                Call(form,"CheckMeterDeadline",3219L);
                if (kind=="rx" || tx || kind=="timeout")
                {
                    Check(h.Checking && h.Last==0 && engine.Armed && halt==0 && !h.FreshRx(3219));
                    if (kind!="timeout")
                    {
                        Call(form,"OnMeterFrame",tx ? Tx(65,40) : Rx(),3280L,3461L,Utc);
                        Check(!h.Checking && !h.Locked && engine.Armed && halt==0);
                        continue;
                    }
                    h.Contact(3850,false,Dial);
                    Call(form,"CheckMeterDeadline",4000L);
                }
                Check(!engine.Armed && halt==1 && !h.Locked && !h.Checking && h.Live==null);
            }
        });
        run("A locked meter keeps the last complete RX display while the next protection sample arrives",delegate {
            using (var main=new MainForm(true))
            {
                ((Timer)Get(main,"timer")).Stop();
                Set(main,"meterProfile",true);
                var h=(MeterHistory)Get(main,"meterHistory");
                h.Trip="Test trip";
                Set(main,"demo",false);
                using(var dialog=(Form)Call(main,"MeterDemoForm","rx"))
                {
                    Set(main,"meters",dialog);
                    var display=Get(dialog,"display");
                    var clear=(Button)Get(dialog,"clear");
                    var clock=(Stopwatch)Get(main,"icomClock");
                    long now=clock.ElapsedMilliseconds;
                    var complete=Rx(); complete.Signal=150;
                    Call(main,"OnMeterFrame",complete,now,now,Utc);
                    Check(clear.Enabled && Get(display,"shown")==complete);
                    Set(main,"waitingDetails",true);
                    var core=Rx();
                    Call(main,"OnMeterFrame",core,now+1,now+1,Utc);
                    Check(h.Live==core && Get(display,"shown")==complete);
                    Set(main,"repairBlocked",true);
                    var next=Rx(); next.Signal=153;
                    Call(main,"CompleteMeterDetails",next,now+1);
                    Check(!clear.Enabled && Get(display,"shown")==next &&
                        ((string)Get(display,"ResetMessage")).Contains("Подготовить"));
                    Call(main,"OnMeterFrame",Tx(20,40),now+2,now+2,Utc);
                    Check(((MeterFrame)Get(display,"shown")).Tx && !clear.Enabled);
                    Set(main,"meters",null);
                }
                Set(main,"demo",true);
            }
        });
        run("Brief meter delay during RX to TX handoff keeps the active session only with fresh matching CI-V",delegate {
            foreach (string mode in new[]{"FT8","FT4"})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                var engine=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=true;
                Set(form,"meterProfile",true);
                engine.Status.Mode=mode;
                engine.Start(DateTime.UtcNow);
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                int halt=0;
                engine.RequestHalt=()=>++halt;
                Call(form,"OnMeterFrame",Rx(),0L,0L,Utc);
                h.Contact(2740,true,Dial);
                Call(form,"CheckMeterDeadline",3020L);
                Check(h.Checking && h.Last==0 && !h.FreshRx(3020) && !h.Locked && engine.Armed && halt==0);
                Call(form,"OnMeterFrame",Tx(65,40),3100L,3350L,Utc);
                Check(!h.Checking && !h.Locked && h.Last==3100 && engine.Armed && halt==0);
                Call(form,"OnMeterFrame",Tx(65,80),3700L,3800L,Utc);
                Check(h.Locked && h.Trip.Contains("КСВ") && !engine.Armed && halt==1);
            }
        });
        run("No hardware reply, stale reply, wrong frequency or conflicting PTT never extend the three-second deadline",delegate {
            foreach (string kind in new[]{"none","old","wrong","rx","future"})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                var engine=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=true;
                Set(form,"meterProfile",true);
                engine.Start(DateTime.UtcNow);
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                int halt=0;
                engine.RequestHalt=()=>++halt;
                Call(form,"OnMeterFrame",Tx(65,40),0L,0L,Utc);
                if (kind!="none") h.Contact(kind=="old" ? 2000 : kind=="future" ? 3200 : 2900,
                    kind!="rx",kind=="wrong" ? Dial+55 : Dial);
                Call(form,"CheckMeterDeadline",2999L);
                Check(!h.Locked && engine.Armed && halt==0);
                Call(form,"CheckMeterDeadline",3000L);
                Check(h.Locked && !engine.Armed && halt==1 && !h.Checking && h.Live==null);
                Call(form,"CheckMeterDeadline",4200L);
                Check(halt==1 && !h.CanReset(4200,true));
            }
        });
        run("Repeated partial replies cannot prolong TX beyond the fixed limit or bypass an explicit CAT or USB fault",delegate {
            foreach (string kind in new[]{"cat","usb","missing","timeout"})
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                var engine=(AutoCqEngine)Get(form,"engine");
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=true;
                Set(form,"meterProfile",true);
                engine.Start(DateTime.UtcNow);
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                int halt=0;
                engine.RequestHalt=()=>++halt;
                Call(form,"OnMeterFrame",Tx(65,40),0L,0L,Utc);
                h.Contact(2500,true,Dial);
                Call(form,"CheckMeterDeadline",3000L);
                Check(h.Checking && engine.Armed && halt==0);
                if (kind=="cat") { Set(form,"cat",new CatRecovery()); Call(form,"CatFault"); }
                else if (kind=="usb") Call(form,"LatchLinkLoss",3100L,true,"USB");
                else if (kind=="missing") Call(form,"CheckMeterDeadline",3500L);
                else
                {
                    h.Contact(3800,true,Dial);
                    Call(form,"CheckMeterDeadline",3999L);
                    Check(h.Checking && h.Last==0 && engine.Armed && halt==0);
                    Call(form,"CheckMeterDeadline",4000L);
                }
                Check(h.Locked && !engine.Armed && halt==1 && !h.Checking);
                Call(form,"OnMeterFrame",Rx(),4300L,4450L,Utc);
                Check(h.Locked && !engine.Armed);
            }
        });
        run("Partial hardware TX cannot confirm receive or unlock a stopped station",delegate {
            var h=NewHistory();
            h.Accept(Rx(),0,0,Utc);
            h.Contact(500,true,Dial);
            Check(!h.FreshRx(501) && !h.CanReset(501,true));
            h.Contact(600,false,Dial);
            Check(!h.FreshRx(601) && h.LinkLost(3200,false,Dial));
            h.Contact(3400,false,Dial);
            Check(!h.CanReset(3401,true));
            h.Accept(Rx(),3600,3620,Utc);
            Check(h.CanReset(3621,true));
        });
        run("USB lost mid TX: persisted lock, HaltTX, no restart in FT8/FT4 including remote and all target modes",delegate {
            foreach (string mode in new[]{"FT8","FT4"})
                foreach (string action in new[]{"cq","monitor","awards","expeditions","remote"})
                    Mode(mode,action,true);
        });
        run("Hardware stuck TX even after JTDX RX: alarm survives loss and only fresh hardware RX allows reset",delegate {
            var h=NewHistory();
            h.Accept(Rx(),0,0,Utc);
            Check(!h.LinkLost(1000,false,Dial));
            h.Accept(Tx(66,0),1200,1200,Utc);
            Check(h.LinkLost(4300,false,Dial) && h.Locked && !h.LinkLost(4301,true,Dial));
            Check(!h.CanReset(4302,true) && h.EmergencyFrequency(5300)==0);
            h.Accept(Tx(65,0),5500,5500,Utc);
            Check(h.EmergencyFrequency(5510)==Dial && !h.CanReset(5520,true));
            h.Accept(Rx(),6000,6000,Utc);
            Check(h.Locked && h.EmergencyFrequency(6300)==0 && h.CanReset(6300,true));
            h.ResetTrip();
            Check(h.LinkLost(7000,true,Dial) && !h.CanReset(7100,true));
        });
        run("A delayed explicit CAT error at TX must trip even if JTDX already reports RX",delegate {
            using (var form=new MainForm(true))
            {
                ((Timer)Get(form,"timer")).Stop();
                Set(form,"meterProfile",true);
                Set(form,"cat",new CatRecovery());
                var h=(MeterHistory)Get(form,"meterHistory");
                h.Guarding=true;
                h.Accept(Rx(),0,0,Utc);
                Call(form,"IcomError","Halt Tx triggered at RX: Rig control error: Rig went offline");
                Check(!h.Locked);
                Call(form,"IcomError","Halt Tx triggered at TX: Rig control error: Rig went offline");
                Check(h.Locked && !Flag(form,"CanResetMeter") && !Flag(form,"CanStartRadio"));
            }
        });
        run("Protection persists defaults, custom thresholds and alarm across restart",delegate {
            string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var store=new AppPreferencesStore(dir);
                string file=Path.Combine(dir,"preferences.xml");
                File.WriteAllText(file,"<AppPreferences />");
                var pref=store.Load();
                Check(pref.IcomProtection.StopTx && pref.IcomProtection.SwrTenths==20 &&
                    pref.IcomProtection.LowPo==0 && pref.IcomProtection.DelayMs==2000);
                pref.IcomProtection=new MeterLimits { SwrTenths=17,LowPo=4,DelayMs=1500 };
                pref.IcomTrip="КСВ 2,00";
                store.Save(pref);
                var saved=new AppPreferencesStore(dir).Load();
                Check(saved.IcomProtection.SwrTenths==17 && saved.IcomProtection.LowPo==4 &&
                    saved.IcomProtection.DelayMs==1500 && saved.IcomTrip==pref.IcomTrip);
                Check(MeterLimits.Validated(new MeterLimits { SwrTenths=99 }).SwrTenths==20);
                var h=new MeterHistory { Trip=saved.IcomTrip };
                Check(h.Locked && !h.CanReset(0,true) && h.EmergencyFrequency(1800)==0);
                h.Accept(Rx(),0,0,Utc);
                Check(h.CanReset(0,true));
            }
            finally { File.Delete(Path.Combine(dir,"preferences.xml")); Directory.Delete(dir); }
        });
        run("Protection compares the measured Po and SWR including exact thresholds",delegate {
            var h=NewHistory();
            h.Limits.SwrTenths=15;
            h.Accept(Tx(21,47),0,1,Utc);
            Check(!h.TripIfNeeded(1));
            h.Accept(Tx(21,48),100,110,Utc);
            Check(h.TripIfNeeded(110) && !h.TripIfNeeded(112));
            h=NewHistory();
            h.Limits.LowPo=5; h.Limits.DelayMs=1500;
            h.Accept(Tx(21,0),0,0,Utc);
            h.Accept(Tx(21,0),1499,1499,Utc);
            Check(!h.TripIfNeeded(1499));
            h.Accept(Tx(21,0),1500,1500,Utc);
            Check(h.TripIfNeeded(1500) && h.Trip.Contains("Po 5"));
        });
        run("Protection rejects stale, missing and brief low-Po samples and resets on RX",delegate {
            var h=NewHistory();
            h.Accept(Tx(0,120),0,0,Utc);
            h.Accept(Tx(64,0),600,600,Utc);
            h.Accept(Tx(0,-1),1800,1800,Utc);
            h.InterruptLowPower();
            h.Accept(Tx(0,-1),3900,3900,Utc);
            Check(!h.TripIfNeeded(3900));
            h.Accept(Rx(),4000,4000,Utc);
            h.Accept(Tx(0,-1),6100,6100,Utc);
            h.Accept(Tx(-1,120),8100,8100,Utc);
            h.Accept(Tx(10,120),8200,11200,Utc);
            Check(!h.TripIfNeeded(11200) && h.Expire(11200));
            h.Accept(Tx(0,-1),11500,11500,Utc);
            h.Accept(Tx(0,-1),13500,13500,Utc);
            Check(h.TripIfNeeded(13500));
        });
        run("Protection retries Halt TX and bounds fallback to the original live TX",delegate {
            var h=NewHistory();
            h.Accept(Tx(60,120),100,100,Utc);
            h.TripIfNeeded(100);
            Check(!h.RetryHalt(849,true) && h.RetryHalt(850,true) && !h.RetryHalt(851,true));
            Check(h.EmergencyFrequency(999)==0 && h.EmergencyFrequency(1000)==Dial);
            h.Accept(Rx(),1100,1100,Utc);
            Check(h.EmergencyFrequency(1200)==0 && !h.RetryHalt(1600,false));
            h.Accept(Tx(100,50),1800,1800,Utc);
            Check(h.EmergencyFrequency(1900)==0 && h.RetryHalt(2000,true));
            h=NewHistory();
            h.Accept(Tx(80,120),0,0,Utc); h.TripIfNeeded(0);
            h.Accept(Tx(80,120),7900,7900,Utc);
            Check(h.EmergencyFrequency(8000)==0);
        });
        run("Protection backup sends only CI-V RX with fresh matching frequency and PTT",delegate {
            var radio=new RigDouble();
            Call(radio.Sink,"EmergencyReceive",Dial+55);
            radio.Keyed=false;
            Call(radio.Sink,"EmergencyReceive",Dial);
            Check(radio.Off==0);
            radio.Keyed=true;
            Call(radio.Sink,"EmergencyReceive",Dial);
            Check(radio.Off==1);
            radio.CancelAfterPtt=true;
            Call(radio.Sink,"EmergencyReceive",Dial);
            Check(radio.Off==1);
        });
        run("Protection warning-only option and unrelated rig cannot trip",delegate {
            var h=NewHistory();
            h.Limits.StopTx=false;
            h.Accept(Tx(21,130),0,0,Utc);
            Check(h.CanAcknowledge==false && !h.TripIfNeeded(0) && h.Alert!="");
            h.Limits.StopTx=true;
            h.Guarding=false;
            Check(!h.TripIfNeeded(0));
        });
        foreach (string mode in new[] {"FT8","FT4"})
            foreach (string operation in new[] {"cq","monitor","awards","expeditions","remote"})
                run("Protection "+mode+" "+operation+" stops, disarms and latches without an open panel",()=>Mode(mode,operation));
        run("Protection stops manual JTDX TX and blocks reset until hardware RX",delegate {
            using (var main=new MainForm(true))
            {
                ((Timer)Get(main,"timer")).Stop();
                var engine=(AutoCqEngine)Get(main,"engine");
                var h=(MeterHistory)Get(main,"meterHistory");
                Set(main,"meterProfile",true);
                Set(main,"jtdxPresent",true); Set(main,"nativeStatusSeen",true);
                Set(main,"client",new IPEndPoint(IPAddress.Loopback,4321)); Set(main,"clientId","JTDX");
                Set(main,"clientVersion","2.2.160-32A-rc10"); Set(main,"lastSeen",DateTime.UtcNow);
                h.Guarding=true;
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                Call(main,"OnMeterFrame",Tx(0,-1),0L,0L,Utc);
                Call(main,"OnMeterFrame",Tx(0,-1),2000L,2000L,Utc);
                Check(h.Locked && !engine.Status.Transmitting && !engine.Status.TxEnabled && !Flag(main,"CanResetMeter"));
                Check(!engine.Armed);
            }
        });
        foreach (bool dial in new[] {false,true})
        run((dial ? "Dial" : "Protection")+" background poll issues full UDP Halt TX to an isolated JTDX endpoint",delegate {
            using (var main=new MainForm(true))
            using (var bridge=new UdpBridge(0,"JTDX"))
            using (var peer=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            {
                ((Timer)Get(main,"timer")).Stop();
                peer.Client.ReceiveTimeout=1000;
                byte[] packet;
                using (var w=new QtWriter(3,"JTDX",2)) packet=w.Bytes();
                peer.Send(packet,packet.Length,new IPEndPoint(IPAddress.Loopback,bridge.Port));
                for(int n=0;n<100 && bridge.Client==null;n++)
                { System.Threading.Thread.Sleep(3); bridge.Poll(); }
                Check(peer.Client.LocalEndPoint.Equals(bridge.Client));
                var h=(MeterHistory)Get(main,"meterHistory");
                var engine=(AutoCqEngine)Get(main,"engine");
                Set(main,"bridge",bridge);
                Set(main,"client",bridge.Client); Set(main,"clientId","JTDX"); Set(main,"schema",2u);
                Set(main,"clientVersion","2.2.160-32A-rc10"); Set(main,"lastSeen",DateTime.UtcNow);
                Set(main,"meterProfile",true); Set(main,"nativeStatusSeen",true); Set(main,"jtdxPresent",true);
                Set(main,"usbReading",true); // No COM worker, inject verified readbacks instead.
                h.Limits.StopTx=!dial;
                Call(main,"MeterTick");
                Check(h.Guarding==!dial && Get(main,"meters")==null && (bool)Get(main,"meterPolling") && Flag(main,"MeterBlocked"));
                Call(main,"OnMeterFrame",Rx(),0L,0L,Utc);
                engine.Start(DateTime.UtcNow);
                var trace=(SessionTraceBuffer)Get(main,"sessionTrace");
                trace.Start(DateTime.UtcNow,engine.Status,engine.Options,false,"Автомат CQ");
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                Action original=engine.RequestHalt;
                engine.RequestHalt=delegate {
                    Set(main,"demo",false); // Use the real packet writer with our own loopback peer only.
                    try { original(); } finally { Set(main,"demo",true); }
                };
                if (dial) Call(main,"OnMeterContact",1L,1L,true,Dial+10000);
                else Call(main,"OnMeterFrame",Tx(65,80),1L,1L,Utc);
                var sender=new IPEndPoint(IPAddress.Loopback,0);
                byte[] received=peer.Receive(ref sender);
                var halt=QtPacket.Parse(received);
                Check(sender.Port==bridge.Port && halt.Id=="JTDX" && halt.Schema==2 && halt.Type==8 &&
                    received.Length==21 && received[20]==0 && h.Locked && !engine.Armed);
                Check(!trace.Active && Array.Exists(trace.Snapshot().Frames,f=>f.Timing && f.Kind==TraceEvent.Command && f.Text=="Стоп TX"));
                string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss.fff",System.Globalization.CultureInfo.InvariantCulture);
                Call(main,"ReadRadioLine",stamp+"(0)  Halt Tx triggered at TX: UDP request 14.074 MHz FT8: CQ K1ABC FN20");
                Call(main,"ReadRadioLine",stamp+"(0)  handle_transceiver_update PTT Off Split Off s.frequency:14074000 s.tx_frequency:0");
                Check(Array.Exists(trace.Snapshot().Frames,f=>f.Timing && f.Text.Contains("JTDX UDP (TX)")) &&
                    Array.Exists(trace.Snapshot().Frames,f=>f.Timing && f.Text.Contains("PTT Off через")));
            }
        });
        run("Protection stays latched after closing panel, resets on RX without starting TX",delegate {
            using (var main=new MainForm(true))
            {
                ((Timer)Get(main,"timer")).Stop();
                var engine=(AutoCqEngine)Get(main,"engine");
                var h=(MeterHistory)Get(main,"meterHistory");
                var clock=(Stopwatch)Get(main,"icomClock");
                Set(main,"meterProfile",true);
                h.Guarding=true;
                engine.Start(DateTime.UtcNow);
                Call(main,"OnMeterFrame",Tx(21,80),0L,0L,Utc);
                Check(!Flag(main,"CanResetMeter") && h.Locked && !engine.Armed);
                System.Threading.Thread.Sleep(3);
                long now=clock.ElapsedMilliseconds;
                Call(main,"OnMeterFrame",Rx(),now,now,Utc);
                Check(Flag(main,"CanResetMeter") && !Flag(main,"CanStartRadio"));
                Call(main,"ResetMeterTrip");
                Check(!h.Locked && Flag(main,"CanStartRadio") && !engine.Armed &&
                    !engine.Status.TxEnabled && ((AppPreferences)Get(main,"preferences")).IcomTrip=="");
            }
        });
    }
}
