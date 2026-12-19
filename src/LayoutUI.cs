using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

public partial class Studio
{
    partial class Designer
    {
        readonly HashSet<string> marked=new HashSet<string>();
        readonly Dictionary<Layer,Point> origins=new Dictionary<Layer,Point>();
        readonly HashSet<string> overflow=new HashSet<string>();
        Rectangle envelope;
        Layer style;
        CheckBox magnet, guides, stress;
        ComboBox step, viewport, arrange;
        int gx=-1,gy=-1;
        float zx=1,zy=1;
        Button applyStyle,alignButton;
        Label selection;
        Size Target { get {return viewport.SelectedIndex<=0?new Size(P.width,P.height):Composition.Sizes[viewport.SelectedIndex-1];} }
        int StepSize { get {return int.Parse(step.Text);} }
        Layer[] Selected { get {return screen.layers.Where(a=>marked.Contains(a.id)).ToArray();} }
        void SetupLayout(Panel mid)
        {
            board.EnableKeyboard();
            layers.SelectionMode=SelectionMode.MultiExtended;
            var tools=Bar();
            tools.BackColor=bg;
            magnet=ToggleBox("Привязка",false);
            guides=ToggleBox("Направляющие",true);
            step=SelectBox(new[]{"4","8","10","20","40"},58);
            step.SelectedIndex=3;
            tools.Controls.Add(magnet);
            tools.Controls.Add(Lab("Шаг"));
            tools.Controls.Add(step);
            tools.Controls.Add(guides);
            tools.Controls.Add(Lab("Кадр"));
            viewport=SelectBox(new[]{"Проект"}.Concat(Composition.Sizes.Select(v=>v.Width+" × "+v.Height)),144);
            tools.Controls.Add(viewport);
            stress=ToggleBox("Длинный текст",false);
            stress.CheckedChanged+=(s,e)=>board.Invalidate();
            tools.Controls.Add(stress);
            tools.Controls.Add(Btn("Кадр PNG…",SaveFrame));
            viewport.SelectedIndexChanged+=(s,e)=>{Hint();board.Invalidate();};
            step.SelectedIndexChanged+=(s,e)=>board.Invalidate();
            guides.CheckedChanged+=(s,e)=>board.Invalidate();
            var group=Bar();
            arrange=SelectBox(new[]{"По левому краю","По центру X","По правому краю","По верхнему краю","По центру Y","По нижнему краю","Интервалы по X","Интервалы по Y"},165);
            group.Controls.Add(arrange);
            group.Controls.Add(alignButton=Btn("Применить к слоям",()=>ArrangeNow(arrange.SelectedIndex)));
            group.Controls.Add(Btn("Взять стиль",()=>{
                if(layer==null||marked.Count!=1) throw new Exception("Выберите один слой для копирования оформления.");
                style=Store.Copy(layer);Hint();count.Text="Стиль скопирован · "+style.type;
            }));
            group.Controls.Add(applyStyle=Btn("Перенести стиль…",PreviewStyle));
            group.Controls.Add(selection=Lab(""));
            mid.Controls.Add(group);
            mid.Controls.Add(tools);
        }
        void RefreshSelection()
        {
            selection.Text="Выбрано   "+marked.Count+"   ·   Ctrl + щелчок";
            alignButton.Enabled=!preview.Checked && marked.Count>0;
            applyStyle.Enabled=!preview.Checked && style!=null && marked.Count>0;
        }
        void ArrangeNow(int command)
        {
            if(preview.Checked||marked.Count==0)return;
            if(command>=6 && marked.Count<3)throw new Exception("Для равных интервалов выберите три слоя или больше.");
            Edit(()=>Composition.Arrange(Selected,command));
            board.Focus();
        }
        void Nudge(int dx,int dy)
        {
            var group=Selected;
            if(group.Length==0)return;
            var d=Composition.Limit(Composition.Box(group),dx,dy);
            Edit(()=>{foreach(var a in group){a.x+=d.X;a.y+=d.Y;}});
        }
        void Illustration(Graphics g,Size size,bool full,Layer sample)
        {
            float z=zoom,x=zx,y=zy;
            int left=ox,top=oy;
            var oldWarnings=overflow.ToArray();
            try
            {
                g.Clear(bg);
                DrawBoard(g,size,full?0:16,true,sample);
            }
            finally
            {
                zoom=z;zx=x;zy=y;ox=left;oy=top;
                overflow.Clear();overflow.UnionWith(oldWarnings);
            }
        }

        void SaveFrame()
        {
            var size=Target;
            using(var file=new SaveFileDialog {Filter="Изображение PNG|*.png",FileName=screen.key+"-"+size.Width+"x"+size.Height+".png"})
            {
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                using(var image=new Bitmap(size.Width,size.Height))
                {
                    using(var g=Graphics.FromImage(image))Illustration(g,size,true,null);
                    image.Save(file.FileName,System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        void PreviewStyle()
        {
            var group=Selected;
            if(group.Length==0||style==null)return;
            if(group.Any(a=>a.type!=style.type))throw new Exception("Выберите слои того же типа, что и образец — "+style.type+".");

            using(var dialog=new RinWindow{Text="Оформление   /   "+screen.name,BackColor=bg,ForeColor=ink,
                Size=new Size(890,640),MinimumSize=new Size(580,390),StartPosition=FormStartPosition.CenterParent,Font=Font})
            {
                var view=new Canvas{Dock=DockStyle.Fill,BackColor=bg};
                var commands=Bar();commands.Dock=DockStyle.Bottom;
                var compare=ToggleBox("Показать исходное оформление",false);
                compare.CheckedChanged+=(s,e)=>view.Invalidate();
                commands.Controls.Add(compare);
                commands.Controls.Add(Btn("Применить · "+group.Length,()=>dialog.DialogResult=DialogResult.OK,true));
                commands.Controls.Add(Btn("Отмена",dialog.Close));
                dialog.Controls.Add(view);dialog.Controls.Add(commands);
                view.Paint+=(s,e)=>{
                    Illustration(e.Graphics,view.ClientSize,false,compare.Checked?null:style);
                };
                if(dialog.ShowDialog(this)==DialogResult.OK)
                    Edit(()=>{foreach(var a in group)Composition.Style(style,a);});
            }
        }

        int Guided(int value,int span,bool horizontal,int delta,out int line)
        {
            line=-1;
            if((ModifierKeys&Keys.Alt)!=0 || delta==0)return value;
            if(magnet.Checked)value=(int)Math.Round((double)value/StepSize)*StepSize;
            if(!guides.Checked)return value;
            var points=new List<int>(horizontal?new[]{0,960,1920}:new[]{0,540,1080});
            foreach(var a in screen.layers.Where(t=>t.visible&&!marked.Contains(t.id)))
            {
                int pos=horizontal?a.x:a.y,len=horizontal?a.w:a.h;
                points.Add(pos);points.Add(pos+len/2);points.Add(pos+len);
            }
            return Composition.Magnet(value,span,points,magnet.Checked?0:(int)(5/(horizontal?zx:zy)),out line);
        }

        void LayoutSmoke(string dir)
        {
            var original=Store.Pack(P);
            screen=P.screens.First(x=>x.key=="main_menu");
            var buttons=screen.layers.Where(a=>a.type=="Кнопка").Take(3).ToArray();
            layer=buttons[0];
            marked.Clear();
            foreach(var a in buttons)marked.Add(a.id);
            Sync();
            LayoutTests.Require(layers.SelectedItems.Count==3,"multiple selection");
            Edit(()=>{buttons[1].x+=27;buttons[1].y+=13;buttons[2].y-=12;buttons[2].w+=15;});
            var offset=Store.Pack(P);
            ArrangeNow(0);
            var aligned=Store.Pack(P);
            ArrangeNow(7);
            var spaced=Store.Pack(P);
            LayoutTests.Require(spaced!=aligned && aligned!=offset,"two edits");
            Undo(true);LayoutTests.Require(Store.Pack(P)==aligned,"undo spacing");
            Undo(true);LayoutTests.Require(Store.Pack(P)==offset,"undo alignment");
            Undo(false);Undo(false);
            LayoutTests.Require(Store.Pack(P)==spaced && Selected.Length==3,"redo group");
            var saveDir=Path.Combine(dir,"layout");
            Store.Save(P,saveDir,false);
            LayoutTests.Require(Store.Pack(Store.Parse(File.ReadAllText(Path.Combine(saveDir,"project.vnproj"))))==spaced,"reopen");
            Nudge(-10000,-10000);
            LayoutTests.Require(Composition.Box(Selected).Location==Point.Empty,"move border");
            Undo(true);
            grid.Checked=true;
            arrange.SelectedIndex=7;
            style=Store.Copy(layer);Hint();
            board.Refresh();Application.DoEvents();
            using(var img=new Bitmap(Width,Height))
            {
                DrawToBitmap(img,new Rectangle(Point.Empty,Size));
                img.Save(Path.Combine(dir,"layout.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            grid.Checked=false;
            var checkedStyle=Store.Copy(layer);
            checkedStyle.fill="#777777";
            using(var image=new Bitmap(720,420))
            using(var graphics=Graphics.FromImage(image))
                Illustration(graphics,image.Size,false,checkedStyle);
            LayoutTests.Require(Store.Pack(P)==spaced,"style preview integrity");
            stress.Checked=true;
            for(int i=1;i<viewport.Items.Count;i++)
            {
                viewport.SelectedIndex=i;
                foreach(var page in P.screens)
                {
                    screen=page;
                    board.Refresh();
                    var center=World(new Point(ox+(int)(960*zx),oy+(int)(540*zy)));
                    LayoutTests.Require(Math.Abs(center.X-960)<6 && Math.Abs(center.Y-540)<6,"inverse transform");
                }
            }
            using(var frame=new Bitmap(Target.Width,Target.Height))
            {
                using(var graphics=Graphics.FromImage(frame))Illustration(graphics,frame.Size,true,null);
                frame.Save(Path.Combine(dir,"frame.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            stress.Checked=false;
            viewport.SelectedIndex=0;
            screen=P.screens.First(x=>x.key=="main_menu");
            Undo(true);Undo(true);Undo(true);
            LayoutTests.Require(Store.Pack(P)==original,"preview integrity");
            marked.Clear();style=null;
            Sync();
        }
    }
}
