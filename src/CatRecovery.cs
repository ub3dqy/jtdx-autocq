using System;

namespace JtdxAutoCq
{
    // Three independent observations: native JTDX CAT, a regular JTDX Status
    // and a direct, read-only IC-7300 response via OmniRig. Monotonic ms.
    internal sealed class CatRecovery
    {
        internal const int Limit = 3;
        internal int Attempts { get; private set; }
        internal int Epoch { get; private set; }
        internal int Hertz { get; private set; }
        internal bool Sleeping { get; private set; }
        internal bool Cancelled { get; private set; }
        long nativeAt = -60000, statusAt = -60000, rigAt = -60000;
        long nextProbe, sentAt, nextRetry, offlineSince = -1;
        uint outstanding;
        bool green, idle;

        internal void Reset(bool sleeping)
        {
            Attempts = 0;
            Sleeping = sleeping;
            Cancelled = false;
            nextRetry = 0;
            Invalidate();
        }

        internal void Invalidate()
        {
            ++Epoch;
            green = idle = false;
            nativeAt = statusAt = rigAt = -60000;
            offlineSince = -1;
            outstanding = 0;
            Hertz = 0;
            nextProbe = 0;
        }

        internal void Cancel()
        {
            Cancelled = true;
            outstanding = 0;
            ++Epoch;
        }

        internal void Status(long now, RadioStatus status)
        {
            statusAt = now;
            idle = status != null && !status.Transmitting && !status.TxEnabled && !status.Watchdog;
            if (!idle) { Hertz = 0; ++Epoch; }
        }

        internal bool Native(long now) { return !Sleeping && green && now-nativeAt < 3000; }
        internal bool Exhausted(long now) { return !green && Attempts >= Limit && now >= nextRetry; }
        internal bool Due(long now) { return !Sleeping && now >= nextProbe; }

        // Only a live USB repair may extend the ordinary three-attempt limit.
        // nextRetry is already ten seconds after the last command.
        internal bool AnotherSeries(long now)
        {
            if (!Exhausted(now) || now<nextRetry+20000 || Sleeping || Cancelled || !idle ||
                Hertz<=0 || now-rigAt>=3500 || now-statusAt>=35000 || now-nativeAt>=2000 ||
                offlineSince<0) return false;
            Attempts=0;
            return true;
        }

        internal byte[] Poll(uint schema, uint id, long now, bool allowRetry)
        {
            bool retry = allowRetry && !Sleeping && !Cancelled && !green && offlineSince >= 0 &&
                now-offlineSince >= 2500 && now-nativeAt < 2000 && idle && now-statusAt < 35000 &&
                Hertz > 0 && now-rigAt < 3500 && Attempts < Limit && now >= nextRetry;
            if (retry)
            {
                ++Attempts;
                nextRetry = now+10000;
                Invalidate();
            }
            outstanding = id;
            sentAt = now;
            nextProbe = now+800;
            return QtPacket.CatProbe(schema,id,retry);
        }

        internal void Reply(QtPacket packet, long now)
        {
            if (Sleeping || outstanding == 0 || packet.CatRequest != outstanding ||
                packet.CatState < 0x80 || packet.CatState > 0x82 || now-sentAt >= 1500) return;
            outstanding = 0;
            if (packet.CatState == 0x80) { Invalidate(); nextProbe = now+500; return; }
            bool online = packet.CatState == 0x81;
            if (!online && green) Invalidate();
            if (online && !Native(now))
            {
                // Require a new read of the radio after the native link goes green.
                ++Epoch;
                Hertz = 0;
                statusAt = -60000;
                offlineSince = -1;
            }
            if (!online && offlineSince < 0) offlineSince = now;
            green = online;
            nativeAt = now;
        }

        internal void Radio(int epoch, long now, RigSnapshot rig)
        {
            if (epoch != Epoch || Sleeping) return;
            Hertz = rig != null && rig.Online && rig.Receive ? rig.Hertz : 0;
            rigAt = now;
        }

        internal bool NeedsRead(long now, long hz)
        {
            return !Sleeping && now-nativeAt < 3000 &&
                (Hertz == 0 || now-rigAt >= (green ? 9800 : 2400) || green && Hertz != hz);
        }

        internal bool Ready(long now, long hz)
        {
            return Native(now) && idle && now-statusAt < 35000 && now-rigAt < 12000 && Hertz > 0 && Hertz == hz;
        }

        internal void Confirmed()
        {
            Attempts = 0;
            Cancelled = false;
        }

        internal string Reason(long now, long hz)
        {
            if (Sleeping) return "Жду включения IC-7300.";
            if (now-nativeAt >= 3000) return "Жду ответа от дополнения JTDX. Проверьте версию через «Подготовить».";
            if (!green && (Cancelled || Exhausted(now)))
                return "CAT в JTDX не восстановлен. Нажмите красный кружок и «Повторить».";
            if (!green) return Attempts == 0 ? "Жду ответа IC-7300, чтобы восстановить CAT в JTDX." : RetryMessage(Attempts);
            if (now-statusAt >= 35000 || !idle) return "Жду подтверждения приёма от JTDX.";
            if (Hertz <= 0 || now-rigAt >= 12000) return "Проверяю приём IC-7300 через OmniRig.";
            if (Hertz != hz) return "Частоты не совпадают. JTDX " + hz + " Гц, IC-7300 " + Hertz + " Гц.";
            return "CAT в JTDX работает. Частота совпадает с IC-7300.";
        }
        internal static string RetryMessage(int attempt)
        { return "Восстанавливаю CAT в JTDX. Попытка " + attempt + " из " + Limit + "."; }
    }
}
