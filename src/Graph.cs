using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;

public partial class Link
{
    public Scene from, to;
    public Ev ev;
    public Choice option;
    public bool fallback;
    public string title, details;
    public void Redirect(Scene scene)
    {
        if (to != scene)
            Anchored = false;
        if (ev == null)
            from.otherwise = scene.id;
        else if (option != null)
            option.target = scene.id;
        else if (fallback)
            ev.otherwise = scene.id;
        else
            ev.target = scene.id;
        to = scene;
    }

    public override string ToString()
    {
        return title + "  →  " + (to == null ? "Нет цели" : to.name);
    }
}

public class Plot
{
    public Project p;
    public Dictionary<string, Scene> index;
    public List<Link> links = new List<Link>();
    public Dictionary<Scene, List<Link>> exits = new Dictionary<Scene, List<Link>>();
    public Dictionary<Scene, List<Link>> entries = new Dictionary<Scene, List<Link>>();
    public HashSet<Scene> reachable = new HashSet<Scene>(), canFinish = new HashSet<Scene>(), entered = new HashSet<Scene>();
    public HashSet<Link> used = new HashSet<Link>();
    public Dictionary<Scene, int> level = new Dictionary<Scene, int>();
    public Dictionary<Scene, PointF> positions = new Dictionary<Scene, PointF>();
    public List<Issue> notes = new List<Issue>();
    public bool complete;
    public int states;
    class Step
    {
        public Scene scene;
        public Dictionary<string, string> values;
        public Step prev;
        public Link via;
        public List<Step> parents = new List<Step>();
        public bool exits;
    }

    Dictionary<Scene, Step> examples = new Dictionary<Scene, Step>();
    public List<Link> Route(Scene s)
    {
        var r = new List<Link>();
        Step q;
        if (examples.TryGetValue(s, out q))
            while (q != null && q.via != null)
            {
                r.Add(q.via);
                q = q.prev;
            }

        r.Reverse();
        return r;
    }

    public static bool End(Scene s)
    {
        return s.events.Count > 0 && s.events.Last().kind == "Конец";
    }

    public Plot(Project project)
    {
        p = project;
        index = p.Scenes().ToDictionary(s => s.id);
        foreach (var s in p.Scenes())
        {
            entries[s] = new List<Link>();
            exits[s] = new List<Link>();
        }

        foreach (var s in p.Scenes())
        {
            foreach (var e in s.events)
            {
                if (e.kind == "Переход")
                {
                    bool test = e.gate.tests.Any();
                    Add(s, e, null, e.target, false, test ? "Если" : "Переход", e.gate.Read(p));
                    if (test)
                        Add(s, e, null, e.otherwise, true, "Иначе", "Не выполнено · " + e.gate.Read(p));
                }

                if (e.kind == "Выбор")
                {
                    foreach (var o in e.options)
                        Add(s, e, o, o.target, false, o.text, o.gate.Read(p) + (o.effects.Any() ? "\n" + string.Join("\n", o.effects.Select(r => r.Read(p))) : ""));
                    if (e.options.Any() && e.options.All(o => o.gate.tests.Any()))
                        Add(s, e, null, e.otherwise, true, "Нет ответов", "Все варианты скрыты");
                }

                if (Story.Terminal(e))
                    break;
            }

            if (s.gate.tests.Any())
                Add(s, null, null, s.otherwise, true, "Вход закрыт", "Не выполнено · " + s.gate.Read(p));
        }

        var queue = new Queue<Scene>();
        if (index.ContainsKey(p.start))
        {
            var first = index[p.start];
            level[first] = 0;
            reachable.Add(first);
            queue.Enqueue(first);
        }

        while (queue.Count > 0)
        {
            var s = queue.Dequeue();
            foreach (var edge in exits[s])
                if (edge.to != null && reachable.Add(edge.to))
                {
                    level[edge.to] = level[s] + 1;
                    queue.Enqueue(edge.to);
                }
        }

        int outside = level.Count == 0 ? 0 : level.Values.Max() + 1;
        foreach (var s in p.Scenes())
        {
            if (!reachable.Contains(s))
                level[s] = outside;
            if (End(s))
            {
                canFinish.Add(s);
                queue.Enqueue(s);
            }
        }

        while (queue.Count > 0)
        {
            var s = queue.Dequeue();
            foreach (var edge in entries[s])
                if (canFinish.Add(edge.from))
                    queue.Enqueue(edge.from);
        }

        Layout(false);
    }

    void Add(Scene from, Ev ev, Choice option, string id, bool fallback, string title, string details)
    {
        Scene to;
        index.TryGetValue(id ?? "", out to);
        var l = new Link
        {
            from = from,
            to = to,
            ev = ev,
            option = option,
            title = string.IsNullOrWhiteSpace(title) ? "Пустой ответ" : title,
            details = details,
            fallback = fallback
        };
        links.Add(l);
        exits[from].Add(l);
        if (to != null)
            entries[to].Add(l);
    }

    public void Layout(bool auto)
    {
        positions.Clear();
        foreach (var row in p.Scenes().GroupBy(s => level[s]).OrderBy(r => r.Key))
        {
            var sorted = row.OrderBy(s => entries[s].Where(e => positions.ContainsKey(e.from)).Select(e => positions[e.from].X).DefaultIfEmpty(0).Average()).ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                var s = sorted[i];
                positions[s] = !auto && s.placed ? new PointF(s.mapX, s.mapY) : new PointF((i - (sorted.Count - 1) * .5f) * 415, row.Key * 203);
            }
        }
    }

    void Warn(Scene s, string msg, Ev e = null)
    {
        notes.Add(new Issue { scene = s, ev = e, msg = "Предупреждение · " + msg });
    }

    public void Analyze(bool simulate, int limit = 4096)
    {
        notes.Clear();
        states = 0;
        entered.Clear();
        used.Clear();
        examples.Clear();
        complete = false;
        foreach (var s in p.Scenes())
        {
            if (!reachable.Contains(s))
                Warn(s, End(s) ? "Финал не связан со стартом" : "Сцена недостижима");
            else if (!canFinish.Contains(s))
                Warn(s, "Тупик · нет пути к событию «Конец»", s.events.LastOrDefault());
            foreach (var e in s.events.Where(x => x.kind == "Выбор"))
                if (e.options.GroupBy(o => o.text.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                    Warn(s, "Повторяется текст ответа", e);
        }

        // DFS back edges, including self loops, without recursive traversal.
        var visited = new HashSet<Scene>();
        var active = new HashSet<Scene>();
        var stack = new Stack<IEnumerator<Link>>();
        var path = new Stack<Scene>();
        foreach (var start in p.Scenes())
        {
            if (!visited.Add(start))
                continue;
            stack.Push(exits[start].GetEnumerator());
            path.Push(start);
            active.Add(start);
            while (stack.Count > 0)
            {
                var iter = stack.Peek();
                if (!iter.MoveNext())
                {
                    stack.Pop().Dispose();
                    active.Remove(path.Pop());
                    continue;
                }

                var e = iter.Current;
                if (e.to == null)
                    continue;
                if (active.Contains(e.to))
                {
                    if (!canFinish.Contains(e.from))
                        Warn(e.from, "Замкнутый цикл через «" + e.to.name + "»", e.ev);
                    else
                        notes.Add(new Issue { scene = e.from, ev = e.ev, msg = "Информация · Цикл с возможным выходом через «" + e.to.name + "»" });
                }

                if (visited.Add(e.to))
                {
                    stack.Push(exits[e.to].GetEnumerator());
                    path.Push(e.to);
                    active.Add(e.to);
                }
            }
        }

        if (!simulate || !index.ContainsKey(p.start))
            return;
        limit = Math.Min(limit, Math.Max(32, 250000 / Math.Max(1, p.variables.Count)));
        var sim = new RunStory(p);
        var all = new Dictionary<string, Step>();
        var todo = new Queue<Step>();
        var good = new Queue<Step>();
        var first = new Step
        {
            scene = index[p.start],
            values = sim.values
        };
        todo.Enqueue(first);
        all[Key(first.scene, first.values)] = first;
        bool capped = false;
        int transitions = 0;
        while (todo.Count > 0 && !capped)
        {
            var q = todo.Dequeue();
            states++;
            var s = q.scene;
            sim.values = new Dictionary<string, string>(q.values);
            sim.log.Clear();
            bool enter = sim.Allowed(s.gate);
            sim.Enter(s.id);
            if (enter)
            {
                entered.Add(s);
                if (!examples.ContainsKey(s))
                    examples.Add(s, q);
                if (End(s))
                {
                    q.exits = true;
                    good.Enqueue(q);
                    continue;
                }
            }

            var here = sim.values;
            foreach (var e in exits[s])
            {
                if (++transitions > limit * 16)
                {
                    capped = true;
                    break;
                }

                if (e.to == null || enter != (e.ev != null))
                    continue;
                if (e.option != null)
                {
                    if (!sim.choices.Contains(e.option))
                        continue;
                }
                else if (e.ev != null && e.ev.kind == "Переход")
                {
                    if (e.fallback == sim.Allowed(e.ev.gate))
                        continue;
                }
                else if (e.to.id != sim.next)
                    continue;
                used.Add(e);
                sim.values = new Dictionary<string, string>(here);
                if (e.option != null)
                    sim.Apply(e.option.effects);
                string key = Key(e.to, sim.values);
                Step target;
                if (!all.TryGetValue(key, out target))
                {
                    if (all.Count >= limit)
                    {
                        capped = true;
                        break;
                    }

                    target = new Step
                    {
                        scene = e.to,
                        values = sim.values,
                        prev = q,
                        via = e
                    };
                    all[key] = target;
                    todo.Enqueue(target);
                }

                target.parents.Add(q);
            }
        }

        if (capped)
        {
            notes.Add(new Issue { msg = "Информация · Проверка ограничена (" + states + " состояний). Непроверенные пути не считаются закрытыми." });
            return;
        }

        complete = true;
        while (good.Count > 0)
        {
            var s = good.Dequeue();
            foreach (var prev in s.parents)
                if (!prev.exits)
                {
                    prev.exits = true;
                    good.Enqueue(prev);
                }
        }

        foreach (var s in p.Scenes().Where(s => reachable.Contains(s)))
        {
            if (!entered.Contains(s))
                Warn(s, End(s) ? "Финал недоступен при заданных условиях" : "Условия не позволяют войти в сцену");
            else
                foreach (var e in exits[s].Where(l => l.option != null && !used.Contains(l)))
                    Warn(s, "Ответ всегда скрыт · " + e.title, e.ev);
        }

        foreach (var s in all.Values.Where(t => !t.exits && canFinish.Contains(t.scene)).Select(t => t.scene).Distinct())
            Warn(s, "Есть состояние без выхода к финалу", s.events.LastOrDefault());
    }

    string Key(Scene s, Dictionary<string, string> values)
    {
        return s.id + string.Concat(p.variables.Select(v => values[v.id].Length + ":" + values[v.id]));
    }
}
