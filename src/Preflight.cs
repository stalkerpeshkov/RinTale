using System;
using System.IO;
using System.Text;
using System.Linq;

static class Preflight
{
    internal static void StageDemo(Project p){
        var scenes=p.Scenes().ToList();
        for(int i=0;i<Math.Min(3,scenes.Count);i++){
            var sc=scenes[i];
            sc.weather=new[]{"Дождь","Снег","Туман"}[i];
            sc.dim=true;sc.shake=i==0;sc.cameraZoom=115;sc.focusX=40;sc.panMs=1100;
            sc.note="Камера и погода. Выберите событие «Показать», чтобы изменить движение.";
            sc.favorite=true;sc.mark="Мята";sc.progress="В работе";
        }
        var x=p.Events().First(e=>e.kind=="Показать");
        x.bookmarked=true;x.fromX=5;x.fromY=105;x.moveMs=950;x.stageX=31;x.sizePct=105;x.mirror=true;
    }
    public static int Run(string sdk,string output)
    {
        if(Directory.Exists(output)) throw new IOException("Для проверки нужна новая папка.");
        Directory.CreateDirectory(output);
        string log=Path.Combine(output,"results.txt");
        bool pass=true;
        foreach(string name in new[]{"Frequency","Morning","Import","Stage"})
        {
            try
            {
                string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name=="Stage"?"Frequency":name);
                var p=name=="Import" ? new ScriptImport(Project.New(),ScriptImport.Example).result :
                    Store.Parse(File.ReadAllText(Path.Combine(root,"project.vnproj")));
                if(name=="Stage")StageDemo(p);
                var test=new Release{sdk=sdk,project=p,root=root,output=Path.Combine(output,name),
                    checkSave=name=="Frequency",build=name=="Frequency"};
                var suite=Release.Suite(p);
                string expected=name=="Frequency"||name=="Stage"?"silence":name=="Morning"?"morning":"empty_pocket";
                if(!suite.Contains("testcase "+expected+":"))throw new Exception("Не найден исходный демопроект.");
                bool ok=test.Execute();
                pass &= ok;
                File.AppendAllText(log,name+Environment.NewLine+File.ReadAllText(test.PublicLog)+Environment.NewLine,Encoding.UTF8);
            }
            catch(Exception ex)
            {
                pass=false;
                File.AppendAllText(log,name+" · Ошибка подготовки · "+ex.GetType().Name+Environment.NewLine,Encoding.UTF8);
                File.WriteAllText(Path.Combine(output,name+".error.txt"),ex.ToString());
            }
        }
        return pass?0:1;
    }
}
