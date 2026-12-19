using System;

namespace JtdxAutoCq
{
    internal enum LinkAction { Wait, Verify, Cycle }

    // All times are monotonic milliseconds. No device I/O in this policy.
    internal sealed class UsbRecovery
    {
        internal string State = "ready";
        internal const int RetryMs=4000;
        internal bool AwaitingLink { get { return State=="waiting" || State=="blocked"; } }
        internal bool Busy { get { return AwaitingLink || State=="cycling" || State=="checking"; } }
        internal bool Fault { get { return Busy || State=="failed" || State=="manual"; } }
        internal bool Suppressed;
        internal long VerifyAfter, VerifyUntil, NextTry;
        int misses, confirmations;
        bool seen, attempted;
        long firstMiss, quietUntil, healthySince = -1;
        long stalledAt=-1, stalledDeadline;
        // A front-panel observation can expedite one pending repair. It is
        // never a hardware RX sample, a saved preference or a remote command.
        internal const int ConfirmationMs=20000;
        bool linkTrip, localCycle;
        long confirmedAt=-1;
        internal long ConfirmationDeadline { get { return confirmedAt+ConfirmationMs; } }
        internal bool LocalPending(long now)
        { return AwaitingLink && confirmedAt>=0 && now>=confirmedAt && now<ConfirmationDeadline && now<quietUntil; }
        internal bool CanConfirm(long now)
        {
            return linkTrip && seen && !attempted && !Suppressed && AwaitingLink && !LocalPending(now) &&
                now>=NextTry && now<quietUntil && !Expired(now);
        }
        internal bool ConfirmAtRadio(long now)
        {
            if (!CanConfirm(now)) return false;
            confirmedAt=now;
            return true;
        }
        internal void RevokeConfirmation() { confirmedAt=-1; }
        internal bool CanRecover(long now,long statusAt)
        {
            if (CanCycle(now)) return true;
            return LocalPending(now) && !Suppressed && !attempted && now>=NextTry &&
                statusAt>confirmedAt && statusAt<=now && now-statusAt<5000;
        }
        internal bool Stalled { get { return stalledAt>=0; } }
        internal int QuietSeconds(long now)
        { return (int)(Math.Max(0,quietUntil-now)+999)/1000; }
        internal void Transmit(long now,bool lostLink=false)
        {
            if (lostLink)
            {
                // LinkLost only latches for a new TX after the previous alarm
                // was acknowledged. A fresh trip following verified recovery
                // must not inherit the spent reset of the previous incident.
                if (State=="recovered" && !Suppressed)
                {
                    attempted=false;
                    misses=confirmations=0;
                }
                linkTrip=true;
            }
            RevokeConfirmation();
            localCycle=false;
            quietUntil = now+195000;
            healthySince = -1;
        }
        internal bool CanCycle(long now)
        {
            return !Suppressed && now>=NextTry && now>=quietUntil && State!="cycling" && State!="checking";
        }
        internal bool CanRebind(long now)
        { return State=="checking" && !Suppressed && (now>=quietUntil || localCycle) && now<VerifyUntil; }
        internal bool NeedsProof(long now) { return Fault || attempted || now<quietUntil; }
        // A blocked COM call cannot supply the normal three offline samples.
        // Only a previously working session may recover without asking COM.
        internal bool WaitForStalledRig(long now)
        {
            if (Stalled || Suppressed || attempted || !seen || State=="cycling" || State=="checking") return false;
            stalledAt=now;
            stalledDeadline=Math.Max(now,quietUntil)+45000;
            State="waiting";
            confirmations=misses=0;
            healthySince=-1;
            return true;
        }
        internal bool FreshRx(long now,long statusAt,bool rx)
        {
            return Stalled && State=="waiting" && !attempted && now<stalledDeadline &&
                now-stalledAt>=2000 && rx && statusAt>stalledAt && statusAt<=now &&
                now-statusAt<5000 && CanRecover(now,statusAt);
        }
        internal bool Expired(long now) { return Stalled && now>=stalledDeadline; }
        internal void ProbeReturned()
        {
            if (!Stalled) return;
            stalledAt=-1;
            State="blocked";
        }
        // A missing COM reply says nothing about either PTT or port ownership.
        // Keep polling. Only three consecutive, explicit offline replies may
        // authorize a final check for the single USB cycle.
        internal void WaitForLink(bool readOnly)
        {
            if (Suppressed || State=="manual" || State=="failed" || State=="cycling" || State=="checking") return;
            if (readOnly) { attempted=true; RevokeConfirmation(); }
            stalledAt=-1;
            State="blocked";
            confirmations=misses=0;
            healthySince=-1;
        }
        internal LinkAction Returning(long now,int status,bool hardwareRx,bool jtdxRx,long statusAt)
        {
            if (!AwaitingLink || Stalled || Suppressed) return LinkAction.Wait;
            if (status==5) Transmit(now);
            if (status==4 && hardwareRx && jtdxRx && statusAt>=0 && statusAt<=now && now-statusAt<35000)
                return LinkAction.Verify;
            if (status!=3)
            {
                WaitForLink(false);
                return LinkAction.Wait;
            }
            bool fresh=jtdxRx && statusAt>=0 && statusAt<=now && now-statusAt<5000;
            return Sample(now,false,false,fresh,false,statusAt) ? LinkAction.Cycle : LinkAction.Wait;
        }
        internal static string RetryReason(int status)
        {
            switch (status)
            {
                case 1: return "OmniRig пока не готов.";
                case 2: return "OmniRig не открыл COM-порт.";
                case 3: return "IC-7300 пока не отвечает.";
                case 4: return "Жду подтверждения приёма от IC-7300 и JTDX.";
                case 5: return "Возможна передача! Проверьте TX на аппарате.";
                default: return "Нет достоверного ответа OmniRig.";
            }
        }
        internal static string RetryNote(int status,int seconds)
        {
            return RetryReason(status)+" Повторю проверку через 4 с."+
                (seconds>0 ? "\r\nПауза после TX ещё "+seconds+" с. Для отмены нажмите «СТОП»." :
                 "\r\nАвтомат выключен. Для отмены нажмите «СТОП».");
        }
        internal void Sleep()
        {
            ClearLocal();
            stalledAt=-1;
            Suppressed=true;
            seen=false;
            confirmations=0;
            State="manual";
            misses=0;
        }
        internal void Cancel()
        {
            ClearLocal();
            stalledAt=-1;
            attempted=true;
            if (Busy || State=="blocked") State="manual";
        }
        void ClearLocal()
        {
            linkTrip=localCycle=false;
            RevokeConfirmation();
        }
        internal void Begin(long now,bool local=false)
        {
            localCycle=local && LocalPending(now);
            linkTrip=false;
            RevokeConfirmation();
            stalledAt=-1;
            attempted=true;
            NextTry=now+60000;
            healthySince=-1;
            State="cycling";
            confirmations=0;
            misses=0;
        }
        internal void Checking(long now)
        {
            State="checking";
            VerifyAfter=now+2500;
            VerifyUntil=now+45000;
        }
        internal void Fail()
        { ClearLocal(); stalledAt=-1; attempted=true; State="failed"; confirmations=0; healthySince=-1; }

        internal bool Sample(long now, bool cat, bool verifiedRx, bool clear, bool tx,long statusAt=-1)
        {
            if (tx) Transmit(now);
            if (State=="cycling" || Stalled) return false;
            if (State=="checking" && now>=VerifyUntil) { Fail(); return false; }
            if (cat)
            {
                seen=true;
                misses=0;
                if (verifiedRx && clear)
                {
                    if (State=="checking" && now<VerifyAfter) return false;
                    quietUntil=0;
                    ClearLocal();
                    Suppressed=false;
                    if (++confirmations>=2 && Fault)
                    {
                        State="recovered";
                        healthySince=now;
                    }
                    if (healthySince<0) healthySince=now;
                    if (now-healthySince>=60000) attempted=false;
                }
                else
                {
                    confirmations=0;
                    healthySince=-1;
                    if (State=="waiting" && !attempted) State="ready";
                }
                return false;
            }
            confirmations=0;
            healthySince=-1;
            if (State=="checking" || !seen || Suppressed || attempted) return false;
            if (++misses==1) firstMiss=now;
            if (misses<3 || now-firstMiss<8000) return false;
            State=tx ? "blocked" : "waiting";
            return clear && !tx && CanRecover(now,statusAt);
        }
    }

    internal sealed class StartupDial
    {
        internal const int ProbeHz=55;
        long first=-1;
        bool shifted, ended, probeClosed;
        internal StartupDial(int hz) { Baseline=hz; }
        internal static bool Standard(int hz)
        {
            return RemoteBands.Allowed("FT8",RemoteBands.Meters,hz) ||
                RemoteBands.Allowed("FT4",RemoteBands.Meters,hz);
        }
        internal static StartupDial Capture(RigSnapshot radio)
        {
            if (radio==null || !radio.Online || !radio.Receive || !radio.UsbSimplex) return null;
            int hz=radio.Hertz;
            if (Standard(hz)) return new StartupDial(hz);
            // JTDX may have left its +55 Hz probe on the radio in the previous session.
            // Keep the observed frequency separate from the exact FT8/FT4 target.
            if (hz>ProbeHz && Standard(hz-ProbeHz)) return new StartupDial(hz-ProbeHz) { shifted=true };
            return null;
        }
        internal int Baseline { get; private set; }
        internal int Expected { get { return shifted ? Baseline+ProbeHz : Baseline; } }
        internal bool Ended { get { return ended; } }
        internal bool Observe(long now,int hz,string mode,bool rx)
        {
            if (ended) return false;
            if (!rx) { ended=true; return false; }
            if (first<0 && (hz<=0 || String.IsNullOrEmpty(mode))) return false;
            if (first<0) first=now;
            if (now-first>12000 || !RemoteBands.Allowed(mode,RemoteBands.Meters,Baseline) ||
                (hz!=Baseline && hz!=Baseline+ProbeHz))
                ended=true;
            else if (shifted && hz==Baseline)
            {
                // OmniRig can publish +55, baseline, +55 in the first second.
                // A return to the original dial still needs the filter check.
                // Do not accept another shift after a late return.
                if (now-first>1800) probeClosed=true;
                shifted=false;
            }
            else if (hz==Baseline+ProbeHz)
            {
                if (probeClosed || !shifted && now-first>3500) { ended=true; return false; }
                shifted=true;
                return true;
            }
            return false;
        }
        internal bool Due(long now)
        { return !ended && first>=0 && now-first>=4000 && now-first<=12000; }

        internal static string Summary(int from,int dial)
        {
            var ru=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
            return "При запуске JTDX подтверждены USB-D, FIL1 и полоса 3,2 кГц. " +
                (from==dial ? "Частота " : "Частота возвращена с "+from.ToString("N0",ru)+" на ")+
                dial.ToString("N0",ru)+" Гц.";
        }
    }

    internal static class JtdxOutput
    {
        internal static bool Compatible(IniFile ini)
        {
            return ini.Get("Configuration","Rig","")=="OmniRig Rig 1" &&
                ini.Get("Configuration","SoundOutName","").IndexOf("USB Audio CODEC",StringComparison.OrdinalIgnoreCase)>=0 &&
                ini.Get("Configuration","pwrBandTxMemory","false")=="false" &&
                ini.Get("Configuration","pwrBandTuneMemory","false")=="false";
        }
        internal static bool Apply(IniFile ini,int tenths)
        {
            if (tenths < -450 || tenths>0 || !Compatible(ini)) return false;
            ini.Put("Common","OutAttenuation",(450+tenths).ToString(System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
    }
}
