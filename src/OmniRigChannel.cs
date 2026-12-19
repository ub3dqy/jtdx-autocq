using System;
using System.Diagnostics;
using System.Threading;

namespace JtdxAutoCq
{
    // OmniRig is an out-of-process COM server. Even activation or releasing
    // the COM object can hang. Never wait for this lock on the UI or USB thread.
    internal sealed class OmniRigChannel
    {
        internal const int TimeoutMs=12000;
        readonly object gate=new object();
        long since=-1;
        internal volatile bool Retired;
        internal bool Active { get { return Interlocked.Read(ref since)>=0; } }
        internal bool TimedOut(long now)
        {
            long start=Interlocked.Read(ref since);
            return start>=0 && now-start>=TimeoutMs;
        }

        internal void CycleWithoutCom(Func<bool> valid,Action<Func<bool>> cycle)
        {
            Func<bool> allowed=()=>Retired && Active && valid();
            if (!allowed()) throw new InvalidOperationException("Состояние станции изменилось.");
            cycle(allowed);
        }

        internal IDisposable Enter(Stopwatch clock,int waitMs=1500)
        {
            if (Retired || !Monitor.TryEnter(gate,waitMs)) throw new TimeoutException();
            if (Retired) { Monitor.Exit(gate); throw new OperationCanceledException(); }
            Interlocked.Exchange(ref since,clock.ElapsedMilliseconds);
            return new Lease(this);
        }

        sealed class Lease : IDisposable
        {
            readonly OmniRigChannel owner;
            internal Lease(OmniRigChannel channel) { owner=channel; }
            public void Dispose()
            {
                Interlocked.Exchange(ref owner.since,-1);
                Monitor.Exit(owner.gate);
            }
        }
    }
}
