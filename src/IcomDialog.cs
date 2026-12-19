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
            readonly Label note=new Label();
            readonly Button control=new Button();
            readonly NumericUpDown level=new NumericUpDown {Minimum=-45,Maximum=0,DecimalPlaces=1,Increment=0.1m};
            readonly CheckBox apply=new CheckBox {Text="При подготовке задавать уровень Pwr в JTDX"};
            readonly Timer timer=new Timer {Interval=500};
            void Add(Control c,int x,int y,int w,int h)
            { c.SetBounds(x,y,w,h); Controls.Add(c); }
            void Heading(string text,int y)
            { Add(new Label {Text=text,Font=new Font("Segoe UI Semibold",12F)},25,y,602,28); }

            internal IcomDialog(MainForm owner,bool demo)
            {
                main=owner; preview=demo;
                Text="IC-7300 · USB и запуск JTDX — AutoCQ";
                Font=new Font("Segoe UI",10F); AutoScaleMode=AutoScaleMode.Dpi;
                ClientSize=new Size(658,563); FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent; MaximizeBox=MinimizeBox=false;
                BackColor=Color.FromArgb(240,245,248); ForeColor=Color.FromArgb(21,38,58);
                BrandUi.ApplyIcon(this);
                Add(new Label {Text="   IC-7300   /   Связь со станцией",BackColor=Color.FromArgb(17,31,53),
                    ForeColor=Color.White,Font=new Font("Segoe UI Semibold",17F),TextAlign=ContentAlignment.MiddleLeft},0,0,658,60);
                Heading("Если пропадёт связь по USB",78);
                Add(new Label {Text="AutoCQ остановит автомат и один раз попробует переподключить трансивер. Передача сама не возобновится. Разрешение сохранится после перезапуска для этого IC-7300 и USB-порта."},26,114,604,64);
                note.ForeColor=Teal;
                Add(note,26,178,604,48);
                Add(control,26,231,336,38);
                control.FlatStyle=FlatStyle.Flat; control.ForeColor=Color.White;
                var help=new Button {Text="Справка"};
                help.Click+=delegate { OpenGuide("ic7300-usb","восстановление-usb-и-запуск-jtdx"); };
                Add(help,493,231,139,38);
                Heading("При следующем запуске через «Подготовить»",291);
                int? saved=preview ? (int?)-222 : main.SavedLevel();
                apply.Checked=saved.HasValue;
                level.Value=(saved ?? -225)/10m;
                Add(apply,26,330,415,35); Add(level,449,333,108,32);
                Add(new Label {Text="дБ"},568,335,50,27);
                Add(new Label {Text="Укажите проверенное положение ползунка для USB Audio CODEC. Это уровень звука, а RF POWER задаётся отдельно. Без галочки действует настройка JTDX."},26,379,606,62);
                Add(new Label {Text="При сдвиге на +55 Гц после проверки OmniRig AutoCQ вернёт исходную частоту FT8 или FT4, если подтвердит её до запуска и после него."},26,447,602,49);
                var save=new Button {Text="Сохранить уровень"};
                var close=new Button {Text="Закрыть",DialogResult=DialogResult.Cancel};
                Add(save,252,507,223,38); Add(close,493,507,139,38);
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
                        "Убедитесь, что IC-7300 на приёме, усилитель отключён, Time-Out Timer (CI-V) установлен на 3 минуты и вы можете независимо снять TX. При сбросе прервутся CAT и звук.\r\n\r\nРазрешить автоматическое восстановление USB и при следующих запусках AutoCQ? Отменить разрешение можно кнопкой «Выключить восстановление USB».",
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
                bool on=preview || main.usbPermission.Saved;
                note.Text=preview ? "Восстановление USB включено по сохранённому разрешению. Порт COM5." :
                    !on && !hasRights ? "Для сброса USB запустите AutoCQ, LogHX и JTDX от имени администратора Windows." : main.usbNote;
                control.Text=on ? "Выключить восстановление USB" : "Разрешить восстановление USB";
                control.BackColor=on ? Color.Firebrick : Teal;
                control.Enabled=!main.usbRunning;
                level.Enabled=apply.Checked;
            }
            readonly bool hasRights=IcomUsb.Admin();
        }
    }
}
