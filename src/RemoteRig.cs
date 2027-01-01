using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    internal static class RemoteBands
    {
        internal static readonly int[] Meters = { 160, 80, 40, 30, 20, 17, 15, 12, 10, 6 };
        static readonly int[] Eight = { 1840000, 3573000, 7074000, 10136000, 14074000, 18100000, 21074000, 24915000, 28074000, 50313000 };
        static readonly int[] Four = { 0, 3575000, 7047500, 10140000, 14080000, 18104000, 21140000, 24919000, 28180000, 50318000 };

        internal static int Frequency(string mode, int band)
        {
            int i = Array.IndexOf(Meters, band);
            return i < 0 ? 0 : mode == "FT8" ? Eight[i] : mode == "FT4" ? Four[i] : 0;
        }

        internal static bool Allowed(string mode, int[] bands, int hz)
        { return hz > 0 && bands.Any(b => Frequency(mode, b) == hz); }
    }

    internal sealed class RigSnapshot
    {
        internal bool Online, Sleeping, Data, Receive, UsbSimplex;
        internal int Hertz, Power = -1;
        internal string Result = "cat";
        internal bool Ready(int hz, int cap)
        { return Online && Receive && Data && Hertz == hz && Power >= 1 && Power <= cap; }
    }

    // OmniRig owns the serial port. Only the fixed operations below are exposed.
    internal static class Icom7300
    {
        const string DigitalFil1 = "2600010101";
        const string Width3200 = "1A0336"; // SSB-D passband index 36 (BCD)

        static bool UsbMode(string mode)
        {
            return mode != null && mode.Length == 10 &&
                (mode.StartsWith("26000100",StringComparison.Ordinal) || mode.StartsWith("26000101",StringComparison.Ordinal)) &&
                (mode.Substring(8) == "01" || mode.Substring(8) == "02" || mode.Substring(8) == "03");
        }

        static bool StartupRx(int hz, Func<string,int,string> ask, Func<bool> valid)
        {
            return valid() && ask("0F",2) == "0F00" && ReadFrequency(ask) == hz &&
                ask("1C00",3) == "1C0000" && valid();
        }

        // Local startup only. A mode change selects a different filter memory, so
        // read its width *after* verifying USB-D/FIL1. Never restore RF POWER.
        static RigSnapshot RestoreStartup(RigSnapshot s, string mode, int dial,
            Func<string,int,string> ask, Func<bool> valid,Action<string> trace)
        {
            int current = s.Hertz;
            s.Result = "stale";
            if (!s.UsbSimplex || !StartupDial.Standard(dial) ||
                (current != dial && current != dial + StartupDial.ProbeHz) || !valid()) return s;

            if (mode != DigitalFil1)
            {
                if (ask("2600",5) != mode || !StartupRx(current,ask,valid)) return s;
                s.Result = "mode";
                if (ask(DigitalFil1,1) != "FB" || ask("2600",5) != DigitalFil1) return s;
            }
            s.Data = true;
            s.Result = "width";
            string width = ask("1A03",3);
            if (width != Width3200)
            {
                int index;
                if (width.Length != 6 || !width.StartsWith("1A03",StringComparison.Ordinal) ||
                    !Int32.TryParse(width.Substring(4),NumberStyles.None,CultureInfo.InvariantCulture,out index) ||
                    index > 40 || ask("2600",5) != DigitalFil1 || !StartupRx(current,ask,valid)) return s;
                if (ask(Width3200,1) != "FB" || ask("1A03",3) != Width3200) return s;
            }
            if (current != dial)
            {
                s.Result = "frequency";
                if (ask("2600",5) != DigitalFil1 || !StartupRx(current,ask,valid) ||
                    !SetDial(s,dial,"запуск JTDX",ask,trace)) return s;
            }
            else s.Hertz = ReadFrequency(ask);
            s.Result = "check";
            s.Data = ask("2600",5) == DigitalFil1 && ask("0F",2) == "0F00";
            if (s.Hertz == dial && s.Data && ask("1A03",3) == Width3200 &&
                ask("1C00",3) == "1C0000" && valid()) s.Result = "ok";
            return s;
        }

        internal static string FrequencyBcd(int hz)
        {
            string digits = hz.ToString("D10", CultureInfo.InvariantCulture);
            return String.Concat(Enumerable.Range(0,5).Select(i => digits.Substring(8-2*i,2)));
        }

        internal static int PowerValue(int percent)
        {
            if (percent < 1 || percent > 100) throw new ArgumentOutOfRangeException();
            return (255 * percent + 50) / 100;
        }

        internal static string Frame(string body)
        {
            string prefix = body == "1801" ? String.Concat(Enumerable.Repeat("FE",150)) : "";
            return prefix + "FEFE94E0" + body + "FD";
        }

        internal static string Decode(string frame, string input)
        {
            if (input.StartsWith(frame, StringComparison.Ordinal)) input = input.Substring(frame.Length);
            if (input.Length < 12 || !input.StartsWith("FEFEE094", StringComparison.Ordinal) || !input.EndsWith("FD", StringComparison.Ordinal))
                throw new InvalidOperationException();
            return input.Substring(8,input.Length-10);
        }

        internal static int ReadPower(Func<string,int,string> ask)
        {
            string value = ask("140A", 4);
            int raw;
            if (value.Length != 8 || !value.StartsWith("140A",StringComparison.Ordinal)
                || !Int32.TryParse(value.Substring(4),NumberStyles.None,CultureInfo.InvariantCulture,out raw) || raw > 255)
                throw new InvalidOperationException();
            return (100*raw + 127)/255;
        }

        internal static int ReadFrequency(Func<string,int,string> ask)
        {
            string value = ask("03",6);
            int hz;
            if (value.Length != 12 || !value.StartsWith("03",StringComparison.Ordinal) ||
                !TryDecodeDial(value.Substring(2),out hz)) throw new InvalidOperationException();
            return hz;
        }

        internal static bool TryDecodeDial(string bcd,out int hz)
        {
            hz=0;
            if (bcd.Length!=10) return false;
            string digits=String.Concat(Enumerable.Range(0,5).Select(i=>bcd.Substring(8-2*i,2)));
            return Int32.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out hz);
        }

        // Both AutoCQ dial writes pass here. A positive ACK is not a readback.
        // Log the request before the potentially blocking OmniRig call.
        static bool SetDial(RigSnapshot s,int hz,string origin,Func<string,int,string> ask,Action<string> trace)
        {
            string body="05"+FrequencyBcd(hz);
            string command="Перестройка · AutoCQ · "+origin+" · CI-V "+body+" · "+
                DialFrequency.Change((ulong)s.Hertz,(ulong)hz);
            if (trace!=null) trace(command+" · запрос");
            string result="нет подтверждения отправки или ответа";
            try
            {
                string reply=ask(body,1);
                if (reply!="FB")
                {
                    result=reply=="FA" ? "отказ FA" : "неверный ответ";
                    return false;
                }
                result="ответ FB · частота не прочитана";
                s.Hertz=ReadFrequency(ask);
                result="ответ FB · CI-V 03 · "+s.Hertz+" Гц · "+(s.Hertz==hz ? "подтверждено" : "расхождение");
                return true;
            }
            finally { if (trace!=null) trace(command+" · "+result); }
        }

        internal static RigSnapshot Run(int status, string action, int value, int expected, int cap,
            Func<string,int,string> ask, Func<bool> valid,Action<string> trace=null)
        {
            var s = new RigSnapshot();
            if (status == 3)
            {
                s.Sleeping = true;
                if (action == "on" && valid()) { ask("1801",0); s.Result = "on_sent"; }
                return s;
            }
            if (status != 4 || action == "on") return s;
            if (ask("1C00",3) != "1C0000") { s.Result = "busy"; return s; }
            s.Receive = true;
            s.Hertz = ReadFrequency(ask);
            s.Power = ReadPower(ask);
            string mode = ask("2600",5);
            s.UsbSimplex = UsbMode(mode) && ask("0F",2) == "0F00";
            s.Data = s.UsbSimplex && mode == DigitalFil1;
            s.Online = true;
            if (action == "read") { s.Result = "ok"; return s; }
            if (s.Hertz != expected || !valid()) { s.Result = "stale"; return s; }
            if (action == "startup") return RestoreStartup(s,mode,value,ask,valid,trace);
            if (action == "start" || action == "resume")
            {
                s.Result = s.Ready(expected, cap) && s.Power == value ? "ok" : "check";
                return s;
            }
            if (action == "power" && (value < 1 || value > cap || cap > 100) ||
                action == "band" && (!s.Data || value <= 0 || !RemoteBands.Meters.Any(b =>
                    RemoteBands.Frequency("FT8",b) == value || RemoteBands.Frequency("FT4",b) == value)))
            { s.Result = "denied"; return s; }
            if (ask("1C00",3) != "1C0000" || !valid()) { s.Result = "busy"; return s; }
            if (action == "off")
            {
                ask("1800",0);
                return new RigSnapshot { Result="off_sent" };
            }
            if (action == "power")
            {
                if (ask("140A"+PowerValue(value).ToString("D4",CultureInfo.InvariantCulture),1) != "FB")
                    return new RigSnapshot();
                s.Power = ReadPower(ask);
                s.Result = s.Power == value ? "ok" : "check";
            }
            if (action == "band")
            {
                if (!SetDial(s,value,"пульт · диапазон",ask,trace)) return new RigSnapshot();
                s.Data = ask("2600",5) == DigitalFil1;
                s.Result = s.Hertz == value && s.Data ? "ok" : "check";
            }
            return s;
        }
    }

    [ComVisible(true), Guid("2219175F-E561-47E7-AD17-73C4D8891AA1"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IRemoteRigEvents
    {
        [DispId(1)] void VisibleChange();
        [DispId(2)] void RigTypeChange(int number);
        [DispId(3)] void StatusChange(int number);
        [DispId(4)] void ParamsChange(int number,int flags);
        [DispId(5)] void CustomReply(int number,object cmd,object reply);
    }

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class RemoteOmniRig : IRemoteRigEvents
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process,int access,out IntPtr token);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token,int info,out int elevation,int size,out int read);

        static int Elevation(int id)
        {
            IntPtr process = OpenProcess(0x1000,false,id);
            if (process == IntPtr.Zero) return -1;
            try
            {
                IntPtr token;
                if (!OpenProcessToken(process,8,out token)) return -1;
                try
                {
                    int elevated, read;
                    return GetTokenInformation(token,20,out elevated,4,out read) ? elevated : -1;
                }
                finally { CloseHandle(token); }
            }
            finally { CloseHandle(process); }
        }

        internal static void VerifyAccess()
        {
            Process[] processes = Process.GetProcessesByName("OmniRig");
            try
            {
                if (processes.Length != 1)
                    throw new InvalidOperationException("Для пульта запустите один экземпляр OmniRig с IC-7300 на Rig 1.");
                using (var app = Process.GetCurrentProcess())
                {
                    int level = Elevation(processes[0].Id);
                    if (level < 0 || Elevation(app.Id) != level)
                        throw new InvalidOperationException("У AutoCQ и OmniRig разные права. Перезапустите LogHX, JTDX, OmniRig и AutoCQ с одинаковыми правами Windows.");
                }
            }
            finally { foreach (Process item in processes) item.Dispose(); }
        }

        // A cached OmniRig status check never opens the serial port or writes CAT.
        internal static int Probe()
        {
            VerifyAccess();
            object app = Activator.CreateInstance(Type.GetTypeFromProgID("OmniRig.OmniRigX",true));
            object device=null;
            try
            {
                device=((dynamic)app).Rig1;
                dynamic r=device;
                string model=(string)r.RigType;
                if (model!="IC-7300-DATA-FIL1" && model!="IC-7300-DATA" && model!="IC-7300") return 0;
                int status=(int)r.Status;
                if (status!=4) return status;
                return (int)r.Tx==0x200000 ? 4 : 5;
            }
            finally
            {
                if (device!=null) Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(app);
            }
        }

        dynamic rig;
        string expected, received;
        Func<bool> valid;
        internal Action<string> ObservedDial;
        public void VisibleChange() {}
        public void RigTypeChange(int n) {}
        public void StatusChange(int n) {}
        public void ParamsChange(int n,int f) {}
        static string Hex(object bytes)
        { return bytes is byte[] ? BitConverter.ToString((byte[])bytes).Replace("-","") : ""; }
        public void CustomReply(int number, object cmd, object reply)
        {
            if (number!=1) return;
            string sent=Hex(cmd);
            if (sent==expected) { received=Hex(reply); return; }
            // Only observe complete frequency writes actually delivered to this sink.
            // A CustomReply event does not identify the client that made the request.
            if (ObservedDial==null || !sent.StartsWith("FEFE94",StringComparison.Ordinal) ||
                !sent.EndsWith("FD",StringComparison.Ordinal)) return;
            string vfo;
            if (sent.Length==22 && sent.Substring(8,2)=="05") vfo="";
            else if (sent.Length==24 && sent.Substring(8,4)=="2500") vfo=" · выбранный VFO";
            else if (sent.Length==24 && sent.Substring(8,4)=="2501") vfo=" · второй VFO";
            else return;
            int hz;
            if (!Icom7300.TryDecodeDial(sent.Substring(sent.Length-12,10),out hz) || hz<=0) return;
            ObservedDial("Перестройка · OmniRig CustomReply · источник неизвестен · CI-V "+sent+vfo+" · "+hz+" Гц");
        }

        string Query(string body, int replySize)
        { return Transfer(body,replySize,Access.Control); }

        internal MeterTiming Timing;
        string MeterQuery(string body, int replySize)
        { return Transfer(body,replySize,Access.Meter); }

        enum Access { Control, Meter, EmergencyReceive }
        string Transfer(string body, int replySize, Access access)
        {
            // TX permits exact reads and a single, separately gated RX command.
            if (access==Access.Meter && !IcomMeters.Allowed(body,replySize) ||
                access==Access.EmergencyReceive && (body!="1C0000" || replySize!=1))
                throw new InvalidOperationException();
            expected = Icom7300.Frame(body);
            byte[] bytes = new byte[expected.Length / 2];
            for (int i=0; i<bytes.Length; ++i) bytes[i] = Convert.ToByte(expected.Substring(2*i,2),16);
            received = null;
            // CI-V USB Echo Back ON. For power commands only the echo is expected.
            int size = bytes.Length + (replySize == 0 ? 0 : replySize + 5);
            if (Timing!=null) Timing.Step("OmniRig Status",body);
            if (!valid() || (body == "1801" ? (int)rig.Status != 3 :
                ((int)rig.Status != 4 || (access==Access.Control && (int)rig.Tx != 0x200000)))) throw new InvalidOperationException();
            // Either COM getter above can return after STOP or a USB reset.
            if (!valid()) throw new OperationCanceledException();
            if (Timing!=null) Timing.Step("вызов OmniRig SendCustomCommand",body);
            rig.SendCustomCommand(bytes,size,"");
            if (Timing!=null) Timing.Step("ожидание ответа OmniRig",body);
            var clock = Stopwatch.StartNew();
            int timeout=access==Access.Meter && body=="1C01" ? 300 : 1200;
            while (received == null && clock.ElapsedMilliseconds < timeout && (access==Access.Control || valid()))
            { Application.DoEvents(); Thread.Sleep(8); }
            if (replySize == 0) return "";
            if (received == null) throw new TimeoutException();
            return Icom7300.Decode(expected,received);
        }

        internal RigSnapshot Execute(string action, int value, int hz, int cap, Func<bool> permitted,Action<string> trace=null)
        {
            return WithRig(permitted,new RigSnapshot(),
                ()=>Icom7300.Run((int)rig.Status,action,value,hz,cap,Query,permitted,trace));
        }

        internal RigSnapshot ConfirmReceive(Func<bool> permitted)
        {
            return WithRig(permitted,new RigSnapshot(),delegate {
                var result=Icom7300.Run((int)rig.Status,"read",0,0,100,Query,permitted);
                if (!result.Online || !result.Receive || result.Hertz<=0 || !permitted() ||
                    Query("1C00",3)!="1C0000") return new RigSnapshot();
                return result;
            });
        }

        // Only the two local meter buttons call this. Web commands and the
        // read-only meter transport have no tuner write operation.
        internal bool SetTuner(bool tune,TunerState shown,int hz,Func<bool> permitted,Action<string> trace)
        {
            return WithRig(permitted,false,()=>IcomTuner.Send(tune,shown,hz,Query,permitted,trace));
        }

        internal MeterFrame ReadMeters(Func<bool> permitted,bool details,int emergencyHz,
            Action<bool,int> contact,Action<MeterFrame> protection,Func<bool> pollTuner)
        {
            return WithRig<MeterFrame>(permitted,null,delegate {
                var f=IcomMeters.Read(MeterQuery,details && emergencyHz==0,contact,protection);
                if (f!=null && f.Tx && emergencyHz>0 && f.Hertz==emergencyHz && permitted())
                    EmergencyReceive(emergencyHz);
                // Optional, after all normal measurements. Keep a complete
                // frame even if the radio does not answer this extra query.
                if (f!=null && emergencyHz==0 && details && pollTuner())
                {
                    try { f.Tuner=IcomTuner.Read(MeterQuery); }
                    catch (Exception) { f.Tuner=TunerState.Unknown; }
                }
                return f; // Pre-command TX. Only a later poll can confirm RX.
            });
        }

        void EmergencyReceive(int hz)
        {
            if (hz>0 && valid() && Icom7300.ReadFrequency(MeterQuery)==hz &&
                MeterQuery("1C00",3)=="1C0001" && valid())
                Transfer("1C0000",1,Access.EmergencyReceive);
        }

        T WithRig<T>(Func<bool> permitted,T unavailable,Func<T> operation)
        {
            if (Timing!=null) Timing.Step("проверка процесса OmniRig");
            VerifyAccess();
            if (!permitted()) return unavailable;
            valid = permitted;
            if (Timing!=null) Timing.Step("подключение к OmniRig");
            object omni = Activator.CreateInstance(Type.GetTypeFromProgID("OmniRig.OmniRigX",true));
            IConnectionPoint cp = null;
            int cookie = 0;
            try
            {
                if (Timing!=null) Timing.Step("чтение OmniRig Rig1");
                rig = ((dynamic)omni).Rig1;
                string model = (string)rig.RigType;
                if (model != "IC-7300-DATA-FIL1" && model != "IC-7300-DATA" && model != "IC-7300")
                    return unavailable;
                if (Timing!=null) Timing.Step("подписка на ответы OmniRig");
                Guid g = typeof(IRemoteRigEvents).GUID;
                ((IConnectionPointContainer)omni).FindConnectionPoint(ref g,out cp);
                cp.Advise(this,out cookie);
                return operation();
            }
            catch (Exception error)
            {
                if (Timing!=null) Timing.Failed(error);
                throw;
            }
            finally
            {
                if (Timing!=null) Timing.Step("отписка от ответов OmniRig");
                if (cp != null && cookie != 0) cp.Unadvise(cookie);
                if (Timing!=null) Timing.Step("освобождение COM OmniRig");
                if (cp != null) Marshal.ReleaseComObject(cp);
                if (rig != null) Marshal.ReleaseComObject((object)rig);
                Marshal.ReleaseComObject(omni);
            }
        }
    }
}
