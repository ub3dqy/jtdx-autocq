using System;
using System.Drawing;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        readonly MeterHistory meterHistory=new MeterHistory();
        long nextMeter, meterOpened, retryMeterDetails;
        OmniRigChannel pendingMeter;
        volatile int meterEpoch;
        bool meterLost, meterProfile, meterPolling, meterConfirmed;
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
            get { return !engine.Armed && !startingWithHistory && !powerBusy && !UsbBusy &&
                meterHistory.CanReset(icomClock.ElapsedMilliseconds,RemoteIdle()); }
        }

        void ShowMeterInterlock()
        {
            if (meterButton==null || !meterHistory.Locked || !meterProfile) return;
            sessionInfo.Text="Защита TX · СТОП";
            sessionInfo.ForeColor=Color.Salmon;
            status.ForeColor=Color.DarkRed;
            status.Text="IC-7300 · "+meterHistory.Trip+"   ·   "+(CanResetMeter ?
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
            bool managed=engine.Armed || startingWithHistory || PossibleTx;
            if (managed && h.TripIfNeeded(now))
            {
                ++meterEpoch;
                preferences.IcomTrip=h.Trip;
                meterConfirmed=false;
                string cause="Защита IC-7300 · "+h.Trip+". Автомат остановлен. Проверяю снятие TX.";
                // Stop first. Persistence, painting and waiting for RX must never delay Halt TX.
                StopForRadioFault(cause);
                try { preferenceStore.Save(preferences); }
                catch (Exception) { Log("Не удалось сохранить блокировку TX на случай перезапуска."); }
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
            h.Guarding=linked && h.Limits.StopTx;
            if (h.Locked && linked && h.RetryHalt(now,PossibleTx)) SendHalt();
            // The form is only a view. Closing or minimizing it must not disarm the guard.
            bool needed=!closeWhenDone && (meters!=null || h.Guarding || h.Locked);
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
            if (!meterLost && (h.Expire(now) || h.Live==null && now-meterOpened>=MeterHistory.StaleMs))
            {
                if (h.Last>=0 || h.Guarding) Log("IC-7300 · Нет свежих показаний приборов. Проверьте CAT.");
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
