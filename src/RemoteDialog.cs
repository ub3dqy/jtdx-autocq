using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    public sealed partial class MainForm
    {
        sealed class RemoteDialog : Form
        {
            readonly MainForm main;
            readonly bool preview;
            RemoteReply pair;
            readonly Label account = new Label(), status = new Label();
            readonly TextBox code = new TextBox { UseSystemPasswordChar = true, MaxLength = 32 };
            readonly NumericUpDown cap = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 20 };
            readonly CheckBox[] bands = new CheckBox[RemoteBands.Meters.Length];
            readonly CheckBox safe = new CheckBox { Text = "Усилитель отключён. Антенна согласована на выбранных диапазонах." };
            readonly Button connect = new Button(), allow = new Button();
            readonly Timer timer = new Timer { Interval = 500 };
            bool working;

            void Add(Control c,int x,int y,int w,int h)
            { c.SetBounds(x,y,w,h); Controls.Add(c); }

            void Caption(string value,int y)
            { Add(new Label { Text=value, Font=new Font("Segoe UI Semibold",12F) },24,y,600,28); }

            internal RemoteDialog(MainForm owner,bool demo)
            {
                main = owner; preview = demo;
                Text = "Удалённое управление · AutoCQ";
                Font = new Font("Segoe UI",10F); AutoScaleMode = AutoScaleMode.Dpi;
                ClientSize = new Size(658,565); FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = false;
                BackColor = Color.FromArgb(240,245,248); ForeColor = Color.FromArgb(21,38,58);
                BrandUi.ApplyIcon(this);
                Add(new Label { Text = "   IC-7300   /   Пульт AutoCQ", BackColor = Color.FromArgb(17,31,53),
                    ForeColor = Color.White, Font = new Font("Segoe UI Semibold",17F), TextAlign = ContentAlignment.MiddleLeft },0,0,658,64);
                Caption("1   Привяжите станцию к личному кабинету",80);
                Add(BrandUi.Link("Открыть пульт на ub3dqy.com",RemoteLink.Panel),25,113,270,26);
                Add(account,303,113,340,26);
                Add(code,26,146,396,32);
                Add(connect,436,141,196,36);
                Caption("2   Выберите диапазоны для этой антенны",196);
                for (int i=0;i<bands.Length;i++)
                {
                    int meters = RemoteBands.Meters[i];
                    var check = new CheckBox { Text = meters+" м", Checked = preview ? meters == 80 || meters == 40 :
                        owner.remote != null ? owner.remote.Bands.Contains(meters) : owner.engine.Status != null &&
                        RemoteBands.Frequency(owner.engine.Status.Mode,meters) == (int)owner.engine.Status.Frequency };
                    bands[i] = check;
                    Add(check,28+(i%5)*120,231+(i/5)*31,106,28);
                }
                Add(new Label { Text = "Предел RF POWER, %" },26,309,178,27);
                Add(cap,208,305,74,28);
                Add(new Label { Text="На запуск и смену мощности", ForeColor=Color.DimGray },304,309,322,25);
                Add(safe,26,345,616,30);
                Add(new Label { Text = "Оставьте компьютер и блок питания включёнными. Если пульт потеряет связь, AutoCQ остановит запущенный с сайта сеанс. Нужен запасной способ снять TX." },26,385,608,55);
                status.ForeColor = Teal; Add(status,26,441,608,50);
                Add(allow,26,503,302,40);
                allow.FlatStyle = FlatStyle.Flat; allow.ForeColor = Color.White;
                var help = new Button {Text="Справка"};
                help.Click += delegate { OpenGuide("remote","удалённое-управление"); };
                Add(help,365,503,120,40);
                var close = new Button { Text = "Закрыть", DialogResult = DialogResult.OK };
                Add(close,500,503,132,40); CancelButton = close;
                try { pair = preview ? new RemoteReply {owner="W1AAA"} : RemoteLink.Load(main.PairFile); }
                catch { status.Text = "Не удалось открыть ключ. Отвяжите станцию на сайте и получите новый код."; }
                if (owner.remote != null) cap.Value = owner.remote.Cap;
                safe.Checked = preview || owner.remote != null;
                if (preview) status.Text = "Привязка сохранена. Разрешите доступ, когда будете готовы.";
                connect.Click += PairStation;
                allow.Click += delegate {
                    try
                    {
                        if (main.remote != null) { main.DisableRemote(); safe.Checked=false; status.Text=main.remoteNote; }
                        else main.EnableRemote(pair, RemoteBands.Meters.Where((b,i)=>bands[i].Checked).ToArray(),(int)cap.Value);
                    }
                    catch (Exception ex) { status.Text = ex.Message; }
                    RefreshState();
                };
                timer.Tick += delegate { RefreshState(); };
                Disposed += delegate { timer.Dispose(); };
                FormClosing += delegate(object sender,FormClosingEventArgs e) { if (working) e.Cancel=true; };
                RefreshState();
                if (!preview) timer.Start();
            }

            void RefreshState()
            {
                bool active = main.remote != null;
                connect.Text = pair == null ? "Привязать по коду" : "Забыть привязку";
                connect.Enabled = !working && !active;
                code.Visible = pair == null;
                account.Text = pair == null ? "Вставьте одноразовый код в поле ниже" : "Кабинет · " + pair.owner;
                if (pair != null && !Controls.Contains(pairedInfo)) Add(pairedInfo,26,149,400,34);
                pairedInfo.Visible = pair != null;
                cap.Enabled = safe.Enabled = !active;
                foreach (var b in bands) b.Enabled = !active;
                allow.Text = active ? "Отключить удалённый доступ" : "Разрешить до закрытия AutoCQ";
                allow.BackColor = active ? Color.Firebrick : Teal;
                allow.Enabled = active || pair != null && safe.Checked && bands.Any(b=>b.Checked);
                if (active) status.Text = main.remoteNote + Environment.NewLine +
                    (main.remoteRig.Online && !main.CatNative ? main.CatNote :
                    main.remoteRig.Online ? "CAT · IC-7300 и JTDX     RF POWER " + main.remoteRig.Power + "%" :
                        "Нет подтверждения CAT. Проверьте питание, USB и OmniRig Rig 1.");
            }

            readonly Label pairedInfo = new Label { Text = "Привязка сохранена для этого пользователя Windows." };

            async void PairStation(object sender,EventArgs args)
            {
                if (preview || working || main.remote != null) return;
                if (pair != null)
                {
                    try
                    {
                        File.Delete(main.PairFile);
                        pair = null;
                        status.Text = "Ключ удалён с ПК. Нажмите «Отвязать станцию» и на сайте.";
                    }
                    catch { status.Text = "Не удалось удалить локальный ключ."; }
                    RefreshState();
                    return;
                }
                string text = code.Text.Trim().ToLowerInvariant();
                if (!Regex.IsMatch(text,@"\A[a-f0-9]{32}\z")) { status.Text="Вставьте код из 32 символов из своего кабинета."; return; }
                working = true; code.Clear(); RefreshState();
                status.Text = "Проверяю код…";
                try
                {
                    var p = await Task.Run(() => RemoteLink.Exchange(new { code = text },null));
                    RemoteLink.Save(main.PairFile,p);
                    pair = p;
                    status.Text = "Сверьте позывной кабинета с вашим. Доступ пока выключен.";
                }
                catch { status.Text = "Ошибка привязки. Проверьте соединение и получите новый код на сайте."; }
                finally { working=false; RefreshState(); }
            }
        }
    }
}
