using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

public partial class Studio
{
    void ImportStory()
    {
        using(var dialog=new ImportForm(p))
        {
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            AcceptImport(dialog.plan);
        }
    }

    void AcceptImport(ScriptImport plan)
    {
        if(plan==null || plan.errors!=0)throw new Exception("Сначала исправьте ошибки импорта.");
        var project=Store.Parse(Store.Pack(plan.result));
        string id=plan.scenes.First().id;
        var first=project.Scenes().First(x=>x.id==id);
        history.Add(Store.Pack(p));
        p=project;
        scene=first;
        ev=first.events.First();
        actor=null;asset=null;filter="";
        Page("Сцены");
    }

    class ImportForm : RinWindow
    {
        readonly Project project;
        public ScriptImport plan;
        readonly TextBox source=new TextBox { Dock=DockStyle.Fill,Multiline=true,AcceptsReturn=true,
            WordWrap=false,ScrollBars=ScrollBars.Both,MaxLength=2000000,BorderStyle=BorderStyle.None,
            BackColor=surface,ForeColor=ink,Font=new Font("Consolas",11) };
        readonly ListBox preview=Box();
        readonly Label summary=Lab("Откройте файл или вставьте текст и нажмите «Разобрать».",true);
        readonly Label filename=Lab("ТЕКСТ СЦЕНАРИЯ",true);
        readonly Button apply;
        readonly CheckBox speakers=new CheckBox { Text="Распознавать имена",Checked=true,AutoSize=true,Margin=new Padding(10,10,4,5) };
        readonly CheckBox first=new CheckBox { Text="Начать игру с импорта",AutoSize=true,Margin=new Padding(10,10,4,5),Enabled=false };
        readonly Button issues, assign;
        readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public ImportForm(Project current)
        {
            project=current;
            DarkScroll(source);
            Text="RinTale   /   Импорт сценария";
            StartPosition=FormStartPosition.CenterParent;
            MinimumSize=new Size(810,550);
            var area=Screen.PrimaryScreen.WorkingArea;
            ClientSize=new Size(Math.Min(area.Width-40,1240),Math.Min(area.Height-80,770));
            BackColor=bg;ForeColor=ink;Font=new Font("Segoe UI",10);
            Padding=new Padding(12);
            var header=Bar();
            header.Controls.Add(Btn("Открыть файл…",OpenText));
            header.Controls.Add(Btn("Вставить",()=>{source.Paste();source.Focus();}));
            header.Controls.Add(Btn("Пример",()=>LoadText(ScriptImport.Example,"Пример  /  Утро")));
            header.Controls.Add(speakers);
            header.Controls.Add(Btn("Разобрать   Ctrl+Enter",Analyze,true));
            header.Controls.Add(assign=Btn("Персонажи…",Assign));
            assign.Enabled=false;
            header.Controls.Add(issues=Btn("К ошибке",NextError));
            issues.Enabled=false;
            var help=Bar();
            help.BackColor=bg;
            help.Controls.Add(Lab("# Глава     /     ## Сцена     /     Имя: реплика     /     - Ответ -> Сцена     /     -> Сцена     /     [Конец]"));
            var footer=Bar();footer.Dock=DockStyle.Bottom;
            footer.Controls.Add(apply=Btn("Импортировать",Commit,true));
            apply.Enabled=false;
            footer.Controls.Add(Btn("Отмена",Close));
            footer.Controls.Add(first);
            var counts=Bar();counts.Dock=DockStyle.Bottom;counts.BackColor=bg;counts.Controls.Add(summary);
            var areaSplit=new SplitContainer { Dock=DockStyle.Fill,Width=ClientSize.Width-24,SplitterWidth=10,SplitterDistance=(ClientSize.Width-24)/2,Panel1MinSize=280,Panel2MinSize=300 };
            var left=Bar();left.Controls.Add(filename);
            var right=Bar();right.Controls.Add(Lab("РЕЗУЛЬТАТ   /   двойной щелчок откроет строку",true));
            areaSplit.Panel1.Controls.Add(source);
            areaSplit.Panel1.Controls.Add(left);
            areaSplit.Panel2.Controls.Add(preview);
            areaSplit.Panel2.Controls.Add(right);
            Controls.Add(areaSplit);Controls.Add(help);Controls.Add(header);Controls.Add(counts);Controls.Add(footer);
            preview.Font=new Font("Segoe UI",10);
            preview.ItemHeight=30;
            preview.DrawItem+=DrawRow;
            preview.DoubleClick+=(s,e)=>GoToLine();
            source.TextChanged+=(s,e)=>ResetPlan();
            speakers.CheckedChanged+=(s,e)=>ResetPlan();
            Shown+=(s,e)=>{source.Focus();source.Select(0,0);};
            AllowDrop=true;
            DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragDrop+=(s,e)=>Safe(()=>{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files==null||files.Length!=1)throw new Exception("Выберите один файл сценария.");
                ReadFile(files[0]);
            });
        }
        void DrawRow(object sender, DrawItemEventArgs args)
        {
            if(args.Index<0 || args.Index>=preview.Items.Count)return;
            var row=(ScriptImport.Note)preview.Items[args.Index];
            bool selected=(args.State & DrawItemState.Selected)!=0;
            bool heading=row.type=="Глава"||row.type=="Сцена";
            var color=row.type=="Ошибка"?C("FF9398"):row.type=="Важно"?C("F8CC80"):heading?C("CBB6FF"):
                row.type=="Новый герой"||row.type=="Ответ"?C("78E3D3"):row.type=="Авто"?muted:ink;
            using(var br=new SolidBrush(selected?C("493879"):heading?C("35304D"):args.Index%2==0?surface:C("252635")))
                args.Graphics.FillRectangle(br,args.Bounds);
            TextRenderer.DrawText(args.Graphics,row.ToString(),preview.Font,new Point(args.Bounds.Left+8,args.Bounds.Top+5),color,TextFormatFlags.NoPrefix);
        }
        void OpenText()
        {
            using(var d=new OpenFileDialog { Filter="Сценарий (*.txt, *.md, *.docx)|*.txt;*.md;*.markdown;*.docx" })
                if(d.ShowDialog(this)==DialogResult.OK)ReadFile(d.FileName);
        }
        void ReadFile(string path)
        {
            string type;
            string input=ScriptImport.Read(path,out type);
            LoadText(input,Path.GetFileName(path)+"  /  "+type);
        }
        public void LoadText(string input,string label)
        {
            if(input.Length>source.MaxLength)throw new Exception("Слишком много текста. Загрузите документ по главам.");
            if(source.TextLength!=0 && !Yes("Заменить текст в окне импорта? Сам проект останется без изменений."))return;
            filename.Text=label;
            aliases.Clear();
            source.Text=input.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");
            source.Select(0,0);
            Analyze();
        }
        public void Assign()
        {
            if(plan==null)return;
            using(var d=new RinWindow { Text="Сопоставить имена", BackColor=bg, ForeColor=ink, Font=Font,
                StartPosition=FormStartPosition.CenterParent, Size=new Size(770,530), MinimumSize=new Size(580,390) })
            {
                var buttons=Bar();
                buttons.Dock=DockStyle.Bottom;
                var rows=new DataGridView { Dock=DockStyle.Fill, BackgroundColor=surface, RowHeadersVisible=false,
                    AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill, AllowUserToAddRows=false,AllowUserToDeleteRows=false,
                    EditMode=DataGridViewEditMode.EditOnEnter, SelectionMode=DataGridViewSelectionMode.CellSelect };
                rows.DefaultCellStyle.ForeColor=Color.Black;
                rows.RowTemplate.Height=33;
                rows.Columns.Add("name","Имя в тексте");
                rows.Columns.Add("count","Строк");
                rows.Columns[0].ReadOnly=rows.Columns[1].ReadOnly=true;
                rows.Columns[1].FillWeight=36;
                var choices=new List<Item> {new Item{id="",name="По имени или создать"},new Item{id="author",name="Автор · сохранить строку целиком"}};
                int index=0;
                foreach(var actor in project.actors)choices.Add(new Item{id=actor.id,name=(++index)+"   ·   "+actor.name});
                var select=new DataGridViewComboBoxColumn {HeaderText="В проекте",FillWeight=170,FlatStyle=FlatStyle.Flat};
                select.Items.AddRange(choices.Cast<object>().Select(x=>x.ToString()).ToArray());
                rows.Columns.Add(select);
                foreach(var pair in plan.names)
                {
                    string key;
                    aliases.TryGetValue(pair.Key,out key);
                    var selected=choices.FirstOrDefault(c=>c.id==key)??choices[0];
                    rows.Rows.Add(pair.Key,pair.Value,selected.name);
                }
                buttons.Controls.Add(Btn("Применить и разобрать",()=>{rows.EndEdit();d.DialogResult=DialogResult.OK;},true));
                buttons.Controls.Add(Btn("Отмена",d.Close));
                d.Controls.Add(rows);d.Controls.Add(buttons);
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                aliases.Clear();
                foreach(DataGridViewRow row in rows.Rows)
                {
                    string id=choices.First(c=>c.name==(string)row.Cells[2].Value).id;
                    if(id!="")aliases[(string)row.Cells[0].Value]=id;
                }
                Analyze();
            }
        }
        void ResetPlan()
        {
            plan=null;
            apply.Enabled=first.Enabled=issues.Enabled=assign.Enabled=false;
            preview.Items.Clear();
            summary.Text="Текст или параметры изменены. Нажмите «Разобрать» для проверки.";
            summary.ForeColor=muted;
        }
        void Analyze()
        {
            ResetPlan();
            UseWaitCursor=true;
            try
            {
                plan=new ScriptImport(project,source.Text,speakers.Checked,aliases);
                assign.Enabled=plan.names.Count>0;
                preview.BeginUpdate();
                try
                {
                    preview.Items.AddRange(plan.rows.Cast<object>().ToArray());
                    preview.HorizontalExtent=Math.Max(preview.Width,Math.Min(30000,plan.rows.Select(x=>x.detail.Length).DefaultIfEmpty(0).Max()*14+230));
                }
                finally{preview.EndUpdate();}
                summary.Text=plan.Summary;
                summary.ForeColor=plan.errors>0?C("FF9398"):C("84E3D4");
                apply.Enabled=plan.errors==0;
                issues.Enabled=plan.errors!=0;
                first.Enabled=!plan.fresh;
                first.Checked=plan.fresh;
                if(plan.errors>0)preview.SelectedIndex=plan.rows.FindIndex(r=>r.type=="Ошибка");
            }
            finally{UseWaitCursor=false;}
        }
        void NextError()
        {
            if(plan==null)return;
            int at=plan.rows.FindIndex(preview.SelectedIndex+1,r=>r.type=="Ошибка");
            preview.SelectedIndex=at<0?plan.rows.FindIndex(r=>r.type=="Ошибка"):at;
            GoToLine();
        }
        void GoToLine()
        {
            var row=preview.SelectedItem as ScriptImport.Note;
            if(row==null || row.line<1)return;
            int i=source.GetFirstCharIndexFromLine(row.line-1);
            if(i<0)return;
            source.Focus();source.Select(i,source.Lines[row.line-1].Length);source.ScrollToCaret();
        }
        void Commit()
        {
            if(plan==null||plan.errors!=0)return;
            if(first.Checked)plan.result.start=plan.scenes.First().id;
            DialogResult=DialogResult.OK;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.Enter)){Safe(Analyze);return true;}
            if(keys==Keys.Escape){Close();return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}
