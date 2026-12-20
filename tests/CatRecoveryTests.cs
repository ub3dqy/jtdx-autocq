using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using JtdxAutoCq;

static class CatRecoveryTests
{
    const int Dial = 14074000;
    static void Check(bool ok)
    { if (!ok) throw new Exception("Unexpected CAT state"); }
    static RigSnapshot Rx()
    { return new RigSnapshot { Receive = true, Online = true, Hertz = Dial }; }
    static RadioStatus Idle()
    { return new RadioStatus { Frequency = Dial, Mode = "FT8" }; }
    static QtPacket Answer(byte[] probe, byte state)
    {
        var data=(byte[])probe.Clone();
        data[20]=state;
        return QtPacket.Parse(data);
    }

    internal static void RunAll(Action<string,Action> run)
    {
        run("Late hardware RX after OmniRig reconnect needs fresh meters, JTDX, audio and two confirmations, then manual reset",delegate {
            using (var form=new MainForm(true))
            {
                var flags=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Func<string,object> get=k=>typeof(MainForm).GetField(k,flags).GetValue(form);
                Action<string,object> set=(k,v)=>typeof(MainForm).GetField(k,flags).SetValue(form,v);
                Func<string,object[],object> call=(k,v)=>typeof(MainForm).GetMethod(k,flags).Invoke(form,v);
                Func<string,bool> flag=k=>(bool)typeof(MainForm).GetProperty(k,flags).GetValue(form,null);
                ((System.Windows.Forms.Timer)get("timer")).Stop();
                var clock=(System.Diagnostics.Stopwatch)get("icomClock");
                var h=(MeterHistory)get("meterHistory");
                var engine=(AutoCqEngine)get("engine");
                var c=new CatRecovery();
                var task=new StationRepair(-7000,7) { Rebound=true };
                var usb=new UsbRecovery();
                usb.Begin(-7000); usb.Checking(-6000);
                set("cat",c); set("usb",usb); set("repair",task); set("meterProfile",true);
                set("client",new IPEndPoint(IPAddress.Loopback,4321)); set("clientId","JTDX");
                set("clientVersion","2.2.160-32A-rc10"); set("lastSeen",DateTime.UtcNow);
                set("jtdxPresent",true); set("nativeStatusSeen",true);
                h.Trip="Test alarm";
                var probe=Activator.CreateInstance(typeof(MainForm).GetNestedType("RepairProbe",System.Reflection.BindingFlags.NonPublic),true);
                Action<string,object> fill=(k,v)=>probe.GetType().GetField(k,flags).SetValue(probe,v);
                fill("Target",new IcomUsb());
                Action<int,AudioLink> sample=(status,sound)=>{
                    fill("Status",status); fill("Sound",sound); fill("Radio",status==4 ? Rx() : null);
                    call("FinishRepairStep",new object[]{task,usb,RepairStep.Observe,c,c.Epoch,probe,clock.ElapsedMilliseconds});
                    Check(h.Locked && !flag("CanStartRadio") && !engine.Armed);
                };
                sample(5,AudioLink.Unknown);
                Check(task.VerifyOnly && usb.State=="checking" && !flag("MeterSuspended") && !flag("CanResetMeter"));
                long deadline=usb.VerifyUntil;
                sample(3,AudioLink.Unknown);
                Check(deadline==usb.VerifyUntil && !task.Closing);
                var idle=Idle();
                engine.OnStatus(idle,DateTime.UtcNow);
                c.Reply(Answer(c.Poll(3,1,clock.ElapsedMilliseconds,false),0x81),clock.ElapsedMilliseconds);
                c.Status(clock.ElapsedMilliseconds,idle);
                sample(4,AudioLink.Active); sample(4,AudioLink.Active);
                Check(usb.State=="checking");
                set("usbLastStatus",DateTime.UtcNow.AddMilliseconds(1));
                sample(4,AudioLink.Active); sample(4,AudioLink.Active);
                Check(usb.State=="checking");
                Thread.Sleep(15);
                long now=clock.ElapsedMilliseconds;
                h.Accept(new MeterFrame { Hertz=Dial, Mode="USB-D" },now,now,DateTime.UtcNow);
                sample(4,AudioLink.Active);
                sample(4,AudioLink.Missing);
                sample(4,AudioLink.Active);
                Check(!flag("CanResetMeter") && usb.State=="checking");
                sample(4,AudioLink.Active);
                Check(usb.State=="recovered" && get("repair")==null && flag("CanResetMeter"));
                call("ResetMeterTrip",null);
                Check(!h.Locked && !engine.Armed && !engine.Status.TxEnabled && !engine.Status.Transmitting);
            }
        });
        run("CAT: desktop, web, awards and resume share the same IC-7300 interlock",delegate {
            using (var form=new MainForm(true))
            {
                var flags=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Func<string,object> get=k=>typeof(MainForm).GetField(k,flags).GetValue(form);
                Action<string,object> set=(k,v)=>typeof(MainForm).GetField(k,flags).SetValue(form,v);
                Func<string,object[],object> call=(k,v)=>typeof(MainForm).GetMethod(k,flags).Invoke(form,v);
                ((System.Windows.Forms.Timer)get("timer")).Stop();
                var link=new RemoteLink(new RemoteReply {owner="K1ABC",token=new string('b',64)},new[]{20},20);
                var c=new CatRecovery();
                var s=Idle(); s.DeCall=link.Owner;
                var rig=Rx(); rig.Data=true; rig.Power=20;
                set("jtdxPresent",true); set("nativeStatusSeen",true);
                set("client",new IPEndPoint(IPAddress.Loopback,4321)); set("clientId","JTDX");
                set("clientVersion","2.2.160-32A-rc10"); set("lastSeen",DateTime.UtcNow);
                set("remoteRig",rig); set("cat",c);
                var engine=(AutoCqEngine)get("engine");
                engine.OnStatus(s,DateTime.UtcNow);
                Action<bool> expect=allowed=>{
                    call("UpdateUi",null);
                    Check(((System.Windows.Forms.Button)get("start")).Enabled==allowed);
                    Check((bool)call("RemoteReady",new object[]{link})==allowed);
                    object web=call("RemoteState",new object[]{link});
                    Check((bool)web.GetType().GetProperty("ready").GetValue(web,null)==allowed);
                    Check(!engine.Armed);
                };
                c.Reply(Answer(c.Poll(3,1,0,false),0x82),1);
                c.Status(2,s); c.Radio(c.Epoch,3,rig); expect(false);
                foreach(string action in new[]{"StartAutomation","StartRadioSession"})
                {
                    bool blocked=false;
                    try { call(action,action=="StartAutomation" ? null : new object[]{new AwardCatalog(),null}); }
                    catch(System.Reflection.TargetInvocationException ex)
                    { blocked=ex.InnerException is InvalidOperationException && ex.InnerException.Message.Contains("заблокирован"); }
                    Check(blocked && !engine.Armed);
                }
                c.Reply(Answer(c.Poll(3,2,4,false),0x81),5);
                c.Status(6,s); expect(false);
                c.Radio(c.Epoch,7,rig); expect(true);
                set("startupDial",new StartupDial(Dial)); expect(false);
                set("startupDial",null); set("correctingDial",true); expect(false);
                set("correctingDial",false); expect(true);
                s.Frequency+=55; expect(false);
                s.Frequency-=55; expect(true);
                var usb=new UsbRecovery(); set("usb",usb);
                usb.Checking(-3000);
                var task=new StationRepair(-4000,15);
                set("repair",task);
                var probe=Activator.CreateInstance(typeof(MainForm).GetNestedType("RepairProbe",System.Reflection.BindingFlags.NonPublic),true);
                Action<string,object> fill=(k,v)=>probe.GetType().GetField(k,flags).SetValue(probe,v);
                fill("Status",4); fill("Target",new IcomUsb()); fill("Radio",rig);
                Action<AudioLink> sample=sound=>{
                    fill("Sound",sound);
                    call("FinishRepairStep",new object[]{task,usb,RepairStep.Observe,c,c.Epoch,probe,7L});
                };
                expect(false);
                usb.VerifyUntil=1;
                fill("Status",2); fill("Radio",null);
                sample(AudioLink.Unknown);
                Check(usb.State=="checking" && usb.VerifyUntil>=110000 &&
                    task.Next==usb.VerifyUntil-110000+1000); // rapid poll while USB returns
                fill("Status",4); fill("Radio",rig);
                sample(AudioLink.Active); expect(false); // old JTDX status
                set("usbLastStatus",DateTime.UtcNow);
                sample(AudioLink.Silent); expect(false);
                sample(AudioLink.Active); expect(false);
                sample(AudioLink.Missing); expect(false); // discard the first confirmation
                sample(AudioLink.Active); expect(false);
                sample(AudioLink.Active); expect(true);
                Check(get("repair")==null && usb.State=="recovered");
                usb.Sleep(); expect(false);
                set("usb",null); c.Reset(true); expect(false);
            }
        });
        run("CAT: power cycle, live audio and a cached matching dial cannot authorize a session", delegate {
            var c=new CatRecovery();
            var usb=new UsbRecovery();
            c.Status(0,Idle());
            c.Reply(Answer(c.Poll(2,1,1,false),0x81),2);
            c.Radio(c.Epoch,3,Rx());
            Check(!c.Ready(3,Dial));
            c.Status(4,Idle());
            Check(c.Ready(4,Dial));
            int previous=c.Epoch;
            c.Reset(true); usb.Sleep();
            c.Status(1000,Idle());
            c.Radio(previous,1001,Rx());
            Check(!c.Due(9000) && !c.Ready(9000,Dial) && !usb.CanCycle(9000));
            c.Reset(false); usb.Suppressed=false;
            c.Status(10000,Idle());
            c.Reply(Answer(c.Poll(3,2,10001,true),0x82),10020);
            c.Radio(c.Epoch,11500,Rx());
            c.Reply(Answer(c.Poll(3,3,11800,true),0x82),11820);
            Check(!c.Ready(12000,Dial));
            int beforeRetry=c.Epoch;
            byte[] retry=c.Poll(3,4,13000,true);
            Check(retry[20]==0x41 && c.Attempts==1);
            c.Reply(Answer(retry,0x82),13050);
            c.Reply(Answer(c.Poll(3,5,14000,true),0x81),14025);
            c.Radio(beforeRetry,14100,Rx());
            Check(!c.Ready(14100,Dial));
            c.Radio(c.Epoch,14150,Rx());
            Check(!c.Ready(14151,Dial));
            c.Status(14200,Idle());
            Check(!c.Ready(14201,Dial+55) && c.Ready(14201,Dial));
            usb.Sample(14201,true,true,true,false);
            Check(usb.Fault);
            usb.Sample(18201,true,true,true,false);
            Check(!usb.Fault && !c.Ready(18202,Dial));
        });
        run("CAT: no response, stale packets, duplicate responses and late reads keep startup blocked",delegate {
            var c=new CatRecovery();
            c.Status(0,Idle());
            var first=c.Poll(2,1,1,false);
            var current=c.Poll(2,2,900,false);
            c.Reply(Answer(first,0x81),990);
            Check(!c.Native(991));
            c.Reply(Answer(current,0x81),2500);
            Check(!c.Native(2501));
            var good=c.Poll(3,3,3000,false);
            c.Reply(Answer(good,0x81),3030);
            c.Reply(Answer(good,0x82),3040);
            Check(c.Native(3050));
            c.Status(3070,Idle());
            c.Radio(c.Epoch,3100,Rx());
            Check(c.Ready(3101,Dial));
            c.Reply(Answer(c.Poll(3,4,3900,false),0x80),3950);
            Check(!c.Ready(3951,Dial));
            c.Status(4000,Idle());
            c.Reply(Answer(c.Poll(3,5,4500,false),0x81),4510);
            c.Status(4550,Idle());
            c.Radio(c.Epoch,4600,Rx());
            c.Reply(Answer(c.Poll(3,6,18000,false),0x81),18010);
            Check(!c.Ready(18020,Dial));
            c.Radio(c.Epoch,18030,new RigSnapshot { Online=true, Hertz=Dial });
            Check(!c.Ready(18040,Dial));
            c.Invalidate();
            Check(!c.Ready(18041,Dial));
        });
        run("CAT: bounded retries require fresh RX, no TX, no watchdog and an idle station",delegate {
            for(int scenario=0;scenario<8;scenario++)
            {
                var c=new CatRecovery();
                int requests=0;
                long last=-10000;
                for(int i=1;i<=55;i++)
                {
                    long t=i*1000;
                    var s=Idle();
                    s.TxEnabled=scenario==1; s.Transmitting=scenario==2; s.Watchdog=scenario==3;
                    c.Status(t,s);
                    if(scenario==4) c.Cancel();
                    if(scenario!=5) c.Radio(c.Epoch,t,scenario==6 ? new RigSnapshot() : Rx());
                    var q=c.Poll(3,(uint)i,t,scenario!=7);
                    if(q[20]==0x41) { ++requests; Check(t-last>=10000); last=t; }
                    c.Reply(Answer(q,0x82),t+100);
                    Check(!c.Ready(t+110,Dial));
                }
                Check(requests==(scenario==0 ? 3 : 0));
                Check(c.Exhausted(55000)==(scenario==0));
            }
        });
        run("CAT: USB recovery may retry after 30 seconds only with fresh hardware RX and an idle JTDX",delegate {
            var c=new CatRecovery();
            long last=0;
            for(int i=1;i<=38;i++)
            {
                long t=i*1000;
                c.Status(t,Idle());
                c.Radio(c.Epoch,t,Rx());
                var packet=c.Poll(3,(uint)i,t,true);
                if (packet[20]==0x41) last=t;
                c.Reply(Answer(packet,0x82),t+100);
            }
            Check(last>0 && c.Attempts==3);
            long due=last+30000;
            Check(!c.AnotherSeries(due)); // stale
            c.Reply(Answer(c.Poll(3,60,due-200,false),0x82),due-150);
            c.Status(due-100,Idle()); c.Radio(c.Epoch,due-100,Rx());
            Check(!c.AnotherSeries(due-1) && c.AnotherSeries(due));
            Check(c.Poll(3,61,due,true)[20]==0x41 && c.Attempts==1);
            c.Cancel();
            Check(!c.AnotherSeries(due+40000));
        });
        run("CAT: replies use only the selected peer, never LogHX or the normal heartbeat",delegate {
            using (var b=new UdpBridge(0,"JTDX"))
            using (var peer=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            using (var other=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            using (var log=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            {
                var to=new IPEndPoint(IPAddress.Loopback,b.Port);
                int replies=0, ordinary=0;
                b.CatReply=p=>replies++;
                b.Received=p=>ordinary++;
                var p0=QtPacket.CatProbe(3,17,false);
                p0[20]=0x81;
                peer.Send(p0,p0.Length,to);
                var normal=QtPacket.Replay("JTDX",3);
                peer.Send(normal,normal.Length,to);
                for(int i=0;i<60 && ordinary==0;i++) { Thread.Sleep(2); b.Poll(); }
                Check(ordinary==1 && replies==0);
                b.Upstream=(IPEndPoint)log.Client.LocalEndPoint;
                other.Send(p0,p0.Length,to);
                log.Send(p0,p0.Length,to);
                peer.Send(p0,p0.Length-1,to);
                peer.Send(p0,p0.Length,to);
                for(int i=0;i<60 && replies==0;i++) { Thread.Sleep(2); b.Poll(); }
                Check(replies==1 && ordinary==1 && log.Available==0 && peer.Available==0);
            }
        });
    }
}
