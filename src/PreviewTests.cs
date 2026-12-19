using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

public static class PreviewTests
{
    static void Expect(bool pass, string message)
    {
        if (!pass) throw new Exception("Preview: " + message);
    }

    public static void Run(Project p, string root)
    {
        var snapshot = Store.Pack(p);
        var ends = new HashSet<string>();
        for (int mask = 0; mask < 8; mask++)
        {
            var r = new PreviewRun(p);
            r.Start();
            int choice = 0;
            for (int n = 0; n < 100 && !r.frame.Finished; n++)
            {
                var f = r.frame;
                if (f.options.Count == 0) { r.Next(); continue; }
                Expect(f.options.Count == (choice == 2 ? 1+(mask&1) : 2), "conditions");
                var option = f.options[Math.Min((mask>>choice)&1,f.options.Count-1)];
                var old = f.Copy();
                r.Next(option);
                r.Back();
                Expect(r.frame.current == old.current && old.values.All(k => r.frame.values[k.Key] == k.Value) &&
                    r.frame.options.Contains(option) && r.frame.cast.SequenceEqual(old.cast), "rollback");
                r.Next(option);
                choice++;
            }
            Expect(r.frame.error == "" && r.frame.Finished, "route " + mask);
            ends.Add(r.frame.scene.ending);
        }
        Expect(ends.Count == 3 && snapshot == Store.Pack(p), "endings and immutability");
        var temp = Project.New();
        var a = temp.Scenes().First();
        var b = new Scene { name = "Другая сцена" };
        temp.chapters.First().scenes.Add(b);
        a.events.Add(new Ev { kind="Фон", asset="bg" });
        a.events.Add(new Ev { kind="Показать", actor="a", sprite="sleep" });
        a.events.Add(new Ev { kind="Музыка", asset="song" });
        a.events.Add(new Ev { kind="Автор", name="До" });
        a.events.Add(new Ev { kind="Изменить", actor="a", sprite="awake" });
        a.events.Add(new Ev { kind="Реплика", name="После" });
        a.events.Add(new Ev { kind="Переход", target=b.id });
        b.events.Add(new Ev { kind="Пауза" });
        b.events.Add(new Ev { kind="Фон", asset="next" });
        b.events.Add(new Ev { kind="Конец" });
        var reader = new PreviewRun(temp);
        reader.Start(a,a.events[5]);
        Expect(reader.Transcript()=="После","local transcript");
        Expect(reader.frame.current == a.events[5] && reader.frame.cast.Single().sprite=="awake" && reader.frame.music.asset=="song", "seek");
        reader.Next();
        Expect(reader.frame.scene==b && reader.frame.background=="bg" && reader.frame.cast.Count==1, "carry");
        reader.Next();
        Expect(reader.frame.Finished && reader.frame.cast.Count==0, "reset");
        a.events.Clear();
        a.events.Add(new Ev { kind="Переход", target=a.id });
        reader.Start();
        Expect(reader.frame.error!="","loop");
        var folder = Path.Combine(root,"Внешний экспорт");
        var lines = new Dictionary<int,string>();
        var dir = Export.Write(p,root,folder,lines);
        var script = File.ReadAllLines(Path.Combine(dir,"game","script.rpy"));
        var map = File.ReadAllLines(Path.Combine(dir,"script-map.txt")).Skip(1).ToList();
        Expect(map.Count == p.Events().Count(), "map size");
        foreach (var row in map)
        {
            var cols = row.Split('|');
            var line = script[int.Parse(cols[0].Split('–')[0])-1].Trim();
            var ev = p.Scenes().First(s => s.name == cols[1].Trim()).events[int.Parse(cols[2])-1];
            foreach(var at in cols[0].Split('–')) Expect(lines[int.Parse(at)] == ev.id,"event lookup");
            Expect(line.Length>0 && cols[3].Trim()==ev.kind,"line mapping");
            if (ev.kind=="Конец") Expect(line=="return","return line");
            if (ev.kind=="Фон") Expect(line=="scene bg "+ev.asset,"scene line");
        }
    }
}

public partial class Studio
{
    public void PreviewSmoke(string destination, int lines = 0)
    {
        using(var view = new Reader(this,null,null,true))
        {
            view.Show();
            Application.DoEvents();
            for (int i=0; i<lines; i++) view.Advance(null);
            Application.DoEvents();
            using(var image = new Bitmap(view.Width,view.Height))
            {
                view.DrawToBitmap(image,new Rectangle(Point.Empty,view.Size));
                image.Save(destination);
            }
            bool captured = false;
            for (int i=0;i<100 && !view.run.frame.Finished;i++)
            {
                if (view.run.frame.options.Count>0 && !captured)
                {
                    Application.DoEvents();
                    using (var image = new Bitmap(view.Width,view.Height))
                    {
                        view.DrawToBitmap(image,new Rectangle(Point.Empty,view.Size));
                        image.Save(Path.Combine(Path.GetDirectoryName(destination),"choice.png"));
                    }
                    captured = true;
                }
                view.Advance(view.run.frame.options.FirstOrDefault());
            }
            if (!view.run.frame.Finished || view.run.frame.error!="") throw new Exception("Preview UI: " + view.run.frame.error);
            view.Close();
        }
    }
}
