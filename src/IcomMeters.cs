using System;
using System.Globalization;

namespace JtdxAutoCq
{
    // One read, bracketed by actual IC-7300 PTT state. -1 means unavailable.
    internal sealed class MeterFrame
    {
        internal bool Tx;
        internal int Hertz, Setting=-1;
        internal TunerState Tuner;
        internal string Mode, Filter;
        internal int Signal=-1, Ovf=-1, Po=-1, Swr=-1, Alc=-1, Comp=-1, Vd=-1, Id=-1;
    }

    internal static class IcomMeters
    {
        internal static bool Allowed(string command,int size)
        {
            switch (command)
            {
                case "03": return size==6;
                case "2600": return size==5;
                case "1C00": case "1C01": case "1507": return size==3;
                case "140A": case "1502": case "1511": case "1512": case "1513":
                case "1514": case "1515": case "1516": return size==4;
                default: return false;
            }
        }

        static int Value(Func<string,int,string> ask,string command)
        {
            string body=ask(command,4);
            int raw;
            if (body==null || body.Length!=8 || !body.StartsWith(command,StringComparison.Ordinal) ||
                !Int32.TryParse(body.Substring(4),NumberStyles.None,CultureInfo.InvariantCulture,out raw) || raw>255)
                throw new InvalidOperationException();
            return raw;
        }

        // A PTT + frequency reply proves recent CI-V activity only. It cannot
        // replace a complete protection sample or confirm RX for a reset.
        internal static MeterFrame Read(Func<string,int,string> ask,bool details=true,
            Action<bool,int> contact=null,Action<MeterFrame> protection=null)
        {
            string ptt=ask("1C00",3);
            if (ptt!="1C0000" && ptt!="1C0001") return null;
            var f=new MeterFrame { Tx=ptt=="1C0001", Hertz=Icom7300.ReadFrequency(ask) };
            if (f.Hertz<=0) return null;
            if (contact!=null) contact(f.Tx,f.Hertz);
            if (f.Tx)
            {
                f.Po=Value(ask,"1511");
                if (f.Po>0) f.Swr=Value(ask,"1512");
            }
            string mode=ask("2600",5);
            if (mode==null || mode.Length!=10 || !mode.StartsWith("2600",StringComparison.Ordinal) ||
                (mode.Substring(6,2)!="00" && mode.Substring(6,2)!="01") ||
                mode[8]!='0' || mode[9]<'1' || mode[9]>'3') return null;
            switch (mode.Substring(4,2))
            {
                case "00": f.Mode="LSB"; break;
                case "01": f.Mode="USB"; break;
                case "02": f.Mode="AM"; break;
                case "03": f.Mode="CW"; break;
                case "04": f.Mode="RTTY"; break;
                case "05": f.Mode="FM"; break;
                case "07": f.Mode="CW-R"; break;
                case "08": f.Mode="RTTY-R"; break;
                default: return null;
            }
            if (mode[7]=='1') f.Mode+="-D";
            f.Filter="FIL"+mode[9];
            if (ask("1C00",3)!=ptt) return null;
            // Report the checked sample before optional reads, and also
            // before a short poll can block in COM unsubscription/release.
            if (protection!=null) protection(f);
            if (!details) return f;
            var full=new MeterFrame { Tx=f.Tx,Hertz=f.Hertz,Mode=f.Mode,Filter=f.Filter,
                Po=f.Po,Swr=f.Swr,Setting=Icom7300.ReadPower(ask) };
            if (f.Tx)
            {
                full.Alc=Value(ask,"1513");
                full.Comp=Value(ask,"1514");
            }
            else
            {
                full.Signal=Value(ask,"1502");
                string ovf=ask("1507",3);
                full.Ovf=ovf=="150701" ? 1 : ovf=="150700" ? 0 : -1;
            }
            full.Vd=Value(ask,"1515");
            full.Id=Value(ask,"1516");
            return ask("1C00",3)==ptt ? full : null;
        }

        // IC-7300 full manual, CI-V command 15. Intermediate Po points
        // follow Hamlib's IC-7300 meter curve. These are scale readings.
        static double Scale(int raw,params double[] points)
        {
            if (raw<0) return -1;
            for (int i=2;i<points.Length;i+=2)
                if (raw<=points[i]) return points[i-1]+(points[i+1]-points[i-1])*
                    (raw-points[i-2])/(points[i]-points[i-2]);
            return points[points.Length-1];
        }
        internal static double Power(int n) { return Scale(n,0,0,21,5,43,10,65,15,83,20,95,25,105,30,114,35,124,40,143,50,183,75,213,100,255,120); }
        internal static double Ratio(int n) { return Scale(n,0,1,48,1.5,80,2,120,3); }
        internal static double Volts(int n) { return Scale(n,0,0,13,10,241,16); }
        internal static double Amps(int n) { return Scale(n,0,0,97,10,146,15,241,25); }
        internal static double Compression(int n) { return Scale(n,0,0,130,15,241,30); }
        internal static double Alc(int n) { return n<0 ? -1 : n*100.0/120; }
        internal static double Strength(int n) { return Scale(n,0,0,10,1,30,3,60,5,90,7,120,9,241,19); }

        internal static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
        internal static string RatioText(int raw)
        { return raw<0 ? "—" : raw>120 ? ">3,0" : Ratio(raw).ToString("0.00",Ru); }
        internal static string PowerText(int raw)
        { return raw<0 ? "—" : raw>0 && Power(raw)<1 ? "<1 %" : Power(raw).ToString("0",Ru)+" %"; }
    }

    public sealed class MeterLimits
    {
        public bool StopTx=true;
        public int SwrTenths=20, LowPo=0, DelayMs=2000;
        internal double Swr { get { return SwrTenths/10.0; } }

        internal static MeterLimits Validated(MeterLimits value)
        {
            if (value==null || value.SwrTenths<11 || value.SwrTenths>30 || value.LowPo<0 ||
                value.LowPo>99 || value.DelayMs<1000 || value.DelayMs>4000 || value.DelayMs%100!=0)
                return new MeterLimits();
            return value;
        }

        internal bool High(int raw) { return raw>=0 && IcomMeters.Ratio(raw)>=Swr; }
        internal bool Low(int raw) { return raw>=0 && IcomMeters.Power(raw)<=LowPo; }
        internal string Summary()
        {
            return "КСВ ≥ "+Swr.ToString("0.0",IcomMeters.Ru)+"   ·   Po ≤ "+LowPo+" % в течение "+
                (DelayMs/1000.0).ToString("0.#",IcomMeters.Ru)+" с";
        }
    }

    internal sealed class MeterHistory
    {
        internal const int StaleMs=3000;
        internal const int RetryWindowMs=1000;
        long contactAt=-1;
        bool contactTx, unconfirmedTx;
        int contactHz;
        internal bool Checking;

        internal bool Contact(long sample,bool tx,int hz)
        {
            if (sample<=Last || sample<=contactAt || hz<=0) return false;
            contactAt=sample;
            contactTx=tx;
            if (tx) unconfirmedTx=true;
            contactHz=hz;
            return true;
        }

        internal bool RecentContact(long now)
        { return contactAt>Last && contactAt<=now && now-contactAt<RetryWindowMs; }

        // A partial reply never moves Last. Even a stream of valid PTT replies
        // cannot postpone the hard deadline for actual Po and SWR measurements.
        internal bool MayRetry(long now,bool transmitting,long dial)
        {
            return !Locked && Live!=null && now-Last>=StaleMs && now-Last<StaleMs+RetryWindowMs &&
                RecentContact(now) && contactHz==dial && contactTx==transmitting;
        }
        internal MeterLimits Limits=new MeterLimits();
        internal DateTime SampleUtc;
        internal string Trip="";
        internal bool Locked { get { return !String.IsNullOrEmpty(Trip); } }
        internal bool Guarding;
        long tripAt=-1, nextHalt;
        int tripHertz;
        internal bool FreshRx(long now)
        { return !unconfirmedTx && Live!=null && !Live.Tx && Last>tripAt && now>=Last && now-Last<StaleMs; }

        internal bool TripIfNeeded(long now)
        {
            if (Locked || !Guarding || !Limits.StopTx || Live==null || !Live.Tx ||
                active=="" || now<Last || now-Last>=StaleMs) return false;
            Trip=Alert;
            tripAt=now;
            tripHertz=Live.Hertz;
            nextHalt=now+750;
            return true;
        }

        // A dial change is independent of the optional Po and SWR limits.
        // A sample taken before this trip must never authorize a reset.
        internal void TripDial(long now,int hz,string reason)
        {
            if (Locked) return;
            Trip=Alert=reason;
            tripAt=now;
            tripHertz=hz;
            nextHalt=now+750;
        }

        internal bool LinkLost(long now,bool transmitting,int dial,string reason=null)
        {
            if (Locked || !Guarding || !Limits.StopTx || !transmitting && !unconfirmedTx && (Live==null || !Live.Tx))
                return false;
            int hz=Live!=null && Live.Tx ? Live.Hertz : dial;
            Trip=Alert=reason ?? "Пропала связь с IC-7300 во время передачи";
            Disconnect();
            tripAt=now;
            tripHertz=hz;
            nextHalt=now+750;
            return true;
        }

        // Only a new hardware RX sample ends the emergency CAT fallback.
        // Never replay a CAT command after a restart or a long outage.
        internal int EmergencyFrequency(long now)
        {
            return Locked && tripAt>=0 && now-tripAt>=900 && now-tripAt<8000 &&
                Live!=null && Live.Tx && now-Last<StaleMs ? tripHertz : 0;
        }

        internal bool RetryHalt(long now,bool jtdxActive)
        {
            if (!Locked || now<nextHalt || !jtdxActive &&
                (FreshRx(now) || tripAt<0 || now-tripAt>5000)) return false;
            nextHalt=now+(tripAt>=0 && now-tripAt<5000 ? 750 : 2500);
            return true;
        }

        internal bool CanReset(long now,bool jtdxIdle) { return Locked && FreshRx(now) && jtdxIdle; }
        internal void ResetTrip()
        {
            Trip=Alert="";
            tripAt=-1;
            tripHertz=0;
        }

        internal MeterFrame Live;
        internal long Last=-1;
        internal int Peak=-1, Worst=-1, TxHz;
        internal DateTime TxTime;
        internal string Alert="";
        long zeroSince=-1;
        string active="";
        internal bool CanAcknowledge { get { return !Locked && active=="" && Alert!=""; } }
        internal void InterruptLowPower() { zeroSince=-1; }

        internal bool Expire(long now)
        {
            if (Live==null || now-Last<StaleMs) return false;
            Disconnect();
            return true;
        }

        internal void Disconnect()
        {
            Live=null;
            Checking=false;
            contactAt=-1;
            unconfirmedTx=false;
            tripHertz=0;
            zeroSince=-1;
            active="";
        }

        internal void Acknowledge()
        {
            if (CanAcknowledge) Alert="";
        }

        // Use the time of the request, never the time a delayed callback arrived.
        internal string Accept(MeterFrame f,long sample,long now,DateTime utc)
        {
            if (f==null || sample<=Last || sample>now || now-sample>=StaleMs) return "";
            bool continued=Live!=null && Live.Tx && f.Tx && Live.Hertz==f.Hertz &&
                Live.Mode==f.Mode && sample-Last<StaleMs;
            if (!continued) { active=""; zeroSince=-1; }
            Live=f;
            Checking=false;
            if (sample>=contactAt) unconfirmedTx=false;
            Last=sample;
            SampleUtc=utc;
            if (!f.Tx) { tripHertz=0; return ""; }
            if (!continued) { Peak=Worst=-1; TxTime=utc; TxHz=f.Hertz; }
            Peak=Math.Max(Peak,f.Po);
            if (f.Po>0) Worst=Math.Max(Worst,f.Swr);
            if (!Limits.Low(f.Po) || (f.Mode!="USB-D" && f.Mode!="LSB-D")) zeroSince=-1;
            else if (zeroSince<0) zeroSince=sample;
            string previous=active;
            active=f.Po>0 && Limits.High(f.Swr) ? "swr" :
                zeroSince>=0 && sample-zeroSince>=Limits.DelayMs ? "low" : "";
            if (active=="" || active==previous) return "";
            Alert=utc.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" UTC   "+
                (active=="swr" ? "КСВ "+IcomMeters.RatioText(f.Swr)+"   ≥   "+Limits.Swr.ToString("0.0",IcomMeters.Ru) :
                "Po "+IcomMeters.PowerText(f.Po)+"   ≤   "+Limits.LowPo+" %   ·   "+
                (Limits.DelayMs/1000.0).ToString("0.#",IcomMeters.Ru)+" с");
            return Alert;
        }
    }
}
