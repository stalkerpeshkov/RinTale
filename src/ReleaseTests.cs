using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.IO.Compression;
class ReleaseTests
{
    public static void Run(Project p,string root)
    {
        string dest=Path.Combine(root,"Сборки с пробелами");
        var data=Store.Pack(p);
        var r=new Release{project=Store.Copy(p),root=root,output=dest,sdk=Path.Combine(root,"missing"),build=true};
        if(r.Execute()||r.states[0]!="Пройдено"||r.states[1]!="Ошибка"||r.states[2]!="Не запущено")throw new Exception("SDK failure handling "+File.ReadAllText(r.Log));
        if(Regex.Matches(Release.Suite(p),"(?m)^testcase ").Count!=7)throw new Exception("demo suite");
        var blank=Project.New();
        if(!Release.Suite(blank).Contains("testcase studio_menu"))throw new Exception("user menu");
        if(Regex.Matches(Release.Suite(new ScriptImport(blank,ScriptImport.Example).result),"(?m)^testcase ").Count!=2)throw new Exception("import suite");
        if(Regex.Matches(Release.Suite(p),@"run Start\(\)").Count!=5 || !Release.Suite(p).Contains("assert screen \"main_menu\""))throw new Exception("test start");
        var script=File.ReadAllText(Path.Combine(r.game,"game","script.rpy"));
        if(!script.Contains("layout.screen_main_menu()")||!script.Contains("screen main_menu():"))throw new Exception("main menu entry");
        if(Regex.Matches(Release.Suite(p),"(?m)^testcase \\w+:\\r?\\n    assert screen \"main_menu\"").Count!=7)throw new Exception("isolated menu assertions");
        if(!Release.Lines("File \"game/script.rpy\", line 17:\n game/script.rpy:22\nscript.rpy:22\nother-script.rpy:35").SequenceEqual(new[]{17,22}))throw new Exception("error mapping");
        var log=File.ReadAllText(r.PublicLog);
        if(log.Contains(root)||log.Contains(p.name)||log.Contains("Проверить пульт"))throw new Exception("summary");
        var t=new Release{project=Store.Copy(p),root=root,output=dest,sdk=r.sdk,build=true};
        t.checkSave=true;
        int calls=0;
        t.simulate=args=>{
            calls++;
            if(args.Contains(" lint "))File.WriteAllText(Path.Combine(t.dir,"lint.txt"),"OK");
            if(args.Contains(" distribute ")){
                var clean=Directory.GetDirectories(Path.Combine(t.dir,"build")).Single();
                if(File.Exists(Path.Combine(clean,"game","studio-tests.rpy"))||File.Exists(Path.Combine(clean,"script-map.txt")))throw new Exception("dirty distribution");
                using(var f=File.Create(Path.Combine(t.dir,"Windows","fixture.zip")))
                using(var z=new ZipArchive(f,ZipArchiveMode.Create))
                    foreach(var file in new[]{"Novel.exe","game/script.rpy","lib/py3-windows-x86_64/renpy.exe"})
                        using(var s=z.CreateEntry("Novel-1.0/"+file).Open())s.WriteByte(1);
            }
        };
        if(!t.Execute()||calls!=4||!File.ReadAllText(t.Log).Contains("studio_save_load")||r.dir==t.dir||!File.Exists(r.Log)||Store.Pack(p)!=data)throw new Exception("distribution fixture "+File.ReadAllText(t.Log));
        var fail=new Release{project=Store.Copy(p),root=root,output=dest,sdk=r.sdk,build=true};
        fail.simulate=args=>{if(args.Contains(" lint "))throw new Exception("game/script.rpy:"+fail.map.Keys.First());};
        if(fail.Execute()||fail.errors.Count!=1||fail.states[3]!="Не запущено"||Directory.Exists(Path.Combine(fail.dir,"Windows")))throw new Exception("lint gate");
    }
}
