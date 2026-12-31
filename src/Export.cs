using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Text.RegularExpressions;

public static partial class Export
{
    public static string Q(string s)
    {
        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n").Replace("[", "[[").Replace("{", "{{") + "\"";
    }

    static string N(double v)
    {
        return v.ToString("0.0###", CultureInfo.InvariantCulture);
    }

    public static string Script(Project p, StringBuilder map = null, Dictionary<int,string> events = null)
    {
        var b = new StringBuilder();
        int number = 1;
        Action<string> l = x => { b.AppendLine(x); number += 1 + x.Count(c => c == '\n'); };
        if (map != null) map.AppendLine("Строки game/script.rpy    |    Сцена    |    № события    |    Тип");
        Func<string, string> file = id => Q(p.assets.First(a => a.id == id).file);
        l("define config.name = " + Q(p.name));
        l("define config.version = " + Q(p.version));
        l("define config.screen_width = " + p.width);
        l("define config.screen_height = " + p.height);
        l("define config.save_directory = " + Q("VNStudio-" + p.id));
        l("define config.window = \"auto\"");
        l("style default:\n    size " + Math.Max(14, p.height / 30));
        // Standalone exports don't call gui.init(), which normally registers the menu entry point.
        l("init 500 python:\n    if \"main_menu\" not in layout.provided:\n        layout.screen_main_menu()");
        l(ScreenExport.Build(p, null));
        bool dim=p.Scenes().Any(sc=>sc.dim),weather=p.Scenes().Any(sc=>sc.weather!="Нет"),camera=p.Scenes().Any(sc=>sc.shake||sc.cameraZoom>100);
        if(dim)l("default rt_speaker = \"\"");
        if(weather)Weather(l,p);
        foreach (var a in p.actors)
        {
            l("define c" + a.id + " = Character(" + Q(a.name) + ", color=" + Q(a.color) + ")");
            foreach (var sp in a.sprites)
            {
                string image="Transform(" + file(sp.image) + ", xysize=(" + p.width / 2 + ", " + p.height * 9 / 10 + "), fit=\"contain\")";
                if(dim)image="ConditionSwitch("+Q("rt_speaker and rt_speaker != '"+a.id+"'")+", Transform("+image+", matrixcolor=TintMatrix('#949494')), True, "+image+")";
                l("image a"+a.id+" "+sp.id+" = "+image);
            }
        }

        foreach (var a in p.assets.Where(a => Store.Valid("Фоны", a.file)))
            l("image bg " + a.id + " = Transform(" + file(a.id) + ", xysize=(" + p.width + ", " + p.height + "), fit=\"cover\")");
        foreach (var v in p.variables)
            l("default vn_" + v.id + " = " + v.Literal(v.initial));
        l("label start:\n    jump " + Story.Target(p, p.start));
        foreach (var s in p.Scenes())
        {
            if (s.gate.tests.Any())
                l("\nlabel route_" + s.id + ":\n    if " + s.gate.Code(p) + ":\n        jump s" + s.id + "\n    jump " + Story.Target(p, s.otherwise));
            l("\nlabel s" + s.id + ":");
            Action<string> line = t => l("    " + t);
            if(dim)line("$ rt_speaker = \"\"");
            if(camera)Camera(line,s,p);
            if(weather){
                line("hide screen rt_weather");
                if(s.weather!="Нет")line("show screen rt_weather("+Q(s.weather)+")");
            }
            int index = 0;
            foreach (var e in s.events)
            {
                int first = number;
                index++;
                var d = N(e.seconds);
                string who = "a" + e.actor;
                if(s.dim&&(e.kind=="Реплика"||e.kind=="Автор"||e.kind=="Фон"||e.kind=="Выбор"))
                    line("$ rt_speaker = "+Q(e.kind=="Реплика"?e.actor:""));
                switch (e.kind)
                {
                    case "Реплика":
                        if (e.asset != "")
                            line("voice " + file(e.asset));
                        line((e.anon || e.actor == "" ? "" : "c" + e.actor + " ") + Q(e.name));
                        break;
                    case "Автор":
                        line(Q(e.name));
                        break;
                    case "Фон":
                        line("scene bg " + e.asset);
                        break;
                    case "Показать":
                    case "Изменить":
                        if(e.stageX>=0||e.stageY!=100||e.sizePct!=100||e.mirror||e.moveMs>0)Pose(line,e,who);
                        else line("show " + who + " " + e.sprite + " at " + (e.pos == "Слева" ? "left" : e.pos == "Справа" ? "right" : "center"));
                        break;
                    case "Скрыть":
                        line("hide " + who);
                        break;
                    case "Музыка":
                        line(e.stop ? "stop music fadeout " + d : "play music " + file(e.asset) + (e.loop ? " loop" : " noloop") + " fadein " + d);
                        break;
                    case "Звук":
                        line("play sound " + file(e.asset));
                        break;
                    case "Пауза":
                        line("pause " + d);
                        break;
                    case "Переменные":
                        foreach (var r in e.effects)
                            line("$ " + r.Code(p, true));
                        break;
                    case "Выбор":
                        if (e.options.All(o => o.gate.tests.Any()))
                        {
                            line("if not (" + string.Join(" or ", e.options.Select(o => o.gate.Code(p))) + "):");
                            line("    jump " + Story.Target(p, e.otherwise));
                        }

                        line("menu:");
                        foreach (var c in e.options)
                        {
                            line("    " + Q(c.text) + (c.gate.tests.Any() ? " if " + c.gate.Code(p) : "") + ":");
                            foreach (var r in c.effects)
                                line("        $ " + r.Code(p, true));
                            line("        jump " + Story.Target(p, c.target));
                        }

                        break;
                    case "Переход":
                        if (e.gate.tests.Any())
                        {
                            line("if " + e.gate.Code(p) + ":");
                            line("    jump " + Story.Target(p, e.target));
                            line("jump " + Story.Target(p, e.otherwise));
                        }
                        else
                            line("jump " + Story.Target(p, e.target));
                        break;
                    case "Конец":
                        line("return");
                        break;
                }

                if (e.kind == "Фон" || e.kind == "Скрыть")
                {
                    if (e.transition == "Растворение")
                        line("with Dissolve(" + d + ")");
                    if (e.transition == "Затемнение")
                        line("with Fade(" + N(e.seconds / 2) + ", 0.0, " + N(e.seconds / 2) + ")");
                }
                if (events != null)
                    for (int n = first; n < number; n++) events[n] = e.id;
                if (map != null && number > first)
                    map.AppendLine(first + (number > first+1 ? "–" + (number-1) : "") + "    |    " +
                        s.name.Replace('\n',' ').Replace('\r',' ') + "    |    " + index + "    |    " + e.kind);
            }
        }

        return b.ToString();
    }

    public static string Write(Project p, string root, string destination = null, Dictionary<int,string> events = null)
    {
        Store.Parse(Store.Pack(p));
        var errs = Check.Run(p, root).Where(i => i.msg.StartsWith("Ошибка")).ToList();
        if (errs.Count > 0)
            throw new Exception(string.Join("\n", errs.Take(8)));
        var dir = Path.Combine(destination ?? Path.Combine(root, "export"), "Novel-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        if (Directory.Exists(dir)) throw new IOException("Каталог экспорта уже существует.");
        var game = Directory.CreateDirectory(Path.Combine(dir, "game")).FullName;
        foreach (var a in p.assets)
        {
            var dest = Path.Combine(game, a.file);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(Path.Combine(root, a.file), dest);
        }

        ScreenExport.Build(p, game);
        var map = new StringBuilder();
        File.WriteAllText(Path.Combine(game, "script.rpy"), Script(p, map, events), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "script-map.txt"), map.ToString(), Encoding.UTF8);
        return dir;
    }
}

public static class SDK
{
    public static string Python(string sdk)
    {
        return Path.Combine(sdk, @"lib\py3-windows-x86_64\python.exe");
    }

    public static string Version(string sdk)
    {
        if (!File.Exists(Python(sdk)) || !File.Exists(Path.Combine(sdk, "renpy.py")))
            return "SDK не найден";
        var file = Path.Combine(sdk, "renpy", "vc_version.py");
        return File.Exists(file) ? "Ren'Py " + Regex.Match(File.ReadAllText(file), @"version = '([\d.]+)'").Groups[1].Value : "Ren'Py";
    }

    public static Process Run(string sdk, string dir, bool lint)
    {
        if (Version(sdk) == "SDK не найден")
            throw new Exception("Укажите каталог Ren’Py в настройках.");
        var pi = new ProcessStartInfo(Python(sdk), "renpy.py \"" + dir + "\"" + (lint ? " lint \"" + Path.Combine(dir, "lint.txt") + "\"" : ""))
        {
            WorkingDirectory = sdk,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        return Process.Start(pi);
    }
}
