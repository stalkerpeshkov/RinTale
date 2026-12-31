using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public partial class Studio
{
    static readonly Color boundary=C("303444"),lavender=C("BBA5FF"),selectedRow=C("342C53"),mint=C("64DCC1");
    static void Rounded(Graphics g,Rectangle r,int radius,Color fill,Color stroke){
        if(r.Width<2||r.Height<2)return;
        int d=Math.Min(radius*2,Math.Min(r.Height,r.Width));
        using(var p=new GraphicsPath())
        using(var b=new SolidBrush(fill))
        using(var pen=new Pen(stroke)){
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            var old=g.SmoothingMode;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillPath(b,p);g.DrawPath(pen,p);
            g.SmoothingMode=old;
        }
    }
    static void Caption(Graphics g,string t,Font font,Color color,Rectangle r,bool center=false){
        if(r.Width<=0)return;
        TextRenderer.DrawText(g,t??"",font,r,color,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    class StudioButton:Button
    {
        public bool Tab,Active,Quiet;
        public string Symbol="",Details=null;
        public bool Compact,Sample;
        public string CompactIcon="";
        bool over,down;
        public StudioButton(){DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){over=down=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){down=true;base.OnMouseDown(e);Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);Invalidate();}
        public override Size GetPreferredSize(Size proposed){
            if(Compact)return new Size(Font.Height+14,Font.Height+14);
            var size=base.GetPreferredSize(proposed);
            if(Symbol!="")size.Width+=Math.Max(20,Font.Height+4);
            return size;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            var baseColor=Parent==null?surface:Parent.BackColor;
            if(baseColor.A<255)baseColor=surface;
            g.Clear(baseColor);
            bool primary=BackColor==accent;
            Color fill=Tab?(Active?selectedRow:baseColor):Quiet?baseColor:BackColor;
            if(Enabled&&over)fill=primary&&!Tab?C("8865F4"):C("363B51");
            if(down)fill=selectedRow;
            bool focus=Focused&&ShowFocusCues;
            var border=focus?lavender:Tab||Quiet||primary?fill:boundary;
            Rounded(g,new Rectangle(1,1,Width-3,Height-3),6,fill,border);
            if(Tab&&Active)using(var b=new SolidBrush(lavender))g.FillRectangle(b,9,Height-3,Width-18,2);
            var textColor=Enabled?(Tab&&Active?lavender:primary?Color.White:ForeColor):C("777F97");
            var area=Rectangle.Inflate(ClientRectangle,-5,0);
            if(Compact){
                using(var ico=new Font("Segoe MDL2 Assets",Font.Size))
                    Caption(g,CompactIcon,ico,textColor,area,true);
                return;
            }
            if(Details!=null){
                using(var ico=new Font("Segoe MDL2 Assets",13))
                    Caption(g,Sample?"\uE768":"\uE8B7",ico,Sample?mint:lavender,new Rectangle(10,0,34,Height),true);
                using(var f=new Font("Segoe UI",10,FontStyle.Bold))
                    Caption(g,Text,f,textColor,new Rectangle(51,Height/2-19,Width-83,21));
                using(var f=new Font("Segoe UI",8.5f))
                    Caption(g,Details,f,muted,new Rectangle(51,Height/2+1,Width-83,18));
                Caption(g,"›",Font,muted,new Rectangle(Width-25,0,20,Height),true);
                return;
            }
            if(Symbol!=""){
                int n=Font.Height+5;
                using(var symbol=new Font("Segoe MDL2 Assets",Font.Size))
                    Caption(g,Symbol,symbol,primary&&!Tab?Color.White:lavender,new Rectangle(6,0,n,Height),true);
                area.X+=n;area.Width-=n;
            }
            Caption(g,Text,Font,textColor,area,true);
        }
    }
    [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr window,string app,string ids);
    static void DarkScroll(Control c){
        EventHandler apply=delegate{SetWindowTheme(c.Handle,"DarkMode_Explorer",null);};
        c.HandleCreated+=apply;
        if(c.IsHandleCreated)apply(c,EventArgs.Empty);
    }
    sealed class StudioTabs:TabControl
    {
        public StudioTabs(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnSelectedIndexChanged(EventArgs e){
            base.OnSelectedIndexChanged(e);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(surface);
            for(int i=0;i<TabCount;i++){
                var r=GetTabRect(i);
                bool active=SelectedIndex==i;
                if(active)Rounded(e.Graphics,Rectangle.Inflate(r,-2,-2),5,selectedRow,Focused?lavender:selectedRow);
                Caption(e.Graphics,TabPages[i].Text,Font,active?lavender:ink,r,true);
            }
        }
    }
    class StudioPicker:ComboBox
    {
        protected override void WndProc(ref Message m){
            base.WndProc(ref m);
            if(DropDownStyle!=ComboBoxStyle.DropDownList||DrawMode!=DrawMode.OwnerDrawFixed||!IsHandleCreated||IsDisposed)return;
            if(m.Msg!=15&&m.Msg!=792&&m.Msg!=791)return;
            if(m.Msg!=15&&m.WParam==IntPtr.Zero)return;
            using(var g=m.Msg==15?CreateGraphics():Graphics.FromHdc(m.WParam)){
                using(var bgBrush=new SolidBrush(Parent==null?surface:Parent.BackColor))g.FillRectangle(bgBrush,ClientRectangle);
                Rounded(g,new Rectangle(1,1,Width-3,Height-3),5,field,Focused?lavender:boundary);
                Caption(g,Text,Font,Enabled?ink:muted,new Rectangle(9,0,Width-33,Height));
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var pen=new Pen(muted,1.5f))g.DrawLines(pen,new[]{new Point(Width-19,Height/2-2),new Point(Width-15,Height/2+2),new Point(Width-11,Height/2-2)});
            }
        }
    }
    static void FitCommands(FlowLayoutPanel bar){
        var items=bar.Controls.OfType<StudioButton>().ToArray();
        bool events=items.Length==6;
        var icons=events?new[]{"\uE710","\uE8BD","\uE74A","\uE74B","\uE8C8","\uE74D"}:
            new[]{"\uE74E","\uE7A7","\uE7A6","\uE8B5","\uE721","\uE9D9","\uE8FD","\uE73E","\uE768","\uE893","\uE74D","\uE768"};
        if(items.Length!=icons.Length)return;
        var tips=new ToolTip();bar.Disposed+=delegate{tips.Dispose();};
        for(int i=0;i<items.Length;i++){
            var item=items[i];item.CompactIcon=icons[i];
            string caption=item.Text;
            if(events&&i==2)caption="Переместить вверх";
            if(events&&i==3)caption="Переместить вниз";
            if(events)item.Margin=new Padding(2);
            if(!events&&i==1)caption="Отменить  Ctrl+Z";
            if(!events&&i==2)caption="Повторить  Ctrl+Y";
            item.AccessibleName=caption;tips.SetToolTip(item,caption);
        }
        int[] order=events?new[]{4,5,1,0}:new[]{4,3,5,6,7,0,9};
        bool fitting=false;
        Action resize=()=>{
            if(fitting||bar.IsDisposed||bar.Width<100)return;
            fitting=true;
            bar.SuspendLayout();
            foreach(var item in items)item.Compact=false;
            int total=bar.Padding.Horizontal+bar.Controls.Cast<Control>().Sum(c=>(c.AutoSize?c.GetPreferredSize(Size.Empty).Width:c.Width)+c.Margin.Horizontal);
            foreach(int i in order){
                if(total<=bar.ClientSize.Width-4)break;
                var item=items[i];int old=item.GetPreferredSize(Size.Empty).Width;
                item.Compact=true;
                total-=old-item.GetPreferredSize(Size.Empty).Width;
            }
            foreach(var item in items){item.Size=item.GetPreferredSize(Size.Empty);item.Invalidate();}
            bar.ResumeLayout(true);
            bar.PerformLayout();
            if(bar.Controls.Count>0){
                bar.AutoSize=false;
                bar.Height=bar.Controls.Cast<Control>().Max(c=>c.Bottom+c.Margin.Bottom)+bar.Padding.Bottom;
            }
            fitting=false;
        };
        bar.SizeChanged+=delegate{resize();};
        resize();
    }
    class DarkMenu:ToolStripProfessionalRenderer
    {
        public DarkMenu(){RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(surface);}
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            if(e.ToolStrip is ToolStripDropDown)using(var pen=new Pen(boundary))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected||e.Item.Pressed)Rounded(e.Graphics,new Rectangle(1,1,e.Item.Width-3,e.Item.Height-3),4,selectedRow,selectedRow);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            e.TextColor=e.Item.Selected?lavender:ink;
            base.OnRenderItemText(e);
        }
    }
    static string TabIcon(string name){
        switch(name){
            case "Сцены":return "\uE714";
            case "Дерево сюжета":return "\uE8FD";
            case "Персонажи":return "\uE716";
            case "Ресурсы":return "\uE8B7";
            case "Интерфейс":return "\uECAA";
            default:return "\uE7B8";
        }
    }
    static void StyleTabs(Button b,bool active,string name){
        var t=(StudioButton)b;t.Tab=true;t.Active=active;t.Symbol=TabIcon(name);
        t.Padding=new Padding(9,4,9,4);
        t.Margin=new Padding(2,3,2,3);
    }
    static void Section(Label l){
        l.TextAlign=ContentAlignment.MiddleLeft;l.BackColor=surface;l.ForeColor=ink;
        l.Height=Math.Max(38,l.Font.Height+16);l.AutoEllipsis=true;
        l.Paint+=(s,e)=>{using(var pen=new Pen(boundary))e.Graphics.DrawLine(pen,0,l.Height-1,l.Width,l.Height-1);};
    }
    void PaintInputs(object sender,PaintEventArgs e){
        var panel=(Control)sender;
        foreach(var t in panel.Controls.OfType<TextBox>()){
            var r=Rectangle.Inflate(t.Bounds,7,5);
            if(r.IntersectsWith(e.ClipRectangle))Rounded(e.Graphics,r,6,field,t.Focused?lavender:boundary);
        }
    }
    internal void CheckVisual(string path){
        WindowState=FormWindowState.Normal;
        Size=new Size(1490,930);Application.DoEvents();
        recent.Clear();Home();Application.DoEvents();
        CaptureUI(path,"home130");
        Begin(Store.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(path,"stage.vnproj"))),path);
        ev=scene.events[5];RefreshAll();Application.DoEvents();
        CaptureUI(path,"editor130");
        Size=MinimumSize;Application.DoEvents();CaptureUI(path,"small130");
        CheckViewport();
        Font=new Font("Segoe UI",13);scale=1.3f;Page("Сцены");Application.DoEvents();CaptureUI(path,"large130");CheckViewport();
        Font=new Font("Segoe UI",10);scale=1;
        Size=new Size(1490,930);Page("Ресурсы");Application.DoEvents();CaptureUI(path,"assets130");
        Page("Персонажи");Application.DoEvents();CaptureUI(path,"cast130");
    }
    void CheckViewport(){
        if(canvas.Width<100||canvas.Height<90||list.SelectedIndex<0||list.GetItemRectangle(list.SelectedIndex).Bottom>list.ClientSize.Height+1)
            throw new Exception("Недостаточно места для кадра или текущего события");
        if(tools.Controls.Cast<Control>().Any(c=>c.Bottom>tools.ClientSize.Height+1))
            throw new Exception("Команда за границей панели");
    }
    void CaptureUI(string path,string name){
        using(var b=new Bitmap(Width,Height)){
            DrawToBitmap(b,new Rectangle(Point.Empty,Size));
            b.Save(System.IO.Path.Combine(path,name+".png"));
        }
    }
    void StyleTree(){
        tree.DrawMode=TreeViewDrawMode.OwnerDrawAll;
        tree.FullRowSelect=true;tree.ShowPlusMinus=false;tree.ShowNodeToolTips=true;
        tree.Scrollable=true;tree.Indent=16;
        tree.NodeMouseClick+=(s,e)=>{
            if(e.Node.TreeView!=tree)return;
            if(e.Node.Level==0&&e.X<30)e.Node.Toggle();
            else if(tree.SelectedNode!=e.Node)tree.SelectedNode=e.Node;
        };
        tree.DrawNode+=(s,e)=>{
            if(e.Node==null||e.Bounds.Height<1)return;
            var g=e.Graphics;
            bool sel=tree.SelectedNode==e.Node;
            var r=new Rectangle(7,e.Bounds.Top+1,tree.ClientSize.Width-15,e.Bounds.Height-3);
            var sc=e.Node.Tag as Scene;
            if(sel)Rounded(g,r,6,selectedRow,selectedRow);
            if(sc==null){
                var ch=e.Node.Tag as Chapter;
                if(ch==null)return;
                using(var f=new Font(tree.Font,FontStyle.Bold)){
                    Caption(g,e.Node.IsExpanded?"⌄":"›",f,lavender,new Rectangle(9,r.Top,20,r.Height),true);
                    Caption(g,(ch.endings?"⚑  ":"")+ch.name,f,ink,new Rectangle(32,r.Y,r.Width-55,r.Height));
                }
                Caption(g,ch.scenes.Count.ToString(),tree.Font,muted,new Rectangle(r.Right-30,r.Y,28,r.Height),true);
                return;
            }
            var dot=sc.progress=="Готово"?mint:sc.progress=="В работе"?C("F1BE73"):C("798299");
            using(var brush=new SolidBrush(dot)){g.SmoothingMode=SmoothingMode.AntiAlias;g.FillEllipse(brush,r.Right-18,r.Top+r.Height/2-3,7,7);}
            Caption(g,sc.favorite?"★":sc.id==p.start?"▶":"•",tree.Font,sc.favorite?C("F1BE73"):sel||sc.id==p.start?lavender:muted,new Rectangle(22,r.Top,22,r.Height),true);
            Caption(g,sc.name+(string.IsNullOrWhiteSpace(sc.note)?"":"  ✎"),tree.Font,tags.ContainsKey(sc.mark??"")?tags[sc.mark]:sel?Color.White:ink,new Rectangle(49,r.Top,r.Width-68,r.Height));
        };
    }
    void AdaptList(object sender,EventArgs e){
        var box=(ListBox)sender;
        if(box.IsDisposed||box.Width<5||box.Height<5)return;
        int unit=box.Font.Height;
        int itemHeight=box.Width<unit*27?unit*2+14:Math.Max(unit+12,(int)(38*scale));
        if(box.ItemHeight!=itemHeight)box.ItemHeight=itemHeight;
        if(box.SelectedIndex<0||box.TopIndex<0)return;
        int count=Math.Max(1,box.ClientSize.Height/itemHeight);
        if(box.SelectedIndex>=box.TopIndex+count)box.TopIndex=box.SelectedIndex-count+1;
        else if(box.SelectedIndex<box.TopIndex)box.TopIndex=box.SelectedIndex;
    }
    static void AdaptTabs(FlowLayoutPanel tabs){
        bool narrow=false,changing=false;
        Action fit=()=>{
            bool next=tabs.ClientSize.Width<150+tabs.Font.Height*43;
            if(changing||next==narrow)return;
            changing=true;narrow=next;
            tabs.SuspendLayout();
            foreach(var tab in tabs.Controls.OfType<StudioButton>()){
                tab.Symbol=narrow?"":TabIcon(tab.Text);
                tab.Padding=new Padding(narrow?4:9,4,narrow?4:9,4);
                tab.Invalidate();
            }
            tabs.ResumeLayout(true);
            changing=false;
        };
        tabs.SizeChanged+=delegate{fit();};fit();
    }
    void DrawEvent(object sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=rows.Count)return;
        var x=rows[e.Index] as Ev;if(x==null)return;
        var g=e.Graphics;var r=e.Bounds;
        bool sel=(e.State&DrawItemState.Selected)!=0;
        using(var b=new SolidBrush(sel?selectedRow:e.Index%2==0?surface:C("1B1E2A")))g.FillRectangle(b,r);
        if(sel)using(var b=new SolidBrush(lavender))g.FillRectangle(b,r.X,r.Y,3,r.Height);
        int unit=list.Font.Height,offset=r.X+8;
        bool stacked=r.Height>=unit*2+10;
        Rectangle original=r;
        if(stacked)r.Height=unit+10;
        Caption(g,(x.bookmarked?"⚑ ":"")+(e.Index+1).ToString("00"),list.Font,x.bookmarked?C("F1BE73"):sel?lavender:muted,new Rectangle(offset,r.Y,unit*3,r.Height),true);
        offset+=unit*3+4;
        var color= x.kind=="Реплика"?lavender:x.kind=="Музыка"||x.kind=="Звук"?C("F1BE73"):x.kind=="Выбор"||x.kind=="Переход"?C("FF9FBC"):x.kind=="Автор"?muted:mint;
        using(var font=new Font(list.Font.FontFamily,list.Font.Size*.89f,FontStyle.Bold)){
            var badge=new Rectangle(offset,r.Y+(r.Height-unit-5)/2,unit*6,unit+4);
            Rounded(g,badge,5,Color.FromArgb(29,color),Color.FromArgb(12,color));
            Caption(g,x.kind,font,color,badge,true);
            offset=badge.Right+14;
        }
        string text=list.Items[e.Index].ToString();
        int start=text.IndexOf("     ",StringComparison.Ordinal);
        if(start>=0)text=text.Substring(start+5);
        if(text.StartsWith(x.kind+"     "))text=text.Substring(x.kind.Length+5);
        if(x.kind=="Реплика"&&x.actor!=""){
            var who=p.Title(x.actor);
            if(text.StartsWith(who+"   ")){
                Caption(g,who,list.Font,sel?Color.White:C("CEBFFF"),new Rectangle(offset,r.Y,unit*5,r.Height));
                offset+=unit*5+6;text=text.Substring(who.Length+3);
            }
        }
        if(stacked){
            offset=original.Left+16;
            r=new Rectangle(original.Left,original.Top+unit+8,original.Width,original.Height-unit-10);
        }
        Caption(g,text,list.Font,sel?Color.White:ink,new Rectangle(offset,r.Top,r.Right-offset-10,r.Height));
    }
}
