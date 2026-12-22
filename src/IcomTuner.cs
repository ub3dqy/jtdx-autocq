using System;

namespace JtdxAutoCq
{
    // CI-V 1C 01 reports the IC-7300's tuner state. The external unit's
    // relay positions and the quality of the match are not reported here.
    internal enum TunerState { Unknown, Off, On, Tuning }

    // OFF may already be present when the pane opens. Only associate an
    // ON -> OFF edge with a local request on the same dial and a new poll.
    internal sealed class BypassFeedback
    {
        int dial;
        long acceptedAt;
        TunerState before;
        internal bool Checking { get; private set; }
        internal bool Changed { get; private set; }
        internal bool Unchanged { get; private set; }

        internal void Clear()
        { Checking=Changed=Unchanged=false; }

        internal void Accepted(TunerState previous,int hz,long at)
        {
            Clear();
            if (!IcomTuner.Ready(previous) || hz<=0) return;
            before=previous;
            dial=hz;
            acceptedAt=at;
            Checking=true;
        }

        internal void Observe(TunerState current,int hz,long sample,long now)
        {
            if (!Checking && !Changed && !Unchanged) return;
            if (hz!=dial || now<acceptedAt || now<sample || now-sample>=MeterHistory.StaleMs)
            { Clear(); return; }
            if (Checking && sample<=acceptedAt) return;
            if (!IcomTuner.Ready(current)) { Clear(); return; }
            if (!Checking)
            {
                if (current!=(Changed ? TunerState.Off : before)) Clear();
                return;
            }
            long elapsed=now-acceptedAt;
            if (elapsed>=MeterHistory.StaleMs) { Clear(); return; }
            if (current==before && elapsed<1000) return;
            Checking=false;
            Changed=before==TunerState.On && current==TunerState.Off;
            Unchanged=current==before;
        }
    }

    internal static class IcomTuner
    {
        internal static TunerState Read(Func<string,int,string> ask)
        {
            switch (ask("1C01",3))
            {
                case "1C0100": return TunerState.Off;
                case "1C0101": return TunerState.On;
                case "1C0102": return TunerState.Tuning;
                default: return TunerState.Unknown;
            }
        }

        internal static bool Ready(TunerState state)
        { return state==TunerState.Off || state==TunerState.On; }

        internal static string Command(bool tune) { return tune ? "1C0102" : "1C0100"; }

        // BYPASS only requests OFF, even when the radio already reports OFF.
        // Never try to force an edge with ON or key the radio as a fallback.
        internal static bool Send(bool tune,TunerState shown,int hz,Func<string,int,string> ask,Func<bool> valid,
            Action<string> trace=null)
        {
            if (!Ready(shown) || hz<=0 || !valid() || Read(ask)!=shown ||
                Icom7300.ReadFrequency(ask)!=hz || ask("1C00",3)!="1C0000" || !valid()) return false;
            if (trace!=null) trace("нет ответа");
            string reply=ask(Command(tune),1);
            if (trace!=null) trace(reply=="FB" || reply=="FA" ? reply : "нет корректного ответа");
            return reply=="FB";
        }
    }
}
