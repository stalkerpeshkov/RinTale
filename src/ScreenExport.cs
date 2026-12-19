using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Collections.Generic;

public static class Shape
{
    public static GraphicsPath Box(RectangleF r, float rad)
    {
        var b = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d < 1)
            b.AddRectangle(r);
        else
        {
            b.AddArc(r.Left, r.Top, d, d, 180, 90);
            b.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            b.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            b.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            b.CloseFigure();
        }

        return b;
    }

    public static void Paint(Graphics g, RectangleF rect, Layer a, Color fill, float zoom)
    {
        using (var path = Box(rect, a.radius * zoom))
        using (var brush = new SolidBrush(fill))
        {
            g.FillPath(brush, path);
            if (a.stroke > 0)
                using (var pen = new Pen(ColorTranslator.FromHtml(a.outline), a.stroke * zoom)
                {
                    Alignment = PenAlignment.Inset
                }

                )
                    g.DrawPath(pen, path);
        }
    }
}

public class ScreenExport
{
    Project p;
    string game;
    StringBuilder b = new StringBuilder();
    HashSet<string> done = new HashSet<string>();
    public static string Build(Project p, string game)
    {
        var gen = new ScreenExport
        {
            p = p,
            game = game
        };
        gen.Generate();
        return gen.b.ToString();
    }

    void L(string s)
    {
        b.AppendLine(s);
    }

    int X(int x)
    {
        return (int)Math.Round(p.width * x / 1920.0);
    }

    int Y(int y)
    {
        return (int)Math.Round(p.height * y / 1080.0);
    }

    int Z(int z)
    {
        return Math.Max(1, Math.Min(X(z), Y(z)));
    }

    string Q(string v)
    {
        return Export.Q(v);
    }

    string FileRef(string id)
    {
        return Q(p.assets.First(a => a.id == id).file);
    }

    string Background(Layer a, string col, int height)
    {
        if (a.radius == 0 && a.stroke == 0)
            return "Solid(" + Q(col) + ")";
        int width = Math.Max(1, X(a.w));
        height = Math.Max(1, height);
        string name = "ui/b" + width + "_" + height + "_" + col.Substring(1) + "_" + a.radius + "_" + a.stroke + "_" + a.outline.Substring(1) + ".png";
        if (game != null && done.Add(name))
        {
            Directory.CreateDirectory(Path.Combine(game, "ui"));
            using (var img = new Bitmap(width, height))
            using (var g = Graphics.FromImage(img))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Shape.Paint(g, new RectangleF(0, 0, width, height), a, ColorTranslator.FromHtml(col), Math.Min(p.width / 1920f, p.height / 1080f));
                img.Save(Path.Combine(game, name), ImageFormat.Png);
            }
        }

        return Q(name);
    }

    string Command(string act)
    {
        switch (act)
        {
            case "start":
                return "Start()";
            case "back":
                return "Return()";
            case "home":
                return "MainMenu()";
            case "exit":
                return "Quit()";
            case "skip":
                return "Skip()";
            case "auto":
                return "Preference(\"auto-forward\", \"toggle\")";
            case "qsave":
                return "QuickSave()";
            case "qload":
                return "QuickLoad()";
            case "rollback":
                return "Rollback()";
            case "stop":
                return "Stop(\"music\")";
            case "none":
                return "NullAction()";
            default:
                return "ShowMenu(" + Q(act) + ")";
        }
    }

    void Generate()
    {
        L(@"define config.game_menu_action = ShowMenu(""pause_menu"")
define config.overlay_screens += [ ""quick_menu"" ]
define config.history_length = 250
define config.thumbnail_width = " + X(320) + @"
define config.thumbnail_height = " + Y(180) + @"
transform vn_entry(alpha_value):
    alpha alpha_value

transform vn_fade(alpha_value):
    alpha 0.0
    linear 0.25 alpha alpha_value

transform vn_from_bottom(alpha_value):
    alpha alpha_value
    yoffset 48
    ease 0.3 yoffset 0

transform vn_from_left(alpha_value):
    alpha alpha_value
    xoffset -60
    ease 0.3 xoffset 0

transform vn_roll(duration, distance):
    yoffset distance
    linear duration yoffset -distance

screen vn_picture(src):
    modal True
    zorder 180
    add Solid(""#090914fa"")
    add src xysize (config.screen_width, config.screen_height) fit ""contain"" align (0.5, 0.5)
    button:
        xfill True
        yfill True
        background None
        action Hide(""vn_picture"")
    key ""game_menu"" action Hide(""vn_picture"")

screen confirm(message, yes_action, no_action):
    modal True
    zorder 210
    add Solid(""#080811cc"")
    frame:
        align (0.5, 0.5)
        xmaximum " + X(1340) + @"
        padding (34, 30)
        background Solid(""#27263b"")
        vbox:
            spacing 20
            text message color ""#ffffff""
            hbox:
                spacing 50
                textbutton ""Да"" action yes_action text_color ""#cfbaff""
                textbutton ""Нет"" action no_action text_color ""#ffffff""
    key ""game_menu"" action no_action
");
        var main = p.screens.First(s => s.key == "main_menu");
        if (main.music != "")
            L("define config.main_menu_music = " + FileRef(main.music));
        foreach (var s in p.screens)
        {
            string k = s.key;
            bool overlay = Design.Overlay(k);
            L("screen " + k + (k == "say" ? "(who, what)" : k == "choice" ? "(items)" : "()") + ":");
            L("    default vn_press = \"\"");
            if (!overlay)
            {
                L("    tag menu");
                if (k != "main_menu")
                    L("    key \"game_menu\" action Return()");
                if (k != "main_menu" && s.music != "")
                {
                    L("    on \"show\" action Play(\"music\", " + FileRef(s.music) + ", loop=True)");
                    L("    on \"replace\" action Play(\"music\", " + FileRef(s.music) + ", loop=True)");
                }

                L("    add Solid(" + Q(s.background) + ")");
                if (s.picture != "")
                {
                    L("    add " + FileRef(s.picture) + " xysize (config.screen_width, config.screen_height) fit \"cover\"");
                    L("    add Solid(" + Q(s.background + ((int)(s.shade * 2.55)).ToString("X2")) + ")");
                }
            }

            if (k == "say")
                L("    window:\n        id \"window\"\n        background None\n        padding (0, 0)\n        xfill True\n        yfill True\n        fixed:");
            if (k == "quick_menu")
                L("    zorder 100\n    if not main_menu and not _in_replay:\n        fixed:");
            string tab = k == "say" || k == "quick_menu" ? "            " : "    ";
            L(tab + "null");
            foreach (var a in s.layers.Where(t => t.visible))
                Emit(a, tab, k);
            L("");
        }
    }

    void Emit(Layer a, string tab, string k)
    {
        int w = X(a.w), h = Y(a.h), z = Z(a.size), pad = a.pad == 0 ? 0 : Z(a.pad);
        string txt = Q(Design.Text(p, a.name)), col = Q(a.color);
        string font = a.font == "" ? "" : " font " + FileRef(a.font);
        string props = " size " + z + " color " + col + font;
        string align = a.align == "Центр" ? "0.5" : a.align == "Справа" ? "1.0" : "0.0";
        string alpha = (a.opacity / 100.0).ToString("0.00", CultureInfo.InvariantCulture);
        string ok = a.unlock == "" ? "True" : "renpy.seen_label(" + Q("s" + a.unlock) + ")";
        Action<string> line = t => L(tab + t);
        if (a.type == "Имя")
        {
            line("if who is not None:");
            tab += "    ";
        }

        line("fixed:");
        tab += "    ";
        line("pos (" + X(a.x) + ", " + Y(a.y) + ")");
        line("xysize (" + w + ", " + h + ")");
        string effect;
        switch (a.animation)
        {
            case "Нет":
                effect = "vn_entry";
                break;
            case "Плавно":
                effect = "vn_fade";
                break;
            case "Снизу":
                effect = "vn_from_bottom";
                break;
            case "Слева":
                effect = "vn_from_left";
                break;
            default:
                throw new InvalidDataException("Неизвестная анимация " + a.animation);
        }

        line("at " + effect + "(" + alpha + ")");
        string size = " xysize (" + w + ", " + h + ")", inside = " xpos " + pad + " xmaximum " + Math.Max(1, w - 2 * pad);
        string tstyle = " text_size " + z + " text_color " + col + (a.font == "" ? "" : " text_font " + FileRef(a.font)) + " text_xalign " + align + " text_yalign 0.5";
        string snd = (a.sound != "" ? " activate_sound " + FileRef(a.sound) : "") + (a.hoverSound != "" ? " hover_sound " + FileRef(a.hoverSound) : "");
        switch (a.type)
        {
            case "Панель":
                line("add " + Background(a, a.fill, h) + size);
                break;
            case "Имя":
            case "Реплика":
            case "Текст":
                var text = a.type == "Имя" ? "who id \"who\"" : a.type == "Реплика" ? "what id \"what\"" : txt;
                line("text " + text + props + " align (" + align + ", 0.5) textalign " + align + " xmaximum " + Math.Max(1, w - 2 * pad) + " xoffset " + (align == "0.5" ? 0 : align == "1.0" ? -pad : pad));
                break;
            case "Изображение":
                line("add " + FileRef(a.image) + size + " fit \"contain\" align (0.5, 0.5)");
                break;
            case "Кнопка":
            case "Трек":
            {
                string cmd = a.type == "Трек" ? "Play(\"music\", " + FileRef(a.image) + ", loop=True)" : Command(a.action);
                string press = "vn_press == " + Q(a.id);
                line("textbutton " + txt + ":");
                line("    action SetScreenVariable(\"vn_press\", " + Q(a.id) + ")");
                line("    sensitive " + (a.active ? ok : "False"));
                line("    " + size.TrimStart() + tstyle + snd + " padding (" + pad + ", 0)");
                line("    background " + Background(a, a.fill, h));
                line("    hover_background (" + Background(a, a.down, h) + " if " + press + " else " + Background(a, a.hover, h) + ")");
                line("    insensitive_background " + Background(a, a.disabled, h));
                line("if " + press + ":");
                line("    timer 0.08 action [ SetScreenVariable(\"vn_press\", \"\"), " + cmd + " ]");
                break;
            }

            case "Иллюстрация":
                line("if " + ok + ":");
                line("    button:");
                line("        action Show(\"vn_picture\", src=" + FileRef(a.image) + ")" + snd);
                line("        " + size.TrimStart() + " padding (0, 0) background None");
                line("        add " + FileRef(a.image) + size + " fit \"cover\"");
                line("else:");
                line("    add " + Background(a, a.disabled, h));
                line("    text \"Закрыто\" align (0.5, 0.5)" + props);
                break;
            case "Награда":
                line("add (" + Background(a, a.fill, h) + " if " + ok + " else " + Background(a, a.disabled, h) + ")");
                if (a.image != "")
                    line("if " + ok + ":\n" + tab + "    add " + FileRef(a.image) + " xysize (" + h + ", " + h + ") fit \"contain\"");
                line("text (" + Q(a.name + "\n" + a.description) + " if " + ok + " else \"Не открыто\")" + props + " yalign 0.5 xpos " + (a.image != "" ? h + pad : pad));
                break;
            case "Настройки":
                line("vbox:");
                line("    spacing " + Z(18));
                line("    xsize " + w);
                line("    hbox:");
                line("        spacing " + Z(34));
                line("        textbutton \"В окне\" action Preference(\"display\", \"window\")" + tstyle + " text_hover_color " + Q(a.hover));
                line("        textbutton \"Полный экран\" action Preference(\"display\", \"fullscreen\")" + tstyle + " text_hover_color " + Q(a.hover));
                string[] labels =
                {
                    "Музыка",
                    "Звуки",
                    "Голоса",
                    "Скорость текста",
                    "Авточтение"
                };
                int n = 0;
                foreach (var pref in new[]
                {
                    "music volume",
                    "sound volume",
                    "voice volume",
                    "text speed",
                    "auto-forward time"
                }

                )
                {
                    line("    text " + Q(labels[n++]) + props);
                    line("    bar value Preference(" + Q(pref) + ") xsize " + (int)(w * .92) + " ysize " + Z(26) + " left_bar Solid(" + Q(a.hover) + ") right_bar Solid(" + Q(a.fill) + ") thumb Solid(" + col + ", xsize=" + Z(10) + ")");
                }

                break;
            case "Слоты":
            {
                int total = a.rows * a.columns, sw = w / a.columns - Z(12), sh = (h - Z(78)) / a.rows - Z(12);
                line("grid " + a.columns + " " + a.rows + ":");
                line("    spacing " + Z(12));
                line("    for slot in range(1, " + (total + 1) + "):");
                line("        button:");
                line("            action " + (k == "save" ? "FileSave" : "FileLoad") + "(slot)");
                line("            xysize (" + sw + ", " + sh + ") padding (0, 0) background Solid(" + Q(a.fill) + ") hover_background Solid(" + Q(a.hover) + ")");
                line("            fixed:");
                line("                add FileScreenshot(slot) xysize (" + sw + ", " + Math.Max(1, sh - z * 2) + ") fit \"contain\" xalign 0.5");
                line("                text FileTime(slot, format=\"%d.%m.%Y   %H:%M\", empty=\"Пусто\")" + props + " align (0.5, 0.96)");
                line("hbox:");
                line("    yalign 1.0");
                line("    spacing " + Z(30));
                line("    textbutton \"←\" action FilePagePrevious()" + tstyle);
                line("    text FilePageName()" + props);
                line("    textbutton \"→\" action FilePageNext()" + tstyle);
                break;
            }

            case "Журнал":
                line("viewport:");
                line("    mousewheel True");
                line("    draggable True");
                line("    scrollbars \"vertical\"");
                line("    vbox:");
                line("        spacing " + Z(16));
                line("        if not _history_list:");
                line("            text \"Здесь появятся реплики\"" + props);
                line("        for entry in _history_list:");
                line("            if entry.who:");
                line("                text entry.who substitute False bold True" + props);
                line("            text entry.what substitute False" + props + " xmaximum " + (w - Z(35)));
                break;
            case "Титры":
                line("viewport:");
                line("    text " + txt + props + " xalign " + align + " textalign " + align + " at vn_roll(" + a.seconds + ", " + h + ")");
                break;
            case "Ответы":
            {
                var bh = Z(94);
                line("viewport:");
                line("    mousewheel True");
                line("    draggable True");
                line("    vbox:");
                line("        spacing " + Z(13));
                line("        for option in items:");
                line("            textbutton option.caption action option.action" + tstyle + snd + " xsize " + w + " yminimum " + bh + " background " + Background(a, a.fill, bh) + " hover_background " + Background(a, a.hover, bh));
                break;
            }

            default:
                line("null");
                break;
        }
    }
}
