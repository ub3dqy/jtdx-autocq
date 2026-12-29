using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using JtdxAutoCq;

static class TargetProfileTests
{
    static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    static void Click(Form form, string name)
    {
        var button = (Button)form.Controls[name];
        Check(button.Enabled, name + " is disabled.");
        typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(button, new object[] { EventArgs.Empty });
    }

    static DxccCountries Table()
    {
        return DxccCountries.Parse(new[] {
            "Japan: 25: 45: AS: 36: -138: -9: JA:", "  JA,JE;",
            "Chile: 12: 14: SA: -34: 71: 4: CE:", "  CA,CE;",
            "New Zealand: 32: 60: OC: -41: -174: -12: ZL:", "  ZL;",
        });
    }

    static AutoCqOptions Sample()
    {
        return new AutoCqOptions {
            PriorityDxcc = new[] { "JA", "CE", "ZL" }, ExcludedDxcc = new[] { "ZL" },
            MonitorDxcc = new[] { "K", "JA" }, MonitorCalls = new[] { "W1ABC" },
            MonitorMasks = new[] { "9J*" }, MonitorOnePerBand = false, RunMinutes = 143,
            MonitorEnabled = false, PriorityAfter73 = false
        };
    }

    internal static void RunAll(Action<string, Action> run)
    {
        run("Priority transfer keeps existing DXCC, normalizes duplicates and skips only new exclusions", () => {
            var options = Sample();
            options.PriorityDxcc = new[] { "ja", "CE", "ce", " VP8/G ", "ZL", "", null };
            int blocked;
            var add = MonitorTargets.PriorityAdditions(options, options.MonitorDxcc, out blocked);
            Check(blocked == 1 && add.SequenceEqual(new[] { "CE", "VP8/G" }), "Unexpected additions.");
            var merged = options.MonitorDxcc.Concat(add).ToArray();
            Check(MonitorTargets.PriorityAdditions(options, merged, out blocked).Length == 0, "Transfer was not idempotent.");
            Check(options.PriorityDxcc[0] == "ja" && options.MonitorDxcc.Length == 2, "Source lists changed.");
        });

        run("Monitoring editor copies priorities once, preserves calls and masks, and can cancel the transfer", () => {
            var options = Sample();
            var profiles = new TargetProfiles(new List<TargetProfile>(), delegate { });
            using (var dialog = new MonitorTargetsDialog(options, profiles, Table))
            {
                Click(dialog, "AddPriorities");
                Check(!dialog.Controls["AddPriorities"].Enabled && dialog.Controls["SelectedCountries"].Text == "K, JA, CE",
                    "The transfer count or preview is wrong.");
                Check(dialog.Selection == null && options.MonitorDxcc.Length == 2, "Preview modified active targets.");
            }
            using (var dialog = new MonitorTargetsDialog(options, profiles, Table))
            {
                Click(dialog, "AddPriorities");
                Click(dialog, "ApplyTargets");
                dialog.Selection.ApplyMonitoring(options);
            }
            Check(options.MonitorDxcc.SequenceEqual(new[] { "K", "JA", "CE" }) && !options.MonitorOnePerBand
                && options.MonitorCalls.Single() == "W1ABC" && options.MonitorMasks.Single() == "9J*"
                && options.PriorityDxcc.SequenceEqual(new[] { "JA", "CE", "ZL" }) && !options.MonitorEnabled,
                "Transfer changed unrelated options or dropped a target.");
            var table = Table();
            var targets = new MonitorTargets(options, call => table.Find(call) == null ? null : table.Find(call).Prefix, null);
            Check(targets.CanTry("CA1XYZ") && targets.CanTry("W1ABC") && targets.CanTry("9J2AAA") && !targets.CanTry("ZL1ABC"),
                "Transferred entities did not reach actual target selection.");
            options.PriorityDxcc = new string[0];
            using (var dialog = new MonitorTargetsDialog(options, profiles, Table))
                Check(!dialog.Controls["AddPriorities"].Enabled, "An empty list enabled a transfer.");
        });

        run("DXCC priority profiles save the whole filtered selection and restore checks and search", () => {
            var options = Sample();
            var profiles = new TargetProfiles(new List<TargetProfile>(), delegate { });
            using (var dialog = new CountrySelectionDialog("DXCC", Table(), new[] { "JA" }, profiles))
            {
                dialog.Controls["Search"].Text = "chile";
                var list = (CheckedListBox)dialog.Controls["Countries"];
                Check(list.Items.Count == 1, "The filter was not applied.");
                list.SetItemChecked(0, true);
                dialog.Controls["ProfileName"].Text = "  Вечер  ";
                Click(dialog, "SaveProfile");
                Click(dialog, "ClearCountries");
                Check(dialog.SelectedPrefixes.Length == 0, "Clear did not reset the full selection.");
                Click(dialog, "LoadProfile");
                Check(dialog.SelectedPrefixes.SequenceEqual(new[] { "CE", "JA" }) && list.CheckedItems.Count == 2
                    && list.Items.Count == 3 && dialog.Controls["Search"].Text.Length == 0,
                    "The profile lost a filtered selection.");
                Check(profiles.Find("вечер").Name == "Вечер", "Name normalization failed.");
            }
            using (var dialog = new CountrySelectionDialog("Exclusions", Table(), options.ExcludedDxcc))
                Check(dialog.Controls["ProfileName"] == null && dialog.SelectedPrefixes.Single() == "ZL",
                    "The exclusions editor used priority profiles.");
        });

        run("Independent named target lists survive a restart and coexist with legacy operator profiles", () => {
            string directory = TestWorkspace.Create();
            var store = new AppPreferencesStore(directory);
            File.WriteAllText(Path.Combine(directory, "preferences.xml"),
                "<AppPreferences><AutomaticUpdates>false</AutomaticUpdates><Profiles><OperatorProfile>" +
                "<Name>General</Name><Options><RunMinutes>91</RunMinutes></Options></OperatorProfile></Profiles></AppPreferences>");
            var saved = store.Load();
            var priorities = new TargetProfiles(saved.PriorityProfiles, () => store.Save(saved));
            var monitoring = new TargetProfiles(saved.MonitorProfiles, () => store.Save(saved));
            var options = Sample();
            priorities.Save("Вечер", new TargetProfile { Dxcc = options.PriorityDxcc });
            priorities.Save("Утро", new TargetProfile { Dxcc = new[] { "PY" } });
            using (var dialog = new MonitorTargetsDialog(options, monitoring, Table))
            {
                dialog.Controls["ProfileName"].Text = "Вечер";
                Click(dialog, "SaveProfile");
                Click(dialog, "AddPriorities");
                dialog.Controls["Calls"].Text = "ja1abc,JA1ABC";
                dialog.Controls["Masks"].Text = "vk** k?abc";
                ((CheckBox)dialog.Controls["OncePerBand"]).Checked = true;
                dialog.Controls["ProfileName"].Text = "Утро";
                Click(dialog, "SaveProfile");
            }
            var restart = store.Load();
            Check(!restart.AutomaticUpdates && restart.Profiles.Single().Options.RunMinutes == 91
                && restart.PriorityProfiles.Count == 2 && restart.MonitorProfiles.Count == 2
                && restart.PriorityProfiles.Last().Dxcc.Single() == "PY", "Profile sets were lost or mixed.");
            var restored = new TargetProfiles(restart.MonitorProfiles, delegate { });
            using (var dialog = new MonitorTargetsDialog(options, restored, Table))
            {
                Check(dialog.Controls["ProfileName"].Text == "Вечер", "Matching selection was not recognized.");
                dialog.Controls["ProfileName"].Text = "Утро";
                Click(dialog, "LoadProfile");
                Click(dialog, "ApplyTargets");
                dialog.Selection.ApplyMonitoring(options);
            }
            Check(options.MonitorDxcc.SequenceEqual(new[] { "K", "JA", "CE" }) && options.MonitorOnePerBand
                && options.MonitorCalls.Single() == "JA1ABC" && options.MonitorMasks.SequenceEqual(new[] { "VK*", "K?ABC" })
                && !options.MonitorEnabled && !options.PriorityAfter73 && options.RunMinutes == 143
                && options.PriorityDxcc.Length == 3 && options.ExcludedDxcc.Single() == "ZL", "Profile crossed editor boundaries.");
            var active = new OperatorStateStore(directory);
            active.Save(options, new WaitingStation[0]);
            Check(active.Load().Options.MonitorDxcc.SequenceEqual(options.MonitorDxcc), "Applied targets did not persist.");
        });

        run("Preset and custom slash endings stay separate from masks, survive restart and clear on profile switch", () => {
            string directory = TestWorkspace.Create();
            var store = new AppPreferencesStore(directory);
            File.WriteAllText(Path.Combine(directory, "preferences.xml"),
                "<AppPreferences><MonitorProfiles><TargetProfile><Name>Old</Name><Masks><string>*/P</string></Masks>" +
                "</TargetProfile></MonitorProfiles></AppPreferences>");
            var prefs = store.Load();
            var profiles = new TargetProfiles(prefs.MonitorProfiles, () => store.Save(prefs));
            var options = new AutoCqOptions { MonitorMasks = new[] { "*/P" } };
            using (var dialog = new MonitorTargetsDialog(options, profiles, Table))
            {
                Check(dialog.Controls["ProfileName"].Text == "Old", "Legacy profile no longer recognized");
                ((CheckBox)dialog.Controls["SuffixP"]).Checked = true;
                ((CheckBox)dialog.Controls["SuffixMM"]).Checked = true;
                dialog.Controls["OtherSuffixes"].Text = "3, /qrpp; /MM";
                dialog.Controls["ProfileName"].Text = "Field";
                Click(dialog, "SaveProfile");
                Check(options.MonitorTargetCount == 1, "Saving an unapplied draft changed the active targets");
            }
            var restarted = new TargetProfiles(store.Load().MonitorProfiles, delegate { });
            using (var dialog = new MonitorTargetsDialog(options, restarted, Table))
            {
                dialog.Controls["ProfileName"].Text = "Field";
                Click(dialog, "LoadProfile");
                Check(((CheckBox)dialog.Controls["SuffixP"]).Checked && ((CheckBox)dialog.Controls["SuffixMM"]).Checked
                    && !((CheckBox)dialog.Controls["SuffixM"]).Checked && dialog.Controls["OtherSuffixes"].Text == "/3 /QRPP",
                    "Profile lost a preset or custom value");
                Click(dialog, "ApplyTargets");
                dialog.Selection.ApplyMonitoring(options);
            }
            var active = new OperatorStateStore(directory);
            active.Save(options, new WaitingStation[0]);
            var copy = active.Load().Options;
            copy.Copy().MonitorSuffixes[0] = "/AM";
            Check(copy.MonitorSuffixes.SequenceEqual(new[] { "/P", "/MM", "/3", "/QRPP" }) && copy.MonitorTargetCount == 5
                && copy.MonitorMasks.Single() == "*/P", "Active settings did not round-trip or share a mutable array");
            var combined = new MonitorTargets(copy, null, new[] { "W1AW/P" });
            Check(combined.CanTry("W2ABC/P"), "A completed mask suppressed new stations with the same suffix");
            using (var dialog = new MonitorTargetsDialog(copy, restarted, Table))
            {
                Check(dialog.Controls["ProfileName"].Text == "Field", "Suffixes were ignored when matching profiles");
                dialog.Controls["ProfileName"].Text = "Old";
                Click(dialog, "LoadProfile");
                Click(dialog, "ApplyTargets");
                dialog.Selection.ApplyMonitoring(copy);
            }
            Check(copy.MonitorSuffixes.Length == 0 && !new MonitorTargets(copy, null, new[] { "W1AW/P" }).CanTry("W2ABC/P"),
                "Loading a legacy profile retained the previous suffixes or changed legacy mask rules");
        });

        run("A malformed ending cannot widen a saved monitoring profile", () => {
            foreach (string bad in new[] { "/", "//P", "*/P", "/M?", "CALL/P", "/P/M", "/П" })
            {
                bool rejected = false;
                try { new AutoCqOptions { MonitorSuffixes = new[] { bad } }.Validate(); }
                catch (InvalidOperationException) { rejected = true; }
                Check(rejected, "Accepted an invalid ending " + bad);
            }
        });

        run("Target profiles reject invalid edits, replace by name and delete without modifying live arrays", () => {
            var prefs = new AppPreferences();
            var store = new AppPreferencesStore(TestWorkspace.Create());
            var profiles = new TargetProfiles(prefs.MonitorProfiles, () => store.Save(prefs));
            var draft = new TargetProfile { Dxcc = new[] { "K", "PY" } };
            profiles.Save("One", draft);
            draft.Dxcc[0] = "JA";
            Check(profiles.Find("one").Dxcc[0] == "K", "The saved profile shared an editable array.");
            profiles.Save("  ONE  ", draft);
            Check(profiles.All.Single().Dxcc[0] == "JA", "Case-insensitive replacement duplicated the profile.");
            bool failed = false;
            try { profiles.Save("one", new TargetProfile { Masks = new[] { "JA" } }); }
            catch (InvalidOperationException) { failed = true; }
            Check(failed && profiles.All.Single().Dxcc[0] == "JA", "An invalid mask overwrote the profile.");
            profiles.Delete(profiles.Find("one"));
            Check(!store.Load().MonitorProfiles.Any() && draft.Dxcc[0] == "JA", "Deletion did not survive a restart.");
        });

        run("A failed preference write rolls back edits to target profiles", () => {
            var before = new TargetProfile { Name = "Original", Dxcc = new[] { "K" } };
            var profiles = new TargetProfiles(new List<TargetProfile> { before }, () => { throw new IOException("test"); });
            foreach (Action operation in new Action[] {
                () => profiles.Save("Original", new TargetProfile()),
                () => profiles.Save("New", new TargetProfile()),
                () => profiles.Delete(before)
            })
            {
                try { operation(); throw new Exception("Save failure ignored."); }
                catch (IOException) { }
                Check(profiles.All.Single() == before, "Failed write left a stale selection in memory.");
            }
        });
    }
}
