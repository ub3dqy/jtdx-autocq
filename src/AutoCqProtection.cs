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
        volatile int meterEpoch;
        bool meterLost, meterProfile, meterPolling, meterConfirmed, ovfReported;
        string meterReason=MeterDisplay.Waiting;
        const int MeterBudget=1100;

        bool MeterProtectionEnabled
        { get { return meterProfile && meterHistory.Limits.StopTx; } }

        bool MeterBlocked
        {
            get
            {
                return meterProfile && (meterHistory.Locked || MeterProtectionEnabled &&
                    (!meterHistory.FreshRx(icomClock.ElapsedMilliseconds) || engine.Status==null ||
                    meterHistory.Live.Hertz!=(long)engine.Status.Frequency));
            }
        }

        string MeterBlockReason
        {
            get { return meterHistory.Locked ? "Сработала защита IC-7300. Откройте «Приборы» и проверьте станцию." :
                "Для защиты TX жду свежего подтверждения приёма IC-7300 на частоте JTDX."; }
        }

        bool CanResetMeter
        {
            get { return !engine.Armed && !startingWithHistory && !powerBusy && !UsbBusy && !repairBlocked &&
                meterHistory.CanReset(icomClock.ElapsedMilliseconds,RemoteIdle()); }
        }

        void ShowMeterInterlock()
        {
            if (meterButton==null || !meterHistory.Locked || !meterProfile) return;
            sessionInfo.Text="Тревога IC-7300";
            sessionInfo.ForeColor=Color.Salmon;
            status.ForeColor=Color.DarkRed;
            status.Text="IC-7300 · "+meterHistory.Trip+"   ·   "+(UsbBusy ? RecoveryProgress()+" · Откройте «Приборы»." : CanResetMeter ?
                "Приём подтверждён. Сброс в «Приборах»." : "Проверьте TX на трансивере!");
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
            Log("IC-7300 · "+(value.StopTx ? "Защита TX включена. " : "Только предупреждения. ")+value.Summary());
            RefreshMeters();
        }

        void ResetMeterTrip()
        {
            if (!CanResetMeter)
                throw new InvalidOperationException("Для сброса нужен свежий ответ IC-7300 на приёме и остановленный TX в JTDX.");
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

        bool LostDuringTx(long now) { return LatchLinkLoss(now,false); }
        bool LatchLinkLoss(long now,bool reportedByJtdx)
        {
            var s=engine.Status;
            if (!meterHistory.LinkLost(now,reportedByJtdx || s!=null && s.Transmitting,s==null ? 0 : (int)s.Frequency)) return false;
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
                    long current=RadioAudio.Arrival(target.CodecId);
                    lost=target.Arrival>0 && target.Arrival!=current;
                }
                catch (Exception) { }
                IcomReturn(delegate {
                    deviceChecking=false;
                    if (lost && epoch==meterEpoch && target==usbTarget && !MeterSuspended &&
                        icomClock.ElapsedMilliseconds-now<1200) LatchLinkLoss(icomClock.ElapsedMilliseconds,true);
                });
            });
        }

        bool MeterSuspended
        {
            get { return localStandby || powerBusy || UsbBusy || usbRestoring || correctingDial ||
                cat!=null && cat.Sleeping; }
        }

        // All operating modes share this path, including a manual JTDX call.
        // Never infer a zero power reading from JTDX or a failed CAT read.
        void OnMeterFrame(MeterFrame frame,long sample,long now,DateTime utc)
        {
            var h=meterHistory;
            string warning=h.Accept(frame,sample,now,utc);
            if (h.Last!=sample || h.Live!=frame) return;
            meterLost=false;
            if (!frame.Tx && frame.Ovf>=0 && ovfReported!=(frame.Ovf==1))
            {
                ovfReported=frame.Ovf==1;
                Log(ovfReported ? "IC-7300 · OVF. Перегрузка приёмника на "+frame.Hertz+" Гц. Проверьте ATT и предусилитель." :
                    "IC-7300 · OVF погас. Перегрузки приёмника нет.");
            }
            bool managed=engine.Armed || startingWithHistory || PossibleTx;
            if (managed && h.TripIfNeeded(now))
            {
                LatchStop("Защита IC-7300 · "+h.Trip+". Автомат остановлен. Проверяю снятие TX.");
            }
            else if (!h.Locked && warning!="") Log("IC-7300 · "+warning);
            if (h.Locked && !meterConfirmed && h.FreshRx(now))
            {
                meterConfirmed=true;
                Log("IC-7300 подтвердил приём после срабатывания защиты. Автомат остаётся выключенным.");
            }
            RefreshMeters();
        }

        void MeterTick()
        {
            if (meterButton==null) return;
            var h=meterHistory;
            long now=icomClock.ElapsedMilliseconds;
            bool linked=meterProfile && RemoteConnected() && nativeStatusSeen;
            if (!linked && h.Guarding && !MeterSuspended && !closeWhenDone) LostDuringTx(now);
            h.Guarding=linked && h.Limits.StopTx;
            if (h.Locked && linked && h.RetryHalt(now,PossibleTx)) SendHalt();
            // The form is only a view. Closing or minimizing it must not disarm the guard.
            bool needed=!closeWhenDone && (meters!=null || h.Guarding || h.Locked || linked && usb!=null);
            if (!needed || MeterSuspended)
            {
                if (meterPolling) { ++meterEpoch; meterPolling=false; }
                h.Disconnect();
                meterLost=false;
                meterReason=localStandby || cat!=null && cat.Sleeping ?
                    "Ожидание включения IC-7300" : "Опрос приостановлен. Жду окончания настройки";
                if (meters!=null || h.Locked) RefreshMeters();
                return;
            }
            if (!meterPolling)
            {
                meterPolling=true;
                meterOpened=nextMeter=now;
                meterReason=MeterDisplay.Waiting;
                RefreshMeters();
            }
            WatchTxDevice(now);
            if (!meterLost && (h.Live!=null ? now-h.Last>=MeterHistory.StaleMs : now-meterOpened>=MeterHistory.StaleMs))
            {
                bool tripped=LostDuringTx(now);
                h.Expire(now);
                if (!tripped && usb!=null && !usb.Fault && (engine.Armed || PossibleTx) && h.Last>=0)
                    StopForRadioFault("Пропали показания IC-7300. Автомат остановлен. Проверьте TX на трансивере.");
                else if (!tripped && (h.Last>=0 || h.Guarding)) Log("IC-7300 · Нет свежих показаний приборов. Проверьте CAT.");
                meterLost=true;
                meterReason="Нет свежих данных. Проверьте IC-7300 и OmniRig Rig 1";
                RefreshMeters();
            }
            var lane=channel;
            if (pendingMeter!=null && pendingMeter.Retired) { pendingMeter=null; ++meterEpoch; }
            if (now<nextMeter || pendingMeter!=null || lane.Active || lane.Retired || catReading ||
                rigReading || usbReading || checkingPort || remotePending!=null && !startingWithHistory) return;
            nextMeter=now+600;
            pendingMeter=lane;
            int epoch=meterEpoch;
            bool details=now>=retryMeterDetails;
            int emergency=linked ? h.EmergencyFrequency(now) : 0;
            DateTime utc=DateTime.UtcNow;
            IcomWorker(delegate {
                MeterFrame frame=null;
                Func<bool> valid=()=>!lane.Retired && meterEpoch==epoch &&
                    icomClock.ElapsedMilliseconds-now<MeterBudget;
                try
                {
                    using (lane.Enter(icomClock,0))
                        if (valid()) frame=new RemoteOmniRig().ReadMeters(valid,details,emergency);
                }
                catch (Exception) { } // The UI clock expires old data independently of this worker.
                IcomReturn(delegate {
                    if (pendingMeter!=lane) return;
                    pendingMeter=null;
                    if (lane.Retired || meterEpoch!=epoch || MeterSuspended) return;
                    long at=icomClock.ElapsedMilliseconds;
                    if (frame==null || !valid())
                    {
                        h.InterruptLowPower();
                        if (details && at-now>=MeterBudget) retryMeterDetails=at+10000;
                        return;
                    }
                    OnMeterFrame(frame,now,at,utc);
                });
            });
        }
    }
}
