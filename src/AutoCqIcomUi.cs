using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        readonly Stopwatch icomClock = Stopwatch.StartNew();
        UsbRecovery usb;
        IcomUsb usbTarget;
        UsbPermission usbPermission;
        bool usbRestoring;
        long nextUsbCheck, usbCycleSince, preparedAt, jtdxLaunchAt, usbStatusAt=-1, nextRxRequest;
        volatile OmniRigChannel channel=new OmniRigChannel();
        OmniRigChannel stalledChannel;
        bool usbReading, usbRunning, checkingPort, correctingDial;
        volatile int usbEpoch, dialEpoch;
        int usbPollEpoch;
        StartupDial startupDial;
        string usbNote = "Восстановление выключено.";
        bool UsbBusy { get { return usbRunning || usb!=null && usb.Busy; } }
        bool PossibleTx { get { return RemoteConnected() && (engine.Status.TxEnabled || engine.Status.Transmitting); } }
        bool StationIdle { get { return !engine.Armed && !startingWithHistory && !closeWhenDone && !PossibleTx &&
            remotePending==null && (remote==null || !remote.Owned); } }
        bool UsbIdle { get { return StationIdle && !correctingDial; } }
        bool CanReconnect { get { return usb!=null && !usbRunning && UsbIdle && usb.CanCycle(icomClock.ElapsedMilliseconds) &&
            (usb.State=="ready" || usb.State=="recovered" || usb.State=="failed" || usb.State=="manual"); } }
        string AttenuationFile { get { return Path.Combine(settings.StateDirectory,"ic7300-level.txt"); } }

        void ShowIcom()
        {
            using(var form=new IcomDialog(this,demo)) form.ShowDialog(this);
        }
        Form IcomDemoForm() { return new IcomDialog(this,true); }
        Form IcomWaitDemoForm() { return new IcomDialog(this,true,128); }
        Form IcomRecoveryDemoForm() { return new IcomDialog(this,true,-1); }
        Form IcomRetryDemoForm() { return new IcomDialog(this,true,-2); }

        void IcomReport(string text)
        {
            usbNote=text;
            Log("IC-7300 · "+text);
        }

        internal Thread IcomWorker(Action work)
        {
            var thread=new Thread((ThreadStart)delegate {
                // OmniRig replies need a message pump. On .NET Framework,
                // DoEvents creates a WinForms ThreadContext with a native
                // thread handle. This STA has no Application.Run to close it.
                try { work(); }
                finally { Application.ExitThread(); }
            });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return thread;
        }
        void IcomReturn(Action action)
        {
            try { BeginInvoke((Action)delegate { if (!IsDisposed && !closeWhenDone) Guard(action); }); }
            catch (InvalidOperationException) {}
        }

        int? SavedLevel()
        {
            int value;
            if (File.Exists(AttenuationFile) && Int32.TryParse(File.ReadAllText(AttenuationFile),out value) &&
                value>=-450 && value<=0) return value;
            return null;
        }
        void SaveLevel(int? level)
        {
            if (level==null) { File.Delete(AttenuationFile); return; }
            IcomUsb.Find();
            if (!JtdxOutput.Compatible(new IniFile(settings.IniPath)))
                throw new InvalidOperationException("Проверьте OmniRig Rig 1, выход USB Audio CODEC и отключите отдельную память Pwr по диапазонам в JTDX.");
            Directory.CreateDirectory(settings.StateDirectory);
            File.WriteAllText(AttenuationFile,level.Value.ToString(CultureInfo.InvariantCulture));
        }

        void PrepareIcom()
        {
            int generation=++dialEpoch;
            startupDial=null;
            startupSummary=null;
            preparedAt=icomClock.ElapsedMilliseconds;
            jtdxLaunchAt=0;
            try
            {
                var ini=new IniFile(settings.IniPath);
                if (ini.Get("Configuration","Rig","")!="OmniRig Rig 1") return;
                IcomUsb.Find();
                if (!IcomUsb.Admin())
                    Log("Для восстановления USB запустите AutoCQ и программы станции с правами администратора. Для обычной работы это не требуется.");
                int? level=SavedLevel();
                if (level!=null)
                {
                    if (JtdxOutput.Apply(ini,level.Value) && !JtdxPatcher.IsRunning())
                    {
                        ini.Save(settings.IniPath);
                        Log("Уровень Pwr для запуска JTDX: "+(level.Value/10m).ToString("0.0")+" дБ. Проверьте его перед передачей.");
                    }
                    else Log("Уровень Pwr не применён. Проверьте выход USB Audio CODEC и память диапазонов JTDX.");
                }
                try { RemoteOmniRig.VerifyAccess(); }
                catch (InvalidOperationException ex)
                {
                    Log("Не смогу проверить режим, фильтр и частоту IC-7300. "+ex.Message);
                    return;
                }
                var lane=channel;
                IcomWorker(delegate {
                    try
                    {
                        Func<bool> valid=()=>!lane.Retired && generation==dialEpoch && icomClock.ElapsedMilliseconds-preparedAt<4500 && !JtdxPatcher.IsRunning();
                        RigSnapshot r;
                        using(lane.Enter(icomClock)) r=new RemoteOmniRig().Execute("read",0,0,100,valid);
                        var plan=StartupDial.Capture(r);
                        bool captured=valid();
                        IcomReturn(delegate {
                            if (generation!=dialEpoch) return;
                            if (!captured || jtdxPresent || plan==null)
                            {
                                Log("IC-7300. Проверка при запуске пропущена. Нужен приём в USB или USB-D без Split на частоте FT8 или FT4. Допускается сдвиг +55 Гц.");
                                return;
                            }
                            startupDial=plan;
                            Log("IC-7300. Запомнил "+r.Hertz+" Гц. "+
                                (r.Hertz==plan.Baseline ? "" : "Обнаружен сдвиг +55 Гц от "+plan.Baseline+" Гц. ")+
                                "При запуске JTDX проверю частоту, USB-D, FIL1 и полосу 3,2 кГц.");
                        });
                    }
                    catch (Exception) { IcomReturn(delegate {
                        if (generation==dialEpoch) Log("Исходная частота не подтверждена. Сверьте частоту при запуске JTDX.");
                    }); }
                });
            }
            catch (Exception)
            {
                if (File.Exists(AttenuationFile)) Log("Не удалось проверить IC-7300. Сохранённый уровень Pwr не применён.");
            }
        }

        void IcomStatus(RadioStatus s)
        {
            usbLastStatus=DateTime.UtcNow;
            long now=icomClock.ElapsedMilliseconds;
            usbStatusAt=now;
            if (cat!=null) cat.Status(now,s);
            if (s.Transmitting || s.TxEnabled || s.Watchdog)
            {
                if (usb!=null) usb.Transmit(now);
                ++usbEpoch;
            }
            bool rx=!s.Transmitting && !s.TxEnabled && !s.Watchdog && !engine.Armed;
            if (startupDial!=null)
                startupDial.Observe(now,(int)s.Frequency,s.Mode,rx);
            // JTDX can report our own return to the dial before the last CAT read.
            if (correctingDial && (!rx || s.Mode!=correctMode ||
                ((long)s.Frequency!=correctFrom && (long)s.Frequency!=correctTo))) ++dialEpoch;
        }

        int correctFrom, correctTo;
        string correctMode, startupSummary;
        bool StartupBusy { get { return startupDial!=null || correctingDial; } }
        void RestoreStartup(StartupDial previous)
        {
            startupDial=null;
            int baseline=previous.Baseline;
            int expected=previous.Expected;
            var check=cat;
            if (!RemoteIdle() || !RemoteConnected() || remotePending!=null || UsbBusy && !RepairDial || check==null ||
                !check.Ready(icomClock.ElapsedMilliseconds,expected) || (long)engine.Status.Frequency!=expected ||
                !RemoteBands.Allowed(engine.Status.Mode,RemoteBands.Meters,baseline)) return;
            correctingDial=true;
            correctFrom=expected;
            correctTo=baseline;
            correctMode=engine.Status.Mode;
            int token=++dialEpoch;
            int catEpoch=check.Epoch;
            long until=icomClock.ElapsedMilliseconds+6500;
            var lane=channel;
            IcomWorker(delegate {
                RigSnapshot result=null;
                try
                {
                    Func<bool> valid=()=>!lane.Retired && dialEpoch==token && check==cat && check.Epoch==catEpoch &&
                        check.Native(icomClock.ElapsedMilliseconds) && icomClock.ElapsedMilliseconds<until;
                    using(lane.Enter(icomClock))
                        if (valid() && JtdxOutputRig() && JtdxPatcher.IsRunning())
                            result=new RemoteOmniRig().Execute("startup",baseline,expected,100,valid,DiagnosticEvent);
                }
                catch (Exception) { }
                IcomReturn(delegate {
                    if (lane.Retired) return;
                    correctingDial=false;
                    if (token!=dialEpoch || check!=cat || check.Epoch!=catEpoch)
                    {
                        Log("Проверка IC-7300 прервана. Состояние станции изменилось.");
                        return;
                    }
                    bool ok=result!=null && result.Result=="ok";
                    check.Radio(catEpoch,icomClock.ElapsedMilliseconds,ok ? result : null);
                    catReadAfter=0;
                    if (ok)
                    {
                        startupSummary=StartupDial.Summary(expected,baseline);
                        Log("IC-7300. "+startupSummary);
                    }
                    else
                    {
                        string why=result==null ? "Нет подтверждения от OmniRig." :
                            result.Result=="mode" ? "Не подтверждены USB-D и FIL1." :
                            result.Result=="width" ? "Не подтверждена полоса 3,2 кГц." :
                            result.Result=="frequency" ? "Не подтверждён возврат частоты." :
                            "Показания трансивера изменились.";
                        Log("IC-7300. "+why+" Перед передачей проверьте USB-D, FIL1, 3,2 кГц и "+baseline+" Гц.");
                    }
                });
            });
        }

        void LoadUsbPermission()
        {
            usbPermission=new UsbPermission(settings.StateDirectory);
            try { usbPermission.Load(); }
            catch (Exception)
            {
                IcomReport("Не удалось прочитать разрешение USB. Восстановление выключено. Разрешите его заново.");
                return;
            }
            if (usbPermission.Saved)
                IcomReport(IcomUsb.Admin() ? "Разрешение USB сохранено. Жду запуска JTDX и подтверждения приёма." :
                    "Разрешение USB сохранено. Для восстановления запустите AutoCQ и LogHX от имени администратора.");
        }

        bool UsbSetupIdle()
        {
            return !demo && nativeStatusSeen && RemoteConnected() && RemoteIdle() && UsbIdle &&
                !usbRunning && (DateTime.UtcNow-usbLastStatus).TotalSeconds<35;
        }

        IcomUsb CheckUsbSetup()
        {
            if (!JtdxOutputRig())
                throw new InvalidOperationException("Запустите JTDX с OmniRig Rig 1. Остановите автомат и убедитесь, что трансивер на приёме.");
            if (!IcomUsb.Admin()) throw new InvalidOperationException("Для сброса USB нужны права администратора Windows. Запустите AutoCQ, LogHX и JTDX с одинаковыми правами администратора.");
            RemoteOmniRig.VerifyAccess();
            return IcomUsb.Find();
        }

        void EnableUsb()
        {
            if (!UsbSetupIdle())
                throw new InvalidOperationException("Запустите JTDX с OmniRig Rig 1. Остановите автомат и убедитесь, что трансивер на приёме.");
            var target=CheckUsbSetup();
            usbPermission.Save(target.PermissionKey);
            usbTarget=target;
            usb=new UsbRecovery();
            if (cat==null) cat=new CatRecovery();
            nextUsbCheck=0;
            IcomReport("Восстановление USB включено. Разрешение сохранено для "+target.Port+".");
        }

        void TryRestoreUsb(long now)
        {
            if (!usbPermission.Saved || usbRestoring || now<nextUsbCheck || !UsbSetupIdle()) return;
            nextUsbCheck=now+4000;
            if (!IcomUsb.Admin()) return;
            int epoch=usbEpoch;
            usbRestoring=true;
            var lane=channel;
            IcomWorker(delegate {
                IcomUsb target=null;
                RigSnapshot proof=null;
                string reason=null;
                try
                {
                    target=CheckUsbSetup();
                    if (!usbPermission.Matches(target.PermissionKey))
                        reason="Другой трансивер или USB-порт. Чтобы сменить устройство, выключите восстановление и разрешите его заново.";
                    else
                    {
                        Func<bool> valid=()=>!lane.Retired && epoch==usbEpoch && icomClock.ElapsedMilliseconds-now<4900;
                        using(lane.Enter(icomClock))
                        {
                            if (valid()) proof=new RemoteOmniRig().Execute("read",0,0,100,valid);
                        }
                    }
                }
                catch (Exception e) { reason=e.Message; }
                IcomReturn(delegate {
                    if (lane.Retired) return;
                    usbRestoring=false;
                    long at=icomClock.ElapsedMilliseconds;
                    if (epoch!=usbEpoch || usb!=null || !usbPermission.Saved || !RemoteConnected()) return;
                    if (reason==null && !CatNative) reason="Разрешение USB сохранено. Жду восстановления CAT в JTDX.";
                    if (reason==null && at-now<6000)
                        usb=usbPermission.Resume(target.PermissionKey,proof,(long)engine.Status.Frequency,UsbSetupIdle(),at);
                    if (usb==null)
                    {
                        string note=reason ?? "Разрешение USB сохранено. Жду подтверждения приёма и совпадения частоты в JTDX.";
                        if (usbNote!=note) IcomReport(note);
                        return;
                    }
                    usbTarget=target;
                    if (cat==null) cat=new CatRecovery();
                    nextUsbCheck=at+4000;
                    IcomReport("Восстановление USB включено по сохранённому разрешению. Порт "+target.Port+".");
                });
            });
        }
        bool JtdxOutputRig()
        { return new IniFile(settings.IniPath).Get("Configuration","Rig","")=="OmniRig Rig 1"; }
        void DisableUsb()
        {
            StopUsbSession();
            try { usbPermission.Forget(); }
            catch (Exception)
            {
                usbNote="Восстановление выключено только до перезапуска. Не удалось удалить разрешение USB.";
                throw new InvalidOperationException(usbNote);
            }
            IcomReport("Восстановление USB выключено. Разрешение удалено.");
        }
        void StopUsbSession()
        {
            repair=null;
            repairBlocked=false;
            ++usbEpoch; ++usbPollEpoch; ++dialEpoch;
            startupDial=null;
            stalledChannel=null;
            usbRestoring=false;
            usb=null; usbTarget=null;
            usbNote="Восстановление выключено.";
        }

        void IcomError(string line)
        {
            if (line.IndexOf("Rig control error:",StringComparison.OrdinalIgnoreCase)<0) return;
            bool atTx=line.IndexOf("at TX",StringComparison.OrdinalIgnoreCase)>=0;
            if (atTx && cat!=null) LatchLinkLoss(icomClock.ElapsedMilliseconds,true,CatLoss);
            CatFault();
            if (usb==null) return;
            if (atTx)
            {
                ++usbEpoch;
                usb.Transmit(icomClock.ElapsedMilliseconds);
                IcomReport("Обрыв во время TX. Проверьте передачу независимо. Пауза перед сбросом USB — не менее 195 с без подтверждения RX.");
            }
            nextUsbCheck=0;
        }

        bool stoppingForFault;
        void StopForRadioFault(string reason)
        {
            stoppingForFault=true;
            try
            {
                if (remote!=null && (remote.Owned || remotePending!=null)) EndRemoteRun(reason,true);
                else
                {
                    ++historyStartRequest;
                    startingWithHistory=false;
                    StopTraced(reason,true);
                }
            }
            finally { stoppingForFault=false; }
        }

        OmniRigChannel RetireRigChannel()
        {
            var old=channel;
            old.Retire();
            channel=new OmniRigChannel();
            ++usbPollEpoch; ++dialEpoch; ++usbEpoch;
            usbReading=catReading=rigReading=correctingDial=usbRestoring=false;
            startupDial=null;
            startupSummary=null;
            remoteRig=new RigSnapshot();
            if (cat!=null) cat.Invalidate();
            catConfirmed=false;
            return old;
        }

        void OmniRigTimeout(UsbRecovery p,long now)
        {
            var old=RetireRigChannel();
            StopForRadioFault("OmniRig не отвечает 12 секунд. Автомат остановлен.");
            if (!p.WaitForStalledRig(now))
            {
                if ((!p.AwaitingLink && p.State!="recovered") || !jtdxPresent || usbPermission==null || !usbPermission.Saved)
                {
                    EndRepair("OmniRig не отвечает. Повторный сброс запрещён. Проверьте TX и связь с IC-7300.");
                    return;
                }
                p.WaitForLink(true);
                stalledChannel=old;
                RepairNote("OmniRig снова не отвечает. Жду завершения запроса без повторного сброса USB.");
                return;
            }
            stalledChannel=old;
            nextRxRequest=now;
            IcomReport("Завис OmniRig. Жду нового статуса приёма JTDX. После TX выдержу паузу не менее 195 с.");
        }

        void CancelUsbWait()
        {
            if (repair!=null) { EndRepair("Оператор отменил восстановление связи."); return; }
            if (usbRunning && usb!=null && usb.State=="cycling")
            { EndRepair("Запрос Windows уже отправлен. Дальнейшее восстановление отменено."); return; }
            ++usbEpoch;
            if (usb==null || !usb.AwaitingLink) return;
            ++usbPollEpoch;
            usb.Cancel();
            stalledChannel=null;
            IcomReport("Оператор отменил автоматическое переподключение USB.");
        }

        bool RecoveryRx()
        {
            return UsbIdle && RemoteConnected() && nativeStatusSeen && !engine.Status.Watchdog &&
                engine.Status.Frequency>0 && cat!=null && !cat.Sleeping;
        }

        bool AtStation()
        {
            return !demo && !SystemInformation.TerminalServerSession && remote==null && !localStandby &&
                !powerBusy && !repairBlocked && !meterConfirmed && meterHistory.Locked &&
                usbPermission!=null && usbPermission.Saved && usbTarget!=null && RecoveryRx();
        }

        bool OfferLocalRecovery()
        {
            return usb!=null && usb.CanConfirm(icomClock.ElapsedMilliseconds) && !usbRunning &&
                lastLinkStatus!=5 && AtStation();
        }

        string RecoveryProgress()
        {
            long now=icomClock.ElapsedMilliseconds;
            if (repair!=null) return repair.Countdown(now);
            if (usb==null || !usb.Busy) return "";
            if (checkingPort) return "Проверяю порт OmniRig…";
            if (usbRunning) return "Жду Windows · до "+StationRepair.Seconds(now,usbCycleSince+20000)+" с";
            if (usb.LocalPending(now)) return "Проверяю связь · подтверждение ещё "+
                StationRepair.Seconds(now,usb.ConfirmationDeadline)+" с";
            int pause=usb.QuietSeconds(now);
            if (pause>0) return "Пауза после TX · ещё "+pause+" с";
            if (usb.Stalled) return "Жду ответа OmniRig";
            return now>=nextUsbCheck ? "Проверяю связь…" :
                "Следующая проверка через "+StationRepair.Seconds(now,nextUsbCheck)+" с";
        }

        string RecoveryDetail()
        {
            if (repair!=null || usbRunning || usb==null || !usb.AwaitingLink) return usbNote;
            if (usb.Stalled) return "OmniRig не отвечает. Жду нового статуса JTDX.";
            return UsbRecovery.RetryReason(lastLinkStatus);
        }

        void ConfirmLocalRecovery(Form owner)
        {
            var current=usb;
            int epoch=usbEpoch;
            long opened=icomClock.ElapsedMilliseconds;
            if (!OfferLocalRecovery()) return;
            if (MessageBox.Show(owner,
                "Посмотрите на сам IC-7300. Подтверждайте только у трансивера, если индикатор TX/RX горит зелёным и усилитель отключён.\r\n\r\n"+
                "Показания JTDX могут запаздывать. Если вы работаете удалённо или не уверены, нажмите «Нет».\r\n\r\n"+
                "Вы лично проверили приём и хотите начать восстановление без оставшейся паузы? Автомат останется выключенным.",
                "IC-7300 · Подтверждение приёма у трансивера",MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            long now=icomClock.ElapsedMilliseconds;
            // Modal dialogs pump messages. STOP, TX or a different incident may
            // have arrived while the operator looked at the front panel.
            if (current!=usb || epoch!=usbEpoch || now-opened>=UsbRecovery.ConfirmationMs ||
                !OfferLocalRecovery() || !current.ConfirmAtRadio(now))
                throw new InvalidOperationException("Состояние изменилось или время подтверждения истекло. Снова проверьте TX на аппарате.");
            nextRxRequest=nextUsbCheck=now;
            RequestRecoveryStatus(now);
            Log("IC-7300 · Оператор подтвердил зелёный TX/RX на аппарате. Запрашиваю свежий статус JTDX. Защита остаётся включённой.");
            RefreshMeters();
        }

        void WaitForOmniRig(UsbRecovery p,long now)
        {
            if (!jtdxPresent || !usbPermission.Saved)
            {
                stalledChannel=null;
                EndRepair("Нет свежего подтверждения приёма JTDX или разрешения USB. Порт не сброшен.");
                return;
            }
            if (p.Expired(now))
            {
                p.WaitForLink(true);
                stalledChannel=null;
                nextUsbCheck=now;
                IcomReport("Нет свежего статуса приёма JTDX. Сброс USB отменён. Продолжаю проверку связи.");
                return;
            }
            if (!stalledChannel.Active)
            {
                stalledChannel=null;
                p.ProbeReturned();
                nextUsbCheck=0;
                IcomReport("Зависший запрос завершился. Проверяю связь заново без сброса USB.");
                return;
            }
            if (p.FreshRx(now,usbStatusAt,RecoveryRx()))
            {
                CycleUsb(null,stalledChannel);
                return;
            }
            usbNote=OmniRigWaitNote(p.QuietSeconds(now));
            RequestRecoveryStatus(now);
        }

        static string OmniRigWaitNote(int seconds)
        {
            return (seconds>0 ? "OmniRig не отвечает. После TX осталось подождать "+seconds+" с. Проверьте TX!" :
                "OmniRig не отвечает. Жду подтверждения приёма от JTDX.")+
                "\r\nДля отмены нажмите «СТОП» в главном окне.";
        }

        bool CheckOmniRigTimeout(UsbRecovery p,long now)
        {
            if (usbRunning && !checkingPort || p.Suppressed || !channel.TimedOut(now)) return false;
            if (p.State=="failed" && !checkingPort) return true;
            if (checkingPort)
            {
                // The final CAT check froze before any request to Windows.
                // A manual command must not turn into a delayed automatic one.
                if (p.State!="waiting") p.Cancel();
                usbRunning=checkingPort=false;
            }
            OmniRigTimeout(p,now);
            return true;
        }

        int lastLinkStatus=-1;

        void RequestRecoveryStatus(long now)
        {
            if (now<nextRxRequest || !RemoteConnected()) return;
            replayWanted=true;
            nextRxRequest=now+(usb!=null && usb.LocalPending(now) ? 1000 : UsbRecovery.RetryMs);
        }

        void RetryLink(UsbRecovery p,long now,int status)
        {
            if (!p.AwaitingLink || p.Stalled) return;
            nextUsbCheck=now+(p.LocalPending(now) ? 1000 : UsbRecovery.RetryMs);
            if (status!=lastLinkStatus)
                IcomReport(UsbRecovery.RetryReason(status)+" Продолжаю проверку связи.");
            lastLinkStatus=status;
            usbNote=UsbRecovery.RetryNote(status,p.QuietSeconds(now));
            RequestRecoveryStatus(now);
        }

        void CheckReturningRig(UsbRecovery p,long now,int status,bool hardwareRx)
        {
            if (!p.AwaitingLink || p.Stalled) return;
            if (!jtdxPresent || usbPermission==null || !usbPermission.Saved)
            {
                EndRepair("Проверьте запуск JTDX и разрешение на восстановление USB.");
                return;
            }
            var action=p.Returning(now,status,hardwareRx,RecoveryRx(),usbStatusAt);
            if (action==LinkAction.Verify)
            {
                p.Begin(now);
                if (cat!=null) cat.Reset(false);
                catConfirmed=false;
                BeginRepair(p,now);
                return;
            }
            if (action==LinkAction.Cycle && CycleUsb(null)) return;
            RetryLink(p,now,status);
        }

        void IcomTick()
        {
            if (usb!=null && usb.LocalPending(icomClock.ElapsedMilliseconds) && !AtStation())
                usb.RevokeConfirmation();
            if (localStandby || powerBusy) return;
            long now=icomClock.ElapsedMilliseconds;
            if (correctingDial && (!RemoteConnected() || !CatNative || UsbBusy && !RepairDial || !RemoteIdle())) ++dialEpoch;
            if (startupDial!=null)
            {
                if (jtdxPresent && jtdxLaunchAt==0) jtdxLaunchAt=now;
                if (startupDial.Ended || now-preparedAt>120000 || jtdxLaunchAt>0 && (!jtdxPresent || now-jtdxLaunchAt>15000) ||
                    engine.Armed || PossibleTx || remotePending!=null || UsbBusy && !RepairDial)
                {
                    Log("Пропускаю настройку IC-7300. Проверьте частоту, режим и фильтр перед передачей.");
                    startupDial=null;
                }
                else if (startupDial.Due(now) && (repair==null || !repair.InFlight) && RemoteConnected() && cat!=null &&
                    cat.Ready(now,startupDial.Expected)) RestoreStartup(startupDial);
            }
            var p=usb;
            if (p==null) { TryRestoreUsb(now); return; }
            if (repair!=null) { CheckRepair(p,now); return; }
            if (repairBlocked) return;
            if (usbRunning && now-usbCycleSince>20000 && p.State=="cycling")
            {
                EndRepair("Windows не завершила запрос USB. Повторный сброс заблокирован.");
                return;
            }
            if (p.Stalled)
            {
                WaitForOmniRig(p,now);
                return;
            }
            if (p.AwaitingLink)
            {
                if (!jtdxPresent || !usbPermission.Saved)
                { EndRepair("JTDX закрыт или разрешение USB отозвано."); return; }
                if (stalledChannel!=null && stalledChannel.Active) return;
                if (lastLinkStatus>=0 && !checkingPort)
                    usbNote=UsbRecovery.RetryNote(lastLinkStatus,p.QuietSeconds(now));
            }
            else lastLinkStatus=-1;
            stalledChannel=null;
            if (CheckOmniRigTimeout(p,now)) return;
            if (usbRunning || correctingDial || remotePending!=null || usbReading || now<nextUsbCheck || p.Suppressed) return;
            nextUsbCheck=now+UsbRecovery.RetryMs;
            usbReading=true;
            int token=usbPollEpoch;
            CatRecovery check=cat;
            int catEpoch=check==null ? 0 : check.Epoch;
            bool needProof=p.NeedsProof(now);
            bool mayQuery=!PossibleTx && !engine.Armed && !startingWithHistory;
            var target=usbTarget;
            var lane=channel;
            IcomWorker(delegate {
                int status=0;
                bool changed=false;
                RigSnapshot proof=null;
                try
                {
                    changed=StationRepair.Changed(target.Arrival,RadioAudio.Arrival(target.CodecId)) ||
                        StationRepair.Changed(target.BridgeArrival,RadioAudio.Arrival(target.BridgeId));
                    using(lane.Enter(icomClock))
                    {
                        status=RemoteOmniRig.Probe();
                        if (status==4 && (needProof || changed) && mayQuery && target.Same(IcomUsb.Find()))
                            proof=new RemoteOmniRig().ConfirmReceive(()=>!lane.Retired && token==usbPollEpoch && icomClock.ElapsedMilliseconds-now<4900);
                    }
                }
                catch (Exception) {}
                IcomReturn(delegate {
                    if (lane.Retired) return;
                    usbReading=false;
                    long at=icomClock.ElapsedMilliseconds;
                    if (p!=usb || usbRunning || token!=usbPollEpoch || p.Suppressed) return;
                    if (at-now>=6000) { status=0; proof=null; }
                    // Windows can return the device between polls while JTDX
                    // still refers to the previous capture session.
                    if (changed && !p.Fault && RemoteConnected() && nativeStatusSeen)
                    {
                        LatchLinkLoss(at,false,UsbLoss);
                        if (engine.Armed || startingWithHistory || PossibleTx || remote!=null && remote.Owned)
                            StopForRadioFault("Обрыв USB IC-7300. Автомат остановлен. Проверьте TX.");
                        p.WaitForLink(false);
                    }
                    if (status!=4 && check!=null && check==cat) check.Radio(catEpoch,now,null);
                    if (p.AwaitingLink)
                    {
                        CheckReturningRig(p,at,status,proof!=null && proof.Online && proof.Receive &&
                            proof.Hertz>0 && check!=null && check==cat && check.Epoch==catEpoch && at-now<4900);
                        return;
                    }
                    if (status<3 || status>5)
                    {
                        if (!p.Fault && meterHistory.Locked && !meterConfirmed && UsbIdle && nativeStatusSeen)
                        {
                            p.WaitForLink(false);
                            RetryLink(p,at,status);
                        }
                        return;
                    }
                    bool tx=PossibleTx || status==5;
                    if (proof!=null && check!=null && check==cat) check.Radio(catEpoch,now,proof);
                    bool verified=check!=null && check==cat && check.Epoch==catEpoch &&
                        proof!=null && proof.Receive && proof.Online && RemoteConnected() &&
                        check.Ready(at,(long)engine.Status.Frequency) && !tx && usbLastStatus>usbFreshAfter;
                    string before=p.State;
                    bool attempt=p.Sample(at,status>=4,verified,UsbIdle,tx);
                    if (before!=p.State)
                    {
                        if (p.State=="recovered")
                        {
                            if (proof!=null) remoteRig=proof;
                            IcomReport("USB и CAT в JTDX работают. Автомат выключен.");
                        }
                        if (p.AwaitingLink)
                        {
                            if (engine.Armed || startingWithHistory || PossibleTx || remote!=null && remote.Owned)
                                StopForRadioFault("Нет ответа IC-7300. Автомат остановлен.");
                            IcomReport("IC-7300 не отвечает. Проверьте TX на трансивере! Перед сбросом USB жду приёма.");
                        }
                    }
                    if (attempt && UsbIdle && p.CanCycle(at) && usbStatusAt>=0 && at-usbStatusAt<5000) CycleUsb(null);
                    else if (p.AwaitingLink) RequestRecoveryStatus(at);
                });
            });
        }

        DateTime usbFreshAfter, usbLastStatus;
        bool CycleUsb(RemoteLink request,OmniRigChannel stalled=null)
        {
            if (demo || usb==null || !RecoveryRx() || usbRunning) return false;
            var p=usb;
            long started=icomClock.ElapsedMilliseconds, rxUntil=usbStatusAt+5000;
            bool local=!p.CanCycle(started);
            if (local && (request!=null || !AtStation() || !p.CanRecover(started,usbStatusAt))) return false;
            if (local) rxUntil=Math.Min(rxUntil,p.ConfirmationDeadline);
            if (stalled!=null && (request!=null || stalled!=stalledChannel ||
                !p.FreshRx(icomClock.ElapsedMilliseconds,usbStatusAt,RecoveryRx()))) return false;
            var lane=channel;
            string owner=request==null ? "" : request.Controller;
            if (request==null && (usbStatusAt<0 || usbStatusAt>started || started>=rxUntil)) return false;
            int epoch=++usbEpoch;
            ++usbPollEpoch;
            ++dialEpoch;
            startupDial=null;
            if (cat!=null) { cat.Reset(false); catConfirmed=false; }
            usbRunning=true;
            remoteRig=new RigSnapshot();
            SendHalt();
            Func<bool> valid=()=>!lane.Retired && usbEpoch==epoch && icomClock.ElapsedMilliseconds-started<6000 &&
                (!local || remote==null && !SystemInformation.TerminalServerSession) &&
                (request!=null || icomClock.ElapsedMilliseconds<rxUntil) &&
                (request==null || !request.Closed && request.Controller==owner && request.Live(request.Clock.ElapsedMilliseconds));
            if (stalled!=null)
            {
                IssueUsbCycle(p,stalled,valid,local);
                return true;
            }

            // Do the ordinary last CAT check before committing the one USB attempt.
            // If COM hangs here, the same watchdog can still retire the channel.
            checkingPort=true;
            IcomWorker(delegate {
                string failure=null;
                bool online=false,profileOk=false;
                int status=0;
                try
                {
                    profileOk=JtdxOutputRig();
                    if (!profileOk) throw new InvalidOperationException("Проверьте профиль OmniRig.");
                    using(lane.Enter(icomClock))
                    {
                        if (!valid()) throw new InvalidOperationException("Запрос отменён.");
                        status=RemoteOmniRig.Probe();
                        if (status!=3 && status!=4)
                            throw new InvalidOperationException("Проверьте TX, OmniRig и модель трансивера.");
                        if (status==4)
                        {
                            var actual=new RemoteOmniRig().ConfirmReceive(valid);
                            if (!actual.Online || !actual.Receive) throw new InvalidOperationException("Приём не подтверждён.");
                            online=true;
                        }
                    }
                }
                catch (Exception e) { failure=e.Message; }
                IcomReturn(delegate {
                    if (lane.Retired) return;
                    checkingPort=false;
                    // A late or inconclusive final probe has not cycled the port.
                    // Keep the original incident and ask for fresh evidence again.
                    bool permitted=local ? AtStation() && p.CanRecover(icomClock.ElapsedMilliseconds,usbStatusAt)
                        : p.CanCycle(icomClock.ElapsedMilliseconds);
                    if (request==null && p==usb && epoch==usbEpoch && p.AwaitingLink && UsbIdle &&
                        profileOk && (failure!=null || !valid() || !permitted))
                    {
                        usbRunning=false;
                        if (status==5) p.Transmit(icomClock.ElapsedMilliseconds);
                        p.WaitForLink(false);
                        RetryLink(p,icomClock.ElapsedMilliseconds,status);
                        return;
                    }
                    if (p!=usb || !valid() || !UsbIdle || !permitted || failure!=null)
                    {
                        usbRunning=false;
                        if (p==usb)
                        {
                            EndRepair("Сброс USB отменён. "+(failure ?? "Состояние станции изменилось."));
                        }
                        return;
                    }
                    if (online && request==null)
                    {
                        usbRunning=false;
                        long now=icomClock.ElapsedMilliseconds;
                        p.Begin(now);
                        BeginRepair(p,now);
                    }
                    else IssueUsbCycle(p,null,valid,local);
                });
            });
            return true;
        }

        // This worker must never take the OmniRig lock or make a COM call.
        void IssueUsbCycle(UsbRecovery p,OmniRigChannel stalled,Func<bool> valid,bool local)
        {
            var target=usbTarget;
            string directory=settings.StateDirectory;
            usbCycleSince=icomClock.ElapsedMilliseconds;
            p.Begin(usbCycleSince,local);
            IcomReport((stalled==null ? "" : "OmniRig завис. ")+
                "Переподключаю USB IC-7300 ("+target.Port+"). Автомат выключен. Проверьте TX на трансивере.");
            IcomWorker(delegate {
                string failure=null;
                try
                {
                    var permission=new UsbPermission(directory);
                    permission.Load();
                    if (!permission.Matches(target.PermissionKey) || !JtdxOutputRig() || stalled!=null && !JtdxPatcher.IsRunning())
                        throw new InvalidOperationException("Проверьте разрешение USB, JTDX и профиль OmniRig.");
                    if (stalled==null) target.Cycle(valid);
                    else
                    {
                        RemoteOmniRig.VerifyAccess(); // Only checks the process and its Windows privileges.
                        stalled.CycleWithoutCom(valid,target.Cycle);
                    }
                }
                catch (Exception e) { failure=e.Message; }
                IcomReturn(delegate {
                    usbRunning=false;
                    if (p!=usb || p.State!="cycling") return;
                    if (failure!=null)
                    {
                        if (stalled!=null && !stalled.Active && valid())
                        {
                            IcomReport("Запрос OmniRig завершился во время переподключения. Проверяю связь без повторного сброса.");
                            BeginRepair(p,icomClock.ElapsedMilliseconds);
                            return;
                        }
                        EndRepair("Сброс USB не подтверждён. "+failure);
                        return;
                    }
                    IcomReport("Windows приняла запрос на переподключение USB.");
                    BeginRepair(p,icomClock.ElapsedMilliseconds);
                });
            });
        }
    }
}
