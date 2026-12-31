using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Manuscript
{
    internal class Hit
    {
        public string place,who,oldText,newText;
        public Scene scene;
        public Ev ev;
        public Choice option;
        public int count;
        public void Apply(){if(option==null)ev.name=newText;else option.text=newText;}
    }
    internal static List<Hit> Find(Project p,string query,string replace,Chapter chapter,string speaker,bool exact,bool answers)
    {
        var hits=new List<Hit>();
        if(query.Length==0)return hits;
        var match=new Regex(Regex.Escape(query),exact?RegexOptions.None:RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        var names=p.actors.ToDictionary(a=>a.id,a=>a.name);
        foreach(var c in p.chapters.Where(x=>chapter==null||x==chapter))
        foreach(var s in c.scenes)
        foreach(var e in s.events)
        {
            bool choice=e.kind=="Выбор";
            if(choice?(!answers||speaker!=null):(e.kind!="Реплика"&&e.kind!="Автор"))continue;
            string key=e.kind=="Автор"?"author":e.actor;
            if(speaker!=null && key!=speaker)continue;
            string who=choice?"Ответ":e.kind=="Автор"?"Автор":names.ContainsKey(key)?names[key]:"Без имени";
            for(int i=0;i<(choice?e.options.Count:1);i++)
            {
                var o=choice?e.options[i]:null;
                var text=o==null?e.name:o.text;
                int n=0;
                string changed=match.Replace(text,m=>{n++;return replace;});
                if(n>0)hits.Add(new Hit{place=c.name+" / "+s.name,who=who,scene=s,ev=e,option=o,oldText=text,newText=changed,count=n});
            }
        }
        return hits;
    }
    internal static string Stats(Project p)
    {
        var rows=p.Events().ToArray();
        int words=rows.Where(e=>e.kind=="Реплика"||e.kind=="Автор").Sum(e=>e.name.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Length);
        return string.Format("Сцены   {0}      Слова   {1:N0}      Реплики   {2:N0}      Автор   {3}      Выборы   {4}      Финалы   {5}",
            p.Scenes().Count(),words,rows.Count(e=>e.kind=="Реплика"),rows.Count(e=>e.kind=="Автор"),rows.Count(e=>e.kind=="Выбор"),rows.Count(e=>e.kind=="Конец"));
    }
    internal static HashSet<string> Used(Project p)
    {
        return new HashSet<string>(p.Events().Select(e=>e.asset).Concat(p.screens.SelectMany(x=>x.Media()))
            .Concat(p.actors.Select(a=>a.portrait)).Concat(p.actors.SelectMany(a=>a.sprites.Select(sp=>sp.image))));
    }
    internal static string Restore(string root,Asset a,string source)
    {
        if(!Store.Valid(a.category,source))throw new Exception("Формат не подходит для категории «"+a.category+"».");
        if(new FileInfo(source).Length==0)throw new Exception("Выбран пустой файл.");
        var rel="assets/"+Store.Dirs[Array.IndexOf(Store.Cats,a.category)]+"/v"+Guid.NewGuid().ToString("N")+Store.Ext(source);
        var file=Path.Combine(root,rel);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.Copy(source,file,false);
        return rel;
    }
}

public partial class Studio
{
    Form ReportWindow(string caption)
    {
        return new RinWindow{Text="RinTale    /    "+caption,ClientSize=new Size(1080,610),MinimumSize=new Size(840,510),
            StartPosition=FormStartPosition.CenterParent,BackColor=bg,ForeColor=ink,Font=new Font("Segoe UI",10)};
    }
    static ListView ReportRows(params string[] columns)
    {
        var v=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,
            BackColor=bg,ForeColor=ink,BorderStyle=BorderStyle.None,ShowItemToolTips=true};
        foreach(var col in columns)v.Columns.Add(col);
        v.Resize+=(s,e)=>{
            int w=Math.Max(720,v.ClientSize.Width-28);
            int[] widths=columns.Length==4?new[]{24,14,31,31}:new[]{22,24,54};
            for(int j=0;j<columns.Length;j++)v.Columns[j].Width=w*widths[j]/100;
        };
        return v;
    }
    static TextBox ReportText(int width)
    {
        return new TextBox{Width=width,BackColor=field,ForeColor=ink,Margin=new Padding(3,7,3,3)};
    }
    void BatchText()
    {
        using(var d=ReportWindow("Поиск и замена"))
        {
            var listView=ReportRows("Глава и сцена","Кто","Исходный текст","После замены");
            listView.VirtualMode=true;listView.MultiSelect=true;
            var detail=new TextBox{Dock=DockStyle.Bottom,Height=104,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,
                ForeColor=ink,BackColor=field,BorderStyle=BorderStyle.FixedSingle,Text="Выделите строки с Ctrl или Shift. Двойной щелчок откроет событие."};
            var rowsFound=new List<Manuscript.Hit>();
            listView.RetrieveVirtualItem+=(s,e)=>{
                var h=rowsFound[e.ItemIndex];
                e.Item=new ListViewItem(new[]{h.place,h.who,h.oldText,h.newText}){ToolTipText=h.oldText+"\r\n→ "+h.newText};
            };
            var input=Bar();var filters=Bar();var buttons=Bar();buttons.Dock=DockStyle.Bottom;
            var query=ReportText(280);var replacement=ReportText(280);
            var chapters=new StudioPicker{DropDownStyle=ComboBoxStyle.DropDownList,Width=235,DropDownWidth=360};
            var people=new StudioPicker{DropDownStyle=ComboBoxStyle.DropDownList,Width=190,DropDownWidth=320};
            StylePicker(chapters);StylePicker(people);
            chapters.Items.Add("Все главы");chapters.Items.AddRange(p.chapters.Cast<object>().ToArray());chapters.SelectedIndex=0;
            people.Items.AddRange(new object[]{"Все персонажи и автор","Автор","Без персонажа"});people.Items.AddRange(p.actors.Cast<object>().ToArray());people.SelectedIndex=0;
            var exact=new CheckBox{Text="Учесть регистр",AutoSize=true};
            var answers=new CheckBox{Text="Варианты ответов",AutoSize=true};
            filters.Controls.AddRange(new Control[]{chapters,people,exact,answers});
            var info=Lab("Введите текст и нажмите «Найти».");
            Button apply=null,one=null;
            Action clear=()=>{
                listView.SelectedIndices.Clear();listView.VirtualListSize=0;rowsFound.Clear();detail.Clear();apply.Enabled=one.Enabled=false;
                info.Text="Обновите список совпадений.";
            };
            var find=Btn("Найти",()=>{
                clear();
                if(query.Text.Length==0){info.Text="Введите текст для поиска.";return;}
                string actorId=people.SelectedIndex==0?null:people.SelectedIndex==1?"author":people.SelectedIndex==2?"":((Actor)people.SelectedItem).id;
                rowsFound=Manuscript.Find(p,query.Text,replacement.Text,chapters.SelectedItem as Chapter,actorId,exact.Checked,answers.Checked);
                listView.VirtualListSize=rowsFound.Count;
                info.Text="Строк   "+rowsFound.Count+"     Совпадений   "+rowsFound.Sum(h=>h.count);
                apply.Enabled=rowsFound.Any(h=>h.oldText!=h.newText);
                if(rowsFound.Count>0)listView.SelectedIndices.Add(0);
            },true);
            Action<bool> replace=all=>{
                var changed=(all?rowsFound:listView.SelectedIndices.Cast<int>().Select(i=>rowsFound[i])).Where(h=>h.oldText!=h.newText).ToList();
                if(changed.Count==0)return;
                if(changed.Any(h=>string.IsNullOrWhiteSpace(h.newText)))throw new Exception("После замены останутся пустые строки. Измените замену или выберите одну строку.");
                if(!Yes("Изменить строк — "+changed.Count+"? Вся операция отменяется одним Ctrl+Z."))return;
                Change(()=>{foreach(var h in changed)h.Apply();});
                d.Close();
            };
            apply=Btn("Заменить все",()=>replace(true),true);
            one=Btn("Заменить выделенные",()=>replace(false));
            apply.Enabled=one.Enabled=false;
            listView.SelectedIndexChanged+=(s,e)=>{
                int n=listView.SelectedIndices.Count;
                one.Enabled=n>0;
                if(n==0){detail.Clear();return;}
                var h=rowsFound[listView.SelectedIndices[0]];
                detail.Text=n==1?"До    "+h.oldText+"\r\n\r\nПосле    "+h.newText:"Выделено строк    "+n;
            };
            listView.DoubleClick+=(s,e)=>{
                if(listView.SelectedIndices.Count==0)return;
                var h=rowsFound[listView.SelectedIndices[0]];scene=h.scene;ev=h.ev;d.Close();Page("Сцены");
            };
            query.TextChanged+=(s,e)=>clear();replacement.TextChanged+=(s,e)=>clear();
            chapters.SelectedIndexChanged+=(s,e)=>clear();people.SelectedIndexChanged+=(s,e)=>{answers.Enabled=people.SelectedIndex==0;clear();};
            exact.CheckedChanged+=(s,e)=>clear();answers.CheckedChanged+=(s,e)=>clear();
            input.Controls.AddRange(new Control[]{Lab("Найти"),query,Lab("Заменить на"),replacement,find});
            buttons.Controls.AddRange(new Control[]{apply,one,info});
            d.Controls.AddRange(new Control[]{listView,detail,buttons,filters,input});d.AcceptButton=find;d.ActiveControl=query;
            d.ShowDialog(this);
        }
    }
    void AssetsReport()
    {
        using(var d=ReportWindow("Статистика и ресурсы"))
        {
            var v=ReportRows("Состояние","Категория","Имя файла");
            var header=Bar();header.Controls.Add(Lab(Manuscript.Stats(p),true));
            var bottom=Bar();bottom.Dock=DockStyle.Bottom;
            var statusLine=Lab("");
            var used=Manuscript.Used(p);
            var all=new CheckBox{Text="Все файлы",AutoSize=true,Margin=new Padding(8,12,5,3)};
            Action refresh=()=>{
                int missing=0,idle=0;v.BeginUpdate();v.Items.Clear();
                foreach(var a in p.assets){
                    bool lost=!File.Exists(Path.Combine(root,a.file)),unused=!used.Contains(a.id);
                    if(lost)missing++;
                    if(unused)idle++;
                    if(!all.Checked&&!lost&&!unused)continue;
                    v.Items.Add(new ListViewItem(new[]{lost?(unused?"Нет файла · не занят":"Нет файла"):unused?"Не используется":"В проекте",a.category,a.name})
                      {Tag=a,ToolTipText=a.file,ForeColor=lost?Color.SandyBrown:unused?muted:ink});
                }
                v.EndUpdate();
                statusLine.Text="Всего   "+p.assets.Count+"     Отсутствуют   "+missing+"     Не используются   "+idle;
            };
            var fix=Btn("Восстановить из файла…",()=>{
                if(v.SelectedItems.Count==0)return;
                var a=(Asset)v.SelectedItems[0].Tag;
                using(var picker=new OpenFileDialog{Title="Укажите файл для «"+a.name+"»"}){
                    if(picker.ShowDialog(d)!=DialogResult.OK)return;
                    string file=Manuscript.Restore(root,a,picker.FileName);
                    Change(()=>a.file=file);refresh();
                }
            },true);
            fix.Enabled=false;v.SelectedIndexChanged+=(s,e)=>fix.Enabled=v.SelectedItems.Count==1&&!File.Exists(Path.Combine(root,((Asset)v.SelectedItems[0].Tag).file));
            all.CheckedChanged+=(s,e)=>refresh();
            bottom.Controls.AddRange(new Control[]{fix,Btn("Обновить",refresh),all,statusLine});
            d.Controls.AddRange(new Control[]{v,bottom,header});refresh();d.ShowDialog(this);
        }
    }
}
