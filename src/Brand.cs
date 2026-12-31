using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;

public class RinWindow : Form
{
    internal static Rectangle InitialBounds(Rectangle area,Size preferred,Size minimum)
    {
        int w=Math.Min(area.Width,Math.Max(minimum.Width,Math.Min(preferred.Width,area.Width*9/10)));
        int h=Math.Min(area.Height,Math.Max(minimum.Height,Math.Min(preferred.Height,area.Height*9/10)));
        return new Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
    }

    protected void OpenWindowed(Form parent)
    {
        var editor=(parent??this) as Studio;
        string file=editor==null?null:editor.prefs+"."+GetType().Name;
        FormClosed+=delegate {
            if(file==null)return;
            var r=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file));Store.Atomic(file,string.Join(",",r.X,r.Y,r.Width,r.Height),null); }
            catch(IOException){} catch(UnauthorizedAccessException){}
        };
        StartPosition=FormStartPosition.Manual;
        WindowState=FormWindowState.Normal;
        Load+=delegate {
            var area=(parent==null?Screen.FromPoint(System.Windows.Forms.Cursor.Position):Screen.FromControl(parent)).WorkingArea;
            Bounds=InitialBounds(area,Size,MinimumSize);
            if(!File.Exists(file))return;
            try {
                var a=File.ReadAllText(file).Split(',');
                int x,y,w,h;
                if(a.Length!=4||!int.TryParse(a[0],out x)||!int.TryParse(a[1],out y)||!int.TryParse(a[2],out w)||!int.TryParse(a[3],out h))return;
                foreach(var screen in Screen.AllScreens) {
                    var b=screen.WorkingArea;
                    if(!b.Contains(x,y))continue;
                    w=Math.Min(b.Width,Math.Max(MinimumSize.Width,w)); h=Math.Min(b.Height,Math.Max(MinimumSize.Height,h));
                    if(w==b.Width&&h==b.Height)return;
                    Bounds=new Rectangle(Math.Min(x,b.Right-w),Math.Min(y,b.Bottom-h),w,h);
                    break;
                }
            } catch(IOException){} catch(UnauthorizedAccessException){}
        };
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        int dark=1;
        if(DwmSetWindowAttribute(Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(Handle,19,ref dark,4);
    }

    public RinWindow()
    {
        Icon = Brand.AppIcon;
        ShowIcon = true;
    }
}

internal static class Brand
{
    static readonly Assembly Assembly = typeof(Brand).Assembly;
    public static readonly string Version = Assembly.GetName().Version.ToString(3);
    public static string Title { get { return "RinTale   /   " + Version; } }
    public static readonly Icon AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    static readonly Bitmap Wordmark = LoadLogo();

    static Bitmap LoadLogo()
    {
        using (var stream = Assembly.GetManifestResourceStream("logo"))
        using (var source = Image.FromStream(stream))
            return new Bitmap(source);
    }

    public static PictureBox Logo(int width, int height)
    {
        return new PictureBox { Size = new Size(width,height), Image = Wordmark,
            BackColor=Color.Transparent, SizeMode=PictureBoxSizeMode.Zoom, AccessibleName="RinTale", TabStop=false };
    }

    public static string Resource(string id)
    {
        using (var reader=new StreamReader(Assembly.GetManifestResourceStream(id)))
            return reader.ReadToEnd();
    }
}

public partial class Studio
{
    static void ReadDocument(IWin32Window owner,string title,string text)
    {
        using(var window=new RinWindow { Text="RinTale   /   "+title, 
            StartPosition=FormStartPosition.CenterParent,Size=new Size(850,650),BackColor=surface,Padding=new Padding(18) })
        {
            var viewer=new RichTextBox { Dock=DockStyle.Fill, ReadOnly=true, BackColor=surface, ForeColor=ink,
                Font=new Font("Segoe UI",11), BorderStyle=BorderStyle.None,DetectUrls=false,Text=text };
            window.Controls.Add(viewer);
            var bar=new Panel { Dock=DockStyle.Top, Height=42 };
            var query=new TextBox { Dock=DockStyle.Fill, Font=viewer.Font, AccessibleName="Найти в документе" };
            var status=new Label { Dock=DockStyle.Right,Width=125,ForeColor=ink,TextAlign=ContentAlignment.MiddleCenter };
            var prev=new Button { Dock=DockStyle.Right,Width=88,Text="Назад",UseVisualStyleBackColor=true };
            var next=new Button { Dock=DockStyle.Right,Width=88,Text="Далее",UseVisualStyleBackColor=true };
            bar.Controls.AddRange(new Control[]{query,status,prev,next});
            window.Controls.Add(bar);
            viewer.HideSelection=false;
            string body=viewer.Text;
            int cursor=-1;
            int[] hits=new int[0];
            Action<int> move=step=>{
                if(hits.Length==0)return;
                cursor=(cursor+step+hits.Length)%hits.Length;
                viewer.Select(hits[cursor],query.TextLength);
                viewer.ScrollToCaret();
                status.Text=(cursor+1)+" из "+hits.Length;
            };
            Action refresh=()=>{
                hits=DocumentHits(body,query.Text);
                cursor=-1;
                prev.Enabled=next.Enabled=hits.Length>0;
                status.Text=query.TextLength==0?"Ctrl+F":"Не найдено";
                viewer.Select(0,0);
                move(1);
            };
            query.TextChanged+=(s,e)=>refresh();
            next.Click+=(s,e)=>move(1);
            prev.Click+=(s,e)=>move(-1);
            window.KeyPreview=true;
            window.KeyDown+=(s,e)=>{
                if(e.Control && e.KeyCode==Keys.F){ query.Focus();query.SelectAll(); }
                else if(e.KeyCode==Keys.F3 || (query.Focused && e.KeyCode==Keys.Enter))move(e.Shift?-1:1);
                else if(e.KeyCode==Keys.Escape)window.Close();
                else return;
                e.SuppressKeyPress=true;
            };
            refresh();
            window.ActiveControl=query;
            window.ShowDialog(owner);
        }
    }

    static int[] DocumentHits(string body,string query)
    {
        var hits=new System.Collections.Generic.List<int>();
        if(query.Length>0)
            for(int i=0;(i=body.IndexOf(query,i,StringComparison.OrdinalIgnoreCase))>=0;i+=query.Length)
                hits.Add(i);
        return hits.ToArray();
    }

    static string Manual()
    {
        var text=Brand.Resource("guide")+"\r\n\r\n"+Brand.Resource("import");
        return Regex.Replace(Regex.Replace(text,@"(?m)^#+\s*",""),@"\[([^\]]+)\]\([^)]+\)","$1").Replace("**","").Replace("\u0060","");
    }

    void Guide(){ ReadDocument(this,"Руководство",Manual()); }

    string Info()
    {
        return "RinTale "+Brand.Version+Environment.NewLine+"Windows "+Environment.OSVersion.Version+
            " · "+(Environment.Is64BitProcess?"x64":"x86")+Environment.NewLine+
            SDK.Version(sdk)+(p==null?"":Environment.NewLine+"Схема проекта "+p.schema);
    }

    static LinkLabel AboutLink(string text,int x,int y,Action action)
    {
        var link=new LinkLabel { Text=text,Location=new Point(x,y),AutoSize=true,LinkColor=C("D5B5FF"),
            ActiveLinkColor=Color.White,VisitedLinkColor=C("D5B5FF"),Font=new Font("Segoe UI",11),UseMnemonic=false };
        link.LinkClicked+=(s,e)=>Safe(action);
        return link;
    }

    Form AboutWindow()
    {
        var d=new RinWindow { Text="О программе",  ClientSize=new Size(680,484),
            BackColor=C("13121D"),ForeColor=ink,Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterParent, FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,AutoScroll=true };
        var logo=Brand.Logo(408,104);
        logo.Location=new Point(136,22);
        d.Controls.Add(logo);
        Action<string,int,int,int,float,Color> label=(text,x,y,w,size,color)=>d.Controls.Add(
            new Label{Text=text,Bounds=new Rectangle(x,y,w,32),TextAlign=x==0?ContentAlignment.MiddleCenter:ContentAlignment.MiddleLeft,
                ForeColor=color,Font=new Font("Segoe UI",size),UseMnemonic=false});
        var soft=C("C5BEDA");
        label("Визуальный конструктор новелл",0,133,680,15,ink);
        label("Версия "+Brand.Version,0,165,680,12,C("CCADFF"));
        d.Controls.Add(new Panel{Bounds=new Rectangle(34,211,612,1),BackColor=C("494159")});
        label("Автор проекта",34,224,200,11,soft);
        var author=AboutLink("Пешик (Peshik)",236,230,()=>Process.Start("https://dzen.ru/pesh1k"));
        author.LinkColor=ink;author.LinkBehavior=LinkBehavior.HoverUnderline;
        d.Controls.Add(author);
        label("При поддержке",34,261,200,11,soft);
        label("OpenAI Codex",236,261,397,11,ink);
        label("Движок игр",34,298,200,11,soft);
        label("Ren’Py",236,298,397,11,ink);
        var repo=AboutLink("GitHub",34,356,()=>Process.Start("https://github.com/stalkerpeshkov/RinTale"));
        d.Controls.Add(repo);
        d.Controls.Add(AboutLink("Руководство",128,356,()=>ReadDocument(d,"Руководство",Manual())));
        d.Controls.Add(AboutLink("Лицензии",267,356,()=>ReadDocument(d,"Лицензии",
            "RinTale   © 2026 Peshik\r\n\r\nРедактор использует Microsoft .NET Framework. Для запуска и сборки игр подключается внешний SDK Ren’Py. Ниже приведены условия из дистрибутива Ren’Py 8.6.2.\r\n\r\n"+Brand.Resource("licenses"))));
        LinkLabel copy=null;
        copy=AboutLink("Скопировать версии",462,356,()=>{Clipboard.SetText(Info());copy.Text="Скопировано";});
        d.Controls.Add(copy);
        var footer=new Panel{BackColor=C("211F30"),Dock=DockStyle.Bottom,Height=72};
        footer.Controls.Add(new Label{Text="© 2026 Peshik",AutoSize=true,Location=new Point(34,25),ForeColor=soft});
        var close=Btn("   Закрыть   ",d.Close,true);
        close.Location=new Point(515,15);close.DialogResult=DialogResult.OK;
        footer.Controls.Add(close);d.Controls.Add(footer);
        d.CancelButton=close;d.AcceptButton=close;d.ActiveControl=close;
        d.AutoScaleDimensions=new SizeF(96,96);d.AutoScaleMode=AutoScaleMode.Dpi;
        return d;
    }

    void About(){using(var d=AboutWindow())d.ShowDialog(this);}

    public void BrandCheck(string dir)
    {
        if(WindowState!=FormWindowState.Normal ||
           InitialBounds(new Rectangle(-1920,0,1920,1040),new Size(1440,900),MinimumSize)!=new Rectangle(-1680,70,1440,900) ||
           InitialBounds(new Rectangle(0,0,1366,728),new Size(1440,900),new Size(1080,690))!=new Rectangle(68,19,1229,690))
            throw new Exception("Window placement");
        if(DocumentHits("Якорь и ЯКОРЬ","якорь").Length!=2 || DocumentHits("abc","").Length!=0 || DocumentHits(Manual(),"Ctrl+F").Length==0 || !Manual().Contains("Ctrl+H")||!Brand.Resource("licenses").Contains("MIT")||
           Info().Contains(dir)||Info().Contains(sdk)||Brand.AppIcon==null)throw new Exception("Brand resources");
        using(var d=AboutWindow()){
            d.Show(this);Application.DoEvents();
            foreach(Control c in d.Controls)
                if(c.Right>d.ClientSize.Width||c.Bottom>d.ClientSize.Height)throw new Exception("About bounds "+c.Text);
            using(var b=new Bitmap(d.Width,d.Height)){
                d.DrawToBitmap(b,new Rectangle(Point.Empty,d.Size));
                b.Save(Path.Combine(dir,"about.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            d.Close();
        }
    }
}
