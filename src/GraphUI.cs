using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public partial class Studio
{
    public void OpenPlot(string capture = null)
    {
        using (var map = new MapWindow(this))
        {
            if (capture != null)
            {
                if(map.WindowState!=FormWindowState.Normal)throw new Exception("Map window state");
                map.Smoke(capture);
                return;
            }

            map.ShowDialog(this);
            if (map.destination != null)
            {
                scene = map.destination;
                ev = map.eventTarget;
                Page("Сцены");
                if (map.answer != null)
                {
                    int n = ev.options.IndexOf(map.answer);
                    var box = inspect.Controls.OfType<TextBox>().Skip(1 + n).FirstOrDefault();
                    if (box != null)
                    {
                        inspect.ScrollControlIntoView(box);
                        box.Focus();
                        box.SelectAll();
                    }
                }
            }
            else
                RefreshAll();
        }
    }

    partial class MapWindow : RinWindow
    {
        Studio host;
        Project P
        {
            get
            {
                return host.p;
            }
        }

        public Scene destination;
        public Ev eventTarget;
        public Choice answer;
        Plot graph;
        Scene selected;
        Link chosen;
        List<Issue> issues;
        List<Link> route = new List<Link>();
        Canvas board = new Canvas
        {
            Dock = DockStyle.Fill,
            BackColor = C("12131C")
        };
        FlowLayoutPanel side = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(10),
            BackColor = surface
        };
        Label count = Lab(""), percent = Lab(""), status = Lab("");
        TabControl tabs = new StudioTabs
        {
            Dock = DockStyle.Right,
            Width = 354,
            Padding = new Point(14, 7)
        };
        FlowLayoutPanel reports = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(8),
            BackColor = surface
        };
        ComboBox lookup;
        bool updating;
        float zoom = 1, dx, dy;
        bool pan, drag;
        Point origin;
        PointF original;
        const int W = 292, H = 122;
        Dictionary<Link, RectangleF> labels = new Dictionary<Link, RectangleF>();
        Dictionary<Link, PointF[]> curves = new Dictionary<Link, PointF[]>();
        Dictionary<Scene, string> chapters = new Dictionary<Scene, string>();
        Color violet = C("B6A0FF"), sea = C("65D9BB"), amber = C("F4B764"), red = C("FF899C"), gray = C("9398B1");
        public MapWindow(Studio owner)
        {
            host = owner;
            Text = "RinTale    /    Дерево сюжета    /    " + P.name;
            Font = new Font("Segoe UI", 10);
            ForeColor = ink;
            BackColor = bg;
            AutoScaleMode = AutoScaleMode.Dpi;
            Size = new Size(1600, 960);
            MinimumSize = new Size(1040, 670);
            OpenWindowed(owner);
            var top = Bar();
            top.Controls.Add(Lab("◈   ДЕРЕВО СЮЖЕТА", true));
            top.Controls.Add(Btn("Сохранить", Commit, true));
            top.Controls.Add(Btn("↶", () => HistoryStep(true)));
            top.Controls.Add(Btn("↷", () => HistoryStep(false)));
            top.Controls.Add(Btn("+ Сцена", CreateScene));
            lookup = host.StoryBox(new string[0], 220);
            lookup.DropDownStyle = ComboBoxStyle.DropDown;
            lookup.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            lookup.AutoCompleteSource = AutoCompleteSource.ListItems;
            lookup.SelectionChangeCommitted += (s, e) =>
            {
                if (!updating && lookup.SelectedIndex >= 0)
                    FocusScene(P.Scenes().ElementAt(lookup.SelectedIndex));
            };
            lookup.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    var found = P.Scenes().FirstOrDefault(t => t.name.IndexOf(lookup.Text, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (found != null)
                        FocusScene(found);
                    e.SuppressKeyPress = true;
                }
            };
            top.Controls.Add(lookup);
            top.Controls.Add(Btn("К старту", () =>
            {
                if (graph.index.ContainsKey(P.start))
                    FocusScene(graph.index[P.start]);
            }));
            top.Controls.Add(Btn("−", () => ScaleAt(.84f, Center())));
            top.Controls.Add(percent);
            top.Controls.Add(Btn("+", () => ScaleAt(1.19f, Center())));
            top.Controls.Add(Btn("Вписать", Fit));
            top.Controls.Add(Btn("Авторасстановка", Arrange));
            top.Controls.Add(Btn("Закрыть", Close));
            top.Controls.Add(status);
            var bot = Bar();
            bot.Dock = DockStyle.Bottom;
            bot.Controls.Add(count);
            foreach (var pair in new[]
            {
                Tuple.Create("●  Выбор", violet),
                Tuple.Create("●  Переход", gray),
                Tuple.Create("┄  Запасной путь", amber),
                Tuple.Create("●  Финал", sea),
                Tuple.Create("●  Ошибка", red)
            }

            )
            {
                var l = Lab(pair.Item1);
                l.ForeColor = pair.Item2;
                bot.Controls.Add(l);
            }

            bot.Controls.Add(Lab("Колесо — масштаб     •     Двойной щелчок — открыть в редакторе"));
            tabs.TabPages.Add("Сцена");
            tabs.TabPages.Add("Проверка");
            tabs.TabPages[0].Controls.Add(side);
            tabs.TabPages[1].Controls.Add(reports);
            SetupAnchors();
            DarkScroll(side);DarkScroll(reports);DarkScroll(catalog);
            foreach(TabPage tab in tabs.TabPages)tab.BackColor=surface;
            Controls.Add(board);
            Controls.Add(anchorBar);
            Controls.Add(tabs);
            Controls.Add(bot);
            Controls.Add(top);
            board.Paint += (s, e) => PaintPlot(e.Graphics);
            board.MouseWheel += (s, e) => ScaleAt(e.Delta > 0 ? 1.12f : .892857f, e.Location);
            board.MouseDown += Down;
            board.MouseMove += Motion;
            board.MouseUp += (s, e) => ReleaseMove();
            board.MouseCaptureChanged += (s, e) =>
            {
                if (!board.Capture)
                    ReleaseMove();
            };
            board.MouseDoubleClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left)
                    return;
                var pt = World(e.Location);
                var badge = BadgeAt(pt);
                if (badge != null)
                {
                    FollowBadge(badge);
                    return;
                }

                var sc = Hit(pt);
                if (sc != null)
                    Jump(sc, null, null);
                else
                {
                    var l = LinkAt(pt);
                    if (l != null)
                        Jump(l.from, l.ev, l.option);
                }
            };
            Rebuild(host.scene == null ? P.start : host.scene.id);
            Shown += (s, e) => Fit();
        }

        void Commit()
        {
            host.Save();
            status.Text = "✓ Сохранено";
        }

        void Rebuild(string key)
        {
            graph = new Plot(P);
            issues = Check.Run(P, host.root, graph);
            chapters.Clear();
            foreach (var c in P.chapters)
                foreach (var s in c.scenes)
                    chapters[s] = c.name;
            updating = true;
            lookup.Items.Clear();
            lookup.Items.AddRange(P.Scenes().Select(s => s.name).Cast<object>().ToArray());
            updating = false;
            Scene sel;
            if (!graph.index.TryGetValue(key ?? "", out sel))
                sel = P.Scenes().FirstOrDefault();
            SelectNode(sel, null);
            ResetAnchors();
            int total = issues.Count(i => !i.msg.StartsWith("Информация"));
            tabs.TabPages[1].Text = "Проверка   " + total;
            count.Text = graph.positions.Count + " сцен    /    " + graph.links.Count + " связей    /    " + P.Scenes().Count(Plot.End) + " финалов";
            reports.SuspendLayout();
            Clear(reports);
            Info(reports, graph.complete ? "Проверено состояний · " + graph.states : graph.states == 0 ? "Сначала устраните ошибки проекта" : "Частичная проверка · " + graph.states, graph.complete ? sea : amber);
            foreach (var i in issues)
            {
                string t = i.ToString();
                if (i.scene == null)
                    Info(reports, t, i.msg.StartsWith("Ошибка") ? red : muted);
                else
                {
                    SideButton(reports, t, () =>
                    {
                        SelectNode(i.scene, null);
                        CenterOn(i.scene);
                    }, false);
                    if (i.ev != null)
                        SideButton(reports, "Открыть событие  →", () => Jump(i.scene, i.ev, null), false);
                }
            }

            reports.ResumeLayout(true);
            status.Text = Store.Pack(P) == host.saved ? "✓ Сохранено" : "● Изменено";
        }

        void SelectNode(Scene s, Link edge)
        {
            selected = s;
            chosen = edge;
            route.Clear();
            tabs.SelectedIndex = 0;
            lookup.SelectedIndex = s == null ? -1 : lookup.Items.IndexOf(s.name);
            ShowDetails();
            board.Invalidate();
        }

        void FocusScene(Scene s)
        {
            SelectNode(s, null);
            CenterOn(s);
        }

        void Jump(Scene s, Ev e, Choice c)
        {
            destination = s;
            eventTarget = e;
            answer = c;
            Close();
        }

        void Info(FlowLayoutPanel panel, string text, Color color)
        {
            var l = Lab(text);
            l.ForeColor = color;
            l.MaximumSize = new Size(286, 0);
            panel.Controls.Add(l);
        }

        void SideButton(FlowLayoutPanel panel, string t, Action f, bool on)
        {
            var b = Btn(t, f, on);
            b.AutoSize = false;
            b.Width = 290;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Height = Math.Max(38, TextRenderer.MeasureText(t, Font, new Size(265, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 18);
            panel.Controls.Add(b);
        }

        void ShowDetails()
        {
            side.SuspendLayout();
            Clear(side);
            side.AutoScrollPosition = Point.Empty;
            if (selected == null)
            {
                Info(side, "Создайте сцену, чтобы начать.", muted);
                side.ResumeLayout(true);
                return;
            }

            var sc = selected;
            Info(side, chapters[sc], violet);
            var title = Lab(sc.name, true);
            title.Font = new Font("Segoe UI", 15, FontStyle.Bold);
            title.MaximumSize = new Size(288, 0);
            side.Controls.Add(title);
            Info(side, sc.events.Count + " событий   ·   " + sc.events.Count(t => t.kind == "Реплика") + " реплик" + (Plot.End(sc) ? "   ·   Финал" : ""), muted);
            if (sc.gate.tests.Any())
                Info(side, "Вход · " + sc.gate.Read(P), amber);
            foreach (var i in issues.Where(i => i.scene == sc))
                Info(side, i.msg, i.msg.StartsWith("Ошибка") ? red : amber);
            SideButton(side, "Открыть в редакторе  →", () => Jump(sc, null, null), true);
            if (sc.id != P.start)
                SideButton(side, "Назначить стартовой", () => Modify(() => P.start = sc.id, sc.id), false);
            if (graph.entered.Contains(sc) && sc.id != P.start)
            {
                SideButton(side, route.Any() ? "Скрыть маршрут" : "Показать путь от старта", () =>
                {
                    if (route.Any())
                        route.Clear();
                    else
                        route = graph.Route(sc);
                    chosen = null;
                    Fit();
                    ShowDetails();
                }, route.Any());
                if (route.Count > 0)
                {
                    Info(side, "Один из доступных маршрутов", sea);
                    foreach (var edge in route)
                        Info(side, edge.from.name + "  /  " + edge.ToString(), sea);
                }
            }

            AnchorSettings(sc);
            Info(side, "ИСХОДЯЩИЕ    " + graph.exits[sc].Count, violet);
            foreach (var e in graph.exits[sc])
            {
                SideButton(side, LinkTitle(e), () =>
                {
                    chosen = e;
                    ShowDetails();
                    board.Invalidate();
                }, chosen == e);
                if (e.details != "Всегда")
                    Info(side, e.details, e.fallback ? amber : muted);
                if (chosen != e)
                    continue;
                AnchorAction(e);
                if (e.to != null)
                    SideButton(side, "К цели  →  " + e.to.name, () => FocusScene(e.to), false);
                SideButton(side, e.ev == null ? "Условия входа" : "Открыть событие", () => Jump(sc, e.ev, e.option), false);
                SideButton(side, "Изменить цель…", () => Connect(e), false);
            }

            if (!sc.events.Any(Story.Terminal) || sc.events.Any() && sc.events.Last().kind == "Выбор")
                SideButton(side, "+ Добавить связь", () => Connect(null), false);
            Info(side, "ВХОДЯЩИЕ    " + graph.entries[sc].Count, violet);
            foreach (var l in graph.entries[sc])
                SideButton(side, l.from.name + "  /  " + l.title, () =>
                {
                    SelectNode(l.from, l);
                    CenterOn(l.from);
                }, false);
            side.ResumeLayout(true);
        }

        void Modify(Action action, string id)
        {
            var old = Store.Pack(P);
            action();
            if (old != Store.Pack(P))
                host.history.Add(old);
            Rebuild(id);
        }

        void HistoryStep(bool back)
        {
            var key = selected == null ? "" : selected.id;
            host.p = host.history.Step(P, back);
            Rebuild(key);
        }

        void Arrange()
        {
            Modify(() =>
            {
                foreach (var s in P.Scenes())
                {
                    s.placed = false;
                    s.mapX = 0;
                    s.mapY = 0;
                }
            }, selected == null ? "" : selected.id);
            Fit();
        }

        void CreateScene()
        {
            if (!P.chapters.Any())
            {
                MessageBox.Show("Сначала создайте главу в редакторе сцен.");
                return;
            }

            var ch = selected == null ? P.chapters[0] : P.chapters.First(t => t.scenes.Contains(selected));
            string name = Ask("Глава «" + ch.name + "» · название сцены", "Сцена " + (ch.scenes.Count + 1));
            if (name == "")
                return;
            var sc = new Scene
            {
                name = name,
                placed = true,
                mapX = (int)World(Center()).X,
                mapY = (int)World(Center()).Y
            };
            while (graph.positions.Values.Any(q => Math.Abs(q.X - sc.mapX) < W + 15 && Math.Abs(q.Y - sc.mapY) < H + 15))
                sc.mapX += W + 45;
            Modify(() =>
            {
                ch.scenes.Add(sc);
                if (P.start == "")
                    P.start = sc.id;
            }, sc.id);
            CenterOn(sc);
        }

        void Connect(Link link)
        {
            var sc = selected;
            var all = P.Scenes().ToList();
            var last = sc.events.LastOrDefault();
            bool choice = last != null && last.kind == "Выбор";
            using (var f = host.StoryWindow("Связь · " + sc.name, 510, 468))
            {
                var form = Bar();
                form.Dock = DockStyle.Fill;
                form.FlowDirection = FlowDirection.TopDown;
                form.WrapContents = false;
                form.Padding = new Padding(14);
                var target = host.StoryBox(all.Select(s => chapters[s] + "  /  " + s.name), 445);
                target.SelectedIndex = link == null ? all.FindIndex(t => t != sc) : all.IndexOf(link.to);
                var via = new CheckBox
                {
                    Text = "Показывать якорь вместо стрелки",
                    AutoSize = true,
                    Checked = link != null && link.Anchored,
                    Margin = new Padding(6, 9, 4, 4)
                };
                var existing = all.Where(Anchors.Has).OrderBy(t => t.anchorCode.Length).ThenBy(t => t.anchorCode).ToList();
                var targets = host.StoryBox(new[] { "Выбрать готовый якорь…" }.Concat(existing.Select(Anchors.Name)), 445);
                targets.SelectionChangeCommitted += (sender, args) =>
                {
                    if (targets.SelectedIndex > 0)
                    {
                        target.SelectedIndex = all.IndexOf(existing[targets.SelectedIndex - 1]);
                        via.Checked = true;
                    }
                };
                target.SelectionChangeCommitted += (sender, args) => targets.SelectedIndex = 0;
                var kind = host.StoryBox(new[] { "Переход", "Ответ игрока" }, 445);
                kind.SelectedIndex = choice ? 1 : 0;
                kind.Enabled = !choice && link == null;
                var text = host.StoryText(link != null && link.option != null ? link.option.text : "", 445);
                var label = Lab("Текст ответа");
                Action show = () =>
                {
                    text.Visible = label.Visible = link == null ? kind.SelectedIndex == 1 : link.option != null;
                };
                kind.SelectedIndexChanged += (s, e) => show();
                form.Controls.AddRange(new Control[] { Lab("Целевая сцена"), target, targets, via, Lab(link == null ? "Тип связи" : link.title), kind, label, text });
                form.Controls.Add(Btn("Применить", () =>
                {
                    if (target.SelectedIndex < 0)
                        throw new Exception("Выберите цель.");
                    var to = all[target.SelectedIndex];
                    var title = text.Text.Trim();
                    if (text.Visible && title == "")
                        throw new Exception("Введите текст ответа.");
                    Modify(() =>
                    {
                        if (via.Checked)
                            Anchors.Create(P, to);
                        if (link != null)
                        {
                            link.Redirect(to);
                            link.Anchored = via.Checked;
                            if (link.option != null)
                                link.option.text = title;
                        }
                        else if (kind.SelectedIndex == 0)
                            sc.events.Add(new Ev { kind = "Переход", target = to.id, viaAnchor = via.Checked });
                        else
                        {
                            var ev = choice ? last : new Ev
                            {
                                kind = "Выбор"
                            };
                            if (!choice)
                                sc.events.Add(ev);
                            ev.options.Add(new Choice { text = title, target = to.id, viaAnchor = via.Checked });
                        }
                    }, sc.id);
                    f.Close();
                }, true));
                show();
                f.Controls.Add(form);
                f.ShowDialog(this);
            }
        }

        Point Center()
        {
            return new Point(board.Width / 2, board.Height / 2);
        }

        PointF World(Point pt)
        {
            return new PointF((pt.X - dx) / zoom, (pt.Y - dy) / zoom);
        }

        void CenterOn(Scene s)
        {
            var q = graph.positions[s];
            dx = Center().X - q.X * zoom;
            dy = Center().Y - q.Y * zoom;
            board.Invalidate();
        }

        void Fit()
        {
            if (!graph.positions.Any())
                return;
            float x = graph.positions.Values.Min(t => t.X), y = graph.positions.Values.Min(t => t.Y), w = graph.positions.Values.Max(t => t.X) - x, h = graph.positions.Values.Max(t => t.Y) - y;
            zoom = Math.Max(.025f, Math.Min(1.35f, Math.Min((board.Width - 62) / (w + W + 55), (board.Height - 56) / (h + H + 64))));
            dx = Center().X - (x + w / 2) * zoom;
            dy = Center().Y - (y + h / 2) * zoom;
            percent.Text = Math.Round(zoom * 100) + " %";
            board.Invalidate();
        }

        void ScaleAt(float factor, Point pt)
        {
            var v = World(pt);
            zoom = Math.Max(.025f, Math.Min(2.5f, zoom * factor));
            dx = pt.X - v.X * zoom;
            dy = pt.Y - v.Y * zoom;
            percent.Text = Math.Round(zoom * 100) + " %";
            board.Invalidate();
        }

        RectangleF Rect(Scene s)
        {
            var q = graph.positions[s];
            return new RectangleF(q.X - W / 2, q.Y - H / 2, W, H);
        }

        Scene Hit(PointF q)
        {
            return graph.positions.Keys.LastOrDefault(s => Rect(s).Contains(q));
        }

        Link LinkAt(PointF q)
        {
            foreach (var entry in labels)
                if (entry.Value.Contains(q))
                    return entry.Key;
            using (var pen = new Pen(Color.White, 10 / zoom))
                foreach (var pair in curves)
                    using (var path = new GraphicsPath())
                    {
                        path.AddBeziers(pair.Value);
                        if (path.IsOutlineVisible(q, pen))
                            return pair.Key;
                    }

            return null;
        }

        void Down(object sender, MouseEventArgs e)
        {
            board.Focus();
            origin = e.Location;
            var q = World(origin);
            var badge = BadgeAt(q);
            if (badge != null)
            {
                if (e.Clicks == 1)
                    PickBadge(badge);
                return;
            }

            var s = Hit(q);
            if (s != null && e.Button == MouseButtons.Left)
            {
                SelectNode(s, null);
                drag = true;
                original = graph.positions[s];
            }
            else
            {
                var edge = LinkAt(q);
                if (edge != null && e.Button == MouseButtons.Right)
                {
                    Safe(() => ToggleLink(edge));
                    return;
                }

                if (edge != null && e.Button == MouseButtons.Left)
                {
                    SelectNode(edge.from, edge);
                    return;
                }

                pan = true;
                board.Cursor = Cursors.Hand;
            }

            board.Capture = true;
        }

        void Motion(object sender, MouseEventArgs e)
        {
            if (pan)
            {
                dx += e.X - origin.X;
                dy += e.Y - origin.Y;
                origin = e.Location;
                board.Invalidate();
            }
            else if (drag)
            {
                var x = original.X + (e.X - origin.X) / zoom;
                var y = original.Y + (e.Y - origin.Y) / zoom;
                graph.positions[selected] = new PointF((int)x, (int)y);
                board.Invalidate();
            }
            else
                HoverBadge(World(e.Location));
        }

        void ReleaseMove()
        {
            if (!pan && !drag)
                return;
            bool moved = drag;
            pan = drag = false;
            board.Capture = false;
            if (moved && selected != null)
            {
                var q = graph.positions[selected];
                if (original != q)
                {
                    host.history.Add(Store.Pack(P));
                    selected.mapX = (int)q.X;
                    selected.mapY = (int)q.Y;
                    selected.placed = true;
                    status.Text = "● Изменено";
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == (Keys.Control | Keys.S))
            {
                Safe(Commit);
                return true;
            }

            if (k == (Keys.Control | Keys.Z) || k == (Keys.Control | Keys.Y))
            {
                HistoryStep(k == (Keys.Control | Keys.Z));
                return true;
            }

            if (k == (Keys.Control | Keys.F))
            {
                lookup.Focus();
                lookup.SelectAll();
                return true;
            }

            if (k == Keys.Escape)
            {
                Close();
                return true;
            }

            if (k == Keys.Enter && board.Focused && selected != null)
            {
                Jump(selected, chosen == null ? null : chosen.ev, chosen == null ? null : chosen.option);
                return true;
            }

            return base.ProcessCmdKey(ref m, k);
        }

        void DrawText(Graphics g, string text, RectangleF rect, Color color, float size, bool bold = false, bool center = false)
        {
            using (var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat
            {
                Alignment = center ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            }

            )
                g.DrawString(text, font, brush, rect, format);
        }

        void BoxFill(Graphics g, RectangleF r, float radius, Color fill, Color line, float stroke)
        {
            using (var path = Shape.Box(r, radius))
            using (var b = new SolidBrush(fill))
            using (var pen = new Pen(line, stroke))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
        }

        void PaintPlot(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            badges.Clear();
            labels.Clear();
            curves.Clear();
            if (graph == null || graph.positions.Count == 0)
                return;
            float step = 32 * zoom;
            while (step < 16)
                step *= 2;
            using (var dots = new SolidBrush(C("303141")))
                for (float x = dx % step; x < board.Width; x += step)
                    for (float y = dy % step; y < board.Height; y += step)
                        g.FillEllipse(dots, x, y, 2, 2);
            g.TranslateTransform(dx, dy);
            g.ScaleTransform(zoom, zoom);
            var topLeft = World(Point.Empty);
            var view = new RectangleF(topLeft.X, topLeft.Y, board.Width / zoom, board.Height / zoom);
            var colors = new Dictionary<Link, Color>();
            foreach (var edge in graph.links)
            {
                if (edge.to == null || !ShowLine(edge))
                    continue;
                var a = graph.positions[edge.from];
                var b = graph.positions[edge.to];
                var outList = graph.exits[edge.from];
                var ins = graph.entries[edge.to];
                float start = (outList.IndexOf(edge) + 1f) / (outList.Count + 1) * W - W / 2;
                float finish = (ins.IndexOf(edge) + 1f) / (ins.Count + 1) * W - W / 2;
                bool down = b.Y - a.Y > H + 12;
                PointF[] pts;
                float sideSign = b.X >= a.X ? 1 : -1;
                if (down)
                {
                    float mid = (a.Y + b.Y) * .5f;
                    pts = new[]
                    {
                        new PointF(a.X + start, a.Y + H / 2),
                        new PointF(a.X + start, mid + 15),
                        new PointF(b.X + finish, mid - 15),
                        new PointF(b.X + finish, b.Y - H / 2)
                    };
                }
                else if (Math.Abs(b.Y - a.Y) < H && Math.Abs(b.X - a.X) > W + 12)
                {
                    float x = (a.X + b.X) / 2;
                    pts = new[]
                    {
                        new PointF(a.X + sideSign * W / 2, a.Y),
                        new PointF(x, a.Y),
                        new PointF(x, b.Y),
                        new PointF(b.X - sideSign * W / 2, b.Y)
                    };
                }
                else
                {
                    var sign = a.X <= 0 ? -1 : 1;
                    float far = sign < 0 ? Math.Min(a.X, b.X) - W / 2 - 115 : Math.Max(a.X, b.X) + W / 2 + 115;
                    pts = new[]
                    {
                        new PointF(a.X + sign * W / 2, a.Y - 19),
                        new PointF(far, a.Y - 42),
                        new PointF(far, b.Y + 42),
                        new PointF(b.X + sign * W / 2, b.Y + 19)
                    };
                }

                curves[edge] = pts;
                bool hot = chosen == edge || route.Contains(edge);
                var c = hot ? sea : edge.fallback ? amber : edge.option != null ? violet : gray;
                if (!hot && graph.complete && !graph.used.Contains(edge))
                    c = Color.FromArgb(158, c);
                colors[edge] = c;
                using (var pen = new Pen(c, hot ? 4.5f : 2.6f))
                {
                    if (edge.fallback)
                        pen.DashStyle = DashStyle.Dash;
                    g.DrawBeziers(pen, pts);
                }

                var last = pts[3];
                double ang = Math.Atan2(last.Y - pts[2].Y, last.X - pts[2].X);
                using (var br = new SolidBrush(c))
                    g.FillPolygon(br, new[] { last, new PointF(last.X - (float)Math.Cos(ang - .48) * 14, last.Y - (float)Math.Sin(ang - .48) * 14), new PointF(last.X - (float)Math.Cos(ang + .48) * 14, last.Y - (float)Math.Sin(ang + .48) * 14) });
                if (edge.option == null && !edge.fallback && edge.title == "Переход")
                    continue;
                var cx = (pts[0].X + 3 * pts[1].X + 3 * pts[2].X + pts[3].X) / 8;
                var cy = (pts[0].Y + 3 * pts[1].Y + 3 * pts[2].Y + pts[3].Y) / 8;
                float width = Math.Min(224, Math.Max(75, edge.title.Length * 8.5f + 35));
                if (!down && a != b && Math.Abs(a.Y - b.Y) < H)
                {
                    width = Math.Min(width, Math.Max(78, Math.Abs(a.X - b.X) - W - 8));
                    cy -= 23;
                }

                var chip = new RectangleF(cx - width / 2, cy - 15, width, 30);
                for (int n = 0; n < 6 && labels.Values.Any(rect => rect.IntersectsWith(chip)); n++)
                    chip.Y += 32;
                labels[edge] = chip;
            }

            if (zoom > .28f)
                foreach (var kv in labels)
                {
                    var edge = kv.Key;
                    var r = kv.Value;
                    if (!view.IntersectsWith(r))
                        continue;
                    BoxFill(g, r, 9, C("222333"), colors[edge], 1);
                    DrawText(g, (edge.option != null && edge.option.gate.tests.Any() ? "◇ " : "") + edge.title, r, colors[edge], 14, true, true);
                }

            int number = 0;
            foreach (var sc in P.Scenes())
            {
                number++;
                var r = Rect(sc);
                if (!r.IntersectsWith(view))
                    continue;
                bool start = sc.id == P.start, finish = Plot.End(sc), focus = selected == sc;
                bool bad = issues.Any(i => i.scene == sc && i.msg.StartsWith("Ошибка"));
                bool warn = issues.Any(i => i.scene == sc && i.msg.StartsWith("Предупреждение"));
                Color c = bad ? red : warn ? amber : finish ? sea : start ? C("80C7FF") : violet;
                bool on = route.Any(e => e.from == sc || e.to == sc);
                BoxFill(g, r, 16, focus ? C("342957") : C("212331"), focus ? violet : on ? sea : bad || warn ? c : C("393D54"), focus ? 3 : 2);
                if (zoom < .20f)
                    continue;
                string role = finish ? "ФИНАЛ" : start ? "СТАРТ" : sc.events.Any(t => t.kind == "Выбор") ? "ВЫБОР" : "СЦЕНА";
                DrawText(g, number.ToString("00") + "    " + role, new RectangleF(r.X + 16, r.Y + 7, 142, 25), c, 14, true);
                string info = bad ? "Ошибка" : warn ? "Проверить" : (sc.gate.tests.Any() ? "◇  " : "") + (finish && sc.ending != Story.Ends[0] ? sc.ending : sc.gate.tests.Any() ? "Условие" : "");
                DrawText(g, info, new RectangleF(r.Right - 126, r.Y + 7, 122, 25), c, 14, true, true);
                DrawText(g, sc.name, new RectangleF(r.X + 16, r.Y + 33, W - 28, 34), ink, 21, true);
                DrawText(g, chapters[sc], new RectangleF(r.X + 16, r.Y + 68, W - 34, 22), muted, 14);
                if (DrawBadges(g, sc, r))
                    continue;
                DrawText(g, "Реплики  " + sc.events.Count(t => t.kind == "Реплика") + "     /     Выходы  " + graph.exits[sc].Count, new RectangleF(r.X + 16, r.Y + 91, W - 36, 23), gray, 14);
            }
        }

        public void Smoke(string root)
        {
            WindowState = FormWindowState.Normal;
            Size = new Size(1640, 1030);
            Show();
            Application.DoEvents();
            Fit();
            SelectNode(P.Scenes().First(s => s.name == "Обратная связь"), null);
            board.Refresh();
            SmokeAnchors(root);
            using (var b = new Bitmap(Width, Height))
            {
                DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                b.Save(Path.Combine(root, "graph.png"));
            }

            var id = selected.id;
            var q = graph.positions[selected];
            int x = (int)(dx + q.X * zoom), y = (int)(dy + q.Y * zoom);
            var answer = graph.exits[selected].First();
            var rect = labels[answer];
            if (LinkAt(new PointF(rect.X + rect.Width / 2, rect.Y + rect.Height / 2)) != answer)
                throw new Exception("Edge selection");
            var oldZoom = zoom;
            ScaleAt(1.25f, Center());
            if (zoom <= oldZoom)
                throw new Exception("Map zoom");
            Fit();
            Down(board, new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
            Motion(board, new MouseEventArgs(MouseButtons.Left, 1, x + 22, y + 18, 0));
            ReleaseMove();
            if (!selected.placed || selected.id != id)
                throw new Exception("Map drag");
            HistoryStep(true);
            if (selected.placed)
                throw new Exception("Map undo");
            HistoryStep(false);
            if (!selected.placed)
                throw new Exception("Map redo");
            HistoryStep(true);
            if (!graph.complete || graph.Route(P.Scenes().First(s => s.ending == "Хорошая")).Count < 3)
                throw new Exception("Route");
            var start = graph.index[P.start];
            var branch = graph.exits[start][0];
            var originalTarget = branch.to.id;
            Modify(() => branch.Redirect(start), start.id);
            if (!issues.Any(i => i.msg.Contains("Цикл")))
                throw new Exception("New loop");
            HistoryStep(true);
            if (graph.exits[graph.index[P.start]][0].to.id != originalTarget)
                throw new Exception("Undo redirect");
            Close();
        }
    }
}
