using System;
using System.Drawing;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        Button meterButton;
        MeterDialog meters;

        void AddMeterButton()
        {
            meterButton=new Button { Name="icomMeters" };
            meterButton.SetBounds(748,64,186,33);
            meterButton.Anchor=AnchorStyles.Top | AnchorStyles.Right;
            MeterBadge(false,false);
            updatesTip.SetToolTip(meterButton,"Открыть КСВ, выходную мощность и другие приборы IC-7300");
            meterButton.Click+=delegate { Guard(delegate {
                if (meters==null)
                {
                    meters=new MeterDialog(this,"tx");
                    meters.FormClosed+=delegate { meters=null; MeterBadge(false,false); };
                    meters.Show();
                }
                else
                {
                    if (meters.WindowState==FormWindowState.Minimized) meters.WindowState=FormWindowState.Normal;
                    meters.Activate();
                }
            }); };
            header.Controls.Add(meterButton);
        }

        void MeterBadge(bool warning,bool lost)
        {
            string label=lost ? "Приборы · нет данных" : warning ? "Приборы · тревога" : "Приборы IC-7300";
            if (meterButton.Text==label) return;
            meterButton.Text=label;
            if (lost || warning) StyleButton(meterButton,Color.FromArgb(156,44,47),Color.White,Color.Salmon);
            else StyleButton(meterButton,Color.FromArgb(25,65,77),Mint,Color.FromArgb(63,143,143));
        }

        Form MeterDemoForm(string state) { return new MeterDialog(this,state); }

        sealed class MeterDialog : Form
        {
            readonly MainForm main;
            readonly MeterHistory history=new MeterHistory();
            readonly MeterDisplay display;
            readonly Timer timer=new Timer { Interval=200 };
            readonly Button clear=new Button { Text="Снять отметку" };
            long next, opened, retryDetails;
            OmniRigChannel pending;
            volatile int generation;
            bool lost;
            const int Budget=1100;

            internal MeterDialog(MainForm owner,string state)
            {
                main=owner;
                Text="Приборы IC-7300   ·   AutoCQ   /   UB3DQY"+(owner.demo ? "   [ДЕМО]" : "");
                Icon=owner.Icon;
                AutoScaleMode=AutoScaleMode.Dpi;
                Font=new Font("Segoe UI",10F);
                StartPosition=FormStartPosition.CenterScreen;
                BackColor=Color.FromArgb(18,38,55);
                ForeColor=Color.White;
                ClientSize=new Size(740,504);
                MinimumSize=new Size(574,438);
                display=new MeterDisplay(history,owner.demo);
                display.SetBounds(0,0,740,452);
                display.Anchor=AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
                Controls.Add(display);
                var pin=new CheckBox { Text="Поверх окон" };
                pin.SetBounds(20,461,160,32);
                pin.Anchor=AnchorStyles.Bottom | AnchorStyles.Left;
                pin.CheckedChanged+=delegate { TopMost=pin.Checked; };
                Controls.Add(pin);
                var help=new Button { Text="Справка" };
                help.SetBounds(608,461,112,33);
                clear.SetBounds(425,461,171,33);
                foreach (Button b in new[] {help,clear})
                {
                    b.Anchor=AnchorStyles.Bottom | AnchorStyles.Right;
                    StyleButton(b,Color.FromArgb(29,60,78),Color.White,Color.FromArgb(64,112,132));
                    Controls.Add(b);
                }
                help.Click+=delegate { main.Guard(()=>OpenGuide("ic7300-meters","приборы-ic-7300")); };
                clear.Click+=delegate { history.Acknowledge(); RefreshMeters(); };
                if (main.demo) Demo(state);
                else
                {
                    Shown+=delegate { opened=main.icomClock.ElapsedMilliseconds; timer.Start(); };
                    timer.Tick+=delegate { Poll(); };
                }
                RefreshMeters();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { ++generation; timer.Dispose(); }
                base.Dispose(disposing);
            }

            void RefreshMeters()
            {
                clear.Enabled=history.CanAcknowledge;
                display.Invalidate();
                if (!main.demo) main.MeterBadge(history.Alert!="",lost);
            }

            bool Suspended()
            {
                return main.localStandby || main.powerBusy || main.UsbBusy || main.usbRestoring ||
                    main.correctingDial || main.remotePending!=null || main.cat!=null && main.cat.Sleeping;
            }

            void Poll()
            {
                long now=main.icomClock.ElapsedMilliseconds;
                if (main.closeWhenDone || Suspended())
                {
                    if (pending!=null) ++generation;
                    history.Disconnect();
                    lost=false;
                    display.Reason=main.localStandby || main.cat!=null && main.cat.Sleeping ?
                        "Ожидание включения IC-7300" : "Опрос приостановлен. Жду окончания настройки";
                    opened=now;
                    RefreshMeters();
                    return;
                }
                if (history.Expire(now) || history.Live==null && now-opened>=MeterHistory.StaleMs)
                {
                    if (!lost && history.Last>=0) main.Log("IC-7300 · Нет свежих показаний приборов. Проверьте CAT.");
                    lost=true;
                    display.Reason="Нет свежих данных. Проверьте IC-7300 и OmniRig Rig 1";
                    RefreshMeters();
                }
                if (!lost && history.Live==null && display.Reason!=MeterDisplay.Waiting)
                {
                    display.Reason=MeterDisplay.Waiting;
                    RefreshMeters();
                }
                var lane=main.channel;
                if (pending!=null && pending.Retired) { pending=null; ++generation; }
                if (now<next || pending!=null || lane.Active || lane.Retired || main.catReading ||
                    main.rigReading || main.usbReading || main.checkingPort) return;
                next=now+600;
                pending=lane;
                int epoch=generation;
                bool details=now>=retryDetails;
                DateTime utc=DateTime.UtcNow;
                // Low priority: no queued reads and no waiting for a control operation.
                main.IcomWorker(delegate {
                    MeterFrame frame=null;
                    Func<bool> valid=()=>!lane.Retired && generation==epoch &&
                        main.icomClock.ElapsedMilliseconds-now<Budget;
                    try
                    {
                        using (lane.Enter(main.icomClock,0))
                            if (valid()) frame=new RemoteOmniRig().ReadMeters(valid,details);
                    }
                    catch (Exception) { } // Age out the last sample even if COM never returns.
                    main.IcomReturn(delegate {
                        if (pending!=lane) return;
                        pending=null;
                        if (IsDisposed || lane.Retired || generation!=epoch || Suspended()) return;
                        // On a slow link try fewer commands. Never fill gaps from an older sample.
                        if (frame==null || !valid())
                        {
                            if (details && main.icomClock.ElapsedMilliseconds-now>=Budget)
                                retryDetails=main.icomClock.ElapsedMilliseconds+10000;
                            return;
                        }
                        string warning=history.Accept(frame,now,main.icomClock.ElapsedMilliseconds,utc);
                        display.SampleUtc=utc;
                        lost=false;
                        if (warning!="") main.Log("IC-7300 · "+warning);
                        RefreshMeters();
                    });
                });
            }

            void Demo(string state)
            {
                var t=new DateTime(2026,1,1,17,45,0,DateTimeKind.Utc);
                var tx=new MeterFrame { Tx=true,Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                    Po=114,Swr=22,Alc=0,Comp=0,Vd=150,Id=108 };
                history.Accept(tx,0,0,t);
                display.SampleUtc=t;
                if (state=="tx") return;
                if (state=="lost")
                {
                    history.Expire(3200);
                    display.Reason="Нет свежих данных. Проверьте IC-7300 и OmniRig Rig 1";
                    return;
                }
                tx.Swr=88;
                history.Accept(tx,700,700,t.AddSeconds(1));
                display.SampleUtc=t.AddSeconds(2);
                history.Accept(new MeterFrame { Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                    Signal=143,Vd=157,Id=14 },2000,2000,display.SampleUtc);
            }
        }
    }
}
