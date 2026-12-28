using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using JtdxAutoCq;

static class TunerTests
{
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber] int line=0)
    { if (!ok) throw new Exception("IC-7300 tuner check failed at line "+line); }

    sealed class Radio
    {
        internal readonly List<string> Calls=new List<string>();
        internal string State="1C0101", Ptt="1C0000", Reply="FB";
        internal string Ask(string cmd,int n)
        {
            Calls.Add(cmd);
            if (cmd=="1C01" && n==3) return State;
            if (cmd=="03" && n==6) return "030030570300";
            if (cmd=="1C00" && n==3) return Ptt;
            if (n!=1 || cmd!="1C0100" && cmd!="1C0101" && cmd!="1C0102") throw new Exception(cmd);
            if (Reply==null) throw new TimeoutException();
            return Reply;
        }
    }

    static readonly DateTime Start=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
    static readonly DateTime End=Start.AddMilliseconds(8350);
    static readonly DateTime Off=End.AddMilliseconds(344);
    const string TuneEnd="20260101_000008.350(0)  Halt Tx triggered: tuning stopped";
    const string PttOff="20260101_000008.694(0)  handle_transceiver_update PTT Off Split Off s.frequency:14074000 s.tx_frequency:0";

    static RadioStatus Rx(string mode="FT8")
    { return new RadioStatus { Mode=mode, Frequency=14074000, DeCall="K1ABC", DxCall="", TxFirst=true }; }

    static AutoCqEngine Monitor(string mode="FT8",string operation="monitor")
    {
        var e=new AutoCqEngine { UseNativeSelection=true };
        e.Options.MonitorEnabled=operation=="monitor";
        e.Options.MonitorCalls=new[] {"W1AW"};
        e.OnStatus(Rx(mode), Start);
        AwardSearch awards=null;
        if (operation=="awards")
        {
            var a=HamlogAward.Gunsmiths.Create();
            a.Selected=true;
            awards=new AwardSearch(new AwardCatalog { Programs=new List<AwardProgram> {a} },"K1ABC","20m",mode,e.DxccForCall);
        }
        e.Start(Start,awards,operation=="expeditions"
            ? new ExpeditionSearch(new ExpeditionOptions(),new ExpeditionCatalog(),e.DxccForCall) : null);
        return e;
    }

    internal static void RunAll(Action<string,Action> run)
    {
        run("A latched alarm blocks match and exit from bypass, including a click before repaint",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"tuner"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var tune=(Button)form.Controls.Find("icomTune",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                Func<bool,bool> can=start=>(bool)type.GetMethod("CanRequestTuner",Flags).Invoke(form,new object[]{h.Last,start});
                Action refresh=()=>type.GetMethod("RefreshMeters",Flags).Invoke(form,null);
                Check(tune.Enabled && bypass.Enabled && can(true));
                h.Limits.StopTx=false;
                h.TripDial(2001,3573000,"dial");
                Check(!can(true) && !can(false));
                h.Accept(new MeterFrame { Hertz=3573000,Tuner=TunerState.On },2300,2300,Start);
                refresh();
                Check(!tune.Enabled && !can(true) && can(false) && bypass.Enabled && label.Text.Contains("заблокирована"));
                h.Accept(new MeterFrame { Hertz=3573000,Tuner=TunerState.Off },3000,3000,Start);
                refresh();
                Check(!tune.Enabled && !bypass.Enabled && !can(false) && !can(true));
                h.ResetTrip();
                refresh();
                Check(tune.Enabled && bypass.Enabled && can(true) && can(false));
            }
        });
        foreach (var mode in new[] {"FT8","FT4"})
        foreach (var op in new[] {"monitor","awards","expeditions"})
            run("Tune in idle "+mode+" "+op+" preserves queue and deadline until confirmed RX",delegate {
                var e=Monitor(mode,op);
                var session=e.Session;
                var until=e.SessionDeadline;
                int halts=0,calls=0;
                e.RequestHalt=()=>++halts;
                e.RequestCallerReply=d=>++calls;
                var tx=Rx(mode);
                tx.Transmitting=true;
                e.OnStatus(tx,Start.AddSeconds(3));
                e.OnLine(TuneEnd,End);
                Check(e.Armed && e.WaitingForTuneRx && e.Monitoring);
                e.OnDecode(new DecodedMessage { IsNew=true,Mode=mode=="FT8" ? "~" : "+",Snr=-10,
                    DeltaFrequency=1250,Message="K1ABC W2ABC -03",Milliseconds=0 },End);
                e.Tick(End,true,true);
                Check(e.WaitingForTuneRx && e.Waiting.Rows.Count==1 && calls==0);
                e.OnLine(PttOff,Off);
                e.Tick(Off,true,false);
                e.OnStatus(Rx(mode),Off.AddMilliseconds(10));
                e.Tick(Off.AddMilliseconds(100),true,false);
                Check(e.WaitingForTuneRx && calls==0 && e.Armed);
                e.Tick(Off.AddSeconds(1),true,true);
                Check(e.Monitoring && e.Session==session && e.SessionDeadline==until && !e.WaitingForTuneRx);
                e.Tick(Off.AddSeconds(1.2),true);
                Check(calls==1 && halts==0 && e.IncomingMonitorCall=="W2ABC");
            });
        run("An old PTT Off, missing PTT Off or missing hardware RX cannot release a tune wait",delegate {
            foreach (var reply in new[] {"",PttOff.Replace("08.694","08.100"),PttOff})
            {
                var e=Monitor();
                int halts=0;
                e.RequestHalt=()=>++halts;
                e.OnLine(TuneEnd,End);
                e.OnLine(reply,Off);
                e.Tick(Off.AddSeconds(1),true,reply!=PttOff);
                Check(e.WaitingForTuneRx);
                e.Tick(End.AddSeconds(6),true,true);
                Check(!e.Armed && !e.WaitingForTuneRx && halts==1);
            }
        });
        run("Manual stop, other TX, new dial, watchdog, disconnect or expiry override tuning",delegate {
            foreach (var reason in new[] {"stop","button","newtx","dial","status","watchdog","disconnect","expiry"})
            {
                var e=Monitor();
                e.OnLine(TuneEnd,End);
                if (reason=="stop") e.Stop("stop",true);
                if (reason=="button") e.OnLine("Halt Tx triggered at RX: button",End);
                if (reason=="newtx") e.OnLine("20260101_000008.500(0)  ptt1Timer started",End);
                if (reason=="dial") e.OnLine(PttOff.Replace("14074000","14074055"),Off);
                if (reason=="status" || reason=="watchdog")
                {
                    var changed=Rx();
                    if (reason=="status") changed.Frequency+=55;
                    else changed.Watchdog=true;
                    e.OnStatus(changed,End);
                }
                e.OnLine(PttOff,Off);
                e.Tick(reason=="expiry" ? e.SessionDeadline : Off,reason!="disconnect",true);
                e.OnStatus(Rx(),Off.AddSeconds(1));
                e.Tick(Off.AddSeconds(2),true,true);
                Check(!e.Armed && !e.WaitingForTuneRx);
            }
        });
        run("A tune event cannot restart CQ or an interrupted call, or cancel a pause",delegate {
            var cq=Monitor("FT8","cq");
            cq.OnLine(TuneEnd,End);
            Check(!cq.Armed);
            var active=Monitor();
            active.OnDecode(new DecodedMessage { IsNew=true,Mode="~",Snr=-10,DeltaFrequency=1250,
                Message="K1ABC W2ABC -03",Milliseconds=0 },Start.AddSeconds(1));
            active.Tick(Start.AddSeconds(1),true);
            Check(active.IncomingMonitorCall=="W2ABC");
            active.OnLine(TuneEnd,End);
            Check(!active.Armed);
            var paused=Monitor();
            paused.OnLine(TuneEnd,End);
            paused.RequestPause(End);
            paused.OnLine(PttOff,Off);
            paused.Tick(Off,true,true);
            paused.Tick(Off.AddSeconds(1),true);
            Check(paused.Paused && paused.Armed && !paused.WaitingForTuneRx);
        });
        run("Tuner feedback distinguishes radio OFF, ON, tuning and missing CI-V data",delegate {
            var r=new Radio();
            Check(IcomMeters.Allowed("1C01",3) && !IcomMeters.Allowed("1C01",1));
            foreach (var write in new[] {"1C0100","1C0101","1C0102"})
                for (int n=0;n<10;++n) Check(!IcomMeters.Allowed(write,n));
            Check(IcomTuner.Read(r.Ask)==TunerState.On);
            r.State="1C0100"; Check(IcomTuner.Read(r.Ask)==TunerState.Off);
            r.State="1C0102"; Check(IcomTuner.Read(r.Ask)==TunerState.Tuning);
            foreach (string invalid in new[] {null,"","FB","FA","1C0000","1C0103","1C010000"})
            { r.State=invalid; Check(IcomTuner.Read(r.Ask)==TunerState.Unknown); }
        });
        run("Short TUNER toggles OFF and ON, long TUNER alone requests a match, neither sends PTT",delegate {
            foreach (bool off in new[] {true,false})
            foreach (bool tune in new[] {true,false})
            {
                var r=new Radio { State=off ? "1C0100" : "1C0101" };
                string reply="";
                Check(IcomTuner.Send(tune,off ? TunerState.Off : TunerState.On,3573000,r.Ask,()=>true,s=>reply=s));
                Check(String.Join(",",r.Calls)=="1C01,03,1C00,"+(tune ? "1C0102" : off ? "1C0101" : "1C0100"));
                Check(reply=="FB");
            }
            Check(Icom7300.Frame("1C0100")=="FEFE94E01C0100FD");
            Check(Icom7300.Frame("1C0101")=="FEFE94E01C0101FD");
            Check(Icom7300.Frame("1C0102")=="FEFE94E01C0102FD");
            Check(Icom7300.Decode("FEFE94E01C01FD","FEFE94E01C01FDFEFEE0941C0100FD")=="1C0100");
        });
        run("An old panel state, band change, TX or canceled request cannot switch tuner relays",delegate {
            foreach (bool tune in new[] {true,false})
            {
                var r=new Radio();
                foreach (var state in new[] {TunerState.Unknown,TunerState.Tuning,TunerState.Off})
                    Check(!IcomTuner.Send(tune,state,3573000,r.Ask,()=>true));
                Check(!IcomTuner.Send(tune,TunerState.On,7074000,r.Ask,()=>true));
                int checks=0;
                Check(!IcomTuner.Send(tune,TunerState.On,3573000,r.Ask,()=>++checks==1));
                r.Ptt="1C0001";
                Check(!IcomTuner.Send(tune,TunerState.On,3573000,r.Ask,()=>true));
                Check(r.Calls.TrueForAll(c=>c=="1C01" || c=="1C00" || c=="03"));
            }
        });
        run("No repeat after a missing or negative tuner acknowledgement",delegate {
            foreach (bool tune in new[] {false,true})
            foreach (var ack in new[] {"FA",null})
            {
                var r=new Radio { Reply=ack };
                try { Check(!IcomTuner.Send(tune,TunerState.On,3573000,r.Ask,()=>true)); }
                catch (TimeoutException) { Check(ack==null); }
                Check(r.Calls.Count==4 && r.Calls[3]==(tune ? "1C0102" : "1C0100"));
            }
        });
        run("A second click, in-flight poll with different dial, or new TX cannot replay a tuner action",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"tuner"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                Func<long,bool> can=now=>(bool)type.GetMethod("CanRequestTuner",Flags).Invoke(form,new object[]{now,true});
                Check(can(2000));
                type.GetField("pendingUntil",Flags).SetValue(form,3500L);
                Check(!can(2100));
                type.GetField("pendingUntil",Flags).SetValue(form,0L);
                type.GetField("nextClick",Flags).SetValue(form,2500L);
                Check(!can(2499) && can(2500));
                h.Live=new MeterFrame { Hertz=3573000 };
                Check(can(2501));
                h.Live.Tx=true;
                Check(!can(2501));
                h.Live=new MeterFrame { Hertz=14074000 };
                Check(!can(2501));
            }
        });
        run("Leaving bypass needs a newer ON on the same dial, even if the command returned FB",delegate {
            var f=new BypassFeedback();
            f.Observe(TunerState.Off,3573000,100,100);
            Check(!f.Confirmed);
            f.Accepted(TunerState.Off,3573000,200);
            f.Observe(TunerState.Off,3573000,200,300);
            Check(f.Checking && !f.Confirmed);
            f.Observe(TunerState.Off,3573000,500,700);
            Check(f.Checking && !f.Confirmed);
            f.Observe(TunerState.On,7400000,600,710);
            Check(!f.Checking && !f.Confirmed);
            f.Accepted(TunerState.Off,3573000,720);
            f.Observe(TunerState.On,3573000,750,780);
            Check(!f.Checking && f.Confirmed && !f.Unchanged);
            f.Observe(TunerState.Tuning,3573000,800,910);
            Check(!f.Confirmed);
        });
        run("An unchanged ON or OFF after a BYPASS acknowledgement is not confirmation",delegate {
            foreach (var state in new[] {TunerState.Off,TunerState.On})
            {
                var f=new BypassFeedback();
                f.Accepted(state,3573000,200);
                f.Observe(state,3573000,500,700);
                Check(f.Checking && !f.Confirmed);
                f.Observe(state,3573000,1300,1450);
                Check(!f.Checking && !f.Confirmed && f.Unchanged);
                f.Observe(TunerState.Unknown,3573000,1600,1650);
                Check(!f.Unchanged);
            }
        });
        run("BYPASS indication needs fresh feedback on the same dial and clears on loss",delegate {
            var f=new BypassFeedback();
            f.Accepted(TunerState.On,3573000,500);
            f.Observe(TunerState.Off,3573000,490,520);
            Check(!f.Confirmed);
            f.Observe(TunerState.On,3573000,700,780);
            f.Observe(TunerState.Off,3573000,1000,1110);
            Check(f.Confirmed && !f.Checking);
            f.Observe(TunerState.Off,14074000,1200,1250);
            Check(!f.Confirmed);
            f.Accepted(TunerState.On,3573000,1500);
            f.Observe(TunerState.Off,3573000,5000,5100);
            Check(!f.Confirmed);
            f.Accepted(TunerState.On,3573000,5500);
            f.Observe(TunerState.Unknown,3573000,5600,5610);
            f.Observe(TunerState.Off,3573000,5800,5900);
            Check(!f.Confirmed);
        });
        run("Opening the panel at OFF keeps BYPASS available but unlit",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"off"}))
            {
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var tune=(Button)form.Controls.Find("icomTune",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                Check(bypass.Enabled && tune.Enabled && bypass.BackColor==tune.BackColor);
                Check(label.Text.Contains("OFF") && !label.Text.Contains("подтвердил"));
                Check(bypass.Text=="Выйти из BYPASS");
            }
        });
        run("Six consecutive short presses alternate both commands and displayed actions without initiating tuning",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"bypass"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                var lit=bypass.BackColor;
                Action refresh=()=>type.GetMethod("RefreshMeters",Flags).Invoke(form,null);
                var finish=type.GetMethod("FinishTuner",Flags);
                type.GetField("requestedHz",Flags).SetValue(form,3573000);
                var r=new Radio { State="1C0100" };
                for (int i=0;i<6;i++)
                {
                    bool leaving=i%2==0;
                    var shown=(TunerState)type.GetField("shown",Flags).GetValue(form);
                    Check(bypass.Enabled && bypass.Text==(leaving ? "Выйти из BYPASS" : "Включить BYPASS"));
                    Check(IcomTuner.Send(false,shown,3573000,r.Ask,()=>true));
                    r.State=r.Calls[r.Calls.Count-1];
                    Check(r.State==(leaving ? "1C0101" : "1C0100"));
                    type.GetField("requestedFrom",Flags).SetValue(form,shown);
                    finish.Invoke(form,new object[]{true,h.Last,"FB"});
                    refresh();
                    Check(bypass.BackColor!=lit && !bypass.Enabled);
                    long sample=h.Last+600;
                    h.Accept(new MeterFrame { Hertz=3573000,Tuner=IcomTuner.Read(r.Ask) },sample,sample,DateTime.UtcNow);
                    refresh();
                    Check((bypass.BackColor==lit)==!leaving && bypass.Enabled);
                    Check(label.Text.Contains(leaving ? "подтвердил ON" : "подтвердил OFF"));
                }
                finish.Invoke(form,new object[]{false,h.Last,"FA"});
                refresh();
                Check(bypass.BackColor!=lit);
            }
        });
        run("Tuning after OFF is visible after the brief TX, and an explicit match or frequency change clears it",delegate {
            using (var main=new MainForm(true))
            foreach (bool changeBand in new[] {true,false})
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"bypass"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                var lit=bypass.BackColor;
                Action<TunerState,int> push=(state,hz)=>{
                    long sample=h.Last+600;
                    h.Accept(new MeterFrame { Hertz=hz,Tuner=state,Tx=state==TunerState.Tuning },sample,sample,DateTime.UtcNow);
                    type.GetMethod("RefreshMeters",Flags).Invoke(form,null);
                };
                push(TunerState.Tuning,3573000);
                Check(!bypass.Enabled && bypass.BackColor!=lit && label.Text.Contains("Идёт настройка"));
                push(TunerState.Off,3573000);
                push(TunerState.Off,3573000);
                Check(bypass.Enabled && bypass.BackColor!=lit && label.Text.Contains("После OFF"));
                if (changeBand) push(TunerState.Off,7074000);
                else
                {
                    type.GetField("requestedTune",Flags).SetValue(form,true);
                    type.GetMethod("FinishTuner",Flags).Invoke(form,new object[]{true,h.Last,"FB"});
                    push(TunerState.Tuning,3573000);
                    push(TunerState.On,3573000);
                }
                Check(!label.Text.Contains("После OFF"));
            }
        });
        run("The two meter buttons follow radio feedback, never a click or an old sample",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"bypass"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var tune=(Button)form.Controls.Find("icomTune",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                Action refresh=()=>type.GetMethod("RefreshMeters",Flags).Invoke(form,null);
                var lit=bypass.BackColor;
                Check(bypass.Enabled && tune.Enabled && label.Text.Contains("подтвердил OFF") && lit!=tune.BackColor);
                type.GetMethod("FinishTuner",Flags).Invoke(form,new object[]{true,h.Last,"FB"});
                refresh();
                Check(!bypass.Enabled && !tune.Enabled && bypass.BackColor!=lit);
                h.Accept(new MeterFrame { Hertz=7074000,Tuner=TunerState.On },3000,3000,DateTime.UtcNow);
                refresh();
                Check(tune.Enabled && bypass.Enabled && bypass.BackColor!=lit);
                h.Live.Tuner=TunerState.Tuning;
                refresh();
                Check(!bypass.Enabled && !tune.Enabled && label.Text.Contains("Идёт настройка"));
                h.Live.Tuner=TunerState.Off;
                refresh();
                Check(bypass.BackColor!=lit);
                h.Disconnect();
                refresh();
                Check(!bypass.Enabled && !tune.Enabled && bypass.BackColor!=lit && label.Text.Contains("Нет данных"));
            }
        });
    }
}
