using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    internal abstract class TargetDialog : OperatorDialog
    {
        protected static readonly Color Muted = Color.FromArgb(65, 87, 107);
        protected static readonly Color Accent = Color.FromArgb(0, 100, 91);

        protected TargetDialog(string title, int height) : base(title, 660, height) { }

        protected void AddProfiles(TargetProfiles profiles, Func<TargetProfile> read, Action<TargetProfile> load)
        {
            const string hint = "Введите название нового профиля или выберите сохранённый из списка.";
            var name = new ComboBox { Name = "ProfileName", AccessibleName = "Название профиля",
                DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 48, MaxDropDownItems = 12 };
            Place(name, 20, 59, 244, 30);
            var status = LabelAt(hint, 20, 96, 620, 25);
            status.ForeColor = Muted;
            Action<string> refresh = value => {
                name.Items.Clear();
                name.Items.AddRange(profiles.All.Select(p => (object)p.Name).ToArray());
                name.Text = value;
            };
            var open = ButtonAt("Загрузить", 272, 54, 105, () => {
                var match = profiles.Find(name.Text);
                if (match == null) return;
                TryEdit(() => {
                    load(match.Snapshot());
                    status.Text = "Профиль загружен. Проверьте выбор и нажмите «Применить».";
                });
            });
            var save = ButtonAt("Сохранить профиль", 385, 54, 164, () => TryEdit(() => {
                string key = name.Text.Trim();
                var snapshot = read();
                if (profiles.Find(key) != null && !Confirm("Заменить профиль «" + key + "» текущим выбором?")) return;
                profiles.Save(key, snapshot);
                refresh(key);
                status.Text = "Профиль сохранён. Чтобы использовать этот выбор, нажмите «Применить».";
            }));
            var delete = ButtonAt("Удалить", 557, 54, 83, () => TryEdit(() => {
                var match = profiles.Find(name.Text);
                if (match == null || !Confirm("Удалить профиль «" + match.Name + "»?")) return;
                profiles.Delete(match);
                refresh("");
                status.Text = "Профиль удалён. Текущий выбор сохранён в окне.";
            }));
            open.Name = "LoadProfile"; save.Name = "SaveProfile"; delete.Name = "DeleteProfile";
            Action update = () => {
                open.Enabled = delete.Enabled = profiles.Find(name.Text) != null;
                save.Enabled = !String.IsNullOrWhiteSpace(name.Text);
                status.Text = open.Enabled ? "Нажмите «Загрузить», чтобы заменить выбор в окне данными профиля." : hint;
            };
            name.TextChanged += delegate { update(); };
            var current = read();
            var selected = profiles.All.FirstOrDefault(current.Matches);
            refresh(selected == null ? "" : selected.Name);
            update();
            if (selected != null) status.Text = "Чтобы сохранить другой набор, введите новое название профиля.";
        }

        bool Confirm(string question)
        {
            return MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        protected void TryEdit(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)) throw;
                MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        protected void AddFooter(Action apply, Action help = null)
        {
            int y = ClientSize.Height - 54;
            ButtonAt("Справка", 20, y, 100, help ?? (() => MainForm.OpenGuide("target-profiles", "профили-приоритетов-и-целей")));
            CancelButton = ButtonAt("Отмена", 388, y, 114, () => DialogResult = DialogResult.Cancel);
            var accept = ButtonAt("Применить", 510, y, 130, () => TryEdit(() => {
                apply();
                DialogResult = DialogResult.OK;
            }), true);
            accept.Name = "ApplyTargets";
            AcceptButton = accept;
        }
    }

    internal sealed class CountrySelectionDialog : TargetDialog
    {
        readonly HashSet<string> selected;
        readonly CheckedListBox matches = new CheckedListBox { CheckOnClick = true, IntegralHeight = false, Name = "Countries" };
        readonly TextBox search = new TextBox { AccessibleName = "Поиск DXCC", Name = "Search" };
        readonly DxccCountry[] countries;
        DxccCountry[] visible;
        readonly Label count;
        bool loading;

        internal string[] SelectedPrefixes { get { return selected.OrderBy(prefix => prefix).ToArray(); } }

        internal CountrySelectionDialog(string title, DxccCountries table, string[] prefixes, TargetProfiles profiles = null)
            : base(title, profiles == null ? 473 : 545)
        {
            countries = table.Countries.OrderBy(country => country.Name).ToArray();
            selected = new HashSet<string>(MonitorTargets.NormalizeDxcc(prefixes), StringComparer.OrdinalIgnoreCase);
            if (profiles != null)
                AddProfiles(profiles, () => new TargetProfile { Dxcc = SelectedPrefixes }, profile => {
                    selected.Clear();
                    selected.UnionWith(profile.Dxcc);
                    if (search.Text.Length == 0) Filter();
                    else search.Clear();
                });
            int y = profiles == null ? 54 : 126;
            LabelAt("Поиск по названию DXCC или основному префиксу", 20, y, 432, 25);
            count = LabelAt("", 455, y, 185, 25);
            count.TextAlign = ContentAlignment.TopRight;
            count.ForeColor = Accent;
            Place(search, 20, y + 26, 620, 28);
            Place(matches, 20, y + 61, 620, 289);
            matches.ItemCheck += delegate(object sender, ItemCheckEventArgs args) {
                if (loading) return;
                if (args.NewValue == CheckState.Checked) selected.Add(visible[args.Index].Prefix);
                else selected.Remove(visible[args.Index].Prefix);
                UpdateCount();
            };
            search.TextChanged += delegate { Filter(); };
            ButtonAt("Снять все", 128, y + 365, 110, () => { selected.Clear(); Filter(); }).Name = "ClearCountries";
            AddFooter(delegate { });
            Filter();
            ActiveControl = search;
        }

        void UpdateCount() { count.Text = "Выбрано DXCC · " + selected.Count; }

        void Filter()
        {
            string query = search.Text.Trim();
            visible = countries.Where(country => country.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || country.Prefix.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            loading = true;
            matches.BeginUpdate();
            try
            {
                matches.Items.Clear();
                foreach (var country in visible)
                    matches.Items.Add(country.Name + "  ·  " + country.Prefix, selected.Contains(country.Prefix));
            }
            finally { matches.EndUpdate(); loading = false; }
            UpdateCount();
        }
    }

    internal sealed class MonitorTargetsDialog : TargetDialog
    {
        static readonly char[] Separators = { ' ', '\r', '\n', '\t', ',', ';' };
        static readonly string[] CommonSuffixes = { "/P", "/M", "/MM", "/AM", "/QRP", "/R", "/A", "/LH" };
        readonly CheckBox[] suffixes = new CheckBox[CommonSuffixes.Length];
        readonly TextBox other = new TextBox { Name = "OtherSuffixes", AccessibleName = "Другие окончания после дроби",
            CharacterCasing = CharacterCasing.Upper };
        readonly AutoCqOptions options;
        readonly TextBox calls = Editor("Calls", "Точные позывные"), masks = Editor("Masks", "Маски позывных");
        readonly CheckBox once = new CheckBox { Text = "Одна связь на цель на диапазоне", Name = "OncePerBand" };
        readonly TextBox selected = new TextBox { Name = "SelectedCountries", AccessibleName = "Выбранные DXCC",
            ReadOnly = true, BackColor = Color.White, Multiline = true, ScrollBars = ScrollBars.Vertical };
        readonly Button add;
        readonly Label count, summary;
        string[] countries;
        internal TargetProfile Selection { get; private set; }

        static TextBox Editor(string name, string title)
        {
            return new TextBox { Name = name, AccessibleName = title, Multiline = true,
                ScrollBars = ScrollBars.Vertical, CharacterCasing = CharacterCasing.Upper };
        }

        internal MonitorTargetsDialog(AutoCqOptions options, TargetProfiles profiles, Func<DxccCountries> table)
            : base("Цели мониторинга", 606)
        {
            this.options = options;
            ButtonAt("Выбрать DXCC…", 20, 125, 150, () => TryEdit(() => {
                using (var picker = new CountrySelectionDialog("Страны DXCC для мониторинга", table(), countries))
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    countries = picker.SelectedPrefixes;
                    ShowCountries(0);
                }
            }));
            add = ButtonAt("Добавить приоритетные DXCC", 178, 125, 274, AddPriorities);
            add.Name = "AddPriorities";
            count = LabelAt("", 460, 125, 180, 35);
            count.ForeColor = Accent;
            count.TextAlign = ContentAlignment.MiddleRight;
            Place(selected, 20, 169, 620, 48);
            summary = LabelAt("", 20, 222, 620, 25);
            LabelAt("Точные позывные", 20, 249, 300, 24);
            LabelAt("Маски позывных", 337, 249, 303, 24);
            Place(calls, 20, 275, 303, 68);
            Place(masks, 337, 275, 303, 68);
            LabelAt("Через пробел, запятую или с новой строки", 20, 348, 314, 26).ForeColor = Muted;
            LabelAt("* — любое число знаков, ? — один знак", 337, 348, 303, 26).ForeColor = Muted;
            LabelAt("Станции с дробью", 20, 380, 185, 25).ForeColor = Accent;
            LabelAt("Каждый полный позывной считается отдельной целью.", 210, 380, 430, 25).ForeColor = Muted;
            for (int i = 0; i < suffixes.Length; i++)
            {
                string suffix = CommonSuffixes[i];
                suffixes[i] = new CheckBox { Name = "Suffix" + suffix.Substring(1), Text = suffix };
                Place(suffixes[i], 20 + i * 79, 406, 67, 28);
            }
            LabelAt("Другие", 20, 444, 68, 25);
            Place(other, 89, 441, 234, 28);
            LabelAt("Через пробел, например /3 /QRPP", 337, 444, 303, 25).ForeColor = Muted;
            Place(once, 20, 484, 620, 25);
            LabelAt("Для вызова достаточно совпадения с одной из выбранных целей.", 20, 515, 620, 25).ForeColor = Muted;
            ShowTargets(new TargetProfile { Dxcc = options.MonitorDxcc, Calls = options.MonitorCalls,
                Masks = options.MonitorMasks, Suffixes = options.MonitorSuffixes, OnePerBand = options.MonitorOnePerBand }.Snapshot());
            AddProfiles(profiles, ReadTargets, ShowTargets);
            AddFooter(() => Selection = ReadTargets(),
                () => MainForm.OpenGuide("monitor-suffixes", "станции-с-дробью-в-позывном"));
        }

        void ShowTargets(TargetProfile profile)
        {
            countries = profile.Dxcc;
            calls.Text = String.Join(Environment.NewLine, profile.Calls);
            masks.Text = String.Join(Environment.NewLine, profile.Masks);
            foreach (var box in suffixes) box.Checked = profile.Suffixes.Contains(box.Text);
            other.Text = String.Join(" ", profile.Suffixes.Except(CommonSuffixes));
            once.Checked = profile.OnePerBand;
            ShowCountries(0);
        }

        void AddPriorities()
        {
            int excluded;
            string[] additions = MonitorTargets.PriorityAdditions(options, countries, out excluded);
            countries = countries.Concat(additions).ToArray();
            ShowCountries(additions.Length);
        }

        void ShowCountries(int added)
        {
            selected.Text = String.Join(", ", countries);
            count.Text = "Выбрано DXCC · " + countries.Length;
            int excluded;
            int missing = MonitorTargets.PriorityAdditions(options, countries, out excluded).Length;
            add.Enabled = missing != 0;
            summary.ForeColor = added == 0 ? Muted : Accent;
            summary.Text = (added > 0 ? "Добавлено из приоритетов · " + added
                : options.PriorityDxcc.Length == 0 ? "Список «Приоритетные DXCC» пока пуст."
                : missing > 0 ? "Можно добавить из приоритетов · " + missing
                : "В списке приоритетов нет новых целей.")
                + (excluded == 0 ? "" : "    Пропущено по исключениям · " + excluded);
        }

        TargetProfile ReadTargets()
        {
            return new TargetProfile {
                Dxcc = countries, Calls = calls.Text.Split(Separators, StringSplitOptions.RemoveEmptyEntries),
                Masks = masks.Text.Split(Separators, StringSplitOptions.RemoveEmptyEntries),
                Suffixes = suffixes.Where(box => box.Checked).Select(box => box.Text)
                    .Concat(other.Text.Split(Separators, StringSplitOptions.RemoveEmptyEntries)).ToArray(),
                OnePerBand = once.Checked
            }.Snapshot();
        }
    }
}
