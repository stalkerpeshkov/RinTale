using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using Player = System.Windows.Media.MediaPlayer;

public partial class Studio
{
    void ReadStory(bool here)
    {
        if (here && (page != "Сцены" || scene == null))
            throw new Exception("Выберите сцену и событие на вкладке «Сцены».");
        Stop();
        using (var window = new Reader(this, here ? scene : null, here ? ev : null))
        {
            window.ShowDialog(this);
            if (window.edit && window.run.frame.scene != null)
            {
                scene = window.run.frame.scene;
                ev = window.run.frame.current;
                Page("Сцены");
            }
        }
    }

    class Reader : RinWindow
    {
        readonly Studio host;
        readonly Project book;
        readonly Canvas stage = new Canvas { Dock = DockStyle.Fill, BackColor = Color.Black };
        readonly FlowLayoutPanel replies = Bar();
        readonly Label position = Lab("", true), audio = Lab("");
        readonly Timer pause = new Timer();
        readonly Timer motion=new Timer{Interval=50};
        readonly System.Collections.Generic.Dictionary<Ev,DateTime> times=new System.Collections.Generic.Dictionary<Ev,DateTime>();
        DateTime entered=DateTime.UtcNow;
        Scene activeScene;
        readonly Player[] tracks = new Player[3];
        readonly Ev[] cues = new Ev[3];
        readonly Button back, next, volume;
        readonly Scene initial;
        readonly Ev startEvent;
        bool silent;
        public bool edit;
        public readonly PreviewRun run;

        public Reader(Studio owner, Scene first, Ev from, bool mutedAudio = false)
        {
            host = owner;
            motion.Tick+=delegate{
                stage.Invalidate();
                if(activeScene==null||activeScene.weather=="Нет"&&(DateTime.UtcNow-entered).TotalMilliseconds>Math.Max(350,activeScene.panMs)&&times.All(pair=>(DateTime.UtcNow-pair.Value).TotalMilliseconds>pair.Key.moveMs))motion.Stop();
            };
            book = owner.p;
            initial = first;
            startEvent = from;
            silent = mutedAudio;
            run = new PreviewRun(book);
            Text = "Предпросмотр   /   " + book.name;
            Font = owner.Font;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = bg;
            MinimumSize = new Size(760, 520);
            var area = Screen.FromControl(owner).WorkingArea;
            ClientSize = new Size(Math.Min(1160, area.Width-40), Math.Min(760, area.Height-62));
            OpenWindowed(owner);
            var head = Bar();
            head.Controls.Add(Lab("▶   ПРЕДПРОСМОТР", true));
            head.Controls.Add(position);
            head.Controls.Add(audio);
            var bar = Bar();
            bar.Dock = DockStyle.Bottom;
            bar.Controls.Add(back = Btn("‹  Назад", () => { StopAudio(); run.Back(); UpdatePage(false); }));
            bar.Controls.Add(next = Btn("Дальше  ›", () => Advance(null), true));
            bar.Controls.Add(Btn("Заново", Restart));
            bar.Controls.Add(Btn("История", () => ShowInfo("История реплик", run.Transcript())));
            bar.Controls.Add(Btn("Переменные", VariablesNow));
            bar.Controls.Add(volume = Btn(silent ? "Включить звук" : "Выключить звук", ToggleSound));
            bar.Controls.Add(Btn("К событию", () => { edit = true; Close(); }));
            bar.Controls.Add(Btn("Закрыть   Esc", Close));
            replies.Dock = DockStyle.Bottom;
            replies.AutoSize = false;
            replies.AutoScroll = true;
            replies.WrapContents = false;
            replies.FlowDirection = FlowDirection.TopDown;
            replies.BackColor = bg;
            Controls.Add(stage);
            Controls.Add(replies);
            Controls.Add(bar);
            Controls.Add(head);
            stage.Paint += (s,e) => { if (run.frame != null) Render(e.Graphics, stage.ClientSize); };
            stage.MouseClick += (s,e) => { if (e.Button == MouseButtons.Left) Advance(null); };
            pause.Tick += (s,e) => { pause.Stop(); Advance(null); };
            Shown += (s,e) => Restart();
        }

        void Restart()
        {
            StopAudio();
            run.Start(initial, startEvent);
            UpdatePage();
        }

        public void Advance(Choice choice)
        {
            if (run.frame == null || run.frame.Finished || (choice == null && run.frame.options.Count > 0)) return;
            run.Next(choice);
            UpdatePage();
        }

        void VariablesNow()
        {
            var values = run.frame.values;
            string info = string.Join("\r\n", book.variables.Select(v => v.name + "   =   " + values[v.id]));
            ShowInfo("Переменные текущего прохождения", info == "" ? "В проекте нет переменных." : info);
        }

        void ShowInfo(string title, string info)
        {
            bool resume = pause.Enabled;
            pause.Stop();
            using (var dialog = new RinWindow { Text = title, StartPosition = FormStartPosition.CenterParent, Size = new Size(530,380) })
            {
                dialog.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                    Font = Font, BackColor = surface, ForeColor = ink, Text = info });
                dialog.ShowDialog(this);
            }
            if (resume) pause.Start();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (run.frame == null) return base.ProcessCmdKey(ref msg, key);
            if (key == Keys.Escape) { Close(); return true; }
            if (key == Keys.Left || key == Keys.Back) { back.PerformClick(); return true; }
            if (key == Keys.Space || key == Keys.Right || key == Keys.Enter && run.frame.options.Count == 0)
            { Advance(null); return true; }
            int i = (int)key - (int)Keys.D1;
            if (i >= 0 && i < 9 && i < run.frame.options.Count) { Advance(run.frame.options[i]); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        void UpdatePage(bool playPause = true)
        {
            pause.Stop();
            var f = run.frame;
            var e = f.current;
            position.Text = (f.scene == null ? "" : f.scene.name + "     /     " + (f.index+1) + " из " + f.scene.events.Count)
                + (initial == null ? "" : "    ·    локальный старт");
            back.Enabled = run.CanBack;
            next.Enabled = !f.Finished && f.options.Count == 0;
            next.Text = e != null && e.kind == "Пауза" ? "Пропустить" : "Дальше  ›";
            replies.SuspendLayout();
            Clear(replies);
            replies.Visible = f.options.Count > 0;
            int n = 0, height = 10;
            foreach (var opt in f.options)
            {
                var button = Btn((++n) + "    " + opt.text, () => Advance(opt), n == 1);
                button.MaximumSize = new Size(670, 0);
                replies.Controls.Add(button);
                height += button.PreferredSize.Height + 6;
            }
            replies.Height = Math.Min(190, height);
            replies.ResumeLayout();
            if (n > 0)
            {
                replies.AutoScrollPosition = Point.Empty;
                replies.Controls[0].Focus();
            }
            else stage.Select();
            if (playPause && e != null && e.kind == "Пауза" && !f.Finished)
            {
                pause.Interval = (int)Math.Max(1, Math.Min(2147483646, e.seconds*1000));
                pause.Start();
            }
            PlayFrame();
            if(activeScene!=f.scene){activeScene=f.scene;entered=DateTime.UtcNow;times.Clear();}
            foreach(var old in times.Keys.Except(f.cast).ToList())times.Remove(old);
            foreach(var x in f.cast)if(!times.ContainsKey(x))times[x]=DateTime.UtcNow;
            if(activeScene!=null&&(activeScene.weather!="Нет"||activeScene.shake||activeScene.panMs>0||f.cast.Any(x=>x.moveMs>0)))motion.Start();
            stage.Invalidate();
        }

        void ToggleSound()
        {
            silent = !silent;
            volume.Text = silent ? "Включить звук" : "Выключить звук";
            if (silent) StopAudio(); else PlayFrame();
        }

        void PlayFrame()
        {
            if (silent) return;
            var f = run.frame;
            Cue(0, f.Finished ? null : f.music);
            Cue(1, f.voice);
            if (f.sound != null || f.Finished) Cue(2, f.sound);
        }

        void Cue(int channel, Ev cue)
        {
            if (channel == 0 && cues[channel] == cue) return;
            try
            {
                if (tracks[channel] != null) tracks[channel].Close();
                tracks[channel] = null;
                cues[channel] = cue;
                if (cue == null) return;
                var file = book.assets.First(a => a.id == cue.asset);
                var player = tracks[channel] = new Player();
                player.MediaFailed += (s,e) => { if (!IsDisposed && tracks[channel] == player) audio.Text = "Нет звука · " + file.name; };
                if (channel == 0 && cue.loop)
                    player.MediaEnded += (s,e) => { if (tracks[0] == player) { player.Position = TimeSpan.Zero; player.Play(); } };
                player.Open(new Uri(Path.GetFullPath(Path.Combine(host.root, file.file))));
                player.Play();
            }
            catch { audio.Text = "Аудио недоступно"; }
        }

        void StopAudio()
        {
            for (int i = 0; i < 3; i++) Cue(i,null);
            audio.Text = "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { motion.Dispose();pause.Dispose(); StopAudio(); }
            base.Dispose(disposing);
        }

        public void Render(Graphics g, Size size)
        {
            if (size.Width < 10 || size.Height < 10) return;
            var state = g.Save();
            float z = Math.Min((float)size.Width/book.width,(float)size.Height/book.height);
            int w = (int)(z*book.width), h = (int)(z*book.height);
            g.TranslateTransform((size.Width-w)/2,(size.Height-h)/2);
            g.SetClip(new Rectangle(0,0,w,h));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var f = run.frame;
            host.DrawStage(g,f.scene,f.background,f.cast,f.current,w,h,times,(DateTime.UtcNow-entered).TotalMilliseconds);
            var e = f.current;
            if (f.Finished || f.options.Count > 0)
            {
                using (var shade = new SolidBrush(Color.FromArgb(194,17,18,29))) g.FillRectangle(shade,0,h*.39f,w,h*.22f);
                using (var font = new Font("Segoe UI", Math.Max(13,h/24),FontStyle.Bold,GraphicsUnit.Pixel))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(f.error != "" ? f.error : f.Finished ? "Конец   ·   " + f.scene.name : "Выберите ответ",font,Brushes.White,new RectangleF(15,h*.39f,w-30,h*.22f),fmt);
            }
            else if (e != null && (e.kind=="Реплика" || e.kind=="Автор"))
            {
                var actor = book.actors.Find(a => a.id == e.actor);
                string who = actor == null || e.anon || e.kind=="Автор" ? "" : actor.name;
                float sx = w/1920f, sy = h/1080f;
                z = Math.Min(sx,sy);
                var screen = book.screens.First(t => t.key=="say");
                foreach (var layer in screen.layers.Where(t => t.visible))
                {
                    var rect = new RectangleF(layer.x*sx,layer.y*sy,layer.w*sx,layer.h*sy);
                    int alpha = layer.opacity*255/100;
                    if (layer.type=="Панель")
                    {
                        Shape.Paint(g,rect,layer,Color.FromArgb(alpha,ColorTranslator.FromHtml(layer.fill)),z);
                    }
                    else if (layer.type=="Имя" || layer.type=="Реплика")
                    {
                        string text = layer.type=="Имя"?who:e.name;
                        rect.Inflate(-layer.pad*z,0);
                        if (rect.Width<=0 || rect.Height<=0) continue;
                        float points = Math.Max(9,layer.size*z);
                        using (var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = layer.align=="Центр"?StringAlignment.Center:layer.align=="Справа"?StringAlignment.Far:StringAlignment.Near })
                        using (var brush = new SolidBrush(Color.FromArgb(alpha,ColorTranslator.FromHtml(layer.color))))
                        {
                            while (true)
                            {
                                using(var font = new Font("Segoe UI",points,layer.type=="Имя"?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                                {
                                    if (points<=9 || g.MeasureString(text,font,(int)Math.Max(1,rect.Width),fmt).Height<=rect.Height)
                                    { g.DrawString(text,font,brush,rect,fmt); break; }
                                }
                                points--;
                            }
                        }
                    }
                }
            }
            g.Restore(state);
        }
    }
}
