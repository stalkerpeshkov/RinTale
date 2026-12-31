using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

public partial class Studio
{
    void BuildCenter()
    {
        if(Check.Run(p,root).Any(i=>i.msg.StartsWith("Ошибка"))){Diagnostics();return;}
        using(var form=new RinWindow{Text="RinTale   /   Проверка и сборка Windows",Font=new Font("Segoe UI",10),BackColor=bg,ForeColor=ink,
            ClientSize=new Size(960,670),MinimumSize=new Size(850,620),StartPosition=FormStartPosition.CenterParent})
        {
            var top=new Panel{Dock=DockStyle.Top,Height=292,BackColor=surface};
            var bottom=Bar();bottom.Dock=DockStyle.Bottom;
            var log=new TextBox{Dock=DockStyle.Fill,BackColor=bg,ForeColor=ink,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,Font=new Font("Consolas",10)};
            var progress=new ProgressBar{Dock=DockStyle.Top,Height=5,Maximum=6};
            form.Controls.Add(log);form.Controls.Add(progress);form.Controls.Add(top);form.Controls.Add(bottom);
            var heading=Lab("WINDOWS   /   "+SDK.Version(sdk)+"     ·     Параметры действуют только для этой копии",true);
            heading.Location=new Point(18,13);top.Controls.Add(heading);
            Func<string,string,int,TextBox> row=(caption,value,y)=>{
                var label=Lab(caption);label.Location=new Point(18,y+4);top.Controls.Add(label);
                var box=new TextBox{Text=value,Left=160,Top=y,Width=top.Width-317,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right,BackColor=field,ForeColor=ink};
                top.Controls.Add(box);return box;
            };
            var title=row("Название игры",p.name,50);
            var ver=row("Версия",p.version,89);
            var icon=row("Иконка .ico","",128);
            var output=row("Папка вывода",Path.Combine(root,"builds"),167);
            var browse=Btn("Выбрать…",()=>{using(var d=new OpenFileDialog{Filter="Иконки Windows|*.ico"})if(d.ShowDialog(form)==DialogResult.OK)icon.Text=d.FileName;});
            var folder=Btn("Обзор…",()=>{var path=Folder("Куда сохранить отчёт и сборку?");if(path!=null)output.Text=path;});
            foreach(var b in new[]{browse,folder}){b.Location=new Point(top.Width-125,b==browse?122:161);b.Anchor=AnchorStyles.Top|AnchorStyles.Right;top.Controls.Add(b);}
            var suite=Release.Suite(p);
            var hint=Lab("Игровые тесты   ·   "+(suite.Contains("testcase morning:")?"Утро, шесть сцен и возврат в меню":suite.Contains("testcase silence:")?"Семь сценариев, включая три финала, паузу и галерею":suite.Contains("testcase keys:")?"Оба финала примера импорта":"Главное меню и наличие кнопки запуска"));
            hint.Location=new Point(18,207);hint.AutoSize=false;hint.Size=new Size(top.Width-30,24);hint.AutoEllipsis=true;top.Controls.Add(hint);
            var actions=Bar();actions.Dock=DockStyle.Bottom;top.Controls.Add(actions);
            Release result=null;
            var issues=new StudioPicker{BackColor=field,ForeColor=ink,Width=148,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(6,9,3,3)};
            StylePicker(issues);
            var go=Btn("К событию",()=>{
                var id=result.map[result.errors[issues.SelectedIndex]];
                scene=p.Scenes().First(s=>s.events.Any(e=>e.id==id));ev=scene.events.First(e=>e.id==id);
                form.Close();Page("Сцены");
            });
            bottom.Controls.Add(Btn("Папка результата",()=>Process.Start("explorer.exe","\""+result.dir+"\"")));
            bottom.Controls.Add(Btn("Полный отчёт",()=>Process.Start("notepad.exe","\""+result.Log+"\"")));
            bottom.Controls.Add(Btn("Сводка без путей",()=>Process.Start("notepad.exe","\""+result.PublicLog+"\"")));
            bottom.Controls.Add(issues);bottom.Controls.Add(go);bottom.Enabled=false;
            log.Text="  01   Экспорт текущей версии в новый каталог\r\n  02   Запуск Python из SDK\r\n  03   Проверка сценария Ren’Py lint\r\n  04   Игровые тесты с отдельными сохранениями\r\n\r\n  При сборке дополнительно\r\n  05   Создание Windows ZIP с Novel.exe\r\n  06   Проверка состава и чтения архива";
            form.ActiveControl=title;log.TabStop=false;log.Select(0,0);
            bool busy=false;
            form.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
            var checkSave=new CheckBox{Text="Проверить сохранение и загрузку",AutoSize=true,Margin=new Padding(10,12,3,3)};
            Action<bool> start=async build=>{
                try{
                    if(!Path.IsPathRooted(output.Text))throw new Exception("Укажите полный путь к папке вывода.");
                    var copy=Store.Copy(p);copy.name=title.Text.Trim();copy.version=ver.Text.Trim();
                    result=new Release{project=copy,root=root,sdk=sdk,output=output.Text,icon=icon.Text.Trim(),build=build,checkSave=checkSave.Checked};
                    busy=true;top.Enabled=false;bottom.Enabled=false;issues.Items.Clear();log.Clear();progress.Value=0;progress.Style=ProgressBarStyle.Marquee;
                    progress.Maximum=build?6:4;
                    result.notify=msg=>form.BeginInvoke((Action)(()=>{
                        if(msg.EndsWith(Environment.NewLine)&&!msg.Contains("Не запущено"))progress.Value=Math.Min(progress.Maximum,progress.Value+1);
                        log.AppendText("  "+msg.TrimEnd()+"\r\n");log.SelectionStart=log.TextLength;log.ScrollToCaret();
                    }));
                    bool ok=await Task.Run(()=>result.Execute());
                    if(result.game!=null){lastExport=result.game;exportedEvents=result.map;}
                    log.AppendText(ok?(build?"\r\n  Архив готов\r\n  "+result.archive:"\r\n  Проверки пройдены."):"\r\n  Проверка остановлена. Подробности в полном отчёте.\r\n"+(File.ReadAllText(result.Log).Contains("Windows 623")?"  Windows не смогла запустить Python из SDK из-за перемещения системной DLL.\r\n  Повторите проверку в обычном сеансе Windows.":""));
                    log.AppendText("\r\n  "+result.dir);
                    foreach(var n in result.errors)issues.Items.Add("Строка "+n);
                    go.Enabled=issues.Enabled=issues.Items.Count>0;
                    if(go.Enabled)issues.SelectedIndex=0;
                    bottom.Enabled=true;
                }catch(Exception ex){MessageBox.Show(form,ex.Message,"RinTale");}
                finally{progress.Style=ProgressBarStyle.Continuous;busy=false;top.Enabled=true;}
            };
            actions.Controls.Add(Btn("Проверить",()=>start(false),true));
            actions.Controls.Add(Btn("Проверить и собрать ZIP",()=>start(true)));
            if(suite.Contains("testcase silence:"))actions.Controls.Add(checkSave);
            else actions.Controls.Add(Lab("Исходный проект и предыдущие сборки сохраняются."));
            form.ShowDialog(this);
        }
    }
}
