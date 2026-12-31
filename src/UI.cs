using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

public class Canvas : Panel
{
    internal void TestMove(int x,int y,MouseButtons button){
        OnMouseDown(new MouseEventArgs(button,1,x,y,0));
        OnMouseMove(new MouseEventArgs(button,0,x+40,y-14,0));
        OnMouseUp(new MouseEventArgs(button,1,x+40,y-14,0));
    }
    public void EnableKeyboard() { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
    public Canvas()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}

public partial class Studio : RinWindow
{
    static Color C(string x)
    {
        return ColorTranslator.FromHtml("#" + x);
    }

    static Color bg = C("10121A"), surface = C("181B26"), field = C("242837"), accent = C("714BDA"), ink = C("EFF0FB"), muted = C("ACB4CE");
    Project p;
    string root, saved = "", sdk = @"C:\renpy-8.6.2-sdk", lastExport = "";
    internal string prefs;
    History history = new History();
    Dictionary<int,string> exportedEvents = new Dictionary<int,string>();
    List<string> recent = new List<string>();
    Scene scene;
    Chapter chapter;
    Ev ev;
    Actor actor;
    Asset asset;
    string page = "Сцены", filter = "", category = "Все";
    bool busy;
    string editKey = "";
    Panel body = new Panel();
    TreeView tree;
    ListBox list;
    FlowLayoutPanel inspect, tools;
    Canvas canvas;
    Label status, title, heading;
    Timer timer = new Timer
    {
        Interval = 30000
    };
    float scale = 1;
    static void Safe(Action f)
    {
        try
        {
            f();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "RinTale", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static bool Yes(string s)
    {
        return MessageBox.Show(s, "RinTale", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    static string Ask(string label, string value)
    {
        using(var d=new RinWindow{Text="RinTale",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(510,174),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
            BackColor=surface,ForeColor=ink,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Dpi})
        {
            var prompt=new Label{Text=label,UseMnemonic=false,Location=new Point(18,14),Size=new Size(474,50)};
            var input=ReportText(474);
            input.Location=new Point(18,68);input.Text=value;input.SelectAll();
            var ok=Btn("    ОК    ",()=>d.DialogResult=DialogResult.OK,true);
            var cancel=Btn("Отмена",()=>d.DialogResult=DialogResult.Cancel);
            var actions=Bar();actions.Dock=DockStyle.Bottom;actions.FlowDirection=FlowDirection.RightToLeft;
            actions.Controls.Add(cancel);actions.Controls.Add(ok);
            d.Controls.AddRange(new Control[]{prompt,input,actions});
            d.ActiveControl=input;d.AcceptButton=ok;d.CancelButton=cancel;
            return d.ShowDialog(Form.ActiveForm)==DialogResult.OK?input.Text.Trim():"";
        }
    }

    static void Clear(Control x)
    {
        while (x.Controls.Count > 0)
            x.Controls[0].Dispose();
    }

    static Button Btn(string text, Action click, bool primary = false)
    {
        var b = new StudioButton
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? accent : field,
            ForeColor = ink,
            Cursor = Cursors.Hand,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(7, 4, 7, 4),
            Margin = new Padding(3),
            UseMnemonic = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = C("604B9C");
        b.Click += (s, e) => Safe(click);
        return b;
    }

    static Label Lab(string text, bool strong = false)
    {
        return new Label
        {
            Text = text,
            ForeColor = strong ? ink : muted,
            AutoSize = true,
            Margin = new Padding(7, 9, 4, 5),
            Font = new Font("Segoe UI", strong ? 10 : 9, strong ? FontStyle.Bold : FontStyle.Regular),
            UseMnemonic = false
        };
    }

    static FlowLayoutPanel Bar()
    {
        return new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = surface,
            Padding = new Padding(4)
        };
    }

    static ListBox Box()
    {
        var box=new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = surface,
            ForeColor = ink,
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            HorizontalScrollbar = true,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 35
        };
        DarkScroll(box);
        return box;
    }

    static void PaintList(ListBox box)
    {
        box.DrawItem += (s, e) =>
        {
            if (e.Index < 0 || e.Index >= box.Items.Count)
                return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var br = new SolidBrush(sel ? selectedRow : e.Index % 2 == 0 ? surface : C("1B1E2A")))
                e.Graphics.FillRectangle(br, e.Bounds);
            TextRenderer.DrawText(e.Graphics, box.Items[e.Index].ToString(), box.Font, new Point(e.Bounds.X + 9, e.Bounds.Y + 7), sel ? Color.White : ink, TextFormatFlags.NoPrefix);
        };
    }

    public Studio(string settings)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        prefs = settings;
        LoadWorkspace();
        if (File.Exists(prefs))
        {
            var lines = File.ReadAllLines(prefs);
            if (lines.Length > 0)
                sdk = lines[0];
            recent = lines.Skip(1).Where(Directory.Exists).ToList();
        }

        Text = "RinTale   /   1.3.0";
        BackColor = bg;
        ForeColor = ink;
        Font = new Font("Segoe UI", 10*scale);
        MinimumSize = new Size(1080, 690);
        Size = new Size(1440, 900);
        OpenWindowed(null);
        body.Dock = DockStyle.Fill;
        Controls.Add(body);
        FormClosing += (s, e) =>
        {
            e.Cancel = !LeaveProject();
            if (!e.Cancel)
                Stop();
        };
        timer.Tick += (s, e) => Safe(() =>
        {
            if (p != null && saved != Store.Pack(p))
            {
                Store.Save(p, root, true);
                status.Text = "Черновик сохранён   " + DateTime.Now.ToShortTimeString();
            }
        });
        timer.Start();
        Home();
    }

    void Pref()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(prefs));
        Store.Atomic(prefs, string.Join("\r\n", new[] { sdk }.Concat(recent.Take(8))), null);
    }

    void Home()
    {
        p = null;
        Clear(body);
        Text=Brand.Title;
        Welcome();
    }

    static string Folder(string prompt)
    {
        using (var d = new FolderBrowserDialog
        {
            Description = prompt
        }

        )
            return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
    }

    void Settings()
    {
        var path = Folder("Выбери папку SDK. Сейчас " + sdk + "   " + SDK.Version(sdk));
        if (path == null)
            return;
        if (SDK.Version(path) == "SDK не найден")
            throw new Exception("Не найден SDK для Windows x64.");
        sdk = path;
        Pref();
        MessageBox.Show(SDK.Version(sdk));
        if (p == null)
            Home();
    }

    bool LeaveProject()
    {
        if (p == null || saved == Store.Pack(p))
            return true;
        var answer = MessageBox.Show("Сохранить изменения?", "RinTale", MessageBoxButtons.YesNoCancel);
        if (answer == DialogResult.Cancel)
            return false;
        try
        {
            if (answer == DialogResult.Yes)
                Save();
            else
                File.Delete(Path.Combine(root, "recovery.json"));
            return true;
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message);
            return false;
        }
    }

    void New()
    {
        if (!LeaveProject())
            return;
        var n = Project.New();
        if (!Metadata(n))
            return;
        var dir = Folder("Где создать папку проекта?");
        if (dir == null)
            return;
        var path = Path.Combine(dir, string.Concat(n.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim(' ', '.'));
        if (Directory.Exists(path))
            throw new Exception("Такая папка уже существует. Выберите другое название.");
        Store.Save(n, path, false);
        Begin(n, path);
    }

    bool Metadata(Project n)
    {
        using (var d = new RinWindow
        {
            Text = "Свойства проекта",
            StartPosition = FormStartPosition.CenterParent,
            AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(460, 450),
            BackColor = surface,
            ForeColor = ink,
            Font = Font,
            FormBorderStyle = FormBorderStyle.FixedDialog
        }

        )
        {
            var f = Bar();
            f.FlowDirection = FlowDirection.TopDown;
            d.Controls.Add(f);
            Func<string, string, TextBox> input = (label, v) =>
            {
                f.Controls.Add(Lab(label));
                var t = new TextBox
                {
                    Text = v,
                    Width = 400,
                    BackColor = field,
                    ForeColor = ink
                };
                f.Controls.Add(t);
                return t;
            };
            var name = input("Название новеллы", n.name);
            var author = input("Автор", n.author);
            var ver = input("Версия", n.version);
            f.Controls.Add(Lab("Разрешение  ·  можно ввести своё"));
            var res = new StudioPicker
            {
                Width = 400,
                Text = n.width + "x" + n.height
            };
            res.Items.AddRange(new[] { "1280x720", "1920x1080", "2560x1440", "3840x2160" });
            f.Controls.Add(res);
            f.Controls.Add(Btn("Продолжить", () => d.DialogResult = DialogResult.OK, true));
            if (d.ShowDialog(this) != DialogResult.OK)
                return false;
            var wh = res.Text.ToLower().Split('x', 'х', '×');
            int w, h;
            if (name.Text.Trim() == "" || wh.Length != 2 || !int.TryParse(wh[0], out w) || !int.TryParse(wh[1], out h) || w < 320 || w > 8192 || h < 180 || h > 8192)
                throw new Exception("Проверьте название и разрешение.");
            n.width = w;
            n.height = h;
            n.name = name.Text.Trim();
            n.author = author.Text;
            n.version = ver.Text;
            return true;
        }
    }

    void DemoOpen()
    {
        if (!LeaveProject())
            return;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RinTale", "Частота тишины " + Guid.NewGuid().ToString("N").Substring(0, 6));
        Begin(Demo.Make(path), path);
    }

    void Open()
    {
        using (var d = new OpenFileDialog
        {
            Filter = "Проект RinTale|project.vnproj"
        }

        )
            if (d.ShowDialog() == DialogResult.OK)
                LoadRoot(Path.GetDirectoryName(d.FileName));
    }

    void LoadRoot(string path)
    {
        if (!LeaveProject())
            return;
        var file = Path.Combine(path, "project.vnproj");
        var draft = Path.Combine(path, "recovery.json");
        bool recover = File.Exists(draft) && File.GetLastWriteTimeUtc(draft) > File.GetLastWriteTimeUtc(file) && Yes("Восстановить более свежий черновик?");
        Project n;
        try
        {
            n = Store.Parse(File.ReadAllText(recover ? draft : file));
        }
        catch
        {
            using (var d = new OpenFileDialog
            {
                InitialDirectory = Path.Combine(path, "backups"),
                Title = "Ошибка чтения. Выберите резервную копию",
                Filter = "Копия|*.json"
            }

            )
            {
                if (d.ShowDialog() != DialogResult.OK)
                    return;
                n = Store.Parse(File.ReadAllText(d.FileName));
                recover = true;
            }
        }

        Begin(n, path);
        if (recover)
        {
            saved = "";
            UpdateStatus();
        }
    }

    public void Begin(Project n, string path)
    {
        Stop();
        root = path;
        p = n;
        history = new History();
        saved = Store.Pack(p);
        recent.Remove(root);
        recent.Insert(0, root);
        Safe(Pref);
        scene = p.Scenes().FirstOrDefault(x => x.id == p.start) ?? p.Scenes().FirstOrDefault();
        chapter = null;
        actor = null;
        ev = null;
        asset = null;
        category = "Все";
        filter = "";
        lastExport = "";
        exportedEvents.Clear();
        Page("Сцены");
    }

    void Save()
    {
        saved = Store.Save(p, root, false);
        UpdateStatus(false,saved);
    }

    string editingSnapshot;
    void UpdateStatus(bool typing=false,string snapshot=null)
    {
        Text = "RinTale    /    " + p.name;
        int words = p.Events().Where(x => x.kind == "Реплика" || x.kind == "Автор").Sum(x => x.name.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length);
        editingSnapshot=typing?null:(snapshot??Store.Pack(p));
        status.ForeColor=editingSnapshot==saved?mint:C("F1BE73");
        status.Text = (editingSnapshot == saved ? "✓  Сохранено" : "●  Изменено") + "      /      " + words + " слов      /      " + (scene == null ? 0 : scene.events.Count(x => x.kind == "Реплика")) + " реплик в сцене      /      " + SDK.Version(sdk);
        canvas.Invalidate();
    }

    void Change(Action f)
    {
        var old = Store.Pack(p);
        f();
        if (old != Store.Pack(p))
            history.Add(old);
        RefreshAll();
    }

    void Step(bool back)
    {
        p = history.Step(p, back);
        RefreshAll();
    }

    void Page(string next)
    {
        page = next;
        busy = true;
        body.SuspendLayout();
        Clear(body);
        var menu = new MenuStrip
        {
            BackColor = field,
            ForeColor = ink,
            Font = Font,
            Renderer = new DarkMenu()
        };
        Func<string, ToolStripMenuItem> group = t =>
        {
            var m = new ToolStripMenuItem(t){ForeColor=ink};
            menu.Items.Add(m);
            return m;
        };
        Action<ToolStripMenuItem, string, Action> add = (m, t, a) => m.DropDownItems.Add(t, null, (s, e) => Safe(a));
        var project = group("Проект");
        add(project, "Создать    Ctrl+N", New);
        add(project, "Открыть    Ctrl+O", Open);
        add(project, "Сохранить    Ctrl+S", Save);
        add(project, "Импорт сценария…    Ctrl+I", ImportStory);
        add(project, "Свойства", () =>
        {
            var n = Store.Copy(p);
            if (Metadata(n))
                Change(() => p = n);
        });
        add(project, "Стартовый экран", () =>
        {
            if (LeaveProject())
            {
                Stop();
                Home();
            }
        });
        var edit = group("Правка");
        add(edit, "Отменить", () => Step(true));
        add(edit, "Повторить", () => Step(false));
        add(edit, "Поиск и замена…    Ctrl+H", BatchText);
        add(edit, "Поиск по тексту", Search);
        add(edit, "Дублировать", Duplicate);
        var view = group("Вид");
        add(view,"Сцены и закладки…",NavigateNotes);
        add(view,"Настроить клавиши…",ConfigureKeys);
        foreach (float z in new[]
        {
            0.9f,
            1f,
            1.15f,
            1.3f
        }

        )
            add(view, (int)(100 * z) + " %", () =>
            {
                scale = z;
                SaveWorkspace();
                Font = new Font("Segoe UI", 10 * z);
                Page(page);
            });
        var util = group("Инструменты");
        add(util, "Предпросмотр с начала    " + KeyName(bindings[1]) + "", () => ReadStory(false));
        add(util, "С выбранного события    " + KeyName(bindings[2]) + "", () => ReadStory(true));
        add(util, "Экспортировать в другую папку…", () => Run(3));
        add(util, "Статистика и ресурсы…", AssetsReport);
        add(util, "Проверить проект", Diagnostics);
        add(util, "Проверка и сборка Windows…    " + KeyName(bindings[3]) + "", BuildCenter);
        add(util, "Настройки SDK", Settings);
        add(util, "Проверить сценарий в Ren’Py", () => Run(1));
        add(util, "К строке script.rpy последнего экспорта    Ctrl+G", FindExportedEvent);
        add(util, "Открыть папку экспорта", () => Process.Start("explorer.exe", "\"" + (lastExport == "" ? Directory.CreateDirectory(Path.Combine(root, "export")).FullName : lastExport) + "\""));
        var help = group("Справка");
        add(help, "Руководство пользователя", Guide);
        add(help, "Горячие клавиши", () => MessageBox.Show("Ctrl+S — сохранить   •   Ctrl+F — поиск\nCtrl+H — замена   •   Ctrl+I — импорт\nCtrl+D — копия   •   " + KeyName(bindings[0]) + " — запустить\n" + KeyName(bindings[1]) + " — читать с начала   •   " + KeyName(bindings[2]) + " — с события\n" + KeyName(bindings[3]) + " — проверка и сборка",Brand.Title));
        add(help, "О программе", About);
        var tabs = Bar();
        var logo=Brand.Logo(113,30);
        logo.Margin=new Padding(10,6,20,4);
        tabs.Controls.Add(logo);
        foreach (string t in new[]
        {
            "Сцены",
            "Дерево сюжета",
            "Персонажи",
            "Ресурсы",
            "Интерфейс",
            "Сборка игры"
        }

        )
        {
            var b = Btn(t, () =>
            {
                if (t == "Дерево сюжета") OpenPlot();
                else if (t == "Интерфейс") EditDesign();
                else if (t == "Сборка игры") BuildCenter();
                else Page(t);
            }, page == t);
            StyleTabs(b,page==t,t);
            tabs.Controls.Add(b);
        }

        var actions = Bar();
        actions.Controls.Add(Btn("Сохранить", Save));
        actions.Controls.Add(Btn("↶", () => Step(true)));
        actions.Controls.Add(Btn("↷", () => Step(false)));
        actions.Controls.Add(Btn("Импорт", ImportStory));
        actions.Controls.Add(Btn("Поиск", Search));
        actions.Controls.Add(Btn("Переменные", Variables));
        actions.Controls.Add(Btn("Проверка веток", () => Simulate()));
        actions.Controls.Add(Btn("Диагностика", Diagnostics));
        actions.Controls.Add(Btn("▶  Предпросмотр   " + KeyName(bindings[1]) + "", () => ReadStory(false), true));
        actions.Controls.Add(Btn("С события   " + KeyName(bindings[2]) + "", () => ReadStory(true)));
        actions.Controls.Add(Btn("Экспорт в Ren’Py", () => Run(0)));
        actions.Controls.Add(Btn("Ren’Py   " + KeyName(bindings[0]) + "", () => Run(2), true));
        status = Lab("");
        actions.BackColor=bg;
        foreach(StudioButton command in actions.Controls){
            command.Quiet=command.BackColor!=accent;
            command.Padding=new Padding(5,3,5,3);
            command.Margin=new Padding(2);
        }
        ((StudioButton)actions.Controls[0]).Symbol="\uE74E";
        ((StudioButton)actions.Controls[4]).Symbol="\uE721";
        status.Dock=DockStyle.Bottom;status.AutoSize=false;
        status.BackColor=bg;status.Height=30;status.Padding=new Padding(14,0,0,0);
        status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;
        body.Controls.Add(status);
        var right = Split(false, body.Width - 320, 510, 275);
        var left = Split(false, 275, 220, 320);
        right.FixedPanel = FixedPanel.Panel2;
        left.FixedPanel = FixedPanel.Panel1;
        right.Panel1.Controls.Add(left);
        var mid = Split(true, Math.Max(170, (int)((body.Height - 130) * 0.59)), 120, 150);
        left.Panel2.Controls.Add(mid);
        tree = new TreeView
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = surface,
            ForeColor = ink,
            ShowLines = false,
            HideSelection = false,
            ItemHeight = (int)(32 * scale),
            ShowRootLines = false
        };
        StyleTree();
        tree.AfterSelect += (s, e) =>
        {
            if (busy)
                return;
            var item = e.Node.Tag;
            scene = item as Scene;
            chapter = item as Chapter ?? p.chapters.Find(x => x.scenes.Contains(scene));
            ev = null;
            RefreshAll();
        };
        left.Panel1.Controls.Add(tree);
        var top = Bar();
        top.Controls.Add(Lab("Структура проекта", true));
        var marks=Btn("★",NavigateNotes);
        marks.AccessibleName="Сцены и закладки";marks.ForeColor=C("F1BE73");
        top.Controls.Add(marks);
        left.Panel1.Controls.Add(top);
        var bottom = Bar();
        bottom.Dock = DockStyle.Bottom;
        bottom.AutoSize = false;
        bottom.Height = (int)(158 * scale);
        bottom.AutoScroll = true;
        DarkScroll(bottom);
        bottom.Controls.Add(Btn("+ Глава", () => AddGroup(false)));
        bottom.Controls.Add(Btn("+ Сцена", AddScene, true));
        bottom.Controls.Add(Btn("+ Финалы", () => AddGroup(true)));
        bottom.Controls.Add(Btn("↑", () => MoveTree(-1)));
        bottom.Controls.Add(Btn("↓", () => MoveTree(1)));
        bottom.Controls.Add(Btn("Копия", CopyTree));
        bottom.Controls.Add(Btn("Удалить", RemoveTree));
        left.Panel1.Controls.Add(bottom);
        canvas = new Canvas
        {
            Dock = DockStyle.Fill,
            BackColor = bg
        };
        if(page=="Сцены"){EnableDrop();EnableBlocking();}
        canvas.Paint += (s, e) => Draw(e.Graphics);
        mid.Panel1.Controls.Add(canvas);
        title = Lab("", true);
        title.AutoSize = false;
        Section(title);
        title.Dock = DockStyle.Top;
        mid.Panel1.Controls.Add(title);
        list = Box();
        list.ItemHeight = Math.Max(Font.Height+12,(int)((page == "Ресурсы" ? 52 : 38) * scale));
        if (page == "Ресурсы")
            list.DrawItem += Thumb;
        else if(page=="Сцены")list.DrawItem+=DrawEvent;
        else PaintList(list);
        list.SelectedIndexChanged += (s, e) =>
        {
            if (!busy)
                SelectRow();
        };
        mid.Panel2.Controls.Add(list);
        tools = Bar();
        mid.Panel2.Controls.Add(tools);
        inspect = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = surface,
            Padding = new Padding(9)
        };
        right.Panel2.Controls.Add(inspect);
        inspect.Paint+=PaintInputs;
        inspect.Scroll+=delegate{inspect.Invalidate();};
        heading = Lab("", true);
        heading.AutoSize = false;
        Section(heading);
        heading.Dock = DockStyle.Top;
        right.Panel2.Controls.Add(heading);
        inspect.SizeChanged += (s, e) =>
        {
            foreach (Control ctrl in inspect.Controls)
                if(ctrl is StudioButton)ctrl.Width=Math.Max(190,inspect.ClientSize.Width-35);
                else if (ctrl is TextBox || ctrl is ComboBox)
                    ctrl.Width = Math.Max(190, inspect.ClientSize.Width - (ctrl is TextBox?50:40));
        };
        body.Controls.Add(right);
        right.BringToFront();
        AdaptTabs(tabs);
        FitCommands(actions);
        DarkScroll(tree);DarkScroll(inspect);
        body.Controls.Add(actions);
        body.Controls.Add(tabs);
        body.Controls.Add(menu);
        MainMenuStrip = menu;
        body.ResumeLayout(true);
        if(page=="Сцены"){list.SizeChanged+=AdaptList;AdaptList(list,EventArgs.Empty);}
        Configure();
        RefreshAll();
        if (mid.Height > 355)
            mid.SplitterDistance = Math.Min(mid.Height - 160, (int)(mid.Height * 0.57));
    }

    SplitContainer Split(bool horizontal, int distance, int min, int max)
    {
        var sp = new SplitContainer
        {
            Size = new Size(Math.Max(1100, body.Width), Math.Max(700, body.Height)),
            Dock = DockStyle.Fill,
            Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical,
            SplitterWidth = 5,
            BackColor = bg
        };
        sp.SplitterDistance = Math.Min((horizontal ? sp.Height : sp.Width) - max - 6, Math.Max(min, distance));
        sp.Panel1MinSize = min;
        sp.Panel2MinSize = max;
        return sp;
    }

    List<Item> rows = new List<Item>();
    static T Match<T>(IEnumerable<T> source, T old)
        where T : Item
    {
        return source.FirstOrDefault(x => old != null && x.id == old.id) ?? source.FirstOrDefault();
    }

    void RefreshAll()
    {
        busy = true;
        editKey = "";
        if (scene != null)
            scene = Match(p.Scenes(), scene);
        chapter = scene == null ? Match(p.chapters, chapter) : p.chapters.Find(c => c.scenes.Contains(scene));
        ev = scene == null ? null : Match(scene.events, ev);
        actor = Match(p.actors, actor);
        tree.BeginUpdate();
        tree.Nodes.Clear();
        foreach (var c in p.chapters)
        {
            var node = tree.Nodes.Add((c.endings ? "⚑  " : "▾  ") + c.name);
            node.Tag = c;
            if (c == chapter && scene == null)
                tree.SelectedNode = node;
            foreach (var sc in c.scenes)
            {
                var n = node.Nodes.Add(sc.name);
                n.ToolTipText=SceneCaption(sc);
                n.Tag = sc;
                if(tags.ContainsKey(sc.mark??""))n.ForeColor=tags[sc.mark];
                if (sc == scene)
                    tree.SelectedNode = n;
            }

            node.Expand();
        }

        tree.EndUpdate();
        if (tree.SelectedNode != null)
            tree.SelectedNode.EnsureVisible();
        rows.Clear();
        list.BeginUpdate();
        list.Items.Clear();
        if (page == "Сцены")
        {
            if (scene != null)
                rows.AddRange(scene.events);
        }
        else if (page == "Персонажи")
            rows.AddRange(p.actors);
        else
        {
            rows.AddRange(p.assets.Where(x => (category == "Все" || x.category == category) && x.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0));
            asset = Match(rows.Cast<Asset>(), asset);
        }

        foreach (var x in rows)
            list.Items.Add(Row(x));
        list.SelectedIndex = rows.IndexOf(page == "Сцены" ? (Item)ev : page == "Персонажи" ? (Item)actor : asset);
        list.EndUpdate();
        if(page=="Сцены")AdaptList(list,EventArgs.Empty);
        busy = false;
        Properties();
        UpdateStatus();
    }

    string Row(Item item) {return (item is Ev && ((Ev)item).bookmarked?"⚑ ":"")+RowText(item);}
    string RowText(Item item)
    {
        var x = item as Ev;
        if (x != null && x.kind == "Переменные")
            return (rows.IndexOf(x) + 1).ToString("00") + "     Переменные     " + string.Join("   /   ", x.effects.Select(r => r.Read(p)));
        if (x != null && x.kind == "Переход" && x.gate.tests.Any())
            return (rows.IndexOf(x) + 1).ToString("00") + "     Если " + x.gate.Read(p) + " → " + p.Title(x.target) + "   иначе → " + p.Title(x.otherwise);
        if (x != null)
            return (rows.IndexOf(item) + 1).ToString("00") + "     " + x.kind + "     " + (x.actor == "" ? "" : p.Title(x.actor) + "   ") + (x.kind == "Выбор" ? string.Join("   /   ", x.options.Select(c => (c.gate.tests.Any() ? "◇ " : "") + c.text + (c.effects.Any() ? "  Δ" : "") + " → " + p.Title(c.target))) : x.kind == "Переход" ? "→ " + p.Title(x.target) : x.kind == "Пауза" ? x.seconds + " с" : x.kind == "Музыка" && x.stop ? "Стоп" : x.name.Replace("\r", " ").Replace("\n", " ") + (x.asset == "" ? "" : "   " + p.Title(x.asset)) + (x.sprite == "" ? "" : "   " + p.Title(x.sprite) + " · " + (x.stageX<0?x.pos:x.CenterX+"%, "+x.stageY+"%")));
        var a = item as Asset;
        return a == null ? item.name + "     /     " + ((Actor)item).sprites.Count + " спрайтов" : (File.Exists(Path.Combine(root, a.file)) ? "" : "⚠   ") + a.category + "     /     " + a.name;
    }

    void SelectRow()
    {
        int i = list.SelectedIndex;
        if (i < 0)
            return;
        editKey = "";
        if (page == "Сцены")
            ev = (Ev)rows[i];
        else if (page == "Персонажи")
            actor = (Actor)rows[i];
        else
            asset = (Asset)rows[i];
        Properties();
        canvas.Invalidate();
    }

    void Configure()
    {
        if (page == "Сцены")
        {
            var cb = new StudioPicker
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 123
            };
            StylePicker(cb);
            cb.Items.AddRange(Ev.Types);
            cb.SelectedIndex = 0;
            tools.Controls.Add(cb);
            tools.Controls.Add(Btn("+ Событие", () => AddEv(cb.Text), true));
            tools.Controls.Add(Btn("+ Реплика", () => AddEv("Реплика")));
            tools.Controls.Add(Btn("↑", () => MoveEv(-1)));
            tools.Controls.Add(Btn("↓", () => MoveEv(1)));
            Point start = Point.Empty;
            int from = -1;
            list.AllowDrop = true;
            list.MouseDown += (s, e) =>
            {
                start = e.Location;
                from = list.IndexFromPoint(start);
            };
            list.MouseMove += (s, e) =>
            {
                if (from >= 0 && e.Button == MouseButtons.Left && Math.Abs(start.Y - e.Y) > 6)
                {
                    list.DoDragDrop(from, DragDropEffects.Move);
                    from = -1;
                }
            };
            list.DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(typeof(int)))
                    e.Effect = DragDropEffects.Move;
            };
            list.DragDrop += (s, e) =>
            {
                int i = list.IndexFromPoint(list.PointToClient(new Point(e.X, e.Y)));
                if (i >= 0 && from >= 0)
                    Change(() => Reorder(scene.events, scene.events[from], i - from));
            };
        }
        else if (page == "Персонажи")
            tools.Controls.Add(Btn("+ Персонаж", () =>
            {
                string n = Ask("Имя", "");
                if (n != "")
                    Change(() =>
                    {
                        actor = new Actor
                        {
                            name = n
                        };
                        p.actors.Add(actor);
                    });
            }, true));
        else
        {
            var cb = new StudioPicker
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 126
            };
            StylePicker(cb);
            cb.Items.Add("Все");
            cb.Items.AddRange(Store.Cats);
            cb.SelectedItem = category;
            cb.SelectedIndexChanged += (s, e) =>
            {
                category = cb.Text;
                RefreshAll();
            };
            tools.Controls.Add(cb);
            tools.Controls.Add(Lab("Поиск"));
            var find = new TextBox
            {
                Text = filter,BackColor=field,ForeColor=ink,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(5,8,5,4),
                Width = 122
            };
            find.TextChanged += (s, e) =>
            {
                filter = find.Text;
                RefreshAll();
            };
            tools.Controls.Add(find);
            tools.Controls.Add(Btn("Импорт…", () =>
            {
                using (var d = new OpenFileDialog
                {
                    Multiselect = true,
                    Filter = "Ресурсы|*.png;*.jpg;*.jpeg;*.webp;*.ogg;*.mp3;*.wav;*.ttf;*.otf"
                }

                )
                    if (d.ShowDialog() == DialogResult.OK)
                        Import(d.FileNames);
            }, true));
            foreach (Control c in new Control[]
            {
                list,
                canvas
            }

            )
            {
                c.AllowDrop = true;
                c.DragEnter += (s, e) =>
                {
                    if (e.Data.GetDataPresent(DataFormats.FileDrop))
                        e.Effect = DragDropEffects.Copy;
                };
                c.DragDrop += (s, e) => Safe(() => Import((string[])e.Data.GetData(DataFormats.FileDrop)));
            }
        }

        if (page != "Ресурсы")
            tools.Controls.Add(Btn("Копия", Duplicate));
        tools.Controls.Add(Btn("Удалить", Delete));
        if(page=="Сцены"){
            FitCommands(tools);
            var tips=new ToolTip{InitialDelay=650,AutoPopDelay=10000};
            var target=list;
            target.Disposed+=delegate{tips.Dispose();};
            int index=-1;
            target.MouseMove+=(s,e)=>{
                int i=target.IndexFromPoint(e.Location);
                if(i==index)return;
                index=i;tips.SetToolTip(target,i>=0&&i<target.Items.Count?target.Items[i].ToString():"");
            };
        }
    }

    void Import(string[] paths)
    {
        var errors = new List<string>();
        Change(() =>
        {
            foreach (var path in paths)
                try
                {
                    asset = Store.Import(p, root, path, category == "Все" ? Store.Cats.FirstOrDefault(c => Store.Valid(c, path)) : category);
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }
        });
        if (errors.Any())
            MessageBox.Show(string.Join("\n", errors));
    }

    void AddGroup(bool end)
    {
        string n = Ask("Название раздела", end ? "Концовки" : "Глава " + (p.chapters.Count + 1));
        if (n != "")
            Change(() =>
            {
                chapter = new Chapter
                {
                    name = n,
                    endings = end
                };
                p.chapters.Add(chapter);
                scene = null;
            });
    }

    void AddScene()
    {
        if (chapter == null)
        {
            AddGroup(false);
            if (chapter == null)
                return;
        }

        string n = Ask("Название", chapter.endings ? "Концовка" : "Сцена " + (chapter.scenes.Count + 1));
        if (n != "")
        {
            Change(() =>
            {
                scene = new Scene
                {
                    name = n
                };
                chapter.scenes.Add(scene);
                if (p.start == "")
                    p.start = scene.id;
            });
            if (page != "Сцены")
                Page("Сцены");
        }
    }

    static void Reorder<T>(List<T> items, T item, int delta)
    {
        int i = items.IndexOf(item);
        if (i < 0 || i + delta < 0 || i + delta >= items.Count)
            return;
        items.RemoveAt(i);
        items.Insert(i + delta, item);
    }

    void MoveTree(int d)
    {
        Change(() =>
        {
            if (scene == null)
                Reorder(p.chapters, chapter, d);
            else
                Reorder(chapter.scenes, scene, d);
        });
    }

    void MoveEv(int d)
    {
        if (ev != null)
            Change(() => Reorder(scene.events, ev, d));
    }

    static void Renew(Item x)
    {
        x.id = new Item().id;
    }

    void CopyTree()
    {
        if (chapter == null)
            return;
        Change(() =>
        {
            var group = scene == null ? Store.Copy(chapter) : new Chapter
            {
                scenes =
                {
                    Store.Copy(scene)
                }
            };
            Renew(group);
            group.name += " · копия";
            var ids = new Dictionary<string, string>();
            foreach (var s in group.scenes)
            {
                var id = s.id;
                Renew(s);
                s.placed = false;
                if (Anchors.Has(s))
                    s.anchorCode = Anchors.Next(p.Scenes().Concat(group.scenes));
                ids[id] = s.id;
                foreach (var e in s.events)
                    Renew(e);
            }

            foreach (var sc in group.scenes)
                if (ids.ContainsKey(sc.otherwise))
                    sc.otherwise = ids[sc.otherwise];
            foreach (var x in group.scenes.SelectMany(s => s.events))
            {
                if (ids.ContainsKey(x.otherwise))
                    x.otherwise = ids[x.otherwise];
                if (ids.ContainsKey(x.target))
                    x.target = ids[x.target];
                foreach (var o in x.options)
                    if (ids.ContainsKey(o.target))
                        o.target = ids[o.target];
            }

            if (scene == null)
            {
                chapter = group;
                p.chapters.Add(group);
            }
            else
            {
                scene = group.scenes[0];
                scene.name += " · копия";
                chapter.scenes.Add(scene);
            }
        });
    }

    void RemoveTree()
    {
        if (chapter != null && Yes("Удалить " + (scene == null ? "раздел со всеми сценами" : scene.name) + "? Проверьте переходы после удаления."))
            Change(() =>
            {
                if (scene == null)
                    p.chapters.Remove(chapter);
                else
                    chapter.scenes.Remove(scene);
                if (!p.Scenes().Any(s => s.id == p.start))
                    p.start = p.Scenes().Select(s => s.id).FirstOrDefault() ?? "";
            });
    }

    void AddEv(string kind)
    {
        if (scene == null)
        {
            AddScene();
            if (scene == null)
                return;
        }

        Change(() =>
        {
            int i = scene.events.IndexOf(ev) + 1;
            var x = new Ev
            {
                kind = kind
            };
            if (kind == "Реплика" && ev != null)
                x.actor = ev.actor;
            if (kind == "Выбор")
            {
                x.options.Add(new Choice());
                x.options.Add(new Choice());
            }

            if (ev != null && Story.Terminal(ev))
                i--;
            scene.events.Insert(i, x);
            ev = x;
        });
        if (kind == "Реплика" || kind == "Автор")
        {
            var t = inspect.Controls.OfType<TextBox>().FirstOrDefault(x => x.Multiline);
            if (t != null)
                t.Focus();
        }
    }

    void Duplicate()
    {
        if (tree.Focused)
        {
            CopyTree();
            return;
        }

        if (page == "Сцены" && ev != null)
            Change(() =>
            {
                int i = scene.events.IndexOf(ev);
                ev = Store.Copy(ev);
                Renew(ev);
                scene.events.Insert(i + 1, ev);
            });
        if (page == "Персонажи" && actor != null)
            Change(() =>
            {
                actor = Store.Copy(actor);
                Renew(actor);
                actor.name += " · копия";
                foreach (var s in actor.sprites)
                    Renew(s);
                p.actors.Add(actor);
            });
    }

    void Delete()
    {
        if (tree.Focused)
        {
            RemoveTree();
            return;
        }

        if (page == "Сцены" && ev != null)
            Change(() =>
            {
                int i = scene.events.IndexOf(ev);
                scene.events.Remove(ev);
                ev = scene.events.ElementAtOrDefault(Math.Min(i, scene.events.Count - 1));
            });
        if (page == "Персонажи" && actor != null && Yes("Удалить персонажа? Реплики потребуют проверки."))
            Change(() => p.actors.Remove(actor));
        if (page == "Ресурсы" && asset != null)
        {
            bool used = p.screens.Any(t => t.Media().Contains(asset.id)) || p.Events().Any(x => x.asset == asset.id) || p.actors.Any(a => a.portrait == asset.id || a.sprites.Any(t => t.image == asset.id));
            if (Yes((used ? "Ресурс используется! " : "") + "Убрать ресурс из списка? Файл останется на диске."))
                Change(() => p.assets.Remove(asset));
        }
    }

    void Search()
    {
        var q = Ask("Найти в репликах и авторском тексте", "");
        if (q != "")
            ShowIssues(p.Scenes().SelectMany(s => s.events.Where(e => e.name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Select(e => new Issue { scene = s, ev = e, msg = e.name })).ToList());
    }

    void Diagnostics()
    {
        ShowIssues(Check.Run(p, root));
    }

    void ShowIssues(List<Issue> issues)
    {
        using (var d = new RinWindow
        {
            Text = "RinTale   /   Результаты · " + issues.Count + "    Двойной щелчок для перехода",
            Width = 850,
            Height = 440,
            StartPosition = FormStartPosition.CenterParent,
            Font = Font
        }

        )
        {
            var b = Box();
            PaintList(b);
            b.Items.AddRange(issues.ToArray());
            b.DoubleClick += (s, e) => d.DialogResult = DialogResult.OK;
            d.Controls.Add(b);
            if (d.ShowDialog(this) == DialogResult.OK && b.SelectedItem != null)
            {
                var i = (Issue)b.SelectedItem;
                if (i.scene != null)
                {
                    scene = i.scene;
                    ev = i.ev;
                    Page("Сцены");
                }
            }
        }
    }

    void FindExportedEvent()
    {
        if (lastExport == "")
            throw new Exception("Сначала экспортируйте проект или запустите его через " + KeyName(bindings[0]) + ".");
        string input = Ask("Номер строки game/script.rpy из " + Path.GetFileName(lastExport), "");
        if (string.IsNullOrWhiteSpace(input)) return;
        int line;
        string id;
        if (!int.TryParse(input, out line) || line < 1)
            throw new Exception("Введите целый положительный номер строки.");
        if (!exportedEvents.TryGetValue(line, out id))
            throw new Exception("Строка не относится к событию. Проверьте номер, версию экспорта и код интерфейса.");
        var target = p.Scenes().FirstOrDefault(t => t.events.Any(x => x.id == id));
        if (target == null) throw new Exception("После экспорта событие удалено.");
        scene = target;
        ev = target.events.First(x => x.id == id);
        Page("Сцены");
    }

    void Run(int mode)
    {
        if (Check.Run(p, root).Any(i => i.msg.StartsWith("Ошибка")))
        {
            Diagnostics();
            return;
        }

        string destination = mode == 3 ? Folder("Новый экспорт будет создан в отдельной подпапке") : Path.Combine(root, "export");
        if (destination == null) return;
        Save();
        var lines = new Dictionary<int,string>();
        lastExport = Export.Write(p, root, destination, lines);
        exportedEvents = lines;
        if (mode == 0 || mode == 3)
        {
            Process.Start("explorer.exe", "\"" + lastExport + "\"");
            return;
        }

        Process proc;
        try
        {
            proc = SDK.Run(sdk, lastExport, mode == 1);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new Exception("Windows не запустила SDK. Код " + ex.NativeErrorCode + "\n" + ex.Message + "\nЭкспорт сохранён в " + lastExport);
        }

        if (mode == 1)
        {
            var dir = lastExport;
            status.Text = "Идёт проверка Ren’Py…";
            proc.Exited += (s, e) =>
            {
                if (!IsDisposed)
                    BeginInvoke((Action)(() => Safe(() =>
                    {
                        var file = Path.Combine(dir, "lint.txt");
                        if (File.Exists(file))
                            Process.Start("notepad.exe", "\"" + file + "\"");
                        else
                            MessageBox.Show("Отчёт не создан. Код " + proc.ExitCode + "\n" + dir);
                        if (p != null)
                            UpdateStatus();
                    })));
            };
            proc.EnableRaisingEvents = true;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        int binding=Array.IndexOf(bindings,key);
        if(binding>=0)key=Keys.F5+binding;
        else if(key>=Keys.F5 && key<=Keys.F8)return base.ProcessCmdKey(ref msg,key);
        if (key == (Keys.Control | Keys.N))
        {
            Safe(New);
            return true;
        }

        if (key == (Keys.Control | Keys.O))
        {
            Safe(Open);
            return true;
        }

        if (p == null)
            return base.ProcessCmdKey(ref msg, key);
        if (key == (Keys.Control | Keys.S))
        {
            Safe(Save);
            return true;
        }

        if (key == (Keys.Control | Keys.I))
        {
            Safe(ImportStory);
            return true;
        }

        if (key == (Keys.Control | Keys.G))
        {
            Safe(FindExportedEvent);
            return true;
        }

        if (key == Keys.F6 || key == Keys.F7)
        {
            Safe(() => ReadStory(key == Keys.F7));
            return true;
        }

        if (key == Keys.F8 && p != null) { Safe(BuildCenter); return true; }
        if (key == Keys.F5)
        {
            Safe(() => Run(2));
            return true;
        }

        if (key == (Keys.Control | Keys.H) && p != null) { Safe(BatchText); return true; }
        if (key == (Keys.Control | Keys.F))
        {
            Safe(Search);
            return true;
        }

        if (key == (Keys.Control | Keys.Enter) && page == "Сцены")
        {
            Safe(() => AddEv("Реплика"));
            return true;
        }

        var c = FromHandle(msg.HWnd);
        if ((c is TextBoxBase || c is NumericUpDown) && (key == Keys.Delete || key == (Keys.Control | Keys.D)))
            return base.ProcessCmdKey(ref msg, key);
        if (key == (Keys.Control | Keys.Z))
        {
            Safe(() => Step(true));
            return true;
        }

        if (key == (Keys.Control | Keys.Y) || key == (Keys.Control | Keys.Shift | Keys.Z))
        {
            Safe(() => Step(false));
            return true;
        }

        if (key == Keys.Delete)
        {
            Safe(Delete);
            return true;
        }

        if (key == (Keys.Control | Keys.D))
        {
            Safe(Duplicate);
            return true;
        }

        return base.ProcessCmdKey(ref msg, key);
    }

    void Put(Control c)
    {
        if(c is StudioButton){
            c.Width=Math.Max(190,inspect.ClientSize.Width-35);
            c.AutoSize=false;c.Height=Math.Max(34,c.Font.Height+14);
        }
        inspect.Controls.Add(c);
    }

    void Input(string label, string value, Action<string> set, bool multi = false)
    {
        Put(Lab(label));
        var t = new TextBox
        {
            BackColor = field,
            ForeColor = ink,
            BorderStyle = BorderStyle.FixedSingle,
            Width = Math.Max(190, inspect.ClientSize.Width - 50),
            Text = value,
            Multiline = multi,
            Height = multi ? 112 : 26,
            ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None,
            AcceptsReturn = multi
        };
        var key = Guid.NewGuid().ToString();
        t.BorderStyle=BorderStyle.None;
        t.Margin=new Padding(9,7,6,8);
        if(multi)DarkScroll(t);
        t.GotFocus+=delegate{inspect.Invalidate();};
        t.Leave += (s, e) => {editKey = "";inspect.Invalidate();};
        t.TextChanged += (s, e) =>
        {
            if (busy || t.IsDisposed)
                return;
            if (editKey != key)
            {
                history.Add(editingSnapshot??Store.Pack(p));
                editKey = key;
            }

            set(t.Text);
            busy = true;
            int i = list.SelectedIndex;
            if (i >= 0)
                list.Items[i] = Row(rows[i]);
            if (tree.SelectedNode != null && (label == "Сцена" || label == "Раздел"))
            {
                tree.SelectedNode.Text=t.Text;
                if(label=="Сцена")tree.SelectedNode.ToolTipText=SceneCaption(scene);
                title.Text = "   " + page + "   /   " + t.Text+(label=="Сцена"?"     ·     "+scene.progress:"");
            }

            busy = false;
            UpdateStatus(true);
        };
        Put(t);
    }

    void Pick(string label, IEnumerable<Item> values, string value, Action<string> set)
    {
        Put(Lab(label));
        var cb = new StudioPicker
        {
            Width = Math.Max(190, inspect.ClientSize.Width - 40),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = field,
            ForeColor = ink,
            FlatStyle = FlatStyle.Flat
        };
        StylePicker(cb);
        var items = values.ToList();
        items.Insert(0, new Item { id = "", name = "—" });
        cb.Items.AddRange(items.ToArray());
        cb.SelectedIndex = Math.Max(0, items.FindIndex(i => i.id == value));
        cb.SelectionChangeCommitted += (s, e) =>
        {
            var id = ((Item)cb.SelectedItem).id;
            BeginInvoke((Action)(() => Safe(() => Change(() => set(id)))));
        };
        Put(cb);
    }

    void Options(string label, string[] values, string current, Action<string> set)
    {
        Pick(label, values.Select(v => new Item { id = v, name = v }), current, v => set(v == "" ? values[0] : v));
    }

    void Toggle(string label, bool v, Action<bool> set)
    {
        var cb = new CheckBox
        {
            Text = label,
            Checked = v,
            AutoSize = true,
            Margin = new Padding(6, 8, 5, 5)
        };
        cb.CheckedChanged += (s, e) => Change(() => set(cb.Checked));
        Put(cb);
    }

    IEnumerable<Asset> Images()
    {
        return p.assets.Where(x => Store.Valid("Фоны", x.file));
    }

    void Properties()
    {
        inspect.SuspendLayout();
        Clear(inspect);
        inspect.AutoScrollPosition = Point.Empty;
        title.Text = "   " + page + "   /   " + (page == "Сцены" ? (scene == null ? "Выберите сцену" : scene.name) : page == "Персонажи" ? (actor == null ? "Добавьте персонажа" : actor.name) : (asset == null ? "Перетащите файлы сюда" : asset.name));
        if(page=="Сцены"&&scene!=null)title.Text+="     ·     "+scene.progress;
        heading.Text = "    Инспектор    /    " + (page == "Сцены" && ev != null ? ev.kind : page);
        if (page == "Сцены")
        {
            if (scene != null)
            {
                Input("Сцена", scene.name, v => scene.name = v);
                Put(Btn("Камера и погода…",EditCamera));
                Put(Btn("★  Статус, цвет и заметки…",EditNotes));
                if(ev!=null)Put(Btn(ev.bookmarked?"⚑  Снять закладку":"⚐  Добавить закладку",()=>Change(()=>ev.bookmarked=!ev.bookmarked)));
                if (scene.id != p.start)
                    Put(Btn("Сделать стартовой", () => Change(() => p.start = scene.id)));
                if (ev != null)
                {
                    int k = Array.IndexOf(Ev.Types, ev.kind);
                    var x = ev;
                    if (k == 0 || k >= 3 && k <= 5)
                        Pick("Персонаж", p.actors, x.actor, v =>
                        {
                            x.actor = v;
                            x.sprite = "";
                        });
                    if (k <= 1)
                        Input("Текст    ·    Ctrl + Enter для новой реплики", x.name, v => x.name = v, true);
                    if (k == 0)
                        Toggle("Скрыть имя", x.anon, v => x.anon = v);
                    if (k == 3 || k == 4)
                    {
                        var a = p.actors.Find(i => i.id == x.actor);
                        if (a != null)
                            Pick("Эмоция и поза", a.sprites, x.sprite, v => x.sprite = v);
                        Options("Положение", x.stageX<0?new[] { "Центр", "Слева", "Справа" }:new[] {"Своя точка","Центр","Слева","Справа"}, x.stageX<0?x.pos:"Своя точка", v => {if(v=="Своя точка")return;x.pos=v;x.stageX=-1;x.stageY=100;});
                        Put(Btn("Поза и движение…",()=>EditPose(x)));
                    }

                    if (k == 2)
                        Pick("Фон", Images(), x.asset, v => x.asset = v);
                    if (k == 2 || k == 5)
                        Options("Переход", new[] { "Нет", "Растворение", "Затемнение" }, x.transition, v => x.transition = v);
                    if (k == 6)
                    {
                        Toggle("Остановить музыку", x.stop, v => x.stop = v);
                        if (!x.stop)
                            Toggle("Повторять", x.loop, v => x.loop = v);
                    }

                    if (k == 0 || k == 6 && !x.stop || k == 7)
                        Pick(k == 0 ? "Озвучка" : "Аудио", p.assets.Where(a => Store.Valid("Музыка", a.file)), x.asset, v => x.asset = v);
                    if (k == 2 || k == 5 || k == 6 || k == 8)
                    {
                        Put(Lab(k == 6 ? "Плавность, секунд" : "Длительность, секунд"));
                        var n = new NumericUpDown
                        {
                            DecimalPlaces = 2,
                            Increment = 0.1m,
                            Maximum = 86400,
                            Value = (decimal)x.seconds,
                            BackColor = field,
                            ForeColor = ink
                        };
                        n.ValueChanged += (s, e) =>
                        {
                            history.Add(Store.Pack(p));
                            x.seconds = (double)n.Value;
                            UpdateStatus();
                        };
                        Put(n);
                    }

                    if (k == 12)
                        RuleButtons(null, x.effects, "");
                    if (k == 10)
                    {
                        Pick("Куда перейти", p.Scenes(), x.target, v =>
                        {
                            if (x.target != v)
                                x.viaAnchor = false;
                            x.target = v;
                        });
                        RuleButtons(x.gate, null, "Если");
                        if (x.gate.tests.Any())
                            Pick("Иначе", p.Scenes(), x.otherwise, v =>
                            {
                                if (x.otherwise != v)
                                    x.otherwiseAnchor = false;
                                x.otherwise = v;
                            });
                    }

                    if (k == 9)
                    {
                        foreach (var o in x.options)
                        {
                            Input("Текст ответа", o.text, v => o.text = v);
                            Pick("Целевая сцена", p.Scenes(), o.target, v =>
                            {
                                if (o.target != v)
                                    o.viaAnchor = false;
                                o.target = v;
                            });
                            RuleButtons(o.gate, o.effects, "Показывать, если");
                            Put(Btn("Убрать вариант", () => Change(() => x.options.Remove(o))));
                        }

                        if (x.options.Any() && x.options.All(o => o.gate.tests.Any()))
                            Pick("Если нет доступных ответов", p.Scenes(), x.otherwise, v =>
                            {
                                if (x.otherwise != v)
                                    x.otherwiseAnchor = false;
                                x.otherwise = v;
                            });
                        Put(Btn("+ Вариант", () => Change(() => x.options.Add(new Choice())), true));
                    }
                }
                else
                    Put(Lab("Добавьте первое событие."));
                Put(Lab("ПАРАМЕТРЫ СЦЕНЫ", true));
                Options("Тип финала", Story.Ends, scene.ending, v => scene.ending = v);
                RuleButtons(scene.gate, null, "Условия входа");
                if (scene.gate.tests.Any())
                    Pick("Если вход закрыт", p.Scenes().Where(t => t != scene), scene.otherwise, v =>
                    {
                        if (scene.otherwise != v)
                            scene.otherwiseAnchor = false;
                        scene.otherwise = v;
                    });
            }
            else if (chapter != null)
                Input("Раздел", chapter.name, v => chapter.name = v);
        }

        if (page == "Персонажи" && actor != null)
        {
            var a = actor;
            Input("Имя", a.name, v => a.name = v);
            var id = Lab(a.id);
            id.Font = new Font("Consolas", 8);
            Put(id);
            Input("Описание", a.bio, v => a.bio = v, true);
            Put(Btn("Цвет имени  " + a.color, () =>
            {
                using (var d = new ColorDialog
                {
                    Color = ColorTranslator.FromHtml(a.color)
                }

                )
                    if (d.ShowDialog() == DialogResult.OK)
                        Change(() => a.color = "#" + (d.Color.ToArgb() & 0xffffff).ToString("X6"));
            }));
            Pick("Портрет", Images(), a.portrait, v => a.portrait = v);
            Put(Btn("+ Эмоция и поза", () => Change(() => a.sprites.Insert(0, new Sprite { name = "Нейтральная" })), true));
            foreach (var sp in a.sprites)
            {
                Input("Эмоция", sp.name, v => sp.name = v);
                Input("Поза", sp.pose, v => sp.pose = v);
                Pick("Изображение", Images(), sp.image, v => sp.image = v);
                Put(Btn("Убрать спрайт", () =>
                {
                    if (Yes("Удалить спрайт?"))
                        Change(() => a.sprites.Remove(sp));
                }));
            }
        }

        if (page == "Ресурсы")
        {
            Put(Lab("Выберите категорию до импорта."));
            if (asset != null)
            {
                Input("Название", asset.name, v => asset.name = v);
                Put(Lab(asset.category + "    " + Store.Ext(asset.file)));
                var path = Path.Combine(root, asset.file);
                if (!File.Exists(path))
                    Put(Lab("Файл отсутствует"));
                else if (Store.Valid("Музыка", path))
                {
                    Put(Btn("▶   Воспроизвести", () => Play(path)));
                    Put(Btn("■   Остановить", Stop));
                }

                Put(Btn("Открыть папку", () => Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(path) + "\"")));
            }
        }

        inspect.ResumeLayout(true);
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    static extern int mciSendString(string command, System.Text.StringBuilder result, int count, IntPtr hwnd);
    void Stop()
    {
        mciSendString("close vnpreview", null, 0, IntPtr.Zero);
    }

    void Play(string path)
    {
        Stop();
        if (mciSendString("open \"" + path + "\" alias vnpreview", null, 0, IntPtr.Zero) != 0 || mciSendString("play vnpreview", null, 0, IntPtr.Zero) != 0)
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    static Image Decode(string path)
    {
        if (Store.Ext(path) != ".webp")
            return Image.FromFile(path);
        using (var f = File.OpenRead(path))
        {
            var src = System.Windows.Media.Imaging.BitmapDecoder.Create(f, System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(src.Frames[0]);
            using (var stream = new MemoryStream())
            {
                enc.Save(stream);
                stream.Position = 0;
                using (var image = Image.FromStream(stream))
                    return new Bitmap(image);
            }
        }
    }

    void Thumb(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= rows.Count)
            return;
        var a = (Asset)rows[e.Index];
        using (var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? selectedRow : surface))
            e.Graphics.FillRectangle(b, e.Bounds);
        Picture(e.Graphics, a.id, new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, 54, e.Bounds.Height - 4));
        TextRenderer.DrawText(e.Graphics, Row(a), list.Font, new Point(e.Bounds.X + 66, e.Bounds.Y + 12), ink, TextFormatFlags.NoPrefix);
    }

    void Picture(Graphics g, string id, Rectangle r, bool cover = false, bool mirror=false,bool dark=false)
    {
        var a = p.assets.Find(t => t.id == id);
        if (a == null || !Store.Valid("Фоны", a.file))
            return;
        var path = Path.Combine(root, a.file);
        try
        {
            using (var im = Decode(path))
            {
                float w = (float)r.Width / im.Width, h = (float)r.Height / im.Height, z = cover ? Math.Max(w, h) : Math.Min(w, h);
                int iw = (int)(im.Width * z), ih = (int)(im.Height * z);
                int left=r.X+(r.Width-iw)/2,top=r.Y+(r.Height-ih)/2;
                var points=new[]{new Point(mirror?left+iw:left,top),new Point(mirror?left:left+iw,top),new Point(mirror?left+iw:left,top+ih)};
                using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                    if(dark)attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix00=.58f,Matrix11=.58f,Matrix22=.58f});
                    g.DrawImage(im,points,new Rectangle(0,0,im.Width,im.Height),GraphicsUnit.Pixel,attr);
                }
            }
        }
        catch
        {
            TextRenderer.DrawText(g, "Нет предпросмотра · " + a.name, Font, r, muted);
        }
    }

    void Draw(Graphics g)
    {
        if (p == null || canvas.Width < 10 || canvas.Height < 10)
            return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int w = canvas.Width, h = canvas.Height;
        if (page == "Персонажи" && actor != null)
        {
            var pics = actor.sprites.ToList();
            if (actor.portrait != "")
                pics.Insert(0, new Sprite { name = "Портрет", pose = "", image = actor.portrait });
            int cols = Math.Min(Math.Max(1, pics.Count), Math.Max(1, w / 145)), cw = w / cols, ch = h / Math.Max(1, (pics.Count + cols - 1) / cols);
            for (int i = 0; i < pics.Count; i++)
            {
                int x = i % cols * cw, y = i / cols * ch;
                Picture(g, pics[i].image, new Rectangle(x, y, cw, Math.Max(1, ch - 29)));
                TextRenderer.DrawText(g, pics[i].ToString(), Font, new Rectangle(x, y + ch - 26, cw, 25), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
            }

            return;
        }

        if (page == "Ресурсы" && asset != null)
        {
            Picture(g, asset.id, new Rectangle(0, 0, w, h));
            return;
        }

        if (scene == null || page != "Сцены")
            return;
        var factor = Math.Min((float)w / p.width, (float)h / p.height);
        int ww = (int)(p.width * factor), hh = (int)(p.height * factor);
        g.TranslateTransform((w - ww) / 2, (h - hh) / 2);
        w = ww;
        h = hh;
        g.SetClip(new Rectangle(0, 0, w, h));
        g.FillRectangle(Brushes.Black, 0, 0, w, h);
        var cast = new Dictionary<string, Ev>();
        string backdrop = "";
        Ev line = null;
        foreach (var x in scene.events)
        {
            switch (x.kind)
            {
                case "Фон":
                    backdrop = x.asset;
                    cast.Clear();
                    line = null;
                    break;
                case "Показать":
                case "Изменить":
                    cast[x.actor] = x;
                    break;
                case "Скрыть":
                    cast.Remove(x.actor);
                    break;
                case "Реплика":
                case "Автор":
                    line = x;
                    break;
            }

            if (x == ev)
                break;
        }

        DrawStage(g,scene,backdrop,cast.Values,line,w,h,null,0);
        using (var shade = new SolidBrush(Color.FromArgb(225, 20, 17, 37)))
        using (var f = new Font("Segoe UI", Math.Max(11, h / 25), GraphicsUnit.Pixel))
        {
            if (ev != null && ev.kind == "Выбор")
            {
                int y = h / 5;
                foreach (var c in ev.options)
                {
                    g.FillRectangle(shade, w / 5, y, 3 * w / 5, h / 8);
                    g.DrawString((c.gate.tests.Any() ? "◇ " : "") + c.text, f, Brushes.White, w / 5 + 10, y + 4);
                    y += h / 7;
                }

                return;
            }

            if (line == null)
                return;
            g.FillRectangle(shade, 0, h * 3 / 4, w, h / 4);
            var speaker = p.actors.Find(a => a.id == line.actor);
            if (!line.anon && speaker != null)
            {
                Color color = ink;
                try
                {
                    color = ColorTranslator.FromHtml(speaker.color);
                }
                catch
                {
                }

                using (var br = new SolidBrush(color))
                    g.DrawString(speaker.name, f, br, w / 20, h * 0.765f);
            }

            g.DrawString(line.name, f, Brushes.White, new RectangleF(w / 20, h * 0.825f, w * 0.9f, h * 0.17f));
        }
    }
}
