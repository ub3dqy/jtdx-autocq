using System;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        StationRepair repair;
        bool repairBlocked;
        bool VerifyingRx { get { return repair!=null && repair.VerifyOnly; } }
        const int CheckWindow=110000;
        bool RepairDial { get { return repair!=null && repair.Restarted && usb!=null && usb.State=="checking"; } }
        bool RepairClosing { get { return repair!=null && repair.Closing; } }

        void RepairNote(string text)
        {
            if (usbNote!=text) IcomReport(text);
        }

        void EndRepair(string reason)
        {
            ++usbEpoch; ++usbPollEpoch;
            if (usb!=null) usb.Fail();
            repair=null;
            repairBlocked=true;
            startupDial=null;
            ++dialEpoch;
            if (cat!=null) cat.Cancel();
            RepairNote(reason+" Автомат выключен.");
        }

        void BeginRepair(UsbRecovery p,long now)
        {
            p.Checking(now);
            usbFreshAfter=DateTime.UtcNow;
            replayWanted=true;
            rigNext=0;
            nextUsbCheck=p.VerifyAfter;
            int pid=0;
            try { pid=StationClients.JtdxPid(jtdxPath); }
            catch (Exception) { }
            if (pid<=0 || settings.Record==null)
            {
                EndRepair("Не удалось определить подготовленный JTDX. Проверьте запуск через журнал.");
                return;
            }
            repair=new StationRepair(now,pid);
            repairBlocked=false;
            p.VerifyUntil=now+CheckWindow;
            RepairNote(repair.Stage);
        }

        void DeferRead(StationRepair task,UsbRecovery p,long now)
        {
            task.InFlight=false;
            task.Next=now+UsbRecovery.RetryMs;
            task.Decide(now,0,false,false,AudioLink.Unknown,false,false,true);
            if (!task.VerifyOnly) p.VerifyUntil=now+CheckWindow;
            p.Sample(now,false,false,false,false);
            if (cat!=null) cat.Invalidate();
            RequestRecoveryStatus(now);
            RepairNote(task.Stage);
        }

        sealed class RepairProbe
        {
            internal IcomUsb Target;
            internal RigSnapshot Radio;
            internal AudioLink Sound;
            internal int Status,Pid;
            internal bool Standard,ErrorClosed,DesktopIdle,BindDeferred;
            internal string Failure;
        }

        // All device and application operations are off the UI thread. A stopped
        // or superseded worker cannot close, reopen, or certify another session.
        void CheckRepair(UsbRecovery p,long now)
        {
            var task=repair;
            if (task==null) return;
            if (p.State!="checking" || !usbPermission.Saved || !StationIdle ||
                engine.Status!=null && (engine.Status.Watchdog || engine.Status.TxEnabled || engine.Status.Transmitting))
            { EndRepair("Состояние станции изменилось. Проверьте TX на трансивере."); return; }
            if (task.VerifyOnly && now>=p.VerifyUntil)
            { EndRepair("Не удалось повторно подтвердить приём, CAT и звук. Проверьте TX и подключение JTDX."); return; }
            // Never replay a close, launch or settings change. A hung read can
            // be isolated once. Do not accumulate blocked COM threads.
            if (channel.TimedOut(now) && !task.Closing && !correctingDial &&
                (!task.InFlight || task.ActiveStep==RepairStep.Observe))
            {
                if (task.RetiredProbe!=null && task.RetiredProbe.Active)
                {
                    RepairNote("OmniRig не отвечает. Жду завершения запроса, чтобы повторить проверку.");
                    return;
                }
                task.RetiredProbe=RetireRigChannel();
                DeferRead(task,p,now);
                return;
            }
            if (now>=p.VerifyUntil || task.InFlight && now-task.WorkerAt>12500 || channel.TimedOut(now))
            { EndRepair("Время ожидания истекло. "+task.Stage+" Проверьте OmniRig и JTDX."); return; }
            if (task.InFlight || correctingDial || channel.Active || catReading) return;
            if (now<task.Next && !(task.WaitingForDesktop && StationClients.DesktopIdle())) return;
            RepairStep step=RepairStep.Observe;
            if (task.Closing)
            {
                step=task.AfterClose(now,!jtdxPresent,true);
                if (step==RepairStep.Stop) { EndRepair(task.Stage); return; }
                if (step!=RepairStep.Launch) return;
                RepairNote(task.Stage);
            }
            else if (!jtdxPresent)
            { EndRepair("JTDX закрыт. Нажмите «Подготовить» и запустите его через журнал."); return; }
            RunRepairStep(task,p,step,now);
        }

        void RunRepairStep(StationRepair task,UsbRecovery p,RepairStep step,long now)
        {
            if (task.VerifyOnly && step!=RepairStep.Observe)
            { EndRepair("Разрешена только проверка приёма."); return; }
            int epoch=usbEpoch;
            var target=usbTarget;
            var lane=channel;
            var check=cat;
            int catEpoch=check==null ? -1 : check.Epoch;
            var directory=settings.StateDirectory;
            string path=jtdxPath, profile=settings.IniPath;
            var result=new RepairProbe();
            task.WorkerAt=now;
            task.ActiveStep=step;
            task.InFlight=true;
            Func<bool> valid=()=>!lane.Retired && epoch==usbEpoch && icomClock.ElapsedMilliseconds-now<10000 &&
                icomClock.ElapsedMilliseconds<p.VerifyUntil && task==repair;
            IcomWorker(delegate {
                try
                {
                    if (!valid()) return;
                    var permission=new UsbPermission(directory);
                    permission.Load();
                    if (!permission.Matches(target.PermissionKey) || !JtdxOutputRig())
                        throw new InvalidOperationException("Разрешение USB или профиль OmniRig изменились.");
                    try { result.Target=IcomUsb.Find(); }
                    catch (Exception) { if (step!=RepairStep.Observe) throw; }
                    if (result.Target!=null)
                    {
                        if (!target.Same(result.Target)) throw new InvalidOperationException("Обнаружен другой IC-7300 или USB-порт.");
                        int pid=StationClients.JtdxPid(path);
                        if (step!=RepairStep.Launch && pid!=task.Pid)
                            throw new InvalidOperationException("Экземпляр JTDX изменился. Проверьте подключение.");
                        if (step==RepairStep.Bind)
                        {
                            using (lane.Enter(icomClock))
                            {
                                // The port can become busy between discovery and the
                                // settings dialog. Never reapply it a second time.
                                try { if (valid()) StationClients.ReopenRig(target,valid); }
                                catch (System.Runtime.InteropServices.COMException) { result.BindDeferred=true; }
                                catch (TimeoutException) { result.BindDeferred=true; }
                            }
                        }
                        else
                        {
                            using (lane.Enter(icomClock))
                            {
                                if (!valid()) return;
                                try
                                {
                                    result.Status=RemoteOmniRig.Probe();
                                    if (result.Status==4 && valid())
                                        result.Radio=new RemoteOmniRig().ConfirmReceive(valid);
                                }
                                catch (Exception)
                                {
                                    // The port can enumerate before the first valid CI-V reply.
                                    if (step!=RepairStep.Observe) throw;
                                    result.Radio=null;
                                }
                            }
                            if (step==RepairStep.Observe)
                            {
                                result.DesktopIdle=StationClients.DesktopIdle();
                                if (result.Radio!=null && result.Radio.Receive && valid())
                                {
                                    result.Standard=StationClients.StandardProfile(new IniFile(profile));
                                    result.Sound=RadioAudio.Check(result.Target.CodecId,pid);
                                    if (!task.VerifyOnly && result.Sound==AudioLink.Silent && result.Standard && valid())
                                        result.ErrorClosed=StationClients.DismissAudioError(pid,valid);
                                }
                            }
                            else
                            {
                                if (result.Radio==null || !result.Radio.Receive || !result.Radio.Online || !valid())
                                    throw new InvalidOperationException("IC-7300 не подтвердил приём. Проверьте TX.");
                                if (step==RepairStep.Close)
                                {
                                    if (RadioAudio.Check(result.Target.CodecId,pid)!=AudioLink.Silent)
                                        throw new InvalidOperationException("Звуковой сеанс изменился. Перезапуск отменён.");
                                    StationClients.CloseAudioClient(pid,path,profile,valid);
                                }
                                if (step==RepairStep.Launch)
                                    result.Pid=StationClients.StartAudioClient(path,profile,valid);
                            }
                        }
                    }
                }
                catch (InvalidOperationException ex) { result.Failure=ex.Message; }
                catch (Exception) { result.Failure="Ошибка доступа к OmniRig, USB или JTDX. Проверьте программы и права Windows."; }
                finally
                {
                    IcomReturn(delegate {
                        if (task!=repair || p!=usb || lane.Retired) return;
                        task.InFlight=false;
                        if (step==RepairStep.Observe && result.Failure==null && epoch==usbEpoch &&
                            p.State=="checking" && UsbIdle && !valid())
                        { DeferRead(task,p,icomClock.ElapsedMilliseconds); return; }
                        if (!valid() || !UsbIdle || p.State!="checking")
                        { EndRepair("Проверка прервана. Проверьте состояние TX."); return; }
                        FinishRepairStep(task,p,step,check,catEpoch,result,now);
                    });
                }
            });
        }

        void FinishRepairStep(StationRepair task,UsbRecovery p,RepairStep step,CatRecovery check,
            int catEpoch,RepairProbe r,long sample)
        {
            long now=icomClock.ElapsedMilliseconds;
            task.Next=now+1000;
            if (r.Failure!=null) { EndRepair(r.Failure); return; }
            if (step==RepairStep.Close) { task.Next=now+400; return; }
            if (step==RepairStep.Launch)
            {
                task.Launched(now,r.Pid);
                // The old instance has exited cleanly. Retain the prepared UDP
                // profile and upstream journal while discarding its last packets.
                hadProcess=true;
                client=null; clientId=clientVersion=null;
                bridge.ResetClient(); tail.Reset();
                replayWanted=true; replayRequested=nativeStatusSeen=false;
                engine.Waiting.Invalidate(); engine.Cqs.Invalidate();
                usbFreshAfter=DateTime.UtcNow;
                if (cat!=null) cat.Reset(false);
                startupDial=StartupDial.Capture(r.Radio);
                preparedAt=now; jtdxLaunchAt=0;
                RepairNote(task.Stage);
                return;
            }
            if (step==RepairStep.Bind)
            {
                if (r.BindDeferred) DeferRead(task,p,now);
                else RepairNote("Проверяю ответ IC-7300 после попытки открыть порт OmniRig.");
                return;
            }
            if (r.ErrorClosed) Log("JTDX · Закрыто сообщение об ошибке SoundInput.");
            if (r.Status==5)
            {
                if (RemoteConnected()) SendHalt();
                if (step==RepairStep.Observe && meterHistory.Locked && UsbIdle && !task.Closing)
                {
                    // The first cached PTT after opening OmniRig may still be unknown.
                    // Stop all active repair and discard earlier RX confirmations.
                    if (!task.VerifyOnly) p.VerifyUntil=now+CheckWindow;
                    task.WaitForReceive(now);
                    p.Sample(now,false,false,false,true);
                    usbFreshAfter=DateTime.UtcNow;
                    if (cat!=null) cat.Invalidate();
                    RequestRecoveryStatus(now);
                    RepairNote(task.Stage);
                    return;
                }
            }
            bool rx=r.Status==4 && r.Target!=null && now>=sample && now-sample<5500 &&
                r.Radio!=null && r.Radio.Receive && r.Radio.Online && r.Radio.Hertz>0;
            if (check!=null && check==cat) check.Radio(catEpoch,sample,rx ? r.Radio : null);
            bool ready=rx && check!=null && check==cat && check.Epoch==catEpoch && RemoteConnected() &&
                nativeStatusSeen && !StartupBusy && usbLastStatus>usbFreshAfter &&
                check.Ready(now,(long)engine.Status.Frequency) && r.Radio.Hertz==(long)engine.Status.Frequency;
            if (task.VerifyOnly) ready=ready && meterHistory.Last>task.UncertainAt &&
                meterHistory.FreshRx(now) && meterHistory.Live.Hertz==r.Radio.Hertz;
            bool canBind=p.CanRebind(now) && RemoteConnected() && nativeStatusSeen;
            var next=task.Decide(now,r.Status,rx,ready,r.Sound,canBind,r.Standard && RecoveryRx(),UsbIdle,r.DesktopIdle);
            if (r.Target==null) task.Stage="Устройство IC-7300 ещё не вернулось в Windows. Проверьте USB.";
            if (next==RepairStep.Stop) { EndRepair(task.Stage); return; }
            if (!rx || r.Sound==AudioLink.Active && !ready && !CatNative)
            {
                // Waiting for the radio or CAT must not consume the time needed
                // to check audio once the link is back. Do not renew any reset.
                if (!task.VerifyOnly) p.VerifyUntil=now+CheckWindow;
                if (!rx) task.Next=now+task.ProbeDelay(now);
                RequestRecoveryStatus(now);
            }
            if (!task.VerifyOnly && rx && r.Sound==AudioLink.Active && check!=null && check==cat && check.Epoch==catEpoch &&
                RemoteConnected() && nativeStatusSeen && check.AnotherSeries(now))
                Log("IC-7300 снова подтвердил приём. Продолжаю восстановление CAT в JTDX.");
            RepairNote(task.Stage);
            p.Sample(now,rx,next==RepairStep.Verify,UsbIdle,false);
            if (p.State=="failed") { EndRepair("Проверка приёма не завершена вовремя."); return; }
            if (p.State=="recovered")
            {
                repair=null;
                usbTarget=r.Target;
                remoteRig=r.Radio;
                nextUsbCheck=now+4000;
                IcomReport("USB, OmniRig и звук JTDX работают. Приём подтверждён дважды на "+r.Radio.Hertz+" Гц. Автомат выключен.");
                return;
            }
            if (next==RepairStep.Bind || next==RepairStep.Close) RunRepairStep(task,p,next,now);
        }
    }
}
