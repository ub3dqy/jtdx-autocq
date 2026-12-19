using System;
using System.Drawing;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        sealed class MeterLimitsDialog : Form
        {
            readonly MainForm main;
            readonly CheckBox enabled=new CheckBox();
            readonly NumericUpDown swr, power, delay;
            readonly Label hint;

            internal MeterLimitsDialog(MainForm owner)
            {
                main=owner;
                Text="Защита передачи IC-7300   ·   AutoCQ"+(owner.demo ? "   [ДЕМО]" : "");
                Icon=owner.Icon;
                FormBorderStyle=FormBorderStyle.FixedDialog;
                StartPosition=FormStartPosition.CenterParent;
                MaximizeBox=MinimizeBox=false;
                AutoScaleMode=AutoScaleMode.Dpi;
                Font=new Font("Segoe UI",10F);
                BackColor=Color.FromArgb(239,245,248);
                ForeColor=Ink;
                ClientSize=new Size(598,424);
                var title=Line("IC-7300    /    Защита передачи",0,0,598,58);
                title.BackColor=Navy;
                title.ForeColor=Color.White;
                title.Padding=new Padding(17,0,0,0);
                title.Font=new Font("Segoe UI Semibold",16F);
                var settings=owner.meterHistory.Limits;
                enabled.Text="Останавливать передачу JTDX и выключать автомат";
                enabled.Font=new Font("Segoe UI Semibold",11F);
                enabled.Checked=settings.StopTx;
                enabled.SetBounds(23,69,557,32);
                Controls.Add(enabled);
                hint=Line("",23,101,552,39);
                enabled.CheckedChanged+=delegate { Hint(); };
                Hint();
                swr=Number("КСВ достиг этого значения",151,1.1M,3M,0.1M,settings.SwrTenths/10M);
                power=Number("Выходная мощность Po не выше, %",190,0,99,1,settings.LowPo);
                delay=Number("Сколько секунд ждать при низкой Po",229,1M,4M,0.5M,settings.DelayMs/1000M);
                Line("По КСВ защита срабатывает при первом измерении. Для мощности задайте порог по шкале Po. Если оставить 0, защита сработает только при полном пропадании мощности.",23,268,552,62);
                Line("При потере USB сразу проверьте TX на самом трансивере.",23,329,556,33).ForeColor=Color.DarkRed;
                var defaults=ActionButton("По умолчанию",23,150);
                var help=ActionButton("Справка",184,114);
                help.Click+=delegate { main.Guard(()=>OpenGuide("ic7300-protection","защита-передачи-ic-7300")); };
                defaults.Click+=delegate { enabled.Checked=true; swr.Value=2; power.Value=0; delay.Value=2; };
                var cancel=ActionButton("Отмена",319,113);
                cancel.DialogResult=DialogResult.Cancel;
                CancelButton=cancel;
                var save=ActionButton("Сохранить",442,133);
                StyleButton(save,Teal,Color.White,Teal);
                save.Click+=delegate {
                    try
                    {
                        main.SaveMeterLimits(new MeterLimits { StopTx=enabled.Checked,SwrTenths=(int)(swr.Value*10),
                            LowPo=(int)power.Value,DelayMs=(int)(delay.Value*1000) });
                        DialogResult=DialogResult.OK;
                    }
                    catch (Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
                };
            }

            void Hint()
            {
                hint.Text=enabled.Checked ? "Защита работает и при закрытом окне приборов, пока AutoCQ подключён к JTDX через OmniRig Rig 1." :
                    "Будут только предупреждения в открытом окне приборов. AutoCQ не остановит передачу при превышении порога.";
                hint.ForeColor=enabled.Checked ? Teal : Color.DarkRed;
            }

            Label Line(string text,int x,int y,int width,int height)
            {
                var label=new Label { Text=text,TextAlign=ContentAlignment.MiddleLeft };
                label.SetBounds(x,y,width,height);
                Controls.Add(label);
                return label;
            }
            NumericUpDown Number(string text,int y,decimal min,decimal max,decimal step,decimal value)
            {
                Line(text,23,y,395,28);
                var field=new NumericUpDown { Minimum=min,Maximum=max,Increment=step,
                    DecimalPlaces=step<1 ? 1 : 0,Value=value,TextAlign=HorizontalAlignment.Center };
                field.SetBounds(443,y,132,28);
                Controls.Add(field);
                return field;
            }
            Button ActionButton(string text,int x,int w)
            {
                var b=new Button { Text=text };
                b.SetBounds(x,373,w,35);
                StyleButton(b,Color.White,Ink,Color.FromArgb(183,202,210));
                Controls.Add(b);
                return b;
            }
        }
    }
}
