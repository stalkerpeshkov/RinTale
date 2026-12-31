using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

public partial class Studio
{
    Keys[] bindings={Keys.F5,Keys.F6,Keys.F7,Keys.F8};
    static readonly Keys[] available=Enumerable.Range(0,24).Select(i=>(Keys.F1+i%12)|(i>=12?Keys.Shift:Keys.None)).ToArray();
    static string KeyName(Keys k){return new KeysConverter().ConvertToString(k);}
    void LoadWorkspace(){
        try {
            if(!File.Exists(prefs+".ui"))return;
            var a=File.ReadAllText(prefs+".ui").Split(',').Select(int.Parse).ToArray();
            if(a.Length!=5)return;
            if(new[]{90,100,115,130}.Contains(a[0]))scale=a[0]/100f;
            var keys=a.Skip(1).Select(i=>(Keys)i).ToArray();
            if(keys.Distinct().Count()==4&&keys.All(available.Contains))bindings=keys;
        } catch(IOException){} catch(UnauthorizedAccessException){} catch(FormatException){} catch(OverflowException){}
    }
    void SaveWorkspace(){
        Directory.CreateDirectory(Path.GetDirectoryName(prefs));
        Store.Atomic(prefs+".ui",Math.Round(scale*100)+","+string.Join(",",bindings.Select(k=>(int)k)),null);
    }
    static void StylePicker(ComboBox box){
        box.BackColor=field;box.ForeColor=ink;box.FlatStyle=FlatStyle.Flat;
        box.Margin=new Padding(4,6,5,4);
        box.DrawMode=DrawMode.OwnerDrawFixed;
        box.ItemHeight=box.Font.Height+5;
        box.DrawItem+=(s,e)=>{
            if(e.Index<0)return;
            using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?accent:field))e.Graphics.FillRectangle(brush,e.Bounds);
            TextRenderer.DrawText(e.Graphics,box.GetItemText(box.Items[e.Index]),box.Font,e.Bounds,ink,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        };
    }
    class Sheet : RinWindow {
        TableLayoutPanel grid=new TableLayoutPanel {AutoSize=true,ColumnCount=2,Dock=DockStyle.Top,Padding=new Padding(12)};
        public Sheet(Studio owner,string caption){
            Font=owner.Font;Text="RinTale  /  "+caption;BackColor=surface;ForeColor=ink;
            StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(660,455);AutoScroll=true;Controls.Add(grid);
            var ok=new Button{Text="Применить",DialogResult=DialogResult.OK,BackColor=accent,FlatStyle=FlatStyle.Flat,Height=42,Dock=DockStyle.Bottom};
            Controls.Add(ok);AcceptButton=ok;
        }
        public T Field<T>(string text,T c) where T:Control{
            grid.Controls.Add(new Label{Text=text,AutoSize=true,Margin=new Padding(5,8,14,6)});
            c.Width=345;c.BackColor=field;c.ForeColor=ink;grid.Controls.Add(c);return c;
        }
        public NumericUpDown Number(string caption,int value,int min,int max){
            return Field(caption,new NumericUpDown{Maximum=max,Minimum=min,Value=value,Increment=max>500?100:1});
        }
        public ComboBox SelectValue(string text,string[] values,string current){
            var c=Field(text,new StudioPicker{DropDownStyle=ComboBoxStyle.DropDownList});
            StylePicker(c);c.Items.AddRange(values);c.SelectedIndex=Math.Max(0,Array.IndexOf(values,current));return c;
        }
    }
    void ConfigureKeys(){
        using(var d=new Sheet(this,"Клавиши запуска")){
            var boxes=new[]{"Запуск Ren’Py","Читать с начала","Читать с события","Проверка и сборка"}.Select((s,i)=>d.SelectValue(s,available.Select(KeyName).ToArray(),KeyName(bindings[i]))).ToArray();
            while(d.ShowDialog(this)==DialogResult.OK){
                var next=boxes.Select(b=>available[b.SelectedIndex]).ToArray();
                if(next.Distinct().Count()!=4){MessageBox.Show("Выберите разные клавиши.");continue;}
                bindings=next;SaveWorkspace();Page(page);return;
            }
        }
    }
    static readonly Dictionary<string,Color> tags=new Dictionary<string,Color>{{"Мята",Color.Aquamarine},{"Небо",Color.LightSkyBlue},{"Сирень",Color.Plum},{"Золото",Color.Gold},{"Коралл",Color.LightSalmon}};
    string SceneCaption(Scene sc){return (sc.favorite?"★ ":"")+(sc.id==p.start?"▶ ":"")+sc.name+"  · "+sc.progress+(string.IsNullOrWhiteSpace(sc.note)?"":"  ✎");}
    void EditNotes(){
        using(var d=new Sheet(this,scene.name)){
            var state=d.SelectValue("Статус",new[]{"Черновик","В работе","Готово"},scene.progress);
            var color=d.SelectValue("Цвет",new[]{"Без цвета"}.Concat(tags.Keys).ToArray(),scene.mark);
            var star=d.Field("Избранное",new CheckBox{Checked=scene.favorite});
            var note=d.Field("Заметки",new TextBox{Text=scene.note,Multiline=true,Height=165,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true});
            if(d.ShowDialog(this)==DialogResult.OK)Change(()=>{scene.favorite=star.Checked;scene.progress=state.Text;scene.mark=color.SelectedIndex==0?"":color.Text;scene.note=note.Text;});
        }
    }
    void NavigateNotes(){
        using(var d=new Sheet(this,"Сцены и закладки")){
            var filter=d.SelectValue("Показать",new[]{"Все","Избранное","Закладки","Черновик","В работе","Готово"},"Все");
            var box=d.Field("Перейти к",new ListBox{Height=265,HorizontalScrollbar=true});
            var links=new List<Action>();
            Action fill=()=>{
                box.Items.Clear();links.Clear();
                foreach(var sc in p.Scenes()){
                    if(filter.SelectedIndex==1&&!sc.favorite||filter.SelectedIndex>2&&filter.Text!=sc.progress)continue;
                    if(filter.SelectedIndex!=2){
                        box.Items.Add(SceneCaption(sc)+"  "+(sc.note??"").Replace("\r","").Replace("\n"," "));
                        links.Add(()=>{scene=sc;ev=sc.events.FirstOrDefault();});
                    }
                    foreach(var x in sc.events.Where(t=>t.bookmarked)){
                        box.Items.Add("⚑ "+sc.name+" / "+(sc.events.IndexOf(x)+1)+" "+x.kind+" "+x.name);
                        links.Add(()=>{scene=sc;ev=x;});
                    }
                }
                if(links.Count>0)box.SelectedIndex=0;
            };
            filter.SelectedIndexChanged+=delegate{fill();};fill();
            box.DoubleClick+=delegate{d.DialogResult=DialogResult.OK;};
            if(d.ShowDialog(this)==DialogResult.OK&&box.SelectedIndex>=0){links[box.SelectedIndex]();Page("Сцены");}
        }
    }
    void EnableDrop(){
        canvas.AllowDrop=true;
        canvas.DragEnter+=(s,e)=>{if(scene!=null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        canvas.DragDrop+=(s,e)=>Safe(()=>{
            var files=(string[])e.Data.GetData(DataFormats.FileDrop);
            if(scene==null||files==null)return;
            if(files.Any(f=>!File.Exists(f)||!Store.Valid("Фоны",f)&&!Store.Valid("Музыка",f)))throw new Exception("Перетащите изображения или аудио.");
            string audio="Звук";
            if(files.Any(f=>Store.Valid("Музыка",f))){
                using(var d=new Sheet(this,"Импорт аудио")){
                    var role=d.SelectValue("Добавить как",new[]{"Звук","Музыка"},audio);
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    audio=role.Text;
                }
            }
            Change(()=>{
                int i=ev==null?scene.events.Count:scene.events.IndexOf(ev)+1;
                if(i>0&&Story.Terminal(scene.events[i-1]))i--;
                var added=new List<Asset>();
                try {
                    foreach(var f in files)added.Add(Store.Import(p,root,f,Store.Valid("Фоны",f)?"Фоны":audio=="Звук"?"Звуки":"Музыка"));
                } catch {foreach(var a in added)p.assets.Remove(a);throw;}
                foreach(var a in added){ev=new Ev{kind=a.category=="Фоны"?"Фон":audio,asset=a.id};scene.events.Insert(i++,ev);}
            });
        });
    }
}
