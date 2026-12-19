using System;
using System.Linq;
using System.Collections.Generic;

// A checkpoint contains only playback state. Project objects are read-only during playback.
public class PreviewFrame
{
    public Scene scene;
    public Ev current, music, voice, sound;
    public int index = -1;
    public string background = "", error = "";
    public List<Ev> cast = new List<Ev>();
    public List<Choice> options = new List<Choice>();
    public Dictionary<string,string> values;
    public bool Finished { get { return error != "" || (current != null && current.kind == "Конец"); } }

    public PreviewFrame Copy()
    {
        var copy = (PreviewFrame)MemberwiseClone();
        copy.cast = new List<Ev>(cast);
        copy.values = new Dictionary<string,string>(values);
        copy.options = new List<Choice>(options);
        return copy;
    }
}

public class PreviewRun
{
    readonly RunStory rules;
    readonly Dictionary<string,Scene> scenes;
    readonly List<PreviewFrame> past = new List<PreviewFrame>();
    public PreviewFrame frame;
    public bool CanBack { get { return past.Count > 0; } }
    public PreviewRun(Project project)
    {
        rules = new RunStory(project);
        scenes = project.Scenes().ToDictionary(s => s.id);
    }

    void Enter(string id, bool direct)
    {
        for (int n = 0; n <= scenes.Count; n++)
        {
            Scene next;
            if (!scenes.TryGetValue(id, out next))
                throw new Exception("Нет сцены для перехода.");
            frame.scene = next;
            frame.index = -1;
            frame.current = null;
            if (direct || rules.Allowed(next.gate)) return;
            id = next.otherwise;
        }
        throw new Exception("Зациклены условия входа в сцену.");
    }

    public void Start(Scene selected = null, Ev from = null)
    {
        past.Clear();
        rules.values = rules.p.variables.ToDictionary(v => v.id, v => v.initial);
        frame = new PreviewFrame { values = rules.values };
        try
        {
            Enter(selected == null ? rules.p.start : selected.id, selected != null);
            Seek(selected == null ? 0 : Math.Max(0, selected.events.IndexOf(from)));
        }
        catch (Exception ex) { frame.error = ex.Message; }
    }

    public string Transcript()
    {
        var rows = new List<string>();
        foreach (var page in past.Concat(new[] { frame }))
        {
            var e = page.current;
            if (e == null || (e.kind != "Автор" && e.kind != "Реплика")) continue;
            var a = rules.p.actors.Find(t => t.id == e.actor);
            rows.Add((a == null || e.anon || e.kind == "Автор" ? "" : a.name + "  —  ") + e.name);
        }
        return rows.Count == 0 ? "В этом прохождении ещё не было реплик." : string.Join("\r\n\r\n",rows);
    }

    public void Back()
    {
        if (!CanBack) return;
        frame = past.Last();
        past.RemoveAt(past.Count - 1);
        rules.values = frame.values;
    }

    public void Next(Choice choice = null)
    {
        if (frame.Finished || (choice == null ? frame.options.Count > 0 : !frame.options.Contains(choice))) return;
        past.Add(frame.Copy());
        if (past.Count > 200) past.RemoveAt(0);
        frame.options.Clear();
        frame.voice = frame.sound = null;
        try
        {
            if (choice != null)
            {
                rules.Apply(choice.effects);
                Enter(choice.target, false);
            }
            Seek(0);
        }
        catch (Exception ex) { frame.error = ex.Message; }
    }

    void Seek(int skip)
    {
        var f = frame;
        for (int step = 0; step < 10000 + skip; ++step)
        {
            if (++f.index >= f.scene.events.Count)
                throw new Exception("Сцена закончилась без перехода или финала.");
            Ev e = f.current = f.scene.events[f.index];
            bool silent = f.index < skip;
            switch (e.kind)
            {
                case "Фон": f.background = e.asset; f.cast.Clear(); break;
                case "Скрыть": f.cast.RemoveAll(t => t.actor == e.actor); break;
                case "Показать":
                case "Изменить":
                    int i = f.cast.FindIndex(t => t.actor == e.actor);
                    if (i < 0) f.cast.Add(e); else f.cast[i] = e;
                    break;
                case "Музыка": f.music = e.stop ? null : e; break;
                case "Звук": if (!silent) f.sound = e; break;
                case "Переменные": rules.Apply(e.effects); rules.log.Clear(); break;
                case "Пауза": if (!silent) return; break;
                case "Реплика":
                case "Автор":
                    if (silent) break;
                    if (e.kind == "Реплика" && e.asset != "") f.voice = e;
                    return;
                case "Выбор":
                    f.options = e.options.Where(o => rules.Allowed(o.gate)).ToList();
                    if (f.options.Count != 0) return;
                    Enter(e.otherwise, false);
                    skip = 0;
                    break;
                case "Переход":
                    Enter(rules.Allowed(e.gate) ? e.target : e.otherwise, false);
                    skip = 0;
                    break;
                case "Конец": return;
            }
        }
        throw new Exception("Слишком много событий подряд. Проверьте цикл без реплик и пауз.");
    }
}
