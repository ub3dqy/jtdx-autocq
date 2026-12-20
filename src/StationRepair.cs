namespace JtdxAutoCq
{
    internal enum RepairStep { Observe, Bind, Close, Launch, Verify, Stop }

    // One repair per incident. Wall time, a process name and the presence of
    // COM3 are never evidence of receive, and restarting TX is not a step.
    internal sealed class StationRepair
    {
        internal readonly long Started;
        internal readonly int OriginalPid;
        internal int Pid;
        internal bool Rebound, Closing, Restarted, InFlight;
        // After OmniRig reports possible TX, never replay a bind, close or launch.
        // A latched alarm may still collect evidence of a later return to RX.
        internal long UncertainAt { get; private set; }
        internal bool VerifyOnly { get; private set; }
        internal void WaitForReceive(long now)
        {
            VerifyOnly=true;
            UncertainAt=now;
            Next=now+UsbRecovery.RetryMs;
            WaitingForDesktop=false;
            silentSince=lastSilent=-1;
            silentSamples=0;
            Stage="OmniRig не подтвердил приём. Проверьте TX на аппарате. Продолжаю проверку.";
        }
        internal RepairStep ActiveStep;
        internal OmniRigChannel RetiredProbe;
        internal long Next, WorkerAt, CloseAt;
        long silentSince=-1, lastSilent=-1;
        int silentSamples;
        internal bool WaitingForDesktop;
        internal string Stage="Жду возвращения USB и ответа IC-7300.";
        internal StationRepair(long now,int pid)
        { Started=now; OriginalPid=Pid=pid; Next=now+1000; }

        internal int ProbeDelay(long now)
        { return now-Started<15000 ? 1000 : UsbRecovery.RetryMs; }

        internal static int Seconds(long now,long due)
        { return (int)((System.Math.Max(0,due-now)+999)/1000); }

        internal string Countdown(long now)
        {
            if (WaitingForDesktop) return "Не трогайте мышь и клавиатуру 2 с.";
            if (InFlight) return "Идёт проверка…";
            if (Closing) return "Жду выхода JTDX · до "+Seconds(now,CloseAt+16000)+" с";
            if (silentSamples>=3 && !Restarted && now<silentSince+4000)
                return "Проверяю звук · ещё "+Seconds(now,silentSince+4000)+" с";
            return now<Next ? "Проверка через "+Seconds(now,Next)+" с" : "Проверяю связь…";
        }

        internal static bool Changed(long previous,long current)
        { return previous>0 && current>0 && previous!=current; }

        // A missing arrival timestamp can be a transient property read error.
        // Confirm that the device itself disappeared before tripping on zero.
        internal static bool DeviceLost(long previous,long current,bool missing)
        { return missing || Changed(previous,current); }

        internal RepairStep Decide(long now,int status,bool hardwareRx,bool catReady,AudioLink sound,
            bool mayRebind,bool standard,bool quiet,bool desktopIdle=true)
        {
            WaitingForDesktop=false;
            if (!hardwareRx || sound!=AudioLink.Silent)
            {
                silentSince=lastSilent=-1;
                silentSamples=0;
            }
            if (!quiet || status==5)
            {
                Stage="Приём не подтверждён. Проверьте TX на трансивере.";
                return RepairStep.Stop;
            }
            if (!hardwareRx)
            {
                Stage=UsbRecovery.RetryReason(status);
                if (!VerifyOnly && status==3 && !Rebound && !Restarted && now-Started>=5000 && mayRebind)
                {
                    if (!desktopIdle)
                    {
                        WaitingForDesktop=true;
                        Stage="Жду паузы в работе за компьютером, чтобы открыть порт OmniRig.";
                        return RepairStep.Observe;
                    }
                    Rebound=true;
                    Stage="Открываю порт OmniRig заново с теми же настройками.";
                    return RepairStep.Bind;
                }
                return RepairStep.Observe;
            }
            if (sound==AudioLink.Silent)
            {
                if (silentSince<0) silentSince=now;
                if (lastSilent<0 || now-lastSilent>2500) silentSamples=0;
                ++silentSamples;
                lastSilent=now;
            }
            if (sound==AudioLink.Missing || sound==AudioLink.Unknown)
            {
                Stage=sound==AudioLink.Missing ? "Жду вход и выход USB Audio CODEC этого IC-7300." :
                    "Не удалось проверить звуковой сеанс JTDX в Windows.";
                return RepairStep.Observe;
            }
            // Tighten the wait only after repeated hardware RX and silent
            // audio reads. A sparse pair of samples still needs eight seconds.
            if (sound==AudioLink.Silent && !VerifyOnly && !Restarted && !Closing &&
                now-silentSince>=(silentSamples>=3 && standard ? 4000 : 8000))
            {
                if (!standard || Pid<=0 || Pid!=OriginalPid)
                {
                    Stage="Проверьте профиль и звуковые устройства JTDX. Нужен ручной перезапуск.";
                    return RepairStep.Stop;
                }
                Closing=true;
                CloseAt=now;
                Stage="Нет звука в JTDX. Закрываю JTDX для перезапуска на приёме.";
                return RepairStep.Close;
            }
            if (sound==AudioLink.Silent)
                Stage="IC-7300 на приёме. Жду, когда JTDX откроет вход USB Audio CODEC.";
            else if (!catReady)
                Stage="Звук открыт. Проверяю CAT в JTDX и совпадение частоты.";
            else
            {
                Stage="CAT и звук в порядке. Повторно проверяю приём и частоту.";
                return RepairStep.Verify;
            }
            return RepairStep.Observe;
        }

        internal RepairStep AfterClose(long now,bool exited,bool safe)
        {
            if (!Closing || Restarted || !safe || now-CloseAt>16000)
            {
                Stage="Перезапуск отменён. Проверьте окна JTDX и состояние трансивера.";
                return RepairStep.Stop;
            }
            if (!exited) return RepairStep.Observe;
            Stage="Запускаю JTDX на приёме с прежним подключением журнала.";
            return RepairStep.Launch;
        }

        internal void Launched(long now,int pid)
        {
            Pid=pid; Closing=false; Restarted=true; Next=now+1200;
            silentSince=lastSilent=-1; silentSamples=0;
            Stage="JTDX запущен. Жду новые показания CAT и звука.";
        }
    }
}
