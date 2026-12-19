using System;
using System.Linq;
using System.IO;

public static class StoryTests
{
    static void Expect(bool b, string name)
    {
        if (!b)
            throw new Exception("Story: " + name);
    }

    static bool Bad(Project p, string root)
    {
        return Check.Run(p, root).Any(i => i.msg.StartsWith("Ошибка"));
    }

    public static void Run(Project project, string root)
    {
        var oldPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "src", "legacy021.vnproj");
        var old = Store.Parse(File.ReadAllText(oldPath));
        Expect(old.schema == 5 && old.screens.Count == 15 && !old.variables.Any() && old.Events().Count(x => x.kind == "Реплика") == 37, "0.2.1");
        var backup = Path.Combine(root, "migration-test");
        Store.Save(old, backup, false);
        var reopened = Store.Parse(File.ReadAllText(Path.Combine(backup, "project.vnproj")));
        Expect(Store.Pack(old) == Store.Pack(reopened), "reopen migrated 0.2.1");
        var p = Store.Parse(Store.Pack(project));
        var ends = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
                for (int k = 0; k < 2; k++)
                {
                    var r = new RunStory(p);
                    r.Enter(p.start);
                    r.Choose(r.choices[i]);
                    r.Enter(r.next);
                    r.Choose(r.choices[j]);
                    if (j == 0)
                    {
                        Expect(r.choices.Count == i + 1, "visible options");
                        r.Choose(r.choices[Math.Min(k, i)]);
                    }

                    Expect(r.next == "" && !r.choices.Any(), "terminal");
                    ends.Add(r.current.ending);
                }

        Expect(ends.SetEquals(new[] { "Хорошая", "Плохая", "Нейтральная" }), "real endings");
        var sim = new RunStory(p);
        sim.Enter(p.Scenes().First(x => x.ending == "Хорошая").id);
        Expect(sim.next != "", "closed ending");
        var v = p.variables[0];
        var g = new Gate
        {
            any = true,
            tests =
            {
                new Rule
                {
                    variable = v.id,
                    op = ">",
                    value = "1"
                },
                new Rule
                {
                    variable = v.id,
                    op = "==",
                    value = "0"
                }
            }
        };
        Expect(sim.Allowed(g), "or");
        g.any = false;
        Expect(!sim.Allowed(g), "and");
        g.tests[0].negate = true;
        Expect(sim.Allowed(g), "not");
        var jump = p.Events().First(t => t.kind == "Переход");
        jump.gate = g;
        jump.otherwise = p.Scenes().Last().id;
        Expect(Export.Script(p).Contains("if (not ("), "conditional jump");
        var text = p.variables[2];
        text.initial = "\"\\\n[имя]{#";
        Expect(!text.Literal(text.initial).Contains("\n"), "string literal");
        var c = p.Events().First(t => t.kind == "Выбор");
        foreach (var o in c.options)
            o.gate = g;
        Expect(Bad(p, root), "no options");
        c.otherwise = jump.otherwise;
        Expect(!Bad(p, root), "fallback");
        Expect(Export.Script(p).Contains("if not (("), "fallback export");
        g.tests[0].op = "exec";
        Expect(Bad(p, root), "bad operator");
        g.tests[0].op = ">";
        var end = p.Scenes().Last();
        end.gate = g;
        end.otherwise = end.id;
        Expect(Bad(p, root), "cycle");
        p.variables.Remove(v);
        Expect(Bad(p, root), "lost variable");
    }
}
