using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public partial class Studio
{
    // The illustration lives entirely inside the start page and requires no assets on disk.
    sealed class Landscape:Canvas
    {
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            if(Width<2||Height<2)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(Width/380f,Height/550f);
            using(var sky=new LinearGradientBrush(new Rectangle(0,-2,380,554),C("201D39"),C("D787AD"),90f)){
                sky.InterpolationColors=new ColorBlend{
                    Positions=new[]{0f,.48f,.75f,.91f,1f},
                    Colors=new[]{C("201D39"),C("272349"),C("53428E"),C("B476B2"),C("FFC4B0")}};
                g.FillRectangle(sky,0,0,380,550);
            }
            var stars=new Random(17);
            for(int i=0;i<115;i++){
                int x=stars.Next(380),y=stars.Next(266,505);
                using(var b=new SolidBrush(Color.FromArgb(stars.Next(48,212),Color.White)))
                    g.FillEllipse(b,x,y,i%8==0?2:1,i%8==0?2:1);
            }
            using(var halo=new GraphicsPath()){
                halo.AddEllipse(166,290,193,193);
                using(var light=new PathGradientBrush(halo)){
                    light.CenterColor=Color.FromArgb(136,255,182,150);
                    light.SurroundColors=new[]{Color.Transparent};
                    g.FillPath(light,halo);
                }
            }
            using(var moon=new SolidBrush(C("FFEBD5")))g.FillEllipse(moon,226,350,73,73);
            for(int i=0;i<3;i++){
                var points=new PointF[43];
                for(int j=0;j<=40;j++){
                    float x=j*9.5f;
                    float y=422+38*i+(float)(17*Math.Sin(j*.33+i*4)+12*Math.Cos(.18*j+i*1.5))+stars.Next(-5,6);
                    points[j]=new PointF(x,y);
                }
                points[41]=new PointF(380,550);points[42]=new PointF(0,550);
                using(var b=new SolidBrush(C(new[]{"544382","332C60","211D40"}[i])))g.FillPolygon(b,points);
                if(i==0)continue;
                using(var b=new SolidBrush(C(i==1?"332C60":"211D40")))
                    for(int j=0;j<40;j++){
                        float x=points[j].X,y=points[j].Y+5,h=stars.Next(8,23)*i;
                        if(i==2)h*=1.65f;
                        for(int n=0;n<3;n++){
                            float w=h*(.10f+.04f*n),t=y-h+h*.24f*n;
                            g.FillPolygon(b,new[]{new PointF(x,t),new PointF(x-w,t+h*.57f),new PointF(x+w,t+h*.57f)});
                        }
                    }
            }
            using(var b=new SolidBrush(C("151528")))g.FillPolygon(b,new[]{new Point(0,470),new Point(155,539),new Point(380,503),new Point(380,550),new Point(0,550)});
        }
    }
    void Welcome(){
        var frame=new Canvas{BackColor=surface};
        frame.Width=980;frame.Height=550;
        frame.Font=new Font("Segoe UI",10);
        body.Controls.Add(frame);
        frame.Location=new Point(Math.Max(0,(body.Width-frame.Width)/2),Math.Max(0,(body.Height-frame.Height)/2));
        frame.Anchor=AnchorStyles.None;
        var art=new Landscape{Dock=DockStyle.Left,Width=380,BackColor=C("211E3B")};
        frame.Controls.Add(art);
        var logo=Brand.Logo(264,68);logo.Location=new Point(37,37);art.Controls.Add(logo);
        var subtitle=Lab("Конструктор визуальных новелл");
        subtitle.Location=new Point(42,115);subtitle.BackColor=Color.Transparent;subtitle.ForeColor=C("D1C8F4");art.Controls.Add(subtitle);
        Action<Control,string,Action,int,int,int,bool,string> add=(parent,label,run,x,y,w,primary,icon)=>{
            var b=(StudioButton)Btn(label,run,primary);
            b.Symbol=icon;b.AutoSize=false;b.SetBounds(x,y,w,43);
            parent.Controls.Add(b);
        };
        add(art,"Новый проект",New,40,171,300,true,"\uE710");
        add(art,"Открыть проект…",Open,40,224,300,false,"\uE8E5");
        var feed=new FlowLayoutPanel{Location=new Point(409,24),Size=new Size(frame.Width-439,frame.Height-100),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,BackColor=surface};
        frame.Controls.Add(feed);
        var head=Lab("Недавние проекты",true);
        head.Font=new Font("Segoe UI",15,FontStyle.Bold);head.Margin=new Padding(4,4,0,15);
        feed.Controls.Add(head);
        var tip=new ToolTip();frame.Disposed+=delegate{tip.Dispose();};
        foreach(var path in recent.Take(5)){
            string location=path;
            var b=(StudioButton)Btn(Path.GetFileName(location),()=>LoadRoot(location));
            b.AutoSize=false;b.Size=new Size(feed.Width-29,47);b.Details=Path.GetDirectoryName(location);
            b.AccessibleDescription=location;tip.SetToolTip(b,location);feed.Controls.Add(b);
        }
        if(recent.Count==0){
            var empty=Lab("Здесь появятся проекты, которые вы открывали.");
            empty.Margin=new Padding(6,3,0,40);feed.Controls.Add(empty);
        }
        var labelDemo=Lab("Демонстрационная новелла",true);labelDemo.Margin=new Padding(5,20,0,9);feed.Controls.Add(labelDemo);
        var demo=(StudioButton)Btn("Частота тишины",DemoOpen);
        demo.AutoSize=false;demo.Details="Создать отдельную копию и открыть в редакторе";
        demo.Size=new Size(feed.Width-29,56);demo.Sample=true;feed.Controls.Add(demo);
        var foot=Bar();foot.Dock=DockStyle.None;foot.Location=new Point(405,frame.Height-62);
        foot.Controls.Add(Btn("Настройки SDK",Settings));foot.Controls.Add(Btn("О программе",About));
        foot.Controls.Add(Lab("  "+Brand.Version+"   ·   "+SDK.Version(sdk)));
        tip.SetToolTip(foot.Controls[2],sdk);frame.Controls.Add(foot);
    }
}