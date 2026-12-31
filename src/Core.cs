using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Diagnostics;

public class Item
{
    public string id = "v" + Guid.NewGuid().ToString("N"), name = "";
    public override string ToString()
    {
        return name;
    }
}

public class Asset : Item
{
    public string file = "", category = "";
}

public class Actor : Item
{
    public string color = "#BC9AFF", bio = "", portrait = "";
    public List<Sprite> sprites = new List<Sprite>();
}

public class Sprite : Item
{
    public string pose = "Обычная", image = "";
    public override string ToString()
    {
        return name + " · " + pose;
    }
}

public class Choice
{
    public bool viaAnchor;
    public Gate gate = new Gate();
    public List<Rule> effects = new List<Rule>();
    public string text = "", target = "";
}

public class Ev : Item
{
    public int stageX=-1,stageY=100,fromX=50,fromY=100,sizePct=100,moveMs;
    public bool mirror;
    [System.Web.Script.Serialization.ScriptIgnore]
    public int CenterX { get { return stageX>=0?stageX:pos=="Слева"?25:pos=="Справа"?75:50; } }
    public bool bookmarked;
    public bool viaAnchor, otherwiseAnchor;
    public string actor = "", sprite = "", asset = "", target = "", transition = "Нет", pos = "Центр";
    public Gate gate = new Gate();
    public List<Rule> effects = new List<Rule>();
    public string otherwise = "";
    public bool anon, loop = true, stop;
    public double seconds = 0.5;
    public List<Choice> options = new List<Choice>();
    public static string[] Types =
    {
        "Реплика",
        "Автор",
        "Фон",
        "Показать",
        "Изменить",
        "Скрыть",
        "Музыка",
        "Звук",
        "Пауза",
        "Выбор",
        "Переход",
        "Конец",
        "Переменные"
    };
    public string kind = "Реплика";
}

public class Scene : Item
{
    public string progress="Черновик", note="", mark="";
    public int cameraZoom=100, focusX=50,focusY=50,panMs;
    public string weather="Нет";
    public bool shake,dim;
    public bool favorite;
    public bool placed, otherwiseAnchor;
    public string anchorCode = "", anchorName = "", anchorColor = "#7EDDE0";
    public int mapX, mapY;
    public Gate gate = new Gate();
    public string otherwise = "", ending = "Обычная сцена";
    public List<Ev> events = new List<Ev>();
}

public class Chapter : Item
{
    public bool endings;
    public List<Scene> scenes = new List<Scene>();
}

public class Project : Item
{
    public List<LayoutScreen> screens;
    public List<StoryVar> variables = new List<StoryVar>();
    public int schema = 7, width = 1920, height = 1080;
    public string author = "", version = "1.0", start = "";
    public List<Chapter> chapters = new List<Chapter>();
    public List<Actor> actors = new List<Actor>();
    public List<Asset> assets = new List<Asset>();
    public IEnumerable<Scene> Scenes()
    {
        return chapters.SelectMany(x => x.scenes);
    }

    public IEnumerable<Ev> Events()
    {
        return Scenes().SelectMany(x => x.events);
    }

    public IEnumerable<Item> Items()
    {
        return variables.Cast<Item>().Concat(chapters).Concat(Scenes()).Concat(Events()).Concat(actors).Concat(actors.SelectMany(x => x.sprites)).Concat(assets);
    }

    public string Title(string key)
    {
        var x = Items().FirstOrDefault(i => i.id == key);
        return x == null ? "—" : x.name;
    }

    public static Project New()
    {
        var s = new Scene
        {
            name = "Сцена 1"
        };
        var project = new Project
        {
            name = "Новая история",
            start = s.id,
            chapters =
            {
                new Chapter
                {
                    name = "Глава 1",
                    scenes =
                    {
                        s
                    }
                },
                new Chapter
                {
                    name = "Концовки",
                    endings = true
                }
            }
        };
        project.screens = Design.Create(project);
        return project;
    }
}

public static class Store
{
    public static string[] Cats =
    {
        "Фоны",
        "Спрайты",
        "Иллюстрации",
        "Музыка",
        "Звуки",
        "Озвучка",
        "Шрифты"
    };
    public static string[] Dirs =
    {
        "backgrounds",
        "characters",
        "illustrations",
        "music",
        "sounds",
        "voices",
        "fonts"
    };
    public static string Ext(string file)
    {
        return Path.GetExtension(file).ToLowerInvariant();
    }

    public static bool Valid(string cat, string path)
    {
        int n = Array.IndexOf(Cats, cat);
        return n >= 0 && (n < 3 ? ".png .jpg .jpeg .webp" : n < 6 ? ".wav .ogg .mp3" : ".ttf .otf").Split(' ').Contains(Ext(path));
    }

    static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer
        {
            MaxJsonLength = 64000000
        };
    }

    // Framework reflection caches may reorder fields after a GC. Use a canonical order for dirty checks.
    static readonly Dictionary<Type, System.Reflection.FieldInfo[]> ordered = new Dictionary<Type, System.Reflection.FieldInfo[]>();
    static object Stable(object value)
    {
        if (value == null || value is string || value.GetType().IsPrimitive)
            return value;
        var list = value as System.Collections.IList;
        if (list != null)
            return list.Cast<object>().Select(Stable).ToArray();
        var type = value.GetType();
        if (!ordered.ContainsKey(type))
            ordered[type] = type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
        var d = new Dictionary<string, object>();
        foreach (var field in ordered[type])
            d.Add(field.Name, Stable(field.GetValue(value)));
        return d;
    }

    public static string Pack(object p)
    {
        return Json().Serialize(Stable(p));
    }

    public static T Copy<T>(T o)
    {
        return Json().Deserialize<T>(Pack(o));
    }

    public static Project Parse(string s)
    {
        var j = Json();
        var raw = j.Deserialize<Dictionary<string, object>>(s);
        if (!raw.ContainsKey("schema") || !raw.ContainsKey("chapters") || !raw.ContainsKey("id"))
            throw new Exception("Неизвестный формат.");
        var p = j.ConvertToType<Project>(raw);
        if (p.schema == 0)
        {
            p.schema = 1;
            if (p.start == "" && p.Scenes().Any())
                p.start = p.Scenes().First().id;
        }

        if (p.schema == 1)
        {
            p.screens = Design.Create(p);
            p.schema = 2;
        }

        if (p.schema == 2)
            p.schema = 3;
        if (p.schema == 3)
        {
            foreach (var sc in p.Scenes())
                sc.placed = false;
            p.schema = 4;
        }

        if (p.schema == 4)
            p.schema = 5;
        if (p.schema == 5) p.schema = 6;
        if (p.schema == 6) p.schema = 7;
        Story.Schema(p);
        foreach(var sc in p.Scenes()){
            if(sc.cameraZoom<100||sc.cameraZoom>300||sc.focusX<0||sc.focusX>100||sc.focusY<0||sc.focusY>100||sc.panMs<0||sc.panMs>10000||!new[]{"Нет","Снег","Дождь","Туман"}.Contains(sc.weather))
                throw new Exception("Проверьте камеру и погоду в сцене "+sc.name);
            foreach(var e in sc.events)
                if(e.stageX< -1||e.stageX>100||e.stageY<0||e.stageY>150||e.fromX<0||e.fromX>100||e.fromY<0||e.fromY>150||e.sizePct<10||e.sizePct>300||e.moveMs<0||e.moveMs>10000)
                    throw new Exception("Проверьте постановку в сцене "+sc.name);
        }
        Design.Validate(p);
        if (p.schema != 7 || p.width < 320 || p.height < 180 || p.width > 8192 || p.height > 8192)
            throw new Exception("Неверная версия или разрешение.");
        var ids = new HashSet<string>();
        foreach (var i in p.Items().Concat(p.screens).Concat(p.screens.SelectMany(t => t.layers)).Concat(new Item[] { p }))
            if (!Regex.IsMatch(i.id, @"^v[a-f0-9]{32}\z") || !ids.Add(i.id) || i.name == null)
                throw new Exception("Ошибка идентификатора или имени объекта.");
        foreach (var a in p.assets)
            if (!Valid(a.category, a.file) || !Regex.IsMatch(a.file, @"^assets/[a-z]+/v[a-f0-9]{32}\.[a-z0-9]+\z"))
                throw new Exception("Недопустимый путь к ресурсу.");
        foreach (var e in p.Events())
            if (!Ev.Types.Contains(e.kind) || e.seconds < 0 || e.seconds > 86400 || double.IsNaN(e.seconds) || e.options == null)
                throw new Exception("Ошибка события.");
        return p;
    }

    public static void Atomic(string file, string data, string backup)
    {
        var t = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var f = new FileStream(t, FileMode.CreateNew, FileAccess.Write))
        {
            var b = new UTF8Encoding(false).GetBytes(data);
            f.Write(b, 0, b.Length);
            f.Flush(true);
        }

        if (File.Exists(file))
            File.Replace(t, file, backup);
        else
            File.Move(t, file);
    }

    public static string Save(Project p, string root, bool auto)
    {
        Directory.CreateDirectory(root);
        foreach (string d in Dirs)
            Directory.CreateDirectory(Path.Combine(root, "assets", d));
        string dir = Directory.CreateDirectory(Path.Combine(root, "backups")).FullName;
        var data = Pack(p);
        Parse(data);
        Atomic(Path.Combine(root, auto ? "recovery.json" : "project.vnproj"), data, auto ? null : Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff") + ".json"));
        if (!auto && File.Exists(Path.Combine(root, "recovery.json")))
            File.Delete(Path.Combine(root, "recovery.json"));
        return data;
    }

    public static Asset Import(Project p, string root, string path, string cat)
    {
        if (!Valid(cat, path))
            throw new Exception("Выберите подходящую категорию для " + path);
        var a = new Asset
        {
            name = Path.GetFileName(path),
            category = cat
        };
        a.file = "assets/" + Dirs[Array.IndexOf(Cats, cat)] + "/" + a.id + Ext(path);
        File.Copy(path, Path.Combine(root, a.file));
        p.assets.Add(a);
        return a;
    }
}

public class History
{
    readonly Stack<object> before = new Stack<object>(), after = new Stack<object>();
    static object Encode(string text)
    {
        if(text.Length<524288)return text;
        using(var data=new MemoryStream())
        {
            using(var zip=new DeflateStream(data,CompressionLevel.Fastest,true))
            using(var writer=new StreamWriter(zip,new UTF8Encoding(false)))writer.Write(text);
            return data.ToArray();
        }
    }
    static string Decode(object state)
    {
        if(state is string)return (string)state;
        using(var data=new MemoryStream((byte[])state))
        using(var zip=new DeflateStream(data,CompressionMode.Decompress))
        using(var reader=new StreamReader(zip))return reader.ReadToEnd();
    }
    public void Add(string old)
    {
        before.Push(Encode(old));
        after.Clear();
    }

    public Project Step(Project p, bool undo)
    {
        var a = undo ? before : after;
        var b = undo ? after : before;
        if (a.Count == 0)
            return p;
        var restored=Store.Parse(Decode(a.Peek()));
        b.Push(Encode(Store.Pack(p)));
        a.Pop();
        return restored;
    }
}

public class Issue
{
    public string msg;
    public Scene scene;
    public Ev ev;
    public override string ToString()
    {
        return (scene == null ? "" : scene.name + "   /   ") + msg;
    }
}

public static class Check
{
    public static List<Issue> Run(Project p, string root, Plot plot = null)
    {
        var r = new List<Issue>();
        Scene s = null;
        Ev e = null;
        Action<string> error = m => r.Add(new Issue { msg = "Ошибка · " + m, scene = s, ev = e });
        Design.CheckLinks(p, error);
        Story.Validate(p, error);
        var all = p.Scenes().ToDictionary(x => x.id);
        if (!all.ContainsKey(p.start))
            error("Задайте стартовую сцену");
        foreach (var a in p.assets)
            if (!File.Exists(Path.Combine(root, a.file)))
                error("Файл отсутствует · " + a.name);
        foreach (var a in p.actors)
        {
            if (!Regex.IsMatch(a.color, @"^#[0-9a-fA-F]{6}\z"))
                error("Цвет имени · " + a.name);
            if (a.portrait != "" && !p.assets.Any(t => t.id == a.portrait))
                error("Нет портрета · " + a.name);
            foreach (var sp in a.sprites)
                if (!p.assets.Any(t => t.id == sp.image && Store.Valid("Фоны", t.file)))
                    error("Нет изображения · " + a.name + " / " + sp.name);
        }

        foreach (var sc in all.Values)
        {
            s = sc;
            e = null;
            Story.SceneCheck(p, s, all, error);
            bool ended = false;
            foreach (var x in s.events)
            {
                e = x;
                if (ended)
                    error("Событие после завершения сцены");
                var actor = p.actors.Find(a => a.id == x.actor);
                int k = Array.IndexOf(Ev.Types, e.kind);
                if ((k >= 3 && k <= 5 || k == 0 && e.actor != "") && actor == null)
                    error("Не указан персонаж");
                if ((k == 3 || k == 4) && actor != null && !actor.sprites.Any(t => t.id == e.sprite))
                    error("Выберите спрайт");
                if ((k == 2 || k == 6 && !e.stop || k == 7 || k == 0 && e.asset != "") && !p.assets.Any(a => a.id == e.asset && Store.Valid(k == 2 ? "Фоны" : "Музыка", a.file)))
                    error("Не выбран ресурс");
                if (k == 9)
                {
                    if (e.options.Count == 0)
                        error("Добавьте ответы");
                    foreach (var c in e.options)
                        if (string.IsNullOrWhiteSpace(c.text) || !all.ContainsKey(c.target))
                            error("Проверьте текст и цель ответа");
                }

                if (k == 10 && !all.ContainsKey(e.target))
                    error("Нет целевой сцены");
                Story.EventCheck(p, e, all, error);
                ended = Story.Terminal(e);
            }

            if (!ended)
                error("Добавьте выбор, переход или конец");
        }

        plot = plot ?? new Plot(p);
        plot.Analyze(!r.Any(i => i.msg.StartsWith("Ошибка")));
        r.AddRange(plot.notes);
        Anchors.Diagnose(plot, r);
        if (r.Count == 0)
            r.Add(new Issue { msg = "Информация · Ошибок не найдено" });
        return r;
    }
}
