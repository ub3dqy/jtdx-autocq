using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace JtdxAutoCq
{
    internal static class DialFrequency
    {
        const string Timestamp=@"^\d{8}_\d{6}(?:\.\d{3})?(?:\(\d+\))?\s+";
        static readonly Regex Release=new Regex(Timestamp+
            @"handle_transceiver_update PTT Off Split Off s\.frequency:(\d{1,10})\s+s\.tx_frequency:\d+\s*$",
            RegexOptions.CultureInvariant);
        static readonly Regex Transmit=new Regex(Timestamp+
            @"(?:JTDX v\S+\s+)?(?:Transmitting|Retransmitting)\s+(\d{1,4}(?:[.,]\d{1,6})?)\s+MHz\s+\+\s+\d+Hz\s+FT[48]:",
            RegexOptions.CultureInvariant);
        const string SelectBand="Band changed from bandComboBox, frequency:";
        static readonly Regex Selected=new Regex(Timestamp+SelectBand+@"\s*(\d{1,10})\s*$",RegexOptions.CultureInvariant);

        internal static bool BandRequest(string line,out int hz)
        {
            hz=0;
            if (line.IndexOf(SelectBand,StringComparison.Ordinal)<0) return false;
            var m=Selected.Match(line);
            return m.Success && Int32.TryParse(m.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out hz) && hz>0;
        }

        internal static bool PttOff(string line,out int hz)
        {
            hz=0;
            if (line.IndexOf("PTT Off Split Off s.frequency:",StringComparison.Ordinal)<0) return false;
            var match=Release.Match(line);
            return match.Success && Int32.TryParse(match.Groups[1].Value,NumberStyles.None,
                CultureInfo.InvariantCulture,out hz) && hz>0;
        }

        // RC10 can keep the RX dial in UDP Status after a retune during TX.
        // Read only native log headers. The audio offset and decoded text are not a dial.
        internal static bool FromLog(string line,out int hz,out string source)
        {
            hz=0;
            source=null;
            if (PttOff(line,out hz))
            {
                source="JTDX PTT Off";
                return true;
            }
            if (line.IndexOf("ransmitting ",StringComparison.Ordinal)<0) return false;
            var tx=Transmit.Match(line);
            decimal mhz;
            if (!tx.Success || !Decimal.TryParse(tx.Groups[1].Value.Replace(',','.'),NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out mhz) || mhz<=0 || mhz*1000000m>Int32.MaxValue) return false;
            hz=(int)(mhz*1000000m);
            source="JTDX TX";
            return true;
        }

        internal static string Change(ulong before,ulong after)
        {
            return String.Format(IcomMeters.Ru,"{0:F6} → {1:F6} МГц ({2:+0;-0;0} Гц)",
                before/1000000m,after/1000000m,(decimal)after-before);
        }
    }

    public sealed partial class MainForm
    {
        long dialStartedAt;
        ulong pendingDialHz, lastHardwareHz;

        // The session owns the original frequency, even while paused or during
        // a manual handoff. Outside a session, allow tuning on an idle receiver.
        ulong ProtectedDial
        {
            get
            {
                if (engine.Armed) return engine.SessionFrequency;
                if (startingWithHistory) return pendingDialHz;
                var s=engine.Status;
                return s!=null && (s.TxEnabled || s.Transmitting) ? s.Frequency : 0;
            }
        }

        void CheckDial(ulong hz,string source,long now)
        {
            ulong expected=ProtectedDial;
            if (!meterProfile || meterHistory.Locked || hz==0 || hz>Int32.MaxValue || expected==0 || hz==expected) return;
            string change=DialFrequency.Change(expected,hz);
            meterHistory.TripDial(now,(int)hz,"Частота "+change);
            nextMeter=now;
            LatchStop("Контроль частоты · "+source+" · "+change+". Автомат выключен. Проверяю снятие TX.");
        }

        void ObserveStatusDial(RadioStatus status)
        {
            var old=engine.Status;
            if (old==null || old.Frequency==status.Frequency || status.Frequency==0) return;
            CheckDial(status.Frequency,"JTDX UDP",icomClock.ElapsedMilliseconds);
            if (old.Frequency!=0)
                DiagnosticEvent("Частота · JTDX UDP · "+DialFrequency.Change(old.Frequency,status.Frequency));
        }

        void ObserveNativeDial(string line,DateTime now)
        {
            int hz;
            // The RC10 band selector reports the requested dial, not a radio reply.
            if (DialFrequency.BandRequest(line,out hz))
            {
                DiagnosticEvent("Перестройка · JTDX bandComboBox · выбор "+hz+" Гц · "+line.Substring(0,15)+" UTC");
                return;
            }
            if (ProtectedDial==0 || meterHistory.Locked) return;
            string source;
            if (!DialFrequency.FromLog(line,out hz,out source)) return;
            DateTime? at=AutoCqEngine.RadioTime(line);
            if (!at.HasValue || at.Value>now.AddSeconds(2) ||
                (engine.Armed ? at.Value<engine.SessionStartedAt : at.Value<now.AddSeconds(-3))) return;
            CheckDial((ulong)hz,source,icomClock.ElapsedMilliseconds);
        }

        void ObserveHardwareDial(long sample,long now,bool tx,int hz)
        {
            if (hz<=0) return;
            ulong current=(ulong)hz;
            ulong previous=lastHardwareHz;
            lastHardwareHz=current;
            if (sample>=dialStartedAt) CheckDial(current,tx ? "CI-V TX" : "CI-V RX",now);
            if (previous!=current)
                DiagnosticEvent("Частота · IC-7300 CI-V "+(tx ? "TX" : "RX")+" · "+
                    (previous==0 ? hz+" Гц" : DialFrequency.Change(previous,current))+
                    " · JTDX UDP "+(engine.Status==null ? "—" : engine.Status.Frequency+" Гц"));
        }

        // The 03 response is available before the optional meter reads. Do
        // not wait for Po, SWR or a second PTT reply to act on a different dial.
        void OnMeterContact(long sample,long now,bool tx,int hz)
        {
            if (sample>now || now-sample>=MeterHistory.StaleMs || !meterHistory.Contact(sample,tx,hz)) return;
            ObserveHardwareDial(sample,now,tx,hz);
        }
    }
}
