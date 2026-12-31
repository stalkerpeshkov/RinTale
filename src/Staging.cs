using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

public partial class Studio
{
    internal void CheckStage(string path){
        ev=scene.events.First(i=>i.moveMs>0);
        RefreshAll();Application.DoEvents();canvas.Refresh();
        Rectangle r;
        using(var b=new Bitmap(Width,Height)){
            DrawToBitmap(b,new Rectangle(Point.Empty,Size));
            b.Save(System.IO.Path.Combine(path,"stage.png"));
        }
        r=hitAreas[ev];
        int startX=ev.CenterX;
        canvas.TestMove(r.Left+r.Width/2,r.Top+r.Height/2,MouseButtons.Left);
        if(ev.CenterX<=startX)throw new Exception("Drag");
        Step(true);
        if(ev.CenterX!=startX)throw new Exception("Undo drag");
        using(var im=new Bitmap(canvas.Width,canvas.Height))canvas.DrawToBitmap(im,canvas.ClientRectangle);
        r=hitAreas[ev];
        canvas.TestMove(r.Left+r.Width/2,r.Top+r.Height/2,MouseButtons.Right);
        if(ev.fromX<=startX)throw new Exception("Motion path");
        Step(true);
        PreviewSmoke(System.IO.Path.Combine(path,"stage-preview.png"));
    }
    void EditPose(Ev x){
        using(var d=new Sheet(this,"Спрайт   /   ЛКМ — финиш, ПКМ — старт")){
            var a=d.Number("Финиш X, %",x.CenterX,0,100);
            var b=d.Number("Низ спрайта Y, %",x.stageY,0,150);
            var z=d.Number("Размер, %",x.sizePct,10,300);
            var mirror=d.Field("Отразить",new CheckBox{Checked=x.mirror});
            var u=d.Number("Старт X, %",x.fromX,0,100);
            var v=d.Number("Старт Y, %",x.fromY,0,150);
            var t=d.Number("Движение, мс (0 выкл.)",x.moveMs,0,10000);
            if(d.ShowDialog(this)==DialogResult.OK)Change(()=>{
                x.stageX=(int)a.Value;x.stageY=(int)b.Value;x.sizePct=(int)z.Value;x.mirror=mirror.Checked;
                x.fromX=(int)u.Value;x.fromY=(int)v.Value;x.moveMs=(int)t.Value;
            });
        }
    }
    void EditCamera(){
        using(var d=new Sheet(this,"Постановка   /   "+scene.name)){
            var z=d.Number("Увеличение, %",scene.cameraZoom,100,300);
            var x=d.Number("Фокус X, %",scene.focusX,0,100);
            var y=d.Number("Фокус Y, %",scene.focusY,0,100);
            var t=d.Number("Наезд, мс (0 сразу)",scene.panMs,0,10000);
            var fx=d.SelectValue("Погода",new[]{"Нет","Снег","Туман","Дождь"},scene.weather);
            var dim=d.Field("Затемнять слушателей",new CheckBox{Checked=scene.dim});
            var shake=d.Field("Тряска в начале",new CheckBox{Checked=scene.shake});
            if(d.ShowDialog(this)==DialogResult.OK)Change(()=>{
                scene.cameraZoom=(int)z.Value;scene.focusX=(int)x.Value;scene.focusY=(int)y.Value;
                scene.panMs=(int)t.Value;scene.weather=fx.Text;scene.dim=dim.Checked;scene.shake=shake.Checked;
            });
        }
    }
    readonly Dictionary<Ev,Rectangle> hitAreas=new Dictionary<Ev,Rectangle>();
    void EnableBlocking(){
        hitAreas.Clear();
        Ev moving=null;string before=null;
        Point start=Point.Empty;int x=0,y=0;bool origin=false;
        canvas.MouseDown+=(s,e)=>{
            if(moving!=null||scene==null||e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
            moving=hitAreas.Keys.Reverse().Where(i=>hitAreas[i].Contains(e.Location)).OrderByDescending(i=>i==ev).FirstOrDefault();
            if(moving==null)return;
            origin=e.Button==MouseButtons.Right;
            start=e.Location;x=moving.CenterX;y=moving.stageY;before=Store.Pack(p);canvas.Capture=true;
        };
        canvas.MouseMove+=(s,e)=>{
            if(moving==null)return;
            double f=Math.Min((double)canvas.Width/p.width,(double)canvas.Height/p.height)*scene.cameraZoom/100;
            if(f<=0)return;
            int a=Math.Max(0,Math.Min(100,x+(int)Math.Round((e.X-start.X)*100/(p.width*f))));
            int b=Math.Max(0,Math.Min(150,y+(int)Math.Round((e.Y-start.Y)*100/(p.height*f))));
            if(origin){moving.fromX=a;moving.fromY=b;if(moving.moveMs==0)moving.moveMs=750;}
            else{moving.stageX=a;moving.stageY=b;}
            canvas.Invalidate();
        };
        Action finish=()=>{
            if(moving==null)return;
            moving=null;canvas.Capture=false;
            if(before!=Store.Pack(p)){history.Add(before);RefreshAll();}
        };
        canvas.MouseUp+=delegate{finish();};
        canvas.MouseCaptureChanged+=delegate{if(!canvas.Capture)finish();};
    }
    void DrawStage(Graphics g,Scene sc,string background,IEnumerable<Ev> cast,Ev line,int w,int h,Dictionary<Ev,DateTime> times,double ms){
        if(sc==null)return;
        bool edit=times==null;
        if(edit)hitAreas.Clear();
        double t=edit||sc.panMs==0?1:Math.Min(1,ms/sc.panMs);
        double zoom=1+(sc.cameraZoom/100.0-1)*t;
        int width=(int)(w*zoom),height=(int)(h*zoom);
        int left=(w-width)*sc.focusX/100,top=(h-height)*sc.focusY/100;
        if(!edit&&sc.shake&&ms<300)left+=(int)(w*.012*Math.Sin(ms*.07));
        Picture(g,background,new Rectangle(left,top,width,height),true);
        foreach(var x in cast){
            var a=p.actors.Find(i=>i.id==x.actor);
            if(a==null)continue;
            var sp=a.sprites.Find(i=>i.id==x.sprite);
            if(sp==null)continue;
            double k=edit||x.moveMs==0||!times.ContainsKey(x)?1:Math.Min(1,(DateTime.UtcNow-times[x]).TotalMilliseconds/x.moveMs);
            int cx=left+(int)(width*(x.fromX+(x.CenterX-x.fromX)*k)/100);
            int cy=top+(int)(height*(x.fromY+(x.stageY-x.fromY)*k)/100);
            int sw=width*x.sizePct/200,sh=height*9*x.sizePct/1000;
            var rect=new Rectangle(cx-sw/2,cy-sh,sw,sh);
            Picture(g,sp.image,rect,false,x.mirror,sc.dim&&line!=null&&line.kind=="Реплика"&&line.actor!=""&&line.actor!=x.actor);
            if(edit){
                rect.Offset((canvas.Width-w)/2,(canvas.Height-h)/2);
                hitAreas[x]=rect;
                if(x.moveMs>0){
                    using(var pen=new Pen(Color.Aquamarine,2)){
                        pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                        pen.EndCap=System.Drawing.Drawing2D.LineCap.ArrowAnchor;
                        g.DrawLine(pen,left+width*x.fromX/100,top+height*x.fromY/100-sh/2,cx,cy-sh/2);
                    }
                }
            }
        }
        if(sc.weather=="Нет")return;
        bool fog=sc.weather=="Туман",snow=sc.weather=="Снег";
        using(var brush=new SolidBrush(Color.FromArgb(fog?30:snow?200:130,225,240,255))){
            for(int i=0;i<(fog?8:95);i++){
                int px=w*(i*47%101)/100;
                double phase=(i*.317+ms/(fog?14500:snow?4600:850))%1;
                if(fog)g.FillEllipse(brush,(int)(w*(phase*2-1)),h*(i*31%97)/100-h/5,w,h/2);
                else if(snow)g.FillEllipse(brush,px,(int)(phase*h),Math.Max(2,w/280),Math.Max(2,w/280));
                else g.FillRectangle(brush,px,(int)(phase*h),Math.Max(1,w/800),Math.Max(5,h/34));
            }
        }
    }
}