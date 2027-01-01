using System;
using System.IO;
using System.Linq;
using JtdxAutoCq;

static class TestPackage
{
    static int Main(string[] args)
    {
        string destination = null;
        try
        {
            string archive=Path.GetFullPath(args[0]),version=typeof(MainForm).Assembly.GetName().Version.ToString(3);
            destination=Path.Combine(Path.GetDirectoryName(archive),"package-check-"+Guid.NewGuid().ToString("N"));
            PreparedUpdate prepared=UpdateClient.VerifyAndExtract(archive,JtdxPatcher.HashFile(archive),version,destination);
            if(prepared.JtdxSha256!=JtdxPatcher.PatchedHash)throw new Exception("Native patch version does not match the updater manifest.");
            string directory=Path.Combine(destination,"package");
            if(!File.Exists(Path.Combine(directory,"docs/bug-report-demo.png")))throw new Exception("Missing bug report screenshot.");
            foreach (string file in new[] { "remote-panel.ru.png", "remote-panel.en.png", "remote-demo.png", "frequency-stop-demo.png", "signoff-retry-demo.png", "expeditions-demo.png", "logbook-source-demo.png", "profiles-demo.png", "dxcc-targets-demo.png",
                "station-reason-demo.png", "session-summary-demo.png", "busy-caller-demo.png", "busy-target-demo.png", "awards-demo.png", "award-goals-demo.png",
                "ic7300-usb.png", "ic7300-wait.png", "ic7300-power.png", "ic7300-meters.png", "ic7300-meters-rx.png", "ic7300-meters-lost.png",
                "ic7300-recovery.png", "ic7300-meters-usb.png", "ic7300-meters-ovf.png", "ic7300-meters-blocked.png",
                "ic7300-retry.png", "ic7300-meters-recover.png", "ic7300-meters-retry.png", "ic7300-meters-bypass.png", "ic7300-meters-off.png",
                "ic7300-meters-tuner.png", "ic7300-meters-retuned.png", "ic7300-frequency-stop.png", "monitor-after-tune.png",
                "ic7300-protection.png", "session-trace-demo.png", "stop-timing-demo.png", "pause-qso-demo.png", "listening-demo.png", "propagation-demo.png",
                "decode-diagnostics-demo.png", "log-recovery-demo.png", "priority-profiles.png", "monitor-priorities.png",
                "hamlog-account-demo.png", "hamlog-plan-demo.png", "award-catalog.md", "pdfpig-license.md", "dotnet-license.md" })
                if (!File.Exists(Path.Combine(directory, "docs", file))) throw new Exception("Missing " + file);
            if (JtdxPatcher.Resource("LogHxReader.exe").Length == 0) throw new Exception("Missing embedded LogHX reader.");
            if (JtdxPatcher.Resource("PdfRulesReader.zip").Length == 0) throw new Exception("Missing embedded PDF rules reader.");
            foreach(string name in new[]{"JTDX-AutoCQ-Patch.exe","Update-AutoCQ.ps1","USER-GUIDE.md","USER-GUIDE.en.md","README.md","README.en.md","CONTRIBUTING.md",
                "docs/user-guide.ru.html","docs/user-guide.en.html","docs/guide.css","docs/autocq-demo.png","docs/setup-demo.png","docs/updates-demo.png","docs/monitor-demo.png","docs/monitor-timeouts-demo.png","docs/monitor-manual-demo.png","docs/monitor-callers-demo.png","docs/about-demo.png","docs/updates-download-demo.png"})
                if(!File.Exists(Path.Combine(directory,name)))throw new Exception("The release is missing "+name);
            if(!JtdxPatcher.Resource("Update-AutoCQ.ps1").SequenceEqual(File.ReadAllBytes(Path.Combine(directory,"Update-AutoCQ.ps1"))))throw new Exception("Embedded installer differs from the packaged source.");
            Console.WriteLine("PASS  Final archive is accepted by the updater and contains the patcher, both guides and current screenshots.");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
        finally { if (destination != null && Directory.Exists(destination)) Directory.Delete(destination, true); }
    }
}
