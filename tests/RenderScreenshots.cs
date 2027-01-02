using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using JtdxAutoCq;

// Render the real demo forms offscreen without opening a UDP connection or using a radio.
static class RenderScreenshots
{
    static object Field(object value,string name){return value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);}
    static object Invoke(object value,string name,params object[] arguments){return value.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(value,arguments);}
    static void Save(Form form,string path, bool showOffscreen = false)
    {
        form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-32000,-32000);form.ShowInTaskbar=false;
        typeof(Control).GetMethod("CreateControl",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(bool)},null).Invoke(form,new object[]{true});
        form.PerformAutoScale();form.PerformLayout();
        if (showOffscreen)
        {
            // The native drop-downs paint their selected values only in a shown demo form.
            form.Show();
            form.Refresh();
            Application.DoEvents();
        }
        using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(path,ImageFormat.Png);}
        if (showOffscreen) form.Hide();
    }
    static void SaveExpeditions(string directory)
    {
        using (var main = new MainForm(true))
        {
            ((Timer)Field(main, "timer")).Stop();
            using (var window = (Form)Invoke(main, "ExpeditionDemoForm"))
                Save(window, Path.Combine(directory, "expeditions-demo.png"), showOffscreen: true);
        }
    }
    static void SaveOperatorTools(string directory)
    {
        using (var main = new MainForm(true))
        {
            ((Timer)Field(main, "timer")).Stop();
            var engine = (AutoCqEngine)Field(main, "engine");
            var now = DateTime.UtcNow;
            engine.Start(now);
            engine.RequestPause(now);
            engine.Tick(now.AddSeconds(1), true);
            if (!engine.Paused) throw new Exception("The pause demo did not enter the paused state.");
            Invoke(main, "UpdateUi");
            Save(main, Path.Combine(directory, "pause-qso-demo.png"));
            var demos = new Dictionary<string, string> {
                { "RemoteDemoForm", "remote-demo.png" },
                { "IcomDemoForm", "ic7300-usb.png" },
                { "IcomWaitDemoForm", "ic7300-wait.png" },
                { "IcomRecoveryDemoForm", "ic7300-recovery.png" },
                { "IcomRetryDemoForm", "ic7300-retry.png" },
                { "TraceDemoForm", "session-trace-demo.png" },
                { "ListeningDemoForm", "listening-demo.png" },
                { "PropagationDemoForm", "propagation-demo.png" },
                { "DecodeDiagnosticsDemoForm", "decode-diagnostics-demo.png" },
                { "RecoveryDemoForm", "log-recovery-demo.png" }
            };
            foreach (var demo in demos)
                using (var window = (Form)Invoke(main, demo.Key))
                    Save(window, Path.Combine(directory, demo.Value), showOffscreen: true);
        }
    }
    static void SaveBusyCaller(string directory)
    {
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form, "timer")).Stop();
            var engine = (AutoCqEngine)Field(form, "engine");
            DateTime now = DateTime.UtcNow;
            DateTime rx = now.Date.AddSeconds(Math.Floor(now.TimeOfDay.TotalSeconds / 30) * 30 - 15);
            engine.Start(rx.AddSeconds(-30));
            engine.OnDecode(new DecodedMessage { IsNew = true, Mode = "~", Snr = -9, DeltaFrequency = 1450,
                Milliseconds = (uint)rx.AddSeconds(-30).TimeOfDay.TotalMilliseconds, Message = "K1ABC W2ABC -05" }, rx.AddSeconds(-16));
            engine.OnDecode(new DecodedMessage { IsNew = true, Mode = "~", Snr = -11, DeltaFrequency = 1810,
                Milliseconds = (uint)rx.TimeOfDay.TotalMilliseconds, Message = "W9XYZ W2ABC -12" }, rx.AddSeconds(14));
            engine.OnDecode(new DecodedMessage { IsNew = true, Mode = "~", Snr = -7, DeltaFrequency = 1120,
                Milliseconds = (uint)rx.TimeOfDay.TotalMilliseconds, Message = "K1ABC W3ABC FN31" }, rx.AddSeconds(14));
            engine.Tick(rx.AddSeconds(14.5), true);
            if (engine.Waiting.Rows[0].PauseReason != CallerQueue.Busy || engine.Status.DxCall != "W3ABC")
                throw new Exception("The demo did not defer the busy station.");
            Invoke(form, "UpdateUi");
            Save(form, Path.Combine(directory, "busy-caller-demo.png"));
        }
    }
    static void SaveBusyTarget(string directory)
    {
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form,"timer")).Stop();
            var engine = (AutoCqEngine)Field(form,"engine");
            engine.Options.MonitorCalls = new[] { "W4ABC", "W5ABC" };
            ((CheckBox)Field(form,"monitor")).Checked = true;
            DateTime now = DateTime.UtcNow;
            engine.Start(now.AddSeconds(-30));
            engine.Cqs.Invalidate();
            Action<string,int,uint> decode = (text,snr,hz) => engine.OnDecode(new DecodedMessage {
                IsNew = false, Mode = "~", Snr = snr, DeltaFrequency = hz,
                Milliseconds = (uint)now.TimeOfDay.TotalMilliseconds, Message = text
            }, now);
            decode("W9XYZ W4ABC -12", -11, 480);
            decode("W7ABC W4ABC RR73", -11, 480);
            decode("CQ W5ABC FN20", -9, 1650);
            engine.Tick(now,true);
            if (!engine.Cqs.Find("W4ABC").Busy || engine.Status.DxCall!="W5ABC")
                throw new Exception("The demo did not skip the busy target.");
            ((TabControl)Field(form,"lists")).SelectedIndex=1;
            Invoke(form,"UpdateUi");
            Save(form,Path.Combine(directory,"busy-target-demo.png"));
        }
    }
    static void SaveMonitorRetries(string directory)
    {
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form, "timer")).Stop();
            var engine = (AutoCqEngine)Field(form, "engine");
            engine.UseNativeSelection = true;
            engine.Options.MonitorCalls = new[] { "W4ABC", "W5ABC" };
            ((CheckBox)Field(form, "monitor")).Checked = true;
            DateTime now = DateTime.UtcNow;
            DateTime at = now.Date.AddSeconds(Math.Floor(now.TimeOfDay.TotalSeconds / 30) * 30 - 180);
            engine.Cqs.SetContext(new RadioStatus());
            engine.Cqs.SetContext(engine.Status);
            engine.Start(at);
            Action<int,string> receive = (sec, text) => {
                var heard = at.AddSeconds(sec);
                engine.OnDecode(new DecodedMessage { IsNew = false, Mode = "~", Snr = -9, DeltaFrequency = 1450,
                    Milliseconds = (uint)heard.TimeOfDay.TotalMilliseconds, Message = text }, heard.AddSeconds(14));
                engine.Tick(heard.AddSeconds(14.1), true);
            };
            Action<int,string> sent = (sec, call) => engine.OnLine(at.AddSeconds(sec).ToString("yyyyMMdd_HHmmss")
                + ".000(0) Transmitting 14.074 MHz + 1450Hz FT8: " + call + " K1ABC -09", at.AddSeconds(sec));
            Action<int,string> stop = (sec, reason) => {
                engine.OnLine("Halt Tx triggered at RX: " + reason, at.AddSeconds(sec));
                Invoke(form, "SetDemoStatus", false, false, "", true);
                engine.Tick(at.AddSeconds(sec + 0.1), true);
            };
            receive(15, "CQ W4ABC FN20");
            sent(30, "W4ABC"); sent(60, "W4ABC");
            stop(89, "AutoCQ, counter triggered");
            receive(105, "CQ W5ABC FN20");
            sent(120, "W5ABC");
            ((TextBox)Field(form, "journal")).Clear();
            engine.OnLine("Halt Tx triggered at RX: Called station not decoded", at.AddSeconds(149));
            Invoke(form, "SetDemoStatus", false, false, "W5ABC", true);
            engine.Tick(at.AddSeconds(149.1), true);
            if (engine.HoldRetryForCall != "W5ABC") throw new Exception("Stale AutoSeq call is not blocked");
            engine.OnStatus(new RadioStatus { Frequency = 14074000, Mode = "FT8", DxCall = "W5ABC",
                DeCall = "K1ABC", TxEnabled = true, TxFirst = true }, at.AddSeconds(178.5));
            receive(165, "W9XYZ W5ABC RR73");
            engine.Tick(at.AddSeconds(179.6), true);
            engine.Tick(at.AddSeconds(179.8), true);
            ((TabControl)Field(form,"lists")).SelectedIndex = 2;
            Invoke(form, "UpdateEditors");
            Invoke(form, "UpdateUi");
            var view = (ListView)Field(form,"timeoutView");
            if (view.Items.Count != 1 || view.Items[0].Text != "W4ABC" || engine.Status.DxCall != "W5ABC"
                || !engine.Monitoring || engine.HoldRetryForCall != null || engine.ReplyCommands != 3)
                throw new Exception("Expected W4ABC on pause and W5ABC selected. Rows " + view.Items.Count
                    + ", DX " + engine.Status.DxCall + Environment.NewLine + ((TextBox)Field(form, "journal")).Text);
            Save(form, Path.Combine(directory, "monitor-timeouts-demo.png"));
        }
    }
    [STAThread] static void Main(string[] args)
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        string directory=Path.GetFullPath(args[0]);Directory.CreateDirectory(directory);
        if (args.Length==1 || args[1]=="stop-timing")
        {
            using (var main=new MainForm(true))
            using (var form=(Form)Invoke(main,"TraceDemoForm"))
            {
                ((Timer)Field(main,"timer")).Stop();
                if (args.Length>1) Save(form,Path.Combine(directory,"session-trace-demo.png"),true);
                ((CheckBox)Field(form,"timing")).Checked=true;
                var list=(ListView)Field(form,"events");
                if (list.VirtualListSize!=7) throw new Exception("Stop timing filter lost events.");
                list.SelectedIndices.Add(2);
                Save(form,Path.Combine(directory,"stop-timing-demo.png"),true);
            }
            if (args.Length>1) return;
        }
        if (args.Length == 1 || args[1] == "monitor-retries")
        {
            SaveMonitorRetries(directory);
            if (args.Length > 1) return;
        }
        if (args.Length==1 || args[1]=="tune")
        {
            using (var form=new MainForm(true))
            {
                ((Timer)Field(form,"timer")).Stop();
                var engine=(AutoCqEngine)Field(form,"engine");
                engine.Options.MonitorCalls=new[] { "W4ABC","W5ABC" };
                ((CheckBox)Field(form,"monitor")).Checked=true;
                var now=DateTime.UtcNow;
                engine.Start(now.AddSeconds(-15));
                engine.OnLine(now.ToString("yyyyMMdd_HHmmss.fff")+"(0)  Halt Tx triggered: tuning stopped",now);
                Invoke(form,"UpdateUi");
                if (!engine.Monitoring || !((Control)Field(form,"sessionInfo")).Text.Contains("приёма"))
                    throw new Exception("Tuning did not hold monitoring for confirmation.");
                Save(form,Path.Combine(directory,"monitor-after-tune.png"));
                using (var meters=(Form)Invoke(form,"MeterDemoForm","rx"))
                {
                    if (meters.Controls.Find("icomTune",true)[0].Enabled)
                        throw new Exception("Tune still enabled after a trip.");
                    Save(meters,Path.Combine(directory,"ic7300-meters-rx.png"));
                }
            }
            if (args.Length>1) return;
        }
        if (args.Length==1 || args[1]=="dial")
        {
            using (var form=new MainForm(true))
            {
                ((Timer)Field(form,"timer")).Stop();
                var engine=(AutoCqEngine)Field(form,"engine");
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(MainForm).GetField("meterProfile",flags).SetValue(form,true);
                var h=Field(form,"meterHistory");
                ((MeterLimits)h.GetType().GetField("Limits",flags).GetValue(h)).StopTx=false;
                engine.Status.Frequency=3573000;
                engine.Start(DateTime.UtcNow);
                engine.Status.TxEnabled=engine.Status.Transmitting=true;
                Invoke(form,"OnMeterContact",0L,0L,true,3673000);
                engine.OnStatus(new RadioStatus { Frequency=3573000,Mode="FT8",DeCall="K1ABC",TxFirst=true },DateTime.UtcNow);
                if (engine.Armed || !engine.Session.StopReason.Contains("+100000 Гц"))
                    throw new Exception("Retuning the IC-7300 did not stop the demo session.");
                var f=Activator.CreateInstance(typeof(MainForm).Assembly.GetType("JtdxAutoCq.MeterFrame"),true);
                f.GetType().GetField("Hertz",flags|BindingFlags.Public).SetValue(f,3673000);
                long at=Math.Max(1L,((System.Diagnostics.Stopwatch)Field(form,"icomClock")).ElapsedMilliseconds);
                Invoke(form,"OnMeterFrame",f,at,at,DateTime.UtcNow);
                Invoke(form,"UpdateUi");
                Save(form,Path.Combine(directory,"ic7300-frequency-stop.png"));
                ((MeterLimits)h.GetType().GetField("Limits",flags).GetValue(h)).StopTx=true;
                using (var limits=(Form)Invoke(form,"LimitsDemoForm"))
                    Save(limits,Path.Combine(directory,"ic7300-protection.png"));
            }
            if (args.Length>1) return;
        }
        bool sequencingOnly = args.Length > 1 && args[1] == "sequencing";
        if (args.Length == 1 || sequencingOnly) SaveBusyTarget(directory);
        if (args.Length == 1 || args[1] == "target-profiles")
        {
            using (var main = new MainForm(true))
            {
                ((Timer)Field(main, "timer")).Stop();
                using (var form = (Form)Invoke(main, "TargetDemoForm", false))
                    Save(form, Path.Combine(directory, "priority-profiles.png"));
                using (var form = (Form)Invoke(main, "TargetDemoForm", true))
                    Save(form, Path.Combine(directory, "monitor-priorities.png"));
                var engine = (AutoCqEngine)Field(main, "engine");
                engine.Options.MonitorSuffixes = new[] { "/P", "/MM" };
                ((CheckBox)Field(main, "monitor")).Checked = true;
                var now = DateTime.UtcNow;
                engine.Cqs.SetContext(new RadioStatus());
                engine.Cqs.SetContext(engine.Status);
                engine.Start(now.AddSeconds(-30));
                Action<string,int,uint> decode = (message,snr,hz) => engine.OnDecode(new DecodedMessage {
                    IsNew = false, Mode = "~", Snr = snr, DeltaFrequency = hz,
                    Milliseconds = (uint)(now.TimeOfDay.TotalMilliseconds / 15000) * 15000, Message = message }, now);
                decode("CQ W2ABC/M", -6, 730);
                decode("CQ W3ABC/MM", -9, 1450);
                decode("CQ DL1AAA/P JO62", -12, 2085);
                engine.Tick(now, true);
                if (engine.Status.DxCall != "W3ABC/MM") throw new Exception("Demo did not select the maritime station.");
                ((TabControl)Field(main, "lists")).SelectedIndex = 1;
                Invoke(main, "UpdateUi");
                Save(main, Path.Combine(directory, "monitor-demo.png"));
            }
            if (args.Length > 1) return;
        }
        if (args.Length == 1 || args[1] == "busy-caller")
        {
            SaveBusyCaller(directory);
            if (args.Length > 1) return;
        }
        bool powerOnly=args.Length>1 && args[1]=="power";
        if (powerOnly || args.Length==1)
            using (var main=new MainForm(true))
            {
                ((Timer)Field(main,"timer")).Stop();
                using (var form=(Form)Invoke(main,"PowerDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-power.png"));
                using (var form=(Form)Invoke(main,"LimitsDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-protection.png"));
                foreach (string state in new[] {"tx","rx","blocked","lost","ovf","usb","recover","retry","bypass","off","tuner","retuned"})
                    using (var form=(Form)Invoke(main,"MeterDemoForm",state))
                        Save(form,Path.Combine(directory,"ic7300-meters"+(state=="tx" ? "" : "-"+state)+".png"));
            }
        if (args.Length > 1 && args[1]=="ic7300")
        {
            using (var main=new MainForm(true))
            {
                using (var form=(Form)Invoke(main,"IcomDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-usb.png"));
                using (var form=(Form)Invoke(main,"IcomWaitDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-wait.png"));
                using (var form=(Form)Invoke(main,"IcomRecoveryDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-recovery.png"));
                using (var form=(Form)Invoke(main,"IcomRetryDemoForm"))
                    Save(form,Path.Combine(directory,"ic7300-retry.png"));
            }
            return;
        }
        if (args.Length > 1 && args[1] == "operator-tools")
        {
            SaveOperatorTools(directory);
            return;
        }
        if (!powerOnly && !sequencingOnly) SaveExpeditions(directory);
        if (args.Length > 1 && args[1] == "expeditions") return;
        if (!powerOnly && !sequencingOnly) SaveOperatorTools(directory);
        string version=typeof(MainForm).Assembly.GetName().Version.ToString(3);
        using(var form=new MainForm(true))
        {
            ((Timer)Field(form,"timer")).Stop();
            var engine=Field(form,"engine");
            engine.GetType().GetMethod("AddQueuedCall").Invoke(engine,new object[]{"W2ABC",DateTime.UtcNow});
            engine.GetType().GetMethod("AddQueuedCall").Invoke(engine,new object[]{"JA1BBB",DateTime.UtcNow});
            Invoke(form,"UpdateUi");
            Save(form,Path.Combine(directory,"autocq-demo.png"));
        }
        if (powerOnly) return;
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form, "timer")).Stop();
            var engine = (AutoCqEngine)Field(form, "engine");
            DateTime now = DateTime.UtcNow;
            engine.Start(now);
            var retuned = new RadioStatus {
                Frequency = 14074040, Mode = "FT8", DeCall = "K1ABC", TxFirst = engine.Status.TxFirst
            };
            engine.OnStatus(retuned, now.AddSeconds(1));
            engine.OnStatus(retuned, now.AddSeconds(2));
            Invoke(form, "UpdateUi");
            string reason = "Автомат остановлен. Частота изменилась с 14,074000 до 14,074040 МГц (+40 Гц).";
            if (((Label)Field(form, "status")).Text != reason || !((TextBox)Field(form, "journal")).Text.Contains(reason))
                throw new Exception("The frequency stop reason is missing from the status or journal.");
            Save(form, Path.Combine(directory, "frequency-stop-demo.png"));
        }
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form, "timer")).Stop();
            var engine = (AutoCqEngine)Field(form, "engine");
            DateTime now = DateTime.UtcNow;
            DateTime tx = now.Date.AddSeconds(Math.Floor(now.TimeOfDay.TotalSeconds / 30) * 30 - 30);
            DateTime rx = tx.AddSeconds(15);
            DateTime decoded = tx.AddSeconds(29.5);
            Invoke(form, "SetDemoStatus", true, false, "DL1AAA", true);
            engine.Start(tx.AddSeconds(-60));
            engine.OnLine(tx.AddSeconds(-60).ToString("yyyyMMdd_HHmmss") + ".000(0) Transmitting 14.074 MHz + 1500Hz FT8: DL1AAA K1ABC -08", tx.AddSeconds(-60));
            engine.OnLine(tx.AddSeconds(-45).ToString("yyyyMMdd_HHmmss") + " -08 0.1 1500 ~ K1ABC DL1AAA R-11", tx.AddSeconds(-31));
            engine.OnLine(tx.AddSeconds(-30).ToString("yyyyMMdd_HHmmss") + ".000(0) Transmitting 14.074 MHz + 1500Hz FT8: DL1AAA K1ABC RR73", tx.AddSeconds(-30));
            engine.OnLine("QSO logged: DL1AAA", tx.AddSeconds(-29.9));
            engine.OnLine(tx.AddSeconds(-15).ToString("yyyyMMdd_HHmmss") + " -03 0.1 1500 ~ K1ABC DL1AAA R-11", tx.AddSeconds(-1));
            engine.Tick(tx, true);
            engine.OnLine(tx.ToString("yyyyMMdd_HHmmss") + ".000(0) Transmitting 14.074 MHz + 1500Hz FT8: DL1AAA K1ABC RR73", tx);
            engine.OnLine(rx.ToString("yyyyMMdd_HHmmss") + " -17 0.1 1500 ~ K1ABC DL1AAA R-09   ^", decoded);
            engine.OnLine(decoded.ToString("yyyyMMdd_HHmmss.fff") + "(0)  Decoding finished", decoded);
            engine.Tick(decoded, true);
            if (!engine.RepeatFinal73 || engine.SilentTerminalRepeats != 0)
                throw new Exception("The new report did not leave the quiet-retry count at zero.");
            Invoke(form, "UpdateUi");
            if (!((Label)Field(form, "status")).Text.Contains("-08") || !((TextBox)Field(form, "journal")).Text.Contains("R-09"))
                throw new Exception("The new report and original reply are missing from the form.");
            var journal = (TextBox)Field(form, "journal");
            journal.CreateControl();
            journal.SelectionStart = journal.TextLength;
            journal.ScrollToCaret();
            Save(form, Path.Combine(directory, "signoff-retry-demo.png"));
        }
        if (sequencingOnly) return;
        using(var form=new MainForm(true))
        {
            ((Timer)Field(form,"timer")).Stop();
            var engine=Field(form,"engine");
            var options=engine.GetType().GetField("Options").GetValue(engine);
            options.GetType().GetField("MonitorDxcc").SetValue(options,new[]{"JA","CE"});
            options.GetType().GetField("MonitorCalls").SetValue(options,new[]{"W1ABC"});
            options.GetType().GetField("MonitorMasks").SetValue(options,new[]{"VK*"});
            ((CheckBox)Field(form,"monitor")).Checked=true;
            ((AutoCqEngine)engine).Start(DateTime.UtcNow);
            Invoke(form,"UpdateUi");
            Invoke(form,"Log","ДЕМО: цели JA, CE, W1ABC, VK*. Входящие вызовы принимаются вне фильтра.");
            var monitor=(AutoCqEngine)engine;DateTime now=DateTime.UtcNow;
            foreach(string call in new[]{"JA1BBB","CE1AAA"})
                monitor.Cqs.Observe(new DecodedMessage{IsNew=false,Milliseconds=(uint)now.TimeOfDay.TotalMilliseconds,Snr=-12,DeltaTime=0.1,DeltaFrequency=1800,Mode="~",Message="CQ "+call+" FF46"},monitor.Status,now);
            monitor.Cqs.Failed("JA1BBB",now.AddSeconds(-72),true);monitor.Cqs.Failed("CE1AAA",now.AddSeconds(-185),true);
            var outside=new DecodedMessage{IsNew=false,Milliseconds=(uint)now.TimeOfDay.TotalMilliseconds,Snr=-9,DeltaTime=0.1,DeltaFrequency=1700,Mode="~",Message="CQ DL1AAA JO62"};
            monitor.Cqs.Observe(outside,monitor.Status,now);
            ((TabControl)Field(form,"lists")).SelectedIndex=1;Invoke(form,"UpdateUi");
            var view=(ListView)Field(form,"cqView");
            foreach(ListViewItem item in view.Items)if((string)item.Tag=="DL1AAA"){item.Selected=true;item.Focused=true;}
            if(!((Button)Field(form,"callSelectedCq")).Enabled)throw new Exception("Manual call button is disabled in monitoring.");
            Invoke(form,"CallSelectedCq");monitor.Tick(DateTime.UtcNow,true);Invoke(form,"UpdateUi");
            if(!monitor.Monitoring || monitor.ManualMonitorCall!="DL1AAA")throw new Exception("Manual call did not preserve monitoring.");
            foreach(ListViewItem item in view.Items)if((string)item.Tag=="DL1AAA")item.EnsureVisible();
            Save(form,Path.Combine(directory,"monitor-manual-demo.png"));
        }
        using(var form=new MainForm(true))
        {
            ((Timer)Field(form,"timer")).Stop();
            var engine=(AutoCqEngine)Field(form,"engine");
            engine.Options.MonitorDxcc=new[]{"CE"};
            engine.Options.ExcludedDxcc=new[]{"JA"};
            ((CheckBox)Field(form,"monitor")).Checked=true;
            Invoke(form,"CountryTable");
            DateTime now=DateTime.UtcNow;
            engine.OnLine("QSO logged: DL1AAA",now.AddMinutes(-1));
            engine.Start(now);
            DateTime slot=now.Date.AddSeconds(Math.Floor(now.TimeOfDay.TotalSeconds/15)*15);
            foreach(string call in new[]{"JA2AAA","DL1AAA"})
                engine.OnDecode(new DecodedMessage{IsNew=true,Milliseconds=(uint)slot.TimeOfDay.TotalMilliseconds,Snr=-11,DeltaTime=0.2,DeltaFrequency=1700,Mode="~",Message="K1ABC "+call+" JO62"},now);
            Invoke(form,"Log","DL1AAA вызывает вас повторно. JA2AAA входит в исключения DXCC.");
            engine.Tick(now,true);
            if(!engine.Monitoring || engine.IncomingMonitorCall!="DL1AAA")throw new Exception("The repeat caller was skipped or an excluded call was selected.");
            ((TabControl)Field(form,"lists")).SelectedIndex=0;Invoke(form,"UpdateUi");
            Save(form,Path.Combine(directory,"monitor-callers-demo.png"));
        }
        using(var form=new SetupDialog(@"C:\Radio\JTDX\bin\jtdx.exe"))Save(form,Path.Combine(directory,"setup-demo.png"));
        using(var form=new AboutDialog(version))Save(form,Path.Combine(directory,"about-demo.png"));
        using(var form=new UpdateDialog(new UpdateClient(version),new AppPreferences(),new AppPreferencesStore(null),Path.GetTempPath(),@"C:\Radio\JTDX\bin\jtdx.exe",true,()=>{},
            new AvailableUpdate{Version=Version.Parse(version),Notes="AutoCQ "+version+" · UB3DQY\r\n\r\n• Процент и объём загрузки.\r\n• Скорость и примерное оставшееся время.\r\n• Отдельные этапы проверки и подготовки файлов.\r\n\r\nДЕМО: пример описания установленного выпуска."}))
            Save(form,Path.Combine(directory,"updates-demo.png"));
        using(var form=new UpdateDialog(new UpdateClient("0.9.9"),new AppPreferences(),new AppPreferencesStore(null),Path.GetTempPath(),@"C:\Radio\JTDX\bin\jtdx.exe",true,()=>{},
            new AvailableUpdate{Version=Version.Parse(version),Notes="AutoCQ "+version+" · UB3DQY\r\n\r\nДЕМО: пример нового индикатора загрузки.\r\nЧисла приведены для наглядности; файлы не скачиваются."}))
        {
            typeof(Control).GetMethod("CreateControl",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(bool)},null).Invoke(form,new object[]{true});
            Invoke(form,"ShowDownloadProgress",new UpdateDownloadProgress(UpdateDownloadStage.Downloading,424*1024,640*1024,TimeSpan.FromSeconds(3)));
            foreach(string button in new[]{"check","download","install"})((Button)Field(form,button)).Enabled=false;
            Save(form,Path.Combine(directory,"updates-download-demo.png"));
        }
        using(var form=BugReportDialog.CreateDemo(version))Save(form,Path.Combine(directory,"bug-report-demo.png"));
        using (var form = new MainForm(true))
        {
            ((Timer)Field(form,"timer")).Stop();
            string awardCache = Path.Combine(Path.GetTempPath(), "AutoCQ-demo-" + Guid.NewGuid().ToString("N"));
            string[] names = { "logbook-source-demo.png", "profiles-demo.png", "dxcc-targets-demo.png",
                "station-reason-demo.png", "session-summary-demo.png", "awards-demo.png", "award-goals-demo.png",
                "hamlog-account-demo.png", "hamlog-plan-demo.png" };
            try
            {
                var screens = (Form[])Invoke(form,"OperatorToolsDemoForms", awardCache);
                try
                {
                    for (int index = 0; index < screens.Length; index++)
                        Save(screens[index], Path.Combine(directory, names[index]),
                            showOffscreen: names[index] == "awards-demo.png" || names[index] == "hamlog-plan-demo.png");
                }
                finally { foreach (Form screen in screens) screen.Dispose(); }
            }
            finally
            {
                if (Directory.Exists(awardCache))
                {
                    foreach (string file in Directory.GetFiles(awardCache)) File.Delete(file);
                    Directory.Delete(awardCache);
                }
            }
        }
        Console.WriteLine("Rendered offline demo screenshots.");
    }
}
