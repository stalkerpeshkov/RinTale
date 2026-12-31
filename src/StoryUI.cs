using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;

public partial class Studio
{
    Form StoryWindow(string label, int w, int h)
    {
        return new RinWindow
        {
            Text = "RinTale   /   " + label,
            StartPosition = FormStartPosition.CenterParent,
            Font = Font,
            ForeColor = ink,
            BackColor = bg,
            ClientSize = new Size(w, h),
            MinimumSize = new Size(w, h),
            AutoScaleMode = AutoScaleMode.Dpi
        };
    }

    ComboBox StoryBox(IEnumerable<string> labels, int width)
    {
        var cb = new StudioPicker
        {
            Width = width,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = field,
            ForeColor = ink,
            Margin = new Padding(6, 8, 6, 5)
        };
        StylePicker(cb);
        cb.Items.AddRange(labels.Cast<object>().ToArray());
        if (cb.Items.Count > 0)
            cb.SelectedIndex = 0;
        return cb;
    }

    TextBox StoryText(string value, int width)
    {
        return new TextBox
        {
            Text = value,
            Width = width,
            BackColor = field,
            ForeColor = ink,
            Margin = new Padding(6, 8, 6, 5)
        };
    }

    string logicCapture;
    public void SmokeStory(string dir)
    {
        logicCapture = dir;
        Variables();
        var locked = p.Events().SelectMany(e => e.options).First(o => o.gate.tests.Any());
        EditRules(locked.gate, null);
        EditRules(null, p.Events().SelectMany(e => e.options).First(o => o.effects.Count > 1).effects);
        logicCapture = null;
        Simulate(dir);
    }

    void DisplayStoryWindow(Form d, string file)
    {
        if (logicCapture == null)
        {
            d.ShowDialog(this);
            return;
        }

        d.Show();
        Application.DoEvents();
        using (var image = new Bitmap(d.Width, d.Height))
        {
            d.DrawToBitmap(image, new Rectangle(0, 0, d.Width, d.Height));
            image.Save(Path.Combine(logicCapture, file + ".png"));
        }

        d.Close();
    }

    void Variables()
    {
        using (var d = StoryWindow("Переменные проекта", 830, 490))
        {
            var vars = Box();
            PaintList(vars);
            vars.ItemHeight = 42;
            var bar = Bar();
            bar.Controls.Add(Lab("ПЕРЕМЕННЫЕ", true));
            Action<int> refresh = i =>
            {
                vars.Items.Clear();
                foreach (var v in p.variables)
                    vars.Items.Add(v.name + "     /     " + v.type + (v.type == "Отношения" ? " · " + p.Title(v.actor) : "") + "     /     " + v.initial + "     /     ссылок  " + Story.Rules(p).Count(r => r.variable == v.id));
                if (vars.Items.Count > 0)
                    vars.SelectedIndex = Math.Max(0, Math.Min(i, vars.Items.Count - 1));
            };
            Action<bool> edit = add =>
            {
                int i = vars.SelectedIndex;
                if (!add && i < 0)
                    return;
                var v = add ? new StoryVar() : Store.Copy(p.variables[i]);
                bool used = Story.Rules(p).Any(r => r.variable == v.id);
                using (var f = StoryWindow("Свойства переменной", 500, 455))
                {
                    var form = Bar();
                    form.Dock = DockStyle.Fill;
                    form.FlowDirection = FlowDirection.TopDown;
                    form.WrapContents = false;
                    form.Padding = new Padding(16);
                    var name = StoryText(v.name, 430);
                    var type = StoryBox(StoryVar.Types, 430);
                    type.SelectedItem = v.type;
                    type.Enabled = !used;
                    var actorBox = StoryBox(p.actors.Select(a => a.name), 430);
                    if (v.actor != "")
                        actorBox.SelectedIndex = p.actors.FindIndex(a => a.id == v.actor);
                    var input = StoryText(v.initial, 430);
                    var flag = StoryBox(new[] { "Нет", "Да" }, 430);
                    flag.SelectedIndex = v.initial == "Да" ? 1 : 0;
                    var person = Lab("Персонаж");
                    var hint = Lab("");
                    Action show = () =>
                    {
                        actorBox.Visible = person.Visible = type.Text == "Отношения";
                        flag.Visible = type.Text == "Флаг";
                        input.Visible = type.Text != "Флаг";
                        hint.Text = used ? "Тип закреплён, пока есть ссылки." : type.Text == "Число" || type.Text == "Отношения" ? "Целое число до 12 цифр." : "";
                    };
                    type.SelectedIndexChanged += (s, e) =>
                    {
                        input.Text = type.Text == "Текст" ? "" : "0";
                        show();
                    };
                    form.Controls.AddRange(new Control[] { Lab("Название"), name, Lab("Тип"), type, person, actorBox, Lab("Начальное значение"), input, flag, hint });
                    form.Controls.Add(Btn("Применить", () =>
                    {
                        v.name = name.Text.Trim();
                        v.type = type.Text;
                        v.initial = v.type == "Флаг" ? flag.Text : input.Text;
                        if (v.name == "" || p.variables.Any(t => t.id != v.id && string.Equals(t.name, v.name, StringComparison.OrdinalIgnoreCase)))
                            throw new Exception("Введите уникальное имя.");
                        if (!v.Valid(v.initial))
                            throw new Exception("Проверьте начальное значение.");
                        if (v.type == "Отношения" && actorBox.SelectedIndex < 0)
                            throw new Exception("Сначала создайте персонажа.");
                        v.actor = v.type == "Отношения" ? p.actors[actorBox.SelectedIndex].id : "";
                        f.DialogResult = DialogResult.OK;
                    }, true));
                    f.Controls.Add(form);
                    show();
                    if (f.ShowDialog(d) == DialogResult.OK)
                    {
                        Change(() =>
                        {
                            if (add)
                                p.variables.Add(v);
                            else
                                p.variables[i] = v;
                        });
                        refresh(p.variables.IndexOf(v));
                    }
                }
            };
            bar.Controls.Add(Btn("+ Создать", () => edit(true), true));
            bar.Controls.Add(Btn("Изменить", () => edit(false)));
            bar.Controls.Add(Btn("Удалить", () =>
            {
                int i = vars.SelectedIndex;
                if (i < 0)
                    return;
                var v = p.variables[i];
                if (Story.Rules(p).Any(r => r.variable == v.id))
                    throw new Exception("Переменная используется. Сначала уберите условия и изменения с её участием.");
                if (Yes("Удалить «" + v.name + "»?"))
                {
                    Change(() => p.variables.Remove(v));
                    refresh(i);
                }
            }));
            bar.Controls.Add(Btn("Готово", d.Close));
            vars.DoubleClick += (s, e) => Safe(() => edit(false));
            var help = Bar();
            help.Dock = DockStyle.Bottom;
            help.Controls.Add(Lab("Значения задаются при старте игры. Изменения настраиваются у события или ответа."));
            d.Controls.Add(vars);
            d.Controls.Add(bar);
            d.Controls.Add(help);
            refresh(0);
            DisplayStoryWindow(d, "variables");
        }
    }

    void EditRules(Gate gate, List<Rule> effects)
    {
        bool effect = gate == null;
        var source = effect ? effects : gate.tests;
        if (!p.variables.Any() && !source.Any())
        {
            Variables();
            if (!p.variables.Any())
                return;
        }

        var rows = Store.Copy(source);
        using (var d = StoryWindow(effect ? "Последствия · по порядку" : "Условия доступности", 900, 530))
        {
            var bar = Bar();
            bar.Controls.Add(Lab(effect ? "ИЗМЕНЕНИЯ" : "УСЛОВИЯ", true));
            var mode = StoryBox(new[] { "И   ·   все условия", "ИЛИ   ·   хотя бы одно" }, 225);
            if (!effect)
            {
                mode.SelectedIndex = gate.any ? 1 : 0;
                bar.Controls.Add(mode);
            }

            var table = Box();
            PaintList(table);
            table.ItemHeight = 39;
            Action<int> refresh = i =>
            {
                table.Items.Clear();
                foreach (var row in rows)
                    table.Items.Add((table.Items.Count + 1).ToString("00") + "     " + row.Read(p));
                if (rows.Count > 0)
                    table.SelectedIndex = Math.Max(0, Math.Min(i, rows.Count - 1));
            };
            Action<int> move = delta =>
            {
                int i = table.SelectedIndex;
                if (i < 0)
                    return;
                Reorder(rows, rows[i], delta);
                refresh(i + delta);
            };
            bar.Controls.Add(Btn("↑", () => move(-1)));
            bar.Controls.Add(Btn("↓", () => move(1)));
            bar.Controls.Add(Btn("Убрать", () =>
            {
                int i = table.SelectedIndex;
                if (i >= 0)
                {
                    rows.RemoveAt(i);
                    refresh(i);
                }
            }));
            var bottom = Bar();
            bottom.Dock = DockStyle.Bottom;
            bottom.FlowDirection = FlowDirection.TopDown;
            bottom.WrapContents = false;
            bottom.Controls.Add(Lab(effect ? "Выберите переменную, действие и значение. Для счётчиков доступны += и -=." : "Выберите переменную, сравнение и значение. НЕ инвертирует одну проверку."));
            var controls = Bar();
            controls.Dock = DockStyle.None;
            controls.WrapContents = false;
            var variable = StoryBox(p.variables.Select(v => v.name), 265);
            var op = StoryBox(new string[0], 73);
            var value = StoryText("", 230);
            var flag = StoryBox(new[] { "Нет", "Да" }, 145);
            var no = new CheckBox
            {
                Text = "НЕ",
                AutoSize = true,
                Visible = !effect,
                Margin = new Padding(7, 10, 4, 3)
            };
            Action fields = () =>
            {
                if (variable.SelectedIndex < 0)
                    return;
                var v = p.variables[variable.SelectedIndex];
                op.Items.Clear();
                op.Items.AddRange(v.Ops(effect));
                op.SelectedIndex = 0;
                flag.Visible = v.type == "Флаг";
                value.Visible = v.type != "Флаг";
                value.Text = v.initial;
                flag.SelectedIndex = v.initial == "Да" ? 1 : 0;
            };
            variable.SelectedIndexChanged += (s, e) => fields();
            fields();
            controls.Controls.AddRange(new Control[] { no, variable, op, value, flag });
            bottom.Controls.Add(controls);
            table.SelectedIndexChanged += (s, e) =>
            {
                if (table.SelectedIndex < 0)
                    return;
                var r = rows[table.SelectedIndex];
                variable.SelectedIndex = p.variables.FindIndex(v => v.id == r.variable);
                op.SelectedItem = r.op;
                value.Text = r.value;
                flag.SelectedIndex = r.value == "Да" ? 1 : 0;
                no.Checked = r.negate;
            };
            Action<bool> write = add =>
            {
                if (variable.SelectedIndex < 0)
                    throw new Exception("Выберите переменную.");
                var v = p.variables[variable.SelectedIndex];
                var r = new Rule
                {
                    variable = v.id,
                    op = op.Text,
                    value = v.type == "Флаг" ? flag.Text : value.Text,
                    negate = !effect && no.Checked
                };
                if (!v.Valid(r.value))
                    throw new Exception("Введите целое число до 12 цифр.");
                int i = table.SelectedIndex;
                if (add)
                {
                    i = rows.Count;
                    rows.Add(r);
                }
                else if (i >= 0)
                    rows[i] = r;
                else
                    throw new Exception("Добавьте первую строку.");
                refresh(i);
            };
            var buttons = Bar();
            buttons.Dock = DockStyle.None;
            buttons.Controls.Add(Btn("+ Добавить строку", () => write(true)));
            buttons.Controls.Add(Btn("Заменить выбранную", () => write(false)));
            buttons.Controls.Add(Btn("Применить список", () =>
            {
                Change(() =>
                {
                    source.Clear();
                    source.AddRange(rows);
                    if (!effect)
                        gate.any = mode.SelectedIndex == 1;
                });
                d.Close();
            }, true));
            buttons.Controls.Add(Btn("Отмена", d.Close));
            bottom.Controls.Add(buttons);
            d.Controls.Add(table);
            d.Controls.Add(bar);
            d.Controls.Add(bottom);
            refresh(0);
            DisplayStoryWindow(d, effect ? "effects" : "rules");
        }
    }

    void RuleButtons(Gate g, List<Rule> effects, string title)
    {
        if (g != null)
        {
            Put(Btn(title + "   ·   " + g.tests.Count, () => EditRules(g, null)));
            if (g.tests.Any())
                Summary(g.Read(p));
        }

        if (effects != null)
        {
            Put(Btn("Изменения   ·   " + effects.Count, () => EditRules(null, effects)));
            if (effects.Any())
                Summary(string.Join("\n", effects.Select(r => r.Read(p))));
        }
    }

    void Summary(string text)
    {
        var l = Lab(text);
        l.MaximumSize = new Size(Math.Max(175, inspect.Width - 57), 0);
        Put(l);
    }

    public void Simulate(string capture = null)
    {
        if (Check.Run(p, root).Any(i => i.msg.StartsWith("Ошибка")))
        {
            Diagnostics();
            return;
        }

        using (var f = StoryWindow("Проверка веток", 1090, 685))
        {
            var top = Bar();
            var bottom = Bar();
            bottom.Dock = DockStyle.Bottom;
            var logBox = Box();
            PaintList(logBox);
            var stats = Box();
            PaintList(stats);
            stats.Dock = DockStyle.Right;
            stats.Width = 365;
            stats.BackColor = field;
            var current = Lab("", true);
            var run = new RunStory(p);
            run.Enter(p.start);
            Action draw = null;
            draw = () =>
            {
                current.Text = run.current.name;
                logBox.Items.Clear();
                logBox.Items.AddRange(run.log.Cast<object>().ToArray());
                logBox.TopIndex = Math.Max(0, logBox.Items.Count - logBox.Height / logBox.ItemHeight + 2);
                stats.Items.Clear();
                stats.Items.Add("ТЕКУЩИЕ ЗНАЧЕНИЯ");
                foreach (var v in p.variables)
                    stats.Items.Add(v.name + "    =    " + run.values[v.id]);
                Clear(bottom);
                if (run.next != "")
                    bottom.Controls.Add(Btn("Дальше   →   " + p.Title(run.next), () =>
                    {
                        run.Enter(run.next);
                        draw();
                    }, true));
                else if (run.choices.Any())
                    foreach (var c in run.choices)
                    {
                        var b = Btn(c.text, () =>
                        {
                            run.Choose(c);
                            draw();
                        }, true);
                        b.MaximumSize = new Size(650, 0);
                        bottom.Controls.Add(b);
                    }
                else
                    bottom.Controls.Add(Lab("Ветка завершена", true));
            };
            top.Controls.Add(Lab("ПРОВЕРКА ВЕТОК", true));
            top.Controls.Add(Btn("С начала", () =>
            {
                run = new RunStory(p);
                run.Enter(p.start);
                draw();
            }));
            top.Controls.Add(Btn("К сцене в редакторе", () =>
            {
                scene = run.current;
                ev = scene.events.LastOrDefault();
                f.Close();
                Page("Сцены");
            }));
            top.Controls.Add(current);
            f.Controls.Add(logBox);
            f.Controls.Add(stats);
            f.Controls.Add(top);
            f.Controls.Add(bottom);
            draw();
            if (capture == null)
                f.ShowDialog(this);
            else
            {
                f.Show();
                Application.DoEvents();
                run.Choose(run.choices[0]);
                run.Enter(run.next);
                run.Choose(run.choices[0]);
                draw();
                Application.DoEvents();
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                    b.Save(Path.Combine(capture, "logic.png"));
                }

                f.Close();
            }
        }
    }
}
