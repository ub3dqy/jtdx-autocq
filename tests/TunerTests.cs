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
            if (n!=1 || cmd!="1C0100" && cmd!="1C0102") throw new Exception(cmd);
            if (Reply==null) throw new TimeoutException();
            return Reply;
        }
    }

    internal static void RunAll(Action<string,Action> run)
    {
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
        run("BYPASS always requests OFF, even at initial OFF, and never enables a tuner or keys TX",delegate {
            foreach (bool off in new[] {true,false})
            foreach (bool tune in new[] {true,false})
            {
                var r=new Radio { State=off ? "1C0100" : "1C0101" };
                string reply="";
                Check(IcomTuner.Send(tune,off ? TunerState.Off : TunerState.On,3573000,r.Ask,()=>true,s=>reply=s));
                Check(String.Join(",",r.Calls)=="1C01,03,1C00,"+(tune ? "1C0102" : "1C0100"));
                Check(reply=="FB");
            }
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
            foreach (var ack in new[] {"FA",null})
            {
                var r=new Radio { Reply=ack };
                try { Check(!IcomTuner.Send(true,TunerState.On,3573000,r.Ask,()=>true)); }
                catch (TimeoutException) { Check(ack==null); }
                Check(r.Calls.Count==4 && r.Calls[3]=="1C0102");
            }
        });
        run("A second click, in-flight poll with different dial, or new TX cannot replay a tuner action",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"tuner"}))
            {
                var type=form.GetType();
                var h=(MeterHistory)type.GetField("history",Flags).GetValue(form);
                Func<long,bool> can=now=>(bool)type.GetMethod("CanRequestTuner",Flags).Invoke(form,new object[]{now});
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
        run("An unchanged OFF or ON after an acknowledgement cannot light BYPASS",delegate {
            foreach (var state in new[] {TunerState.On,TunerState.Off})
            {
                var f=new BypassFeedback();
                f.Observe(state,3573000,100,100);
                Check(!f.Changed && !f.Unchanged);
                f.Accepted(state,3573000,200);
                f.Observe(state,3573000,500,700);
                Check(f.Checking && !f.Changed);
                f.Observe(state,3573000,1300,1450);
                Check(!f.Checking && !f.Changed && f.Unchanged);
                f.Observe(TunerState.Unknown,3573000,1600,1650);
                Check(!f.Unchanged);
            }
        });
        run("BYPASS indication needs fresh ON to OFF feedback on the same dial and clears on loss",delegate {
            var f=new BypassFeedback();
            f.Accepted(TunerState.On,3573000,500);
            f.Observe(TunerState.Off,3573000,490,520);
            Check(!f.Changed);
            f.Observe(TunerState.On,3573000,700,780);
            f.Observe(TunerState.Off,3573000,1000,1110);
            Check(f.Changed && !f.Checking);
            f.Observe(TunerState.Off,14074000,1200,1250);
            Check(!f.Changed);
            f.Accepted(TunerState.On,3573000,1500);
            f.Observe(TunerState.Off,3573000,5000,5100);
            Check(!f.Changed);
            f.Accepted(TunerState.On,3573000,5500);
            f.Observe(TunerState.Unknown,3573000,5600,5610);
            f.Observe(TunerState.Off,3573000,5800,5900);
            Check(!f.Changed);
        });
        run("Opening the panel at OFF keeps BYPASS available but unlit",delegate {
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("MeterDemoForm",Flags).Invoke(main,new object[]{"off"}))
            {
                var bypass=(Button)form.Controls.Find("icomBypass",true)[0];
                var tune=(Button)form.Controls.Find("icomTune",true)[0];
                var label=form.Controls.Find("icomTunerState",true)[0];
                Check(bypass.Enabled && tune.Enabled && bypass.BackColor==tune.BackColor);
                Check(label.Text.Contains("OFF") && label.Text.Contains("не подтверждён"));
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
                Check(bypass.Enabled && tune.Enabled && label.Text.Contains("ON → OFF") && lit!=tune.BackColor);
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
