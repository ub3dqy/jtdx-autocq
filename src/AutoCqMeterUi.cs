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
            meterHistory.Limits=preferences.IcomProtection;
            meterHistory.Trip=preferences.IcomTrip ?? "";
            MeterBadge(meterHistory.Locked,false);
            updatesTip.SetToolTip(meterButton,"Открыть КСВ, выходную мощность и другие приборы IC-7300");
            meterButton.Click+=delegate { Guard(delegate {
                if (meters==null)
                {
                    meters=new MeterDialog(this,"tx");
                    meters.FormClosed+=delegate { meters=null; RefreshMeters(); };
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
            string label=meterHistory.Locked ? "Тревога · проверьте TX" : lost ? "Приборы · нет данных" : warning ? "Приборы · тревога" : "Приборы IC-7300";
            if (meterButton.Text==label) return;
            meterButton.Text=label;
            if (lost || warning) StyleButton(meterButton,Color.FromArgb(156,44,47),Color.White,Color.Salmon);
            else StyleButton(meterButton,Color.FromArgb(25,65,77),Mint,Color.FromArgb(63,143,143));
        }

        Form MeterDemoForm(string state) { return new MeterDialog(this,state); }

        Form LimitsDemoForm() { return new MeterLimitsDialog(this); }
        void ShowMeterLimits()
        {
            using (var dialog=new MeterLimitsDialog(this))
                dialog.ShowDialog(meters==null ? (Form)this : meters);
        }

        sealed class MeterDialog : Form
        {
            readonly MainForm main;
            readonly MeterHistory history;
            readonly MeterDisplay display;
            readonly Button clear=new Button();

            internal MeterDialog(MainForm owner,string state)
            {
                main=owner;
                history=owner.demo ? new MeterHistory { Guarding=true } : owner.meterHistory;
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
                pin.SetBounds(20,461,131,32);
                pin.Anchor=AnchorStyles.Bottom | AnchorStyles.Left;
                pin.CheckedChanged+=delegate { TopMost=pin.Checked; };
                Controls.Add(pin);
                var help=new Button { Text="Справка" };
                help.SetBounds(649,461,77,33);
                var limits=new Button { Text="Настройки защиты" };
                limits.SetBounds(340,461,159,33);
                limits.Click+=delegate { main.Guard(main.ShowMeterLimits); };
                clear.SetBounds(507,461,134,33);
                foreach (Button b in new[] {help,clear,limits})
                {
                    b.Anchor=AnchorStyles.Bottom | AnchorStyles.Right;
                    StyleButton(b,Color.FromArgb(29,60,78),Color.White,Color.FromArgb(64,112,132));
                    Controls.Add(b);
                }
                help.Click+=delegate { main.Guard(()=>OpenGuide("ic7300-meters","приборы-ic-7300")); };
                clear.Click+=delegate { main.Guard(delegate {
                    if (history.Locked && !main.demo) main.ResetMeterTrip();
                    else if (history.Locked) history.ResetTrip();
                    else history.Acknowledge();
                    if (main.demo) RefreshMeters(); else main.RefreshMeters();
                }); };
                if (main.demo) Demo(state);
                RefreshMeters();
            }

            internal void RefreshMeters()
            {
                if (IsDisposed) return;
                clear.Text=history.Locked ? "Сбросить защиту" : "Снять отметку";
                clear.Enabled=history.Locked ? (main.demo ? history.Live!=null && !history.Live.Tx : main.CanResetMeter) : history.CanAcknowledge;
                if (!main.demo) display.Reason=main.meterReason;
                display.Invalidate();
            }

            void Demo(string state)
            {
                var t=new DateTime(2026,1,1,17,45,0,DateTimeKind.Utc);
                var tx=new MeterFrame { Tx=true,Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                    Po=114,Swr=22,Alc=0,Comp=0,Vd=150,Id=108 };
                history.Accept(tx,0,0,t);
                if (state=="tx") return;
                if (state=="usb")
                {
                    history.LinkLost(1000,true,tx.Hertz);
                    return;
                }
                if (state=="ovf")
                {
                    history.Accept(new MeterFrame { Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                        Signal=195,Ovf=1,Vd=155,Id=14 },2000,2000,t.AddSeconds(2));
                    return;
                }
                if (state=="lost")
                {
                    history.Expire(3200);
                    display.Reason="Нет свежих данных. Проверьте IC-7300 и OmniRig Rig 1";
                    return;
                }
                tx.Swr=88;
                history.Accept(tx,700,700,t.AddSeconds(1));
                history.TripIfNeeded(701);
                history.Accept(new MeterFrame { Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                    Signal=143,Ovf=0,Vd=157,Id=14 },2000,2000,t.AddSeconds(2));
            }
        }
    }
}
