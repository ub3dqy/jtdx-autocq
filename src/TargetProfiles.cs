using System;
using System.Collections.Generic;
using System.Linq;

namespace JtdxAutoCq
{
    // A snapshot of one editor. Global exclusions, mode, timers and the queue stay outside it.
    public sealed class TargetProfile
    {
        public string Name;
        public string[] Dxcc = new string[0], Calls = new string[0], Masks = new string[0];
        public string[] Suffixes = new string[0];
        public bool OnePerBand = true;

        internal TargetProfile Snapshot()
        {
            return new TargetProfile {
                Name = Name, Dxcc = MonitorTargets.NormalizeDxcc(Dxcc), Calls = MonitorTargets.NormalizeCalls(Calls),
                Masks = MonitorTargets.NormalizeMasks(Masks), Suffixes = MonitorTargets.NormalizeSuffixes(Suffixes),
                OnePerBand = OnePerBand
            };
        }

        internal bool Matches(TargetProfile other)
        {
            return other != null && OnePerBand == other.OnePerBand
                && new HashSet<string>(Dxcc).SetEquals(other.Dxcc ?? new string[0])
                && new HashSet<string>(Calls).SetEquals(other.Calls ?? new string[0])
                && new HashSet<string>(Masks).SetEquals(other.Masks ?? new string[0])
                && new HashSet<string>(Suffixes).SetEquals(other.Suffixes ?? new string[0]);
        }

        internal void ApplyMonitoring(AutoCqOptions options)
        {
            var value = Snapshot();
            options.MonitorDxcc = value.Dxcc;
            options.MonitorCalls = value.Calls;
            options.MonitorMasks = value.Masks;
            options.MonitorSuffixes = value.Suffixes;
            options.MonitorOnePerBand = value.OnePerBand;
        }
    }

    internal sealed class TargetProfiles
    {
        readonly List<TargetProfile> items;
        readonly Action persist;

        internal TargetProfiles(List<TargetProfile> profiles, Action save)
        { items = profiles; persist = save; }

        internal IEnumerable<TargetProfile> All
        { get { return items.Where(p => p != null && !String.IsNullOrWhiteSpace(p.Name)).OrderBy(p => p.Name); } }

        internal TargetProfile Find(string name)
        {
            string key = name.Trim();
            return items.FirstOrDefault(p => p != null && String.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));
        }

        internal void Save(string name, TargetProfile draft)
        {
            name = name.Trim();
            if (name.Length == 0 || name.Length > 48 || name.Any(Char.IsControl))
                throw new InvalidOperationException("Введите название профиля длиной от 1 до 48 знаков.");
            var profile = draft.Snapshot();
            profile.Name = name;
            Commit(Find(name), profile);
        }

        internal void Delete(TargetProfile selected)
        { if (selected != null) Commit(selected, null); }

        void Commit(TargetProfile previous, TargetProfile replacement)
        {
            int index = previous == null ? items.Count : items.IndexOf(previous);
            if (previous != null) items.RemoveAt(index);
            if (replacement != null) items.Insert(index, replacement);
            try { persist(); }
            catch
            {
                if (replacement != null) items.RemoveAt(index);
                if (previous != null) items.Insert(index, previous);
                throw;
            }
        }
    }
}
