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
        internal long Next, WorkerAt, CloseAt;
        long seenRx=-1, silentSince=-1;
        internal string Stage="Жду возвращения USB и ответа IC-7300.";
        internal StationRepair(long now,int pid)
        { Started=now; OriginalPid=Pid=pid; Next=now+3000; }

        internal static bool Changed(long previous,long current)
        { return previous>0 && current>0 && previous!=current; }

        internal RepairStep Decide(long now,int status,bool hardwareRx,bool catReady,AudioLink sound,
            bool mayRebind,bool standard,bool quiet)
        {
            if (!quiet || status==5)
            {
                Stage="Приём не подтверждён. Проверьте TX на трансивере.";
                return RepairStep.Stop;
            }
            if (!hardwareRx)
            {
                seenRx=silentSince=-1;
                Stage=Rebound ? "Порт OmniRig открыт заново. Жду ответа IC-7300." :
                    status==2 ? "COM-порт занят. Закройте другие программы управления." :
                    "Жду подтверждения приёма от IC-7300 через OmniRig.";
                if (status==3 && !Rebound && !Restarted && now-Started>=8000 && mayRebind)
                {
                    Rebound=true;
                    Stage="Открываю порт OmniRig заново с теми же настройками.";
                    return RepairStep.Bind;
                }
                return RepairStep.Observe;
            }
            if (seenRx<0) seenRx=now;
            if (sound!=AudioLink.Silent) silentSince=-1;
            if (sound==AudioLink.Silent && silentSince<0) silentSince=now;
            if (sound==AudioLink.Missing || sound==AudioLink.Unknown)
            {
                Stage=sound==AudioLink.Missing ? "Жду вход и выход USB Audio CODEC этого IC-7300." :
                    "Не удалось проверить звуковой сеанс JTDX в Windows.";
                return RepairStep.Observe;
            }
            if (sound==AudioLink.Silent && !Restarted && !Closing && now-silentSince>=8000 && now-seenRx>=8000)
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
            Pid=pid; Closing=false; Restarted=true; Next=now+1800;
            seenRx=silentSince=-1;
            Stage="JTDX запущен. Жду новые показания CAT и звука.";
        }
    }
}
