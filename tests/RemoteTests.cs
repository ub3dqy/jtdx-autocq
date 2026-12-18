using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;
using JtdxAutoCq;

static class RemoteTests
{
    static void Check(bool ok)
    { if (!ok) throw new Exception("Remote safety invariant failed."); }

    sealed class Fake
    {
        internal readonly List<string> Writes = new List<string>();
        internal string Mode = "2600010101", Split="0F00", Tx="1C0000", Frequency="0030570300", Power="0051";
        internal bool Dropped, FailReadback;
        internal string Ask(string body,int size)
        {
            switch (body)
            {
                case "2600": return Mode;
                case "0F": return Split;
                case "1C00": return Tx;
                case "03": return "03"+Frequency;
                case "140A": return "140A"+Power;
            }
            Writes.Add(body);
            if (!FailReadback && body.StartsWith("05")) Frequency = body.Substring(2);
            if (!FailReadback && body.StartsWith("140A")) Power = body.Substring(4);
            return "FB";
        }
        internal RigSnapshot Run(string name,int value=0,int status=4,int hz=3573000)
        { return Icom7300.Run(status,name,value,hz,20,Ask,()=>!Dropped); }
    }

    internal static void RunAll(Action<string,Action> run)
    {
        run("Remote: CI-V echo, BCD frequency, USB wake at 115200 baud and power readback",delegate {
            Check(Icom7300.FrequencyBcd(3573000)=="0030570300");
            string frame=Icom7300.Frame("140A");
            Check(Icom7300.Decode(frame, frame+"FEFEE094140A0013FD")=="140A0013");
            Check(Icom7300.Frame("1801").Length==314);
            var cat=new Fake();
            Check(cat.Run("power",5).Power==5 && cat.Writes[0]=="140A0013");
            Check(cat.Run("band",7074000).Hertz==7074000 && cat.Writes[1]=="050040070700");
            cat.FailReadback=true;
            Check(cat.Run("power",10,4,7074000).Result=="check");
        });
        run("Remote: no PTT, no writes during TX, stale CAT, expired lease or invalid band or RF power",delegate {
            var cat=new Fake();
            Check(cat.Run("start",20).Result=="ok");
            Check(cat.Run("resume",19).Result!="ok");
            Check(cat.Run("power",21).Result!="ok");
            Check(cat.Run("power",0).Result!="ok");
            Check(cat.Run("band",1111111).Result!="ok");
            Check(cat.Run("off",0,4,7074000).Result!="ok");
            Check(cat.Run("on").Result!="ok");
            cat.Mode="2600010102";
            Check(cat.Run("start",20).Result!="ok");
            cat.Mode="2600010101"; cat.Split="0F01";
            Check(cat.Run("start",20).Result!="ok");
            cat.Tx="1C0001";
            Check(cat.Run("off").Result=="busy");
            cat.Tx="1C0000"; cat.Dropped=true;
            Check(cat.Run("off").Result!="off_sent" && cat.Writes.Count==0);
        });
        run("Remote: power on/off requests have distinct unconfirmed states",delegate {
            var cat=new Fake();
            Check(cat.Run("off").Result=="off_sent" && cat.Writes[0]=="1800");
            Check(cat.Run("on",0,3).Result=="on_sent" && cat.Writes[1]=="1801");
            Check(!cat.Run("on",0,2).Sleeping && cat.Writes.Count==2);
            Check(RemoteBands.Allowed("FT4",new[]{40},7047500));
            Check(!RemoteBands.Allowed("FT8",new[]{80},7074000));
            Check(!RemoteBands.Allowed("FT4",new[]{160},0));
        });
        run("Remote: reject replay and stale start, stop only web-owned runs on lease loss",delegate {
            var pair = new RemoteReply {owner="W1AAA",token=new string('a',64)};
            var link=new RemoteLink(pair,new[]{80},20);
            var reply=new RemoteReply {boot=link.Boot,controller=new string('b',64),ttl=6500,
                command=new RemoteCommand {name="start",id=Guid.NewGuid().ToString("N"),freq=3573000,rf=20}};
            var codec=new JavaScriptSerializer();
            Check(link.Accept(codec.Deserialize<RemoteReply>(codec.Serialize(reply)),10,75));
            Check(!link.Accept(reply,10,75) && !link.Lost(9000));
            link.OwnerLease=link.Controller;
            Check(link.Lost(8010) && !link.Lost(8009));
            reply.controller=new string('c',64);
            reply.command.id=Guid.NewGuid().ToString("N");
            reply.ttl=151;
            Check(!link.Accept(reply,50,201) && link.Lost(201));
            reply.command.name="stop"; reply.controller=""; reply.command.id=Guid.NewGuid().ToString("N");
            Check(link.Accept(reply,100,200));
            reply.boot=Guid.NewGuid().ToString("N");
            Check(!link.Accept(reply,100,200));
        });
        run("Remote: out-of-band watchdog remains latched after UI freeze, disarmed on release",delegate {
            int halts=0;
            var guard = new RemoteStopGuard(Stopwatch.StartNew(),0,()=>halts++);
            guard.Refresh(100);
            guard.Check(8099); Check(halts==0);
            guard.Check(8100); Check(halts==1 && guard.Expired);
            guard.Refresh(8150); guard.Check(8200); Check(halts==2);
            guard.Dispose(); guard.Check(10000); Check(halts==2);
        });
        run("Remote: station key encrypted for current Windows account, no plaintext saved",delegate {
            string path=Path.GetTempFileName();
            try
            {
                var pair=new RemoteReply {owner="W1AAA",token=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")};
                RemoteLink.Save(path,pair);
                Check(!File.ReadAllText(path).Contains(pair.token) && RemoteLink.Load(path).token==pair.token);
            }
            finally { File.Delete(path); }
        });
    }
}
