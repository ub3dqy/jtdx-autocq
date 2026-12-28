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
            updatesTip.SetToolTip(meterButton,"Приборы IC-7300, BYPASS и автоматическая настройка антенны");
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
            string label=meterHistory.Locked ? "Тревога · проверьте TX" : meterHistory.Checking ? "Приборы · повтор опроса" :
                lost ? "Приборы · нет данных" : warning ? "Приборы · тревога" : "Приборы IC-7300";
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

        sealed partial class MeterDialog : Form
        {
            readonly MainForm main;
            readonly MeterHistory history;
            readonly MeterDisplay display;
            readonly Button clear=new Button();
            readonly Panel recovery=new Panel();
            readonly Label stage=new Label(), countdown=new Label();
            readonly Button restore=new Button();
            readonly bool previewRecovery, previewBlocked;

            internal MeterDialog(MainForm owner,string state)
            {
                main=owner;
                previewRecovery=owner.demo && state=="recover";
                previewBlocked=owner.demo && state=="blocked";
                history=owner.demo ? new MeterHistory { Guarding=true } : owner.meterHistory;
                Text="Приборы IC-7300   ·   AutoCQ   /   UB3DQY"+(owner.demo ? "   [ДЕМО]" : "");
                Icon=owner.Icon;
                AutoScaleMode=AutoScaleMode.Dpi;
                Font=new Font("Segoe UI",10F);
                StartPosition=FormStartPosition.CenterScreen;
                BackColor=Color.FromArgb(18,38,55);
                ForeColor=Color.White;
                ClientSize=new Size(740,552);
                MinimumSize=new Size(574,486);
                display=new MeterDisplay(history,owner.demo);
                display.SetBounds(0,0,740,452);
                display.Anchor=AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
                Controls.Add(display);
                recovery.SetBounds(0,356,740,96);
                recovery.Anchor=AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
                recovery.BackColor=Color.FromArgb(11,31,46);
                Controls.Add(recovery);
                stage.SetBounds(17,2,706,37);
                stage.TextAlign=ContentAlignment.MiddleLeft;
                countdown.SetBounds(17,43,706,42);
                countdown.TextAlign=ContentAlignment.MiddleLeft;
                countdown.ForeColor=Color.FromArgb(255,215,132);
                foreach (var label in new[] { stage,countdown })
                {
                    label.Anchor=AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
                    recovery.Controls.Add(label);
                }
                restore.Text="Передачу снял вручную — восстановить связь";
                restore.SetBounds(357,42,366,43);
                restore.Anchor=AnchorStyles.Right | AnchorStyles.Top;
                StyleButton(restore,Color.FromArgb(15,91,91),Color.White,Color.FromArgb(80,202,198));
                restore.Click+=delegate { if (!main.demo) main.Guard(()=>main.ConfirmLocalRecovery(this)); };
                recovery.Controls.Add(restore);
                AddTunerControls();
                var pin=new CheckBox { Text="Поверх окон" };
                pin.SetBounds(20,509,131,32);
                pin.Anchor=AnchorStyles.Bottom | AnchorStyles.Left;
                pin.CheckedChanged+=delegate { TopMost=pin.Checked; };
                Controls.Add(pin);
                var help=new Button { Text="Справка" };
                help.SetBounds(649,509,77,33);
                var limits=new Button { Text="Настройки защиты" };
                limits.SetBounds(340,509,159,33);
                limits.Click+=delegate { main.Guard(main.ShowMeterLimits); };
                clear.SetBounds(507,509,134,33);
                foreach (Button b in new[] {help,clear,limits})
                {
                    b.Anchor=AnchorStyles.Bottom | AnchorStyles.Right;
                    StyleButton(b,Color.FromArgb(29,60,78),Color.White,Color.FromArgb(64,112,132));
                    Controls.Add(b);
                }
                help.Click+=delegate { main.Guard(()=> {
                    if (history.Locked) OpenGuide("ic7300-protection","защита-передачи-ic-7300");
                    else OpenGuide("ic7300-meters","приборы-ic-7300");
                }); };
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
                RefreshTuner();
                clear.Text=history.Locked ? "Сбросить защиту" : "Снять отметку";
                string block=!history.Locked ? "" : !main.demo ? main.MeterResetBlock :
                    previewBlocked ? PrepareAgain : history.Live==null || history.Live.Tx ? "Проверьте TX на аппарате." : "";
                clear.Enabled=history.Locked ? block=="" : history.CanAcknowledge;
                display.ResetMessage=block=="" ? ResetHint : block;
                if (!main.demo) display.Reason=main.meterReason;
                bool active=previewRecovery || !main.demo && main.UsbBusy;
                recovery.Visible=active;
                display.Height=active ? recovery.Top : recovery.Bottom;
                if (active)
                {
                    bool offer=previewRecovery || main.OfferLocalRecovery();
                    restore.Visible=offer;
                    countdown.Width=(offer ? restore.Left : stage.Right)-countdown.Left;
                    countdown.Text=previewRecovery ? "Пауза после TX · ещё 164 с" : main.RecoveryProgress();
                    stage.Text=offer ? "Только у трансивера. Убедитесь, что TX/RX горит зелёным и усилитель отключён." :
                        main.RecoveryDetail();
                }
                display.Present();
            }

            void Demo(string state)
            {
                var t=new DateTime(2026,1,1,17,45,0,DateTimeKind.Utc);
                var tx=new MeterFrame { Tx=true,Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,Tuner=TunerState.On,
                    Po=114,Swr=22,Alc=0,Comp=0,Vd=150,Id=108 };
                history.Accept(tx,0,0,t);
                if (state=="tx") return;
                if (state=="bypass" || state=="off" || state=="tuner" || state=="retuned")
                {
                    if (state=="bypass") feedback.Accepted(TunerState.On,3573000,1200);
                    if (state=="tuner") feedback.Accepted(TunerState.Off,3573000,1200);
                    if (state=="retuned")
                    {
                        history.Accept(new MeterFrame { Hertz=3573000,Tuner=TunerState.Off },500,500,t);
                        RefreshTuner();
                        history.Accept(new MeterFrame { Hertz=3573000,Tuner=TunerState.Tuning },1100,1100,t);
                        RefreshTuner();
                    }
                    history.Accept(new MeterFrame { Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                        Signal=143,Ovf=0,Vd=157,Id=14,Tuner=state=="tuner" ? TunerState.On : TunerState.Off },
                        2000,2000,t.AddSeconds(2));
                    return;
                }
                if (state=="retry")
                {
                    history.Contact(2750,true,tx.Hertz);
                    history.Checking=history.MayRetry(3000,true,tx.Hertz);
                    return;
                }
                if (state=="usb" || previewRecovery)
                {
                    history.LinkLost(1000,true,tx.Hertz,UsbLoss);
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
                if (previewBlocked) history.LinkLost(1000,true,tx.Hertz,"Передача без свежих показаний IC-7300");
                else
                {
                    tx.Swr=88;
                    history.Accept(tx,700,700,t.AddSeconds(1));
                    history.TripIfNeeded(701);
                }
                history.Accept(new MeterFrame { Hertz=3573000,Mode="USB-D",Filter="FIL1",Setting=35,
                    Signal=143,Ovf=0,Vd=157,Id=14,Tuner=TunerState.Off },2000,2000,t.AddSeconds(2));
            }
        }
    }
}
