using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;

namespace JtdxAutoCq
{
    public sealed class CqStation
    {
        public string Call;
        public DecodedMessage Decode;
        public DateTime HeardUtc, LastAttemptUtc, NextTryUtc, LastActivityUtc;
        public DateTime MonitorRetryUntilUtc;
        internal long? UnansweredSlot;
        internal bool AlreadyTried { get { return HeardUtc <= LastAttemptUtc; } }
        internal void ClearPause()
        {
            NextTryUtc = MonitorRetryUntilUtc = DateTime.MinValue;
            UnansweredSlot = null;
        }
        public bool Available, Worked, Busy;
        public string Activity, Signoff;
    }

    public sealed class HeardCqList
    {
        readonly List<CqStation> rows = new List<CqStation>();
        readonly HashSet<string> worked = new HashSet<string>();
        sealed class SignoffReplay { public DecodedMessage Decode; public DateTime HeardUtc; }
        readonly Dictionary<string,SignoffReplay> signoffReplays = new Dictionary<string,SignoffReplay>();
        sealed class HeardLocator { public string Grid; public DateTime HeardUtc; }
        readonly Dictionary<string, HeardLocator> locators = new Dictionary<string, HeardLocator>();
        // JTDX can split a multi-station decode into a sign-off and a report,
        // then replay just the sign-off. Remember the report even if the
        // sender has no row yet. Replaying a window must not erase it.
        readonly Dictionary<string, long> foreignReports = new Dictionary<string, long>();
        string context;
        public Action Changed = delegate { };
        public ReadOnlyCollection<CqStation> Rows { get { return rows.AsReadOnly(); } }
        public void SetContext(RadioStatus status)
        {
            string next = status.Frequency + "/" + status.Mode + "/" + Callsign.Clean(status.DeCall);
            if (next == context) return;
            rows.Clear(); worked.Clear(); signoffReplays.Clear(); locators.Clear(); foreignReports.Clear(); context = next; Changed();
        }
        static long Slot(DateTime time, string mode)
        {
            long duration = TimeSpan.TicksPerMillisecond * (mode == "FT4" ? 7500 : 15000);
            return (time.Ticks + TimeSpan.TicksPerMillisecond * 500) / duration;
        }
        internal void OtherReport(string sender, DateTime time, string mode)
        {
            long slot = Slot(time, mode), previous;
            if (foreignReports.TryGetValue(sender, out previous) && previous >= slot) return;
            foreignReports[sender] = slot;
            if (foreignReports.Count > 512)
                foreignReports.Remove(foreignReports.OrderBy(pair => pair.Value).First().Key);
            var row = Find(sender);
            if (row == null) return;
            // A native counter stop can be read before the matching UDP decode.
            // A report from any later period must leave a real timeout intact.
            if (row.UnansweredSlot == slot) row.ClearPause();
            if (Slot(row.LastActivityUtc, mode) > slot) return;
            row.Busy = true;
            row.Activity = CallerQueue.Busy;
            if (time > row.LastActivityUtc) row.LastActivityUtc = time;
            Changed();
        }
        bool ReportBlocks(string call, DateTime time, string mode)
        {
            long report;
            return foreignReports.TryGetValue(call, out report) && report >= Slot(time, mode);
        }
        internal bool AnsweredAnother(string call, long slot)
        {
            long report;
            return foreignReports.TryGetValue(call, out report) && report == slot;
        }
        public void Invalidate()
        { foreach(CqStation row in rows)row.Available=false; locators.Clear(); Changed(); }
        public void InvalidateCall(string call)
        {CqStation row=Find(call);if(row==null)return;row.Available=false;Changed();}
        public void Observe(DecodedMessage decode, RadioStatus status, DateTime now)
        { Observe(decode, status, now, true); }

        public void Observe(DecodedMessage decode, RadioStatus status, DateTime now, bool visible)
        {
            if(status==null || decode==null || decode.OffAir || (status.Mode!="FT8" && status.Mode!="FT4"))return;
            if((status.Mode=="FT8" && decode.Mode!="~") || (status.Mode=="FT4" && decode.Mode!=":" && decode.Mode!="+"))return;
            string[] words = MessageWords(decode);
            DateTime time=decode.UtcTime(now);
            if(time>now.AddSeconds(2) || (now-time).TotalSeconds>120)return;
            if (words.Length < 2) return;
            // rc10 replayDecodes cuts at the first space at/after column 35.
            // For two long calls this drops the final 73/RRR/RR73. Require an
            // actual visible replay and match its complete original UDP decode.
            string replayKey=time.Ticks+"/"+decode.Mode+"/"+decode.DeltaFrequency+"/"+decode.Snr+"/"+words[0]+"/"+words[1];
            foreach(string key in signoffReplays.Where(item=>now-item.Value.HeardUtc>TimeSpan.FromSeconds(120)).Select(item=>item.Key).ToArray())signoffReplays.Remove(key);
            if(visible && words.Length==2)
            {
                SignoffReplay complete;
                if(signoffReplays.TryGetValue(replayKey,out complete) && Math.Abs(complete.Decode.DeltaTime-decode.DeltaTime)<0.06)
                {decode=decode.Copy();decode.Message=complete.Decode.Message;words=MessageWords(decode);}
            }
            string own = Callsign.Clean(status.DeCall);
            bool generalCall = IsGeneralCall(words);
            int sender = 1;
            string call = null;
            if (generalCall) call = GeneralCaller(words, out sender);
            else if (words.Length >= 3)
            {
                call = Callsign.Parse(words[1]);
            }
            if (call == null || Callsign.BaseCall(call) == Callsign.BaseCall(own)) return;
            string locator = !decode.LowConfidence && sender + 1 < words.Length ? AwardLocator.Full(words[sender + 1]) : null;
            HeardLocator previous;
            if (locator != null && (!locators.TryGetValue(call, out previous) || time >= previous.HeardUtc))
            {
                locators[call] = new HeardLocator { Grid = locator, HeardUtc = time };
                if (locators.Count > 220) locators.Remove(locators.OrderBy(item => item.Value.HeardUtc).First().Key);
            }
            if (generalCall && !visible) return;

            string recipient = Callsign.Clean(words[0]);
            string ownBase = Callsign.BaseCall(own);
            string recipientBase = Callsign.BaseCall(recipient);
            bool thirdParty = recipientBase != ownBase && Callsign.BaseCall(call) != ownBase && recipient != call
                && (words[0] == "<...>" || Callsign.Parse(recipient) != null);
            string signoff = !generalCall && thirdParty && words.Length == 3
                && (words[2] == "73" || words[2] == "RRR" || words[2] == "RR73") ? words[2] : null;
            if (!generalCall && thirdParty && !decode.LowConfidence && words.Length == 3
                && AutoCqEngine.IsReport(words[2]))
                OtherReport(call, time, status.Mode);
            if(signoff!=null)
            {
                signoffReplays[replayKey]=new SignoffReplay{Decode=decode.Copy(),HeardUtc=time};
                if(signoffReplays.Count>200)signoffReplays.Remove(signoffReplays.OrderBy(item=>item.Value.HeardUtc).First().Key);
            }
            CqStation row = Find(call);
            if (signoff != null && !visible)
            {
                if (row != null && time > row.LastActivityUtc)
                {
                    row.Busy = true;
                    row.LastActivityUtc = time;
                    row.Activity = "Ждёт появления " + signoff + " в левом окне";
                    Changed();
                }
                return;
            }
            if (row == null && !generalCall && signoff == null) return;
            if (row == null)
            {
                row = new CqStation { Call = call, Worked = worked.Contains(call) };
                rows.Add(row);
            }
            if (row.LastActivityUtc > time) return;
            if (!generalCall && signoff == null)
            {
                row.Busy = true;
                row.LastActivityUtc = time;
                row.Activity = recipient == own ? "Вызывает вас" : CallerQueue.Busy;
            }
            else
            {
                row.Available = true;
                row.Decode = decode.Copy();
                row.HeardUtc = row.LastActivityUtc = time;
                row.Signoff = signoff;
                row.Busy = ReportBlocks(call, time, status.Mode);
                row.Activity = row.Busy ? CallerQueue.Busy : null;
            }
            if (rows.Count > 200) rows.Remove(rows.OrderBy(r => r.HeardUtc).First());
            Changed();
        }

        internal static bool IsGeneralCall(string[] words)
        { return words[0] == "CQ" || words[0] == "CQDX" || words[0] == "QRZ"; }

        internal static string GeneralCaller(string[] words, out int sender)
        {
            for (sender = 1; sender < words.Length && sender < 4; sender++)
            {
                if (Regex.IsMatch(words[sender], @"^[A-R]{2}\d{2}(?:[A-X]{2})?$")) continue;
                string call = Callsign.Parse(words[sender]);
                if (call != null) return call;
            }
            return null;
        }

        static readonly char[] DecodeAnnotations = { '^', '*', '?', 'a' };

        static string[] MessageWords(DecodedMessage decode)
        {
            return (decode.Message ?? "").TrimEnd().TrimEnd(DecodeAnnotations).ToUpperInvariant()
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public CqStation Find(string call)
        {
            string key = Callsign.Clean(call);
            return rows.FirstOrDefault(r => r.Call == key);
        }

        internal string LocatorFor(string call, DateTime now)
        {
            HeardLocator heard;
            return locators.TryGetValue(call, out heard) && heard.HeardUtc <= now.AddSeconds(2)
                && now - heard.HeardUtc <= TimeSpan.FromMinutes(2) ? heard.Grid : null;
        }
        public bool Fresh(CqStation row,DateTime now)
        {
            if (row == null || !row.Available || row.Busy || row.Decode == null || row.HeardUtc > now.AddSeconds(2)) return false;
            // A sign-off points to the next opportunity to call. An older
            // sign-off is no substitute for a recent CQ from that station.
            double age = row.Signoff == null ? 120 : row.Decode.Mode == "~" ? 30.5 : 15.5;
            return now - row.HeardUtc <= TimeSpan.FromSeconds(age);
        }
        public bool CanTry(CqStation row, DateTime now, bool allowWorked = false)
        { return Fresh(row, now) && !row.AlreadyTried && (allowWorked || !row.Worked) && now >= row.NextTryUtc; }

        public CqStation Next(DateTime now, Predicate<string> canCall = null, bool includeSignoffs = false,
            Predicate<CqStation> eligible = null, bool allowWorked = false, Func<CqStation, int> priority = null)
        {
            // A recent CQ is more likely to remain actionable in JTDX and to
            // describe a station still calling. Keep the caller FIFO separate.
            return rows.Where(r=>CanTry(r, now, allowWorked) && (includeSignoffs || r.Signoff == null)
                    && (canCall == null || canCall(r.Call)) && (eligible == null || eligible(r)))
                .OrderByDescending(r=>priority == null ? 0 : priority(r)).ThenByDescending(r=>r.HeardUtc)
                .ThenBy(r=>r.LastAttemptUtc).FirstOrDefault();
        }
        public void Attempt(string call, DateTime now)
        {
            CqStation row = Find(call);
            if (row == null) return;
            // Consume this decode even if JTDX replays it or rejects the call before TX.
            row.LastAttemptUtc = row.HeardUtc > now ? row.HeardUtc : now;
            row.ClearPause();
            Changed();
        }
        public void Failed(string call, DateTime now, bool monitoring = false, long? replySlot = null)
        {
            CqStation row = Find(call);
            if (row == null) return;
            row.NextTryUtc = now.AddMinutes(5);
            row.MonitorRetryUntilUtc = monitoring ? row.NextTryUtc : DateTime.MinValue;
            row.UnansweredSlot = replySlot;
            Changed();
        }
        public IEnumerable<CqStation> MonitorTimeouts(DateTime now)
        {return rows.Where(row=>row.MonitorRetryUntilUtc>now).OrderBy(row=>row.MonitorRetryUntilUtc);}
        public void ClearMonitorTimeouts()
        {
            foreach(CqStation row in rows.Where(row=>row.MonitorRetryUntilUtc!=DateTime.MinValue))
                row.ClearPause();
            Changed();
        }
        public void Complete(string call)
        {call=Callsign.Clean(call);worked.Add(call);CqStation row=Find(call);if(row==null)return;row.Worked=true;row.ClearPause();Changed();}
        public void Retry(string call)
        {CqStation row=Find(call);if(row==null)return;worked.Remove(row.Call);row.ClearPause();row.LastAttemptUtc=DateTime.MinValue;row.Worked=false;Changed();}
        public string State(CqStation row,DateTime now)
        {
            if(row.Worked)return "Связь записана";
            if(row.Busy)return row.Activity;
            if(!Fresh(row,now))return row.Signoff == null ? "Нет свежего CQ" : "Нет свежего " + row.Signoff;
            if(now<row.NextTryUtc)return "Повтор после "+row.NextTryUtc.ToLocalTime().ToString("HH:mm:ss");
            if(row.AlreadyTried)return "Жду новое сообщение";
            return "Можно вызвать";
        }
    }
}
