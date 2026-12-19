using System;
using System.IO;
using System.Linq;

public static class PlotTests
{
    static void Expect(bool v, string label)
    {
        if (!v)
            throw new Exception("Graph: " + label);
    }

    public static void Run(Project original, string root)
    {
        var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "src", "legacy030.vnproj");
        var p = Store.Parse(File.ReadAllText(file));
        Expect(p.schema == 5 && p.variables.Count == 3 && p.screens.Count == 15 && p.Scenes().Count() == 8, "legacy 030");
        var graph = new Plot(p);
        Check.Run(p, root, graph);
        var first = graph.index[p.start];
        first.placed = true;
        first.mapX = -161;
        first.mapY = 20;
        var path = Path.Combine(root, "test-map");
        Store.Save(p, path, false);
        var reopened = Store.Parse(File.ReadAllText(Path.Combine(path, "project.vnproj")));
        Expect(new Plot(reopened).positions.First(t => t.Key.id == first.id).Value.X == -161, "save layout");
        p = Store.Copy(original);
        graph = new Plot(p);
        var result = Check.Run(p, root, graph);
        Check.Run(p, root, graph);
        Expect(graph.complete && graph.entered.Count == 8 && graph.links.Count == 9, "demo connectivity");
        var live = p.Scenes().First(s => s.ending == "Хорошая");
        Expect(graph.Route(live).First().title == "Найти Лиду", "valid path");
        var mic = graph.links.First(l => l.title == "Подключить микрофон");
        mic.option.gate.tests[0].value = "999";
        result = Check.Run(p, root);
        Expect(result.Any(i => i.scene == live && i.msg.Contains("Финал недоступен")) && result.Any(i => i.ev == mic.ev && i.msg.Contains("скрыт")), "locked");
        mic.Redirect(first);
        Expect(mic.option.target == first.id, "redirect");
        p = Store.Copy(original);
        first = p.Scenes().First();
        first.events.Clear();
        var jump = new Ev
        {
            kind = "Переход",
            target = p.start
        };
        first.events.Add(jump);
        result = Check.Run(p, root);
        Expect(result.Any(i => i.msg.Contains("Замкнутый цикл")) && result.Any(i => i.msg.Contains("Тупик")) && result.Any(i => i.msg.Contains("не связан")), "dead end");
        first.events.Insert(0, new Ev { kind = "Переменные", effects = { new Rule { variable = p.variables[0].id, op = "+=", value = "1" } } });
        graph = new Plot(p);
        graph.Analyze(true, 8);
        Expect(!graph.complete && graph.notes.Any(i => i.msg.Contains("ограничена")), "budget");
        p = Store.Copy(original);
        first = p.Scenes().First();
        var e = first.events.Last();
        e.options[0].target = first.id;
        result = Check.Run(p, root);
        Expect(result.Any(i => i.msg.Contains("Цикл с возможным выходом")) && !result.Any(i => i.msg.StartsWith("Ошибка")), "valid loop");
        e.options[0].target = "";
        graph = new Plot(p);
        result = Check.Run(p, root, graph);
        Expect(!graph.complete && result.Any(i => i.ev == e && i.msg.StartsWith("Ошибка")), "broken link");
    }
}
