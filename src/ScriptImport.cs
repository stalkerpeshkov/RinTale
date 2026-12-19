using System;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;

public class ScriptImport
{
    public const string Example = @"# Утро
## На кухне
На столе остывает чай.
Мама: Ключи взял?
Серёжа: Сейчас проверю.
- Проверить карман -> Ключи
- Выйти сразу -> За дверью

## Ключи
В кармане звякнула связка.
Серёжа: Теперь точно взял!
-> Лифт

## За дверью
Я потянулся к карману. Пусто.
Мама: Серёж, вернись!
[Конец: Нейтральная]

## Лифт
Двери лифта открылись прямо передо мной.
[Конец: Хорошая]";

    public static string Read(string path, out string format)
    {
        if (new FileInfo(path).Length > 32*1024*1024) throw new Exception("Файл больше 32 МБ. Разделите документ на главы.");
        if (Path.GetExtension(path).ToLowerInvariant()==".docx")
        {
            format="DOCX · основной текст без изображений";
            using (var file=File.OpenRead(path))
            using (var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                var entry=zip.GetEntry("word/document.xml");
                if(entry==null) throw new Exception("В DOCX нет основного текста.");
                using(var stream=entry.Open())
                using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=12000000}))
                {
                    var xml=XDocument.Load(reader);
                    XNamespace w=xml.Root.Name.Namespace;
                    var body=xml.Root.Element(w+"body");
                    if(body==null) throw new Exception("Не удалось прочитать абзацы Word.");
                    var output=new StringBuilder();
                    foreach(var para in body.Descendants(w+"p").Where(x=>!x.Ancestors(w+"p").Any()))
                    {
                        string line=string.Concat(para.Descendants().Where(x=>!x.Ancestors(w+"del").Any()).Select(x=>
                            x.Name==w+"t"?x.Value:x.Name==w+"tab"?"\t":x.Name==w+"br"||x.Name==w+"cr"?"\n":"")).Trim();
                        var style=para.Elements(w+"pPr").Elements(w+"pStyle").Attributes(w+"val").FirstOrDefault();
                        if(style!=null && line!="" && !Regex.IsMatch(line,@"^(#|(?:глава|сцена)\s*:)",RegexOptions.IgnoreCase))
                        {
                            var m=Regex.Match(style.Value,@"^(?:heading|заголовок)\s*([12])$",RegexOptions.IgnoreCase);
                            if(m.Success) line=(m.Groups[1].Value=="1"?"# ":"## ")+line;
                        }
                        output.AppendLine(line);
                    }
                    return output.ToString();
                }
            }
        }
        var bytes=File.ReadAllBytes(path);
        string raw;
        try
        {
            using(var mem=new MemoryStream(bytes))
            using(var text=new StreamReader(mem,new UTF8Encoding(false,true),true))
            {
                raw=text.ReadToEnd();
                format=text.CurrentEncoding.WebName;
            }
        }
        catch(DecoderFallbackException){format="Windows-1251 · проверьте кириллицу"; raw=Encoding.GetEncoding(1251).GetString(bytes);}
        if(raw.Contains("\0")) throw new Exception("Ожидается текстовый файл или DOCX.");
        return raw;
    }

    public class Note
    {
        public int line;
        public string type, detail;
        public override string ToString(){return (line>0?line.ToString().PadLeft(4):"    ")+"    "+type+"    "+detail;}
    }
    public readonly List<Note> rows=new List<Note>();
    public readonly List<Scene> scenes=new List<Scene>();
    public readonly Project result;
    public int errors, added, speeches, choices;
    public bool fresh;
    readonly Dictionary<string,Scene> local=new Dictionary<string,Scene>(StringComparer.OrdinalIgnoreCase);
    readonly List<Action> links=new List<Action>();
    readonly Dictionary<string,List<Actor>> actors;
    readonly Dictionary<string,List<Scene>> existing;
    public readonly Dictionary<string,int> names=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly IDictionary<string,string> mapping;
    readonly bool recognize;
    Chapter chapter;
    Scene scene;
    int heading, chapterLine;
    public string Summary { get {return "Сцен   "+scenes.Count+"     •     Реплик   "+speeches+"     •     Новых героев   "+added+"     •     Выборов   "+choices+"     •     Ошибок   "+errors;} }
    void Log(int n,string type,string value)
    {
        if(type=="Ошибка")errors++;
        rows.Add(new Note {line=n,type=type,detail=value});
    }

    public ScriptImport(Project source,string text,bool speakers=true,IDictionary<string,string> aliases=null)
    {
        if(text.Length>2000000) throw new Exception("Слишком много текста. Разделите его на части до 2 млн символов.");
        recognize=speakers;
        mapping=aliases??new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        result=Store.Copy(source);
        var old=result.Scenes().ToList();
        fresh=old.Count==1 && old[0].events.Count==0 && old[0].name=="Сцена 1" &&
            result.chapters.Count==2 && result.chapters[0].name=="Глава 1" && result.chapters[0].scenes.Contains(old[0]) && old[0].id==result.start &&
            Store.Pack(old[0])==Store.Pack(new Scene{id=old[0].id,name="Сцена 1"}) &&
            !result.screens.Any(t=>t.layers.Any(l=>l.unlock==old[0].id));
        if(fresh) {result.chapters.RemoveAt(0);old.Clear();}
        existing=old.GroupBy(s=>s.name.Trim(),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToList(),StringComparer.OrdinalIgnoreCase);
        actors=result.actors.GroupBy(a=>a.name.Trim(),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToList(),StringComparer.OrdinalIgnoreCase);
        using(var reader=new StringReader(text))
        {
            string line;
            int n=0;
            while((line=reader.ReadLine())!=null)
            {
                n++;
                if(n>50000) throw new Exception("Более 50 000 строк. Импортируйте по главам.");
                line=line.Trim();
                if(line.Length>32000)throw new Exception("Строка "+n+" длиннее 32 000 символов. Разделите её на абзацы.");
                if(line!="") ParseLine(line,n);
            }
        }
        if(chapter!=null && chapter.scenes.Count==0) Log(chapterLine,"Ошибка","В главе нет сцен.");
        if(scenes.Count==0)Log(0,"Ошибка","Вставьте сценарий или откройте файл.");
        else
        {
            Finish(null);
            foreach(var resolve in links) resolve();
            if(fresh) result.start=scenes[0].id;
            else Log(0,"Важно","Проверьте старт и свяжите добавленные сцены с основной историей.");
        }
    }

    void NewChapter(string title,int n)
    {
        if(chapter!=null && chapter.scenes.Count==0) Log(chapterLine,"Ошибка","В главе нет сцен.");
        chapterLine=n;
        chapter=new Chapter{name=title};
        int at=result.chapters.FindIndex(c=>c.endings);
        result.chapters.Insert(at<0?result.chapters.Count:at,chapter);
        Log(n,"Глава",title);
    }

    void Finish(Scene next)
    {
        if(scene==null)return;
        if(scene.events.Count==0) {Log(heading,"Ошибка","Пустая сцена «"+scene.name+"».");return;}
        if(Story.Terminal(scene.events.Last()))return;
        scene.events.Add(next==null?new Ev{kind="Конец"}:new Ev{kind="Переход",target=next.id});
        Log(0,"Авто",next==null?"Конец":"Переход → "+next.name);
    }

    void NewScene(string title,int n)
    {
        if(chapter==null) NewChapter("Импорт",n);
        var next=new Scene{name=title};
        Finish(next);
        scene=next;heading=n;
        chapter.scenes.Add(scene);scenes.Add(scene);
        Log(n,"Сцена",title);
        if(local.ContainsKey(title))Log(n,"Ошибка","Повтор названия сцены «"+title+"».");
        else local.Add(title,scene);
        if(existing.ContainsKey(title))Log(n,"Важно","В проекте уже есть «"+title+"». Создастся отдельная сцена. Ссылки внутри текста ведут в новую.");
    }

    void Link(string name,int n,Action<string> set)
    {
        links.Add(delegate{
            Scene match;
            List<Scene> list;
            if(local.TryGetValue(name,out match)) set(match.id);
            else if(existing.TryGetValue(name,out list) && list.Count==1) set(list[0].id);
            else Log(n,"Ошибка","Не найдена однозначная цель «"+name+"».");
        });
    }

    static Match MatchLine(string line,string pattern)
    {
        return Regex.Match(line,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(350));
    }

    void ParseLine(string line,int n)
    {
        var h=MatchLine(line,@"^(#{1,2}(?=\s|$)|(?:глава|сцена)\s*:)\s*(.*)$");
        if(h.Success)
        {
            string title=h.Groups[2].Value.Trim();
            if(title==""){Log(n,"Ошибка","Нет названия.");return;}
            if(h.Groups[1].Value=="#" || h.Groups[1].Value.StartsWith("Глава",StringComparison.OrdinalIgnoreCase)) NewChapter(title,n);
            else NewScene(title,n);
            return;
        }
        if(chapter==null || chapter.scenes.Count==0)NewScene(chapter==null?"Начало":chapter.name,n);
        Ev last=scene.events.LastOrDefault();
        if(Regex.IsMatch(line,@"^[-*+•]\s+(?:->|→)")){Log(n,"Ошибка","Перед стрелкой нужен текст ответа.");return;}
        var answer=MatchLine(line,@"^[-*+•]\s+(.+?)\s*(?:->|→)\s*(.*)$");
        if(answer.Success)
        {
            if(last!=null && Story.Terminal(last) && last.kind!="Выбор"){Log(n,"Ошибка","Начните следующую сцену перед выбором.");return;}
            if(last==null || last.kind!="Выбор") {last=new Ev{kind="Выбор"};scene.events.Add(last);choices++;}
            var item=new Choice{text=answer.Groups[1].Value.Trim()};
            last.options.Add(item);
            var dest=answer.Groups[2].Value.Trim();
            if(item.text=="")Log(n,"Ошибка","Пустой ответ.");
            Link(dest,n,id=>item.target=id);
            Log(n,"Ответ",item.text+" → "+dest);return;
        }
        if(last!=null && Story.Terminal(last)){Log(n,"Ошибка","После завершения сцены нужен новый заголовок ##.");return;}
        var jump=MatchLine(line,@"^(?:->|→|переход\s*:)\s*(.*)$");
        if(jump.Success)
        {
            var e=new Ev{kind="Переход"};
            scene.events.Add(e);
            string title=jump.Groups[1].Value.Trim();
            Link(title,n,id=>e.target=id);Log(n,"Переход",title);return;
        }
        if(line.StartsWith("[") && line.EndsWith("]"))
        {
            string[] pair=line.Substring(1,line.Length-2).Split(new[]{':'},2);
            string cmd=pair[0].Trim().ToLowerInvariant();
            string value=pair.Length>1?pair[1].Trim():"";
            if(cmd=="конец")
            {
                string ending=value==""?Story.Ends[0]:Story.Ends.FirstOrDefault(t=>t.Equals(value,StringComparison.OrdinalIgnoreCase));
                if(ending==null){Log(n,"Ошибка","Неизвестный тип концовки «"+value+"».");return;}
                scene.ending=ending;scene.events.Add(new Ev{kind="Конец"});Log(n,"Конец",ending);return;
            }
            if(cmd=="пауза")
            {
                double sec;
                if(!double.TryParse(value.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out sec)||sec>86400)
                {Log(n,"Ошибка","Проверьте длительность паузы.");return;}
                scene.events.Add(new Ev{kind="Пауза",seconds=sec});Log(n,"Пауза",value);return;
            }
            if(cmd=="фон" || cmd=="звук" || cmd=="музыка")
            {
                string category=cmd=="фон"?"Фоны":cmd=="звук"?"Звуки":"Музыка";
                var files=result.assets.Where(a=>a.category==category && a.name.Equals(value,StringComparison.OrdinalIgnoreCase)).ToList();
                if(files.Count!=1){Log(n,"Ошибка","Укажите точное имя ресурса в разделе «"+category+"» — "+value);return;}
                string kind=cmd=="фон"?"Фон":cmd=="звук"?"Звук":"Музыка";
                scene.events.Add(new Ev{kind=kind,asset=files[0].id});Log(n,kind,value);return;
            }
            Log(n,"Важно","Неизвестная пометка останется авторским текстом.");
        }
        var talk=MatchLine(line,@"^(\*\*)?([\p{L}][\p{L}\p{M}\d .’'-]{0,49}?)(?:\*\*)?\s*(?::|\s+—\s+)(?:\*\*)?\s*(.*)$");
        bool author=talk.Success && talk.Groups[2].Value.Trim().Equals("Автор",StringComparison.OrdinalIgnoreCase);
        if(talk.Success && (recognize || author) && !Regex.IsMatch(line,@"^(?:https?|ftp)://",RegexOptions.IgnoreCase))
        {
            string name=talk.Groups[2].Value.Trim(),words=talk.Groups[3].Value.Trim();
            if(words==""){Log(n,"Ошибка","Пустая реплика. Допишите текст после имени.");return;}
            if(author)line=words;
            else
            {
                List<Actor> found;
                int count;
                names.TryGetValue(name,out count);
                names[name]=count+1;
                string target;
                if(mapping.TryGetValue(name,out target))
                {
                    if(target=="author")
                    {
                        scene.events.Add(new Ev{kind="Автор",name=line});
                        Log(n,"Автор",line);return;
                    }
                    found=result.actors.Where(a=>a.id==target).ToList();
                    if(found.Count==0){Log(n,"Ошибка","Измените сопоставление для «"+name+"».");return;}
                }
                else if(!actors.TryGetValue(name,out found))
                {
                    var hero=new Actor{name=name};
                    result.actors.Add(hero);added++;actors.Add(name,found=new List<Actor>{hero});
                    Log(n,"Новый герой",name);
                }
                if(found.Count!=1){Log(n,"Ошибка","Несколько персонажей с именем «"+name+"».");return;}
                scene.events.Add(new Ev{actor=found[0].id,name=words});
                speeches++;Log(n,"Реплика",found[0].name+"  ·  "+words);return;
            }
        }
        scene.events.Add(new Ev{kind="Автор",name=line});Log(n,"Автор",line);
    }
}
