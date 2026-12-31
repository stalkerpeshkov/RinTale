using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

public partial class Studio
{
    public void SmokeDesign(string dir)
    {
        using (var d = new Designer(this))
        {
            d.Show();
            if(d.WindowState!=FormWindowState.Normal || !d.ShowIcon || d.Icon!=Brand.AppIcon)throw new Exception("Designer icon");
            using(var image=new Bitmap(d.Width, d.Height)){
                d.DrawToBitmap(image,new Rectangle(Point.Empty,d.Size));
                image.Save(Path.Combine(dir,"designer-brand.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            d.Smoke(dir);
            if (Store.Pack(p) != saved)
                throw new Exception("Designer undo mismatch");
            d.Close();
        }
    }

    void EditDesign()
    {
        using (var form = new Designer(this))
            form.ShowDialog(this);
        RefreshAll();
    }

    partial class Designer : RinWindow
    {
        Studio owner;
        Project P
        {
            get
            {
                return owner.p;
            }
        }

        LayoutScreen screen;
        Layer layer;
        ListBox pages = Box(), layers = Box();
        FlowLayoutPanel props = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(10),
            BackColor = surface
        };
        Canvas board = new Canvas
        {
            Dock = DockStyle.Fill,
            BackColor = bg
        };
        Label note = Lab(""), caption = Lab(""), count = Lab("");
        ComboBox theme, kind, state;
        CheckBox grid, preview;
        bool updating, drag, sizeMode;
        Point start;
        Rectangle initial;
        float zoom = 1;
        int ox, oy;
        string snapshot = "";
        Stack<string> trail = new Stack<string>();
        Dictionary<string, Image> cache = new Dictionary<string, Image>();
        Layer over;
        static ComboBox SelectBox(IEnumerable<string> list, int width)
        {
            var c = new StudioPicker
            {
                Width = width,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = field,
                ForeColor = ink,
                Margin = new Padding(4, 8, 4, 4)
            };
            StylePicker(c);
            c.Items.AddRange(list.Cast<object>().ToArray());
            if (c.Items.Count > 0)
                c.SelectedIndex = 0;
            return c;
        }

        static CheckBox ToggleBox(string label, bool yes)
        {
            return new CheckBox
            {
                AutoSize = true,
                Text = label,
                Checked = yes,
                Margin = new Padding(9, 10, 5, 4),
                ForeColor = ink
            };
        }

        public Designer(Studio host)
        {
            owner = host;
            screen = P.screens[0];
            layer = screen.layers.FirstOrDefault(a => a.action == "start");
            Text = "RinTale    /    Конструктор интерфейса    /    " + P.name;
            Font = new Font("Segoe UI", 10);
            BackColor = bg;
            ForeColor = ink;
            MinimumSize = new Size(1100, 690);
            Size = new Size(1530, 910);
            OpenWindowed(host);
            DarkScroll(props);
            var top = Bar();
            top.Controls.Add(Lab("◈   ИНТЕРФЕЙС   /   1.3.0", true));
            top.Controls.Add(Btn("Сохранить", Commit, true));
            top.Controls.Add(Btn("↶", () => Undo(true)));
            top.Controls.Add(Btn("↷", () => Undo(false)));
            top.Controls.Add(Lab("Шаблон"));
            theme = SelectBox(Design.Themes, 182);
            top.Controls.Add(theme);
            top.Controls.Add(Btn("Применить", () =>
            {
                if (Yes("Заменить слои и оформление текущего экрана?"))
                    Edit(() =>
                    {
                        Design.Template(P, screen, theme.SelectedIndex);
                        layer = null;
                    });
            }));
            top.Controls.Add(Btn("Всем экранам", () =>
            {
                if (Yes("Перестроить все встроенные экраны? Пользовательские экраны сохранятся."))
                    Edit(() =>
                    {
                        foreach (var s in P.screens.Where(t => Design.Keys.Contains(t.key)))
                            Design.Template(P, s, theme.SelectedIndex);
                        layer = null;
                    });
            }));
            top.Controls.Add(Btn("Готово", Close));
            top.Controls.Add(note);
            var left = new Panel
            {
                Dock = DockStyle.Left,
                Width = 251,
                BackColor = surface
            };
            var right = new Panel
            {
                Dock = DockStyle.Right,
                Width = 322,
                BackColor = surface
            };
            var mid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(6, 0, 6, 0)
            };
            Controls.Add(mid);
            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(top);
            PaintList(pages);
            PaintList(layers);
            pages.ItemHeight = 31;
            layers.ItemHeight = 31;
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                Size = new Size(248, 770),
                SplitterDistance = 445,
                Panel1MinSize = 135,
                Panel2MinSize = 145
            };
            left.Controls.Add(split);
            split.Panel1.Controls.Add(pages);
            split.Panel2.Controls.Add(layers);
            var pg = Bar();
            pg.Controls.Add(Lab("ЭКРАНЫ", true));
            pg.Controls.Add(Btn("+ Свой", Custom));
            pg.Controls.Add(Btn("−", DelPage));
            split.Panel1.Controls.Add(pg);
            var lr = Bar();
            lr.Controls.Add(Lab("СЛОИ", true));
            lr.Controls.Add(Btn("↑", () => Shift(1)));
            lr.Controls.Add(Btn("↓", () => Shift(-1)));
            lr.Controls.Add(Btn("×", Remove));
            split.Panel2.Controls.Add(lr);
            pages.SelectedIndexChanged += (s, e) =>
            {
                if (!updating && pages.SelectedIndex >= 0)
                {
                    screen = P.screens[pages.SelectedIndex];
                    layer = null;
                    trail.Clear();
                    Sync();
                }
            };
            layers.SelectedIndexChanged += (s, e) =>
            {
                if (!updating)
                {
                    marked.Clear();
                    foreach(Layer item in layers.SelectedItems)marked.Add(item.id);
                    layer=layers.SelectedItem as Layer;
                    Hint();
                    Inspector();
                    board.Invalidate();
                }
            };
            right.Controls.Add(props);
            var rh = Bar();
            rh.Controls.Add(Btn("Экран", () =>
            {
                layer = null;
                Sync();
            }));
            rh.Controls.Add(Btn("Свойства слоя", () =>
            {
                layer = layer ?? screen.layers.LastOrDefault();
                Sync();
            }));
            right.Controls.Add(rh);
            mid.Controls.Add(board);
            var header = Bar();
            header.Controls.Add(caption);
            header.Controls.Add(Lab("Состояние"));
            state = SelectBox(new[] { "Обычное", "Наведение", "Нажатие", "Недоступно" }, 128);
            state.SelectedIndexChanged += (s, e) => board.Invalidate();
            header.Controls.Add(state);
            grid = ToggleBox("Сетка", false);
            preview = ToggleBox("Проверка", false);
            header.Controls.Add(grid);
            header.Controls.Add(preview);
            grid.CheckedChanged += (s, e) => board.Invalidate();
            preview.CheckedChanged += (s, e) =>
            {
                trail.Clear();
                board.Invalidate();
                Hint();
            };
            SetupLayout(mid);
            mid.Controls.Add(header);
            var foot = Bar();
            foot.Dock = DockStyle.Bottom;
            kind = SelectBox(Design.Types, 147);
            foot.Controls.Add(kind);
            foot.Controls.Add(Btn("+ Слой", AddLayer, true));
            foot.Controls.Add(Btn("Копия", CopyLayer));
            foot.Controls.Add(Btn("По центру", () =>
            {
                if (marked.Count>0)
                {
                    var r=Composition.Box(Selected);
                    Nudge((1920-r.Width)/2-r.X,(1080-r.Height)/2-r.Y);
                }
            }));
            foot.Controls.Add(count);
            mid.Controls.Add(foot);
            board.Paint += (s, e) => DrawBoard(e.Graphics);
            board.MouseDown += Down;
            board.MouseMove += Motion;
            board.MouseUp += (s, e) => EndDrag();
            board.MouseCaptureChanged += (s, e) =>
            {
                if (!board.Capture)
                    EndDrag();
            };
            FormClosing += (s, e) =>
            {
                if (P == null)
                    return;
                if (Store.Pack(P) != owner.saved)
                {
                    var ans = MessageBox.Show("Сохранить проект на диск? При выборе «Нет» изменения останутся в редакторе.", "RinTale", MessageBoxButtons.YesNoCancel);
                    if (ans == DialogResult.Cancel)
                        e.Cancel = true;
                    if (ans == DialogResult.Yes)
                        try
                        {
                            Commit();
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(ex.Message);
                            e.Cancel = true;
                        }
                }
            };
            FormClosed += (s, e) =>
            {
                foreach (var im in cache.Values)
                    im.Dispose();
                foreach (var f in fonts.Values)
                    f.Dispose();
            };
            Sync();
        }

        void Commit()
        {
            owner.Save();
            note.Text = "✓  Сохранено";
        }

        void Hint()
        {
            RefreshSelection();
            count.Text = preview.Checked ? "Переходы по кнопкам · ПКМ назад" : Target.Width+" × "+Target.Height+"   /   " + screen.layers.Count + " слоёв";
        }

        void Sync()
        {
            updating = true;
            pages.BeginUpdate();
            layers.BeginUpdate();
            pages.Items.Clear();
            layers.Items.Clear();
            pages.Items.AddRange(P.screens.Cast<object>().ToArray());
            pages.SelectedItem = screen;
            layers.Items.AddRange(screen.layers.AsEnumerable().Reverse().Cast<object>().ToArray());
            if(layer==null || !marked.Contains(layer.id))marked.Clear();
            marked.RemoveWhere(id=>!screen.layers.Any(t=>t.id==id));
            if(layer!=null && screen.layers.Contains(layer))marked.Add(layer.id);
            for(int i=0;i<layers.Items.Count;i++)
                if(marked.Contains(((Layer)layers.Items[i]).id))layers.SetSelected(i,true);
            pages.EndUpdate();
            layers.EndUpdate();
            if(layers.SelectedIndex>=0)layers.TopIndex=Math.Max(0,layers.SelectedIndex-1);
            theme.SelectedItem = screen.theme;
            caption.Text = screen.name;
            over = null;
            updating = false;
            Hint();
            Inspector();
            board.Invalidate();
        }

        void Record(string old)
        {
            if (old != Store.Pack(P))
            {
                owner.history.Add(old);
                note.Text = "●  Изменено";
            }
        }

        void Edit(Action f)
        {
            var old = Store.Pack(P);
            f();
            Record(old);
            Sync();
        }

        void Undo(bool back)
        {
            string id = layer == null ? "" : layer.id, key = screen.key;
            owner.p = owner.history.Step(P, back);
            screen = P.screens.FirstOrDefault(s => s.key == key) ?? P.screens.First();
            layer = screen.layers.Find(a => a.id == id);
            note.Text = Store.Pack(P) == owner.saved ? "✓  Сохранено" : "●  Изменено";
            Sync();
        }

        void Custom()
        {
            string t = Ask("Название нового экрана", "Дополнительно");
            if (t == "")
                return;
            Edit(() =>
            {
                screen = new LayoutScreen
                {
                    name = t
                };
                screen.key = "ui_" + screen.id;
                Design.Template(P, screen, 0);
                P.screens.Add(screen);
                layer = null;
            });
        }

        void DelPage()
        {
            if (Design.Keys.Contains(screen.key))
            {
                MessageBox.Show("Можно удалить только свой экран.");
                return;
            }

            if (Yes("Удалить экран и переназначить его кнопки на «Назад»?"))
                Edit(() =>
                {
                    foreach (var a in P.screens.SelectMany(s => s.layers).Where(a => a.action == screen.key))
                        a.action = "back";
                    P.screens.Remove(screen);
                    screen = P.screens[0];
                    layer = null;
                });
        }

        void Shift(int d)
        {
            if(marked.Count>1)throw new Exception("Для изменения порядка выберите один слой.");
            if (layer != null)
                Edit(() => Reorder(screen.layers, layer, d));
        }

        void Remove()
        {
            if (layer != null && (marked.Count<2 || Yes("Удалить выбранные слои ("+marked.Count+")?")))
                Edit(() =>
                {
                    screen.layers.RemoveAll(t=>marked.Contains(t.id));
                    layer = null;
                });
        }

        void CopyLayer()
        {
            if(layer==null)return;
            var current=Selected;
            if(current.Length==0)return;
            Edit(()=>{
                var offset=Composition.Limit(Composition.Box(current),24,24);
                marked.Clear();
                foreach(var item in current)
                {
                    layer=Store.Copy(item);
                    Renew(layer);
                    layer.x+=offset.X;layer.y+=offset.Y;
                    screen.layers.Add(layer);
                    marked.Add(layer.id);
                }
            });
        }

        void AddLayer()
        {
            string k = kind.Text;
            if ((k == "Имя" || k == "Реплика") && screen.key != "say" || k == "Ответы" && screen.key != "choice" || k == "Слоты" && screen.key != "load" && screen.key != "save")
            {
                MessageBox.Show("Этот слой доступен только на соответствующем игровом экране.");
                return;
            }

            if (new[]
            {
                "Имя",
                "Реплика",
                "Ответы"
            }.Contains(k) && screen.layers.Any(a => a.type == k))
            {
                MessageBox.Show("Такой слой уже есть.");
                return;
            }

            Edit(() =>
            {
                bool big = new[]
                {
                    "Титры",
                    "Слоты",
                    "Настройки",
                    "Журнал",
                    "Ответы"
                }.Contains(k);
                bool wide = new[]
                {
                    "Иллюстрация",
                    "Изображение",
                    "Панель"
                }.Contains(k);
                layer = Design.New(k, k, Array.IndexOf(Design.Themes, screen.theme), big ? 160 : 690, big ? 180 : 400, big ? 1600 : 540, big ? 720 : wide ? 295 : 108, 32);
                if (k == "Иллюстрация" || k == "Изображение" || k == "Трек")
                {
                    var a = P.assets.FirstOrDefault(x => Store.Valid(k == "Трек" ? "Музыка" : "Фоны", x.file));
                    if (a != null)
                        layer.image = a.id;
                }

                screen.layers.Add(layer);
            });
        }

        void Put(Control c)
        {
            props.Controls.Add(c);
        }

        void Head(string s)
        {
            var h = Lab(s, true);
            h.ForeColor = C("C4ADFF");
            Put(h);
        }

        void Field(string title, string value, Action<string> set, bool multi = false)
        {
            Put(Lab(title));
            var t = new TextBox
            {
                Text = value,
                Width = 266,
                Multiline = multi,
                Height = multi ? 83 : 29,
                BackColor = field,
                ForeColor = ink,
                BorderStyle = BorderStyle.FixedSingle,
                ScrollBars = multi ? ScrollBars.Vertical : ScrollBars.None
            };
            bool first = true;
            t.Leave += (s, e) => first = true;
            t.TextChanged += (s, e) =>
            {
                if (updating)
                    return;
                if (first)
                {
                    owner.history.Add(Store.Pack(P));
                    first = false;
                }

                set(t.Text);
                note.Text = "●  Изменено";
                board.Invalidate();
                pages.Invalidate();
                layers.Invalidate();
            };
            Put(t);
        }

        void Pick(string title, string[] labels, string[] keys, string value, Action<string> set, bool redraw = false)
        {
            Put(Lab(title));
            var box = SelectBox(labels, 266);
            box.SelectedIndex = Array.IndexOf(keys, value);
            box.SelectionChangeCommitted += (s, e) =>
            {
                var old = Store.Pack(P);
                set(keys[box.SelectedIndex]);
                Record(old);
                board.Invalidate();
                if (redraw)
                    BeginInvoke((Action)Inspector);
            };
            Put(box);
        }

        void Options(string title, string[] options, string value, Action<string> set)
        {
            Pick(title, options, options, value, set);
        }

        void Media(string title, string category, string value, Action<string> set)
        {
            var all = P.assets.Where(a => Store.Valid(category, a.file)).ToArray();
            Pick(title, new[] { "—" }.Concat(all.Select(a => a.name)).ToArray(), new[] { "" }.Concat(all.Select(a => a.id)).ToArray(), value, set);
        }

        void Flag(string name, bool value, Action<bool> set)
        {
            var box = ToggleBox(name, value);
            box.CheckedChanged += (s, e) =>
            {
                if (updating)
                    return;
                var old = Store.Pack(P);
                set(box.Checked);
                Record(old);
                board.Invalidate();
                layers.Invalidate();
            };
            Put(box);
        }

        void Number(string name, int v, int min, int max, Action<int> set, bool rebuild = false)
        {
            var row = new FlowLayoutPanel
            {
                Size = new Size(270, 34),
                WrapContents = false
            };
            var l = Lab(name);
            l.AutoSize = false;
            l.Size = new Size(139, 25);
            row.Controls.Add(l);
            var n = new NumericUpDown
            {
                Width = 106,
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, v)),
                BackColor = field,
                ForeColor = ink
            };
            n.ValueChanged += (s, e) =>
            {
                if (updating)
                    return;
                var old = Store.Pack(P);
                set((int)n.Value);
                Record(old);
                board.Invalidate();
                if (layer != null)
                {
                    updating = true;
                    foreach (var slotRow in props.Controls.OfType<FlowLayoutPanel>())
                    {
                        var box = slotRow.Controls.OfType<NumericUpDown>().FirstOrDefault();
                        if (box != null && slotRow.Controls[0].Text == "X")
                            box.Value = layer.x;
                        if (box != null && slotRow.Controls[0].Text == "Y")
                            box.Value = layer.y;
                    }

                    updating = false;
                }
            };
            if (rebuild)
                n.Leave += (s, e) =>
                {
                    if (!updating && !n.IsDisposed)
                        board.Invalidate();
                };
            row.Controls.Add(n);
            Put(row);
        }

        void Swatch(string title, string value, Action<string> set)
        {
            var b = Btn(title + "    " + value, () =>
            {
            });
            b.BackColor = ColorTranslator.FromHtml(value);
            b.ForeColor = b.BackColor.GetBrightness() > .62 ? Color.Black : Color.White;
            b.Click += (s, e) =>
            {
                using (var d = new ColorDialog
                {
                    Color = b.BackColor,
                    FullOpen = true
                }

                )
                    if (d.ShowDialog() == DialogResult.OK)
                    {
                        var old = Store.Pack(P);
                        var hex = "#" + (d.Color.ToArgb() & 0xffffff).ToString("X6");
                        set(hex);
                        Record(old);
                        b.BackColor = d.Color;
                        b.ForeColor = b.BackColor.GetBrightness() > .62 ? Color.Black : Color.White;
                        b.Text = title + "    " + hex;
                        board.Invalidate();
                    }
            };
            Put(b);
        }

        void Inspector()
        {
            updating = true;
            props.SuspendLayout();
            Clear(props);
            props.AutoScrollPosition = Point.Empty;
            var a = layer;
            var sc = screen;
            if (a == null)
            {
                Head("Оформление экрана");
                Field("Название в редакторе", sc.name, v =>
                {
                    sc.name = v;
                    caption.Text = v;
                });
                if (!Design.Overlay(sc.key))
                {
                    Swatch("Фон", sc.background, v => sc.background = v);
                    Media("Фоновое изображение", "Фоны", sc.picture, v => sc.picture = v);
                    Number("Затемнение, %", sc.shade, 0, 100, v => sc.shade = v);
                    Media("Музыка", "Музыка", sc.music, v => sc.music = v);
                }

                Put(Lab("Сначала добавьте файлы в «Ресурсы»."));
                Put(Lab("Слой выше в списке рисуется поверх."));
            }
            else
            {
                if(marked.Count>1)Head("Свойства одного слоя");
                Head(a.type);
                Field("Подпись", a.name, v => a.name = v, a.type == "Текст" || a.type == "Титры");
                if (a.type == "Награда")
                    Field("Описание", a.description, v => a.description = v, true);
                if (a.type == "Кнопка")
                {
                    var dest = P.screens.Where(s => !Design.Overlay(s.key)).ToArray();
                    Pick("Действие", Design.ActionTitles.Concat(dest.Select(t => "Экран · " + t.name)).ToArray(), Design.Actions.Concat(dest.Select(t => t.key)).ToArray(), a.action, v => a.action = v);
                    Flag("Активна", a.active, v => a.active = v);
                }

                if (new[]
                {
                    "Иллюстрация",
                    "Изображение",
                    "Награда"
                }.Contains(a.type))
                    Media("Изображение", "Фоны", a.image, v => a.image = v);
                if (a.type == "Трек")
                    Media("Аудиозапись", "Музыка", a.image, v => a.image = v);
                if (new[]
                {
                    "Кнопка",
                    "Трек",
                    "Иллюстрация",
                    "Награда"
                }.Contains(a.type))
                    Pick("Открыть после входа в сцену", new[] { "Доступно сразу" }.Concat(P.Scenes().Select(t => t.name)).ToArray(), new[] { "" }.Concat(P.Scenes().Select(t => t.id)).ToArray(), a.unlock, v => a.unlock = v);
                Flag("Показывать слой", a.visible, v => a.visible = v);
                Head("Положение и размер");
                Number("X", a.x, 0, 1920, v => a.x = Math.Min(1920 - a.w, v));
                Number("Y", a.y, 0, 1080, v => a.y = Math.Min(1080 - a.h, v));
                Number("Ширина", a.w, 16, 1920, v => ResizeLayer(a, v, a.h));
                Number("Высота", a.h, 16, 1080, v => ResizeLayer(a, a.w, v));
                Options("Привязка при изменении размера", Design.Anchors, a.anchor, v => a.anchor = v);
                Number("Видимость, %", a.opacity, 0, 100, v => a.opacity = v);
                if (a.type == "Слоты")
                {
                    Number("Столбцы", a.columns, 1, 6, v => a.columns = v);
                    Number("Строки", a.rows, 1, 5, v => a.rows = v);
                }

                if (a.type == "Титры")
                    Number("Прокрутка, с", a.seconds, 1, 600, v => a.seconds = v);
                if (a.type != "Панель" && a.type != "Изображение" && a.type != "Иллюстрация")
                {
                    Head("Типографика");
                    Media("Шрифт", "Шрифты", a.font, v => a.font = v);
                    Number("Кегль", a.size, 8, 200, v => a.size = v);
                    Options("Выравнивание", new[] { "Слева", "Центр", "Справа" }, a.align, v => a.align = v);
                    Number("Отступ", a.pad, 0, 100, v => a.pad = v);
                    Swatch("Текст", a.color, v => a.color = v);
                }

                if (new[]
                {
                    "Кнопка",
                    "Панель",
                    "Трек",
                    "Ответы",
                    "Награда",
                    "Слоты",
                    "Настройки"
                }.Contains(a.type))
                {
                    Head("Оформление");
                    Swatch("Заливка", a.fill, v => a.fill = v);
                    if (a.type != "Панель")
                    {
                        Swatch("Наведение", a.hover, v => a.hover = v);
                        Swatch("Нажатие", a.down, v => a.down = v);
                        Swatch("Недоступно", a.disabled, v => a.disabled = v);
                    }

                    Number("Скругление", a.radius, 0, 250, v => a.radius = v);
                    Number("Рамка", a.stroke, 0, 30, v => a.stroke = v);
                    Swatch("Цвет рамки", a.outline, v => a.outline = v);
                }

                Options("Появление", Design.Anim, a.animation, v => a.animation = v);
                if (new[]
                {
                    "Кнопка",
                    "Трек",
                    "Ответы",
                    "Иллюстрация"
                }.Contains(a.type))
                {
                    Media("Звук наведения", "Музыка", a.hoverSound, v => a.hoverSound = v);
                    Media("Звук нажатия", "Музыка", a.sound, v => a.sound = v);
                }

                Put(Lab("Поля текста · {название}, {автор}, {версия}"));
            }

            props.ResumeLayout(true);
            updating = false;
        }

        static void ResizeLayer(Layer a, int w, int h)
        {
            a.Resize(w, h);
            a.x = Math.Max(0, Math.Min(a.x, 1920 - a.w));
            a.y = Math.Max(0, Math.Min(a.y, 1080 - a.h));
        }

        Point World(Point v)
        {
            return new Point((int)((v.X - ox) / zx), (int)((v.Y - oy) / zy));
        }

        Layer Hit(Point q)
        {
            return screen.layers.LastOrDefault(a => a.visible && a.Bounds().Contains(q));
        }

        void Down(object o, MouseEventArgs e)
        {
            board.Focus();
            var q = World(e.Location);
            var a = Hit(q);
            if (preview.Checked)
            {
                string act = e.Button == MouseButtons.Right ? "back" : a == null || !a.active ? "" : a.action;
                if (act == "back" || act == "home")
                {
                    string prev = act == "back" && trail.Count > 0 ? trail.Pop() : "main_menu";
                    screen = P.screens.Find(s => s.key == prev) ?? P.screens[0];
                    layer = null;
                    Sync();
                }
                else if (P.screens.Any(s => s.key == act))
                {
                    trail.Push(screen.key);
                    screen = P.screens.Find(s => s.key == act);
                    layer = null;
                    Sync();
                }
                else if (Design.Actions.Contains(act))
                    count.Text = "В игре · " + Design.ActionTitles[Array.IndexOf(Design.Actions, act)];
                return;
            }

            if(e.Button!=MouseButtons.Left)return;
            if((ModifierKeys & Keys.Control)!=0 && a!=null)
            {
                if(!marked.Add(a.id))marked.Remove(a.id);
                layer=marked.Contains(a.id)?a:Selected.FirstOrDefault();
                Sync();
                return;
            }
            sizeMode = marked.Count==1 && layer != null && layer.visible && Math.Abs(q.X - layer.x - layer.w) < 12 / zoom && Math.Abs(q.Y - layer.y - layer.h) < 12 / zoom;
            if (!sizeMode)
                layer = a;
            Sync();
            if (layer == null)
                return;
            start = q;
            initial = layer.Bounds();
            origins.Clear();
            foreach(var item in Selected)origins.Add(item,new Point(item.x,item.y));
            envelope=Composition.Box(Selected);
            snapshot = Store.Pack(P);
            drag = true;
            board.Capture = true;
        }

        void Motion(object o, MouseEventArgs e)
        {
            var q = World(e.Location);
            if (!drag)
            {
                var next = Hit(q);
                if (over != next)
                {
                    over = next;
                    board.Invalidate();
                }

                board.Cursor = over == null ? Cursors.Default : preview.Checked ? Cursors.Hand : Cursors.SizeAll;
                return;
            }

            int dx = q.X - start.X, dy = q.Y - start.Y;
            if (sizeMode)
            {
                layer.w = Math.Min(1920-layer.x, Math.Max(16, Guided(initial.Right+dx,0,true,dx,out gx)-initial.Left));
                layer.h = Math.Min(1080-layer.y, Math.Max(16, Guided(initial.Bottom+dy,0,false,dy,out gy)-initial.Top));
            }
            else
            {
                int x=Guided(envelope.X+dx,envelope.Width,true,dx,out gx);
                int y=Guided(envelope.Y+dy,envelope.Height,false,dy,out gy);
                Point d=Composition.Limit(envelope,x-envelope.X,y-envelope.Y);
                foreach(var pair in origins)
                {
                    pair.Key.x=pair.Value.X+d.X;
                    pair.Key.y=pair.Value.Y+d.Y;
                }
            }

            count.Text = layer.x + " , " + layer.y + "   /   " + layer.w + " × " + layer.h;
            board.Invalidate();
        }

        void EndDrag()
        {
            if (!drag)
                return;
            drag = false;
            gx=gy=-1;
            origins.Clear();
            board.Invalidate();
            board.Capture = false;
            Record(snapshot);
            Inspector();
            Hint();
        }

        protected override bool ProcessCmdKey(ref Message m, Keys keys)
        {
            var code=keys & Keys.KeyCode;
            if(!preview.Checked && !drag && (board.Focused || layers.Focused) && marked.Count>0 &&
               (keys==code || keys==(code|Keys.Shift)) && (code==Keys.Left||code==Keys.Right||code==Keys.Up||code==Keys.Down))
            {
                int speed=(keys&Keys.Shift)!=0?10:1;
                Nudge(code==Keys.Left?-speed:code==Keys.Right?speed:0,code==Keys.Up?-speed:code==Keys.Down?speed:0);
                return true;
            }
            if(drag && keys==Keys.Escape)
            {
                foreach(var pair in origins){pair.Key.x=pair.Value.X;pair.Key.y=pair.Value.Y;}
                layer.w=initial.Width;layer.h=initial.Height;
                EndDrag();return true;
            }
            if(drag)return base.ProcessCmdKey(ref m,keys);
            if (keys == (Keys.Control | Keys.S))
            {
                Safe(Commit);
                return true;
            }

            if (keys == (Keys.Control | Keys.Z) || keys == (Keys.Control | Keys.Y))
            {
                Undo(keys == (Keys.Control | Keys.Z));
                return true;
            }

            if (!(FromHandle(m.HWnd) is TextBoxBase))
            {
                if (keys == Keys.Delete)
                {
                    Remove();
                    return true;
                }

                if (keys == (Keys.Control | Keys.D))
                {
                    CopyLayer();
                    return true;
                }
            }

            if (keys == Keys.Escape)
            {
                if (preview.Checked)
                    preview.Checked = false;
                else
                    Close();
                return true;
            }

            return base.ProcessCmdKey(ref m, keys);
        }

        void ImageAt(Graphics g, string key, Rectangle r, bool cover, float alpha = 1)
        {
            var asset = P.assets.Find(a => a.id == key);
            if (asset == null)
                return;
            if (!cache.ContainsKey(key))
            {
                try
                {
                    using (var im = Decode(Path.Combine(owner.root, asset.file)))
                        cache.Add(key, new Bitmap(im));
                }
                catch
                {
                    return;
                }
            }

            var img = cache[key];
            var saved = g.Save();
            g.SetClip(r, CombineMode.Intersect);
            float sw = (float)r.Width / img.Width, sh = (float)r.Height / img.Height, f = cover ? Math.Max(sw, sh) : Math.Min(sw, sh);
            int w = (int)(img.Width * f), h = (int)(img.Height * f);
            using (var attr = new System.Drawing.Imaging.ImageAttributes())
            {
                var mat = new System.Drawing.Imaging.ColorMatrix();
                mat.Matrix33 = alpha;
                attr.SetColorMatrix(mat);
                g.DrawImage(img, new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attr);
            }

            g.Restore(saved);
        }

        void DrawBoard(Graphics g)
        {
            DrawBoard(g,board.ClientSize,16,false,null);
        }

        void DrawBoard(Graphics g, Size area, int margin, bool clean, Layer sample)
        {
            overflow.Clear();
            var target=Target;
            float fit=Math.Max(.001f,Math.Min((area.Width-2f*margin)/target.Width,(area.Height-2f*margin)/target.Height));
            zx=fit*target.Width/1920f;zy=fit*target.Height/1080f;
            zoom=Math.Min(zx,zy);
            ox=(int)((area.Width-1920*zx)/2);
            oy=(int)((area.Height-1080*zy)/2);
            g.TranslateTransform(ox,oy);
            g.ScaleTransform(zx,zy);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var frame = new Rectangle(0, 0, 1920, 1080);
            g.SetClip(frame);
            Color baseColor = ColorTranslator.FromHtml(screen.background);
            using (var b = new SolidBrush(baseColor))
                g.FillRectangle(b, frame);
            var pic = screen.picture;
            if (Design.Overlay(screen.key))
                pic = P.assets.Where(a => a.category == "Фоны").Select(a => a.id).FirstOrDefault();
            if (!string.IsNullOrEmpty(pic))
            {
                var savedFrame=g.Save();
                g.ScaleTransform(zoom/zx,zoom/zy);
                ImageAt(g,pic,new Rectangle(0,0,(int)Math.Round(1920*zx/zoom),(int)Math.Round(1080*zy/zoom)),true);
                g.Restore(savedFrame);
                using (var b = new SolidBrush(Color.FromArgb((int)(screen.shade * 2.55), baseColor)))
                    g.FillRectangle(b, frame);
            }

            foreach (var a in screen.layers.Where(l => l.visible))
            {
                if(sample!=null && marked.Contains(a.id))
                {
                    var copy=Store.Copy(a);
                    Composition.Style(sample,copy);
                    Render(g,copy);
                }
                else Render(g,a);
            }
            if(clean)return;
            if (grid.Checked && !preview.Checked)
                using (var pen = new Pen(Color.FromArgb(36, Color.White), 1 / zoom))
                {
                    for (int x = 0; x < 1920; x += StepSize)
                        g.DrawLine(pen, x, 0, x, 1080);
                    for (int y = 0; y < 1080; y += StepSize)
                        g.DrawLine(pen, 0, y, 1920, y);
                }

            g.ResetClip();
            if(preview.Checked)return;
            foreach(var item in screen.layers.Where(t=>t.visible && (marked.Contains(t.id)||overflow.Contains(t.id))))
            {
                var rect=item.Bounds();
                using(var pen=new Pen(overflow.Contains(item.id)?C("FFB35B"):C("BFA4FF"),1.6f/zoom))
                    g.DrawRectangle(pen,rect);
                if(marked.Count==1 && item==layer)
                {
                    float d=5/zoom;
                    g.FillRectangle(Brushes.White,rect.Right-d,rect.Bottom-d,2*d,2*d);
                }
            }
            using(var pen=new Pen(C("56F2DF"),1.2f/zoom))
            {
                if(gx>=0)g.DrawLine(pen,gx,0,gx,1080);
                if(gy>=0)g.DrawLine(pen,0,gy,1920,gy);
            }
            if(!drag && !updating)
            {
                string summary=Target.Width+" × "+Target.Height+"   /   "+screen.layers.Count+" слоёв";
                count.Text=overflow.Count==0?summary:"Текст за рамкой · "+overflow.Count+"   /   оранжевый контур";
            }
        }

        Dictionary<string, System.Drawing.Text.PrivateFontCollection> fonts = new Dictionary<string, System.Drawing.Text.PrivateFontCollection>();
        FontFamily Family(string id)
        {
            if (id != "")
                try
                {
                    if (!fonts.ContainsKey(id))
                    {
                        var coll = new System.Drawing.Text.PrivateFontCollection();
                        coll.AddFontFile(Path.Combine(owner.root, P.assets.First(a => a.id == id).file));
                        fonts.Add(id, coll);
                    }

                    var f = fonts[id].Families.First();
                    if (f.IsStyleAvailable(FontStyle.Regular))
                        return f;
                }
                catch
                {
                }

            return Font.FontFamily;
        }

        void Render(Graphics g, Layer a)
        {
            Rectangle r = a.Bounds();
            var old = g.Save();
            g.ScaleTransform(zoom/zx,zoom/zy);
            r=Rectangle.FromLTRB((int)Math.Round(r.Left*zx/zoom),(int)Math.Round(r.Top*zy/zoom),
                (int)Math.Round(r.Right*zx/zoom),(int)Math.Round(r.Bottom*zy/zoom));
            g.SetClip(r, CombineMode.Intersect);
            int alpha = a.opacity * 255 / 100;
            Func<string, Color> color = hex => Color.FromArgb(alpha, ColorTranslator.FromHtml(hex));
            int st = preview.Checked ? (a == over ? 1 : 0) : marked.Contains(a.id) ? state.SelectedIndex : 0;
            string shade = !a.active || st == 3 ? a.disabled : st == 2 ? a.down : st == 1 ? a.hover : a.fill;
            string t = Design.Text(P, a.name);
            using (var font = new Font(Family(a.font), a.size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color(a.color)))
            using (var fmt = new StringFormat
            {
                Alignment = a.align == "Центр" ? StringAlignment.Center : a.align == "Справа" ? StringAlignment.Far : StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            }

            )
            {
                Action<string, Rectangle> write = (s, box) =>
                {
                    int off = Math.Min(a.pad, Math.Max(0, box.Width / 2 - 1));
                    box.Inflate(-off, 0);
                    if (box.Width > 0 && box.Height > 0)
                    {
                        int chars,lines;
                        g.MeasureString(s,font,box.Size,fmt,out chars,out lines);
                        if(chars<s.TrimEnd().Length || g.MeasureString(s,font,box.Width,fmt).Height>box.Height+1) overflow.Add(a.id);
                        g.DrawString(s, font, brush, box, fmt);
                    }
                };
                switch (a.type)
                {
                    case "Изображение":
                    case "Иллюстрация":
                        if(a.type=="Иллюстрация" && (st==3 || (stress.Checked && a.unlock!="")))
                        {
                            Shape.Paint(g,r,a,color(a.disabled),1);
                            write("Закрыто",r);
                            break;
                        }
                        if (a.image != "")
                            ImageAt(g, a.image, r, a.type == "Иллюстрация", a.opacity / 100f);
                        else
                            write("Выберите изображение", r);
                        break;
                    case "Панель":
                        Shape.Paint(g, r, a, color(shade), 1);
                        break;
                    case "Кнопка":
                    case "Трек":
                        Shape.Paint(g, r, a, color(shade), 1);
                        write(t, r);
                        break;
                    case "Награда":
                        Shape.Paint(g, r, a, color(shade), 1);
                        if (a.image != "")
                        {
                            ImageAt(g, a.image, new Rectangle(r.X, r.Y, r.Height, r.Height), false);
                            r.X += r.Height;
                            r.Width -= r.Height;
                        }

                        write(t + "\n" + a.description, r);
                        break;
                    case "Ответы":
                        for (int j = 0; j < 3; j++)
                        {
                            var rr = new Rectangle(r.X, r.Y + j * 107, r.Width, 94);
                            Shape.Paint(g, rr, a, color(j == 0 ? shade : a.fill), 1);
                            string option=t+" "+(j+1);
                            if(stress.Checked && j==0)
                                option=P.Events().SelectMany(v=>v.options).Select(v=>v.text).Concat(new[]{"Подождать ещё несколько минут и попытаться выяснить, кто оставил записку у двери"}).OrderByDescending(v=>v.Length).First();
                            if(rr.Bottom>r.Bottom)overflow.Add(a.id);
                            write(option,rr);
                        }

                        break;
                    case "Слоты":
                        int w = r.Width / a.columns, h = (r.Height - 78) / a.rows;
                        if (w > 15 && h > 15)
                            for (int i = 0; i < a.columns * a.rows; i++)
                            {
                                var rr = new Rectangle(r.X + i % a.columns * w, r.Y + i / a.columns * h, w - 12, h - 12);
                                Shape.Paint(g, rr, a, color(shade), 1);
                                write("  " + (i + 1) + "    ·    Пусто", rr);
                            }

                        write("←      1      →", new Rectangle(r.X, r.Bottom - 70, r.Width, 65));
                        break;
                    case "Настройки":
                        write("В окне          Полный экран", new Rectangle(r.X, r.Y, r.Width, 72));
                        int jn = 0;
                        foreach (var label in new[]
                        {
                            "Музыка",
                            "Звуки",
                            "Голоса",
                            "Скорость текста",
                            "Авточтение"
                        }

                        )
                        {
                            int y = r.Y + 94 + jn++ * 109;
                            write(label, new Rectangle(r.X, y, r.Width, 52));
                            using (var b = new SolidBrush(color(a.fill)))
                                g.FillRectangle(b, r.X, y + 62, r.Width * .92f, 25);
                            using (var b = new SolidBrush(color(a.hover)))
                                g.FillRectangle(b, r.X, y + 62, r.Width * .62f, 25);
                        }

                        break;
                    case "Журнал":
                        write(string.Join("\n\n", P.Events().Where(ev => ev.kind == "Реплика").Take(5).Select(ev => P.Title(ev.actor) + "     " + ev.name)), r);
                        break;
                    case "Имя":
                        write(P.actors.Count > 0 ? P.actors[0].name : t, r);
                        break;
                    case "Реплика":
                        var x = P.Events().FirstOrDefault(e => e.kind == "Реплика");
                        string phrase=x==null?t:x.name;
                        if(stress.Checked)
                            phrase=P.Events().Where(v=>v.kind=="Реплика"||v.kind=="Автор").Select(v=>v.name).Concat(new[]{"Я уже собирался уходить, когда из соседней комнаты донёсся знакомый голос. На секунду мне показалось, что я всё ещё сплю. Но на столе лежала та самая записка, которую я вчера оставил в кармане пальто."}).OrderByDescending(v=>v.Length).First();
                        write(phrase,r);
                        break;
                    default:
                        write(t, r);
                        break;
                }
            }

            g.Restore(old);
        }

        public void Smoke(string dir)
        {
            WindowState = FormWindowState.Normal;
            Size = new Size(1680, 960);
            Application.DoEvents();
            foreach (var s in P.screens)
            {
                screen = s;
                layer = null;
                Sync();
                foreach (var a in s.layers.GroupBy(v => v.type).Select(v => v.First()))
                {
                    layer = a;
                    Inspector();
                }

                board.Refresh();
            }

            screen = P.screens[0];
            layer = screen.layers.First(a => a.action == "start");
            Sync();
            Application.DoEvents();
            using (var b = new Bitmap(Width, Height))
            {
                DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                b.Save(Path.Combine(dir, "designer.png"));
            }

            LayoutSmoke(dir);
            board.Refresh();
            var id = layer.id;
            var x0 = layer.x;
            int dx = ox + (int)((layer.x + 45) * zoom), dy = oy + (int)((layer.y + 22) * zoom);
            Down(board, new MouseEventArgs(MouseButtons.Left, 1, dx, dy, 0));
            Motion(board, new MouseEventArgs(MouseButtons.Left, 1, dx + 10, dy, 0));
            EndDrag();
            if (layer.id != id || layer.x == x0)
                throw new Exception("Drag failed");
            Undo(true);
            if (layer.x != x0)
                throw new Exception("Undo drag failed");
            CopyLayer();
            Undo(true);
            preview.Checked = true;
            var nav = screen.layers.First(t => t.action == "gallery");
            Down(board, new MouseEventArgs(MouseButtons.Left, 1, ox + (int)((nav.x + 30) * zoom), oy + (int)((nav.y + 30) * zoom), 0));
            if (screen.key != "gallery")
                throw new Exception("gallery navigation");
            Down(board, new MouseEventArgs(MouseButtons.Right, 1, 5, 5, 0));
            if (screen.key != "main_menu")
                throw new Exception("back navigation");
            preview.Checked = false;
        }
    }
}
