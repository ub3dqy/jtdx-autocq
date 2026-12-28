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
            readonly Button tune=new Button { Name="icomTune", Text="TUNER · Настроить" };
            readonly Label tunerNote=new Label { Name="icomTunerState", AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft };
            volatile int tunerRequest;
            long pendingUntil, readAfter=-1, errorUntil, nextClick;
            readonly BypassFeedback feedback=new BypassFeedback();
            TunerState requestedFrom, lastState;
            int requestedHz, lastHz;
            bool requestedTune, logNextState, tunedAfterOff;
            long lastReading;
            TunerState shown;
            int shownHz;
            long shownAt;

            void AddTunerControls()
            {
                var row=new Panel { BackColor=Color.FromArgb(13,35,52),
                    Anchor=AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
                row.SetBounds(0,452,740,48);
                bypass.SetBounds(16,6,150,36);
                tune.SetBounds(174,6,154,36);
                tunerNote.SetBounds(342,3,384,42);
                tunerNote.Anchor=AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                row.Controls.AddRange(new Control[]{bypass,tune,tunerNote});
                Controls.Add(row);
                var tips=new ToolTip();
                tips.SetToolTip(bypass,"Короткое нажатие TUNER. Переключить ON ↔ OFF на IC-7300. На внешнем тюнере проверьте индикатор Bypass.");
                tips.SetToolTip(tune,"Как удержание TUNER. Один щелчок запускает согласование с кратковременной передачей.");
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
                var reading=FreshTuner(now,shownAt) ? history.Live.Tuner : TunerState.Unknown;
                shown=pending ? TunerState.Unknown : reading;
                bool checking=feedback.Checking;
                feedback.Observe(reading,shownHz,shownAt,main.demo ? shownAt : now);
                bool direct=feedback.Confirmed && shown==TunerState.Off, tuning=shown==TunerState.Tuning;
                if (shownHz!=lastHz || history.Live==null || history.Checking ||
                    shownAt-lastReading>=MeterHistory.StaleMs)
                {
                    tunedAfterOff=false;
                    lastState=TunerState.Unknown;
                }
                if (shown!=TunerState.Unknown)
                {
                    if (tuning && lastState==TunerState.Off) tunedAfterOff=true;
                    if (!main.demo && (logNextState || shown!=lastState || shownHz!=lastHz ||
                        checking && !feedback.Checking))
                        main.DiagnosticEvent("IC-7300 · 1C01 · "+shownHz+" Гц · "+shown+
                            (history.Live.Tx ? " · TX" : " · RX")+
                            (tuning && tunedAfterOff ? " · настройка после OFF" :
                            feedback.Confirmed ? " · BYPASS, IC-7300 подтвердил переключение" :
                            feedback.Unchanged ? " · BYPASS, состояние не изменилось" : ""));
                    lastState=shown;
                    lastHz=shownHz;
                    lastReading=shownAt;
                    logNextState=false;
                }
                bool enabled=IcomTuner.Ready(shown) && !feedback.Checking && !history.Live.Tx && now>=errorUntil;
                bypass.Enabled=enabled && TunerAllowed(false,shown,now);
                tune.Enabled=enabled && TunerAllowed(true,shown,now);
                bypass.Text=!enabled ? "BYPASS" : shown==TunerState.On ? "Включить BYPASS" : "Выйти из BYPASS";
                var idle=Color.FromArgb(29,60,78);
                var border=Color.FromArgb(64,112,132);
                var gold=Color.FromArgb(255,202,105);
                var blocked=Color.FromArgb(153,175,186);
                var bypassColor=direct ? Mint : history.Locked && !bypass.Enabled ? blocked : idle;
                var tuneColor=tuning ? gold : history.Locked ? blocked : idle;
                if (bypass.BackColor!=bypassColor)
                    StyleButton(bypass,bypassColor,direct ? Ink : Color.White,direct ? Mint : border);
                if (tune.BackColor!=tuneColor)
                    StyleButton(tune,tuneColor,tuning ? Ink : Color.White,tuning ? gold : border);
                tunerNote.ForeColor=history.Locked || now<errorUntil ? Color.Salmon : direct ? Mint :
                    tuning || feedback.Unchanged || tunedAfterOff ? gold : Color.FromArgb(201,226,240);
                tunerNote.Text=history.Locked ? "Тревога · Настройка заблокирована\nдо сброса защиты" :
                    pending ? "Отправляю команду…" :
                    now<errorUntil ? "Нет подтверждения команды IC-7300" :
                    direct ? "IC-7300 подтвердил OFF\nПроверьте Bypass на внешнем тюнере" :
                    tuning ? "Идёт настройка антенны…" :
                    feedback.Checking ? "Проверяю ответ на BYPASS…" :
                    feedback.Unchanged ? "IC-7300 остался в "+(shown==TunerState.On ? "ON" : "OFF")+" · Нет переключения" :
                    tunedAfterOff && IcomTuner.Ready(shown) ? "После OFF была настройка · Сейчас "+
                        (shown==TunerState.On ? "ON" : "OFF")+"\nПроверьте Bypass на внешнем тюнере" :
                    feedback.Confirmed ? "IC-7300 подтвердил ON · Тюнер включён" :
                    shown==TunerState.Off ? "IC-7300 · OFF\nПроверьте Bypass на внешнем тюнере" :
                    shown==TunerState.On ? "IC-7300 · Тюнер включён" :
                    history.Live!=null && shownAt<=readAfter && now>=readAfter && now-readAfter<1500 ?
                        "Проверяю состояние тюнера…" : "Нет данных о тюнере";
            }

            // Both a match and leaving bypass can key the transmitter. Only
            // switching to OFF is safe to offer after a confirmed return to RX.
            bool TunerAllowed(bool start,TunerState state,long now)
            {
                return !history.Locked || (!start && state==TunerState.On &&
                    history.FreshRx(main.demo ? history.Last : now));
            }

            bool CanRequestTuner(long now,bool start)
            {
                return pendingUntil==0 && !feedback.Checking && now>=errorUntil && now>=nextClick &&
                    IcomTuner.Ready(shown) && FreshTuner(now,shownAt) && TunerAllowed(start,shown,now) &&
                    !history.Live.Tx && history.Live.Hertz==shownHz;
            }

            void SendTuner(bool start)
            {
                long now=main.icomClock.ElapsedMilliseconds;
                if (main.demo || IsDisposed || !CanRequestTuner(now,start)) return;
                // The next partial protection sample may already be in Live.
                // Use the state on screen, then recheck it on the radio.
                var expected=shown;
                feedback.Clear();
                requestedFrom=expected;
                requestedHz=shownHz;
                requestedTune=start;
                main.DiagnosticEvent("IC-7300 · "+(start ? "TUNER" : "BYPASS")+" · "+requestedHz+" Гц · до запроса "+expected+
                    " · команда "+IcomTuner.Command(start,expected));
                nextClick=now+SystemInformation.DoubleClickTime;
                int hz=shownHz, epoch=main.meterEpoch, dial=main.dialEpoch, request=++tunerRequest;
                var lane=main.channel;
                long until=pendingUntil=now+1500;
                RefreshTuner();
                main.IcomWorker(delegate {
                    // LatchStop and ResetMeterTrip both advance meterEpoch. A
                    // request queued before either event cannot survive it.
                    Func<bool> valid=()=>request==tunerRequest && !lane.Retired && epoch==main.meterEpoch && dial==main.dialEpoch &&
                        main.icomClock.ElapsedMilliseconds<until;
                    bool sent=false;
                    string result="отмена до записи";
                    try
                    {
                        using (lane.Enter(main.icomClock,600))
                            if (valid()) sent=new RemoteOmniRig().SetTuner(start,expected,hz,valid,s=>result=s);
                    }
                    catch (Exception) { } // No retries, including a lost acknowledgement.
                    main.IcomReturn(delegate {
                        if (IsDisposed || request!=tunerRequest) return;
                        FinishTuner(sent && valid(),main.icomClock.ElapsedMilliseconds,result);
                        RefreshTuner();
                    });
                });
            }

            void FinishTuner(bool sent,long now,string result="истекло время ожидания")
            {
                ++tunerRequest;
                pendingUntil=0;
                // FB acknowledges receipt only. Wait for a later meter poll
                // before lighting either button or accepting another click.
                readAfter=now;
                errorUntil=sent ? 0 : now+3000;
                main.nextMeter=Math.Min(main.nextMeter,now+300);
                // A new local command ends the previous observation. A requested
                // match should not be reported as spontaneous tuning after OFF.
                if (sent)
                {
                    tunedAfterOff=false;
                    lastState=TunerState.Unknown;
                }
                if (sent && !requestedTune) feedback.Accepted(requestedFrom,requestedHz,now);
                else feedback.Clear();
                logNextState=true;
                if (!main.demo) main.DiagnosticEvent("IC-7300 · "+IcomTuner.Command(requestedTune,requestedFrom)+" · "+result+
                    (sent ? ". Проверяю состояние." : ". Проверьте состояние на аппарате."));
            }
        }
    }
}
