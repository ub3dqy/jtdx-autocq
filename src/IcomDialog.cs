using System;
using System.Drawing;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        sealed class IcomDialog : Form
        {
            readonly MainForm main;
            readonly bool preview;
            readonly int previewWait;
            readonly Label note=new Label();
            readonly Label catState=new Label();
            readonly Button control=new Button();
            readonly NumericUpDown level=new NumericUpDown {Minimum=-45,Maximum=0,DecimalPlaces=1,Increment=0.1m};
            readonly CheckBox apply=new CheckBox {Text="При подготовке задавать уровень Pwr в JTDX"};
            readonly Timer timer=new Timer {Interval=500};
            void Add(Control c,int x,int y,int w,int h)
            { c.SetBounds(x,y,w,h); Controls.Add(c); }
            void Heading(string text,int y)
            { Add(new Label {Text=text,Font=new Font("Segoe UI Semibold",12F)},25,y,602,28); }

            internal IcomDialog(MainForm owner,bool demo,int waitSeconds=0)
            {
                main=owner; preview=demo; previewWait=waitSeconds;
                Text="IC-7300 · USB и запуск JTDX — AutoCQ";
                Font=new Font("Segoe UI",10F); AutoScaleMode=AutoScaleMode.Dpi;
                ClientSize=new Size(658,645); FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent; MaximizeBox=MinimizeBox=false;
                BackColor=Color.FromArgb(240,245,248); ForeColor=Color.FromArgb(21,38,58);
                BrandUi.ApplyIcon(this);
                Add(new Label {Text="   IC-7300   /   Связь со станцией",BackColor=Color.FromArgb(17,31,53),
                    ForeColor=Color.White,Font=new Font("Segoe UI Semibold",17F),TextAlign=ContentAlignment.MiddleLeft},0,0,658,60);
                Heading("Если пропадёт связь по USB",78);
                Add(new Label {Text="AutoCQ остановит автомат, проверит USB и связь через OmniRig. Если звук не вернётся, программа сможет один раз перезапустить JTDX на приёме. При обрыве во время передачи сразу проверьте TX на самом IC-7300."},26,114,604,64);
                note.ForeColor=Teal;
                Add(note,26,178,604,48);
                Add(control,26,231,336,38);
                control.FlatStyle=FlatStyle.Flat; control.ForeColor=Color.White;
                var help=new Button {Text="Справка"};
                help.Click+=delegate { OpenGuide("ic7300-usb","восстановление-usb-и-запуск-jtdx"); };
                Add(help,493,231,139,38);
                Heading("Связь JTDX с трансивером",286);
                catState.Padding=new Padding(10,6,8,4);
                Add(catState,26,317,606,55);
                Heading("При следующем запуске через «Подготовить»",386);
                int? saved=preview ? (int?)-222 : main.SavedLevel();
                apply.Checked=saved.HasValue;
                level.Value=(saved ?? -225)/10m;
                Add(apply,26,420,415,35); Add(level,449,423,108,32);
                Add(new Label {Text="дБ"},568,425,50,27);
                Add(new Label {Text="Укажите проверенный уровень звука для USB Audio CODEC. Если снять галочку, ползунок Pwr останется под управлением JTDX."},26,460,606,49);
                Add(new Label {Text="Закройте RS-BA1 через File → Exit. При запуске JTDX в FT8 или FT4 AutoCQ восстановит USB-D, FIL1 и полосу 3,2 кГц, а также уберёт сдвиг +55 Гц, даже если он остался с прошлого сеанса. RF POWER останется прежним."},26,518,606,71);
                var save=new Button {Text="Сохранить уровень"};
                var close=new Button {Text="Закрыть",DialogResult=DialogResult.Cancel};
                Add(save,252,593,223,38); Add(close,493,593,139,38);
                CancelButton=close;
                save.Click+=delegate {
                    if (preview) return;
                    if (apply.Checked && MessageBox.Show(this,"При каждом нажатии «Подготовить» уровень будет установлен на "+
                        level.Value.ToString("0.0")+" дБ. Это может увеличить выходную мощность. Сохранить для IC-7300?",
                        Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                    main.Guard(delegate {
                        main.SaveLevel(apply.Checked ? (int?)(level.Value*10) : null);
                        main.Log(apply.Checked ? "Уровень Pwr сохранён для следующей подготовки JTDX." : "Уровень Pwr задаёт JTDX.");
                        Close();
                    });
                };
                control.Click+=delegate {
                    if (preview) return;
                    if (main.usbPermission.Saved) main.Guard(main.DisableUsb);
                    else if (MessageBox.Show(this,
                        "Убедитесь, что IC-7300 на приёме, усилитель отключён, Time-Out Timer (CI-V) установлен на 3 минуты и вы можете независимо снять TX. При сбросе прервутся CAT и звук.\r\n\r\nПри необходимости AutoCQ повторно применит текущие настройки OmniRig и один раз перезапустит JTDX на приёме. Автомат останется выключенным.\r\n\r\nРазрешить восстановление USB и при следующих запусках AutoCQ?",
                        Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                        main.Guard(main.EnableUsb);
                    RefreshState();
                };
                apply.CheckedChanged+=delegate {RefreshState();};
                timer.Tick+=delegate {RefreshState();};
                Disposed+=delegate {timer.Dispose();};
                RefreshState();
                if (!preview) timer.Start();
            }
            void RefreshState()
            {
                bool waiting=preview ? previewWait>0 || previewWait==-2 : main.usb!=null && main.usb.AwaitingLink;
                bool checking=preview ? previewWait==-1 : main.repair!=null;
                bool ready=!waiting && !checking && (preview || main.cat!=null && main.CanStartRadio);
                catState.BackColor=ready ? Color.FromArgb(214,242,231) : Color.FromArgb(255,239,205);
                catState.ForeColor=ready ? Teal : Color.FromArgb(113,64,6);
                string summary=preview ? StartupDial.Summary(14074055,14074000) : main.startupSummary;
                catState.Text=checking ? "Автомат выключен. Для запуска нужны два подтверждения приёма, звука и совпадения частоты в JTDX и на IC-7300." :
                    !preview && main.repairBlocked ? "Запуск заблокирован. Проверьте TX, затем закройте JTDX. Восстановите связь в OmniRig и нажмите «1. Подготовить»." :
                    waiting ? "Автомат выключен. Проверяю связь с OmniRig. Для запуска нужны подтверждение приёма, звук и совпадение частоты с JTDX." :
                    ready && summary!=null && (preview || !main.engine.Armed) ? summary :
                    main.cat==null ? "Для IC-7300 выберите OmniRig Rig 1 в JTDX." :
                    main.engine.Armed && !main.engine.Paused && main.CatNative ? "CAT в JTDX работает. Сеанс идёт." :
                    main.CatNote+(ready ? "" : "\r\nДо проверки связи запуск заблокирован.");
                bool on=preview || main.usbPermission.Saved;
                note.Text=previewWait>0 ? OmniRigWaitNote(previewWait) :
                    previewWait==-2 ? UsbRecovery.RetryNote(2,179) :
                    previewWait<0 ? "JTDX запущен. Жду новые показания CAT и звука." :
                    preview ? "Восстановление USB включено по сохранённому разрешению. Порт COM5." :
                    !on && !hasRights ? "Для сброса USB запустите AutoCQ, LogHX и JTDX от имени администратора Windows." : main.usbNote;
                control.Text=on ? "Выключить восстановление USB" : "Разрешить восстановление USB";
                if (!preview && main.UsbBusy)
                    note.Text=main.RecoveryProgress()+"\r\n"+(main.OfferLocalRecovery() ?
                        "Если вы у трансивера и сняли TX, откройте «Приборы IC-7300»." : main.RecoveryDetail());
                control.BackColor=on ? Color.Firebrick : Teal;
                control.Enabled=!main.usbRunning;
                level.Enabled=apply.Checked;
            }
            readonly bool hasRights=IcomUsb.Admin();
        }
    }
}
