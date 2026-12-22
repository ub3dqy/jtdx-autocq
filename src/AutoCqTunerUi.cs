using System;
using System.Drawing;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        sealed partial class MeterDialog
        {
            readonly Button bypass=new Button { Name="icomBypass", Text="BYPASS" };
            readonly Button tune=new Button { Name="icomTune", Text="TUNER" };
            readonly Label tunerNote=new Label { Name="icomTunerState", AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft };
            volatile int tunerRequest;
            long pendingUntil, readAfter=-1, errorUntil, nextClick;
            TunerState shown;
            int shownHz;
            long shownAt;

            void AddTunerControls()
            {
                var row=new Panel { BackColor=Color.FromArgb(13,35,52),
                    Anchor=AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
                row.SetBounds(0,452,740,48);
                bypass.SetBounds(16,7,116,34);
                tune.SetBounds(140,7,116,34);
                tunerNote.SetBounds(273,3,452,42);
                tunerNote.Anchor=AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                row.Controls.AddRange(new Control[]{bypass,tune,tunerNote});
                Controls.Add(row);
                var tips=new ToolTip();
                tips.SetToolTip(bypass,"Включить или выключить обход тюнера. Подсветка по данным IC-7300.");
                tips.SetToolTip(tune,"Начать автоматическое согласование. IC-7300 кратковременно включит передачу.");
                bypass.Click+=delegate { main.Guard(()=>SendTuner(false)); };
                tune.Click+=delegate { main.Guard(()=>SendTuner(true)); };
                bypass.HelpRequested+=TunerHelp;
                tune.HelpRequested+=TunerHelp;
                Disposed+=delegate { ++tunerRequest; tips.Dispose(); };
            }

            void TunerHelp(object sender,HelpEventArgs e)
            {
                e.Handled=true;
                main.Guard(()=>OpenGuide("ic7300-tuner","bypass-и-tuner"));
            }

            bool FreshTuner(long now,long at)
            {
                return history.Live!=null && !history.Checking && at>readAfter &&
                    (main.demo || !main.MeterSuspended && !main.meterLost && !main.channel.Retired &&
                    now>=at && now-at<MeterHistory.StaleMs);
            }

            void RefreshTuner()
            {
                long now=main.icomClock.ElapsedMilliseconds;
                if (pendingUntil!=0 && now>=pendingUntil) FinishTuner(false,now);
                bool pending=pendingUntil!=0;
                shownAt=history.Last;
                shownHz=history.Live==null ? 0 : history.Live.Hertz;
                shown=!pending && FreshTuner(now,shownAt) ? history.Live.Tuner : TunerState.Unknown;
                bool direct=shown==TunerState.Bypass, tuning=shown==TunerState.Tuning;
                bool enabled=IcomTuner.Ready(shown) && !history.Live.Tx && now>=errorUntil;
                bypass.Enabled=tune.Enabled=enabled;
                var idle=Color.FromArgb(29,60,78);
                var border=Color.FromArgb(64,112,132);
                var gold=Color.FromArgb(255,202,105);
                if (bypass.BackColor!=(direct ? Mint : idle))
                    StyleButton(bypass,direct ? Mint : idle,direct ? Ink : Color.White,direct ? Mint : border);
                if (tune.BackColor!=(tuning ? gold : idle))
                    StyleButton(tune,tuning ? gold : idle,tuning ? Ink : Color.White,tuning ? gold : border);
                tunerNote.ForeColor=now<errorUntil ? Color.Salmon : direct ? Mint : tuning ? gold : Color.FromArgb(201,226,240);
                tunerNote.Text=pending ? "Отправляю команду…" :
                    now<errorUntil ? "Нет подтверждения команды IC-7300" :
                    direct ? "IC-7300 · BYPASS включён" :
                    tuning ? "Идёт настройка антенны…" :
                    shown==TunerState.On ? "IC-7300 · Тюнер включён" :
                    history.Live!=null && shownAt<=readAfter && now>=readAfter && now-readAfter<1500 ?
                        "Проверяю состояние тюнера…" : "Нет данных о тюнере";
            }

            bool CanRequestTuner(long now)
            {
                return pendingUntil==0 && now>=errorUntil && now>=nextClick &&
                    IcomTuner.Ready(shown) && FreshTuner(now,shownAt) &&
                    !history.Live.Tx && history.Live.Hertz==shownHz;
            }

            void SendTuner(bool start)
            {
                long now=main.icomClock.ElapsedMilliseconds;
                if (main.demo || IsDisposed || !CanRequestTuner(now)) return;
                // The next partial protection sample may already be in Live.
                // Use the state on screen, then recheck it on the radio.
                var expected=shown;
                nextClick=now+SystemInformation.DoubleClickTime;
                int hz=shownHz, epoch=main.meterEpoch, dial=main.dialEpoch, request=++tunerRequest;
                var lane=main.channel;
                long until=pendingUntil=now+1500;
                RefreshTuner();
                main.IcomWorker(delegate {
                    Func<bool> valid=()=>request==tunerRequest && !lane.Retired && epoch==main.meterEpoch && dial==main.dialEpoch &&
                        main.icomClock.ElapsedMilliseconds<until;
                    bool sent=false;
                    try
                    {
                        using (lane.Enter(main.icomClock,600))
                            if (valid()) sent=new RemoteOmniRig().SetTuner(start,expected,hz,valid);
                    }
                    catch (Exception) { } // No retries, including a lost acknowledgement.
                    main.IcomReturn(delegate {
                        if (IsDisposed || request!=tunerRequest) return;
                        FinishTuner(sent && valid(),main.icomClock.ElapsedMilliseconds);
                        RefreshTuner();
                    });
                });
            }

            void FinishTuner(bool sent,long now)
            {
                ++tunerRequest;
                pendingUntil=0;
                // FB acknowledges receipt only. Wait for a later meter poll
                // before lighting either button or accepting another click.
                readAfter=now;
                errorUntil=sent ? 0 : now+3000;
                main.nextMeter=Math.Min(main.nextMeter,now+300);
                if (!sent) main.Log("IC-7300 · Нет подтверждения команды тюнера. Проверьте состояние на аппарате.");
            }
        }
    }
}
