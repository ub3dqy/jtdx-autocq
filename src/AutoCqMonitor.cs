using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace JtdxAutoCq
{
    internal enum MonitorEligibility { Outside, Worked, Ready }

    public sealed class MonitorTargets
    {
        readonly HashSet<string> countries;
        readonly HashSet<string> calls;
        readonly HashSet<string> suffixes;
        readonly Dictionary<string, Regex> masks;
        readonly HashSet<string> worked = new HashSet<string>();
        readonly Func<string, string> dxcc;
        readonly bool onePerBand;

        public MonitorTargets(AutoCqOptions options, Func<string, string> dxccForCall, IEnumerable<string> log)
        {
            countries = new HashSet<string>(options.MonitorDxcc, StringComparer.OrdinalIgnoreCase);
            calls = new HashSet<string>(options.MonitorCalls);
            suffixes = new HashSet<string>(NormalizeSuffixes(options.MonitorSuffixes));
            masks = options.MonitorMasks.ToDictionary(mask => mask, MaskPattern);
            dxcc = dxccForCall;
            onePerBand = options.MonitorOnePerBand;
            if (onePerBand && log != null)
                foreach (string call in log) Complete(call);
        }

        internal static Regex MaskPattern(string mask)
        {
            return new Regex("\\A" + Regex.Escape(mask).Replace(@"\*", "[A-Z0-9/]*").Replace(@"\?", "[A-Z0-9/]") + "\\z",
                RegexOptions.CultureInvariant);
        }

        public static string[] NormalizeCalls(IEnumerable<string> values)
        { return (values ?? new string[0]).Select(Callsign.Require).Distinct().ToArray(); }

        internal static string[] NormalizeDxcc(IEnumerable<string> values)
        {
            return (values ?? new string[0]).Where(value => !String.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim().ToUpperInvariant()).Distinct().ToArray();
        }

        internal static string[] PriorityAdditions(AutoCqOptions options, IEnumerable<string> selected, out int excluded)
        {
            var existing = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
            var blocked = new HashSet<string>(options.ExcludedDxcc, StringComparer.OrdinalIgnoreCase);
            var missing = NormalizeDxcc(options.PriorityDxcc).Where(prefix => !existing.Contains(prefix)).ToArray();
            excluded = missing.Count(blocked.Contains);
            return missing.Where(prefix => !blocked.Contains(prefix)).ToArray();
        }

        public static string[] NormalizeMasks(IEnumerable<string> values)
        {
            return (values ?? new string[0]).Select(value =>
            {
                string mask = Callsign.Clean(value);
                if (!Regex.IsMatch(mask, @"\A[A-Z0-9/*?]{1,30}\z", RegexOptions.CultureInvariant)
                    || !mask.Any(c => c == '*' || c == '?'))
                    throw new InvalidOperationException("Укажите маску позывного со знаками * или ?, например JA* или K?ABC.");
                // Consecutive stars have the same meaning as one star.
                return Regex.Replace(mask, @"\*+", "*");
            }).Distinct().ToArray();
        }

        internal static string[] NormalizeSuffixes(IEnumerable<string> values)
        {
            return (values ?? new string[0]).Select(value => {
                string suffix = (value ?? "").Trim().ToUpperInvariant();
                if (!Regex.IsMatch(suffix, @"\A/?[A-Z0-9]{1,26}\z", RegexOptions.CultureInvariant))
                    throw new InvalidOperationException("В поле «Другие» укажите окончания через пробел, например /3 /QRPP. Шаблоны со * и ? вводите в «Маски позывных».");
                return suffix.StartsWith("/", StringComparison.Ordinal) ? suffix : "/" + suffix;
            }).Distinct().ToArray();
        }

        bool MatchesSuffix(string call)
        {
            if (suffixes.Count == 0) return false;
            int slash = call.LastIndexOf('/');
            return slash > 0 && suffixes.Contains(call.Substring(slash))
                && !call.Contains("//") && Callsign.Parse(call.Substring(0, slash)) != null;
        }

        IEnumerable<string> Matching(string call)
        {
            call = Callsign.Clean(call);
            // A suffix finds individual stations. Working one /P must not complete every /P on the band.
            if (calls.Contains(call) || MatchesSuffix(call)) yield return "call/" + call;
            if (countries.Count > 0)
            {
                string country = dxcc(call);
                if (country != null && countries.Contains(country)) yield return "dxcc/" + country.ToUpperInvariant();
            }
            foreach (KeyValuePair<string, Regex> mask in masks)
                if (mask.Value.IsMatch(call)) yield return "mask/" + mask.Key;
        }

        public bool CanTry(string call)
        { return Eligibility(call) == MonitorEligibility.Ready; }

        internal MonitorEligibility Eligibility(string call)
        {
            bool matched = false;
            foreach (string key in Matching(call))
            {
                if (!onePerBand || !worked.Contains(key)) return MonitorEligibility.Ready;
                matched = true;
            }
            return matched ? MonitorEligibility.Worked : MonitorEligibility.Outside;
        }

        public void Complete(string call)
        {
            if (onePerBand)
                foreach (string key in Matching(call)) worked.Add(key);
        }
    }

    public static class JtdxAdif
    {
        // ADIF amateur band boundaries in MHz.
        static readonly string[] Bands = { "2190m","630m","560m","160m","80m","60m","40m","30m","20m","17m","15m","12m",
            "10m","8m","6m","5m","4m","2m","1.25m","70cm","33cm","23cm","13cm","9cm","6cm","3cm","1.25cm","6mm",
            "4mm","2.5mm","2mm","1mm","submm" };
        static readonly double[,] Ranges = {
            {0.1357,0.1378},{0.472,0.479},{0.501,0.504},{1.8,2},{3.5,4},{5.06,5.45},{7,7.3},{10.1,10.15},{14,14.35},
            {18.068,18.168},{21,21.45},{24.89,24.99},{28,29.7},{40,45},{50,54},{54.000001,69.9},{70,71},{144,148},
            {222,225},{420,450},{902,928},{1240,1300},{2300,2450},{3300,3500},{5650,5925},{10000,10500},
            {24000,24250},{47000,47200},{75500,81000},{119980,120020},{142000,149000},{241000,250000},{300000,7500000}
        };
        static readonly Regex Tag = new Regex(@"<([A-Z_][A-Z_0-9]*)(?::([0-9]+)(?::[A-Z])?)?>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly HashSet<string> ContactFields = new HashSet<string> {
            "CALL", "BAND", "FREQ", "STATION_CALLSIGN", "SWL", "MODE", "SUBMODE",
            "QSO_DATE", "TIME_ON", "QSO_DATE_OFF", "TIME_OFF",
        };
        internal static readonly IList<string> BandNames = Array.AsReadOnly(Bands);

        public static string Band(double frequencyHz)
        {
            double mhz = frequencyHz / 1000000;
            for (int i = 0; i < Bands.Length; ++i)
                if (mhz >= Ranges[i, 0] && mhz <= Ranges[i, 1]) return Bands[i];
            return null;
        }

        public static HashSet<string> WorkedCalls(string file, string band, string ownCall, string mode = null)
        { return String.IsNullOrEmpty(band) ? new HashSet<string>() : Worked(Contacts(file), band, ownCall, mode); }

        internal static HashSet<string> WorkedCallsFromText(string text, string band, string ownCall, string mode = null)
        { return String.IsNullOrEmpty(band) ? new HashSet<string>() : Worked(ContactsFromText(text), band, ownCall, mode); }

        static HashSet<string> Worked(IEnumerable<LogbookQso> contacts, string band, string ownCall, string mode)
        {
            return new HashSet<string>(contacts.Where(qso => (String.IsNullOrEmpty(qso.Station) || qso.Station == ownCall)
                && String.Equals(qso.Band, band, StringComparison.OrdinalIgnoreCase)
                && (mode == null || String.Equals(qso.Mode, mode, StringComparison.OrdinalIgnoreCase))).Select(qso => qso.Call));
        }

        internal static List<LogbookQso> Contacts(string file, bool preserveRecords = false)
        {
            if (!File.Exists(file)) return new List<LogbookQso>();
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return ContactsFromText(reader.ReadToEnd(), preserveRecords);
        }

        internal static List<LogbookQso> ContactsFromText(string text, bool preserveRecords = false)
        {
            var contacts = new List<LogbookQso>();
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int recordStart = -1;
            for (Match tag = Tag.Match(text); tag.Success;)
            {
                string name = tag.Groups[1].Value.ToUpperInvariant();
                int next = tag.Index + tag.Length;
                if (name == "EOH" || name == "EOR")
                {
                    if (name == "EOR")
                    {
                        LogbookQso contact = Contact(fields);
                        if (contact != null)
                        {
                            if (preserveRecords && recordStart >= 0)
                                contact.RawAdif = text.Substring(recordStart, next - recordStart);
                            contacts.Add(contact);
                        }
                    }
                    fields.Clear();
                    recordStart = -1;
                }
                else if (tag.Groups[2].Success)
                {
                    int count;
                    if (!Int32.TryParse(tag.Groups[2].Value, out count) || count > text.Length - next) break;
                    if (preserveRecords && recordStart < 0) recordStart = tag.Index;
                    if (ContactFields.Contains(name))
                        fields[name] = text.Substring(next, count).Trim();
                    next += count;
                }
                tag = Tag.Match(text, next);
            }
            return contacts;
        }

        static LogbookQso Contact(Dictionary<string, string> fields)
        {
            string call = Callsign.Parse(Read(fields, "CALL"));
            if (call == null || String.Equals(Read(fields, "SWL"), "Y", StringComparison.OrdinalIgnoreCase)) return null;
            string band = Read(fields, "BAND");
            double mhz;
            if (band.Length == 0 && Double.TryParse(Read(fields, "FREQ"), NumberStyles.Float,
                CultureInfo.InvariantCulture, out mhz)) band = Band(mhz * 1000000) ?? "";
            if (band.Length == 0) return null;
            string mode = Read(fields, "SUBMODE");
            if (mode.Length == 0) mode = Read(fields, "MODE");
            string date = Read(fields, "QSO_DATE");
            string endDate = Read(fields, "QSO_DATE_OFF");
            return new LogbookQso {
                Call = call, Station = Callsign.Clean(Read(fields, "STATION_CALLSIGN")),
                Band = band.ToLowerInvariant(), Mode = mode.ToUpperInvariant(),
                StartedUtc = LogbookQso.ReadUtc(date, Read(fields, "TIME_ON")),
                EndedUtc = LogbookQso.ReadUtc(endDate.Length == 0 ? date : endDate, Read(fields, "TIME_OFF")),
            };
        }

        static string Read(Dictionary<string, string> fields, string key)
        {
            string value;
            return fields.TryGetValue(key, out value) ? value : "";
        }
    }
}
