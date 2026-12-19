using System;
using System.IO;
using System.Text;
using System.Linq;

static class Preflight
{
    public static int Run(string sdk,string output)
    {
        if(Directory.Exists(output)) throw new IOException("Для проверки нужна новая папка.");
        Directory.CreateDirectory(output);
        string log=Path.Combine(output,"results.txt");
        bool pass=true;
        foreach(string name in new[]{"Frequency","Morning","Import"})
        {
            try
            {
                string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name);
                var p=name=="Import" ? new ScriptImport(Project.New(),ScriptImport.Example).result :
                    Store.Parse(File.ReadAllText(Path.Combine(root,"project.vnproj")));
                var test=new Release{sdk=sdk,project=p,root=root,output=Path.Combine(output,name),
                    checkSave=name=="Frequency",build=name=="Frequency"};
                var suite=Release.Suite(p);
                string expected=name=="Frequency"?"silence":name=="Morning"?"morning":"empty_pocket";
                if(!suite.Contains("testcase "+expected+":"))throw new Exception("Не найден исходный демопроект.");
                bool ok=test.Execute();
                pass &= ok;
                File.AppendAllText(log,name+Environment.NewLine+File.ReadAllText(test.PublicLog)+Environment.NewLine,Encoding.UTF8);
            }
            catch(Exception ex)
            {
                pass=false;
                File.AppendAllText(log,name+" · Ошибка подготовки · "+ex.GetType().Name+Environment.NewLine,Encoding.UTF8);
                File.WriteAllText(Path.Combine(output,name+".error.txt"),ex.ToString());
            }
        }
        return pass?0:1;
    }
}
