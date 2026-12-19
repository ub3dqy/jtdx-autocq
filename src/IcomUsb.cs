using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace JtdxAutoCq
{
    // Match the exact CP210x configured for OmniRig Rig 1 and its two-device
    // IC-7300 hub. Port numbers and device names are never supplied by the site.
    internal sealed class IcomUsb
    {
        const string Bridge = @"USB\VID_10C4&PID_EA60";
        const string Codec = @"USB\VID_08BB&PID_2901";
        const string Hub = @"USB\VID_0451&PID_2046";
        const string EnumRoot = @"SYSTEM\CurrentControlSet\Enum\";
        internal string Port;
        internal string CodecId, BridgeId;
        internal long Arrival, BridgeArrival;
        string portPath, identity;
        uint index;

        internal static bool Admin()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        static bool Model(string id, string model)
        { return id != null && id.StartsWith(model + "\\", StringComparison.OrdinalIgnoreCase); }

        internal static bool Matches(string hub, string bridge, string[] children, uint port)
        {
            return port > 0 && port <= 255 && Model(hub,Hub) && Model(bridge,Bridge) &&
                children.Length == 2 && children.Contains(bridge,StringComparer.OrdinalIgnoreCase) &&
                children.Any(id => Model(id,Codec));
        }

        internal static string ConfiguredPort()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Afreet\Products\OmniRig\OmniRig.ini");
            var ini = new IniFile(path);
            string rig = ini.Get("RIG1","RigType","");
            int port;
            if ((rig != "IC-7300-DATA-FIL1" && rig != "IC-7300-DATA" && rig != "IC-7300") ||
                !Int32.TryParse(ini.Get("RIG1","Port",""),out port) || port < 1 || port > 4096)
                throw new InvalidOperationException("Проверьте модель IC-7300 и COM-порт в OmniRig Rig 1.");
            return "COM" + port;
        }

        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent,uint node,uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Child(out uint child,uint node,uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Sibling(out uint sibling,uint node,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Get_Device_IDW(uint node,StringBuilder id,int length,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Get_DevNode_Registry_PropertyW(uint node,uint property,out uint type,out uint value,ref uint bytes,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_ListW(ref Guid kind,string id,[Out] char[] paths,int length,uint flags);
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint attrs,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool DeviceIoControl(SafeFileHandle h,uint control,ref CycleParams input,uint count,
            out CycleParams output,uint size,out uint received,IntPtr overlapped);
        [StructLayout(LayoutKind.Sequential)]
        struct CycleParams { internal uint Index, Status; }

        static void Require(bool ok)
        {
            if (!ok) throw new InvalidOperationException("Не удалось однозначно определить USB-порт IC-7300. Проверьте подключение и профиль OmniRig.");
        }
        static string Id(uint node)
        {
            var id = new StringBuilder(512);
            Require(CM_Get_Device_IDW(node,id,id.Capacity,0)==0);
            return id.ToString();
        }

        internal static IcomUsb Find()
        {
            string com = ConfiguredPort();
            IcomUsb found = null;
            using (var keys = Registry.LocalMachine.OpenSubKey(EnumRoot+Bridge))
            {
                Require(keys != null);
                foreach (string key in keys.GetSubKeyNames())
                {
                    string instance = Bridge + "\\" + key;
                    uint dev,hub,root,child,port,type,bytes=4;
                    if (CM_Locate_DevNodeW(out dev,instance,0)!=0) continue;
                    using (var p = keys.OpenSubKey(key+@"\Device Parameters"))
                        if (p==null || !com.Equals(p.GetValue("PortName") as string,StringComparison.OrdinalIgnoreCase)) continue;
                    Require(found == null);
                    Require(CM_Get_Parent(out hub,dev,0)==0);
                    Require(CM_Get_Parent(out root,hub,0)==0);
                    Require(CM_Get_Child(out child,hub,0)==0);
                    var children = new List<string>();
                    while (true)
                    {
                        children.Add(Id(child));
                        uint next;
                        int res = CM_Get_Sibling(out next,child,0);
                        if (res == 13) break; // CR_NO_SUCH_DEVNODE
                        Require(res==0 && children.Count<3);
                        child = next;
                    }
                    // CM_DRP_ADDRESS on the radio hub is its port on the upstream hub.
                    Require(CM_Get_DevNode_Registry_PropertyW(hub,0x1d,out type,out port,ref bytes,0)==0 && type==4 && bytes==4);
                    string id = Id(hub);
                    Require(Matches(id,instance,children.ToArray(),port));
                    var guid = new Guid("F18A0E88-C30C-11D0-8815-00A0C906BED8");
                    char[] list = new char[4096];
                    Require(CM_Get_Device_Interface_ListW(ref guid,Id(root),list,list.Length,0)==0);
                    string[] paths = new string(list).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
                    Require(paths.Length==1);
                    string codec=children.First(s=>Model(s,Codec));
                    found = new IcomUsb {Port=com, index=port, portPath=paths[0], CodecId=codec,
                        BridgeId=instance, BridgeArrival=RadioAudio.Arrival(instance),
                        Arrival=RadioAudio.Arrival(codec), identity=id+"|"+instance+"|"+codec};
                }
            }
            Require(found!=null);
            return found;
        }

        internal bool Same(IcomUsb other)
        {
            return other!=null && Port==other.Port && identity==other.identity && portPath==other.portPath && index==other.index;
        }

        // The local preference follows the same device and upstream port as Same().
        // Keep Windows device paths and serial numbers out of the stored value.
        internal string PermissionKey { get { return DeviceKey(Port,identity,portPath,index); } }
        internal static string DeviceKey(string com,string devices,string parent,uint port)
        {
            string value=String.Join("\n",com,devices,parent,port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using (var sha=SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        internal static void IssueCycle(bool authorized, Func<bool> sameDevice, Func<bool> valid,
            uint port,Action<uint,uint> send)
        {
            Require(authorized && port>=1 && port<=255 && sameDevice() && valid());
            send(0x220444,port);
        }

        internal void Cycle(Func<bool> valid)
        {
            Require(Admin() && Same(Find()) && valid());
            using (var handle = CreateFileW(portPath,0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero))
            {
                if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                IssueCycle(Admin(),()=>Same(Find()),valid,index,delegate(uint control,uint port) {
                    var input = new CycleParams {Index=port};
                    CycleParams output;
                    uint returned;
                    // IOCTL_USB_HUB_CYCLE_PORT. Do not restart the host controller or the root hub.
                    if (!DeviceIoControl(handle,control,ref input,8,out output,8,out returned,IntPtr.Zero))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (returned>=8 && output.Status!=0) throw new IOException("Windows не подтвердила сброс порта.");
                });
            }
        }
    }
}
