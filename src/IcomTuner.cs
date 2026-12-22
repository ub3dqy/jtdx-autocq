using System;

namespace JtdxAutoCq
{
    // CI-V 1C 01 reports the IC-7300's tuner state. The external unit's
    // relay positions and the quality of the match are not reported here.
    internal enum TunerState { Unknown, Bypass, On, Tuning }

    internal static class IcomTuner
    {
        internal static TunerState Read(Func<string,int,string> ask)
        {
            switch (ask("1C01",3))
            {
                case "1C0100": return TunerState.Bypass;
                case "1C0101": return TunerState.On;
                case "1C0102": return TunerState.Tuning;
                default: return TunerState.Unknown;
            }
        }

        internal static bool Ready(TunerState state)
        { return state==TunerState.Bypass || state==TunerState.On; }

        // A click belongs to the displayed band and state. Never toggle a
        // different state, retry a lost write or synthesize a tone with PTT.
        internal static bool Send(bool tune,TunerState shown,int hz,Func<string,int,string> ask,Func<bool> valid)
        {
            if (!Ready(shown) || hz<=0 || !valid() || Read(ask)!=shown ||
                Icom7300.ReadFrequency(ask)!=hz || ask("1C00",3)!="1C0000" || !valid()) return false;
            string command=tune ? "1C0102" : shown==TunerState.Bypass ? "1C0101" : "1C0100";
            return ask(command,1)=="FB";
        }
    }
}
