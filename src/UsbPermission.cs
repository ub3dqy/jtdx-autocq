using System;
using System.IO;

namespace JtdxAutoCq
{
    // Only the operator's opt-in survives a restart. No radio status, pending
    // cycle, remote session or TX state can be restored from this file.
    internal sealed class UsbPermission
    {
        readonly string file;
        string key;
        internal UsbPermission(string directory)
        { file=Path.Combine(directory,"ic7300-usb.txt"); }

        internal bool Saved { get { return key!=null; } }
        internal bool Matches(string current) { return Saved && current==key; }

        internal void Load()
        {
            key=null;
            if (!File.Exists(file)) return;
            if (new FileInfo(file).Length!=44) throw new InvalidDataException("Invalid USB setting");
            var value=File.ReadAllText(file);
            if (value.Length!=44 || Convert.FromBase64String(value).Length!=32)
                throw new InvalidDataException("Invalid USB setting");
            key=value;
        }

        internal void Save(string current)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file,current);
            key=current;
        }

        internal void Forget()
        {
            key=null;
            File.Delete(file);
        }

        // The sample must come from the current launch and match live JTDX.
        internal UsbRecovery Resume(string current, RigSnapshot radio, long hz, bool idle, long now)
        {
            if (!Matches(current) || !idle || radio==null || !radio.Online || !radio.Receive ||
                hz<=0 || radio.Hertz!=hz) return null;
            var recovery=new UsbRecovery();
            recovery.Sample(now,true,true,true,false);
            return recovery;
        }
    }
}
