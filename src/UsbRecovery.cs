using System;

namespace JtdxAutoCq
{
    // All times are monotonic milliseconds. No device I/O in this policy.
    internal sealed class UsbRecovery
    {
        internal string State = "ready";
        internal bool Busy { get { return State=="waiting" || State=="cycling" || State=="checking"; } }
        internal bool Fault { get { return Busy || State=="failed" || State=="blocked" || State=="manual"; } }
        internal bool Suppressed;
        internal long VerifyAfter, VerifyUntil, NextTry;
        int misses, confirmations;
        bool seen, attempted;
        long firstMiss, quietUntil, healthySince = -1;
        internal void Transmit(long now)
        {
            quietUntil = now+195000;
            healthySince = -1;
        }
        internal bool CanCycle(long now)
        {
            return !Suppressed && now>=NextTry && now>=quietUntil && State!="cycling" && State!="checking";
        }
        internal bool NeedsProof(long now) { return Fault || now<quietUntil; }
        internal void Sleep()
        {
            Suppressed=true;
            seen=false;
            confirmations=0;
            State="manual";
            misses=0;
        }
        internal void Cancel()
        {
            attempted=true;
            if (Busy) State="manual";
        }
        internal void Begin(long now)
        {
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
        { attempted=true; State="failed"; confirmations=0; healthySince=-1; }

        internal bool Sample(long now, bool cat, bool verifiedRx, bool clear, bool tx)
        {
            if (tx) Transmit(now);
            if (State=="cycling") return false;
            if (State=="checking" && now>=VerifyUntil) { Fail(); return false; }
            if (cat)
            {
                seen=true;
                misses=0;
                if (verifiedRx && clear)
                {
                    if (State=="checking" && now<VerifyAfter) return false;
                    quietUntil=0;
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
            return clear && !tx && CanCycle(now);
        }
    }

    internal sealed class StartupDial
    {
        int initial;
        long first=-1;
        bool shifted, ended;
        internal StartupDial(int hz) { initial=hz; }
        internal int Baseline { get { return initial; } }
        internal bool Observe(long now,int hz,string mode,bool rx)
        {
            if (ended) return false;
            if (first<0 && (hz<=0 || String.IsNullOrEmpty(mode))) return false;
            if (first<0) first=now;
            if (!rx || now-first>12000 || !RemoteBands.Allowed(mode,RemoteBands.Meters,initial) ||
                (hz!=initial && hz!=initial+55))
                ended=true;
            else if (shifted && hz==initial)
            {
                // OmniRig can publish +55, baseline, +55 in the first second.
                // A later return to the dial frequency ends our startup window.
                if (now-first>1800) ended=true;
                shifted=false;
            }
            else if (hz==initial+55)
            {
                if (!shifted && now-first>3500) { ended=true; return false; }
                shifted=true;
                return true;
            }
            return false;
        }
        internal bool Due(long now)
        { return !ended && shifted && now-first>=4000 && now-first<=12000; }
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
