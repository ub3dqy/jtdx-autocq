using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using JtdxAutoCq;

static class MeterTests
{
    static void Check(bool success)
    { if (!success) throw new Exception("IC-7300 meter check failed"); }

    sealed class Fake
    {
        internal readonly List<string> Reads=new List<string>();
        internal string Ptt="1C0001",End,Power="15110114",Mode="2600010101";
        internal string Ask(string command,int size)
        {
            Check(IcomMeters.Allowed(command,size));
            Reads.Add(command);
            switch (command)
            {
                case "1C00": return Reads.Count==1 || End==null ? Ptt : End;
                case "03": return "030030570300";
                case "2600": return Mode;
                case "140A": return "140A0089";
                case "1502": return "15020120";
                case "1507": return "150700";
                case "1511": return Power;
                case "1512": return "15120080";
                case "1513": return "15130000";
                case "1514": return "15140130";
                case "1515": return "15150157";
                case "1516": return "15160146";
                default: throw new Exception("Unexpected CI-V command "+command);
            }
        }
    }

    static MeterFrame Tx(int power,int ratio,string mode="USB-D")
    { return new MeterFrame { Hertz=3573000,Tx=true,Mode=mode,Po=power,Swr=ratio }; }

    internal sealed class RigDouble
    {
        internal RemoteOmniRig Sink;
        public int Status { get { return 4; } }
        public int Tx { get { return 0x400000; } }
        public int Count;
        public void SendCustomCommand(byte[] cmd,int length,string end)
        {
            Check(BitConverter.ToString(cmd)=="FE-FE-94-E0-15-11-FD" && length==16 && end=="");
            ++Count;
            var answer=new List<byte>(cmd);
            answer.AddRange(new byte[] {0xFE,0xFE,0xE0,0x94,0x15,0x11,0x01,0x14,0xFD});
            Sink.CustomReply(1,cmd,answer.ToArray());
        }
    }

    internal static void RunAll(Action<string,Action> run)
    {
        ProtectionTests.RunAll(run);
        TunerTests.RunAll(run);
        run("Meter reads reuse one STA and retirement never waits for a blocked poll",delegate {
            var lane=new OmniRigChannel();
            var replacement=new OmniRigChannel();
            using (var complete=new AutoResetEvent(false))
            using (var unblock=new ManualResetEvent(false))
            {
                Thread first=null, current=null;
                Action sample=delegate {
                    Application.DoEvents();
                    current=Thread.CurrentThread;
                    complete.Set();
                };
                try
                {
                    for (int i=0;i<256;i++)
                    {
                        Check(lane.TryPollMeters(sample) && complete.WaitOne(5000));
                        if (i==0) first=current;
                        Check(current==first && first.IsBackground && first.GetApartmentState()==ApartmentState.STA);
                    }
                    Check(lane.TryPollMeters(delegate { complete.Set(); unblock.WaitOne(5000); }));
                    Check(complete.WaitOne(5000));
                    bool stale=false;
                    Check(lane.TryPollMeters(delegate { stale=true; }) && !lane.TryPollMeters(sample));
                    lane.Retire();
                    Check(!lane.TryPollMeters(sample) && replacement.TryPollMeters(sample));
                    Check(complete.WaitOne(3000) && current!=first && first.IsAlive);
                    unblock.Set();
                    Check(first.Join(3000) && !stale);
                    replacement.Retire();
                    Check(current.Join(3000));
                }
                finally { unblock.Set(); lane.Retire(); replacement.Retire(); }
            }
        });
        run("Completed OmniRig STA polls release WinForms thread handles",delegate {
            using (var form=new MainForm(true))
            using (var process=Process.GetCurrentProcess())
            {
                var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                ((System.Windows.Forms.Timer)typeof(MainForm).GetField("timer",flags).GetValue(form)).Stop();
                Action poll=delegate {
                    // Same reply pump as RemoteOmniRig.Transfer, with no COM server.
                    var worker=form.IcomWorker(Application.DoEvents);
                    Check(worker.Join(5000));
                };
                Func<int> retained=delegate {
                    // The CLR also owns transient handles for each joined
                    // Thread. Compare only handles retained after finalization.
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    process.Refresh();
                    return process.HandleCount;
                };
                for (int i=0;i<8;i++) poll();
                int baseline=retained();
                for (int i=0;i<64;i++) poll();
                int delta=retained()-baseline;
                if (delta>=16) throw new Exception("Retained handles after 64 polls: "+delta);
                Check(!form.IsDisposed);
            }
        });
        var utc=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
        run("Meter read path rejects writes, arbitrary subcommands and wrong reply sizes",delegate {
            foreach (var cmd in new[] {"1801","1800","05","050030570300","1C0000","1C0001","140A0051",
                "2600010101","1A0336","1517","15110000","1511FD","1511 ","","16","1C"})
                for (int n=0;n<10;++n) Check(!IcomMeters.Allowed(cmd,n));
            Check(!IcomMeters.Allowed("1511",3) && !IcomMeters.Allowed("1C00",0));
            var rig=new RemoteOmniRig();
            MethodInfo read=typeof(RemoteOmniRig).GetMethod("MeterQuery",BindingFlags.NonPublic|BindingFlags.Instance);
            try { read.Invoke(rig,new object[] {"1C0001",3}); throw new Exception("PTT accepted"); }
            catch (TargetInvocationException e) { Check(e.InnerException is InvalidOperationException); }
        });
        run("Meter CI-V transport accepts TX read with echo and keeps normal commands RX-only",delegate {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var rig=new RemoteOmniRig();
            var fake=new RigDouble { Sink=rig };
            Type type=rig.GetType();
            type.GetField("rig",flags).SetValue(rig,fake);
            type.GetField("valid",flags).SetValue(rig,(Func<bool>)(()=>true));
            object reply=type.GetMethod("MeterQuery",flags).Invoke(rig,new object[] {"1511",4});
            Check((string)reply=="15110114");
            foreach (string method in new[] {"Query","MeterQuery"})
            {
                try { type.GetMethod(method,flags).Invoke(rig,new object[] {"140A0051",1}); throw new Exception("Write during TX"); }
                catch (TargetInvocationException e) { Check(e.InnerException is InvalidOperationException); }
            }
            Check(fake.Count==1);
        });
        run("Meter TX uses hardware PTT and independent output and set point",delegate {
            var radio=new Fake { Power="15110143" };
            var f=IcomMeters.Read(radio.Ask);
            Check(f.Tx && f.Signal<0 && f.Mode=="USB-D" && f.Filter=="FIL1" && f.Hertz==3573000);
            Check(IcomMeters.Power(f.Po)==50 && f.Setting==35 && IcomMeters.Ratio(f.Swr)==2);
            Check(f.Alc==0 && IcomMeters.Compression(f.Comp)==15 && IcomMeters.Amps(f.Id)==15);
            Check(Math.Abs(IcomMeters.Volts(f.Vd)-13.79)<0.01);
            Check(radio.Reads[0]=="1C00" && radio.Reads[radio.Reads.Count-1]=="1C00");
        });
        run("Meter RX shows S9 and skips TX meters, USB and FIL2 are read from radio",delegate {
            var radio=new Fake { Ptt="1C0000",Mode="2600010002" };
            var f=IcomMeters.Read(radio.Ask);
            Check(!f.Tx && f.Po<0 && f.Swr<0 && f.Alc<0 && f.Comp<0 && f.Mode=="USB" && f.Filter=="FIL2");
            Check(IcomMeters.Strength(f.Signal)==9 && !radio.Reads.Contains("1511") && !radio.Reads.Contains("1512"));
            Check(f.Ovf==0 && radio.Reads.Contains("1507"));
        });
        run("OVF is a read-only RX flag independent from S-unit levels and stale samples",delegate {
            Check(IcomMeters.Allowed("1507",3) && !IcomMeters.Allowed("150701",1) && !IcomMeters.Allowed("1507",4));
            var radio=new Fake {Ptt="1C0000"};
            Check(IcomMeters.Read((cmd,n)=>cmd=="1507" ? "150701" : radio.Ask(cmd,n)).Ovf==1);
            Check(IcomMeters.Read((cmd,n)=>cmd=="1507" ? "150702" : radio.Ask(cmd,n)).Ovf<0);
            Check(IcomMeters.Read(radio.Ask,false).Ovf<0);
            radio=new Fake();
            Check(IcomMeters.Read(radio.Ask).Ovf<0 && !radio.Reads.Contains("1507"));
        });
        run("Meter slow link keeps Po, SWR and both PTT checks without stale extras",delegate {
            var radio=new Fake();
            int calls=0;
            MeterFrame sample=null;
            Action<MeterFrame> deliver=frame=>{ sample=frame; ++calls; };
            var f=IcomMeters.Read(radio.Ask,false,null,deliver);
            Check(calls==1 && f==sample);
            Check(f.Tx && f.Po==114 && f.Swr==80 && f.Mode=="USB-D" && f.Setting<0);
            Check(f.Alc<0 && f.Comp<0 && f.Id<0 && f.Vd<0 && radio.Reads.Count==6);
            Check(IcomMeters.Read(new Fake { End="1C0000" }.Ask,false,null,deliver)==null && calls==1);
            var rx=IcomMeters.Read(new Fake { Ptt="1C0000" }.Ask,false,null,deliver);
            Check(calls==2 && rx==sample && !rx.Tx);
        });
        run("Slow auxiliary meter cannot hide SWR or delay the protection snapshot",delegate {
            foreach (string blocked in new[] {"140A","1513","1514","1515","1516"})
            {
                var radio=new Fake();
                var h=new MeterHistory { Guarding=true };
                int contacts=0,frames=0;
                bool timedOut=false;
                try
                {
                    IcomMeters.Read((cmd,n)=>{
                        if (cmd==blocked) { Check(h.Locked); throw new TimeoutException(); }
                        return radio.Ask(cmd,n);
                    },true,(tx,hz)=>{ Check(tx && hz==3573000); ++contacts; },core=>{
                        Check(core.Swr==80 && core.Po==114 && core.Vd<0 && core.Setting<0);
                        Check(radio.Reads.Count==6 && radio.Reads[5]=="1C00");
                        h.Accept(core,50,100,utc);
                        Check(h.TripIfNeeded(100));
                        ++frames;
                    });
                }
                catch (TimeoutException) { timedOut=true; }
                Check(timedOut && contacts==1 && frames==1 && h.Locked && h.Last==50);
            }
        });
        run("Critical read rejects a PTT transition and a missing SWR, extras never mutate the accepted sample",delegate {
            int count=0;
            Action<MeterFrame> accept=f=>++count;
            Check(IcomMeters.Read(new Fake {End="1C0000"}.Ask,true,null,accept)==null && count==0);
            var radio=new Fake();
            try { IcomMeters.Read((cmd,n)=>cmd=="1512" ? null : radio.Ask(cmd,n),true,null,accept); }
            catch (InvalidOperationException) {}
            Check(count==0);
            radio=new Fake();
            MeterFrame snapshot=null;
            var full=IcomMeters.Read(radio.Ask,true,null,f=>snapshot=f);
            Check(full!=snapshot && snapshot.Po==full.Po && full.Setting==35 && snapshot.Setting<0);
            radio=new Fake();
            int ptt=0;
            full=IcomMeters.Read((cmd,n)=>cmd=="1C00" && ++ptt==3 ? "1C0000" : radio.Ask(cmd,n),true,null,accept);
            Check(full==null && count==1);
        });
        run("Meter scale anchors, clipped and missing values",delegate {
            Check(IcomMeters.Ratio(0)==1 && IcomMeters.Ratio(48)==1.5 && IcomMeters.Ratio(120)==3);
            Check(IcomMeters.RatioText(121)==">3,0" && IcomMeters.RatioText(-1)=="—");
            Check(IcomMeters.Power(0)==0 && IcomMeters.Power(114)==35 && IcomMeters.Power(213)==100);
            Check(IcomMeters.PowerText(1)=="<1 %" && IcomMeters.PowerText(-1)=="—");
            Check(IcomMeters.Volts(13)==10 && IcomMeters.Volts(241)==16 && IcomMeters.Amps(97)==10);
            Check(IcomMeters.Alc(120)==100 && IcomMeters.Alc(150)>100 && IcomMeters.Compression(241)==30);
        });
        run("Meter mixed RX/TX frames and corrupt BCD never become zero readings",delegate {
            Check(IcomMeters.Read(new Fake { End="1C0000" }.Ask)==null);
            Check(IcomMeters.Read(new Fake { Ptt="1C0000",End="1C0001" }.Ask)==null);
            Check(IcomMeters.Read(new Fake { Ptt="1C00FF" }.Ask)==null);
            Check(IcomMeters.Read(new Fake { Mode="FA" }.Ask)==null);
            foreach (string value in new[] { null,"1511","1511000A","15110256","15120000","1511+000","1511000000" })
            {
                try { IcomMeters.Read(new Fake { Power=value }.Ask); throw new Exception("Bad meter reading accepted"); }
                catch (InvalidOperationException) {}
            }
        });
        run("Meter SWR threshold latches once, retains peak on RX and clears only after recovery",delegate {
            var h=new MeterHistory();
            Check(h.Accept(Tx(114,79),0,100,utc)=="");
            Check(h.Accept(Tx(65,80),600,700,utc).Contains("КСВ"));
            h.Acknowledge();
            Check(h.Alert!="" && h.Accept(Tx(83,100),1200,1250,utc)=="");
            h.Accept(new MeterFrame(),1800,1900,utc);
            Check(h.Alert!="" && h.Peak==114 && h.Worst==100 && h.CanAcknowledge);
            h.Acknowledge();
            Check(h.Alert=="" && h.Peak==114);
            h.Accept(Tx(65,40),2400,2450,utc);
            Check(h.Peak==65 && h.Worst==40);
        });
        run("Meter no output ignores key-up and SSB pauses, never shows SWR with no RF",delegate {
            var radio=new Fake { Power="15110000" };
            var f=IcomMeters.Read(radio.Ask);
            Check(f.Po==0 && f.Swr==-1 && !radio.Reads.Contains("1512"));
            var h=new MeterHistory();
            Check(h.Accept(f,0,0,utc)=="" && h.Accept(f,1000,1000,utc)=="");
            Check(h.Accept(Tx(60,0),1900,1900,utc)=="");
            Check(h.Accept(f,2100,2100,utc)=="" && h.Accept(f,4099,4099,utc)=="");
            Check(h.Accept(f,4100,4100,utc).Contains("Po 0") && h.Accept(f,5000,5000,utc)=="");
            for (int i=6;i<12;i++) Check(h.Accept(Tx(0,120,"LSB"),i*1000,i*1000,utc)=="");
        });
        run("Meter stale callback, unknown PTT, USB gap and late data cannot manufacture an alarm",delegate {
            var h=new MeterHistory();
            h.Accept(Tx(100,50),0,100,utc);
            Check(!h.Expire(2999) && h.Expire(3000) && !h.Expire(3001));
            Check(h.Live==null && h.Peak==100 && h.Worst==50);
            Check(h.Accept(Tx(10,120),1,4001,utc)=="" && h.Live==null);
            Check(h.Accept(null,4500,4500,utc)=="" && h.Live==null);
            h.Accept(Tx(0,-1),5000,5001,utc);
            h.Disconnect();
            Check(h.Accept(Tx(0,-1),7600,7601,utc)=="" && h.Worst<0);
            Check(h.Accept(Tx(100,120),5000,7700,utc)=="" && h.Live.Po==0);
        });
        run("Meter skips occupied or retired OmniRig channel without a second lease",delegate {
            var lane=new OmniRigChannel();
            var clock=Stopwatch.StartNew();
            bool busy=false;
            using(lane.Enter(clock))
            {
                var t=new Thread((ThreadStart)delegate {
                    try { using(lane.Enter(clock,0)) {} }
                    catch (TimeoutException) { busy=true; }
                });
                t.Start();
                Check(t.Join(1000) && busy && lane.Active);
            }
            Check(!lane.Active);
            lane.Retired=true;
            try { using(lane.Enter(clock,0)) {} throw new Exception("Retired lane reopened"); }
            catch (TimeoutException) {}
        });
        run("Meter demo shows a real window layout with no timer, COM or TX side effects",delegate {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            using (var main=new MainForm(true))
            {
                Check(main.Controls.Find("icomMeters",true).Length==1);
                foreach (string state in new[] {"tx","rx","lost","retry"})
                using (var win=(Form)typeof(MainForm).GetMethod("MeterDemoForm",flags).Invoke(main,new object[]{state}))
                {
                    var h=(MeterHistory)win.GetType().GetField("history",flags).GetValue(win);
                    Check(win.Text.Contains("ДЕМО") && h.Peak==114 && h.Locked==(state=="rx"));
                    Check(h.Checking==(state=="retry"));
                    Check(state=="lost" ? h.Live==null : state=="rx" ? !h.Live.Tx && h.Alert!="" : h.Live.Tx);
                }
            }
        });
    }
}
