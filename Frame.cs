using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

namespace Frame {
    internal static class Start {
        [STAThread] static void Main(string[] args) {
            if (args.Length == 2 && args[0] == "--encoder-smoke") {
                try { if (File.Exists(args[1])) throw new IOException("诊断文件已存在。"); Recorder.SelfTest(args[1]); Environment.ExitCode=0; }
                catch(Exception e) { Console.Error.WriteLine(e); Environment.ExitCode=1; }
                return;
            }
            using(var mutex=new Mutex(false,@"Local\FrameCapture.0.1")) {
                bool held;
                try { held=mutex.WaitOne(0); } catch(AbandonedMutexException) { held=true; }
                if(!held) { MessageBox.Show("框取正在运行。请到任务栏右下角（也可能在 ^ 菜单里）找图标。","框取"); return; }
                try {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using(var app=new CaptureApp()) Application.Run(app);
                } finally { mutex.ReleaseMutex(); }
            }
        }
    }

    internal sealed class Settings {
        public bool AutoSave;
        public Keys Shot=Keys.S, Video=Keys.R;
        static string PathName { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrameCapture","config.txt"); } }
        public static Settings Load() {
            var a=new Settings();
            try {
                string[] lines=File.ReadAllLines(PathName);
                a.AutoSave=lines[0]=="1";
                a.Shot=Letter(lines[1],Keys.S); a.Video=Letter(lines[2],Keys.R);
                if(a.Shot==a.Video){a.Shot=Keys.S;a.Video=Keys.R;}
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(IndexOutOfRangeException) {}
            return a;
        }
        static Keys Letter(string v, Keys fallback) { Keys k; return Enum.TryParse<Keys>(v,out k)&&k>=Keys.A&&k<=Keys.Z?k:fallback; }
        public void Save() {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));
            File.WriteAllLines(PathName,new[]{AutoSave?"1":"0",Shot.ToString(),Video.ToString()});
        }
    }

    internal sealed class Listener : NativeWindow, IDisposable {
        [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll", SetLastError=true)] static extern bool UnregisterHotKey(IntPtr h,int id);
        public event Action<int> Press;
        public Listener(){CreateHandle(new CreateParams());}
        public bool Bind(int id,Keys k){return RegisterHotKey(Handle,id,0x4003,(uint)k);}
        public void Clear(int id){UnregisterHotKey(Handle,id);}
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x312&&Press!=null) Press(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
        public void Dispose(){ Clear(1); Clear(2); DestroyHandle(); }
    }

    internal sealed class CaptureApp : ApplicationContext {
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Listener listener=new Listener();
        readonly Control ui=new Control();
        readonly ToolStripMenuItem videoItem, shotItem;
        readonly Icon normalIcon, recordIcon;
        Settings settings=Settings.Load();
        Recorder recorder;
        bool busy, closing;
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FrameCapture","Captures");
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        public CaptureApp() {
            var unused=ui.Handle;
            normalIcon=MakeIcon(false); recordIcon=MakeIcon(true);
            var menu=new ContextMenuStrip();
            shotItem=new ToolStripMenuItem("",null,delegate{ui.BeginInvoke(new Action(delegate{Select(false);}));});
            videoItem=new ToolStripMenuItem("",null,delegate{ui.BeginInvoke(new Action(delegate{Select(true);}));});
            menu.Items.Add(shotItem); menu.Items.Add(videoItem); menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("打开保存位置",null,delegate{ Guard(delegate{Directory.CreateDirectory(folder);System.Diagnostics.Process.Start("explorer.exe","\""+folder+"\"");});});
            menu.Items.Add("设置",null,delegate{ if(!busy) EditSettings(); });
            menu.Items.Add("退出",null,delegate{ if(recorder!=null){closing=true;recorder.Stop();Refresh();} else ExitThread(); });
            tray.Icon=normalIcon; tray.ContextMenuStrip=menu;
            tray.DoubleClick+=delegate{Select(false);};
            listener.Press+=delegate(int id){Select(id==2);};
            bool shot=listener.Bind(1,settings.Shot), vid=listener.Bind(2,settings.Video);
            Refresh();
            tray.Visible=true;
            if(!shot||!vid) Popup("快捷键被其他软件占用","可以右键托盘图标进入设置，换一个组合。");
            else Popup("框取已就绪","截图 Ctrl + Alt + "+settings.Shot+"　录屏 Ctrl + Alt + "+settings.Video);
        }
        static Icon MakeIcon(bool rec) {
            using(var b=new Bitmap(32,32))
            using(var g=Graphics.FromImage(b))
            using(var pen=new Pen(Color.White,2))
            using(var bg=new SolidBrush(Color.FromArgb(15,28,40))) {
                g.SmoothingMode=SmoothingMode.AntiAlias;g.FillEllipse(bg,0,0,31,31);
                if(rec)g.FillEllipse(Brushes.Tomato,9,9,14,14);
                else {
                    g.DrawLines(pen,new[]{new Point(8,13),new Point(8,8),new Point(13,8)});
                    g.DrawLines(pen,new[]{new Point(19,8),new Point(24,8),new Point(24,13)});
                    g.DrawLines(pen,new[]{new Point(8,19),new Point(8,24),new Point(13,24)});
                    g.DrawLines(pen,new[]{new Point(19,24),new Point(24,24),new Point(24,19)});
                    g.FillEllipse(Brushes.Turquoise,14,14,4,4);
                }
                var h=b.GetHicon(); try {using(var i=Icon.FromHandle(h)) return (Icon)i.Clone();} finally{DestroyIcon(h);}
            }
        }
        void Refresh() {
            bool active=recorder!=null;
            tray.Icon=active?recordIcon:normalIcon;
            tray.Text=active?"框取 · 录屏中":"框取 · 截图 / 录屏";
            shotItem.Text="截图　Ctrl + Alt + "+settings.Shot;
            shotItem.Enabled=!active;
            videoItem.Text=(active?"停止录屏":"区域录屏")+"　Ctrl + Alt + "+settings.Video;
            videoItem.Enabled=!closing;
        }
        void Popup(string title,string msg){tray.ShowBalloonTip(3000,title,msg,ToolTipIcon.None);}
        void Guard(Action action){try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"框取",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
        string Output(string ext) {Directory.CreateDirectory(folder);return Path.Combine(folder,DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")+"."+ext);}
        void Select(bool video) {
            if(busy||closing)return;
            if(recorder!=null){if(video)recorder.Stop();return;}
            busy=true;
            try {
                Guard(delegate {
                    Rectangle screen=Screen.FromPoint(Cursor.Position).Bounds;
                    using(var overlay=new Overlay(screen,video,settings.AutoSave)) {
                        if(overlay.ShowDialog()!=DialogResult.OK)return;
                        if(video) {
                            string outPath=Output("mp4");
                            recorder=new Recorder(CaptureMath.ToScreen(overlay.Selection,screen.Location),outPath,
                                delegate(Exception error) {
                                    if(!ui.IsDisposed)ui.BeginInvoke(new Action(delegate {
                                        recorder=null; Refresh();
                                        if(error!=null)MessageBox.Show("录制未保存：\n"+error.Message,"框取",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                                        else Popup("录屏已保存",Path.GetFileName(outPath));
                                        if(closing)ExitThread();
                                    }));
                                });
                            Refresh();
                            recorder.Start();
                        } else {
                            using(Bitmap bmp=overlay.MakeShot()) {
                                var data=new DataObject();
                                data.SetImage(bmp);
                                using(var png=new MemoryStream()){
                                    bmp.Save(png,ImageFormat.Png);png.Position=0;data.SetData("PNG",false,png);
                                    Clipboard.SetDataObject(data,true,6,80);
                                }
                                if(settings.AutoSave||overlay.SaveOnce) {
                                    string p=Output("png");bmp.Save(p,ImageFormat.Png);Popup("已复制并保存 PNG",Path.GetFileName(p));
                                } else Popup("已复制到剪贴板","可直接按 Ctrl + V 粘贴。");
                            }
                        }
                    }
                });
            } finally {busy=false;}
        }

        void EditSettings() {
            busy=true;
            try {Guard(delegate {
                using(var f=new Form()) {
                    f.Text="框取 · 设置"; f.FormBorderStyle=FormBorderStyle.FixedDialog; f.MaximizeBox=false; f.MinimizeBox=false;
                    f.StartPosition=FormStartPosition.CenterScreen; f.AutoScaleMode=AutoScaleMode.Font; f.ClientSize=new Size(368,221);
                    f.Font=new Font("Microsoft YaHei UI",10); f.BackColor=Color.FromArgb(244,247,249);
                    var heading=new Label{Text="快捷键",Font=new Font(f.Font,FontStyle.Bold),AutoSize=true,Location=new Point(23,16)};
                    var s=Combo(settings.Shot,54); var v=Combo(settings.Video,90);
                    var a=new CheckBox{Text="复制截图时，同时保存 PNG",AutoSize=true,Checked=settings.AutoSave,Location=new Point(24,132)};
                    var ok=new Button{Text="保存",DialogResult=DialogResult.OK,Location=new Point(189,175),Size=new Size(72,30)};
                    var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Location=new Point(268,175),Size=new Size(72,30)};
                    f.Controls.AddRange(new Control[]{heading,new Label{Text="截图     Ctrl + Alt +",AutoSize=true,Location=new Point(24,58)},
                        new Label{Text="录屏     Ctrl + Alt +",AutoSize=true,Location=new Point(24,94)},s,v,a,ok,cancel});
                    f.AcceptButton=ok; f.CancelButton=cancel;
                    if(f.ShowDialog()!=DialogResult.OK)return;
                    var next=new Settings{Shot=(Keys)((int)Keys.A+s.SelectedIndex),Video=(Keys)((int)Keys.A+v.SelectedIndex),AutoSave=a.Checked};
                    if(next.Shot==next.Video){MessageBox.Show("截图和录屏不能使用同一组快捷键。");return;}
                    listener.Clear(1);listener.Clear(2);
                    if(!listener.Bind(1,next.Shot)||!listener.Bind(2,next.Video)){
                        listener.Clear(1);listener.Clear(2);
                        listener.Bind(1,settings.Shot);listener.Bind(2,settings.Video);
                        MessageBox.Show("这组键可能被占用了，原来的设置没有变。");return;
                    }
                    var previous=settings;
                    try { next.Save(); settings=next; Refresh(); }
                    catch {
                        listener.Clear(1);listener.Clear(2);
                        listener.Bind(1,previous.Shot);listener.Bind(2,previous.Video);throw;
                    }
                }
            });}finally{busy=false;}
        }
        static ComboBox Combo(Keys k,int y) {
            var c=new ComboBox{Left=157,Top=y,Width=64,DropDownStyle=ComboBoxStyle.DropDownList};
            for(char letter='A';letter<='Z';letter++)c.Items.Add(letter.ToString());
            c.SelectedIndex=(int)k-(int)Keys.A;return c;
        }
        protected override void Dispose(bool disposing) {
            if(disposing){tray.Visible=false;tray.Dispose();listener.Dispose();ui.Dispose();normalIcon.Dispose();recordIcon.Dispose();}
            base.Dispose(disposing);
        }
    }
}
