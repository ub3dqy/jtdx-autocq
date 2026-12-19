using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    // Status 3 means "not responding". Only offer a wake-up, never infer
    // that the radio is off from a timeout, a missing COM port or a TX.
    internal static class LocalPower
    {
        internal static string ActionFor(RigSnapshot proof)
        {
            if (proof == null) return "";
            if (proof.Sleeping && !proof.Online && !proof.Receive && proof.Result=="cat") return "on";
            return proof.Result=="ok" && proof.Online && proof.Receive && !proof.Sleeping && proof.Hertz>0 ? "off" : "";
        }

        internal static string Block(bool armed, bool remote, bool busy, bool jtdx, bool connected, RadioStatus status)
        {
            if (armed) return "Сначала остановите автомат. Пауза оставляет сеанс открытым.";
            if (remote) return "Сначала отключите удалённый доступ в AutoCQ.";
            if (busy) return "Дождитесь окончания настройки IC-7300 или восстановления USB.";
            if (jtdx && (!connected || status==null)) return "Нет свежего статуса JTDX. Дождитесь подключения или закройте JTDX.";
            if (jtdx && (status.TxEnabled || status.Transmitting || status.Watchdog))
                return "Остановите передачу в JTDX и убедитесь, что трансивер на приёме.";
            return "";
        }

        internal static bool Verified(string action, RigSnapshot current)
        {
            return action=="on" ? ActionFor(current)=="off" : action=="off" && ActionFor(current)=="on";
        }
    }

    public sealed partial class MainForm
    {
        bool localStandby, powerBusy;
        volatile int powerEpoch;

        void AddIcomPowerButton(LinkLabel author)
        {
            if (!demo)
            {
                try { IcomUsb.ConfiguredPort(); }
                catch (Exception) { return; } // Leave the header of other stations unchanged.
            }
            heading.Width=136;
            author.SetBounds(217,23,105,33);
            updatesButton.SetBounds(499,23,152,33);
            sessionInfo.SetBounds(656,16,278,45);
            var button=new Button {Text="Питание IC-7300",Name="icomPower"};
            button.SetBounds(334,23,154,33);
            button.Anchor=AnchorStyles.Right | AnchorStyles.Top;
            StyleButton(button,Color.FromArgb(25,65,77),Mint,Color.FromArgb(63,143,143));
            updatesTip.SetToolTip(button,"Включить или выключить IC-7300 через OmniRig Rig 1");
            button.Click+=delegate { Guard(delegate {
                using (var window = new PowerDialog(this)) window.ShowDialog(this);
            }); };
            header.Controls.Add(button);
            AddMeterButton();
        }

        Form PowerDemoForm() { return new PowerDialog(this); }

        string PowerBlock()
        {
            return LocalPower.Block(engine.Armed || startingWithHistory || closeWhenDone,
                remote!=null || remotePending!=null, UsbBusy || correctingDial || usbRestoring,
                jtdxPresent, RemoteConnected() && nativeStatusSeen && cat!=null, engine.Status);
        }

        void CancelPowerRequest() { ++powerEpoch; }
        void CheckPowerRequest()
        {
            if (powerBusy && PowerBlock()!="") CancelPowerRequest();
        }

        void LocalStandby(bool sleep)
        {
            localStandby=sleep;
            ++dialEpoch;
            startupDial=null;
            ++usbEpoch;
            ++usbPollEpoch;
            usbReading=false;
            if (usb!=null)
            {
                if (sleep) usb.Sleep();
                else { usb.Suppressed=false; nextUsbCheck=0; }
            }
            if (cat!=null) cat.Reset(sleep);
            catConfirmed=false;
            catReadAfter=0;
        }

        sealed class PowerDialog : Form
        {
            readonly MainForm main;
            readonly Label state=new Label(), detail=new Label();
            readonly Button switchPower=new Button(), refresh=new Button {Text="Проверить"};
            readonly Timer timer=new Timer {Interval=200};
            IcomUsb target;
            RigSnapshot proof;
            string waiting="";
            long next, until, deadline;
            bool pending, sending;
            int request;
            long Now {get {return main.icomClock.ElapsedMilliseconds;}}

            internal PowerDialog(MainForm owner)
            {
                main=owner;
                Text="Питание IC-7300 — AutoCQ";
                Font=new Font("Segoe UI",10F); AutoScaleMode=AutoScaleMode.Dpi;
                ClientSize=new Size(594,300); FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent; MaximizeBox=MinimizeBox=false;
                BackColor=Color.FromArgb(240,245,248); ForeColor=Ink;
                BrandUi.ApplyIcon(this);
                var title=new Label {Text="   IC-7300    /    Питание",BackColor=Navy,ForeColor=Color.White,
                    Font=new Font("Segoe UI Semibold",16F),TextAlign=ContentAlignment.MiddleLeft};
                var line=new Label {Text="OmniRig  ·  Rig 1",BackColor=Navy,ForeColor=Mint,TextAlign=ContentAlignment.MiddleRight};
                title.SetBounds(0,0,386,57); line.SetBounds(386,0,208,57);
                line.Padding=new Padding(0,0,24,0);
                state.SetBounds(24,73,548,30); state.Font=new Font("Segoe UI Semibold",12F);
                detail.SetBounds(25,110,544,62);
                var hint=new Label {Text="Оставьте блок питания включённым и USB-кабель подключённым. Автомат запускается отдельно.",ForeColor=Slate};
                hint.SetBounds(25,178,544,51);
                var help=new Button {Text="Справка"};
                var close=new Button {Text="Закрыть",DialogResult=DialogResult.Cancel};
                switchPower.SetBounds(24,239,200,38); refresh.SetBounds(235,239,120,38);
                help.SetBounds(367,239,94,38); close.SetBounds(473,239,97,38);
                CancelButton=close;
                Controls.AddRange(new Control[]{title,line,state,detail,hint,switchPower,refresh,help,close});
                help.Click+=delegate { main.Guard(()=>OpenGuide("ic7300-power","питание-ic-7300")); };
                switchPower.Click+=delegate { Change(); };
                refresh.Click+=delegate { Query("read"); };
                timer.Tick+=delegate { TickPower(); };
                FormClosing+=delegate(object sender,FormClosingEventArgs e) {
                    if (e.CloseReason==CloseReason.UserClosing && pending && sending) e.Cancel=true;
                };
                FormClosed+=delegate { timer.Stop(); if (pending) Cancel(); };
                Disposed+=delegate { timer.Dispose(); };
                if (main.demo)
                {
                    ShowProof(new RigSnapshot {Sleeping=true});
                    refresh.Enabled=false;
                }
                else
                {
                    Set("Проверяю связь…","",false);
                    Shown+=delegate { timer.Start(); Query("read"); };
                }
            }

            void Set(string heading,string text,bool canRead,string action="")
            {
                state.Text=heading; detail.Text=text;
                state.ForeColor=action=="" ? Ink : Teal;
                switchPower.Enabled=action!="";
                switchPower.Text=action=="off" ? "Выключить IC-7300" : action=="on" ? "Включить IC-7300" : "Питание IC-7300";
                StyleButton(switchPower,action==""?Color.FromArgb(222,231,236):action=="off"?Color.FromArgb(144,54,43):Teal,
                    Color.White,action==""?Color.FromArgb(201,213,224):action=="off"?Color.FromArgb(144,54,43):Teal);
                refresh.Enabled=canRead;
            }

            void ShowProof(RigSnapshot snapshot)
            {
                proof=snapshot;
                string action=LocalPower.ActionFor(proof);
                if (action=="on")
                    Set("Трансивер не отвечает","Если IC-7300 выключен, нажмите «Включить IC-7300». Если экран уже горит, проверьте USB и настройки OmniRig.",true,action);
                else if (action=="off")
                {
                    string hz=(proof.Hertz/1000000m).ToString("F6",CultureInfo.GetCultureInfo("ru-RU"))+" МГц";
                    Set("IC-7300 на приёме   ·   "+hz,
                        main.jtdxPresent ? "Перед выключением убедитесь, что работа в эфире завершена." :
                        "Для работы закройте это окно, нажмите «1. Подготовить» и запустите JTDX из LogHX.",true,action);
                }
                else Fail("Проверьте приём на IC-7300, USB и настройки OmniRig Rig 1.");
            }

            void Fail(string why)
            {
                waiting=""; proof=null;
                Set("Питание не подтверждено",why,true);
                main.Log("IC-7300. "+why);
            }

            void Change()
            {
                if (main.demo || pending || waiting!="") return;
                string action=LocalPower.ActionFor(proof);
                if (action=="") return;
                switchPower.Enabled=false;
                if (action=="off" && MessageBox.Show(this,"Выключить IC-7300? Блок питания останется включённым.",
                    Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                { ShowProof(proof); return; }
                Query(action);
            }

            void Cancel()
            {
                main.CancelPowerRequest();
                main.powerBusy=pending=false;
            }

            void TickPower()
            {
                if (pending)
                {
                    if (Now<deadline && request==main.powerEpoch) return;
                    Cancel();
                    Fail("Запрос прерван или время ожидания истекло. Проверьте состояние трансивера.");
                }
                else if (waiting!="")
                {
                    if (Now>=until) Fail("За 30 секунд состояние не изменилось. Проверьте экран IC-7300 и нажмите «Проверить».");
                    else if (Now>=next) Query("read");
                }
            }

            void Query(string action)
            {
                if (pending || main.demo) return;
                string block=main.PowerBlock();
                if (block!="") { Fail(block); return; }
                bool present=main.jtdxPresent;
                if (action=="off" && present && (!main.CatNative || proof.Hertz!=(long)main.engine.Status.Frequency))
                { Fail("Сверьте частоту и CAT в JTDX или закройте JTDX перед выключением."); return; }

                var lane=main.channel;
                int token=request=++main.powerEpoch;
                int usbToken=main.usbEpoch;
                bool verify=waiting!="";
                long end=deadline=verify ? Math.Min(until,Now+8000) : Now+8000;
                sending=action!="read";
                int expected=action=="off" ? proof.Hertz : 0;
                var previous=target;
                main.powerBusy=pending=true;
                if (waiting=="")
                    Set(action=="read"?"Проверяю связь…":action=="on"?"Включаю IC-7300…":"Выключаю IC-7300…",
                        "Жду ответа OmniRig.",false);

                main.IcomWorker(delegate {
                    RigSnapshot result=null;
                    IcomUsb found=null;
                    string error=null;
                    try
                    {
                        Func<bool> valid=()=>!lane.Retired && main.powerEpoch==token && main.usbEpoch==usbToken &&
                            Now<end && JtdxPatcher.IsRunning()==present;
                        if (present && !main.JtdxOutputRig())
                            throw new InvalidOperationException("В JTDX выберите OmniRig Rig 1 или закройте JTDX.");
                        RemoteOmniRig.VerifyAccess();
                        found=IcomUsb.Find();
                        if (previous!=null && (action!="read" || verify) && !previous.Same(found))
                            throw new InvalidOperationException("Сменился USB-порт или трансивер. Нажмите «Проверить».");
                        using (lane.Enter(main.icomClock))
                            if (valid()) result=new RemoteOmniRig().Execute(action,0,expected,100,valid);
                    }
                    catch (InvalidOperationException e) { error=e.Message; }
                    catch (Exception) { error="Нет ответа OmniRig. Проверьте LogHX, USB и настройки Rig 1."; }
                    main.IcomReturn(delegate {
                        if (IsDisposed || !pending || request!=token) return;
                        main.powerBusy=pending=false;
                        if (token!=main.powerEpoch || lane.Retired || Now>=end)
                        { Fail("Запрос прерван или время ожидания истекло. Проверьте состояние трансивера."); return; }
                        if (error!=null)
                        {
                            if (verify && Now<until) { next=Now+1800; return; }
                            Fail(error); return;
                        }
                        if (result==null)
                        { Fail("Состояние станции изменилось. Проверьте питание и нажмите «Проверить»."); return; }
                        target=found;
                        Finish(action,result);
                    });
                });
            }

            void Finish(string action,RigSnapshot result)
            {
                if (action!="read")
                {
                    if (result.Result!=action+"_sent")
                    { Fail("Команда не выполнена. Проверьте частоту и приём, затем нажмите «Проверить»."); return; }
                    // Suppress recovery while the radio deliberately leaves the bus.
                    // Only a new positive read can end this state.
                    main.LocalStandby(true);
                    waiting=action;
                    until=Now+30000; next=Now+2000;
                    string note=action=="on"?"Команда включения отправлена.":"Команда выключения отправлена.";
                    main.Log("IC-7300. "+note);
                    Set(note,"Проверяю состояние трансивера. Повторно нажимать кнопку не нужно.",false);
                    return;
                }
                if (waiting!="" && !LocalPower.Verified(waiting,result))
                {
                    next=Now+1800;
                    return;
                }
                bool off=waiting=="off", on=waiting=="on";
                waiting="";
                if (main.localStandby && LocalPower.ActionFor(result)=="off") main.LocalStandby(false);
                ShowProof(result);
                if (on) main.Log(state.Text);
                if (off)
                {
                    state.Text="Команда отправлена. Ответов больше нет";
                    detail.Text="Проверьте, что экран трансивера погас. Для следующего включения оставьте USB и блок питания подключёнными.";
                    main.Log("Команда выключения IC-7300 отправлена. Ответов больше нет.");
                }
            }
        }
    }
}
