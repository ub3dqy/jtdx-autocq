using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace JtdxAutoCq
{
    // The meter worker publishes progress even if a COM call never returns.
    // Never hold the lock over a COM call, a UI callback or a file write.
    internal sealed class MeterTiming
    {
        readonly object gate=new object();
        readonly Stopwatch clock;
        readonly long start;
        long since, longest, core=-1, done=-1, delivered=-1;
        string phase="очередь опроса", command, slowPhase, slowCommand, failure;

        internal MeterTiming(Stopwatch clock,long start)
        { this.clock=clock; this.start=since=start; }

        internal void Step(string name,string code=null)
        {
            lock (gate)
            {
                long now=clock.ElapsedMilliseconds;
                if (now-since>longest)
                {
                    longest=now-since;
                    slowPhase=phase;
                    slowCommand=command;
                }
                phase=name;
                command=code;
                since=now;
            }
        }

        static string Label(string stage,string code)
        { return code==null ? stage : stage+" · CI-V "+code; }

        internal void Failed(Exception error)
        {
            lock (gate)
                if (failure==null) failure=Label(phase,command)+" · "+error.GetType().Name;
        }

        internal void Core() { lock (gate) core=clock.ElapsedMilliseconds; }
        internal void Completed()
        {
            Step("доставка в окно AutoCQ");
            lock (gate) done=since;
        }
        internal void Delivered(long now) { lock (gate) delivered=now; }

        internal string Describe(long now)
        {
            // A diagnostic snapshot must never queue the stop behind the worker.
            if (!Monitor.TryEnter(gate)) return "смена этапа опроса";
            try
            {
                long current=Math.Max(0,(delivered<0 ? now : delivered)-since);
                string text=Label(phase,command)+" · "+current+" мс";
                if (longest>current) text+=" · дольше всего "+Label(slowPhase,slowCommand)+" "+longest+" мс";
                return text+" · опрос "+(Math.Max(0,(done<0 ? now : done)-start))+" мс"+
                    (core<0 ? " · нет полного замера" : " · замер за "+(core-start)+" мс")+
                    (failure==null ? "" : " · сбой "+failure);
            }
            finally { Monitor.Exit(gate); }
        }
    }

    // The JTDX log has no request ID. Group retries from the first datagram
    // until the first matching native marker. Nothing here controls the rig.
    internal sealed class HaltTiming
    {
        const int Window=30000;
        static readonly Regex Marker=new Regex(
            @"^\d{8}_\d{6}\.\d{3}\(\d+\)\s+(?:Halt Tx triggered at (TX|RX):\s*UDP request(?:\s|$)|(handle_transceiver_update PTT Off) Split (?:On|Off)\b|((?:JTDX v\S+\s+)?Transmitting\s+\d))",
            RegexOptions.CultureInvariant);
        readonly Action<string> write;
        long sent=-1;
        DateTime utc;
        bool ack, ptt, rx, wantPtt, wantRx, warned;
        int sends;

        internal HaltTiming(Action<string> write) { this.write=write; }
        internal void Clear() { sent=-1; }

        internal void Sent(long now,DateTime at,bool tx,bool watchRadio)
        {
            if (sent>=0 && now-sent<Window)
            {
                ++sends;
                wantPtt|=tx;
                wantRx|=watchRadio;
                return;
            }
            sent=now;
            utc=at;
            sends=1;
            ack=ptt=rx=warned=false;
            wantPtt=tx;
            wantRx=watchRadio;
        }

        void CheckComplete()
        { if (ack && (!wantPtt || ptt) && (!wantRx || rx)) Clear(); }

        string Waiting
        {
            get
            {
                string text=(!ack ? " · UDP в журнале JTDX" : "")+(wantPtt && !ptt ? " · PTT Off" : "")+
                    (wantRx && !rx ? " · RX по CI-V" : "");
                return text;
            }
        }

        internal void Tick(long now)
        {
            if (sent<0) return;
            long age=now-sent;
            if (age>=Window)
            {
                write("HaltTX · за 30 с нет отметок"+Waiting);
                Clear();
            }
            else if (!warned && age>=2000)
            {
                warned=true;
                write("HaltTX · через "+age+" мс жду"+Waiting);
            }
        }

        internal void Line(string line,DateTime seen,long now)
        {
            if (sent<0 || now<sent || now-sent>=Window) return;
            var match=Marker.Match(line);
            if (!match.Success) return;
            DateTime? at=AutoCqEngine.RadioTime(line);
            if (!at.HasValue) return;
            // JTDX truncates to ms. Compare timestamps at the same precision.
            long ms=at.Value.Ticks/10000-utc.Ticks/10000;
            long lag=seen.Ticks/10000-at.Value.Ticks/10000;
            if (ms<0 || lag<0 || ms>=Window || Math.Abs(ms+lag-(now-sent))>250) return;
            if (match.Groups[3].Success)
            {
                write("HaltTX · до следующей передачи нет отметок"+Waiting);
                Clear();
                return;
            }
            bool request=match.Groups[1].Success;
            if (request ? ack : ptt || !wantPtt) return;
            if (request)
            {
                ack=true;
                wantPtt|=match.Groups[1].Value=="TX";
            }
            else ptt=true;
            if (wantRx || wantPtt || warned || ms>=500 || lag>=500 || sends>1)
                write("HaltTX · JTDX "+(request ? "UDP ("+match.Groups[1].Value+")" : "PTT Off")+
                    " через "+ms+" мс"+(sends>1 ? " от первой команды" : "")+" · строка прочитана ещё через "+lag+" мс");
            CheckComplete();
        }

        internal void Receive(long sample,long now)
        {
            if (sent<0 || !wantRx || rx || sample<=sent || sample>now || now-sent>=Window) return;
            rx=true;
            write("HaltTX · IC-7300 подтвердил RX по CI-V через "+(now-sent)+" мс");
            CheckComplete();
        }
    }
}
