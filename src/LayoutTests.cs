using System;
using System.Linq;
using System.Drawing;
using System.IO;

public static class LayoutTests
{
    public static void Require(bool pass,string label)
    {
        if(!pass)throw new Exception("Layout: "+label);
    }

    public static void Run(Project p)
    {
        var group=new[]{
            new Layer{type="Кнопка",x=24,y=30,w=240,h=63},
            new Layer{type="Кнопка",x=70,y=110,w=260,h=80},
            new Layer{type="Кнопка",x=50,y=410,w=305,h=76}};
        Composition.Arrange(group,0);
        Require(group.All(a=>a.x==24),"left");
        Composition.Arrange(group,7);
        Require(Math.Abs((group[1].y-group[0].Bounds().Bottom)-(group[2].y-group[1].Bounds().Bottom))<=1,"spacing");
        Require(group.First().y==30 && group.Last().y==410,"edges");
        for(int i=0;i<8;i++)
        {
            var copy=Store.Copy(group);
            if(i==6){copy[1].x=400;copy[2].x=1100;}
            Composition.Arrange(copy,i);
            Require(copy.All(a=>new Rectangle(0,0,1920,1080).Contains(a.Bounds())),"bounds");
        }
        var r=Composition.Box(group);
        var d=Composition.Limit(r,-500,2500);
        Require(d.X==-24 && r.Bottom+d.Y==1080,"clamp");
        int guide;
        Require(Composition.Magnet(194,200,new[]{0,300,960},8,out guide)==200&&guide==300,"center snap");
        var target=group[1];
        target.action="gallery";target.unlock="scene";target.name="Открыть";target.sound="click";
        group[0].hover="#ABCDEF";group[0].size=41;
        var rect=target.Bounds();
        Composition.Style(group[0],target);
        Require(target.Bounds()==rect && target.action=="gallery" && target.unlock=="scene" && target.name=="Открыть" && target.sound=="click" && target.hover=="#ABCDEF"&&target.size==41,"style");
        foreach(var size in Composition.Sizes)
        {
            var sample=Store.Copy(p);
            sample.width=size.Width;sample.height=size.Height;
            var script=Export.Script(sample);
            Require(script.Contains("config.screen_width = "+size.Width)&&script.Contains("config.screen_height = "+size.Height),"resolution");
            Require(!script.Contains("Направляющие") && !script.Contains("Привязка"),"editor overlay");
        }
    }
}
