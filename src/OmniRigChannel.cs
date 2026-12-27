using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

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
        // Only the periodic meter reads share this STA. Recovery, stop and
        // control requests must never queue behind a hung meter operation.
        readonly object meterGate = new object();
        Thread meterThread;
        Action nextRead;

        internal bool TryPollMeters(Action read)
        {
            lock (meterGate)
            {
                if (Retired || nextRead != null) return false;
                nextRead = read;
                if (meterThread == null)
                {
                    meterThread = new Thread(PollMeters) { IsBackground = true, Name = "IC-7300 meters" };
                    meterThread.SetApartmentState(ApartmentState.STA);
                    meterThread.Start();
                }
                else Monitor.Pulse(meterGate);
                return true;
            }
        }

        void PollMeters()
        {
            try
            {
                for (;;)
                {
                    Action read;
                    lock (meterGate)
                    {
                        if (!Retired && nextRead == null) Monitor.Wait(meterGate, 15000);
                        if (Retired || nextRead == null)
                        {
                            meterThread = null;
                            return;
                        }
                        read = nextRead;
                        nextRead = null;
                    }
                    // Enter()/Dispose() and the COM event subscription still
                    // belong to one sample. Never hold meterGate while polling.
                    read();
                    read = null;
                }
            }
            finally { Application.ExitThread(); }
        }

        internal void Retire()
        {
            lock (meterGate)
            {
                Retired = true;
                nextRead = null;
                Monitor.Pulse(meterGate);
            }
        }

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
