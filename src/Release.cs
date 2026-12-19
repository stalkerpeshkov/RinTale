using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

class Release
{
    public string sdk,root,output,icon="",dir,game,archive,version;
    public Project project;
    public bool build,checkSave;
    public Dictionary<int,string> map=new Dictionary<int,string>();
    public List<int> errors=new List<int>();
    public Action<string> notify=delegate {};
    public string Log {get{return Path.Combine(dir,"report.txt");}}
    public string PublicLog {get{return Path.Combine(dir,"summary.txt");}}
    public string[] stages={"Экспорт копии","Запуск SDK","Lint","Игровые тесты","Сборка Windows","Проверка ZIP"};
    public string[] states=Enumerable.Repeat("Не запущено",6).ToArray();
    static string Q(string s){return "\""+s+"\"";}
    public static string Suite(Project p)
    {
        var lines=p.Events().Select(e=>e.name).ToArray();
        var choices=p.Events().SelectMany(e=>e.options).Select(o=>o.text).ToArray();
        if(choices.Contains("Проверить пульт") && choices.Contains("Подключить микрофон") && choices.Contains("Изучить запись"))
            using(var reader=new StreamReader(typeof(Release).Assembly.GetManifestResourceStream("demo-tests.rpy")))
                return reader.ReadToEnd();
        var start=p.screens.First(s=>s.key=="main_menu").layers.First(a=>a.type=="Кнопка"&&a.action=="start"&&a.visible&&a.active&&a.unlock==""&&a.opacity>0);
        string setup="testsuite global:\n    before testcase:\n        $ _test.timeout = 25.0\n        $ _test.transition_timeout = 0.1\n        $ preferences.text_cps = 0\n        if not screen \"main_menu\":\n            run MainMenu(confirm=False)\n        pause 0.5\n\n";
        string click="    assert screen \"main_menu\"\n    run Start()\n";
        if(lines.Contains("Я нажал на ручку и вышел из квартиры.") && p.Scenes().Count()==6 && p.Scenes().All(s=>s.events.Any(e=>e.kind=="Автор"||e.kind=="Реплика")))
            return setup+"testcase morning:\n"+click+string.Concat(p.Scenes().Select(s=>"    advance until "+Export.Q(s.events.Last(e=>e.kind=="Реплика"||e.kind=="Автор").name)+"\n"))+"    advance until screen \"main_menu\"\n";
        if(choices.Contains("Проверить карман")&&choices.Contains("Выйти сразу")&&lines.Contains("Серёж, вернись!"))
            return setup+"testcase keys:\n"+click+"    advance until screen \"choice\"\n    click \"Проверить карман\"\n    advance until \"Двери лифта открылись\"\n    advance until screen \"main_menu\"\n\ntestcase empty_pocket:\n"+click+"    advance until screen \"choice\"\n    click \"Выйти сразу\"\n    advance until \"Серёж, вернись!\"\n    advance until screen \"main_menu\"\n";
        return setup+"testcase studio_menu:\n    assert screen \"main_menu\"\n    assert "+Export.Q(start.name)+"\n";
    }
    public static IEnumerable<int> Lines(string details)
    {
        return Regex.Matches(details,@"(?i)(?<![\w.-])script\.rpy[""']?(?:\s*,?\s*line\s+|:|\()(\d+)").Cast<Match>()
            .Select(m=>m.Groups[1].Value).Where(x=>x.Length<10).Select(int.Parse).Distinct();
    }
    internal const string SaveTest=@"
testcase studio_save_load:
    assert screen ""main_menu""
    run Start()
    advance until screen ""choice""
    run FileSave(1, confirm=False, page=""90"")
    pause 0.5
    click ""Проверить пульт""
    advance until ""Позвонить в студию""
    run FileLoad(1, confirm=False, page=""90"")
    pause 1.0
    assert screen ""choice""
    assert ""Найти Лиду""
    click ""Найти Лиду""
    advance until ""Позвонить в студию""
    click ""Позвонить в студию""
    advance until ""Подключить микрофон""
    click ""Подключить микрофон""
    advance until ""испытания прошли успешно""
    advance until screen ""main_menu""
";
    int? code;
    StringBuilder detail;
    internal Action<string> simulate;
    void Run(string args,int seconds)
    {
        if(simulate!=null){simulate(args);code=0;return;}
        var pi=new ProcessStartInfo(SDK.Python(sdk),args){
            WorkingDirectory=sdk,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        pi.EnvironmentVariables["RENPY_PATH_TO_SAVES"]=Path.Combine(dir,"saves");
        pi.EnvironmentVariables["PYTHONUNBUFFERED"]="1";
        pi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
        using(var proc=new Process{StartInfo=pi})
        {
            DataReceivedEventHandler append=(s,e)=>{if(e.Data==null)return;
                lock(detail){if(detail.Length<250000)detail.AppendLine(e.Data);}
                if(e.Data.StartsWith("[rpytest]"))notify(e.Data);};
            proc.OutputDataReceived+=append;proc.ErrorDataReceived+=append;
            proc.Start();proc.BeginOutputReadLine();proc.BeginErrorReadLine();
            if(!proc.WaitForExit(seconds*1000)){
                if(!proc.HasExited)proc.Kill();
                proc.WaitForExit();
                throw new TimeoutException("Превышено время ожидания SDK.");
            }
            proc.WaitForExit();code=proc.ExitCode;
        }
        if(code!=0)throw new Exception("Процесс завершился с ошибкой.");
    }
    static void CheckZip(string path)
    {
        using(var file=File.OpenRead(path))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
        {
            if(!zip.Entries.Any(e=>e.FullName.EndsWith("/Novel.exe",StringComparison.OrdinalIgnoreCase)&&e.Length>0)
              || !zip.Entries.Any(e=>e.FullName.Contains("/game/")&&e.Length>0)
              || !zip.Entries.Any(e=>e.FullName.Contains("/lib/py3-windows-x86_64/")&&e.Length>0)
              || zip.Entries.Any(e=>e.Name.StartsWith("studio-tests.")||e.Name=="script-map.txt"))
                throw new Exception("Проверьте состав ZIP. Нужны Novel.exe, игра и библиотеки Windows.");
            foreach(var entry in zip.Entries)using(var stream=entry.Open())stream.CopyTo(Stream.Null);
        }
    }
    void Prepare(string path)
    {
        File.WriteAllText(Path.Combine(path,"game","studio-build.rpy"),"define build.name = \"Novel\"\ndefine build.directory_name = \"Novel-"+project.version+"\"\n",new UTF8Encoding(false));
        if(icon!=""){
            using(var image=new System.Drawing.Icon(icon))if(image.Width<1)throw new Exception("Некорректная иконка.");
            File.Copy(icon,Path.Combine(path,"icon.ico"));
        }
    }
    public bool Execute()
    {
        dir=Directory.CreateDirectory(Path.Combine(output,"VN-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
        version=SDK.Version(sdk);
        string header="RinTale 1.0.0 · "+version+Environment.NewLine;
        File.WriteAllText(Log,header,Encoding.UTF8);File.WriteAllText(PublicLog,header,Encoding.UTF8);
        bool ok=true;
        for(int i=0;i<stages.Length;i++)
        {
            code=null;detail=new StringBuilder();
            var now=DateTime.Now;var watch=Stopwatch.StartNew();
            string win="";
            if(ok&&(i<4||build))
            {
                notify(stages[i]+"…");
                try
                {
                    switch(i)
                    {
                        case 0:
                            if(build && (!Regex.IsMatch(project.version,@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,39}$")||project.version.EndsWith(".")))
                                throw new Exception("Для версии используйте цифры, латиницу, точку, дефис или подчёркивание.");
                            if(string.IsNullOrWhiteSpace(project.name))throw new Exception("Укажите название игры.");
                            game=Export.Write(project,root,dir,map);
                            if(build)
                            {
                                Prepare(game);
                                var copyRoot=Path.Combine(dir,"build","Novel");
                                foreach(var src in Directory.GetFiles(game,"*",SearchOption.AllDirectories))
                                {
                                    var rel=src.Substring(game.Length+1);
                                    if(rel=="script-map.txt")continue;
                                    var dst=Path.Combine(copyRoot,rel);
                                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                                    File.Copy(src,dst);
                                }
                            }
                            var suite=Suite(project);
                            if(checkSave && suite.Contains("testcase silence:"))suite+=SaveTest;
                            File.WriteAllText(Path.Combine(game,"game","studio-tests.rpy"),suite,new UTF8Encoding(false));
                            detail.AppendLine("Тесты: "+string.Join(", ",Regex.Matches(suite,@"(?m)^testcase (\w+)").Cast<Match>().Select(m=>m.Groups[1].Value)));
                            break;
                        case 1:
                            if(simulate==null && version=="SDK не найден")throw new Exception("Выберите папку SDK в меню «Инструменты».");
                            Run("--version",20);break;
                        case 2:
                            var lint=Path.Combine(dir,"lint.txt");
                            try{Run("renpy.py "+Q(game)+" lint "+Q(lint)+" --error-code",180);}
                            finally{if(File.Exists(lint))detail.AppendLine(File.ReadAllText(lint));}
                            if(!File.Exists(lint)||new FileInfo(lint).Length==0)throw new Exception("Нет отчёта lint.");
                            break;
                        case 3: Run("renpy.py "+Q(game)+" test --nopersist --report-detailed",360);break;
                        case 4:
                            var clean=Path.Combine(dir,"build","Novel");
                            var dest=Directory.CreateDirectory(Path.Combine(dir,"Windows")).FullName;
                            Run("renpy.py "+Q(Path.Combine(sdk,"launcher"))+" distribute "+Q(clean)+" --package win --no-update --destination "+Q(dest),900);
                            archive=Directory.GetFiles(dest,"*.zip").SingleOrDefault();
                            if(archive==null)throw new Exception("SDK не создал ZIP.");
                            break;
                        case 5:CheckZip(archive);break;
                    }
                    states[i]="Пройдено";
                }
                catch(Exception ex)
                {
                    ok=false;states[i]="Ошибка";detail.AppendLine(ex.Message);
                    var native=ex as Win32Exception;
                    if(native!=null)win=" · Windows "+native.NativeErrorCode;
                    if(game!=null)foreach(var name in new[]{"errors.txt","traceback.txt"}){
                        var f=Path.Combine(game,name);
                        if(File.Exists(f))detail.AppendLine(File.ReadAllText(f));
                    }
                }
            }
            watch.Stop();
            if(!ok)errors.AddRange(Lines(detail.ToString()).Where(map.ContainsKey).Except(errors).ToArray());
            string summary=now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+stages[i]+" · "+states[i]+" · "+watch.ElapsedMilliseconds+" мс · код "+(code.HasValue?code.ToString():"—")+win+Environment.NewLine;
            File.AppendAllText(Log,summary+detail.ToString(),Encoding.UTF8);
            File.AppendAllText(PublicLog,summary,Encoding.UTF8);
            notify(summary);
        }
        return ok;
    }
}
