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
        long nextUsbCheck, usbCheckSince, usbCycleSince, preparedAt, jtdxLaunchAt;
        bool usbReading, usbRunning, correctingDial;
        volatile int usbEpoch, dialEpoch;
        int usbPollEpoch;
        StartupDial startupDial;
        string usbNote = "Восстановление выключено.";
        bool UsbBusy { get { return usbRunning || usb!=null && usb.Busy; } }
        bool PossibleTx { get { return RemoteConnected() && (engine.Status.TxEnabled || engine.Status.Transmitting); } }
        bool UsbIdle { get { return !engine.Armed && !startingWithHistory && !closeWhenDone && !PossibleTx &&
            !correctingDial && remotePending==null && (remote==null || !remote.Owned); } }
        bool CanReconnect { get { return usb!=null && !usbRunning && UsbIdle && usb.CanCycle(icomClock.ElapsedMilliseconds) &&
            (usb.State=="ready" || usb.State=="recovered" || usb.State=="failed" || usb.State=="manual"); } }
        string AttenuationFile { get { return Path.Combine(settings.StateDirectory,"ic7300-level.txt"); } }

        void ShowIcom()
        {
            using(var form=new IcomDialog(this,demo)) form.ShowDialog(this);
        }
        Form IcomDemoForm() { return new IcomDialog(this,true); }

        void IcomReport(string text)
        {
            usbNote=text;
            Log("IC-7300 · "+text);
        }

        void IcomWorker(Action work)
        {
            var thread=new Thread((ThreadStart)delegate { work(); });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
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
                IcomWorker(delegate {
                    try
                    {
                        Func<bool> valid=()=>generation==dialEpoch && icomClock.ElapsedMilliseconds-preparedAt<4500 && !JtdxPatcher.IsRunning();
                        RigSnapshot r;
                        lock(catLock) r=new RemoteOmniRig().Execute("read",0,0,100,valid);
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
            if (cat!=null) cat.Status(now,s);
            if (s.Transmitting || s.TxEnabled)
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
            if (!RemoteIdle() || !RemoteConnected() || remotePending!=null || UsbBusy || check==null ||
                !check.Ready(icomClock.ElapsedMilliseconds,expected) || (long)engine.Status.Frequency!=expected ||
                !RemoteBands.Allowed(engine.Status.Mode,RemoteBands.Meters,baseline)) return;
            correctingDial=true;
            correctFrom=expected;
            correctTo=baseline;
            correctMode=engine.Status.Mode;
            int token=++dialEpoch;
            int catEpoch=check.Epoch;
            long until=icomClock.ElapsedMilliseconds+6500;
            IcomWorker(delegate {
                RigSnapshot result=null;
                try
                {
                    Func<bool> valid=()=>dialEpoch==token && check==cat && check.Epoch==catEpoch &&
                        check.Native(icomClock.ElapsedMilliseconds) && icomClock.ElapsedMilliseconds<until;
                    lock(catLock)
                        if (valid() && JtdxOutputRig() && JtdxPatcher.IsRunning())
                            result=new RemoteOmniRig().Execute("startup",baseline,expected,100,valid);
                }
                catch (Exception) { }
                IcomReturn(delegate {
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
                        Func<bool> valid=()=>epoch==usbEpoch && icomClock.ElapsedMilliseconds-now<4900;
                        lock(catLock)
                        {
                            if (valid()) proof=new RemoteOmniRig().Execute("read",0,0,100,valid);
                        }
                    }
                }
                catch (Exception e) { reason=e.Message; }
                IcomReturn(delegate {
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
            ++usbEpoch; ++usbPollEpoch; ++dialEpoch;
            startupDial=null;
            usbRestoring=false;
            usb=null; usbTarget=null;
            usbNote="Восстановление выключено.";
        }

        void IcomError(string line)
        {
            if (line.IndexOf("Rig control error:",StringComparison.OrdinalIgnoreCase)<0) return;
            CatFault();
            if (usb==null) return;
            if (line.IndexOf("at TX",StringComparison.OrdinalIgnoreCase)>=0)
            {
                usb.Transmit(icomClock.ElapsedMilliseconds);
                IcomReport("Обрыв во время TX. Проверьте передачу независимо. Пауза перед сбросом USB — не менее 195 с без подтверждения RX.");
            }
            nextUsbCheck=0;
        }

        void IcomTick()
        {
            long now=icomClock.ElapsedMilliseconds;
            if (correctingDial && (!RemoteConnected() || !CatNative || UsbBusy || !RemoteIdle())) ++dialEpoch;
            if (startupDial!=null)
            {
                if (jtdxPresent && jtdxLaunchAt==0) jtdxLaunchAt=now;
                if (startupDial.Ended || now-preparedAt>120000 || jtdxLaunchAt>0 && (!jtdxPresent || now-jtdxLaunchAt>15000) ||
                    engine.Armed || PossibleTx || remotePending!=null || UsbBusy)
                {
                    Log("Пропускаю настройку IC-7300. Проверьте частоту, режим и фильтр перед передачей.");
                    startupDial=null;
                }
                else if (startupDial.Due(now) && RemoteConnected() && cat!=null &&
                    cat.Ready(now,startupDial.Expected)) RestoreStartup(startupDial);
            }
            var p=usb;
            if (p==null) { TryRestoreUsb(now); return; }
            if (usbRunning && now-usbCycleSince>20000 && p.State=="cycling")
            {
                ++usbEpoch;
                p.Fail();
                IcomReport("Windows не завершила запрос USB. Повторный сброс заблокирован.");
            }
            if (p.State=="checking" && now>=p.VerifyUntil)
            {
                p.Fail();
                IcomReport("Проверьте CAT и приём. Если JTDX закрыт, нажмите «Подготовить» и запустите его через LogHX.");
            }
            if (usbReading && now-usbCheckSince>12000 && !usbRunning && p.State!="failed")
            {
                p.Fail();
                if (remote!=null && remote.Owned) EndRemoteRun("Нет ответа OmniRig. Автомат остановлен.",true);
                else if (engine.Armed || startingWithHistory)
                {
                    ++historyStartRequest; startingWithHistory=false;
                    StopTraced("Нет ответа OmniRig. Автомат остановлен.",true);
                }
                IcomReport("OmniRig не отвечает. Проверьте TX у станции. Новые запросы к занятому интерфейсу заблокированы.");
            }
            if (usbRunning || correctingDial || remotePending!=null || usbReading || now<nextUsbCheck || p.Suppressed) return;
            nextUsbCheck=now+4000; usbCheckSince=now;
            usbReading=true;
            int token=usbPollEpoch;
            CatRecovery check=cat;
            int catEpoch=check==null ? 0 : check.Epoch;
            bool needProof=p.NeedsProof(now);
            bool mayQuery=!PossibleTx && !engine.Armed && !startingWithHistory;
            var target=usbTarget;
            IcomWorker(delegate {
                int status=0;
                RigSnapshot proof=null;
                try
                {
                    lock(catLock)
                    {
                        status=RemoteOmniRig.Probe();
                        if (status==4 && needProof && mayQuery && target.Same(IcomUsb.Find()))
                            proof=new RemoteOmniRig().Execute("read",0,0,100,()=>icomClock.ElapsedMilliseconds-now<4900);
                    }
                }
                catch (Exception) {}
                IcomReturn(delegate {
                    usbReading=false;
                    long at=icomClock.ElapsedMilliseconds;
                    if (p!=usb || usbRunning || token!=usbPollEpoch || at-now>=6000 || p.Suppressed) return;
                    if (status!=4 && check!=null && check==cat) check.Radio(catEpoch,now,null);
                    if (status<3 || status>5)
                    {
                        if (p.State=="waiting" || p.State=="blocked")
                        {
                            p.Fail();
                            IcomReport("OmniRig недоступен или порт занят. Сброс USB отменён.");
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
                        if (p.State=="waiting" || p.State=="blocked")
                        {
                            if (remote!=null && remote.Owned) EndRemoteRun("Нет ответа IC-7300. Автомат остановлен.",true);
                            else if (engine.Armed || startingWithHistory)
                            {
                                ++historyStartRequest; startingWithHistory=false;
                                StopTraced("Нет ответа IC-7300. Автомат остановлен.",true);
                            }
                            IcomReport("IC-7300 не отвечает. Перед сбросом USB проверяю состояние передачи.");
                        }
                    }
                    if (attempt && UsbIdle && p.CanCycle(at)) CycleUsb(null);
                });
            });
        }

        DateTime usbFreshAfter, usbLastStatus;
        bool CycleUsb(RemoteLink request)
        {
            if (demo || usb==null || !UsbIdle || usbRunning || !usb.CanCycle(icomClock.ElapsedMilliseconds)) return false;
            var p=usb;
            string owner=request==null ? "" : request.Controller;
            var target=usbTarget;
            int epoch=++usbEpoch;
            ++usbPollEpoch;
            ++dialEpoch;
            startupDial=null;
            usbCycleSince=icomClock.ElapsedMilliseconds;
            if (cat!=null) { cat.Reset(false); catConfirmed=false; }
            p.Begin(usbCycleSince);
            usbRunning=true;
            remoteRig=new RigSnapshot();
            SendHalt();
            IcomReport("Переподключаю USB IC-7300 ("+target.Port+"). Автомат выключен. Проверьте TX на трансивере.");
            IcomWorker(delegate {
                string failure=null;
                try
                {
                    Func<bool> valid=()=>usbEpoch==epoch && icomClock.ElapsedMilliseconds-usbCycleSince<6000 &&
                        (request==null || !request.Closed && request.Controller==owner && request.Live(request.Clock.ElapsedMilliseconds));
                    lock(catLock)
                    {
                        if (!valid()) throw new InvalidOperationException("Запрос отменён.");
                        int status=RemoteOmniRig.Probe();
                        if ((status!=3 && status!=4) || !JtdxOutputRig())
                            throw new InvalidOperationException("Проверьте TX, OmniRig и модель трансивера.");
                        if (status==4)
                        {
                            if (request==null) throw new InvalidOperationException("CAT уже отвечает. Автоматический сброс отменён.");
                            var actual=new RemoteOmniRig().Execute("read",0,0,100,valid);
                            if (!actual.Online || !actual.Receive) throw new InvalidOperationException("Приём не подтверждён.");
                        }
                        target.Cycle(valid);
                    }
                }
                catch (Exception e) { failure=e.Message; }
                IcomReturn(delegate {
                    usbRunning=false;
                    if (p!=usb || p.State!="cycling") return;
                    if (failure!=null)
                    {
                        p.Fail();
                        IcomReport("Сброс USB не подтверждён. "+failure);
                        return;
                    }
                    usbFreshAfter=DateTime.UtcNow;
                    p.Checking(icomClock.ElapsedMilliseconds);
                    nextUsbCheck=p.VerifyAfter;
                    rigNext=0;
                    IcomReport("Windows приняла запрос. Проверяю CAT и JTDX.");
                });
            });
            return true;
        }
    }
}
