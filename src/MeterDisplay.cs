using System;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace JtdxAutoCq
{
    internal sealed class MeterDisplay : Control
    {
        readonly MeterHistory history;
        readonly bool demo;
        internal const string Waiting="Жду показания IC-7300 через OmniRig";
        internal string Reason=Waiting;
        internal string ResetMessage;
        MeterFrame shown;
        DateTime shownUtc;
        internal void Present()
        {
            shown=history.Checking ? null : history.Live;
            shownUtc=history.SampleUtc;
            Invalidate();
        }
        static readonly Color Ink=Color.FromArgb(6,19,32), Sky=Color.FromArgb(73,208,255),
            Light=Color.FromArgb(230,249,255), Soft=Color.FromArgb(155,186,206),
            Green=Color.FromArgb(75,231,182), Hot=Color.FromArgb(255,104,96),
            Rail=Color.FromArgb(37,63,83), Card=Color.FromArgb(13,35,52),
            Red=Color.FromArgb(148,39,48), Gold=Color.FromArgb(255,202,105);

        internal MeterDisplay(MeterHistory h,bool example)
        {
            history=h;
            demo=example;
            DoubleBuffered=true;
            ResizeRedraw=true;
            BackColor=Ink;
            AccessibleName="Приборы IC-7300";
        }

        static void Box(Graphics g,Color c,float x,float y,float w,float h)
        { using (var b=new SolidBrush(c)) g.FillRectangle(b,x,y,w,h); }

        static void TextAt(Graphics g,string value,float x,float y,float w,float h,float size,
            Color c,bool bold=false,StringAlignment align=StringAlignment.Near,bool digits=false)
        {
            using (var font=new Font(digits ? "Consolas" : "Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            using (var b=new SolidBrush(c))
            using (var format=new StringFormat { Alignment=align,LineAlignment=StringAlignment.Center,
                FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter })
                g.DrawString(value,font,b,new RectangleF(x,y,w,h),format);
        }

        static void Bar(Graphics g,float x,float y,float w,float h,double fraction,Color c,double redAt=2)
        {
            int steps=(int)(w/6);
            float step=w/steps;
            int fill=fraction<=0 ? 0 : Math.Max(1,(int)Math.Round(fraction*steps));
            using (var idle=new SolidBrush(Rail))
            using (var lit=new SolidBrush(c))
            using (var red=new SolidBrush(Hot))
                for (int i=0;i<steps;i++)
                    g.FillRectangle(i>=fill ? idle : (i+1.0)/steps>=redAt ? red : lit,
                        x+step*i,y,step-1.6f,h);
        }

        static void Large(Graphics g,int y,string label,string value,string[] ticks,double fraction,Color c,double redAt)
        {
            TextAt(g,label,18,y+3,88,34,24,Light,true);
            Bar(g,110,y+11,488,18,fraction,c,redAt);
            for (int i=0;i<ticks.Length;i++)
                TextAt(g,ticks[i],110+488f*i/(ticks.Length-1)-25,y+29,50,21,14,
                    (double)i/(ticks.Length-1)>=redAt ? Hot : Soft,false,StringAlignment.Center);
            TextAt(g,value,599,y+1,124,39,31,fraction>=redAt ? Hot : fraction<0 ? Soft : c,true,StringAlignment.Far,true);
        }

        static void Small(Graphics g,int x,int y,string name,string value,double fraction,Color color)
        {
            TextAt(g,name,x,y,76,30,17,Soft,true);
            Bar(g,x+75,y+10,156,11,fraction,color);
            TextAt(g,value,x+231,y,103,30,19,fraction<0 ? Soft : Light,true,StringAlignment.Far,true);
        }

        static string Number(double n,string units,bool whole=false)
        { return n<0 ? "—" : n.ToString(whole ? "0" : "0.0",IcomMeters.Ru)+units; }
        static string MHz(int hz) { return (hz/1000000.0).ToString("0.000000",IcomMeters.Ru); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width<1 || Height<1) return;
            Graphics g=e.Graphics;
            float scale=Math.Min(Width/740f,Height/452f);
            g.TranslateTransform((Width-740*scale)/2,(Height-452*scale)/2);
            g.ScaleTransform(scale,scale);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            MeterFrame f=shown;
            bool live=f!=null, tx=live && f.Tx;
            Color state=live ? tx ? Hot : Green : Gold;
            Box(g,Card,0,0,740,92);
            Box(g,state,0,0,5,92);
            TextAt(g,"IC-7300",18,6,104,25,17,Light,true);
            TextAt(g,live ? f.Mode+"   /   "+f.Filter : "—",130,6,174,25,17,Sky,true);
            if (demo) TextAt(g,"ДЕМО",325,6,94,25,15,Gold,true);
            TextAt(g,live ? shownUtc.ToString("HH:mm:ss")+" UTC" : history.Checking ? "ПОВТОР ОПРОСА" : "НЕТ ДАННЫХ",481,6,240,26,17,
                live ? Soft : Gold,true,StringAlignment.Far,true);
            Box(g,state,22,40,67,36);
            TextAt(g,live ? tx ? "TX" : "RX" : "?",22,39,67,36,23,Ink,true,StringAlignment.Center,true);
            TextAt(g,live ? MHz(f.Hertz) : "—",121,25,305,65,54,Light,true,StringAlignment.Near,true);
            TextAt(g,"МГц",426,46,74,31,20,Soft,true);
            TextAt(g,"Установка RF POWER",499,33,222,21,15,Soft,false,StringAlignment.Far);
            TextAt(g,live && f.Setting>=0 ? f.Setting+" %" : "—",514,53,207,31,26,Light,true,StringAlignment.Far,true);

            int po=tx ? f.Po : -1;
            int swr=po>0 ? f.Swr : -1;
            Large(g,101,"Po",IcomMeters.PowerText(po),new[] {"0","25","50","75","100 %"},
                IcomMeters.Power(po)/100,Sky,1.001);
            Large(g,157,"КСВ",IcomMeters.RatioText(swr),new[] {"1","1,5","2","2,5","3+"},
                swr<0 ? -1 : (IcomMeters.Ratio(swr)-1)/2,Green,(history.Limits.Swr-1)/2);

            Box(g,Card,14,217,350,118);
            Box(g,Card,376,217,350,118);
            double s=live && !tx ? IcomMeters.Strength(f.Signal) : -1;
            string signal=s<0 ? "—" : s<=9 ? "S"+Number(s,"",true) : "S9+"+Number((s-9)*6,"",true);
            Small(g,22,224,"S",signal,s/19,Sky);
            double alc=tx ? IcomMeters.Alc(f.Alc) : -1;
            Small(g,22,261,"ALC",Number(alc," %",true),alc/100,alc>100 ? Hot : Sky);
            double comp=tx ? IcomMeters.Compression(f.Comp) : -1;
            Small(g,22,298,"COMP",Number(comp," дБ",true),comp/30,Sky);
            double vd=live ? IcomMeters.Volts(f.Vd) : -1;
            double id=live ? IcomMeters.Amps(f.Id) : -1;
            Small(g,385,224,"Vd",Number(vd," В"),(vd-10)/6,Green);
            Small(g,385,261,"Id",Number(id," А"),id/25,Sky);
            if (live && !tx)
            {
                if (f.Ovf==1) Box(g,Red,385,296,330,34);
                TextAt(g,f.Ovf==1 ? "OVF   ·   Перегрузка приёмника" :
                    f.Ovf==0 ? "OVF   ·   Перегрузки нет" : "OVF   ·   Нет данных",
                    385,297,330,31,17,f.Ovf==1 ? Color.White : f.Ovf==0 ? Green : Soft,true,StringAlignment.Center);
            }
            else TextAt(g,"Vd   10–16 В      ·      Id   0–25 А",386,297,330,31,15,Soft,false,StringAlignment.Center);

            bool peak=history.Peak>=0;
            TextAt(g,tx ? "Пики TX" : "Последний TX",17,343,147,43,17,Soft,true);
            TextAt(g,peak ? history.TxTime.ToString("HH:mm:ss")+" UTC   ·   "+MHz(history.TxHz)+" МГц" : "—",
                168,343,303,43,16,Soft);
            TextAt(g,"Po  "+IcomMeters.PowerText(history.Peak),464,343,120,43,18,Sky,true);
            TextAt(g,"КСВ  "+IcomMeters.RatioText(history.Worst),573,343,149,43,18,
                history.Limits.High(history.Worst) ? Hot : Green,true,StringAlignment.Far);

            bool alert=history.Alert!="";
            Box(g,history.Locked ? Red : !live ? Color.FromArgb(85,59,25) : alert ? Red : Card,0,391,740,61);
            if (history.Locked)
            {
                TextAt(g,"ТРЕВОГА   ·   "+history.Trip,18,391,704,34,19,Color.White,true);
                TextAt(g,!live || tx ? "Приём не подтверждён! Если IC-7300 передаёт, снимите TX вручную." :
                    ResetMessage,18,422,704,24,15,Light);
            }
            else if (history.Checking)
            {
                TextAt(g,"IC-7300 отвечает. Повторно запрашиваю показания",18,391,704,34,19,Gold,true);
                TextAt(g,"Если показания не вернутся, AutoCQ выключит автомат и отправит команду «Стоп TX».",18,422,704,24,15,Light);
            }
            else if (!live)
            {
                TextAt(g,Reason,18,alert ? 392 : 400,702,38,19,Gold,true);
                if (alert) TextAt(g,history.Alert,18,424,702,23,15,Light,true);
            }
            else
            {
                TextAt(g,alert ? history.Alert : tx ? "Идёт передача" : "Приём",
                    18,391,701,34,20,alert ? Color.White : state,true);
                string protection=history.Guarding ? "Защита TX включена" : "КСВ и Po · предупреждения";
                TextAt(g,protection+"   ·   "+history.Limits.Summary()+(f.Vd<0 ? "   ·   Опрос сокращён" : ""),
                    18,422,704,24,15,alert ? Light : Soft);
            }
        }
    }
}
