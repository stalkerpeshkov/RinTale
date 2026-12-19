using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Text.RegularExpressions;

public partial class Link
{
    public bool Anchored
    {
        get
        {
            return option != null ? option.viaAnchor : ev == null ? from.otherwiseAnchor : fallback ? ev.otherwiseAnchor : ev.viaAnchor;
        }

        set
        {
            if (option != null)
                option.viaAnchor = value;
            else if (ev == null)
                from.otherwiseAnchor = value;
            else if (fallback)
                ev.otherwiseAnchor = value;
            else
                ev.viaAnchor = value;
        }
    }

    public bool HasPair
    {
        get
        {
            return Anchored && Anchors.Has(to);
        }
    }
}

public static class Anchors
{
    static string[] palette =
    {
        "#69E1D5",
        "#FFC779",
        "#BB9CFF",
        "#FF93B8",
        "#81BAFF",
        "#B2E985"
    };
    public static bool Has(Scene scene)
    {
        return scene != null && !string.IsNullOrWhiteSpace(scene.anchorCode);
    }

    public static string Name(Scene scene)
    {
        return scene.anchorCode + "   ·   " + scene.anchorName;
    }

    public static string Next(IEnumerable<Scene> scenes)
    {
        var codes = new HashSet<string>(scenes.Where(Has).Select(t => t.anchorCode), StringComparer.OrdinalIgnoreCase);
        for (int i = 1;; i++)
        {
            int n = i;
            string code = "";
            while (n > 0)
            {
                n--;
                code = (char)('A' + n % 26) + code;
                n /= 26;
            }

            if (!codes.Contains(code))
                return code;
        }
    }

    public static Color Tint(Scene s)
    {
        return Regex.IsMatch(s.anchorColor ?? "", "^#[0-9a-fA-F]{6}$") ? ColorTranslator.FromHtml(s.anchorColor) : ColorTranslator.FromHtml(palette[0]);
    }

    public static string ColorFor(Project p)
    {
        return palette[p.Scenes().Count(Has) % palette.Length];
    }

    public static void Create(Project p, Scene scene)
    {
        if (Has(scene))
            return;
        scene.anchorColor = ColorFor(p);
        scene.anchorName = string.IsNullOrWhiteSpace(scene.name) ? "Переход" : scene.name;
        scene.anchorCode = Next(p.Scenes());
    }

    public static void Remove(Project p, Scene scene)
    {
        foreach (var s in p.Scenes())
        {
            if (s.otherwise == scene.id)
                s.otherwiseAnchor = false;
            foreach (var e in s.events)
            {
                if (e.target == scene.id)
                    e.viaAnchor = false;
                if (e.otherwise == scene.id)
                    e.otherwiseAnchor = false;
                foreach (var c in e.options)
                    if (c.target == scene.id)
                        c.viaAnchor = false;
            }
        }

        scene.anchorCode = "";
        scene.anchorName = "";
    }

    public static List<Link> Candidates(Plot g, bool chapters, bool distance, int minimum)
    {
        var group = new Dictionary<Scene, Chapter>();
        foreach (var c in g.p.chapters)
            foreach (var s in c.scenes)
                group[s] = c;
        return g.links.Where(l => !l.HasPair && l.to != null && l.from != l.to && (!chapters || group[l.from] != group[l.to]) && (!distance || Math.Pow(g.positions[l.from].X - g.positions[l.to].X, 2) + Math.Pow(g.positions[l.from].Y - g.positions[l.to].Y, 2) >= (double)minimum * minimum)).ToList();
    }

    public static void Diagnose(Plot graph, List<Issue> issues)
    {
        foreach (var g in graph.p.Scenes().Where(Has).GroupBy(s => s.anchorCode, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            foreach (var s in g)
                issues.Add(new Issue { scene = s, msg = "Предупреждение · Повторяется код якоря " + g.Key });
        foreach (var link in graph.links.Where(l => l.Anchored && !l.HasPair))
            issues.Add(new Issue { scene = link.from, ev = link.ev, msg = (link.to == null ? "Ошибка · Цель якоря удалена" : "Предупреждение · У цели нет якоря") + " · " + link.title });
    }
}
