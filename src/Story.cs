using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

public class StoryVar : Item
{
    public string type = "Число", initial = "0", actor = "";
    public static string[] Types =
    {
        "Число",
        "Флаг",
        "Текст",
        "Отношения"
    };
    public bool Numeric()
    {
        return type == "Число" || type == "Отношения";
    }

    public string[] Ops(bool effect)
    {
        if (effect)
            return Numeric() ? new[]
            {
                "=",
                "+=",
                "-="
            }

            : new[]
            {
                "="
            };
        return Numeric() ? new[]
        {
            "==",
            "!=",
            ">",
            ">=",
            "<",
            "<="
        }

        : new[]
        {
            "==",
            "!="
        };
    }

    public bool Valid(string s)
    {
        return s != null && (Numeric() ? Regex.IsMatch(s, @"^-?[0-9]{1,12}\z") : type == "Текст" || s == "Да" || s == "Нет");
    }

    public string Literal(string s)
    {
        if (!Valid(s))
            throw new Exception("Неверное значение · " + name);
        if (Numeric())
            return long.Parse(s, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        if (type == "Флаг")
            return s == "Да" ? "True" : "False";
        return "\"" + string.Concat(s.Select(c => c < ' ' || c == '"' || c == '\\' || c == '#' || c == '[' || c == '{' ? "\\u" + ((int)c).ToString("x4") : c.ToString())) + "\"";
    }
}

public class Rule
{
    public string variable = "", op = "==", value = "";
    public bool negate;
    public StoryVar Var(Project p)
    {
        return p.variables.Find(v => v.id == variable);
    }

    public string Code(Project p, bool effect)
    {
        var v = Var(p);
        if (v == null || !v.Ops(effect).Contains(op))
            throw new Exception("Проверьте правило");
        string expr = "vn_" + v.id + " " + op + " " + v.Literal(value);
        return negate && !effect ? "not (" + expr + ")" : expr;
    }

    public string Read(Project p)
    {
        var v = Var(p);
        return (negate ? "НЕ " : "") + (v == null ? "?" : v.name) + " " + op + " " + value;
    }
}

public class Gate
{
    public bool any;
    public List<Rule> tests = new List<Rule>();
    public string Code(Project p)
    {
        return tests.Count == 0 ? "True" : "(" + string.Join(any ? " or " : " and ", tests.Select(t => t.Code(p, false))) + ")";
    }

    public string Read(Project p)
    {
        return tests.Count == 0 ? "Всегда" : string.Join(any ? " ИЛИ " : " И ", tests.Select(t => t.Read(p)));
    }
}

public static class Story
{
    public static string[] Ends =
    {
        "Обычная сцена",
        "Хорошая",
        "Плохая",
        "Нейтральная",
        "Секретная",
        "Пользовательская"
    };
    public static IEnumerable<Rule> Rules(Project p)
    {
        return p.Scenes().SelectMany(s => s.gate.tests).Concat(p.Events().SelectMany(e => e.gate.tests.Concat(e.effects).Concat(e.options.SelectMany(o => o.gate.tests.Concat(o.effects)))));
    }

    public static bool Terminal(Ev e)
    {
        return e.kind == "Выбор" || e.kind == "Переход" || e.kind == "Конец";
    }

    public static string Target(Project p, string id)
    {
        return (p.Scenes().Any(s => s.id == id && s.gate.tests.Any()) ? "route_" : "s") + id;
    }

    public static void Schema(Project p)
    {
        if (p.variables == null || p.variables.Any(v => !StoryVar.Types.Contains(v.type) || !v.Valid(v.initial)) || p.Scenes().Any(s => s.gate == null || !Ends.Contains(s.ending)) || p.Events().Any(e => e.effects == null || e.gate == null || e.options.Any(o => o.gate == null || o.effects == null)) || Rules(p).Any(r => r == null || r.variable == null || r.value == null))
            throw new Exception("Неверная структура сюжетных правил.");
    }

    public static void Validate(Project p, Action<string> error)
    {
        if (p.variables.Any(v => string.IsNullOrWhiteSpace(v.name)) || p.variables.GroupBy(v => v.name, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            error("Названия переменных должны быть уникальны и непусты");
        foreach (var v in p.variables)
            if (v.type == "Отношения" && !p.actors.Any(a => a.id == v.actor))
                error("Выберите персонажа для переменной «" + v.name + "»");
    }

    public static void ValidateRows(Project p, IEnumerable<Rule> rows, bool change, Action<string> error)
    {
        foreach (var r in rows)
        {
            var v = r.Var(p);
            if (v == null || !v.Ops(change).Contains(r.op) || !v.Valid(r.value))
                error("Проверьте " + (change ? "изменение" : "условие") + " · " + r.Read(p));
        }
    }

    public static void SceneCheck(Project p, Scene sc, Dictionary<string, Scene> all, Action<string> error)
    {
        ValidateRows(p, sc.gate.tests, false, error);
        var visited = new HashSet<string>();
        var s = sc;
        while (s.gate.tests.Any())
        {
            if (!visited.Add(s.id))
            {
                error("Цикл запасных переходов");
                break;
            }

            if (!all.TryGetValue(s.otherwise, out s))
            {
                error("Не задана сцена при невыполнении условий входа");
                break;
            }
        }

        if (sc.ending != Ends[0] && (!sc.events.Any() || sc.events.Last().kind != "Конец"))
            error("Последнее событие концовки должно быть «Конец»");
    }

    public static void EventCheck(Project p, Ev e, Dictionary<string, Scene> all, Action<string> error)
    {
        if (e.kind == "Переменные")
        {
            if (e.effects.Count == 0)
                error("Добавьте изменение переменной");
            ValidateRows(p, e.effects, true, error);
        }

        if (e.kind == "Переход" && e.gate.tests.Any())
        {
            ValidateRows(p, e.gate.tests, false, error);
            if (!all.ContainsKey(e.otherwise))
                error("Укажите переход «Иначе»");
        }

        if (e.kind == "Выбор")
        {
            foreach (var o in e.options)
            {
                ValidateRows(p, o.gate.tests, false, error);
                ValidateRows(p, o.effects, true, error);
            }

            if (e.options.All(o => o.gate.tests.Any()) && !all.ContainsKey(e.otherwise))
                error("Все ответы условные. Нужна запасная сцена или безусловный ответ");
        }
    }
}

public class RunStory
{
    public Project p;
    public Dictionary<string, string> values;
    public List<string> log = new List<string>();
    public Scene current;
    public List<Choice> choices;
    public string next;
    public RunStory(Project project)
    {
        p = project;
        values = p.variables.ToDictionary(v => v.id, v => v.initial);
    }

    public bool Allowed(Gate gate)
    {
        Func<Rule, bool> pass = r =>
        {
            var v = r.Var(p);
            string s = values[v.id];
            int cmp = v.Numeric() ? decimal.Parse(s, CultureInfo.InvariantCulture).CompareTo(decimal.Parse(r.value, CultureInfo.InvariantCulture)) : string.CompareOrdinal(s, r.value);
            bool ok = r.op == "==" ? cmp == 0 : r.op == "!=" ? cmp != 0 : r.op == ">" ? cmp > 0 : r.op == "<" ? cmp < 0 : r.op == ">=" ? cmp >= 0 : cmp <= 0;
            return ok != r.negate;
        };
        return !gate.tests.Any() || (gate.any ? gate.tests.Any(pass) : gate.tests.All(pass));
    }

    public void Apply(IEnumerable<Rule> rows)
    {
        foreach (var r in rows)
        {
            var v = r.Var(p);
            var old = values[v.id];
            string result = r.value;
            if (v.Numeric())
                result = ((r.op == "=" ? 0 : decimal.Parse(old, CultureInfo.InvariantCulture)) + (r.op == "-=" ? -1 : 1) * decimal.Parse(r.value, CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
            values[v.id] = result;
            log.Add("    " + v.name + "   " + old + " → " + result);
        }
    }

    public void Enter(string id)
    {
        current = p.Scenes().First(s => s.id == id);
        choices = new List<Choice>();
        next = "";
        if (!Allowed(current.gate))
        {
            log.Add("Закрыто · " + current.name + "   /   " + current.gate.Read(p));
            next = current.otherwise;
            return;
        }

        log.Add("◆  " + current.name);
        foreach (var e in current.events)
        {
            if (e.kind == "Переменные")
                Apply(e.effects);
            if (e.kind == "Переход")
                next = Allowed(e.gate) ? e.target : e.otherwise;
            if (e.kind == "Выбор")
            {
                foreach (var o in e.options)
                    if (Allowed(o.gate))
                        choices.Add(o);
                    else
                        log.Add("    Скрыто · " + o.text + "   /   " + o.gate.Read(p));
                if (!choices.Any())
                    next = e.otherwise;
            }

            if (e.kind == "Конец")
                log.Add("Финал · " + (current.ending == Story.Ends[0] ? current.name : current.ending));
        }
    }

    public void Choose(Choice c)
    {
        if (!choices.Contains(c))
            throw new Exception("Ответ недоступен");
        log.Add("  → " + c.text);
        Apply(c.effects);
        Enter(c.target);
    }
}
