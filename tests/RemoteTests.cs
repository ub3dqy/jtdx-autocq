using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using JtdxAutoCq;

static class RemoteTests
{
    static void Check(bool ok)
    { if (!ok) throw new Exception("Remote safety invariant failed."); }

    sealed class Fake
    {
        internal readonly List<string> Writes = new List<string>();
        internal string Mode = "2600010101", Split="0F00", Tx="1C0000", Frequency="0030570300", Power="0051";
        internal bool Dropped, FailReadback;
        internal string Width="1A0336", DigitalWidth="1A0336";
        internal Action<string> BeforeQuery;
        internal string Ask(string body,int size)
        {
            if (BeforeQuery!=null) BeforeQuery(body);
            switch (body)
            {
                case "2600": return Mode;
                case "1A03": Check(size==3); return Width;
                case "0F": return Split;
                case "1C00": return Tx;
                case "03": return "03"+Frequency;
                case "140A": return "140A"+Power;
            }
            Writes.Add(body);
            if (!FailReadback && body=="2600010101") { Mode=body; Width=DigitalWidth; }
            if (!FailReadback && body=="1A0336") { Check(Mode=="2600010101"); Width=body; }
            if (!FailReadback && body.StartsWith("05")) Frequency = body.Substring(2);
            if (!FailReadback && body.StartsWith("140A")) Power = body.Substring(4);
            return "FB";
        }
        internal RigSnapshot Run(string name,int value=0,int status=4,int hz=3573000)
        { return Icom7300.Run(status,name,value,hz,20,Ask,()=>!Dropped); }
    }

    internal static void RunAll(Action<string,Action> run)
    {
        MeterTests.RunAll(run);
        run("Dial commands name their source and distinguish a readback from an ACK, rejection or timeout",delegate {
            var log=new List<string>();
            var rig=new Fake();
            Func<string,int,int,RigSnapshot> go=(name,value,hz)=>
                Icom7300.Run(4,name,value,hz,20,rig.Ask,()=>true,log.Add);
            Check(go("read",0,3573000).Result=="ok" && log.Count==0);
            Check(go("band",3673000,3573000).Result=="denied" && log.Count==0 && rig.Writes.Count==0);
            rig.Frequency=Icom7300.FrequencyBcd(3573055);
            Check(go("startup",3573000,3573055).Result=="ok" && log.Count==2);
            Check(log[0].Contains("запуск JTDX") && log[0].Contains("-55 Гц") && log[0].Contains("CI-V 050030570300") &&
                log[1].Contains("ответ FB") && log[1].Contains("3573000 Гц") && log[1].Contains("подтверждено"));
            rig.FailReadback=true;
            Check(go("band",7074000,3573000).Result=="check" && log.Count==4);
            Check(log[2].Contains("пульт") && log[2].Contains("7,074000") && log[3].Contains("расхождение"));
            rig.BeforeQuery=body=>{if(body.StartsWith("05")) throw new TimeoutException();};
            bool failed=false;
            try { go("band",7074000,3573000); } catch (TimeoutException) { failed=true; }
            Check(failed && log.Count==6 && log[5].Contains("нет подтверждения"));
            Icom7300.Run(4,"band",7074000,3573000,20,(body,size)=>body.StartsWith("05") ?
                "FA" : rig.Ask(body,size),()=>true,log.Add);
            Check(log.Count==8 && log[7].Contains("отказ FA"));
        });
        run("Local power dialog: keep USB asleep until fresh RX, never arm automation on wake",delegate {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var radio=new Fake();
            var usb=new UsbRecovery();
            var cat=new CatRecovery();
            using (var main=new MainForm(true))
            using (var form=(Form)typeof(MainForm).GetMethod("PowerDemoForm",flags).Invoke(main,null))
            {
                typeof(MainForm).GetField("usb",flags).SetValue(main,usb);
                typeof(MainForm).GetField("cat",flags).SetValue(main,cat);
                var button=(Button)form.GetType().GetField("switchPower",flags).GetValue(form);
                var state=(Label)form.GetType().GetField("state",flags).GetValue(form);
                var finish=form.GetType().GetMethod("Finish",flags);
                Action<string,RigSnapshot> deliver=(action,value)=>finish.Invoke(form,new object[]{action,value});
                Check(main.Controls.Find("icomPower",true).Length==1 && button.Text=="Включить IC-7300");
                deliver("on",radio.Run("on",0,3));
                deliver("read",radio.Run("read",0,3));
                Check(!button.Enabled && cat.Sleeping && usb.Suppressed);
                deliver("read",radio.Run("read"));
                Check(state.Text.Contains("3,573000") && button.Enabled && button.Text=="Выключить IC-7300");
                Check(!cat.Sleeping && !usb.Suppressed && !cat.Ready(0,3573000));
                deliver("off",radio.Run("off"));
                deliver("read",radio.Run("read"));
                Check(!button.Enabled && cat.Sleeping && usb.Suppressed);
                deliver("read",radio.Run("read",0,3));
                Check(button.Enabled && button.Text=="Включить IC-7300" && usb.Suppressed);
                Check(!((AutoCqEngine)typeof(MainForm).GetField("engine",flags).GetValue(main)).Armed);
                Check(String.Join(",",radio.Writes)=="1801,1800");
            }
        });
        run("Local power: LogHX before JTDX, one wake, positive RX proof, one shutdown without changing RF or dial",delegate {
            Check(LocalPower.Block(false,false,false,false,false,null)=="");
            var rig=new Fake();
            var offline=rig.Run("read",0,3);
            Check(LocalPower.ActionFor(offline)=="on" && !LocalPower.Verified("on",offline));
            var sent=rig.Run("on",0,3);
            Check(sent.Result=="on_sent" && LocalPower.ActionFor(sent)=="" && !LocalPower.Verified("on",sent));
            var rx=rig.Run("read");
            Check(LocalPower.Verified("on",rx) && LocalPower.ActionFor(rx)=="off");
            Check(rig.Run("off",0,4,rx.Hertz).Result=="off_sent");
            Check(!LocalPower.Verified("off",rx) && LocalPower.Verified("off",offline));
            Check(String.Join(",",rig.Writes)=="1801,1800" && rig.Power=="0051" && rig.Frequency=="0030570300");
        });
        run("Local power: block automation, remote access, USB reset, stale JTDX, watchdog and TX",delegate {
            var idle=new RadioStatus();
            Check(LocalPower.Block(false,false,false,true,true,idle)=="");
            Check(LocalPower.Block(true,false,false,true,true,idle)!="");
            Check(LocalPower.Block(false,true,false,false,false,null)!="");
            Check(LocalPower.Block(false,false,true,false,false,null)!="");
            Check(LocalPower.Block(false,false,false,true,false,idle)!="");
            foreach(var s in new[]{null,new RadioStatus{Watchdog=true},new RadioStatus{TxEnabled=true},new RadioStatus{Transmitting=true}})
                Check(LocalPower.Block(false,false,false,true,true,s)!="");
        });
        run("Local power: fails closed for missing port, stale frequency, TX or cancellation during final RX check",delegate {
            var rig=new Fake();
            foreach(int status in new[]{0,1,2,5})
            {
                var invalid=rig.Run("read",0,status);
                Check(LocalPower.ActionFor(invalid)=="" && !LocalPower.Verified("off",invalid));
                Check(rig.Run("on",0,status).Result!="on_sent");
            }
            Check(LocalPower.ActionFor(null)=="" && rig.Run("off",0,4,7074000).Result=="stale");
            int calls=0;
            rig.BeforeQuery=body=>{if(body=="1C00" && ++calls==2)rig.Tx="1C0001";};
            Check(rig.Run("off").Result=="busy");
            rig.Tx="1C0000";calls=0;
            rig.BeforeQuery=body=>{if(body=="1C00" && ++calls==2)rig.Dropped=true;};
            Check(rig.Run("off").Result=="busy" && rig.Run("on",0,3).Result!="on_sent" && rig.Writes.Count==0);
        });
        run("USB: permission survives restart only for the same station, can be revoked while offline",delegate {
            string dir=Path.Combine(Path.GetTempPath(),"autocq-usb-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(dir,"ic7300-usb.txt");
            string key=IcomUsb.DeviceKey("COM5","test-radio","test-hub",10);
            try
            {
                var first=new UsbPermission(dir);
                first.Load();
                Check(!first.Saved && !first.Matches(null));
                first.Save(key);
                Check(!File.ReadAllText(file).Contains("test-radio"));
                var next=new UsbPermission(dir);
                next.Load();
                Check(next.Saved && next.Matches(key));
                var rig=new Fake();
                var rx=rig.Run("read");
                foreach(string other in new[]{
                    IcomUsb.DeviceKey("COM6","test-radio","test-hub",10),
                    IcomUsb.DeviceKey("COM5","second-radio","test-hub",10),
                    IcomUsb.DeviceKey("COM5","test-radio","second-hub",10),
                    IcomUsb.DeviceKey("COM5","test-radio","test-hub",11)})
                    Check(next.Resume(other,rx,3573000,true,0)==null);
                Check(next.Resume(key,null,3573000,true,0)==null);
                Check(next.Resume(key,rig.Run("read",0,3),3573000,true,0)==null);
                Check(next.Resume(key,new Fake{Tx="1C0001"}.Run("read"),3573000,true,0)==null);
                Check(next.Resume(key,rx,3573055,true,0)==null);
                Check(next.Resume(key,rx,3573000,false,0)==null);
                var u=next.Resume(key,rx,3573000,true,0);
                Check(u!=null && u.State=="ready" && rig.Writes.Count==0);
                Check(!u.Sample(4000,false,false,true,false) && !u.Sample(8000,false,false,true,false));
                Check(u.Sample(12000,false,false,true,false));
                u.Begin(12000);
                var restart=new UsbPermission(dir);
                restart.Load();
                Check(restart.Resume(key,null,3573000,true,0)==null);
                var clean=restart.Resume(key,rx,3573000,true,0);
                Check(clean!=null && !clean.Busy && !clean.Sample(1000,false,false,true,false));
                restart.Forget();
                Check(!restart.Saved && restart.Resume(key,rx,3573000,true,0)==null);
                var off=new UsbPermission(dir);
                off.Load();
                Check(!off.Saved && !File.Exists(file));
                File.WriteAllText(file,"truncated");
                try { off.Load(); } catch (InvalidDataException) {}
                Check(!off.Saved);
            }
            finally { if (File.Exists(file)) File.Delete(file); if (Directory.Exists(dir)) Directory.Delete(dir); }
        });
        run("IC-7300: exact hub, COM bridge and codec only, no unrelated USB devices",delegate {
            const string hub=@"USB\VID_0451&PID_2046\test", port=@"USB\VID_10C4&PID_EA60\test", audio=@"USB\VID_08BB&PID_2901\test";
            Check(IcomUsb.Matches(hub,port,new[]{audio,port},10));
            Check(!IcomUsb.Matches(hub,port,new[]{audio,port,"mouse"},10));
            Check(!IcomUsb.Matches(hub,port,new[]{audio,port+"2"},10));
            Check(!IcomUsb.Matches(hub,port,new[]{port,"other"},10));
            Check(!IcomUsb.Matches(hub,port,new[]{port,audio},0));
            Check(!IcomUsb.Matches("root",port,new[]{port,audio},10));
        });
        run("USB: issue only a single port cycle, recheck local permission, identity and cancellation",delegate {
            int calls=0;
            Action<uint,uint> sink=(op,port)=>{ Check(op==0x220444 && port==7); ++calls; };
            foreach(int reason in new[]{1,2,3,4,5})
            {
                bool refused=false;
                try { IcomUsb.IssueCycle(reason!=1,()=>reason!=2,()=>reason!=3,reason==4 ? 0u : reason==5 ? 256u : 7u,sink); }
                catch (InvalidOperationException) { refused=true; }
                Check(refused && calls==0);
            }
            IcomUsb.IssueCycle(true,()=>true,()=>true,7,sink);
            Check(calls==1);
        });
        run("USB: one attempt after sustained loss, no loops or false success on stale CAT",delegate {
            var u=new UsbRecovery();
            for(int i=0;i<5;i++) Check(!u.Sample(i*4000,false,false,true,false));
            Check(!u.Sample(20000,true,true,true,false));
            Check(!u.Sample(24000,false,false,true,false));
            Check(!u.Sample(28000,false,false,true,false));
            Check(!u.Sample(32000,true,true,true,false));
            Check(!u.Sample(36000,false,false,true,false));
            Check(!u.Sample(40000,false,false,true,false));
            Check(u.Sample(44000,false,false,true,false));
            u.Begin(44000);
            Check(!u.CanCycle(44001) && u.Busy);
            u.Checking(45000);
            Check(!u.Sample(45200,true,true,true,false) && u.Busy);
            Check(!u.Sample(49000,true,false,true,false) && u.Busy);
            u.Sample(53000,true,true,true,false);
            Check(u.State=="checking");
            u.Sample(57000,true,true,true,false);
            Check(u.State=="recovered" && !u.CanCycle(59000));
            for(int i=0;i<16;i++) Check(!u.Sample(60000+4000*i,false,false,true,false));
            Check(u.CanCycle(125000));
            u.Begin(125001); u.Checking(126000);
            u.Sample(172000,false,false,true,false);
            Check(u.State=="failed" && !u.Sample(230000,false,false,true,false));
        });
        run("USB: TX guard, explicit power off, STOP and busy station inhibit a reset",delegate {
            var u=new UsbRecovery();
            u.Sample(0,true,true,true,false);
            u.Transmit(1000);
            for (int i=1;i<=48;i++) Check(!u.Sample(i*4000,false,false,true,false));
            Check(!u.CanCycle(195999));
            Check(!u.Sample(196000,false,false,false,false));
            Check(u.Sample(200000,false,false,true,false));
            u.Cancel();
            Check(!u.Sample(204000,false,false,true,false));
            Check(!u.Sample(208000,false,false,false,true));
            Check(!u.CanCycle(208001));
            u.Sleep();
            for (int i=0;i<5;i++) Check(!u.Sample(500000+i*4000,false,false,true,false));
            Check(!u.CanCycle(550000));
        });
        run("JTDX: correct only the startup +55 probe on FT8/FT4, preserve manual QSY and TX",delegate {
            foreach(int dial in new[]{7074000,14074000,7047500})
            {
                string mode=dial==7047500?"FT4":"FT8";
                var f=new StartupDial(dial);
                f.Observe(0,dial+55,mode,true);
                f.Observe(100,dial,mode,true);
                f.Observe(300,dial+55,mode,true);
                Check(!f.Due(3999) && f.Due(4000) && !f.Due(13000));
                var rig=new Fake{Frequency=Icom7300.FrequencyBcd(dial+55)};
                Check(rig.Run("startup",dial,4,dial+55).Result=="ok" && rig.Writes.Count==1);
                rig=new Fake{Frequency=Icom7300.FrequencyBcd(dial+5)};
                Check(rig.Run("startup",dial,4,dial+5).Result!="ok" && rig.Writes.Count==0);
                rig=new Fake{Frequency=Icom7300.FrequencyBcd(dial+55), Tx="1C0001"};
                Check(rig.Run("startup",dial,4,dial+55).Result!="ok" && rig.Writes.Count==0);
            }
            foreach(int hz in new[]{14074005,14074050,14074555,14073800,7074000})
            {
                var f=new StartupDial(14074000);
                f.Observe(0,14074055,"FT8",true);
                f.Observe(600,hz,"FT8",true);
                f.Observe(650,14074055,"FT8",true);
                Check(!f.Due(5000));
            }
            var late=new StartupDial(7074000);
            late.Observe(0,7074000,"FT8",true);
            late.Observe(3700,7074055,"FT8",true);
            Check(!late.Due(5000));
        });
        run("IC-7300: Prepare at 14074055, JTDX reports +55, 0, +55, correct exactly once without a power write",delegate {
            var rig=new Fake{Frequency="5540071400",Power="0026"};
            var plan=StartupDial.Capture(rig.Run("read"));
            Check(plan!=null && plan.Baseline==14074000 && plan.Expected==14074055);
            Check(!plan.Due(8000) && rig.Writes.Count==0);
            plan.Observe(8100,14074055,"FT8",true);
            plan.Observe(8186,14074000,"FT8",true);
            plan.Observe(8466,14074055,"FT8",true);
            Check(!plan.Due(12099) && plan.Due(12100) && plan.Expected==14074055);
            var result=rig.Run("startup",plan.Baseline,4,plan.Expected);
            Check(result.Result=="ok" && result.Hertz==14074000 && result.Data && result.Power==10);
            Check(rig.Writes.Count==1 && rig.Writes[0]=="050040071400" && rig.Power=="0026");
        });
        run("IC-7300: a saved +55 on each FT8/FT4 dial, including JTDX clearing it itself",delegate {
            foreach(string ft in new[]{"FT8","FT4"})
            foreach(int band in RemoteBands.Meters)
            foreach(bool cleared in new[]{false,true})
            {
                int dial=RemoteBands.Frequency(ft,band);
                if(dial==0) continue;
                var rig=new Fake{Frequency=Icom7300.FrequencyBcd(dial+55)};
                var plan=StartupDial.Capture(rig.Run("read"));
                Check(plan!=null && plan.Baseline==dial && plan.Expected==dial+55 && rig.Writes.Count==0);
                int reported=cleared ? dial : dial+55;
                rig.Frequency=Icom7300.FrequencyBcd(reported);
                plan.Observe(10,reported,ft,true);
                Check(plan.Due(4010) && plan.Expected==reported);
                var result=rig.Run("startup",plan.Baseline,4,plan.Expected);
                Check(result.Result=="ok" && result.Hertz==dial && rig.Power=="0051");
                Check(cleared ? rig.Writes.Count==0 :
                    rig.Writes.Count==1 && rig.Writes[0]=="05"+Icom7300.FrequencyBcd(dial));
            }
        });
        run("IC-7300: a pre-existing +55 cannot override TX, Split, a different mode or manual tuning",delegate {
            foreach(var bad in new[]{new Fake{Tx="1C0001"},new Fake{Split="0F01"},new Fake{Mode="2600000001"}})
            {
                bad.Frequency=Icom7300.FrequencyBcd(14074055);
                Check(StartupDial.Capture(bad.Run("read"))==null && bad.Writes.Count==0);
            }
            foreach(string change in new[]{"tx","qsy","mode","double","late"})
            {
                var rig=new Fake{Frequency=Icom7300.FrequencyBcd(14074055)};
                var plan=StartupDial.Capture(rig.Run("read"));
                Check(plan!=null);
                plan.Observe(0,14074055,"FT8",true);
                if(change=="late") plan.Observe(2000,14074000,"FT8",true);
                int hz=change=="qsy" ? 14074054 : change=="double" ? 14074110 : 14074055;
                plan.Observe(3000,hz,change=="mode" ? "FT4" : "FT8",change!="tx");
                Check(plan.Ended && !plan.Due(4100) && rig.Writes.Count==0);
            }
        });
        run("IC-7300: RS-BA1 USB to FT8/FT4, +55/zero/returned dial, read back FIL1 and never write power",delegate {
            foreach(int dial in new[]{14074000,7074000,3573000,7047500,14080000})
            foreach(int before in new[]{0,55})
            foreach(int offset in new[]{0,55})
            foreach(string mode in new[]{"2600010001","2600010002","2600010101","2600010103"})
            foreach(string width in new[]{"1A0334","1A0336","1A0340"})
            {
                string ft=RemoteBands.Allowed("FT8",RemoteBands.Meters,dial) ? "FT8" : "FT4";
                var rig=new Fake{Mode="2600010001",Frequency=Icom7300.FrequencyBcd(dial+before),Power="0026"};
                var plan=StartupDial.Capture(rig.Run("read"));
                Check(plan!=null && plan.Baseline==dial && rig.Writes.Count==0 && !plan.Due(5000));
                plan.Observe(0,dial+55,ft,true);
                plan.Observe(140,dial,ft,true);
                plan.Observe(400,dial+offset,ft,true);
                Check(!plan.Due(3999) && plan.Due(4000) && plan.Expected==dial+offset);
                rig.Frequency=Icom7300.FrequencyBcd(plan.Expected);
                rig.Mode=mode;
                // USB and USB-D have distinct filter memories.
                rig.Width=mode=="2600010101" ? width : "1A0336";
                rig.DigitalWidth=width;
                var result=rig.Run("startup",plan.Baseline,4,plan.Expected);
                Check(result.Result=="ok" && result.Data && result.Hertz==dial && rig.Width=="1A0336");
                var expected=new List<string>();
                if(mode!="2600010101") expected.Add("2600010101");
                if(width!="1A0336") expected.Add("1A0336");
                if(offset!=0) expected.Add("05"+Icom7300.FrequencyBcd(dial));
                Check(String.Join(",",rig.Writes)==String.Join(",",expected) && rig.Power=="0026");
            }
        });
        run("IC-7300: check width even without a probe, cancel on non-USB, Split, TX or manual tuning",delegate {
            const int hz=14074000;
            var f=new StartupDial(hz);
            f.Observe(0,hz,"FT8",true);
            Check(f.Due(4000) && f.Expected==hz);
            f.Observe(4010,hz,"FT8",false);
            Check(!f.Due(4020));
            foreach(var bad in new[]{new Fake{Mode="2600000001"},new Fake{Mode="2600010199"},
                new Fake{Mode="2600010201"},new Fake{Mode="2600010001",Split="0F01"},new Fake{Tx="1C0001"},
                new Fake{Frequency=Icom7300.FrequencyBcd(14070055)}})
                Check(StartupDial.Capture(bad.Run("read"))==null && bad.Writes.Count==0);
            foreach(int delta in new[]{-55,5,50,54,56,100,110,125})
            {
                var bad=new Fake{Frequency=Icom7300.FrequencyBcd(hz+delta),Mode="2600010001"};
                Check(StartupDial.Capture(bad.Run("read"))==null && bad.Writes.Count==0);
                Check(bad.Run("startup",hz,4,hz+delta).Result!="ok" && bad.Writes.Count==0);
            }
            foreach(string change in new[]{"tx","split","dial","cancel","mode"})
            {
                var bad=new Fake{Frequency=Icom7300.FrequencyBcd(hz+55),Mode="2600010001"};
                int reads=0;
                bad.BeforeQuery=body=>{
                    if(body!="2600" || ++reads!=2) return;
                    if(change=="tx") bad.Tx="1C0001";
                    if(change=="split") bad.Split="0F01";
                    if(change=="dial") bad.Frequency=Icom7300.FrequencyBcd(hz+120);
                    if(change=="cancel") bad.Dropped=true;
                    if(change=="mode") bad.Mode="2600000001";
                };
                Check(bad.Run("startup",hz,4,hz+55).Result!="ok" && bad.Writes.Count==0);
            }
        });
        run("IC-7300: stop after an unconfirmed mode, width or frequency write",delegate {
            const int hz=7074000;
            foreach(string failed in new[]{"2600010101","1A0336","05"+Icom7300.FrequencyBcd(hz)})
            {
                var rig=new Fake{Frequency=Icom7300.FrequencyBcd(hz+55),Mode="2600010001",DigitalWidth="1A0334"};
                rig.BeforeQuery=body=>{if(body==failed) rig.FailReadback=true;};
                Check(rig.Run("startup",hz,4,hz+55).Result!="ok" && rig.Writes[rig.Writes.Count-1]==failed);
            }
        });
        run("JTDX: explicit minus 22.2 dB maps to 228, never change another output or per-band memory",delegate {
            string path=Path.GetTempFileName();
            try
            {
                var ini=new IniFile(path);
                ini.Put("Configuration","Rig","OmniRig Rig 1");
                ini.Put("Common","OutAttenuation","0");
                Check(!JtdxOutput.Apply(ini,-222));
                ini.Put("Configuration","SoundOutName","Speakers (USB Audio CODEC )");
                Check(JtdxOutput.Apply(ini,-222));
                ini.Save(path);
                var copy=new IniFile(path);
                Check(copy.Get("Common","OutAttenuation","")=="228");
                Check(!JtdxOutput.Apply(copy,1) && !JtdxOutput.Apply(copy,-451));
                copy.Put("Configuration","pwrBandTxMemory","true");
                Check(!JtdxOutput.Apply(copy,-231) && copy.Get("Common","OutAttenuation","")=="228");
            }
            finally { File.Delete(path); }
        });
        run("Remote: CI-V echo, BCD frequency, USB wake at 115200 baud and power readback",delegate {
            Check(Icom7300.FrequencyBcd(3573000)=="0030570300");
            string frame=Icom7300.Frame("140A");
            Check(Icom7300.Decode(frame, frame+"FEFEE094140A0013FD")=="140A0013");
            Check(Icom7300.Frame("1801").Length==314);
            var cat=new Fake();
            Check(cat.Run("power",5).Power==5 && cat.Writes[0]=="140A0013");
            Check(cat.Run("band",7074000).Hertz==7074000 && cat.Writes[1]=="050040070700");
            cat.FailReadback=true;
            Check(cat.Run("power",10,4,7074000).Result=="check");
        });
        run("Remote: no PTT, no writes during TX, stale CAT, expired lease or invalid band or RF power",delegate {
            var cat=new Fake();
            Check(cat.Run("start",20).Result=="ok");
            Check(cat.Run("resume",19).Result!="ok");
            Check(cat.Run("power",21).Result!="ok");
            Check(cat.Run("power",0).Result!="ok");
            Check(cat.Run("band",1111111).Result!="ok");
            Check(cat.Run("off",0,4,7074000).Result!="ok");
            Check(cat.Run("on").Result!="ok");
            cat.Mode="2600010102";
            Check(cat.Run("start",20).Result!="ok");
            cat.Mode="2600010101"; cat.Split="0F01";
            Check(cat.Run("start",20).Result!="ok");
            cat.Tx="1C0001";
            Check(cat.Run("off").Result=="busy");
            cat.Tx="1C0000"; cat.Dropped=true;
            Check(cat.Run("off").Result!="off_sent" && cat.Writes.Count==0);
        });
        run("Remote: power on/off requests have distinct unconfirmed states",delegate {
            var cat=new Fake();
            Check(cat.Run("off").Result=="off_sent" && cat.Writes[0]=="1800");
            Check(cat.Run("on",0,3).Result=="on_sent" && cat.Writes[1]=="1801");
            Check(!cat.Run("on",0,2).Sleeping && cat.Writes.Count==2);
            Check(RemoteBands.Allowed("FT4",new[]{40},7047500));
            Check(!RemoteBands.Allowed("FT8",new[]{80},7074000));
            Check(!RemoteBands.Allowed("FT4",new[]{160},0));
        });
        run("Remote: reject replay and stale start, stop only web-owned runs on lease loss",delegate {
            var pair = new RemoteReply {owner="W1AAA",token=new string('a',64)};
            var link=new RemoteLink(pair,new[]{80},20);
            var reply=new RemoteReply {boot=link.Boot,controller=new string('b',64),ttl=6500,
                command=new RemoteCommand {name="start",id=Guid.NewGuid().ToString("N"),freq=3573000,rf=20}};
            var codec=new JavaScriptSerializer();
            Check(link.Accept(codec.Deserialize<RemoteReply>(codec.Serialize(reply)),10,75));
            Check(!link.Accept(reply,10,75) && !link.Lost(9000));
            link.OwnerLease=link.Controller;
            Check(link.Lost(8010) && !link.Lost(8009));
            reply.controller=new string('c',64);
            reply.command.id=Guid.NewGuid().ToString("N");
            reply.ttl=151;
            Check(!link.Accept(reply,50,201) && link.Lost(201));
            reply.command.name="stop"; reply.controller=""; reply.command.id=Guid.NewGuid().ToString("N");
            Check(link.Accept(reply,100,200));
            reply.boot=Guid.NewGuid().ToString("N");
            Check(!link.Accept(reply,100,200));
        });
        run("Remote: out-of-band watchdog remains latched after UI freeze, disarmed on release",delegate {
            int halts=0;
            var guard = new RemoteStopGuard(Stopwatch.StartNew(),0,()=>halts++);
            guard.Refresh(100);
            guard.Check(8099); Check(halts==0);
            guard.Check(8100); Check(halts==1 && guard.Expired);
            guard.Refresh(8150); guard.Check(8200); Check(halts==2);
            guard.Dispose(); guard.Check(10000); Check(halts==2);
        });
        run("Remote: station key encrypted for current Windows account, no plaintext saved",delegate {
            string path=Path.GetTempFileName();
            try
            {
                var pair=new RemoteReply {owner="W1AAA",token=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")};
                RemoteLink.Save(path,pair);
                Check(!File.ReadAllText(path).Contains(pair.token) && RemoteLink.Load(path).token==pair.token);
            }
            finally { File.Delete(path); }
        });
    }
}
