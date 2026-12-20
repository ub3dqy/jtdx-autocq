using System;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        CatRecovery cat;
        uint catRequest;
        bool catReading, catConfirmed, catLimitLogged;
        long catReadAfter;

        void SelectCatProfile()
        {
            cat = null;
            meterProfile=false;
            catConfirmed = catLimitLogged = false;
            if (demo) return;
            if (meterButton!=null)
            {
                try { meterProfile=JtdxOutputRig(); }
                catch (Exception) { }
            }
            if (remote != null || usb != null) { cat = new CatRecovery(); return; }
            try
            {
                if (!JtdxOutputRig()) return;
                IcomUsb.ConfiguredPort();
                cat = new CatRecovery();
            }
            catch (Exception) { } // Other radios do not use the IC-7300 protocol.
        }

        bool CatNative { get { return cat == null || cat.Native(icomClock.ElapsedMilliseconds); } }
        bool CanStartRadio
        {
            get
            {
                if (MeterBlocked) return false;
                if (localStandby || powerBusy || UsbBusy || StartupBusy || usb != null && usb.Fault) return false;
                return cat == null || RemoteConnected() && nativeStatusSeen &&
                    cat.Ready(icomClock.ElapsedMilliseconds,(long)engine.Status.Frequency) &&
                    !PossibleTx && !engine.Status.Watchdog;
            }
        }
        string CatNote
        {
            get
            {
                if (MeterBlocked) return MeterBlockReason;
                if (localStandby) return "Откройте «Питание IC-7300» для включения трансивера или проверки приёма.";
                if (cat == null) return "Проверьте связь с IC-7300.";
                if (usb!=null && usb.Fault && !usb.Suppressed) return usbNote;
                if (!RemoteConnected()) return "Жду подключения JTDX.";
                if (StartupBusy && CatNative) return "Проверяю USB-D, FIL1, полосу 3,2 кГц и частоту IC-7300.";
                return cat.Reason(icomClock.ElapsedMilliseconds,(long)engine.Status.Frequency);
            }
        }
        void RequireRadio()
        {
            if (MeterBlocked) throw new InvalidOperationException("Запуск заблокирован. "+MeterBlockReason);
            if (!CanStartRadio)
                throw new InvalidOperationException("Запуск заблокирован. " +
                    (usb != null && usb.Fault && CatNative ? usbNote : CatNote));
        }

        void CatFault()
        {
            if (cat == null) return;
            LostDuringTx(icomClock.ElapsedMilliseconds);
            cat.Invalidate();
            catReadAfter = 0;
            if (catConfirmed) Log("JTDX потерял управление трансивером. Запуск заблокирован.");
            catConfirmed = false;
            if (remote != null && remote.Owned)
                EndRemoteRun("Нет CAT в JTDX. Сеанс остановлен.",true);
            else if (startingWithHistory || engine.Armed)
            {
                ++historyStartRequest;
                startingWithHistory = false;
                StopTraced("Нет CAT в JTDX. Сеанс остановлен.",true);
            }
        }

        void CatResponse(QtPacket packet)
        {
            if (cat == null) return;
            long now = icomClock.ElapsedMilliseconds;
            bool wasGreen = cat.Native(now);
            cat.Reply(packet,now);
            if (wasGreen && !cat.Native(now) && packet.CatState == 0x82) CatFault();
            if (!wasGreen && cat.Native(now))
            {
                catReadAfter = 0;
                replayWanted = true;
            }
        }

        void CatTick(long now)
        {
            if (localStandby || powerBusy) return;
            CatRecovery check = cat;
            if (check == null || check.Sleeping || !RemoteConnected() || !nativeStatusSeen) return;
            bool idle = !engine.Armed && !startingWithHistory && !closeWhenDone && !PossibleTx &&
                !usbRunning && !correctingDial && remotePending == null && (remote == null || !remote.Owned);
            if (check.Due(now))
            {
                if (++catRequest == 0) ++catRequest;
                byte[] packet = check.Poll(schema,catRequest,now,idle && !CatNative && !VerifyingRx &&
                    (usb==null || !usb.AwaitingLink));
                if (packet[20] == 0x41)
                {
                    Log("IC-7300 на приёме. " + CatRecovery.RetryMessage(check.Attempts));
                    replayWanted = true;
                }
                Send(packet);
            }
            if (!check.Exhausted(now)) catLimitLogged=false;
            else if (!catLimitLogged)
            {
                catLimitLogged=true;
                Log(repair!=null ? "JTDX пока не восстановил CAT. После паузы и нового подтверждения приёма повторю попытки." :
                    "Три попытки восстановления CAT в JTDX не дали результата. Запуск заблокирован. Проверьте OmniRig и нажмите «Повторить» в JTDX.");
            }
            if (!idle && !engine.Paused) return;
            if (CanStartRadio && !catConfirmed)
            {
                catConfirmed = true;
                check.Confirmed();
                Log("CAT в JTDX подтверждён. IC-7300 на приёме, частота " + check.Hertz + " Гц.");
            }
            // Share the remote and USB readers. Supplement them only when their
            // next poll would delay recovery, or for a local-only installation.
            if (repair!=null || catReading || rigReading || usbReading || UsbBusy || correctingDial || PossibleTx ||
                remotePending != null || now < catReadAfter || !check.NeedsRead(now,(long)engine.Status.Frequency)) return;
            catReadAfter = now+2200;
            catReading = true;
            int epoch = check.Epoch;
            var lane=channel;
            IcomWorker(delegate {
                RigSnapshot proof = null;
                try
                {
                    Func<bool> valid = () => !lane.Retired && check == cat && epoch == check.Epoch && icomClock.ElapsedMilliseconds-now < 5000;
                    using (lane.Enter(icomClock))
                        if (valid() && JtdxOutputRig()) proof = new RemoteOmniRig().Execute("read",0,0,100,valid);
                }
                catch (Exception) { }
                IcomReturn(delegate {
                    if (lane.Retired) return;
                    catReading = false;
                    if (check == cat && icomClock.ElapsedMilliseconds-now < 5500)
                        check.Radio(epoch,now,proof);
                });
            });
        }
    }
}
