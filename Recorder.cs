using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Frame {
    internal sealed class Recorder {
        readonly Rectangle area;
        readonly string destination;
        readonly Action<Exception> done;
        volatile bool stopping;
        const int Fps=24;
        public Recorder(Rectangle area,string path,Action<Exception> done){this.area=area;destination=path;this.done=done;}
        public void Start(){var t=new Thread(Run){IsBackground=true,Name="Frame recorder"};t.SetApartmentState(ApartmentState.MTA);t.Start();}
        public void Stop(){stopping=true;}
        void Run() {
            Exception error=null;
            string staging=Path.Combine(Path.GetDirectoryName(destination),Path.GetFileNameWithoutExtension(destination)+".partial.mp4");
            try {
                Thread.Sleep(140);
                Size size=CaptureMath.VideoSize(area.Size);
                using(var raw=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb))
                using(var scaled=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb))
                using(var writer=new Mp4Writer(staging,size,Fps)){
                    var timer=Stopwatch.StartNew();
                    long interval=10000000L/Fps;
                    long index=0, previous=-1;
                    do {
                        long timestamp=index==0?0:Math.Max(previous+interval,timer.Elapsed.Ticks);
                        using(var g=Graphics.FromImage(raw)){
                            g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                            DrawCursor(g,area);
                        }
                        if(size==area.Size)writer.Frame(raw,timestamp,interval);
                        else{
                            using(var g=Graphics.FromImage(scaled)){
                                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                                g.DrawImage(raw,new Rectangle(Point.Empty,size),new Rectangle(Point.Empty,area.Size),GraphicsUnit.Pixel);
                            }
                            writer.Frame(scaled,timestamp,interval);
                        }
                        index++;previous=timestamp;
                        long rest=(timestamp+interval-timer.Elapsed.Ticks)/10000;
                        if(!stopping&&rest>0)Thread.Sleep((int)Math.Min(rest,42));
                    } while(!stopping);
                    writer.Finish();
                }
                File.Move(staging,destination);
            } catch(Exception e) {
                error=e;
                try{if(File.Exists(staging))File.Delete(staging);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            done(error);
        }
        public static void SelfTest(string file){
            using(var image=new Bitmap(320,180,PixelFormat.Format32bppRgb))
            using(var writer=new Mp4Writer(file,image.Size,24)){
                for(int i=0;i<24;i++){
                    using(var g=Graphics.FromImage(image)){
                        g.Clear(Color.FromArgb(21,36,53));g.FillRectangle(Brushes.Turquoise,i*10,8,45,30);
                        g.FillEllipse(Brushes.Coral,250,115,38,38);
                    }
                    writer.Frame(image,10000000L*i/24,10000000L/24);
                }
                writer.Finish();
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo{public int size, flags;public IntPtr icon;public int x,y;}
        [StructLayout(LayoutKind.Sequential)] struct IconInfo{public int icon,x,y;public IntPtr mask,color;}
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon,out IconInfo info);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int w,int h,int step,IntPtr brush,int flags);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        static void DrawCursor(Graphics g,Rectangle bounds){
            CursorInfo c=new CursorInfo{size=Marshal.SizeOf(typeof(CursorInfo))};
            if(!GetCursorInfo(ref c)||(c.flags&1)==0||!Rectangle.Inflate(bounds,80,80).Contains(c.x,c.y))return;
            IconInfo info; if(!GetIconInfo(c.icon,out info))return;
            try{
                IntPtr dc=g.GetHdc();
                try{DrawIconEx(dc,c.x-bounds.X-info.x,c.y-bounds.Y-info.y,c.icon,0,0,0,IntPtr.Zero,3);}
                finally{g.ReleaseHdc(dc);}
            }finally{
                if(info.mask!=IntPtr.Zero)DeleteObject(info.mask);
                if(info.color!=IntPtr.Zero)DeleteObject(info.color);
            }
        }
    }

    // Native Windows encoder. The declared COM methods follow the Windows SDK
    // IMFAttributes, IMFSinkWriter, IMFSample and IMFMediaBuffer vtable order.
    internal sealed class Mp4Writer : IDisposable {
        readonly Size size;
        IntPtr sink;
        int stream;
        bool started;
        static readonly Guid Major=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),
          Sub=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
          Video=new Guid("73646976-0000-0010-8000-00aa00389b71"),
          RGB32=new Guid("00000016-0000-0010-8000-00aa00389b71"),
          H264=new Guid("34363248-0000-0010-8000-00aa00389b71"),
          Bitrate=new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"),
          Interlace=new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
          FrameSize=new Guid("1652c33d-d6b2-4012-b834-72030849a37d"),
          Rate=new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
          Aspect=new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),
          Stride=new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFStartup(int version,int flags);
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFShutdown();
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateMemoryBuffer(int size,out IntPtr buffer);
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfreadwrite.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
        static extern int MFCreateSinkWriterFromURL(string path,IntPtr byteStream,IntPtr attrs,out IntPtr writer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Plain(IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetI(IntPtr a,int val);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetLong(IntPtr a,long val);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetPtr(IntPtr a,IntPtr b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GuidGuid(IntPtr a,ref Guid k,ref Guid v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GuidU32(IntPtr a,ref Guid k,uint v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GuidU64(IntPtr a,ref Guid k,ulong v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Add(IntPtr a,IntPtr type,out int idx);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetType(IntPtr a,int idx,IntPtr type,IntPtr attrs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Write(IntPtr a,int idx,IntPtr sample);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Lock(IntPtr a,out IntPtr bytes,IntPtr max,IntPtr used);

        static T Slot<T>(IntPtr p,int slot) where T:class{
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),slot*IntPtr.Size),typeof(T));
        }
        static void Check(int hr,string step) {if(hr<0)throw new IOException(step+"（0x"+hr.ToString("X8")+"）",Marshal.GetExceptionForHR(hr));}
        static void Release(ref IntPtr ptr){if(ptr!=IntPtr.Zero){Marshal.Release(ptr);ptr=IntPtr.Zero;}}
        static void Set(IntPtr p,Guid k,Guid v){Check(Slot<GuidGuid>(p,24)(p,ref k,ref v),"视频格式设置失败");}
        static void Set(IntPtr p,Guid k,uint v){Check(Slot<GuidU32>(p,21)(p,ref k,v),"视频参数设置失败");}
        static void Pair(IntPtr p,Guid k,uint high,uint low){
            Check(Slot<GuidU64>(p,22)(p,ref k,((ulong)high<<32)|low),"视频参数设置失败");
        }
        void Type(IntPtr p,Guid format,int fps){
            Set(p,Major,Video);Set(p,Sub,format);Set(p,Interlace,2u);
            Pair(p,FrameSize,(uint)size.Width,(uint)size.Height);
            Pair(p,Rate,(uint)fps,1);Pair(p,Aspect,1,1);
            if(format==H264) Set(p,Bitrate,(uint)Math.Max(400000,Math.Min(8500000,size.Width*size.Height*4)));
            else Set(p,Stride,(uint)(size.Width*4));
        }
        public Mp4Writer(string path,Size s,int fps){
            size=s;IntPtr output=IntPtr.Zero,input=IntPtr.Zero;
            try{
                Check(MFStartup(0x00020070,0),"Windows Media Foundation 无法启动");
                started=true;
                Check(MFCreateSinkWriterFromURL(path,IntPtr.Zero,IntPtr.Zero,out sink),"无法创建 MP4");
                Check(MFCreateMediaType(out output),"无法创建输出格式");Type(output,H264,fps);
                Check(Slot<Add>(sink,3)(sink,output,out stream),"系统 H.264 编码器不可用");
                Check(MFCreateMediaType(out input),"无法创建输入格式");Type(input,RGB32,fps);
                Check(Slot<SetType>(sink,4)(sink,stream,input,IntPtr.Zero),"系统编码器不支持此视频格式");
                Check(Slot<Plain>(sink,5)(sink),"无法开始录屏");
            }catch(DllNotFoundException){Dispose();throw new IOException("没有找到 Windows Media Foundation。若使用 Windows N，需要启用 Media Feature Pack。");}
            catch{Dispose();throw;}
            finally{Release(ref output);Release(ref input);}
        }
        public unsafe void Frame(Bitmap image,long time,long duration){
            int row=size.Width*4, count=row*size.Height;IntPtr buffer=IntPtr.Zero,sample=IntPtr.Zero;
            try{
                Check(MFCreateMemoryBuffer(count,out buffer),"无法准备视频帧");
                IntPtr dst;Check(Slot<Lock>(buffer,3)(buffer,out dst,IntPtr.Zero,IntPtr.Zero),"无法写入视频帧");
                try {
                    BitmapData b=image.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                    try{
                        for(int y=0;y<size.Height;y++){
                            byte* start=(byte*)b.Scan0+y*b.Stride;
                            byte* target=(byte*)dst+(size.Height-1-y)*row;
                            Buffer.MemoryCopy(start,target,row,row);
                        }
                    }finally{image.UnlockBits(b);}
                }finally{Slot<Plain>(buffer,4)(buffer);}
                Check(Slot<SetI>(buffer,6)(buffer,count),"无法写入视频帧长度");
                Check(MFCreateSample(out sample),"无法创建视频帧");
                Check(Slot<SetPtr>(sample,42)(sample,buffer),"无法添加视频帧");
                Check(Slot<SetLong>(sample,36)(sample,time),"无法写入时间戳");
                Check(Slot<SetLong>(sample,38)(sample,duration),"无法写入帧长");
                Check(Slot<Write>(sink,6)(sink,stream,sample),"录屏编码失败");
            }finally{Release(ref sample);Release(ref buffer);}
        }
        public void Finish(){Check(Slot<Plain>(sink,11)(sink),"保存 MP4 失败");}
        public void Dispose(){Release(ref sink);if(started){MFShutdown();started=false;}}
    }
}
