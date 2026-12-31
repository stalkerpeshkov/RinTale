using System;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Diagnostics;

[assembly: System.Reflection.AssemblyVersion("1.3.0")]
[assembly: System.Reflection.AssemblyProduct("RinTale")]
[assembly: System.Reflection.AssemblyTitle("RinTale")]
[assembly: System.Reflection.AssemblyCompany("Peshik")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 Peshik")]
class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => MessageBox.Show(e.Exception.Message, "RinTale");
        try
        {
            if (args.Length == 3 && args[0] == "--preflight")
                return Preflight.Run(Path.GetFullPath(args[1]),Path.GetFullPath(args[2]));
            if(args.Length==2 && args[0]=="--visual-test"){
                using(var app=new Studio(Path.Combine(args[1],"prefs.txt"))){
                    app.Show();app.CheckVisual(args[1]);app.Close();
                }
                return 0;
            }
            if(args.Length==2 && args[0]=="--stage-test"){
                string path=Path.GetFullPath(args[1]);
                using(var app=new Studio(Path.Combine(path,"prefs.txt"))){
                    app.Show();
                    app.Begin(Store.Parse(File.ReadAllText(Path.Combine(path,"stage.vnproj"))),path);
                    app.CheckStage(path);
                    app.Close();
                }
                return 0;
            }
            if (args.Length == 2 && args[0] == "--test")
            {
                Test(Path.GetFullPath(args[1]));
                return 0;
            }

            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VNStudio");
            Application.Run(new Studio(Path.Combine(dir, "settings.txt")));
            return 0;
        }
        catch (Exception ex)
        {
            if (args.Length == 2)
                File.WriteAllText(args[1] + ".error", ex.ToString());
            else
                MessageBox.Show(ex.ToString());
            return 1;
        }
    }

    static void Assert(bool cond, string name)
    {
        if (!cond)
            throw new Exception(name);
    }

    static void Test(string root)
    {
        if (Directory.Exists(root))
            throw new Exception("Use an empty path");
        var p = Demo.Make(root);
        var data = Store.Pack(p);
        var draft = Store.Parse(data);
        draft.Scenes().First().note="Правка";
        draft.Scenes().First().favorite=true;
        draft.Events().First().bookmarked=true;
        draft=Store.Parse(Store.Pack(draft));
        Assert(draft.Scenes().First().favorite && draft.Scenes().First().note=="Правка" && draft.Events().First().bookmarked,"notes and bookmarks");
        Preflight.StageDemo(draft);
        draft=Store.Parse(Store.Pack(draft));
        var staged=Export.Script(draft);
        Assert(staged.Contains("linear 0.95 xpos 0.31") && staged.Contains("xzoom -1.0") && staged.Contains("camera:") && staged.Contains("rt_drop(") && staged.Contains("TintMatrix") && !staged.Contains("Камера и погода."),"staging export");
        Assert(staged.Split('\n').All(line=>(line.Length-line.TrimStart(' ').Length)%4==0),"staging indentation");
        File.WriteAllText(Path.Combine(root,"stage.vnproj"),Store.Pack(draft));
        Export.Write(draft,root,Path.Combine(root,"stage-export"));
        ManuscriptChecks.Run(p,root);
        ReleaseTests.Run(p,root);
        LayoutTests.Run(p);
        ImportTests.Run(p, root);
        PreviewTests.Run(p, root);
        StoryTests.Run(p, root);
        PlotTests.Run(p, root);
        AnchorTests.Run(p, root);
        string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "src", "legacy.vnproj");
        var old = Store.Parse(File.ReadAllText(legacy));
        Assert(old.schema == 7 && old.screens.Count == 15 && old.Scenes().Count() == 8 && old.Events().Count(t => t.kind == "Реплика") == 37 && old.name == "Частота тишины", "migration from preview");
        Assert(old.screens.Find(x => x.key == "awards").layers.Count(x => x.type == "Награда") == 3, "awards");
        var custom = new LayoutScreen
        {
            name = "Секреты"
        };
        custom.key = "ui_" + custom.id;
        Design.Template(old, custom, 0);
        old.screens.Add(custom);
        old.screens.First().layers.Add(new Layer { type = "Кнопка", name = "Открыть секреты", action = custom.key });
        old = Store.Parse(Store.Pack(old));
        Assert(Export.Script(old).Contains("ShowMenu(\"" + custom.key + "\")"), "custom route");
        old.screens.First().layers.Last().action = "broken";
        Assert(Check.Run(old, root).Any(i => i.msg.Contains("переход")), "missing screen");
        Assert(Store.Pack(Store.Parse(data)) == data, "stable snapshots");
        Assert(Check.Run(p, root).Single().msg.StartsWith("Информация"), "validator");
        Assert(Store.Pack(Store.Parse(File.ReadAllText(Path.Combine(root, "project.vnproj")))) == data, "round trip");
        var h = new History();
        h.Add(data);
        p.name = "Пример";
        p = h.Step(p, true);
        Assert(p.name == "Частота тишины", "undo");
        p = h.Step(p, false);
        Assert(p.name == "Пример", "redo");
        p.schema = 0;
        p.start = "";
        p = Store.Parse(Store.Pack(p));
        Assert(p.schema == 7 && p.start != "", "migration");
        p.schema = 8;
        bool rejected = false;
        try
        {
            Store.Parse(Store.Pack(p));
        }
        catch
        {
            rejected = true;
        }

        Assert(rejected, "schema");
        p = Store.Parse(data);
        Store.Save(p, root, true);
        Store.Save(p, root, false);
        Assert(Directory.GetFiles(Path.Combine(root, "backups")).Length == 1, "backup");
        Assert(Export.Q("Я\n\"[{\\") == "\"Я\\n\\\"[[{{\\\\\"", "escaping");
        var e = p.Events().First(x => x.kind == "Выбор");
        e.options[0].target = "";
        Assert(Check.Run(p, root).Any(i => i.msg.Contains("цель")), "broken link");
        p = Store.Parse(data);
        Assert(Check.Run(p, Path.Combine(root, "missing")).Any(i => i.msg.Contains("отсутствует")), "missing asset");
        var dir = Export.Write(p, root);
        Assert(Export.Script(p) == File.ReadAllText(Path.Combine(dir, "game", "script.rpy")), "export");
        Assert(Export.Script(p).Split('\n').All(line => (line.Length - line.TrimStart(' ').Length) % 4 == 0), "screen indentation");
        // ATL does not support Python-style if/elif blocks. Select the transform at export.
        var animations = Store.Copy(p);
        var effects = new[]
        {
            "vn_entry",
            "vn_fade",
            "vn_from_bottom",
            "vn_from_left"
        };
        for (int i = 0; i < effects.Length; i++)
        {
            var layer = animations.screens[0].layers[i];
            layer.animation = Design.Anim[i];
            layer.opacity = 61 + i;
        }

        string script = Export.Script(animations);
        var atl = script.Substring(script.IndexOf("transform vn_entry("), script.IndexOf("screen vn_picture") - script.IndexOf("transform vn_entry("));
        Assert(!System.Text.RegularExpressions.Regex.IsMatch(atl, @"(?m)^\s*(if|elif|else)\b"), "ATL conditional");
        for (int i = 0; i < effects.Length; i++)
        {
            Assert(atl.Contains("transform " + effects[i] + "(alpha_value):"), "ATL definition " + effects[i]);
            Assert(script.Contains("at " + effects[i] + "(0." + (61 + i) + ")"), "ATL call " + effects[i]);
        }

        File.WriteAllText(Path.Combine(root, "animations.rpy"), script);
        foreach (var t in Enumerable.Range(0, Design.Themes.Length))
        {
            var sample = Store.Copy(p);
            foreach (var screen in sample.screens)
                Design.Template(sample, screen, t);
            Design.Validate(sample);
            if (t != 6)
                Assert(!Check.Run(sample, root).Any(x => x.msg.StartsWith("Ошибка")), "theme " + t);
        }

        var ends = new System.Collections.Generic.HashSet<string>();
        Walk(p, p.start, ends, 0);
        Assert(ends.Count == 3, "endings");
        using (var app = new Studio(Path.Combine(root, "prefs.txt")))
        {
            app.Show();
            Application.DoEvents();
            app.BrandCheck(root);
            app.Begin(p, root);
            app.LargeProjectCheck(root);
            app.Begin(p, root);
            app.CheckReports(root);
            app.ImportSmoke(root);
            app.Begin(p, root);
            app.PreviewSmoke(Path.Combine(root, "preview.png"));
            app.Smoke(root);
            app.SmokeDesign(root);
            app.SmokeStory(root);
            app.OpenPlot(root);
            app.Close();
        }

        File.WriteAllText(Path.Combine(root, "PASS.txt"), dir);
    }

    static void Walk(Project p, string id, System.Collections.Generic.HashSet<string> ends, int depth)
    {
        Assert(depth < 10, "cycle");
        var e = p.Scenes().First(x => x.id == id).events.Last();
        if (e.kind == "Конец")
            ends.Add(id);
        else if (e.kind == "Переход")
            Walk(p, e.target, ends, depth + 1);
        else
            foreach (var c in e.options)
                Walk(p, c.target, ends, depth + 1);
    }
}

public partial class Studio
{
    public void Smoke(string path)
    {
        WindowState = FormWindowState.Normal;
        Size = new System.Drawing.Size(1600, 960);
        foreach (var pageName in new[]
        {
            "Ресурсы",
            "Персонажи",
            "Сцены"
        }

        )
        {
            Page(pageName);
            Application.DoEvents();
            if (list.Items.Count == 0)
                throw new Exception("Нет данных");
            if (pageName == "Сцены")
            {
                list.SelectedIndex = 5;
                Application.DoEvents();
                using (var b = new System.Drawing.Bitmap(Width, Height))
                {
                    DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, Width, Height));
                    b.Save(Path.Combine(path, "editor.png"));
                }
            }
        }

        foreach (var t in Ev.Types)
        {
            AddEv(t);
            Step(true);
        }

        var original = Store.Pack(p);
        Page("Персонажи");
        Duplicate();
        Step(true);
        Page("Сцены");
        CopyTree();
        Step(true);
        var temp = Store.Copy(p);
        Begin(Project.New(), path);
        foreach (var t in Ev.Types)
            AddEv(t);
        list.SelectedIndex = 0;
        var text = inspect.Controls.OfType<TextBox>().First(x => x.Multiline);
        text.Text = "Привет";
        text.AppendText("!");
        Step(true);
        Step(false);
        if (scene.events[0].name != "Привет!")
            throw new Exception("Typing");
        Begin(temp, path);
        if (Store.Pack(p) != original)
            throw new Exception("Snapshot");
        if (Store.Pack(p) != saved)
            throw new Exception("Undo mismatch");
    }
}
