using System;
using System.IO;
using System.Text;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

public static class ImportTests
{
    public static void Must(bool pass,string label)
    {
        if(!pass)throw new Exception("Import: "+label);
    }
    public static void Run(Project old,string root)
    {
        var blank=Project.New();
        string before=Store.Pack(blank);
        var plan=new ScriptImport(blank,ScriptImport.Example);
        Must(plan.fresh&&plan.errors==0&&plan.scenes.Count==4&&plan.added==2&&plan.choices==1,"example");
        Must(before==Store.Pack(blank),"untouched");
        var p=Store.Parse(Store.Pack(plan.result));
        Must(!Check.Run(p,root).Any(i=>i.msg.StartsWith("Ошибка")),"check");
        var destination=Path.Combine(root,"import");
        Store.Save(p,destination,false);
        var game=Export.Write(p,destination);
        Must(File.ReadAllText(Path.Combine(game,"game","script.rpy")).Contains("Ключи взял?"),"export");
        for(int i=0;i<2;i++)
        {
            var r=new PreviewRun(p);
            r.Start();
            for(int n=0;n<30&&!r.frame.Finished;n++)r.Next(r.frame.options.Count==0?null:r.frame.options[i]);
            Must(r.frame.Finished && r.frame.error=="" && r.frame.scene.ending==(i==0?"Хорошая":"Нейтральная"),"choices");
        }
        var prior=Store.Pack(old);
        var actor=old.actors.First();
        var intro=old.Scenes().First();
        var bg=old.assets.First(asset=>asset.category=="Фоны");
        var more=new ScriptImport(old,"Сцена: Продолжение\n[Фон: "+bg.name+"]\n"+actor.name.ToUpperInvariant()+": Привет\n[Пауза: 0,5]\n→ "+intro.name);
        Must(more.errors==0 && more.added==0 && more.result.start==old.start && more.scenes[0].events[1].actor==actor.id && more.scenes[0].events.Last().target==intro.id,"append");
        Must(prior==Store.Pack(old),"unchanged");
        var a=new ScriptImport(blank,"Глава: Первая\nСцена: Дом\n**Лена:** Доброе утро!\nЛена — Уже пора.\nГлава: Вторая\nСцена: Улица\nАвтор: Время: 08:30");
        Must(a.errors==0 && a.speeches==2 && a.added==1 && a.scenes.First().events.Last().target==a.scenes.Last().id && a.scenes.Last().events[0].name=="Время: 08:30","plain and markdown");
        var mapped=new ScriptImport(old,"Серёжа: Раз\nСерёжа: Два\nПогода: ясно",true,
            new System.Collections.Generic.Dictionary<string,string>{{"Серёжа",actor.id},{"Погода","author"}});
        Must(mapped.added==0&&mapped.names["Серёжа"]==2&&mapped.scenes.First().events[1].actor==actor.id&&mapped.scenes.First().events[2].name=="Погода: ясно","mapping");
        var plain=new ScriptImport(blank,"Утро: тихий двор\nТишина",false);
        Must(plain.added==0 && plain.scenes.Single().events.Count==3 && plain.scenes.Single().events.First().name=="Утро: тихий двор","plain mode");
        foreach(string bad in new[]{"","## Пусто","## А\nТекст\n## а\nЕщё","-> Нет","[Конец]\nПривет","[Пауза: -5]","[Конец: любой]","- Ответ -> Нет","[Звук: нет]","Имя: "})
            Must(new ScriptImport(blank,bad).errors!=0,"rejected "+bad);
        string format;
        string file=Path.Combine(root,"пример.txt");
        foreach(var enc in new[]{Encoding.GetEncoding(1251),new UTF8Encoding(false),Encoding.UTF8,Encoding.Unicode})
        {
            File.WriteAllText(file,"Мама: Привет",enc);
            Must(ScriptImport.Read(file,out format)=="Мама: Привет","encoding "+enc.WebName);
        }
        string word=Path.Combine(root,"пример.docx");
        using(var f=File.Create(word))
        using(var zip=new ZipArchive(f,ZipArchiveMode.Create))
        using(var w=new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
            w.Write(@"<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body>
<w:p><w:pPr><w:pStyle w:val='Heading1'/></w:pPr><w:r><w:t>Зима</w:t></w:r></w:p>
<w:p><w:pPr><w:pStyle w:val='Heading2'/></w:pPr><w:r><w:t>Снег</w:t></w:r></w:p>
<w:p><w:r><w:t>Ле</w:t></w:r><w:r><w:t>на: Привет!</w:t><w:br/><w:t>Утро</w:t></w:r></w:p>
</w:body></w:document>");
        var manuscript=new ScriptImport(blank,ScriptImport.Read(word,out format));
        Must(manuscript.result.chapters[0].name=="Зима" && manuscript.scenes.Single().name=="Снег" && manuscript.result.actors.Single().name=="Лена" && manuscript.scenes[0].events[1].name=="Утро","word paragraphs");
    }
}

public partial class Studio
{
    public void ImportSmoke(string path)
    {
        string before=Store.Pack(p);
        using(var dialog=new ImportForm(p))
        {
            dialog.LoadText(ScriptImport.Example,"Пример  /  Утро");
            dialog.Show();
            Application.DoEvents();
            using(var b=new Bitmap(dialog.Width,dialog.Height))
            {
                dialog.DrawToBitmap(b,new Rectangle(Point.Empty,dialog.Size));
                b.Save(Path.Combine(path,"import.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            bool mapped=false;
            dialog.BeginInvoke((Action)(()=>{
                var window=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Text=="Сопоставить имена");
                if(window==null)return;
                try
                {
                    var grid=window.Controls.OfType<DataGridView>().Single();
                    var cell=(DataGridViewComboBoxCell)grid.Rows[0].Cells[2];
                    cell.Value=cell.Items[2];
                    mapped=true;
                    window.DialogResult=DialogResult.OK;
                }
                finally{window.Close();}
            }));
            dialog.Assign();
            ImportTests.Must(mapped && dialog.plan.added==1 && dialog.plan.scenes.First().events[1].actor==p.actors[0].id,"actor editor");
            dialog.Close();
            AcceptImport(dialog.plan);
        }
        ImportTests.Must(scene.name=="На кухне","selection");
        Step(true);
        ImportTests.Must(before==Store.Pack(p),"undo");
        Step(false);
        ImportTests.Must(p.Scenes().Any(x=>x.name=="На кухне"),"redo");
        Step(true);
    }
}
