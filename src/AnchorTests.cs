using System;
using System.Linq;
using System.Drawing;
using System.IO;

public static class AnchorTests
{
    static void Expect(bool v, string name)
    {
        if (!v)
            throw new Exception("Anchor: " + name);
    }

    public static void Run(Project demo, string root)
    {
        var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "src", "legacy040.vnproj");
        var p = Store.Parse(File.ReadAllText(file));
        Expect(p.schema == 5 && !p.Scenes().Any(Anchors.Has), "migration");
        var old = Export.Script(p);
        var graph = new Plot(p);
        graph.Analyze(true);
        int states = graph.states;
        var reachable = graph.entered.Count;
        var cross = Anchors.Candidates(graph, true, false, 600);
        Expect(cross.Count == 5 && Anchors.Candidates(graph, true, true, 10000).Count == 0, "batch");
        foreach (var e in graph.links)
        {
            Anchors.Create(p, e.to);
            e.Anchored = true;
        }

        Expect(graph.links.All(e => e.HasPair) && graph.links.Any(e => e.fallback && e.HasPair), "all edge types");
        Expect(Anchors.Next(p.Scenes()) == "H", "unique anchor per target");
        Expect(Export.Script(p) == old, "export unchanged");
        var dir = Path.Combine(root, "anchors");
        Store.Save(p, dir, false);
        p = Store.Parse(File.ReadAllText(Path.Combine(dir, "project.vnproj")));
        graph = new Plot(p);
        graph.Analyze(true);
        Expect(graph.links.All(e => e.HasPair) && graph.states == states && graph.entered.Count == reachable, "round trip");
        var common = p.Scenes().First(t => t.name == "Архив");
        var links = graph.entries[common];
        Expect(links.Count == 2 && links.All(l => l.Anchored), "two incoming");
        common.anchorName = "Тест";
        common.anchorColor = "#F0AB17";
        links[0].Anchored = false;
        Expect(!links[0].HasPair && links[1].HasPair, "individual");
        Anchors.Remove(p, common);
        Expect(!links.Any(l => l.Anchored) && old == Export.Script(p), "remove");
        links[0].Anchored = true;
        Expect(Check.Run(p, root).Any(i => i.msg.Contains("У цели нет якоря")), "missing anchor");
        Anchors.Create(p, common);
        p.chapters.First(c => c.scenes.Contains(common)).scenes.Remove(common);
        Expect(Check.Run(p, root).Any(i => i.msg.Contains("Цель якоря удалена")), "missing destination");
        Expect(Anchors.Next(Enumerable.Range(0, 26).Select(i => new Scene { anchorCode = ((char)('A' + i)).ToString() })) == "AA", "numbering");
        Expect(new Plot(demo).links.Count(l => l.HasPair) == 3, "demo");
    }
}

public partial class Studio
{
    partial class MapWindow
    {
        void SmokeAnchors(string root)
        {
            var a = graph.index.Values.First(s => s.name == "Архив");
            var inputs = graph.entries[a];
            if (inputs.Any(e => curves.ContainsKey(e)) || badges.Count(b => b.target == a) != 3)
                throw new Exception("Anchor layout");
            var b1 = badges.First(t => t.edge == inputs[0]);
            HoverBadge(new PointF(b1.bounds.X + 4, b1.bounds.Y + 4));
            if (hovered != a)
                throw new Exception("Anchor highlight");
            FollowBadge(b1);
            if (selected != a)
                throw new Exception("Anchor navigation");
            mode.SelectedIndex = 1;
            board.Refresh();
            if (curves.Count != graph.links.Count)
                throw new Exception("All links");
            mode.SelectedIndex = 2;
            board.Refresh();
            if (curves.Count != 4 || curves.Keys.Any(e => e.from != a && e.to != a))
                throw new Exception("Selected links");
            mode.SelectedIndex = 0;
            var key = a.id;
            ToggleLink(inputs[0]);
            if (graph.entries[graph.index[key]].Count(e => e.HasPair) != 1)
                throw new Exception("Toggle anchor");
            HistoryStep(true);
            a = graph.index[key];
            if (graph.entries[a].Count(e => e.HasPair) != 2)
                throw new Exception("Undo anchor");
            searchAnchor.Text = "Архив";
            if (catalog.Controls.Count != 3)
                throw new Exception("Search");
            searchAnchor.Clear();
            SelectNode(a, null);
            Fit();
            tabs.SelectedIndex = 2;
            board.Refresh();
            System.Windows.Forms.Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.Combine(root, "anchors.png"));
            }

            SelectNode(P.Scenes().First(s => s.name == "Обратная связь"), null);
            board.Refresh();
        }
    }
}
