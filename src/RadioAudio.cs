using System;
using System.Runtime.InteropServices;

namespace JtdxAutoCq
{
    internal enum AudioLink { Unknown, Missing, Silent, Active }

    // Read session state only. Never open a microphone or change a default device.
    internal static class RadioAudio
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Key { public Guid Set; public uint Id; }
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
        static extern int CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,[Out] byte[] value,ref uint length,uint flags);
        static byte[] Property(string id,string guid,uint index,uint kind,uint count)
        {
            uint node,type,size=count;
            var key=new Key { Set=new Guid(guid),Id=index };
            byte[] data=new byte[count];
            return !String.IsNullOrEmpty(id) && CM_Locate_DevNodeW(out node,id,0)==0 &&
                CM_Get_DevNode_PropertyW(node,ref key,out type,data,ref size,0)==0 && type==kind && size==count ? data : new byte[count];
        }
        internal static long Arrival(string id)
        { return BitConverter.ToInt64(Property(id,"83DA6326-97A6-4088-9453-A1923F573B29",102,16,8),0); }
        internal static bool DeviceLost(string id,long previous)
        {
            long current=Arrival(id);
            uint node;
            bool missing=current==0 && !String.IsNullOrEmpty(id) && CM_Locate_DevNodeW(out node,id,0)==13;
            return StationRepair.DeviceLost(previous,current,missing);
        }
        static Guid Container(string id)
        { return new Guid(Property(id,"8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C",2,13,16)); }

        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices { void EnumAudioEndpoints(int direction,int mask,out IEndpoints devices); }
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpoints { void GetCount(out int n); void Item(int index,out IEndpoint device); }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpoint
        {
            void Activate(ref Guid iid,int cls,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)]out object manager);
            void OpenPropertyStore();
            void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
        }
        [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessionManager
        { void GetAudioSessionControl(); void GetSimpleAudioVolume(); void GetSessionEnumerator(out ISessions items); }
        [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessions { void GetCount(out int n); void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session); }
        [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession
        {
            void GetState(out int state);
            void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath();
            void GetGroupingParam(); void SetGroupingParam(); void RegisterAudioSessionNotification();
            void UnregisterAudioSessionNotification(); void GetSessionIdentifier(); void GetSessionInstanceIdentifier();
            [PreserveSig] int GetProcessId(out int pid);
        }
        static void Release(object obj) { if (obj!=null) Marshal.ReleaseComObject(obj); }

        static bool Recording(IEndpoint endpoint,int pid)
        {
            object manager=null;
            ISessions items=null;
            try
            {
                Guid iid=typeof(ISessionManager).GUID;
                endpoint.Activate(ref iid,23,IntPtr.Zero,out manager);
                ((ISessionManager)manager).GetSessionEnumerator(out items);
                int n;
                items.GetCount(out n);
                for (int i=0;i<n;i++)
                {
                    object obj=null;
                    try
                    {
                        items.GetSession(i,out obj);
                        var control=(ISession)obj;
                        int state,owner;
                        control.GetState(out state);
                        if (state==1 && control.GetProcessId(out owner)==0 && owner==pid) return true;
                    }
                    finally { Release(obj); }
                }
                return false;
            }
            finally { Release(items); Release(manager); }
        }

        static AudioLink Endpoint(IDevices all,Guid radio,int direction,int pid)
        {
            IEndpoints devices=null;
            try
            {
                all.EnumAudioEndpoints(direction,1,out devices);
                int count;
                devices.GetCount(out count);
                for (int i=0;i<count;i++)
                {
                    IEndpoint endpoint=null;
                    try
                    {
                        devices.Item(i,out endpoint);
                        string id;
                        endpoint.GetId(out id);
                        if (Container(@"SWD\MMDEVAPI\"+id)!=radio) continue;
                        return direction==0 || Recording(endpoint,pid) ? AudioLink.Active : AudioLink.Silent;
                    }
                    finally { Release(endpoint); }
                }
                return AudioLink.Missing;
            }
            finally { Release(devices); }
        }

        internal static AudioLink Check(string codecId,int pid)
        {
            IDevices devices=null;
            try
            {
                Guid radio=Container(codecId);
                if (radio==Guid.Empty || pid<=0) return AudioLink.Unknown;
                devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                var output=Endpoint(devices,radio,0,pid);
                return output==AudioLink.Active ? Endpoint(devices,radio,1,pid) : output;
            }
            catch (Exception) { return AudioLink.Unknown; }
            finally { Release(devices); }
        }
    }
}
