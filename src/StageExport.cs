using System;

public static partial class Export
{
    static void Pose(Action<string> line,Ev e,string who){
        line("show "+who+" "+e.sprite+":");
        string goal="xpos "+N(e.CenterX/100.0)+" ypos "+N(e.stageY/100.0);
        string start=e.moveMs==0?goal:"xpos "+N(e.fromX/100.0)+" ypos "+N(e.fromY/100.0);
        line("    xanchor 0.5 yanchor 1.0 "+start+" zoom "+N(e.sizePct/100.0)+" xzoom "+(e.mirror?"-1.0":"1.0"));
        if(e.moveMs>0)line("    linear "+N(e.moveMs/1000.0)+" "+goal);
    }
    static void Camera(Action<string> line,Scene sc,Project p){
        line("camera:");
        line("    xalign "+N(sc.focusX/100.0)+" yalign "+N(sc.focusY/100.0)+" xoffset 0 zoom 1.0");
        if(sc.shake)line("    parallel:");
        line((sc.shake?"        ":"    ")+(sc.panMs>0?"linear "+N(sc.panMs/1000.0)+" ":"")+"zoom "+N(sc.cameraZoom/100.0));
        if(sc.shake){
            line("    parallel:");
            for(int i=0;i<6;i++)line("        linear 0.05 xoffset "+(i==5?0:p.width*(i%2==0?1:-1)/85));
        }
    }
    static void Weather(Action<string> l,Project p){
        l("transform rt_drop(px, duration, delay):");
        l("    xpos px ypos -0.05");
        l("    pause delay");
        l("    block:");
        l("        ypos -0.05");
        l("        linear duration ypos 1.0");
        l("        repeat");
        l("transform rt_mist(py, delay):");
        l("    ypos py xpos -1.0");
        l("    pause delay");
        l("    block:");
        l("        xpos -1.0");
        l("        linear 14.5 xpos 1.0");
        l("        repeat");
        l("screen rt_weather(effect):");
        l("    zorder -100");
        l("    if effect == 'Туман':");
        l("        add Solid('#deecff20')");
        l("        for i in range(8):");
        l("            add Solid('#deecff10', xysize=(config.screen_width, config.screen_height // 3)) at rt_mist((i * 31 % 97) / 100.0, i * 1.6)");
        l("    elif effect == 'Снег':");
        int dot=Math.Max(2,p.width/280);
        l("        for i in range(95):");
        l("            add Solid('#e1f0ffcb', xysize=("+dot+", "+dot+")) at rt_drop((i * 47 % 101) / 100.0, 4.6, (i * 0.317 % 1) * 4.6)");
        l("    else:");
        l("        for i in range(95):");
        l("            add Solid('#e1f0ff80', xysize=("+Math.Max(1,p.width/800)+", "+Math.Max(5,p.height/34)+")) at rt_drop((i * 47 % 101) / 100.0, 0.85, (i * 0.317 % 1) * 0.85)");
    }
}