using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;

public static class Composition
{
    public static readonly Size[] Sizes={new Size(1280,720),new Size(1920,1080),new Size(2560,1440),new Size(3840,2160),new Size(1920,1200)};
    public static Rectangle Box(IEnumerable<Layer> group)
    {
        return group.Select(a=>a.Bounds()).Aggregate(Rectangle.Union);
    }
    public static Point Limit(Rectangle box,int x,int y)
    {
        return new Point(Math.Max(-box.Left,Math.Min(1920-box.Right,x)),Math.Max(-box.Top,Math.Min(1080-box.Bottom,y)));
    }
    public static int Magnet(int origin,int length,IEnumerable<int> targets,int tolerance,out int guide)
    {
        guide=-1;
        int best=tolerance+1,delta=0;
        foreach(int t in targets)
            foreach(int edge in new[]{origin,origin+length,origin+length/2})
                if(Math.Abs(t-edge)<best)
                {
                    delta=t-edge;
                    best=Math.Abs(delta);
                    guide=t;
                }
        return origin+delta;
    }
    public static void Arrange(Layer[] group,int command)
    {
        if(group.Length==0)return;
        Rectangle box=Box(group);
        if(command>=6)
        {
            if(group.Length<3)return;
            bool x=command==6;
            var ordered=group.OrderBy(a=>x?a.x:a.y).ToArray();
            int free=(x?box.Width:box.Height)-ordered.Sum(a=>x?a.w:a.h);
            if(free<0)throw new Exception("Недостаточно места. Раздвиньте крайние слои.");
            int cursor=x?box.Left:box.Top;
            for(int i=0;i<ordered.Length;i++)
            {
                var a=ordered[i];
                int at=cursor+(int)Math.Round((double)i*free/(ordered.Length-1));
                if(x)a.x=at;else a.y=at;
                cursor+=x?a.w:a.h;
            }
            return;
        }
        if(group.Length==1)box=new Rectangle(0,0,1920,1080);
        foreach(var a in group)
            switch(command)
            {
                case 0:a.x=box.X;break;
                case 1:a.x=box.X+(box.Width-a.w)/2;break;
                case 2:a.x=box.Right-a.w;break;
                case 3:a.y=box.Y;break;
                case 4:a.y=box.Y+(box.Height-a.h)/2;break;
                case 5:a.y=box.Bottom-a.h;break;
            }
    }
    public static void Style(Layer from,Layer to)
    {
        to.color=from.color;to.fill=from.fill;to.hover=from.hover;to.down=from.down;
        to.disabled=from.disabled;to.outline=from.outline;to.opacity=from.opacity;
        to.size=from.size;to.font=from.font;to.align=from.align;
        to.radius=from.radius;to.pad=from.pad;to.stroke=from.stroke;
    }
}
