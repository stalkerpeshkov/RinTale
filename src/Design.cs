using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Drawing;

public class Layer : Item
{
    public string type = "Текст", action = "", image = "", font = "", sound = "", hoverSound = "", unlock = "", description = "", align = "Слева", anchor = "Слева сверху", animation = "Нет";
    public string color = "#FFFFFF", fill = "#342D51", hover = "#7554CB", down = "#4F3792", disabled = "#494856", outline = "#958BB8";
    public int x = 100, y = 100, w = 480, h = 84, size = 34, radius = 12, stroke = 0, opacity = 100, pad = 14, seconds = 18, columns = 3, rows = 2;
    public bool visible = true, active = true;
    public Rectangle Bounds()
    {
        return new Rectangle(x, y, w, h);
    }

    public void Resize(int width, int height)
    {
        if (anchor.Contains("справа") || anchor.StartsWith("Справа"))
            x += w - width;
        if (anchor.Contains("снизу"))
            y += h - height;
        if (anchor == "Центр")
        {
            x += (w - width) / 2;
            y += (h - height) / 2;
        }

        w = width;
        h = height;
    }

    public IEnumerable<string> Media()
    {
        return new[]
        {
            image,
            font,
            sound,
            hoverSound
        }.Where(k => k != "");
    }

    public override string ToString()
    {
        return (visible ? "" : "○  ") + type + "   " + name.Split('\n')[0].Trim();
    }
}

public class LayoutScreen : Item
{
    public string key = "", theme = "Минимализм", background = "#171628", picture = "", music = "";
    public int shade = 45;
    public List<Layer> layers = new List<Layer>();
    public IEnumerable<string> Media()
    {
        return layers.SelectMany(t => t.Media()).Concat(new[] { picture, music }).Where(k => k != "");
    }
}

public static class Design
{
    public static string[] Keys =
    {
        "main_menu",
        "pause_menu",
        "preferences",
        "save",
        "load",
        "gallery",
        "player",
        "awards",
        "help",
        "about",
        "credits",
        "say",
        "choice",
        "history",
        "quick_menu"
    };
    public static string[] Names =
    {
        "Главное меню",
        "Меню паузы",
        "Настройки",
        "Сохранение",
        "Загрузка",
        "Галерея",
        "Плеер",
        "Достижения",
        "Справка",
        "Об игре",
        "Титры",
        "Диалог",
        "Варианты ответа",
        "История",
        "Быстрое меню"
    };
    public static string[] Themes =
    {
        "Минимализм",
        "Классическое аниме",
        "Детектив",
        "Психологический хоррор",
        "Романтика",
        "Киберпанк",
        "Чистый холст"
    };
    public static string[] Types =
    {
        "Текст",
        "Кнопка",
        "Изображение",
        "Панель",
        "Иллюстрация",
        "Трек",
        "Награда",
        "Титры",
        "Настройки",
        "Слоты",
        "Журнал",
        "Имя",
        "Реплика",
        "Ответы"
    };
    public static string[] Actions =
    {
        "start",
        "back",
        "home",
        "exit",
        "skip",
        "auto",
        "qsave",
        "qload",
        "rollback",
        "stop",
        "none"
    };
    public static string[] ActionTitles =
    {
        "Начать игру",
        "Назад",
        "В главное меню",
        "Выйти из игры",
        "Пропустить",
        "Авточтение",
        "Быстро сохранить",
        "Быстро загрузить",
        "Откат",
        "Остановить музыку",
        "Без действия"
    };
    public static string[] Anchors =
    {
        "Слева сверху",
        "Справа сверху",
        "Слева снизу",
        "Справа снизу",
        "Центр"
    };
    public static string[] Anim =
    {
        "Нет",
        "Плавно",
        "Снизу",
        "Слева"
    };
    static string[][] Palettes =
    {
        new[]
        {
            "171625",
            "7961E8",
            "302C49",
            "FFFFFF"
        },
        new[]
        {
            "2B3155",
            "DD709C",
            "474F84",
            "FFF3EF"
        },
        new[]
        {
            "142529",
            "BA7738",
            "26464B",
            "FFEDCA"
        },
        new[]
        {
            "130F14",
            "A1293E",
            "381E26",
            "ECDDD6"
        },
        new[]
        {
            "412038",
            "B44879",
            "693556",
            "FFF2D9"
        },
        new[]
        {
            "071525",
            "035C85",
            "13354D",
            "73FFDF"
        },
        new[]
        {
            "161621",
            "624BB8",
            "323147",
            "FFFFFF"
        }
    };
    public static Layer New(string type, string title, int theme, int x, int y, int w, int h, int size)
    {
        var colors = Palettes[theme];
        var l = new Layer
        {
            type = type,
            name = title,
            x = x,
            y = y,
            w = w,
            h = h,
            size = size,
            fill = "#" + colors[2],
            color = "#" + colors[3],
            hover = "#" + colors[1],
            down = "#" + colors[0],
            align = type == "Кнопка" ? "Центр" : "Слева",
            radius = new[]
            {
                14,
                34,
                4,
                0,
                44,
                2,
                10
            }[theme]
        };
        if (type == "Кнопка")
            l.action = "back";
        return l;
    }

    public static List<LayoutScreen> Create(Project p)
    {
        var all = new List<LayoutScreen>();
        for (int i = 0; i < Keys.Length; i++)
        {
            var s = new LayoutScreen
            {
                key = Keys[i],
                name = Names[i]
            };
            all.Add(s);
            Template(p, s, 0);
        }

        return all;
    }

    public static bool Overlay(string key)
    {
        return key == "say" || key == "choice" || key == "quick_menu";
    }

    public static void Template(Project p, LayoutScreen s, int theme)
    {
        s.theme = Themes[theme];
        s.background = "#" + Palettes[theme][0];
        s.layers.Clear();
        s.picture = "";
        s.music = "";
        s.shade = 45;
        var key = s.key;
        Func<string, string, int, int, int, int, int, Layer> add = (kind, t, x, y, w, h, z) =>
        {
            var a = New(kind, t, theme, x, y, w, h, z);
            s.layers.Add(a);
            return a;
        };
        Action<string, string, int, int, int> button = (text, act, x, y, w) =>
        {
            var a = add("Кнопка", text, x, y, w, 76, 32);
            a.action = act;
        };
        if (key == "say")
        {
            var panel = add("Панель", "Диалог", 96, 764, 1728, 307, 30);
            panel.opacity = 91;
            var who = add("Имя", "Имя персонажа", 134, 778, 1590, 74, 37);
            who.color = "#DFC6FF";
            add("Реплика", "Текст реплики", 134, 850, 1620, 155, 36);
            return;
        }

        if (key == "choice")
        {
            var t = add("Ответы", "Вариант ответа", 425, 180, 1070, 690, 35);
            t.align = "Центр";
            return;
        }

        if (theme == 6)
            return;
        if (key == "quick_menu")
        {
            string[] labels =
            {
                "История",
                "Сохранить",
                "Загрузить",
                "Авто",
                "Пропуск",
                "Меню"
            };
            string[] acts =
            {
                "history",
                "qsave",
                "qload",
                "auto",
                "skip",
                "pause_menu"
            };
            for (int i = 0; i < labels.Length; i++)
            {
                var b = add("Кнопка", labels[i], 400 + 190 * i, 1012, 180, 54, 23);
                b.pad = 4;
                b.action = acts[i];
                b.opacity = 85;
            }

            return;
        }

        if (key == "main_menu" || key == "pause_menu")
        {
            bool main = key == "main_menu";
            int x = theme == 1 || theme == 4 ? 660 : theme == 5 ? 1170 : 120;
            if (main && theme != 6)
            {
                var img = p.assets.FirstOrDefault(a => a.category == "Фоны");
                if (img != null)
                    s.picture = img.id;
            }

            var line = add("Панель", "Акцент", x, 111, 106, 16, 18);
            line.fill = "#" + Palettes[theme][1];
            line.radius = 3;
            add("Текст", main ? "{название}" : "Пауза", x - 14, 141, Math.Min(1610, 1920 - x), 125, theme == 5 ? 68 : 76);
            string[] acts = main ? new[]
            {
                "start",
                "load",
                "preferences",
                "gallery",
                "player",
                "awards",
                "help",
                "about",
                "credits",
                "exit"
            }

            : new[]
            {
                "back",
                "save",
                "load",
                "preferences",
                "history",
                "help",
                "home",
                "exit"
            };
            for (int i = 0; i < acts.Length; i++)
            {
                var k = acts[i];
                string label = k == "start" ? "Начать" : k == "back" ? "Продолжить" : k == "exit" ? "Выход" : k == "home" ? "Главное меню" : Names[Array.IndexOf(Keys, k)];
                button(label, k, x + (i / 5) * 322, 338 + (i % 5) * 108, 302);
                if (i == 0)
                {
                    s.layers.Last().fill = "#" + Palettes[theme][1];
                    s.layers.Last().hover = "#" + Palettes[theme][2];
                }
            }

            add("Текст", "{автор}    /    {версия}", x, 940, 740, 64, 25);
            return;
        }

        add("Текст", s.name, 104, 56, 1650, 120, 64);
        button("Назад", "back", 118, 936, 302);
        if (key == "preferences")
            add("Настройки", "Параметры игры", 126, 188, 1640, 720, 34);
        if (key == "save" || key == "load")
            add("Слоты", "Слоты и страницы", 126, 196, 1668, 706, 29);
        if (key == "history")
            add("Журнал", "История реплик", 126, 200, 1650, 700, 33);
        if (key == "help")
            add("Текст", "Пробел или щелчок мыши     •     Следующая реплика\n\nEsc или правая кнопка мыши     •     Меню паузы\n\nКолесо вверх     •     Вернуться к предыдущей реплике\n\nCtrl     •     Пропуск прочитанного текста\n\nH     •     Скрыть интерфейс", 125, 215, 1660, 646, 38);
        if (key == "about")
            add("Текст", "{название}\n\nАвтор     {автор}\nВерсия     {версия}\n\nСоздано в RinTale на движке Ren’Py.", 125, 205, 1600, 680, 42);
        if (key == "credits")
        {
            var c = add("Титры", "{название}\n\nАвтор\n{автор}\n\nМузыка и иллюстрации\n{автор}\n\nСпасибо за игру!", 280, 175, 1360, 715, 44);
            c.align = "Центр";
        }

        if (key == "player")
        {
            int i = 0;
            foreach (var a in p.assets.Where(a => a.category == "Музыка").Take(7))
            {
                var t = add("Трек", a.name, 132, 210 + i++ * 95, 1320, 83, 32);
                t.image = a.id;
            }

            button("Остановить", "stop", 490, 936, 340);
        }

        if (key == "gallery")
        {
            int i = 0;
            foreach (var a in p.assets.Where(a => a.category == "Иллюстрации" || a.category == "Фоны").Take(6))
            {
                var g = add("Иллюстрация", a.name, 130 + (i % 3) * 555, 196 + (i / 3) * 352, 530, 316, 28);
                g.image = a.id;
                i++;
            }
        }

        if (key == "awards")
        {
            int i = 0;
            foreach (var e in p.Scenes().Where(t => t.events.Any(a => a.kind == "Конец")).Take(5))
            {
                var g = add("Награда", e.name, 128, 200 + i++ * 134, 1580, 114, 32);
                g.unlock = e.id;
                g.description = "Открыта концовка «" + e.name + "»";
            }
        }
    }

    public static string Text(Project p, string t)
    {
        return t.Replace("{название}", p.name).Replace("{автор}", p.author).Replace("{версия}", p.version);
    }

    public static void Validate(Project p)
    {
        if (p.screens == null || Keys.Any(k => p.screens.Count(s => s.key == k) != 1) || p.screens.Select(s => s.key).Distinct().Count() != p.screens.Count)
            throw new Exception("Повреждён список экранов");
        foreach (var s in p.screens)
        {
            if ((!Keys.Contains(s.key) && s.key != "ui_" + s.id) || !Themes.Contains(s.theme) || !Hex(s.background) || s.shade < 0 || s.shade > 100)
                throw new Exception("Параметры экрана повреждены");
            foreach (var a in s.layers)
            {
                if (!Types.Contains(a.type) || !Anim.Contains(a.animation) || !Anchors.Contains(a.anchor) || a.x < 0 || a.y < 0 || a.w < 16 || a.h < 16 || a.w > 1920 || a.h > 1080 || a.x > 1920 - a.w || a.y > 1080 - a.h || a.size < 8 || a.size > 200 || a.opacity < 0 || a.opacity > 100 || a.radius < 0 || a.radius > 250 || a.stroke < 0 || a.stroke > 30 || a.pad < 0 || a.pad > 100 || a.seconds < 1 || a.seconds > 600 || a.columns < 1 || a.columns > 6 || a.rows < 1 || a.rows > 5 || !new[]
                {
                    a.fill,
                    a.color,
                    a.hover,
                    a.down,
                    a.disabled,
                    a.outline
                }.All(Hex))
                    throw new Exception("Неверные свойства слоя " + a.name);
            }
        }
    }

    static bool Hex(string s)
    {
        return s != null && Regex.IsMatch(s, @"^#[a-fA-F0-9]{6}\z");
    }

    public static void CheckLinks(Project p, Action<string> error)
    {
        Func<string, string, bool> valid = (key, kind) => key == "" || p.assets.Any(t => t.id == key && Store.Valid(kind, t.file));
        foreach (var s in p.screens)
        {
            Action<string> bad = m => error(s.name + " / " + m);
            if (!valid(s.picture, "Фоны") || !valid(s.music, "Музыка"))
                bad("Проверьте фон или музыку");
            var layers = s.layers.Where(a => a.visible);
            if (s.key == "say" && layers.Count(a => a.type == "Реплика") != 1)
                bad("Нужен один слой реплики");
            if (s.key == "choice" && layers.Count(a => a.type == "Ответы") != 1)
                bad("Нужен один слой ответов");
            if (s.key == "main_menu" && !layers.Any(a => a.type == "Кнопка" && a.active && a.action == "start" && a.unlock == "" && a.opacity > 0))
                bad("Добавьте активную кнопку начала игры");
            foreach (var a in layers)
            {
                if (a.type == "Слоты" && (a.h < 78 + a.rows * (a.size * 2 + 50) || a.w < a.columns * 120))
                    bad("Увеличьте размер области слотов");
                if (a.type == "Кнопка" && !Actions.Contains(a.action) && !p.screens.Any(t => t.key == a.action && !Overlay(t.key)))
                    bad("Не задан переход · " + a.name);
                if (a.unlock != "" && !p.Scenes().Any(x => x.id == a.unlock))
                    bad("Не найдена сцена открытия · " + a.name);
                if (!valid(a.image, a.type == "Трек" ? "Музыка" : "Фоны") || !valid(a.sound, "Музыка") || !valid(a.hoverSound, "Музыка") || !valid(a.font, "Шрифты") || (a.image == "" && new[]
                {
                    "Иллюстрация",
                    "Изображение",
                    "Трек"
                }.Contains(a.type)))
                    bad("Проверьте ресурсы · " + a.name);
            }
        }
    }
}
