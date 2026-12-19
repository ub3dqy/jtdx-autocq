using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        RemoteLink remote;
        RigSnapshot remoteRig = new RigSnapshot();
        bool rigReading;
        long rigNext, rigReadAt;
        volatile string remotePending;
        RemoteStopGuard remoteStop;
        long remoteStartUntil;
        int remoteStartHz;
        string remoteNote = "Удалённый доступ выключен.";
        string PairFile { get { return Path.Combine(settings.StateDirectory,"remote-user.dat"); } }

        Form RemoteDemoForm() { return new RemoteDialog(this,true); }
        void ShowRemote()
        {
            using (var window = new RemoteDialog(this,demo)) window.ShowDialog(this);
        }

        bool RemoteConnected()
        {
            return jtdxPresent && client != null && clientId == "JTDX" && clientVersion == "2.2.160-32A-rc10"
                && (DateTime.UtcNow - lastSeen).TotalSeconds < 35 && engine.Status != null;
        }

        bool RemoteIdle()
        {
            return !engine.Armed && !startingWithHistory && !closeWhenDone &&
                (!jtdxPresent || (RemoteConnected() && !engine.Status.TxEnabled && !engine.Status.Transmitting));
        }

        bool LocalConfigValid(RemoteLink link)
        {
            return RemoteConnected() && link.Owner == Callsign.Clean(engine.Status.DeCall)
                && new IniFile(settings.IniPath).Get("Configuration","Rig","") == "OmniRig Rig 1";
        }

        void EnableRemote(RemoteReply pair, int[] bands, int cap)
        {
            if (UsbBusy) throw new InvalidOperationException("Дождитесь окончания восстановления USB.");
            if (localStandby || powerBusy) throw new InvalidOperationException("Сначала включите IC-7300 в главном окне и дождитесь подтверждения приёма.");
            var link = new RemoteLink(pair,bands,cap);
            if (!RemoteIdle() || !LocalConfigValid(link))
                throw new InvalidOperationException("Остановите автомат. Нужен JTDX на приёме с OmniRig Rig 1 и позывным вашего кабинета.");
            RemoteOmniRig.VerifyAccess();
            remoteRig = new RigSnapshot();
            rigReading = false;
            rigNext = 0;
            remote = link;
            if (cat==null) cat=new CatRecovery();
            Text = AppBrand.DisplayName + " " + ModuleVersion + " — JTDX · Разрешено управление из кабинета";
            remoteNote = "Подключаюсь к кабинету…";
            Log("Разрешено управление из кабинета. Местный предел RF POWER " + cap + "%.");
        }

        void EndRemoteRun(string reason, bool force)
        {
            var link = remote;
            if (link == null) return;
            link.Interlocked = true;
            if (link.Owned || force)
            {
                ++historyStartRequest;
                startingWithHistory = false;
                link.OwnerLease = "";
                if (remoteStop != null) { remoteStop.Dispose(); remoteStop = null; }
                if (remotePending != null) CompleteRemote(remotePending, "lost");
                StopTraced(reason,true);
                UpdateUi();
            }
        }

        void DisableRemote()
        {
            if (remote == null) return;
            remote.Closed = true;
            if (remoteStop != null) { remoteStop.Dispose(); remoteStop = null; }
            EndRemoteRun("Удалённый сеанс остановлен на компьютере станции.",false);
            remote = null;
            if (cat!=null && cat.Sleeping)
            {
                // The operator may now turn the radio on locally.
                cat.Reset(false);
                if (usb!=null) usb.Suppressed=false;
            }
            Text = AppBrand.DisplayName + " " + ModuleVersion + " — JTDX";
            remotePending = null;
            remoteNote = "Удалённый доступ выключен.";
            Log(remoteNote);
        }

        bool RemoteReady(RemoteLink link)
        {
            if (cat==null || !RemoteConnected() || !CanStartRadio) return false;
            var s = engine.Status;
            return !s.TxEnabled && !s.Transmitting && !s.Watchdog &&
                link.Owner == Callsign.Clean(s.DeCall) && RemoteBands.Allowed(s.Mode,link.Bands,(int)s.Frequency)
                && remoteRig.Ready((int)s.Frequency,link.Cap) && link.Clock.ElapsedMilliseconds - rigReadAt < 16000;
        }

        object RemoteState(RemoteLink link)
        {
            bool connected = RemoteConnected();
            var s = connected ? engine.Status : null;
            string mode = connected ? s.Mode : "";
            return new {
                version = ModuleVersion, connected = connected && CatNative, mode, freq = connected && CatNative ? (int)s.Frequency : remoteRig.Hertz,
                dx = connected ? s.DxCall : "", tx = connected && s.Transmitting, enabled = connected && s.TxEnabled,
                armed = engine.Armed, paused = engine.Paused, pausing = engine.PauseRequested, monitor = engine.Monitoring,
                owned = link.Owned, idle = RemoteIdle(), ready = RemoteReady(link),
                usb = usb==null ? "disabled" : usb.State, usbCan = CanReconnect,
                busy = remotePending != null || startingWithHistory || UsbBusy || StartupBusy, qso = engine.LoggedCount,
                queue = engine.Waiting.Rows.Count, seconds = (int)engine.RemainingTime(DateTime.UtcNow).TotalSeconds,
                rf = remoteRig.Power, cap = link.Cap, rig = remoteRig.Online,
                canOn = remoteRig.Sleeping && !engine.Armed && !startingWithHistory &&
                    (!connected || !s.Transmitting && !s.TxEnabled),
                bands = link.Bands.Where(b => RemoteBands.Frequency(mode,b) > 0).ToArray()
            };
        }

        void RemoteTick()
        {
            var link = remote;
            if (link == null) return;
            long now = link.Clock.ElapsedMilliseconds;
            if (remoteStop != null && remoteStop.Expired || link.Lost(now) || link.Owned && !RemoteConnected())
                EndRemoteRun("Потеряна связь с пультом или JTDX. Удалённый сеанс остановлен.",false);
            if (link.Owned && !engine.Armed && !startingWithHistory && remotePending == null)
                link.OwnerLease = "";
            if (!link.Owned && remoteStop != null) { remoteStop.Dispose(); remoteStop = null; }
            if (link.Owned && startingWithHistory && now >= remoteStartUntil)
                EndRemoteRun("Время ожидания запуска из кабинета истекло.",false);
            link.Interlocked = engine.Armed && !engine.Paused || !link.Live(now) ||
                RemoteConnected() && (engine.Status.TxEnabled || engine.Status.Transmitting);
            if (!UsbBusy && !correctingDial && !rigReading && now >= rigNext && remotePending == null && (RemoteIdle() || engine.Paused || !RemoteConnected() && !engine.Armed))
                ReadRig(link,null,0,now+5500);
            if (link.Polling || now < link.Next) return;
            link.Polling = true;
            link.Next = now + 1900;
            var packet = new {boot = link.Boot, state = RemoteState(link), ack = link.Ack, result = link.Result};
            ThreadPool.QueueUserWorkItem(delegate {
                RemoteReply reply = null;
                bool revoked = false;
                try { reply = RemoteLink.Exchange(packet,link.Token); }
                catch (WebException e)
                {
                    using (var response = e.Response as HttpWebResponse)
                        revoked = response != null && response.StatusCode == HttpStatusCode.Unauthorized;
                }
                catch (Exception) { }
                OnRemoteUi(link,delegate {
                    link.Polling = false;
                    long received = link.Clock.ElapsedMilliseconds;
                    if (revoked) { DisableRemote(); Log("Привязка станции отозвана в кабинете."); return; }
                    if (reply == null || reply.boot != link.Boot || received-now >= 5000)
                    {
                        remoteNote = "Нет ответа от сайта. Проверяю соединение…";
                        return;
                    }
                    bool command = link.Accept(reply,now,received);
                    if (remoteStop != null && !link.Lost(received)) remoteStop.Refresh(now);
                    remoteNote = link.Live(received) ? "Управление из кабинета включено." : "Кабинет подключён. Ожидаю оператора.";
                    if (link.Lost(received) && !(command && reply.command.name == "stop")) EndRemoteRun("Оператор завершил управление или пульт недоступен.",false);
                    if (command) ExecuteRemote(link,reply.command,now+reply.ttl);
                });
            });
        }

        void OnRemoteUi(RemoteLink link, Action action)
        {
            try
            {
                if (link.Closed) return;
                BeginInvoke((Action)delegate {
                    if (remote != link || link.Closed) return;
                    try { action(); }
                    catch (Exception) { DisableRemote(); Log("Ошибка пульта. Удалённое управление отключено."); }
                });
            }
            catch (InvalidOperationException) { }
        }

        void CompleteRemote(string id, string result)
        {
            if (remote == null) return;
            remote.Ack = id;
            remote.Result = result;
            remote.Next = 0;
            remotePending = null;
            if (result != "ok" && result != "on_sent" && result != "off_sent")
                Log("Команда из кабинета не выполнена. " + (result == "cat" ? "Проверьте OmniRig, USB и CI-V." :
                    result == "busy" ? "Станция занята." : "Проверьте частоту, мощность и состояние станции."));
        }

        void ExecuteRemote(RemoteLink link, RemoteCommand cmd, long deadline)
        {
            string action = cmd.name;
            if (action == "stop")
            {
                if (cat!=null && !CatNative) cat.Cancel();
                ++dialEpoch; startupDial=null;
                CancelUsbWait();
                EndRemoteRun("СТОП из кабинета.",true);
                CompleteRemote(cmd.id,"ok");
                return;
            }
            if (remotePending != null || startingWithHistory || UsbBusy || correctingDial) { CompleteRemote(cmd.id,"busy"); return; }
            if (action=="usb")
            {
                bool accepted=cmd.value==0 && link.Live(link.Clock.ElapsedMilliseconds) &&
                    link.Clock.ElapsedMilliseconds<deadline && CanReconnect && CycleUsb(link);
                CompleteRemote(cmd.id,accepted ? "ok" : "denied");
                return;
            }
            if (action == "pause")
            {
                if (!link.Owned || !engine.Armed || engine.Paused || engine.PauseRequested || engine.Finishing)
                { CompleteRemote(cmd.id,"busy"); return; }
                ChangePause();
                CompleteRemote(cmd.id,"ok");
                return;
            }
            bool resume = action == "resume" && link.Owned && engine.Paused;
            if (!resume && (!RemoteIdle() && !(action == "on" && !engine.Armed && !RemoteConnected()) || action == "resume"))
            { CompleteRemote(cmd.id,"busy"); return; }
            int value = 0;
            switch (action)
            {
                case "start": case "resume":
                    if (!RemoteReady(link) || !LocalConfigValid(link) || cmd.rf != remoteRig.Power ||
                        cmd.freq != (int)engine.Status.Frequency) { CompleteRemote(cmd.id,"check"); return; }
                    value = cmd.rf; break;
                case "band":
                    if (!CatNative || !LocalConfigValid(link) || !link.Bands.Contains(cmd.value) || cmd.freq != (int)engine.Status.Frequency)
                    { CompleteRemote(cmd.id,"denied"); return; }
                    value = RemoteBands.Frequency(engine.Status.Mode,cmd.value);
                    if (value <= 0) { CompleteRemote(cmd.id,"denied"); return; }
                    break;
                case "power":
                    if (cmd.value < 1 || cmd.value > link.Cap) { CompleteRemote(cmd.id,"denied"); return; }
                    value = cmd.value; break;
                case "off":
                    cat.Reset(true);
                    catConfirmed=false;
                    if (usb!=null) usb.Sleep();
                    break;
                case "on":
                    if (!remoteRig.Sleeping) { CompleteRemote(cmd.id,"check"); return; }
                    cat.Reset(false);
                    catConfirmed=false;
                    if (usb!=null) usb.Suppressed=false;
                    break;
                default: CompleteRemote(cmd.id,"denied"); return;
            }
            remotePending = cmd.id;
            link.Interlocked = false;
            ReadRig(link,cmd,value,deadline);
        }

        void ReadRig(RemoteLink link, RemoteCommand cmd, int value, long deadline)
        {
            string controller = link.Controller;
            string name = cmd == null ? "read" : cmd.name;
            CatRecovery check=cat;
            int catEpoch=check.Epoch;
            long readStarted=icomClock.ElapsedMilliseconds;
            if (cmd == null) { rigReading = true; rigNext = link.Clock.ElapsedMilliseconds + 8500; }
            var lane=channel;
            Func<bool> valid = () => !lane.Retired && !link.Closed && link.Clock.ElapsedMilliseconds < deadline &&
                (cmd == null || !link.Interlocked && link.Controller == controller && remotePending == cmd.id);
            var worker = new Thread((ThreadStart)delegate {
                RigSnapshot snapshot;
                try
                {
                    using (lane.Enter(icomClock)) snapshot = new RemoteOmniRig().Execute(name,value,cmd == null ? 0 : cmd.freq,link.Cap,valid);
                }
                catch (Exception) { snapshot = new RigSnapshot(); }
                OnRemoteUi(link,delegate {
                    if (lane.Retired) return;
                    if (cmd == null) { rigReading = false; if (UsbBusy) return; }
                    else if (remotePending != cmd.id) return;
                    if (check!=cat || catEpoch!=check.Epoch && (cmd==null || name=="start" || name=="resume"))
                    {
                        if (cmd!=null) CompleteRemote(cmd.id,"stale");
                        rigNext=0;
                        return;
                    }
                    remoteRig = snapshot;
                    rigReadAt = link.Clock.ElapsedMilliseconds;
                    if (check.Sleeping && (name=="off" && snapshot.Result!="off_sent" ||
                        name=="read" && snapshot.Online && snapshot.Receive))
                    {
                        check.Reset(false);
                        if (usb!=null) usb.Suppressed=false;
                    }
                    if (cmd==null || name=="start" || name=="resume" || name=="band")
                        check.Radio(catEpoch,readStarted,snapshot);
                    if (cmd == null) return;
                    rigNext = rigReadAt + 2000;
                    if (!valid()) { CompleteRemote(cmd.id,"stale"); return; }
                    if (snapshot.Result != "ok" || name != "start" && name != "resume")
                    { CompleteRemote(cmd.id,snapshot.Result); return; }
                    if (!link.Live(rigReadAt) || !RemoteReady(link) || !LocalConfigValid(link))
                    { CompleteRemote(cmd.id,"check"); return; }
                    if (name == "resume")
                    {
                        if (!engine.Paused || !link.Owned) { CompleteRemote(cmd.id,"busy"); return; }
                        ChangePause();
                        CompleteRemote(cmd.id,"ok");
                        return;
                    }
                    if (!RemoteIdle()) { CompleteRemote(cmd.id,"busy"); return; }
                    remoteStartHz = cmd.freq;
                    remoteStartUntil = deadline;
                    link.OwnerLease = controller;
                    Log("Получена команда запуска из кабинета.");
                    StartAutomation();
                });
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        bool FinishRemoteStart()
        {
            var link = remote;
            if (link == null || !link.Owned || remotePending == null) return false;
            string id = remotePending;
            try
            {
                long now = link.Clock.ElapsedMilliseconds;
                if (now >= remoteStartUntil || link.Lost(now) || !RemoteIdle() || !RemoteReady(link) ||
                    remoteStartHz != (int)engine.Status.Frequency || !LocalConfigValid(link))
                    throw new InvalidOperationException("Состояние станции изменилось.");
                byte[] halt = QtPacket.Halt(clientId,schema);
                remoteStop = new RemoteStopGuard(link.Clock,link.Last,delegate { bridge.SendToClient(halt); });
                StartRadioSession(null);
                CompleteRemote(id,"ok");
            }
            catch (Exception e)
            {
                if (remoteStop != null) { remoteStop.Dispose(); remoteStop = null; }
                if (engine.Armed) StopTraced("Не удалось запустить удалённый сеанс.",true);
                link.OwnerLease = "";
                CompleteRemote(id,"check");
                Log("Запуск из кабинета отменён. " + e.Message);
            }
            return true;
        }
    }
}
