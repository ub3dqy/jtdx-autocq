using System;
using System.Drawing;
using System.Threading;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        readonly MeterHistory meterHistory=new MeterHistory();
        long nextMeter, meterOpened, retryMeterDetails;
        OmniRigChannel pendingMeter;
        MeterTiming meterTiming;
        long nextSlowPollLog, lastMeterTick, meterTickGap;
        string meterDeferred;
        volatile int meterEpoch;
        bool meterLost, meterProfile, meterPolling, meterConfirmed, ovfReported;
        string meterReason=MeterDisplay.Waiting;
        const int MeterBudget=1100;

        bool MeterProtectionEnabled
        { get { return meterProfile && meterHistory.Limits.StopTx; } }

        bool TuneReceiveConfirmed()
        {
            var released = engine.TuneReleasedAt;
            if (!released.HasValue || meterHistory.Locked || MeterSuspended || repairBlocked ||
                UsbBusy || usb != null && usb.Fault || !CatNative) return false;
            // PTT Off is required on every rig. The IC-7300 also needs a
            // matching RX sample whose poll began after we saw that line.
            return !meterProfile || !MeterBlocked && !meterLost && !meterHistory.Checking &&
                meterHistory.SampleUtc > released.Value && meterHistory.Live.Tuner != TunerState.Tuning;
        }

        bool MeterBlocked
        {
            get
            {
                return meterProfile && (meterHistory.Locked || !meterHistory.FreshRx(icomClock.ElapsedMilliseconds) ||
                    engine.Status==null || meterHistory.Live.Hertz!=(long)engine.Status.Frequency ||
                    lastHardwareHz!=0 && lastHardwareHz!=engine.Status.Frequency);
            }
        }

        string MeterBlockReason
        {
            get { return meterHistory.Locked ? "Сработала защита IC-7300. Откройте «Приборы» и проверьте станцию." :
                "Для защиты TX жду свежего подтверждения приёма IC-7300 на частоте JTDX."; }
        }

        const string PrepareAgain="Закройте JTDX, нажмите «1. Подготовить» и запустите JTDX через журнал.";
        const string ResetHint="Приём подтверждён. Устраните причину и нажмите «Сбросить защиту».";
        string MeterResetBlock
        {
            get
            {
                if (repairBlocked) return jtdxPresent ? PrepareAgain : "Нажмите «1. Подготовить» и запустите JTDX через журнал.";
                if (UsbBusy) return "Идёт проверка связи. Сброс доступен после завершения проверки.";
                if (powerBusy || localStandby || usbRestoring || StartupBusy) return "Дождитесь окончания настройки IC-7300.";
                bool idle=RemoteIdle() && (!jtdxPresent || !engine.Status.Watchdog);
                if (!meterHistory.CanReset(icomClock.ElapsedMilliseconds,idle))
                    return idle ? "Проверьте TX на аппарате. Жду подтверждения приёма." :
                        "Проверьте подключение JTDX и остановите передачу.";
                return "";
            }
        }
        bool CanResetMeter { get { return meterHistory.Locked && MeterResetBlock==""; } }

        void ShowMeterInterlock()
        {
            sessionInfo.Text="Тревога IC-7300";
            sessionInfo.ForeColor=Color.Salmon;
            status.ForeColor=Color.DarkRed;
            string block=MeterResetBlock;
            optionsHint.Text=block=="" || UsbBusy ? MeterBlockReason : block;
            status.Text="IC-7300 · "+meterHistory.Trip+"   ·   "+(UsbBusy ? RecoveryProgress()+" · Откройте «Приборы»." :
                block=="" ? "Приём подтверждён. Сброс в «Приборах»." :
                meterHistory.FreshRx(icomClock.ElapsedMilliseconds) ? "Приём есть. Сброс пока недоступен." : "Проверьте TX на трансивере!");
        }

        void SaveMeterLimits(MeterLimits value)
        {
            if (engine.Armed || startingWithHistory || !RemoteIdle() || meterHistory.Locked ||
                meterHistory.Live!=null && meterHistory.Live.Tx || remotePending!=null)
                throw new InvalidOperationException("Сначала остановите автомат и передачу. Если сработала защита, проверьте станцию и сбросьте тревогу.");
            var old=preferences.IcomProtection;
            preferences.IcomProtection=MeterLimits.Validated(value);
            try { preferenceStore.Save(preferences); }
            catch { preferences.IcomProtection=old; throw; }
            ++meterEpoch;
            meterHistory.Limits=preferences.IcomProtection;
            meterHistory.Disconnect();
            meterHistory.Acknowledge();
            meterOpened=nextMeter=icomClock.ElapsedMilliseconds;
            Log("IC-7300 · "+(value.StopTx ? "Защита TX включена. " : "КСВ и Po только с предупреждением. ")+value.Summary());
            RefreshMeters();
        }

        void ResetMeterTrip()
        {
            if (!meterHistory.Locked) return;
            string block=MeterResetBlock;
            if (block!="") throw new InvalidOperationException(block);
            preferences.IcomTrip="";
            try { preferenceStore.Save(preferences); }
            catch { preferences.IcomTrip=meterHistory.Trip; throw; }
            ++meterEpoch;
            meterHistory.ResetTrip();
            meterConfirmed=false;
            Log("Защита IC-7300 сброшена оператором. Автомат выключен.");
            RefreshMeters();
            UpdateUi();
        }

        void RefreshMeters()
        {
            MeterBadge(meterHistory.Locked || meterHistory.Alert!="",meterLost);
            if (meters!=null) meters.RefreshMeters();
        }

        void LatchStop(string reason)
        {
            ++meterEpoch;
            preferences.IcomTrip=meterHistory.Trip;
            meterConfirmed=false;
            StopForRadioFault(reason);
            try { preferenceStore.Save(preferences); }
            catch (Exception) { Log("Не удалось сохранить блокировку TX на случай перезапуска."); }
            RefreshMeters();
        }

        const string CatLoss="Пропала связь CAT в JTDX во время передачи";
        const string UsbLoss="USB IC-7300 отключился или переподключился при TX";
        bool LostDuringTx(long now) { return LatchLinkLoss(now,false,CatLoss); }
        bool LatchLinkLoss(long now,bool txObserved,string reason)
        {
            var s=engine.Status;
            if (!meterHistory.LinkLost(now,txObserved || s!=null && s.Transmitting,s==null ? 0 : (int)s.Frequency,reason)) return false;
            if (usb!=null) usb.Transmit(now,true);
            LatchStop("Защита IC-7300 · "+meterHistory.Trip+". Автомат выключен. Приём не подтверждён. Проверьте TX на аппарате!");
            return true;
        }

        long deviceCheckAt;
        bool deviceChecking;
        void WatchTxDevice(long now)
        {
            var target=usbTarget;
            if (target==null || deviceChecking || now<deviceCheckAt || !meterHistory.Guarding || meterHistory.Locked ||
                !(engine.Status!=null && engine.Status.Transmitting || meterHistory.Live!=null && meterHistory.Live.Tx)) return;
            deviceChecking=true;
            deviceCheckAt=now+400;
            int epoch=meterEpoch;
            ThreadPool.QueueUserWorkItem(delegate {
                bool lost=false;
                try
                {
                    lost=RadioAudio.DeviceLost(target.CodecId,target.Arrival) ||
                        RadioAudio.DeviceLost(target.BridgeId,target.BridgeArrival);
                }
                catch (Exception) { }
                IcomReturn(delegate {
                    deviceChecking=false;
                    if (lost && epoch==meterEpoch && target==usbTarget && !MeterSuspended &&
                        icomClock.ElapsedMilliseconds-now<1200) LatchLinkLoss(icomClock.ElapsedMilliseconds,true,UsbLoss);
                });
            });
        }

        bool MeterSuspended
        {
            get { return localStandby || powerBusy || (UsbBusy && !VerifyingRx) || usbRestoring || correctingDial ||
                cat!=null && cat.Sleeping; }
        }

        // All operating modes share this path, including a manual JTDX call.
        // Never infer a zero power reading from JTDX or a failed CAT read.
        void OnMeterFrame(MeterFrame frame,long sample,long now,DateTime utc)
        {
            var h=meterHistory;
            bool delayed=h.Checking;
            var previous=h.Live;
            string warning=h.Accept(frame,sample,now,utc);
            if (h.Last!=sample || h.Live!=frame) return;
            ObserveHardwareDial(sample,now,frame.Tx,frame.Hertz);
            meterLost=false;
            if (delayed) Log("IC-7300 · Показания снова поступают. Проверяю КСВ и мощность.");
            bool managed=engine.Armed || startingWithHistory || PossibleTx;
            if (managed && h.TripIfNeeded(now))
            {
                LatchStop("Защита IC-7300 · "+h.Trip+". Автомат остановлен. Проверяю снятие TX.");
            }
            else if (!h.Locked && warning!="") Log("IC-7300 · "+warning);
            if (!frame.Tx && h.FreshRx(now)) haltTiming.Receive(sample,now);
            if (h.Locked && !meterConfirmed && h.FreshRx(now))
            {
                meterConfirmed=true;
                Log("IC-7300 подтвердил приём после срабатывания защиты. Автомат остаётся выключенным.");
            }
            // Apply protection immediately, but do not paint a partial frame
            // between two complete readings in the same operating state.
            if (!waitingDetails || delayed || warning!="" || h.Locked &&
                (previous==null || previous.Tx!=frame.Tx || previous.Hertz!=frame.Hertz))
                RefreshMeters();
        }

        bool waitingDetails;
        void CompleteMeterDetails(MeterFrame full,long sample)
        {
            var h=meterHistory;
            if (h.Last!=sample || h.Live==null || h.Checking || h.Live.Tx!=full.Tx ||
                h.Live.Hertz!=full.Hertz) return;
            // Enrich exactly one accepted sample. Do not refresh its timestamp
            // or count the same Po value twice towards the low-power timer.
            h.Live=full;
            if (!full.Tx && full.Ovf>=0 && ovfReported!=(full.Ovf==1))
            {
                ovfReported=full.Ovf==1;
                Log(ovfReported ? "IC-7300 · OVF. Перегрузка приёмника на "+full.Hertz+" Гц. Проверьте ATT и предусилитель." :
                    "IC-7300 · OVF погас. Перегрузки приёмника нет.");
            }
            RefreshMeters();
        }

        void CheckMeterDeadline(long now)
        {
            var h=meterHistory;
            var s=engine.Status;
            long age=now-(h.Live!=null ? h.Last : meterOpened);
            if (meterLost)
            {
                if (!h.Locked && h.Guarding) LatchLinkLoss(now,false,"Передача без свежих показаний IC-7300");
                return;
            }
            if (age<MeterHistory.StaleMs) return;
            // USB recovery also stops an armed session on loss of contact,
            // even in warning-only mode. Apply the same bounded CI-V check.
            bool watchLink=h.Guarding || usb!=null && !usb.Fault;
            if (watchLink && s!=null && CatNative && h.MayRetry(now,s.Transmitting,(long)s.Frequency))
            {
                if (!h.Checking)
                {
                    h.Checking=true;
                    nextMeter=now;
                    Log("IC-7300 · Показания задержались на "+age+" мс. Получен ответ CI-V, повторяю короткий опрос.");
                    RefreshMeters();
                }
                return;
            }
            string reason=h.RecentContact(now) ? "IC-7300 отвечает, нет данных для защиты TX" :
                "Нет свежего ответа IC-7300 по CI-V";
            // Freeze the observation before Stop changes the current sample.
            // Do not write to disk until the halt request has been sent.
            var utc=DateTime.UtcNow;
            string detail=meterTiming==null ? "опрос ещё не начат" :
                (pendingMeter==null ? "последний опрос · " : "")+meterTiming.Describe(now);
            string source=h.Guarding ? "защита TX" : watchLink ? "контроль связи USB" : "индикация";
            bool tripped=LatchLinkLoss(now,false,reason);
            h.Expire(now);
            if (!tripped && watchLink && (engine.Armed || PossibleTx) && h.Last>=0)
                StopForRadioFault(reason+". Автомат остановлен. Проверьте TX на трансивере.");
            if (tripped || h.Last>=0 || h.Guarding)
            {
                Log("IC-7300 · "+reason+". С момента последнего измерения или начала опроса "+age+
                    " мс. Опрос "+(pendingMeter!=null ? "ещё выполняется" : "не дал свежих данных")+".");
                TraceTiming("IC-7300 · без замера "+age+" мс · "+
                    (meterDeferred==null ? "" : "опрос отложен · "+meterDeferred+" · ")+detail+
                    " · "+source+" · интервал таймера AutoCQ "+meterTickGap+" мс"+
                    (lastSeen==default(DateTime) || lastSeen>utc ? "" : " · пакет JTDX "+(long)(utc-lastSeen).TotalMilliseconds+" мс назад")+
                    (lastQsoUtc<=utc && (utc-lastQsoUtc).TotalSeconds<=30 ?
                        " · запись QSO в JTDX "+(long)(utc-lastQsoUtc).TotalMilliseconds+" мс назад" : ""));
            }
            meterLost=true;
            meterReason=reason+". Проверьте OmniRig";
            RefreshMeters();
        }

        // The I/O budget ends when the worker receives the reply. A busy
        // UI must neither discard a timely reply nor date it at repaint time.
        // Contact/delivery callbacks and poll completion share one UI queue.
        void PostMeterResult(OmniRigChannel lane,int epoch,long started,Action<long> apply)
        {
            long received=icomClock.ElapsedMilliseconds;
            if (received-started>=MeterBudget) return;
            IcomReturn(delegate {
                long at=icomClock.ElapsedMilliseconds;
                if (pendingMeter!=lane || lane.Retired || meterEpoch!=epoch || MeterSuspended ||
                    at-started>=MeterHistory.StaleMs) return;
                apply(at);
            });
        }

        void MeterTick()
        {
            if (meterButton==null) return;
            var h=meterHistory;
            long now=icomClock.ElapsedMilliseconds;
            bool linked=meterProfile && RemoteConnected() && nativeStatusSeen;
            if (!linked && h.Guarding && !MeterSuspended && !closeWhenDone)
                LatchLinkLoss(now,false,"Пропала связь с JTDX во время передачи");
            h.Guarding=linked && h.Limits.StopTx;
            if (h.Locked && linked && h.RetryHalt(now,PossibleTx)) SendHalt();
            // The form is only a view. Closing or minimizing it must not disarm the guard.
            bool needed=!closeWhenDone && (meters!=null || h.Locked || linked);
            if (!needed || MeterSuspended)
            {
                if (meterPolling) { ++meterEpoch; meterPolling=false; }
                h.Disconnect();
                meterLost=waitingDetails=false;
                meterReason=localStandby || cat!=null && cat.Sleeping ?
                    "Ожидание включения IC-7300" : "Опрос приостановлен. Жду окончания настройки";
                if (meters!=null || h.Locked) RefreshMeters();
                return;
            }
            if (!meterPolling)
            {
                meterPolling=true;
                meterTiming=null;
                meterDeferred=null;
                lastMeterTick=now;
                meterOpened=nextMeter=now;
                meterReason=MeterDisplay.Waiting;
                RefreshMeters();
            }
            WatchTxDevice(now);
            meterTickGap=now-lastMeterTick;
            lastMeterTick=now;
            CheckMeterDeadline(now);
            var lane=channel;
            if (pendingMeter!=null && pendingMeter.Retired) { pendingMeter=null; ++meterEpoch; }
            if (now<nextMeter || pendingMeter!=null) return;
            meterDeferred=catReading ? "проверка CAT" : repair!=null && repair.InFlight ? "восстановление" :
                rigReading ? "проверка трансивера" : usbReading || checkingPort ? "проверка USB" :
                remotePending!=null && !startingWithHistory ? "команда пульта" :
                lane.Active || lane.Retired ? "канал OmniRig занят" : null;
            if (meterDeferred!=null) return;
            nextMeter=now+600;
            pendingMeter=lane;
            int epoch=meterEpoch;
            int emergency=linked ? h.EmergencyFrequency(now) : 0;
            bool details=(meters!=null || h.Guarding || usb!=null) &&
                emergency==0 && !meterLost && !h.Checking && now>=retryMeterDetails &&
                (h.Live==null || now-h.Last<1200);
            bool pollTuner=meters!=null;
            waitingDetails=details;
            DateTime utc=DateTime.UtcNow;
            var timing=meterTiming=new MeterTiming(icomClock,now);
            if (!lane.TryPollMeters(delegate {
                MeterFrame frame=null;
                Func<bool> valid=()=>!lane.Retired && meterEpoch==epoch &&
                    icomClock.ElapsedMilliseconds-now<MeterBudget;
                try
                {
                    timing.Step("занятие канала OmniRig");
                    using (lane.Enter(icomClock,0))
                        if (valid()) frame=new RemoteOmniRig { Timing=timing, ObservedDial=msg=>IcomReturn(()=>DiagnosticEvent(msg)) }
                            .ReadMeters(valid,details,emergency,
                            (tx,hz)=>PostMeterResult(lane,epoch,now,at=>OnMeterContact(now,at,tx,hz)),
                            core=>{ timing.Core(); PostMeterResult(lane,epoch,now,at=>OnMeterFrame(core,now,at,utc)); },
                            ()=>pollTuner && valid() && icomClock.ElapsedMilliseconds-now<MeterBudget-350);
                }
                catch (Exception error) { timing.Failed(error); }
                timing.Completed();
                IcomReturn(delegate {
                    if (pendingMeter!=lane) return;
                    pendingMeter=null;
                    waitingDetails=false;
                    long at=icomClock.ElapsedMilliseconds;
                    timing.Delivered(at);
                    if (at-now>=MeterBudget && (at>=nextSlowPollLog || at-now>=MeterHistory.StaleMs && meterLost))
                    {
                        nextSlowPollLog=at+10000;
                        TraceTiming("IC-7300 · задержка опроса · "+timing.Describe(at));
                    }
                    if (lane.Retired || meterEpoch!=epoch || MeterSuspended) return;
                    if (frame==null || !valid())
                    {
                        if (h.Last!=now)
                        {
                            h.InterruptLowPower();
                            nextMeter=at+150;
                        }
                        else RefreshMeters();
                        // Mixed RX/TX reads can happen at every slot boundary.
                        // Retry the essential measurements first.
                        if (details) retryMeterDetails=at+(at-now>=MeterBudget ? 10000 : 1000);
                        return;
                    }
                    if (details) CompleteMeterDetails(frame,now);
                });
            }))
            {
                pendingMeter=null;
                meterDeferred="очередь OmniRig занята";
                meterTiming=null;
                waitingDetails=false;
            }
        }
    }
}
