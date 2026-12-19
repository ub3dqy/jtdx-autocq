using System;
using System.Globalization;

namespace JtdxAutoCq
{
    // One read, bracketed by actual IC-7300 PTT state. -1 means unavailable.
    internal sealed class MeterFrame
    {
        internal bool Tx;
        internal int Hertz, Setting;
        internal string Mode, Filter;
        internal int Signal=-1, Po=-1, Swr=-1, Alc=-1, Comp=-1, Vd=-1, Id=-1;
    }

    internal static class IcomMeters
    {
        internal static bool Allowed(string command,int size)
        {
            switch (command)
            {
                case "03": return size==6;
                case "2600": return size==5;
                case "1C00": return size==3;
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

        internal static MeterFrame Read(Func<string,int,string> ask,bool details=true)
        {
            string ptt=ask("1C00",3);
            if (ptt!="1C0000" && ptt!="1C0001") return null;
            var f=new MeterFrame { Tx=ptt=="1C0001", Hertz=Icom7300.ReadFrequency(ask) };
            if (f.Hertz<=0) return null;
            if (f.Tx)
            {
                f.Po=Value(ask,"1511");
                if (f.Po>0) f.Swr=Value(ask,"1512");
            }
            else f.Signal=Value(ask,"1502");
            f.Setting=Icom7300.ReadPower(ask);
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
            if (details)
            {
                if (f.Tx)
                {
                    f.Alc=Value(ask,"1513");
                    f.Comp=Value(ask,"1514");
                }
                f.Vd=Value(ask,"1515");
                f.Id=Value(ask,"1516");
            }
            return ask("1C00",3)==ptt ? f : null;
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

    internal sealed class MeterHistory
    {
        internal const int StaleMs=3000;
        internal const int ZeroMs=2000;
        internal MeterFrame Live;
        internal long Last=-1;
        internal int Peak=-1, Worst=-1, TxHz;
        internal DateTime TxTime;
        internal string Alert="";
        long zeroSince=-1;
        string active="";
        internal bool CanAcknowledge { get { return active=="" && Alert!=""; } }

        internal bool Expire(long now)
        {
            if (Live==null || now-Last<StaleMs) return false;
            Disconnect();
            return true;
        }

        internal void Disconnect()
        {
            Live=null;
            zeroSince=-1;
            active="";
        }

        internal void Acknowledge()
        {
            if (active=="") Alert="";
        }

        // Use the time of the request, never the time a delayed callback arrived.
        internal string Accept(MeterFrame f,long sample,long now,DateTime utc)
        {
            if (f==null || sample<=Last || sample>now || now-sample>=StaleMs) return "";
            bool continued=Live!=null && Live.Tx && f.Tx && Live.Hertz==f.Hertz &&
                Live.Mode==f.Mode && sample-Last<StaleMs;
            if (!continued) { active=""; zeroSince=-1; }
            Live=f;
            Last=sample;
            if (!f.Tx) return "";
            if (!continued) { Peak=Worst=-1; TxTime=utc; TxHz=f.Hertz; }
            Peak=Math.Max(Peak,f.Po);
            if (f.Po>0) Worst=Math.Max(Worst,f.Swr);
            if (f.Po!=0 || (f.Mode!="USB-D" && f.Mode!="LSB-D")) zeroSince=-1;
            else if (zeroSince<0) zeroSince=sample;
            string previous=active;
            active=f.Po>0 && f.Swr>=80 ? "swr" :
                zeroSince>=0 && sample-zeroSince>=ZeroMs ? "zero" : "";
            if (active=="" || active==previous) return "";
            Alert=utc.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" UTC   "+
                (active=="swr" ? "Высокий КСВ   "+IcomMeters.RatioText(f.Swr) : "Передача без мощности   ·   Po 0 %");
            return Alert;
        }
    }
}
