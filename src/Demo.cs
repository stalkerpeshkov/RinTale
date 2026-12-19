using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

public static class Demo
{
    static SolidBrush Ink(string c)
    {
        return new SolidBrush(ColorTranslator.FromHtml("#" + c));
    }

    static void Paint(string path, int n, bool happy)
    {
        using (var b = new Bitmap(n < 0 ? 1280 : 540, 720))
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (n < 0)
            {
                using (var sky = new LinearGradientBrush(new Rectangle(0, 0, 1280, 720), n == -1 ? Color.FromArgb(29, 31, 74) : Color.FromArgb(30, 66, 87), n == -1 ? Color.Salmon : Color.LightSeaGreen, 90f))
                    g.FillRectangle(sky, 0, 0, 1280, 720);
                g.FillEllipse(Ink("fff0cd"), 860, 100, 148, 148);
                var rnd = new Random(20 - n);
                for (int i = 0; i < 65; i++)
                    g.FillEllipse(Brushes.White, rnd.Next(1280), rnd.Next(300), 2, 2);
                for (int layer = 0; layer < 3; layer++)
                    for (int x = -20; x < 1300; x += 78)
                    {
                        int y = rnd.Next(210, 410) + layer * 80;
                        g.FillRectangle(Ink(new[] { "424664", "292d49", "171d35" }[layer]), x, y, 80, 720 - y);
                        for (int k = y + 12; k < 650; k += 24)
                            for (int j = 10; j < 75; j += 22)
                                if (rnd.Next(5) == 0)
                                    g.FillRectangle(Ink("efbb8c"), x + j, k, 11, 13);
                    }

                for (int x = 0; x < 1300; x += 320)
                    g.FillRectangle(Ink("101526"), x, 0, 14, 720);
                g.FillRectangle(Ink("101526"), 0, 508, 1280, 24);
                g.FillPolygon(Ink("111324"), new[] { new Point(0, 570), new Point(1280, 545), new Point(1280, 720), new Point(0, 720) });
            }
            else
            {
                var dark = Ink("1c192d");
                var skin = Ink(n == 1 ? "ce8667" : "ffccac");
                var coat = Ink(new[] { "784677", "226073", "a04c43" }[n]);
                var hair = Ink(new[] { "47233e", "211e32", "843730" }[n]);
                g.FillEllipse(hair, 102, 50, 336, n == 1 ? 290 : 500);
                g.FillPolygon(coat, new[] { new Point(20, 720), new Point(55, 466), new Point(206, 391), new Point(334, 391), new Point(485, 466), new Point(520, 720) });
                g.FillRectangle(skin, 208, 300, 124, 160);
                g.FillPolygon(dark, new[] { new Point(165, 403), new Point(270, 467), new Point(375, 403), new Point(322, 720), new Point(218, 720) });
                g.FillEllipse(skin, 135, 103, 270, 282);
                g.FillPie(hair, 119, 55, 305, 223, 172, 162);
                for (int x = 189; x < 340; x += 111)
                {
                    g.FillEllipse(dark, x, 220, 42, 53);
                    g.FillEllipse(Brushes.White, x + 8, 226, 13, 14);
                    g.DrawLine(new Pen(hair, 9), x, 202, x + 41, happy ? 196 : 210);
                }

                if (n == 1)
                    for (int x = 167; x < 300; x += 111)
                        g.DrawEllipse(new Pen(dark, 6), x, 208, 88, 78);
                g.DrawArc(new Pen(dark, 6), 242, happy ? 288 : 319, 56, 34, happy ? 10 : 200, 155);
                if (n == 2)
                {
                    g.FillEllipse(Ink("e4ab59"), 101, 34, 338, 115);
                    g.FillRectangle(Ink("d98a46"), 87, 118, 366, 24);
                }
            }

            b.Save(path, ImageFormat.Png);
        }
    }

    static void Music(string path)
    {
        int rate = 22050, len = rate * 16;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write("RIFF".ToCharArray());
            w.Write(36 + len * 2);
            w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(rate);
            w.Write(rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data".ToCharArray());
            w.Write(len * 2);
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / rate, u = t % 1;
                double f = new[]
                {
                    220,
                    330,
                    440,
                    494,
                    262,
                    392,
                    523,
                    392,
                    196,
                    294,
                    392,
                    440,
                    165,
                    247,
                    330,
                    247
                }[(int)t];
                w.Write((short)(3400 * Math.Sin(Math.PI * u) * Math.Exp(-3 * u) * (Math.Sin(6.283185 * f * u) + 0.5 * Math.Sin(3.141593 * f * u))));
            }
        }
    }

    public static Project Make(string root)
    {
        var p = Project.New();
        p.name = "Частота тишины";
        p.author = "RinTale";
        p.chapters.Clear();
        var dir = Directory.CreateDirectory(Path.Combine(root, "assets")).FullName;
        foreach (var d in Store.Dirs)
            Directory.CreateDirectory(Path.Combine(dir, d));
        Func<string, int, bool, Asset> art = (name, n, h) =>
        {
            var a = new Asset
            {
                name = name,
                category = Store.Cats[n < 0 ? 0 : 1]
            };
            a.file = "assets/" + Store.Dirs[n < 0 ? 0 : 1] + "/" + a.id + ".png";
            Paint(Path.Combine(root, a.file), n, h);
            p.assets.Add(a);
            return a;
        };
        var bg = art("Радиостудия · вечер", -1, false);
        var night = art("Аппаратная · ночь", -2, false);
        var music = new Asset
        {
            name = "Пустой эфир",
            category = "Музыка"
        };
        music.file = "assets/music/" + music.id + ".wav";
        Music(Path.Combine(root, music.file));
        p.assets.Add(music);
        foreach (string name in new[]
        {
            "Ася",
            "Марк",
            "Лида"
        }

        )
        {
            var a = new Actor
            {
                name = name,
                color = new[]
                {
                    "#dab4ff",
                    "#75e3ea",
                    "#ffba80"
                }[p.actors.Count]
            };
            foreach (string face in new[]
            {
                "Серьёзно",
                "Улыбка"
            }

            )
                a.sprites.Add(new Sprite { name = face, image = art(name + " · " + face, p.actors.Count, face == "Улыбка").id });
            a.portrait = a.sprites[0].image;
            p.actors.Add(a);
        }

        var c1 = new Chapter
        {
            name = "01   Ночной эфир"
        };
        var c2 = new Chapter
        {
            name = "02   Улика"
        };
        var end = new Chapter
        {
            name = "Концовки",
            endings = true
        };
        p.chapters.AddRange(new[] { c1, c2, end });
        var scenes = new[]
        {
            "Мёртвая волна",
            "Пульт",
            "Свидетельница",
            "Архив",
            "Обратная связь",
            "Ложный след",
            "Прямой эфир",
            "Чужой голос"
        }.Select(x => new Scene { name = x }).ToArray();
        p.start = scenes[0].id;
        string[] lines =
        {
            "0В полночь город услышал голос пропавшего диктора.|1Семь секунд. А потом опять тишина.|0На ленте он просил выключить передатчик.|1Ты узнала его?|0Это мой отец, Марк. Я узнала бы его даже сквозь помехи.",
            "1На пульте нет отпечатков.|0Смотри, таймер включён.|1Его поставили вчера, до исчезновения.|0Значит, это запись.|1Или кто-то хочет, чтобы мы так думали.",
            "2Я видела его у архива в десять.|0Он был один?|2Нёс коробку с зелёной наклейкой.|0Такие ставили на аварийные записи.|2Он оставил ключ у меня.",
            "0Зелёная коробка пуста.|1Под крышкой что-то есть.|0Расписание испытаний. Сегодня полночь.|1А внизу номер телефона.|0Это номер резервной студии.",
            "2Мне велели молчать до конца проверки.|0На часах уже пять минут первого.|2Он всё ещё там, за стеклом.|0Тогда давай спросим его сами.|2Можно вывести звонок в эфир.",
            "1Я отключил питание.|0Голос исчез, но вместе с ним и сигнал маяка.|1Мы потеряли единственную ниточку.|0Завтра придётся начать сначала.",
            "0Папа, ты меня слышишь?|2На резервной линии загорелась лампа.|0Он ответил тремя короткими гудками. Наш старый код.|2Город узнал, что испытания прошли успешно.",
            "0Я прослушала плёнку задом наперёд.|1Слышишь щелчок перед каждой фразой?|0Кто-то склеил слова из старых выпусков.|1За стеклом стоял магнитофон. Поиски продолжаются."
        };
        for (int i = 0; i < 8; i++)
        {
            var s = scenes[i];
            (i < 3 ? c1 : i < 5 ? c2 : end).scenes.Add(s);
            var es = s.events;
            es.Add(new Ev { kind = "Фон", asset = i % 2 == 0 ? bg.id : night.id, transition = "Растворение" });
            if (i == 0)
                es.Add(new Ev { kind = "Музыка", asset = music.id });
            int j = i == 2 || i == 4 || i == 6 ? 2 : 1;
            foreach (int k in new[]
            {
                0,
                j
            }

            )
            {
                var a = p.actors[k];
                es.Add(new Ev { kind = "Показать", actor = a.id, sprite = a.sprites[i == 6 ? 1 : 0].id, pos = k == 0 ? "Слева" : "Справа" });
            }

            foreach (var t in lines[i].Split('|'))
                es.Add(new Ev { actor = p.actors[t[0] - '0'].id, name = t.Substring(1) });
            if (i == 0 || i == 3)
                es.Add(new Ev { kind = "Выбор", options = { new Choice { text = i == 0 ? "Проверить пульт" : "Позвонить в студию", target = scenes[i + 1].id }, new Choice { text = i == 0 ? "Найти Лиду" : "Выключить передатчик", target = scenes[i + 2].id } } });
            else if (i == 4)
                es.Add(new Ev { kind = "Выбор", options = { new Choice { text = "Подключить микрофон", target = scenes[6].id }, new Choice { text = "Изучить запись", target = scenes[7].id } } });
            else if (i < 5)
                es.Add(new Ev { kind = "Переход", target = scenes[3].id });
            else
                es.Add(new Ev { kind = "Конец" });
        }

        var trust = new StoryVar
        {
            name = "Доверие Лиды",
            type = "Отношения",
            actor = p.actors[2].id
        };
        var key = new StoryVar
        {
            name = "Ключ от архива",
            type = "Флаг",
            initial = "Нет"
        };
        var clue = new StoryVar
        {
            name = "Источник улики",
            type = "Текст",
            initial = "Неизвестен"
        };
        p.variables.AddRange(new[] { trust, key, clue });
        var first = scenes[0].events.Last().options;
        first[0].effects.Add(new Rule { variable = clue.id, op = "=", value = "Таймер" });
        first[1].effects.Add(new Rule { variable = trust.id, op = "+=", value = "2" });
        first[1].effects.Add(new Rule { variable = clue.id, op = "=", value = "Лида" });
        scenes[2].events.Insert(scenes[2].events.Count - 1, new Ev { kind = "Переменные", effects = { new Rule { variable = key.id, op = "=", value = "Да" } } });
        var live = scenes[4].events.Last().options[0];
        live.gate.tests.Add(new Rule { variable = trust.id, op = ">=", value = "2" });
        live.gate.tests.Add(new Rule { variable = key.id, value = "Да" });
        scenes[5].ending = "Плохая";
        scenes[6].ending = "Хорошая";
        scenes[7].ending = "Нейтральная";
        scenes[6].gate.tests.Add(new Rule { variable = clue.id, value = "Лида" });
        scenes[6].otherwise = scenes[7].id;
        Anchors.Create(p, scenes[3]);
        Anchors.Create(p, scenes[5]);
        scenes[1].events.Last().viaAnchor = true;
        scenes[2].events.Last().viaAnchor = true;
        scenes[3].events.Last().options[1].viaAnchor = true;
        p.screens = Design.Create(p);
        Store.Save(p, root, false);
        return p;
    }
}
