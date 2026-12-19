using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace JtdxAutoCq
{
    // Do not kill the COM server: LogHX and JTDX hold references to this object.
    // Classic OmniRig reopens its serial link when it applies the current settings.
    internal static class StationClients
    {
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        internal static bool DesktopIdle()
        {
            var input=new LastInput {Size=8};
            return GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount-input.Time)>=2000;
        }
        delegate bool Visit(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr hwnd,Visit callback,IntPtr data);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,int cmd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int length);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder name,int length);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,
            IntPtr wParam,StringBuilder text,uint flags,uint timeout,out IntPtr result);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wParam,IntPtr lParam);
        static bool Owned(IntPtr hwnd,int pid)
        {
            int owner;
            return hwnd!=IntPtr.Zero && GetWindowThreadProcessId(hwnd,out owner)!=0 && owner==pid && IsWindowVisible(hwnd);
        }
        static string ClassName(IntPtr hwnd)
        {
            var name=new StringBuilder(128);
            GetClassName(hwnd,name,name.Capacity);
            return name.ToString();
        }
        static string Caption(IntPtr hwnd)
        {
            var name=new StringBuilder(256);
            GetWindowText(hwnd,name,name.Capacity);
            return name.ToString();
        }
        static string ControlText(IntPtr hwnd)
        {
            var text=new StringBuilder(128);
            IntPtr result;
            return SendMessageTimeout(hwnd,13,(IntPtr)text.Capacity,text,2,300,out result)!=IntPtr.Zero ? text.ToString() : "";
        }

        internal static bool PortMatches(string caption,string port)
        { return caption.Replace(" ","").Equals(port,StringComparison.OrdinalIgnoreCase); }

        static bool ApplyCurrent(int pid,string model,string port,Func<bool> valid)
        {
            IntPtr window=IntPtr.Zero;
            EnumWindows(delegate(IntPtr w,IntPtr unused) {
                if (Owned(w,pid) && ClassName(w)=="TMainForm" && Caption(w).StartsWith("Omni",StringComparison.OrdinalIgnoreCase))
                    window=w;
                return window==IntPtr.Zero;
            },IntPtr.Zero);
            if (window==IntPtr.Zero || !IsWindowEnabled(window)) return false;
            IntPtr ok=IntPtr.Zero;
            bool rig=false,com=false;
            EnumChildWindows(window,delegate(IntPtr w,IntPtr unused) {
                if (!Owned(w,pid)) return true;
                string type=ClassName(w);
                if (type=="TButton" && ControlText(w).Replace("&","")=="OK") ok=w;
                if (type=="TComboBox")
                {
                    string value=ControlText(w);
                    if (PortMatches(value,port)) com=true;
                    if (value==model) rig=true;
                }
                return true;
            },IntPtr.Zero);
            IntPtr result;
            return com && rig && valid() && Owned(window,pid) && Owned(ok,pid) && IsWindowEnabled(ok) &&
                SendMessageTimeout(ok,0xF5,IntPtr.Zero,null,2,1500,out result)!=IntPtr.Zero;
        }

        internal static void ReopenRig(IcomUsb target,Func<bool> valid)
        {
            RemoteOmniRig.VerifyAccess();
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Afreet\Products\OmniRig\OmniRig.ini");
            var ini=new IniFile(path);
            if (ini.Get("RIG2","RigType","")!="NONE" || ini.Get("RIG1","RtsMode","")!="0" ||
                ini.Get("RIG1","DtrMode","")!="0")
                throw new InvalidOperationException("Проверьте Rig 2 и линии RTS/DTR. Настройки OmniRig не применены.");
            int pid;
            using (var proc=Process.GetProcessesByName("OmniRig").Single()) pid=proc.Id;
            dynamic omni=null,rig=null;
            bool opened=false;
            try
            {
                omni=Activator.CreateInstance(Type.GetTypeFromProgID("OmniRig.OmniRigX",true));
                rig=omni.Rig1;
                string model=(string)rig.RigType;
                if ((int)rig.Status!=3 || !valid()) return;
                if ((bool)omni.DialogVisible || model!=ini.Get("RIG1","RigType","") || !target.Same(IcomUsb.Find()))
                    throw new InvalidOperationException("Настройки OmniRig открыты или профиль изменился. Проверьте Rig 1.");
                if (!valid() || !DesktopIdle()) throw new InvalidOperationException("Проверьте порт в настройках OmniRig.");
                omni.DialogVisible=true;
                opened=true;
                if (!ApplyCurrent(pid,model,target.Port,valid))
                    throw new InvalidOperationException("Не удалось подтвердить модель и порт в окне OmniRig.");
            }
            finally
            {
                try { if (opened && (bool)omni.DialogVisible) omni.DialogVisible=false; }
                finally
                {
                    if (rig!=null) Marshal.ReleaseComObject((object)rig);
                    if (omni!=null) Marshal.ReleaseComObject((object)omni);
                }
            }
        }

        // Only a SoundInput error belonging to the identified JTDX process may be
        // dismissed. Leave settings, log prompts and all other dialogs to the operator.
        static bool SoundInput(IntPtr hwnd,int pid)
        {
            var dialog=AutomationElement.FromHandle(hwnd);
            if (dialog==null || dialog.Current.ProcessId!=pid) return false;
            object pattern;
            if (!Owned(GetWindow(hwnd,4),pid) &&
                (!dialog.TryGetCurrentPattern(WindowPattern.Pattern,out pattern) ||
                    !((WindowPattern)pattern).Current.IsModal)) return false;
            var buttons=dialog.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
            int ok=0;
            foreach (AutomationElement b in buttons)
            {
                if (b.Current.Name.Replace("&","").Replace("ОК","OK").Equals("OK",StringComparison.OrdinalIgnoreCase))
                    ++ok;
                else if (b.Current.AutomationId!="Close") return false;
            }
            if (ok!=1) return false;
            var rows=dialog.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text));
            if (rows.Count>8) return false;
            foreach (AutomationElement row in rows)
                if (row.Current.Name.IndexOf("SoundInput",StringComparison.OrdinalIgnoreCase)>=0) return true;
            return false;
        }
        internal static bool DismissAudioError(int pid,Func<bool> valid)
        {
            bool dismissed=false;
            EnumWindows(delegate(IntPtr w,IntPtr unused) {
                if (!Owned(w,pid) || !IsWindowEnabled(w) ||
                    !ClassName(w).StartsWith("Qt",StringComparison.Ordinal) && ClassName(w)!="#32770") return true;
                string caption=Caption(w);
                if (!caption.Equals("JTDX",StringComparison.OrdinalIgnoreCase)) return true;
                try
                {
                    if (SoundInput(w,pid) && valid() && Owned(w,pid) && IsWindowEnabled(w))
                        dismissed=PostMessage(w,0x10,IntPtr.Zero,IntPtr.Zero);
                }
                catch (Exception) { }
                return !dismissed;
            },IntPtr.Zero);
            return dismissed;
        }
        internal static int JtdxPid(string path)
        {
            Process[] clients=Process.GetProcessesByName("jtdx");
            try
            {
                return clients.Length==1 && String.Equals(MainForm.RunningExecutable(clients[0].Id),path,
                    StringComparison.OrdinalIgnoreCase) ? clients[0].Id : 0;
            }
            finally { foreach (var client in clients) client.Dispose(); }
        }
        internal static bool StandardProfile(IniFile ini)
        {
            return ini.Get("Configuration","Rig","")=="OmniRig Rig 1" &&
                ini.Get("Configuration","SoundInName","").IndexOf("USB Audio CODEC",StringComparison.OrdinalIgnoreCase)>=0 &&
                ini.Get("Configuration","SoundOutName","").IndexOf("USB Audio CODEC",StringComparison.OrdinalIgnoreCase)>=0 &&
                ini.Get("Configuration","UDPServer","")=="127.0.0.1" &&
                ini.Get("Configuration","UDPServerPort","")==SettingsManager.ListenPort.ToString();
        }
        internal static bool DefaultLaunch(string line,string path)
        { return !String.IsNullOrWhiteSpace(line) && String.Equals(line.Trim().Trim('"'),path,StringComparison.OrdinalIgnoreCase); }

        internal static void CloseAudioClient(int pid,string path,string profile,Func<bool> valid)
        {
            if (pid<=0 || JtdxPid(path)!=pid || !StandardProfile(new IniFile(profile)) ||
                JtdxPatcher.HashFile(path)!=JtdxPatcher.PatchedHash) throw new InvalidOperationException("Проверьте файл и звуковой профиль JTDX.");
            using (var info=new ManagementObject("Win32_Process.Handle='"+pid+"'"))
                if (!DefaultLaunch(info["CommandLine"] as string,path))
                    throw new InvalidOperationException("У JTDX особые параметры запуска. Перезапустите его вручную.");
            using (var client=Process.GetProcessById(pid))
            {
                IntPtr w=client.MainWindowHandle;
                if (!Owned(w,pid) || GetWindow(w,4)!=IntPtr.Zero || !IsWindowEnabled(w) ||
                    !Caption(w).StartsWith("JTDX",StringComparison.OrdinalIgnoreCase) ||
                    !ClassName(w).StartsWith("Qt",StringComparison.Ordinal) || !valid() ||
                    !PostMessage(w,0x10,IntPtr.Zero,IntPtr.Zero))
                    throw new InvalidOperationException("JTDX ожидает ответа или занят. Проверьте открытые окна.");
            }
        }

        internal static int StartAudioClient(string path,string profile,Func<bool> valid)
        {
            if (!StandardProfile(new IniFile(profile)) || JtdxPatcher.HashFile(path)!=JtdxPatcher.PatchedHash ||
                JtdxPatcher.IsRunning() || !valid()) throw new InvalidOperationException("Проверьте подготовку и профиль JTDX.");
            using (var client=Process.Start(new ProcessStartInfo(path) {
                UseShellExecute=false, WorkingDirectory=Path.GetDirectoryName(path), WindowStyle=ProcessWindowStyle.Minimized }))
                return client.Id;
        }
    }
}
