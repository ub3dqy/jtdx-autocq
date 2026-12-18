using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace JtdxAutoCq
{
    // The local UDP stop must also run when the WinForms thread is blocked.
    internal sealed class RemoteStopGuard : IDisposable
    {
        readonly Stopwatch clock;
        readonly Action halt;
        readonly System.Threading.Timer timer;
        readonly object gate = new object();
        long last;
        bool closed;
        internal volatile bool Expired;

        internal RemoteStopGuard(Stopwatch clock, long last, Action halt)
        {
            this.clock = clock; this.last = last; this.halt = halt;
            timer = new System.Threading.Timer(delegate { Check(clock.ElapsedMilliseconds); },null,500,500);
        }
        internal void Refresh(long sent)
        {
            lock (gate) if (!Expired && !closed) last = sent;
        }
        internal void Check(long now)
        {
            lock (gate)
            {
                if (closed || now-last < 8000) return;
                Expired = true;
                try { halt(); } catch (Exception) { }
            }
        }
        public void Dispose()
        {
            lock (gate) closed = true;
            timer.Dispose();
        }
    }

    internal sealed class RemoteCommand
    {
        public string id { get; set; }
        public string name { get; set; }
        public int value { get; set; }
        public int freq { get; set; }
        public int rf { get; set; }
    }

    internal sealed class RemoteReply
    {
        public string owner { get; set; }
        public string token { get; set; }
        public string boot { get; set; }
        public string controller { get; set; }
        public int ttl { get; set; }
        public RemoteCommand command { get; set; }
    }

    internal sealed class RemoteLink
    {
        internal const string Panel = "https://ub3dqy.com/ru/account/remote/";
        const string Api = "https://ub3dqy.com/api/autocq/remote/";
        internal readonly string Boot = Guid.NewGuid().ToString("N");
        internal readonly int[] Bands;
        internal readonly int Cap;
        internal readonly string Owner;
        internal readonly string Token;
        internal volatile bool Closed;
        internal volatile bool Interlocked;
        internal readonly Stopwatch Clock = Stopwatch.StartNew();
        internal long Last = -1;
        internal volatile string Controller = "";
        internal string OwnerLease = "", LastCommand = "", Ack = "", Result = "";
        internal bool Polling;
        internal long Next;
        internal bool Owned { get { return OwnerLease.Length != 0; } }
        internal bool Live(long now)
        { return !Closed && Last >= 0 && now - Last < 8000 && Controller.Length == 64; }
        internal bool Lost(long now)
        { return Owned && (!Live(now) || Controller != OwnerLease); }

        internal RemoteLink(RemoteReply pair, int[] bands, int cap)
        {
            if (pair == null || !Regex.IsMatch(pair.owner ?? "", @"\A[A-Za-z0-9/]{3,24}\z")
                || !Regex.IsMatch(pair.token ?? "", @"\A[a-f0-9]{64}\z")
                || bands == null || bands.Length == 0 || cap < 1 || cap > 100)
                throw new InvalidDataException("Проверьте привязку станции, диапазоны и мощность.");
            Owner = pair.owner.ToUpperInvariant(); Token = pair.token; Bands = bands; Cap = cap;
        }

        internal bool Accept(RemoteReply reply, long sent, long now)
        {
            if (Closed || reply == null || reply.boot != Boot || now - sent >= 5000) return false;
            Last = sent;
            Controller = reply.controller ?? "";
            var cmd = reply.command;
            if (cmd == null || cmd.id == LastCommand || !Regex.IsMatch(cmd.id ?? "", @"\A[a-f0-9]{32}\z")) return false;
            LastCommand = cmd.id;
            return reply.ttl > now - sent && reply.ttl <= 7000 && (cmd.name == "stop" || Live(now));
        }

        static JavaScriptSerializer Json()
        { return new JavaScriptSerializer { MaxJsonLength = 8192, RecursionLimit = 6 }; }

        internal static RemoteReply Exchange(object data, string token)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Json().Serialize(data));
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(Api);
            request.Method = "POST"; request.ContentType = "application/json";
            request.AllowAutoRedirect = false; request.Timeout = request.ReadWriteTimeout = 4000;
            request.UserAgent = "JTDX-AutoCQ/remote";
            if (!String.IsNullOrEmpty(token)) request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
            request.ContentLength = bytes.Length;
            using (var stream = request.GetRequestStream()) stream.Write(bytes,0,bytes.Length);
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var input = response.GetResponseStream())
            {
                if (response.StatusCode != HttpStatusCode.OK || !response.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                byte[] buffer = new byte[8193]; int offset = 0, count;
                while ((count = input.Read(buffer,offset,buffer.Length-offset)) > 0)
                {
                    offset += count;
                    if (offset >= buffer.Length) throw new InvalidDataException();
                }
                return Json().Deserialize<RemoteReply>(Encoding.UTF8.GetString(buffer,0,offset));
            }
        }

        internal static void Save(string path, RemoteReply pair)
        {
            new RemoteLink(pair, new[]{80}, 1);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] data = Encoding.UTF8.GetBytes(Json().Serialize(new {pair.owner,pair.token}));
            File.WriteAllBytes(path, ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser));
        }

        internal static RemoteReply Load(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return Json().Deserialize<RemoteReply>(Encoding.UTF8.GetString(data));
        }
    }
}
