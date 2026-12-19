using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

static class ManuscriptChecks
{
    static void Check(bool ok,string s){if(!ok)throw new Exception("Manuscript: "+s);}
    public static void Run(Project original,string root)
    {
        var p=Store.Copy(original);
        var chapter=p.chapters.First();
        var e=chapter.scenes.First().events.First(x=>x.kind=="Реплика");
        e.name="Тест. тест. ТЕСТ.";
        var choice=p.Events().First(x=>x.kind=="Выбор").options.First();
        choice.text="Тест.";
        string target=choice.target;
        var old=Store.Pack(p);
        var rows=Manuscript.Find(p,"тест.","$1",chapter,e.actor,false,false);
        Check(rows.Count==1&&rows[0].count==3&&rows[0].newText=="$1 $1 $1","literal replacement");
        Check(Manuscript.Find(p,"Тест.","",null,null,true,true).Count==2,"case and options");
        Check(Manuscript.Find(p,"Тест.","",p.chapters.Last(),null,false,false).Count==0,"chapter");
        Check(Store.Pack(p)==old,"preview changed project");
        var history=new History();
        history.Add(old);
        foreach(var h in Manuscript.Find(p,"тест.","Утро",null,null,false,true))h.Apply();
        Check(choice.target==target&&choice.text=="Утро","links");
        var revised=Store.Pack(p);
        p=history.Step(p,true);Check(Store.Pack(p)==old,"undo");
        p=history.Step(p,false);Check(Store.Pack(p)==revised,"redo");
        string path=Path.Combine(root,"manuscript");
        Store.Save(p,path,false);
        p.name="Черновик";
        Store.Save(p,path,true);
        Check(Store.Parse(File.ReadAllText(Path.Combine(path,"recovery.json"))).name==p.name,"draft");
        Store.Save(p,path,false);
        Check(Store.Pack(Store.Parse(File.ReadAllText(Directory.GetFiles(Path.Combine(path,"backups")).Single())))==revised,"backup");
        var used=Manuscript.Used(p);
        var a=p.assets.First(x=>used.Contains(x.id));
        string previous=a.file;
        a.file=Manuscript.Restore(path,a,Path.Combine(root,a.file));
        Check(File.Exists(Path.Combine(path,a.file))&&a.file!=previous&&Manuscript.Used(p).Contains(a.id),"restore");
        Check(Store.Parse(Store.Pack(p)).assets.Any(x=>x.file==a.file),"restored path");
        p.Events().First().name=new string('я',550000);
        history.Add(Store.Pack(p));p.Events().First().name="Правка";
        Check(history.Step(p,true).Events().First().name.Length==550000,"compressed history");
    }
}

public partial class Studio
{
    public void CheckReports(string path)
    {
        string before=Store.Pack(p);
        foreach(bool search in new[]{true,false})
        {
            Exception error=null;
            BeginInvoke((Action)(()=>{
                var d=Application.OpenForms.Cast<Form>().Last();
                try{
                    var grid=d.Controls.OfType<ListView>().Single();
                    var tools=d.Controls.OfType<FlowLayoutPanel>().SelectMany(t=>t.Controls.Cast<Control>()).ToList();
                    if(search)
                    {
                        var fields=tools.OfType<TextBox>().ToArray();fields[0].Text="запис";fields[1].Text="аудиозапис";
                        ((Button)d.AcceptButton).PerformClick();
                        if(grid.VirtualListSize<2||grid.SelectedIndices.Count!=1)throw new Exception("no hits");
                    }
                    else tools.OfType<CheckBox>().Single().Checked=true;
                    d.Refresh();
                    using(var b=new Bitmap(d.Width,d.Height)){
                        d.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                        b.Save(Path.Combine(path,search?"replace.png":"resources.png"));
                    }
                    if(search){
                        tools.OfType<TextBox>().First().Text="Другое";
                        if(grid.VirtualListSize!=0)throw new Exception("stale hits");
                    }
                }catch(Exception ex){error=ex;}
                finally{d.Close();}
            }));
            if(search)BatchText();else AssetsReport();
            if(error!=null)throw error;
        }
        if(Store.Pack(p)!=before)throw new Exception("Preview changed manuscript");
    }
}

public partial class Studio
{
    public void LargeProjectCheck(string path)
    {
        var home=Directory.CreateDirectory(Path.Combine(path,"load-test")).FullName;
 string fixture=home+"/input.json";
 if(!File.Exists(fixture)){
 var p=Project.New();var c=p.chapters.First();c.scenes.Clear();
 var a=new Actor{name="Вика"};p.actors.Add(a);
 for(int i=0;i<300;i++){
 var s=new Scene{name="Сцена "+i};if(i==0)p.start=s.id;else c.scenes.Last().events.Add(new Ev{kind="Переход",target=s.id});
 c.scenes.Add(s);
 for(int j=0;j<(i<100?34:33);j++)s.events.Add(new Ev{actor=a.id,name="Глава начинается утром. Как дела? "+i+" "+j});
 }c.scenes.Last().events.Add(new Ev{kind="Конец"});File.WriteAllText(fixture,Store.Pack(p));}

        using(var report=new StreamWriter(Path.Combine(home,"timings.txt")))
        {
 var t=System.Diagnostics.Stopwatch.StartNew(); Action<string> print=k=>{report.WriteLine(k+" "+t.ElapsedMilliseconds+" ms");t.Restart();};
 Begin(Store.Parse(File.ReadAllText(fixture)),home);print("open");
 var box=inspect.Controls.OfType<TextBox>().First(b=>b.Multiline&&b.Text.StartsWith("Глава"));
 box.AppendText("1");print("first");for(int i=0;i<10;i++)box.AppendText("2");print("10x");Save();print("save");
 report.WriteLine(p.Events().Count(e=>e.name.IndexOf("утром",StringComparison.OrdinalIgnoreCase)>=0));print("search");
 var plot=new Plot(p);report.WriteLine(plot.index.Count);print("graph");
 report.WriteLine(System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64/1048576+" MiB");var reopened=Store.Parse(File.ReadAllText(home+"/project.vnproj"));
 if(Store.Pack(reopened)!=Store.Pack(p))throw new Exception("roundtrip");
 var original=Store.Pack(p);var found=Manuscript.Find(p,"утром","вечером",null,null,false,false);
 if(found.Count!=10000)throw new Exception("find");
 Change(()=>{foreach(var h in found)h.Apply();});if(p.Events().Count(e=>e.name.Contains("вечером"))!=10000)throw new Exception("batch");
 Step(true);if(Store.Pack(p)!=original)throw new Exception("undo");
 Step(false);if(p.Events().Count(e=>e.name.Contains("вечером"))!=10000)throw new Exception("redo");
 report.WriteLine("10000 edits undo redo passed");
        }
    }
}
