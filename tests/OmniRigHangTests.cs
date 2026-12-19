using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using JtdxAutoCq;

static class OmniRigHangTests
{
    static void Check(bool value)
    { if (!value) throw new Exception("OmniRig recovery invariant failed"); }

    static UsbRecovery Online()
    {
        var usb=new UsbRecovery();
        usb.Sample(0,true,true,true,false);
        return usb;
    }

    internal static void RunAll(Action<string,Action> run)
    {
        run("A local RX confirmation needs a new, fresh JTDX status and never authorizes a remote reset",delegate {
            var p=Online();
            p.Transmit(1000);
            p.WaitForLink(false);
            Check(!p.ConfirmAtRadio(2000)); // ordinary TX without a link-loss alarm
            p.Transmit(3000,true);
            foreach(long t in new long[]{4000,8000,12000})
                Check(p.Returning(t,3,false,true,t-1)==LinkAction.Wait);
            Check(p.ConfirmAtRadio(13000) && !p.ConfirmAtRadio(13001));
            Check(!p.CanCycle(15000) && !p.CanRebind(15000) && p.QuietSeconds(15000)==183);
            Check(p.Returning(15000,3,false,true,13000)==LinkAction.Wait);
            Check(p.Returning(16000,3,false,true,16001)==LinkAction.Wait);
            Check(p.Returning(17000,3,false,false,16900)==LinkAction.Wait);
            Check(p.Returning(19001,3,false,true,14001)==LinkAction.Wait);
            Check(p.Returning(20000,3,false,true,19950)==LinkAction.Cycle);
            p.Begin(20001,true);
            Check(p.Busy && !p.LocalPending(20002) && !p.ConfirmAtRadio(20002));
            p.Checking(20003);
            Check(p.CanRebind(25500) && !p.CanCycle(25500));
            p.Transmit(26000);
            Check(!p.CanRebind(26010) && p.QuietSeconds(26010)==195);
        });
        run("A stalled read after TX can only use fresh local confirmation once",delegate {
            var p=Online();
            p.Transmit(100,true);
            Check(!p.CanConfirm(101) && p.WaitForStalledRig(12100));
            Check(p.ConfirmAtRadio(12500));
            Check(!p.FreshRx(13000,12999,true) && !p.FreshRx(15000,12500,true));
            Check(!p.FreshRx(15000,14999,false) && p.FreshRx(15000,14999,true));
            Check(!p.FreshRx(32500,32499,true) && !p.CanCycle(32500));
            Check(p.ConfirmAtRadio(34000));
            p.Cancel();
            Check(!p.FreshRx(35000,34999,true) && !p.CanConfirm(35000) && !p.CanRecover(35000,34999));
        });
        run("New TX, loss of eligibility, standby and observation-only mode revoke early port recovery",delegate {
            foreach (var action in new Action<UsbRecovery>[] {
                u=>u.Transmit(16500),u=>u.RevokeConfirmation(),u=>u.Sleep(),u=>u.Fail(),
                u=>u.WaitForLink(true),u=>u.Returning(16500,5,false,true,16499) })
            {
                var p=Online(); p.Transmit(100,true); p.WaitForLink(false);
                Check(p.ConfirmAtRadio(16000));
                action(p);
                Check(!p.LocalPending(17000) && !p.CanRecover(17000,16999));
            }
        });
        run("A new Tune dropout after verified recovery gets a new attempt even before a full minute of uninterrupted RX",delegate {
            var p=Online();
            p.Begin(0); p.Checking(1); p.VerifyUntil=110001; // main form's repair window
            p.Sample(48000,true,true,true,false);
            p.Sample(50000,true,true,true,false);
            Check(p.State=="recovered");
            for(int t=54000;t<110000;t+=4000) p.Sample(t,true,true,true,false);
            // Dial changes and Tune interrupt the good-RX timer before the
            // next proof at 60 seconds. A new loss latches a new alarm.
            p.Sample(111000,true,false,true,false);
            p.Transmit(119000);
            p.Transmit(120000,true);
            p.WaitForLink(false);
            for(long t=124000;t<315000;t+=4000)
                Check(p.Returning(t,3,false,true,t-50)==LinkAction.Wait);
            Check(p.Returning(315000,3,false,true,314900)==LinkAction.Cycle);
            p.Begin(315001); p.Checking(315010);
            p.Transmit(315200,true);
            Check(!p.ConfirmAtRadio(316000) && !p.WaitForStalledRig(316000));
            Check(p.Returning(530000,3,false,true,529800)==LinkAction.Wait);
        });
        run("OmniRig: late COM return and a busy port during the 195 s pause keep the same recovery alive",delegate {
            var p=Online();
            p.Transmit(1210);
            Check(p.WaitForStalledRig(12034));
            p.ProbeReturned();
            foreach(int status in new[]{0,1,2,-1,6,4})
            {
                Check(p.Returning(17615,status,false,true,17500)==LinkAction.Wait);
                Check(p.Busy && p.Fault && p.QuietSeconds(17615)==179 && !p.CanCycle(17615));
            }
            for(long t=21615;t<196210;t+=4000)
                Check(p.Returning(t,3,false,true,t-200)==LinkAction.Wait);
            Check(p.Returning(196210,3,false,true,190000)==LinkAction.Wait);
            Check(p.Returning(200210,3,false,false,200100)==LinkAction.Wait);
            Check(p.Returning(204210,2,false,true,204200)==LinkAction.Wait);
            Check(p.Returning(208210,3,false,true,208200)==LinkAction.Wait);
            Check(p.Returning(212210,3,false,true,212200)==LinkAction.Wait);
            Check(p.Returning(216210,3,false,true,216200)==LinkAction.Cycle);
            p.Begin(216211);
            Check(p.Returning(300000,3,false,true,300000)==LinkAction.Wait);
        });
        run("OmniRig: radio returns without a reset, cached online status alone never restores operation",delegate {
            var p=Online();
            p.Transmit(1000);
            Check(p.WaitForStalledRig(12000));
            p.ProbeReturned();
            Check(p.Returning(16000,4,false,true,15999)==LinkAction.Wait);
            Check(p.Returning(20000,4,true,false,19999)==LinkAction.Wait);
            Check(p.Returning(21000,4,true,true,-1)==LinkAction.Wait);
            Check(p.Returning(22000,4,true,true,22001)==LinkAction.Wait);
            Check(p.Returning(24000,5,false,true,23999)==LinkAction.Wait && p.QuietSeconds(24000)==195);
            Check(p.Returning(28000,4,true,true,27999)==LinkAction.Verify && !p.CanCycle(28000) && p.Fault);
            p.Begin(28000); p.Checking(28000);
            p.Sample(32000,true,true,true,false);
            Check(p.Fault);
            p.Sample(36000,true,true,true,false);
            Check(p.State=="recovered");
        });
        run("OmniRig: an expired reset window permits observation only and STOP invalidates every pending action",delegate {
            var p=Online();
            Check(p.WaitForStalledRig(12000) && p.Expired(57000));
            p.WaitForLink(true);
            for(long t=60000;t<400000;t+=4000)
                Check(p.Returning(t,3,false,true,t-100)==LinkAction.Wait && p.Fault);
            Check(p.Returning(401000,4,true,true,400990)==LinkAction.Verify);
            p.Cancel();
            p.WaitForLink(false);
            Check(!p.AwaitingLink && p.Returning(402000,4,true,true,401999)==LinkAction.Wait);
            p.Sleep();
            Check(p.Returning(406000,3,false,true,405999)==LinkAction.Wait && !p.CanCycle(406000));
        });
        run("OmniRig: main form retries a transient probe, stays blocked and respects operator STOP",delegate {
            using (var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.Instance | BindingFlags.NonPublic;
                Func<string,object> get=k=>typeof(MainForm).GetField(k,flags).GetValue(form);
                Action<string,object> set=(k,v)=>typeof(MainForm).GetField(k,flags).SetValue(form,v);
                ((System.Windows.Forms.Timer)get("timer")).Stop();
                var p=Online();
                var permission=new UsbPermission(TestWorkspace.Create());
                permission.Save(Convert.ToBase64String(new byte[32]));
                set("usb",p); set("usbPermission",permission); set("cat",new CatRecovery());
                set("jtdxPresent",true); set("nativeStatusSeen",true);
                p.Transmit(1210);
                Check(p.WaitForStalledRig(12034));
                p.ProbeReturned();
                var probe=typeof(MainForm).GetMethod("CheckReturningRig",flags);
                foreach(int status in new[]{0,2,1,0})
                {
                    probe.Invoke(form,new object[]{p,17615L,status,false});
                    Check(!(bool)get("repairBlocked") && p.Fault && (long)get("nextUsbCheck")==21615);
                    Check(((string)get("usbNote")).Contains("179") && !(bool)get("usbRunning"));
                    Check(!(bool)typeof(MainForm).GetProperty("CanStartRadio",flags).GetValue(form,null));
                }
                typeof(MainForm).GetMethod("CancelUsbWait",flags).Invoke(form,null);
                probe.Invoke(form,new object[]{p,210000L,4,true});
                Check(p.State=="manual" && get("repair")==null && !(bool)get("usbRunning"));
            }
        });
        run("OmniRig: blocked COM worker cannot hold USB recovery or publish a stale result",delegate {
            var old=new OmniRigChannel();
            var clock=new Stopwatch();
            using (var started=new ManualResetEvent(false))
            using (var release=new ManualResetEvent(false))
            {
                bool late=false;
                var worker=new Thread((ThreadStart)delegate {
                    using(old.Enter(clock))
                    {
                        started.Set();
                        release.WaitOne(5000);
                        if (!old.Retired) late=true;
                    }
                });
                worker.IsBackground=true;
                worker.Start();
                try
                {
                    Check(started.WaitOne(2000));
                    Check(!old.TimedOut(11999) && old.TimedOut(12000));
                    old.Retired=true;
                    var usb=Online();
                    Check(usb.WaitForStalledRig(12000) && usb.Busy && usb.Fault);
                    Check(usb.FreshRx(14000,13900,true));
                    usb.Begin(14000);
                    int count=0;
                    old.CycleWithoutCom(()=>true,valid=>{
                        Check(old.Active && valid());
                        IcomUsb.IssueCycle(true,()=>true,valid,10,(code,port)=>{ Check(code==0x220444 && port==10); count++; });
                    });
                    Check(count==1 && !usb.WaitForStalledRig(27000));
                    var fresh=new OmniRigChannel();
                    using(fresh.Enter(clock)) Check(fresh.Active && old.Active);
                    Check(!fresh.Active && !fresh.TimedOut(30000));
                }
                finally { release.Set(); Check(worker.Join(2000)); }
                Check(!late && !old.Active);
                bool refused=false;
                try { using(old.Enter(clock)) {} } catch (TimeoutException) { refused=true; }
                Check(refused);
            }
        });
        run("OmniRig: the 80 m Tune timeout waits 195 seconds and needs new RX after the halt",delegate {
            var p=Online();
            p.Transmit(10000);
            Check(p.WaitForStalledRig(20000));
            Check(p.QuietSeconds(20000)==185 && p.QuietSeconds(204999)==1 && p.QuietSeconds(205000)==0);
            Check(!p.FreshRx(22000,21500,true));
            Check(!p.FreshRx(204999,204000,true));
            Check(!p.FreshRx(205000,199999,true));
            Check(!p.FreshRx(205000,205000,false));
            Check(p.FreshRx(205000,204500,true));
            p.Transmit(205001);
            Check(!p.FreshRx(205100,205050,true));
            Check(p.Expired(250000) && !p.FreshRx(250000,249900,true));
        });
        run("OmniRig: no reset on startup, stale heartbeat, unknown RX, STOP, power off or an expired wait",delegate {
            Check(!new UsbRecovery().WaitForStalledRig(12000));
            var p=Online();
            Check(p.WaitForStalledRig(12000));
            Check(!p.FreshRx(14000,12000,true) && !p.FreshRx(14000,14001,true));
            Check(!p.FreshRx(14000,13950,false) && !p.FreshRx(13999,13900,true));
            Check(p.Expired(57000) && !p.FreshRx(57000,56500,true));
            p.Cancel();
            Check(!p.Stalled && !p.FreshRx(58000,57600,true) && !p.WaitForStalledRig(59000));
            p=Online(); p.Sleep();
            Check(!p.WaitForStalledRig(30000));
            p=Online(); p.WaitForStalledRig(12000); p.Sleep();
            Check(!p.FreshRx(14000,13500,true));
        });
        run("OmniRig: cancel before the port operation if the call returns or permission is withdrawn",delegate {
            var channel=new OmniRigChannel();
            int calls=0;
            using(channel.Enter(new Stopwatch()))
            {
                channel.Retired=true;
                bool live=true;
                try
                {
                    channel.CycleWithoutCom(()=>live,valid=>{
                        live=false;
                        IcomUsb.IssueCycle(true,()=>true,valid,2,(code,port)=>calls++);
                    });
                }
                catch(InvalidOperationException) {}
            }
            try { channel.CycleWithoutCom(()=>true,valid=>calls++); }
            catch(InvalidOperationException) {}
            Check(calls==0);
            var p=Online();
            Check(p.WaitForStalledRig(12000));
            p.ProbeReturned();
            Check(p.Fault && !p.Stalled && !p.FreshRx(15000,14500,true));
            p.Sample(15000,true,true,true,false);
            Check(p.Fault);
            p.Sample(19000,true,true,true,false);
            Check(!p.Fault);
        });
        run("OmniRig: no second reset until two CAT confirmations and sustained good reception",delegate {
            var p=Online();
            p.WaitForStalledRig(12000);
            p.Begin(14000); p.Checking(16000);
            Check(!p.WaitForStalledRig(19000));
            p.Sample(20000,true,true,true,false);
            Check(p.Fault);
            p.Sample(24000,true,false,true,false);
            p.Sample(28000,true,true,true,false);
            Check(p.Fault);
            p.Sample(32000,true,true,true,false);
            Check(p.State=="recovered" && p.NeedsProof(34000));
            for(int t=36000;t<92000;t+=4000) p.Sample(t,true,true,true,false);
            Check(!p.WaitForStalledRig(91999));
            p.Sample(92000,true,true,true,false);
            Check(p.WaitForStalledRig(105000));
            p.Fail();
            Check(!p.WaitForStalledRig(180000));
        });
        run("OmniRig: a timeout disarms local and remote sessions, retires old reads and blocks restart",delegate {
            foreach(bool remote in new[]{false,true})
            using(var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.Instance | BindingFlags.NonPublic;
                Func<string,object> get=k=>typeof(MainForm).GetField(k,flags).GetValue(form);
                Action<string,object> set=(k,v)=>typeof(MainForm).GetField(k,flags).SetValue(form,v);
                ((System.Windows.Forms.Timer)get("timer")).Stop();
                var engine=(AutoCqEngine)get("engine");
                var old=(OmniRigChannel)get("channel");
                var p=Online();
                set("usb",p); set("cat",new CatRecovery());
                set("usbReading",true); set("catReading",true); set("rigReading",true);
                var link=new RemoteLink(new RemoteReply {owner="K1ABC",token=new string('b',64)},new[]{20},20);
                if(remote) { set("remote",link); link.OwnerLease="test"; }
                engine.OnStatus(new RadioStatus { Frequency=3573000, Mode="FT8" },DateTime.UtcNow);
                if(!engine.Armed) engine.Start(DateTime.UtcNow);
                Check(engine.Armed);
                typeof(MainForm).GetMethod("OmniRigTimeout",flags).Invoke(form,new object[]{p,12000L});
                Check(!engine.Armed && !link.Owned && p.Stalled && old.Retired && old!=get("channel"));
                Check(!(bool)get("catReading") && !(bool)get("usbReading") && !(bool)get("rigReading"));
                Check(!(bool)typeof(MainForm).GetProperty("CanStartRadio",flags).GetValue(form,null));
                typeof(MainForm).GetMethod("HaltAutomation",flags).Invoke(form,null);
                Check(!p.Stalled && !p.FreshRx(14100,14000,true));
            }
        });
        run("OmniRig: a frozen final COM check releases the USB worker, while STOP cancels its pending attempt",delegate {
            foreach(bool manual in new[]{false,true})
            using(var form=new MainForm(true))
            {
                const BindingFlags flags=BindingFlags.Instance | BindingFlags.NonPublic;
                Func<string,object> get=k=>typeof(MainForm).GetField(k,flags).GetValue(form);
                Action<string,object> set=(k,v)=>typeof(MainForm).GetField(k,flags).SetValue(form,v);
                ((System.Windows.Forms.Timer)get("timer")).Stop();
                var channel=(OmniRigChannel)get("channel");
                var p=Online();
                if(!manual)
                {
                    p.Sample(4000,false,false,true,false);
                    p.Sample(8000,false,false,true,false);
                    Check(p.Sample(12000,false,false,true,false));
                }
                set("usb",p); set("usbRunning",true); set("checkingPort",true);
                using(channel.Enter(new Stopwatch()))
                {
                    typeof(MainForm).GetMethod("CheckOmniRigTimeout",flags).Invoke(form,new object[]{p,12500L});
                    Check(channel.Retired && !(bool)get("usbRunning") && !(bool)get("checkingPort"));
                    Check(p.Stalled==!manual && p.Fault);
                    typeof(MainForm).GetMethod("CancelUsbWait",flags).Invoke(form,null);
                    Check(!p.Stalled);
                }
            }
        });
    }
}
