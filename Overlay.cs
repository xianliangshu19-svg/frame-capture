using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Frame {
    internal sealed class Overlay : Form {
        enum Mode { Box, Free, Poly }
        Mode mode;
        readonly Bitmap source;
        readonly bool video, autosave;
        readonly Font label=new Font("Microsoft YaHei UI",10), small=new Font("Microsoft YaHei UI",9);
        readonly Color accent=Color.FromArgb(75,231,206), shade=Color.FromArgb(150,8,15,23), panel=Color.FromArgb(244,18,29,42);
        readonly List<Point> path=new List<Point>();
        Point start, hover;
        bool dragging;
        public Rectangle Selection {get;private set;}
        public bool SaveOnce {get;private set;}
        public Overlay(Rectangle monitor,bool recording,bool save) {
            video=recording;autosave=save;
            source=new Bitmap(monitor.Width,monitor.Height,PixelFormat.Format32bppRgb);
            try { using(var g=Graphics.FromImage(source))g.CopyFromScreen(monitor.Location,Point.Empty,monitor.Size); }
            catch { source.Dispose();throw; }
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Bounds=monitor;
            TopMost=true;KeyPreview=true;Cursor=Cursors.Cross;DoubleBuffered=true;
            hover=Local(PointToClient(Cursor.Position));
        }
        Rectangle DockBox {get {int width=video?386:446;return new Rectangle((ClientSize.Width-width)/2,22,width,44);}}
        Rectangle RecordButton {get {var b=DockBox;return new Rectangle(b.Right-114,b.Top+6,103,32);}}
        Point Local(Point p) {return new Point(Math.Max(0,Math.Min(ClientSize.Width,p.X)),Math.Max(0,Math.Min(ClientSize.Height,p.Y)));}
        Rectangle Rect {get {return dragging&&mode==Mode.Box?CaptureMath.Span(start,hover):Selection;}}
        void Choose(Mode m){if(video)return;mode=m;Selection=Rectangle.Empty;path.Clear();dragging=false;Capture=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Right){if(mode==Mode.Poly&&path.Count>=3)Finish(false);else DialogResult=DialogResult.Cancel;return;}
            if(e.Button!=MouseButtons.Left)return;
            Rectangle b=DockBox;
            if(b.Contains(e.Location)) {
                if(video&&RecordButton.Contains(e.Location))Finish(false);
                if(!video) for(int i=0;i<3;i++)if(new Rectangle(b.X+96+82*i,b.Y+6,79,32).Contains(e.Location))Choose((Mode)i);
                return;
            }
            hover=Local(e.Location);
            if(mode==Mode.Poly) {
                if(path.Count>0&&Distance(path[0],hover)<=10&&path.Count>=3){Finish(false);return;}
                if(path.Count==0||Distance(path[path.Count-1],hover)>2)path.Add(hover);
                Invalidate();return;
            }
            start=hover;Selection=Rectangle.Empty;path.Clear();if(mode==Mode.Free)path.Add(start);
            dragging=true;Capture=true;Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);hover=Local(e.Location);
            Cursor=!dragging&&DockBox.Contains(e.Location)?Cursors.Default:Cursors.Cross;
            if(dragging&&mode==Mode.Free&&path.Count<20000&&Distance(path[path.Count-1],hover)>1.5)path.Add(hover);
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(!dragging||e.Button!=MouseButtons.Left)return;
            hover=Local(e.Location);
            if(mode==Mode.Box)Selection=CaptureMath.Span(start,hover);
            else if(mode==Mode.Free&&path[path.Count-1]!=hover)path.Add(hover);
            dragging=false;Capture=false;
            if(!video)Finish((ModifierKeys&Keys.Shift)!=0);
            Invalidate();
        }
        static double Distance(Point a,Point b) {int x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt((double)x*x+(double)y*y);}
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            switch(e.KeyCode) {
                case Keys.Escape: DialogResult=DialogResult.Cancel; break;
                case Keys.R: Choose(Mode.Box); break;
                case Keys.F: Choose(Mode.Free); break;
                case Keys.P: Choose(Mode.Poly); break;
                case Keys.Tab: if(!video)Choose((Mode)(((int)mode+1)%3)); break;
                case Keys.Enter: if(!dragging)Finish(e.Shift); break;
                case Keys.Back: if(mode==Mode.Poly&&path.Count>0){path.RemoveAt(path.Count-1);Invalidate();} break;
            }
        }
        protected override bool ProcessDialogKey(Keys keyData) {
            if(keyData==Keys.Tab&&!video){Choose((Mode)(((int)mode+1)%3));return true;}
            return base.ProcessDialogKey(keyData);
        }
        Rectangle PathBounds() {
            if(path.Count<3)return Rectangle.Empty;
            int l=path[0].X,t=path[0].Y,r=l,b=t;
            foreach(var p in path){l=Math.Min(l,p.X);t=Math.Min(t,p.Y);r=Math.Max(r,p.X);b=Math.Max(b,p.Y);}
            return Rectangle.FromLTRB(l,t,r+1,b+1);
        }
        void Finish(bool keep) {
            Rectangle r=CaptureMath.Clip(mode==Mode.Box?Selection:PathBounds(),source.Size);
            int min=video?16:3;
            if(r.Width<min||r.Height<min){if(mode==Mode.Free)path.Clear();return;}
            Selection=r;SaveOnce=keep;DialogResult=DialogResult.OK;
        }
        public Bitmap MakeShot() {
            if(mode==Mode.Box)return source.Clone(Selection,PixelFormat.Format32bppRgb);
            var output=new Bitmap(Selection.Width,Selection.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(output))
            using(var region=new GraphicsPath())
            using(var texture=new TextureBrush(source,WrapMode.Clamp)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var points=path.ConvertAll(p=>new Point(p.X-Selection.X,p.Y-Selection.Y)).ToArray();
                region.AddPolygon(points);
                texture.TranslateTransform(-Selection.X,-Selection.Y);
                g.FillPath(texture,region);
            }
            return output;
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.DrawImageUnscaled(source,Point.Empty);
            using(var dark=new SolidBrush(shade))
            using(var visible=new Region(ClientRectangle))
            using(var p=new GraphicsPath())
            using(var edge=new Pen(accent,1.6f)) {
                Rectangle r=Rect;
                if(mode==Mode.Box&&r.Width>0&&r.Height>0) {p.AddRectangle(r);visible.Exclude(p);}
                else if(path.Count>1) {
                    var pts=new List<Point>(path);if(mode==Mode.Poly)pts.Add(hover);
                    if(pts.Count>2){p.AddPolygon(pts.ToArray());visible.Exclude(p);}
                    else p.AddLines(pts.ToArray());
                    r=PathBounds();
                }
                g.FillRegion(dark,visible);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(p.PointCount>1)g.DrawPath(edge,p);
                if(mode==Mode.Poly&&path.Count>0) g.FillEllipse(Brushes.Turquoise,path[0].X-4,path[0].Y-4,8,8);
                if(r.Width>1&&r.Height>1) {
                    string size=r.Width+" × "+r.Height;
                    int width=(int)g.MeasureString(size,small).Width+18;
                    int x=Math.Max(0,Math.Min(r.Left,ClientSize.Width-width)), y=r.Top>=29?r.Top-27:Math.Min(r.Bottom+4,ClientSize.Height-23);
                    Pill(g,new Rectangle(x,y,width,23),panel);
                    using(var w=new SolidBrush(accent))g.DrawString(size,small,w,x+7,y+3);
                }
                DrawTools(g);
            }
            base.OnPaint(e);
        }
        static void Pill(Graphics g,Rectangle r,Color c) {
            using(var b=new SolidBrush(c))
            using(var p=new GraphicsPath()){
                const int d=12;
                p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
                p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                p.CloseFigure();g.FillPath(b,p);
            }
        }
        void DrawTools(Graphics g) {
            Rectangle b=DockBox;Pill(g,b,panel);
            using(var a=new SolidBrush(accent))g.DrawString(video?"●  录屏":"框取 / 截图",label,a,b.X+13,b.Y+12);
            if(video) {
                var button=RecordButton;
                bool ready=Selection.Width>=16&&Selection.Height>=16;
                Pill(g,button,ready?accent:Color.FromArgb(57,74,86));
                using(var c=new SolidBrush(ready?Color.FromArgb(10,29,37):Color.WhiteSmoke))g.DrawString("开始  Enter",small,c,button.X+11,button.Y+8);
                g.DrawString("拖出要录制的区域",small,Brushes.WhiteSmoke,b.X+92,b.Y+12);
            } else {
                string[] tabs={"矩形 R","手绘 F","多边形 P"};
                for(int i=0;i<3;i++) {
                    var box=new Rectangle(b.X+96+i*82,b.Y+6,79,32);
                    if((int)mode==i)Pill(g,box,Color.FromArgb(59,92,99));
                    g.DrawString(tabs[i],small,Brushes.WhiteSmoke,box.X+8,box.Y+8);
                }
                g.DrawString("Esc 退出",small,Brushes.WhiteSmoke,b.Right-82,b.Y+12);
            }
            string help=video?"再按录屏快捷键停止  ·  Esc 取消":mode==Mode.Poly?
                "依次点选顶点  ·  Enter 完成  ·  Backspace 撤回  ·  Shift + Enter 保存":
                autosave?"松手复制并保存  ·  Esc 取消":"松手复制  ·  按住 Shift 松手，同时保存 PNG";
            int width=(int)g.MeasureString(help,small).Width+24;
            var tip=new Rectangle((ClientSize.Width-width)/2,Math.Max(0,ClientSize.Height-49),width,29);
            Pill(g,tip,panel);g.DrawString(help,small,Brushes.WhiteSmoke,tip.X+12,tip.Y+6);
        }
        protected override void Dispose(bool disposing) {
            if(disposing){source.Dispose();label.Dispose();small.Dispose();}
            base.Dispose(disposing);
        }
    }
}
