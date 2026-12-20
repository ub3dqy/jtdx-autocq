using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using JtdxAutoCq;

static class StationRepairTests
{
    static void Check(bool ok)
    { if (!ok) throw new Exception("Station repair invariant failed"); }

    internal static void RunAll(Action<string,Action> run)
    {
        run("After uncertain TX a passive check never rebinds OmniRig or restarts silent JTDX",delegate {
            var task=new StationRepair(0,7);
            task.WaitForReceive(5100);
            Check(task.VerifyOnly && task.UncertainAt==5100 && task.Next==9100);
            Check(task.Decide(9200,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
            for(int i=0;i<12;i++)
                Check(task.Decide(10000+i*1000,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(!task.Closing && !task.Restarted && !task.Rebound);
            Check(task.Decide(23000,4,true,true,AudioLink.Active,true,true,false)==RepairStep.Stop);
        });
        run("Local recovery: a simulated USB return, OmniRig rebind and silent JTDX restart still require two RX checks",delegate {
            var p=new UsbRecovery();
            p.Sample(0,true,true,true,false);
            p.Transmit(1000,true);
            foreach (long at in new long[]{2000,6000,10000})
                Check(!p.Sample(at,false,false,true,false));
            const long confirmed=11000;
            Check(p.ConfirmAtRadio(confirmed) && p.ConfirmationDeadline==31000);
            Check(p.Returning(12000,3,false,true,11800)==LinkAction.Cycle);
            p.Begin(12050,true); p.Checking(12100);
            var t=new StationRepair(12100,7);
            Check(t.Decide(13200,0,false,false,AudioLink.Missing,false,false,true)==RepairStep.Observe);
            Check(t.Decide(17600,3,false,false,AudioLink.Unknown,p.CanRebind(17600),false,true)==RepairStep.Bind);
            foreach(long at in new long[]{19000,20200,21400,22600})
                Check(t.Decide(at,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(t.Decide(23800,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Close);
            Check(t.AfterClose(24500,true,true)==RepairStep.Launch);
            t.Launched(24700,11);
            Check(t.Decide(26300,4,true,false,AudioLink.Active,true,true,true)==RepairStep.Observe);
            foreach(long at in new long[]{28200,29800})
            {
                var step=t.Decide(at,4,true,true,AudioLink.Active,true,true,true);
                Check(step==RepairStep.Verify);
                p.Sample(at,true,step==RepairStep.Verify,true,false);
                Check((at==29800)==(p.State=="recovered"));
            }
            Check(!p.CanCycle(29800) && !p.LocalPending(29800));
        });
        run("Fast port checks still require an idle desktop and exactly one rebind, then slow down",delegate {
            var t=new StationRepair(0,7);
            Check(t.Next==1000 && t.ProbeDelay(12000)==1000 && t.ProbeDelay(15000)==4000);
            Check(t.Decide(4900,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
            Check(t.Decide(5100,3,false,false,AudioLink.Unknown,true,true,true,false)==RepairStep.Observe);
            Check(t.WaitingForDesktop && !t.Rebound && t.Countdown(5200).Contains("2 с"));
            Check(t.Decide(7600,3,false,false,AudioLink.Unknown,true,true,true,true)==RepairStep.Bind);
            Check(!t.WaitingForDesktop && t.Rebound);
            Check(t.Decide(9000,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
        });
        run("Repeated RX and silent audio expedite one JTDX restart, a missing device restarts the wait",delegate {
            var t=new StationRepair(0,7);
            foreach(int n in new[]{6000,7100,8200,9300})
                Check(t.Decide(n,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(t.Countdown(9300).Contains("1 с"));
            Check(t.Decide(10000,4,true,true,AudioLink.Missing,true,true,true)==RepairStep.Observe);
            foreach(int n in new[]{11000,12200,13400,14800})
                Check(t.Decide(n,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(t.Decide(15100,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Close);
            Check(t.AfterClose(15400,true,true)==RepairStep.Launch);
            t.Launched(15500,8);
            Check(t.Decide(16800,4,true,true,AudioLink.Active,true,true,true)==RepairStep.Verify);
            Check(t.Decide(25000,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
        });
        run("USB dropout: offline OmniRig, lost SoundInput, clean relaunch, two matching hardware and audio replies",delegate {
            var p=new UsbRecovery();
            p.Sample(0,true,true,true,false);
            p.Transmit(1000);
            p.Sample(2000,false,false,true,false);
            p.Sample(6000,false,false,true,false);
            Check(!p.Sample(10000,false,false,true,false) && !p.CanCycle(195999));
            Check(p.Sample(196000,false,false,true,false));
            p.Begin(196000);p.Checking(197000);
            var t=new StationRepair(197000,7);
            Check(t.Decide(200000,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
            Check(t.Decide(205000,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Bind);
            Check(t.Decide(207000,3,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
            Check(t.Decide(209000,4,true,false,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(t.Decide(216999,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            Check(t.Decide(217000,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Close);
            Check(t.AfterClose(218000,false,true)==RepairStep.Observe);
            Check(t.AfterClose(220000,true,true)==RepairStep.Launch);
            t.Launched(220000,9);
            Check(t.Pid==9 && t.Restarted && !t.Closing);
            Check(t.Decide(224000,4,true,false,AudioLink.Active,true,true,true)==RepairStep.Observe);
            for (int n=0;n<2;n++)
            {
                long time=226000+n*1800;
                Check(t.Decide(time,4,true,true,AudioLink.Active,true,true,true)==RepairStep.Verify);
                p.Sample(time,true,true,true,false);
                Check((p.State=="recovered")==(n==1));
            }
        });
        run("Recovery never loops JTDX, restarts another PID or overrides close timeout",delegate {
            var t=new StationRepair(0,7);
            t.Launched(1000,11);
            foreach (int time in new[]{5000,18000,32000})
                Check(t.Decide(time,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Observe);
            t=new StationRepair(0,7);
            t.Pid=99;
            t.Decide(10,4,true,true,AudioLink.Silent,true,true,true);
            Check(t.Decide(9000,4,true,true,AudioLink.Silent,true,true,true)==RepairStep.Stop);
            t=new StationRepair(0,7) { Closing=true,CloseAt=1000 };
            Check(t.AfterClose(17001,true,true)==RepairStep.Stop);
            Check(t.AfterClose(1200,true,false)==RepairStep.Stop);
        });
        run("TX, STOP, missing endpoint, busy rig and missing permission cannot lead to a restart",delegate {
            var t=new StationRepair(0,7);
            Check(t.Decide(9000,5,false,false,AudioLink.Active,true,true,true)==RepairStep.Stop);
            Check(t.Decide(9000,3,false,false,AudioLink.Unknown,true,true,false)==RepairStep.Stop);
            Check(t.Decide(9000,3,false,false,AudioLink.Unknown,false,true,true)==RepairStep.Observe);
            Check(t.Decide(10000,2,false,false,AudioLink.Unknown,true,true,true)==RepairStep.Observe);
            foreach (var link in new[]{AudioLink.Unknown, AudioLink.Missing})
                Check(t.Decide(30000,4,true,true,link,true,true,true)==RepairStep.Observe);
            t.Decide(31000,4,true,true,AudioLink.Silent,true,true,true);
            Check(t.Decide(40000,4,true,true,AudioLink.Silent,true,false,true)==RepairStep.Stop);
            var u=new UsbRecovery(); u.Transmit(0); u.Checking(160000);
            Check(!u.CanRebind(194999) && u.CanRebind(195000));
            u.Cancel();
            Check(!u.CanRebind(196000));
        });
        run("USB device identity, exact COM port and no extra launch arguments",delegate {
            Check(!StationRepair.Changed(0,8) && !StationRepair.Changed(9,0) && !StationRepair.Changed(8,8) && StationRepair.Changed(8,9));
            Check(!StationRepair.DeviceLost(9,0,false) && !StationRepair.DeviceLost(9,9,false));
            Check(StationRepair.DeviceLost(9,0,true) && StationRepair.DeviceLost(9,10,false));
            Check(StationClients.PortMatches("COM 3","COM3") && !StationClients.PortMatches("COM 30","COM3"));
            const string app=@"D:\radio\jtdx.exe";
            Check(StationClients.DefaultLaunch("\""+app+"\" ",app));
            Check(!StationClients.DefaultLaunch(app+" --rig-name=Other",app));
            string file=Path.Combine(TestWorkspace.Create(),"JTDX.ini");
            File.WriteAllText(file,"[Configuration]\nRig=OmniRig Rig 1\nUDPServer=127.0.0.1\nUDPServerPort=2247\nSoundInName=Mic (USB Audio CODEC )\nSoundOutName=Speakers (USB Audio CODEC )\n");
            var ini=new IniFile(file);
            Check(StationClients.StandardProfile(ini));
            ini.Put("Configuration","SoundInName","default");
            Check(!StationClients.StandardProfile(ini));
        });
        run("A second hung OmniRig read during JTDX verification loses its proof, never the active recovery",delegate {
            using (var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                Func<string,FieldInfo> field=x=>typeof(MainForm).GetField(x,flags);
                ((Timer)field("timer").GetValue(form)).Stop();
                var p=new UsbRecovery();
                p.Begin(0); p.Checking(1000);
                p.Sample(5000,true,true,true,false);
                var t=new StationRepair(1000,7) { Rebound=true,InFlight=true,WorkerAt=6000,ActiveStep=RepairStep.Observe };
                var permission=new UsbPermission(TestWorkspace.Create());
                permission.Save(Convert.ToBase64String(new byte[32]));
                field("usbPermission").SetValue(form,permission);
                field("usb").SetValue(form,p);
                field("repair").SetValue(form,t);
                field("jtdxPresent").SetValue(form,true);
                field("nativeStatusSeen").SetValue(form,true);
                var engine=(AutoCqEngine)field("engine").GetValue(form);
                engine.OnStatus(new RadioStatus { Frequency=3573000, Mode="FT8" },DateTime.UtcNow);
                var first=(OmniRigChannel)field("channel").GetValue(form);
                var tick=typeof(MainForm).GetMethod("CheckRepair",flags);
                using(first.Enter(new System.Diagnostics.Stopwatch()))
                {
                    tick.Invoke(form,new object[]{p,18500L});
                    Check(t.RetiredProbe==first && first.Retired && !t.InFlight && t.Rebound && !t.Restarted);
                    Check(p.State=="checking" && t.Next==22500 && !(bool)field("repairBlocked").GetValue(form));
                    var second=(OmniRigChannel)field("channel").GetValue(form);
                    using(second.Enter(new System.Diagnostics.Stopwatch()))
                    {
                        t.InFlight=true;
                        tick.Invoke(form,new object[]{p,38000L});
                        Check(!second.Retired && t.InFlight && field("channel").GetValue(form)==second);
                    }
                }
                Check(!p.CanCycle(50000));
                p.Sample(50000,true,true,true,false);
                Check(p.Fault);
                p.Sample(54000,true,true,true,false);
                Check(!p.Fault && !engine.Armed);
            }
        });
        run("Stop cancels active repair and a late worker cannot restart the application",delegate {
            using(var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                Func<string,FieldInfo> field=x=>typeof(MainForm).GetField(x,flags);
                ((Timer)field("timer").GetValue(form)).Stop();
                var p=new UsbRecovery(); p.Checking(0);
                field("usb").SetValue(form,p);
                field("repair").SetValue(form,new StationRepair(0,7) { Closing=true,InFlight=true });
                int epoch=(int)field("usbEpoch").GetValue(form);
                typeof(MainForm).GetMethod("CancelUsbWait",flags).Invoke(form,null);
                Check(field("repair").GetValue(form)==null && p.State=="failed" && (int)field("usbEpoch").GetValue(form)>epoch);
                Check(!(bool)typeof(MainForm).GetProperty("CanStartRadio",flags).GetValue(form,null));
            }
        });
        run("Late RX verification times out safely and STOP cannot be undone by late meter readings",delegate {
            foreach (bool cancel in new[]{true,false})
            using (var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                Func<string,FieldInfo> field=x=>typeof(MainForm).GetField(x,flags);
                ((Timer)field("timer").GetValue(form)).Stop();
                var p=new UsbRecovery(); p.Checking(0);
                var t=new StationRepair(0,7); t.WaitForReceive(1);
                var permission=new UsbPermission(TestWorkspace.Create());
                permission.Save(Convert.ToBase64String(new byte[32]));
                field("usbPermission").SetValue(form,permission);
                field("usb").SetValue(form,p);
                field("repair").SetValue(form,t);
                field("meterProfile").SetValue(form,true);
                var h=(MeterHistory)field("meterHistory").GetValue(form);
                h.Trip="Alarm";
                if (cancel) typeof(MainForm).GetMethod("CancelUsbWait",flags).Invoke(form,null);
                else typeof(MainForm).GetMethod("CheckRepair",flags).Invoke(form,new object[]{p,p.VerifyUntil});
                h.Accept(new MeterFrame { Hertz=3573000 },0,0,DateTime.UtcNow);
                Check(field("repair").GetValue(form)==null && p.State=="failed" && h.Locked);
                Check((bool)field("repairBlocked").GetValue(form));
                Check(!(bool)typeof(MainForm).GetProperty("CanResetMeter",flags).GetValue(form,null));
                Check(!(bool)typeof(MainForm).GetProperty("CanStartRadio",flags).GetValue(form,null));
            }
        });
    }
}
