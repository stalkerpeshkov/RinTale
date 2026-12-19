using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;

public partial class Studio
{
    partial class MapWindow
    {
        class Badge
        {
            public RectangleF bounds;
            public Scene node, target;
            public Link edge;
            public bool extra;
        }

        List<Badge> badges = new List<Badge>();
        FlowLayoutPanel anchorBar = Bar();
        FlowLayoutPanel catalog = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(7),
            BackColor = surface
        };
        ToolTip hint = new ToolTip
        {
            InitialDelay = 250,
            AutoPopDelay = 8000
        };
        ComboBox mode;
        TextBox searchAnchor;
        Scene hovered;
        string previousHint = "";
        void SetupAnchors()
        {
            mode = host.StoryBox(new[] { "Обычный", "Все связи", "Выбранная ветка" }, 183);
            mode.SelectedIndexChanged += (s, e) => board.Invalidate();
            anchorBar.Controls.Add(Lab("ВИД", true));
            anchorBar.Controls.Add(mode);
            anchorBar.Controls.Add(Btn("+ Якорь", () =>
            {
                if (selected == null)
                    throw new Exception("Выберите сцену.");
                EditAnchor(selected, null);
            }, true));
            anchorBar.Controls.Add(Btn("Автоякоря…", Batch));
            anchorBar.Controls.Add(Lab("ПКМ по линии — заменить якорем     /     Двойной щелчок по метке — перейти"));
            tabs.TabPages.Add("Якоря");
            var tab = tabs.TabPages[2];
            var top = Bar();
            searchAnchor = host.StoryText("", 290);
            top.Controls.Add(Lab("Поиск по коду, имени или сцене"));
            top.Controls.Add(searchAnchor);
            searchAnchor.TextChanged += (s, e) => FillCatalog();
            tab.Controls.Add(catalog);
            tab.Controls.Add(top);
            board.MouseLeave += (s, e) =>
            {
                hovered = null;
                previousHint = "";
                hint.SetToolTip(board, "");
                board.Invalidate();
            };
            FormClosed += (s, e) => hint.Dispose();
        }

        void ResetAnchors()
        {
            hovered = null;
            badges.Clear();
            FillCatalog();
        }

        void FillCatalog()
        {
            catalog.SuspendLayout();
            Clear(catalog);
            var targets = P.Scenes().Where(Anchors.Has).OrderBy(t => t.anchorCode.Length).ThenBy(t => t.anchorCode).ToList();
            tabs.TabPages[2].Text = "Якоря   " + targets.Count;
            var q = searchAnchor.Text.Trim();
            int found = 0;
            foreach (var t in targets)
            {
                if ((Anchors.Name(t) + " " + t.name + " " + chapters[t]).IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                found++;
                int n = graph.entries[t].Count(l => l.HasPair);
                Info(catalog, Anchors.Name(t), Anchors.Tint(t));
                SideButton(catalog, chapters[t] + "  /  " + t.name + "    ·    входов " + n, () => FocusScene(t), false);
                var row = Bar();
                row.Dock = DockStyle.None;
                row.WrapContents = false;
                row.Controls.Add(Btn("Изменить", () => EditAnchor(t, null)));
                row.Controls.Add(Btn("Убрать", () => RemoveAnchor(t)));
                catalog.Controls.Add(row);
            }

            if (found == 0)
                Info(catalog, targets.Count == 0 ? "Выберите сцену и нажмите «+ Якорь» или нажмите правой кнопкой по линии." : "Ничего не найдено", muted);
            catalog.ResumeLayout(true);
        }

        void AnchorSettings(Scene sc)
        {
            if (Anchors.Has(sc))
            {
                Info(side, "ВХОД    " + Anchors.Name(sc) + "    /    " + graph.entries[sc].Count(l => l.HasPair) + " связей", Anchors.Tint(sc));
                var row = Bar();
                row.Dock = DockStyle.None;
                row.WrapContents = false;
                row.Controls.Add(Btn("Править якорь", () => EditAnchor(sc, null)));
                row.Controls.Add(Btn("Убрать", () => RemoveAnchor(sc)));
                side.Controls.Add(row);
                var plain = graph.entries[sc].Where(l => !l.HasPair).ToList();
                if (plain.Any())
                    SideButton(side, "Заменить входящие стрелки · " + plain.Count, () => Modify(() =>
                    {
                        foreach (var l in plain)
                            l.Anchored = true;
                    }, sc.id), false);
            }
        }

        string LinkTitle(Link edge)
        {
            return (edge.HasPair ? "[" + edge.to.anchorCode + "]  " : "") + edge.ToString();
        }

        void AnchorAction(Link link)
        {
            if (link.to == null)
                return;
            SideButton(side, link.HasPair ? "Вернуть стрелку" : Anchors.Has(link.to) ? "К якорю " + Anchors.Name(link.to) : "Заменить якорем…", () => ToggleLink(link), false);
            if (link.HasPair)
                SideButton(side, "Свойства якоря " + link.to.anchorCode, () => EditAnchor(link.to, null), false);
        }

        void RemoveAnchor(Scene sc)
        {
            if (Yes("Убрать якорь «" + Anchors.Name(sc) + "» и вернуть все его стрелки? Переходы сохранятся."))
                Modify(() => Anchors.Remove(P, sc), sc.id);
        }

        void ToggleLink(Link edge)
        {
            if (edge.to == null)
                return;
            if (!Anchors.Has(edge.to))
            {
                EditAnchor(edge.to, edge);
                return;
            }

            Modify(() => edge.Anchored = !edge.Anchored, edge.from.id);
        }

        void EditAnchor(Scene target, Link source)
        {
            using (var f = host.StoryWindow("Якорь · " + target.name, 510, 470))
            {
                bool created = !Anchors.Has(target);
                var form = Bar();
                form.Dock = DockStyle.Fill;
                form.Padding = new Padding(13);
                form.FlowDirection = FlowDirection.TopDown;
                form.WrapContents = false;
                var code = host.StoryText(created ? Anchors.Next(P.Scenes()) : target.anchorCode, 150);
                code.MaxLength = 6;
                code.CharacterCasing = CharacterCasing.Upper;
                var name = host.StoryText(created ? target.name : target.anchorName, 440);
                name.MaxLength = 80;
                Color tint = created ? ColorTranslator.FromHtml(Anchors.ColorFor(P)) : Anchors.Tint(target);
                var color = Btn("Выбрать цвет", () =>
                {
                });
                Action sync = () =>
                {
                    color.BackColor = tint;
                    color.ForeColor = tint.GetBrightness() > .55 ? Color.Black : Color.White;
                };
                sync();
                color.Click += (s, e) =>
                {
                    using (var d = new ColorDialog
                    {
                        FullOpen = true,
                        Color = tint
                    }

                    )
                        if (d.ShowDialog(f) == DialogResult.OK)
                        {
                            tint = d.Color;
                            sync();
                        }
                };
                var all = new CheckBox
                {
                    Text = "Заменить все входящие стрелки на якоря",
                    AutoSize = true,
                    Checked = created && source == null,
                    Margin = new Padding(7, 13, 3, 8)
                };
                form.Controls.AddRange(new Control[] { Lab("Сцена назначения", true), Lab(chapters[target] + "  /  " + target.name), Lab("Код · до 6 букв или цифр"), code, Lab("Имя якоря"), name, color, all });
                form.Controls.Add(Btn("Применить", () =>
                {
                    var id = code.Text.Trim().ToUpperInvariant();
                    var title = name.Text.Trim();
                    if (id.Length < 1 || id.Length > 6 || !id.All(char.IsLetterOrDigit) || title == "")
                        throw new Exception("Укажите код и имя.");
                    if (P.Scenes().Any(sc => sc != target && string.Equals(sc.anchorCode, id, StringComparison.OrdinalIgnoreCase)))
                        throw new Exception("Этот код уже занят.");
                    Modify(() =>
                    {
                        target.anchorCode = id;
                        target.anchorName = title;
                        target.anchorColor = "#" + (tint.ToArgb() & 0xffffff).ToString("X6");
                        if (source != null)
                            source.Anchored = true;
                        if (all.Checked)
                            foreach (var l in graph.entries[target])
                                l.Anchored = true;
                    }, source == null ? target.id : source.from.id);
                    f.Close();
                }, true));
                f.Controls.Add(form);
                f.ShowDialog(this);
            }
        }

        void Batch()
        {
            using (var f = host.StoryWindow("Автоякоря", 520, 380))
            {
                var panel = Bar();
                panel.Dock = DockStyle.Fill;
                panel.FlowDirection = FlowDirection.TopDown;
                panel.WrapContents = false;
                panel.Padding = new Padding(12);
                var filter = host.StoryBox(new[] { "Между главами", "Длинные связи", "Длинные связи между главами" }, 435);
                var dist = new NumericUpDown
                {
                    Minimum = 1,
                    Maximum = 100000,
                    Value = 600,
                    Width = 160,
                    Increment = 50,
                    BackColor = field,
                    ForeColor = ink
                };
                var summary = Lab("", true);
                var apply = Btn("Заменить стрелки", () =>
                {
                }, true);
                List<Link> list = null;
                Action refresh = () =>
                {
                    dist.Enabled = filter.SelectedIndex != 0;
                    list = Anchors.Candidates(graph, filter.SelectedIndex != 1, dist.Enabled, (int)dist.Value);
                    summary.Text = "Стрелок  " + list.Count + "     /     Новых якорей  " + list.Select(l => l.to).Distinct().Count(t => !Anchors.Has(t));
                    apply.Enabled = list.Any();
                };
                filter.SelectedIndexChanged += (s, e) => refresh();
                dist.ValueChanged += (s, e) => refresh();
                refresh();
                apply.Click += (s, e) => Safe(() =>
                {
                    Modify(() =>
                    {
                        foreach (var l in list)
                        {
                            Anchors.Create(P, l.to);
                            l.Anchored = true;
                        }
                    }, selected == null ? "" : selected.id);
                    mode.SelectedIndex = 0;
                    f.Close();
                });
                panel.Controls.AddRange(new Control[] { Lab("Какие связи преобразовать", true), filter, Lab("Расстояние между центрами на холсте при 100 %"), dist, summary, Lab("Готовые якоря сохранятся. Отмена всей операции — Ctrl+Z."), apply });
                f.Controls.Add(panel);
                f.ShowDialog(this);
            }
        }

        bool ShowLine(Link l)
        {
            if (mode.SelectedIndex == 1)
                return true;
            if (mode.SelectedIndex == 2)
                return route.Count > 0 ? route.Contains(l) : chosen != null ? chosen == l : l.from == selected || l.to == selected;
            return !l.HasPair;
        }

        Badge BadgeAt(PointF v)
        {
            return badges.LastOrDefault(b => b.bounds.Contains(v));
        }

        void PickBadge(Badge b)
        {
            if (b.extra)
            {
                SelectNode(b.node, null);
                return;
            }

            SelectNode(b.node, b.edge);
        }

        void FollowBadge(Badge b)
        {
            if (b.extra)
            {
                FocusScene(b.node);
                return;
            }

            if (b.edge != null)
            {
                FocusScene(b.target);
                return;
            }

            var inputs = graph.entries[b.target].Where(l => l.HasPair).ToList();
            if (inputs.Count == 1)
            {
                SelectNode(inputs[0].from, inputs[0]);
                CenterOn(inputs[0].from);
                return;
            }

            if (!inputs.Any())
            {
                EditAnchor(b.target, null);
                return;
            }

            var menu = new ContextMenuStrip();
            foreach (var l in inputs)
            {
                var edge = l;
                menu.Items.Add(edge.from.name + "   /   " + edge.title, null, (s, e) =>
                {
                    SelectNode(edge.from, edge);
                    CenterOn(edge.from);
                });
            }

            menu.Closed += (s, e) => menu.Dispose();
            menu.Show(board, board.PointToClient(Cursor.Position));
        }

        void HoverBadge(PointF q)
        {
            var b = BadgeAt(q);
            Scene t = b == null ? null : b.target;
            if (t != hovered)
            {
                hovered = t;
                board.Invalidate();
            }

            string tip = b == null ? "" : b.extra ? "Все связи — на панели сцены" : Anchors.Name(t) + "\n" + (b.edge == null ? "Входов · " + graph.entries[t].Count(e => e.HasPair) : b.edge.ToString() + "\n" + b.edge.details);
            if (previousHint != tip)
            {
                hint.SetToolTip(board, tip);
                previousHint = tip;
            }

            board.Cursor = b != null ? Cursors.Hand : Hit(q) != null ? Cursors.SizeAll : Cursors.Default;
        }

        bool DrawBadges(Graphics g, Scene sc, RectangleF r)
        {
            var outgoing = graph.exits[sc].Where(l => l.HasPair).ToList();
            int total = outgoing.Count + (Anchors.Has(sc) ? 1 : 0);
            if (total == 0)
                return false;
            int n = Math.Min(total, 4);
            float w = (W - 24f - (n - 1) * 5) / n;
            for (int i = 0; i < n; i++)
            {
                bool incoming = i == 0 && Anchors.Has(sc), extra = i == 3 && total > 4;
                Link edge = incoming || extra ? null : outgoing[i - (Anchors.Has(sc) ? 1 : 0)];
                Scene target = extra ? null : incoming ? sc : edge.to;
                var box = new RectangleF(r.X + 12 + i * (w + 5), r.Bottom - 31, w, 26);
                badges.Add(new Badge { node = sc, target = target, edge = edge, bounds = box, extra = extra });
                Color c = extra ? gray : Anchors.Tint(target);
                bool hot = !extra && (hovered == target || chosen != null && chosen.HasPair && chosen.to == target || route.Any(l => l.HasPair && l.to == target));
                var fill = hot ? c : Color.FromArgb(235, Math.Min(255, 18 + c.R / 6), Math.Min(255, 18 + c.G / 6), Math.Min(255, 25 + c.B / 6));
                var textColor = hot ? (c.GetBrightness() > .52 ? Color.Black : Color.White) : c.GetBrightness() < .43 ? Color.White : c;
                BoxFill(g, box, 7, fill, c, hot ? 2 : 1);
                string text = extra ? "+" + (total - 3) : incoming ? target.anchorCode + (n < 3 ? "   ВХОД  ·  " + graph.entries[target].Count(l => l.HasPair) : "  ↓") : "↗  " + target.anchorCode + (n < 3 ? "   " + target.anchorName : "");
                DrawText(g, text, box, textColor, 14, true, true);
            }

            return true;
        }
    }
}
