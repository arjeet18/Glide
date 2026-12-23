using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using System.Threading.Tasks;
using System.Threading;

namespace Glide {
public static class Vision {
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point point);
    public sealed class Line {
        public string Text;
        public double X,Y;
    }
    public sealed class TextCache {
        internal long signature;
        internal Point origin;
        internal Line[] lines;
        internal int repeats;
        public int Reads {get;internal set;}
    }
    // Skip OCR for up to three identical frames. Actions always recheck without this cache.
    static long Signature(Bitmap bitmap){
        var rect=new Rectangle(0,0,bitmap.Width,bitmap.Height);
        var data=bitmap.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var row=new int[bitmap.Width];
        long value=((long)bitmap.Width<<32)+bitmap.Height;
        try{
            for(int y=0;y<bitmap.Height;y++){
                Marshal.Copy(data.Scan0+y*data.Stride,row,0,row.Length);
                for(int i=0;i<row.Length;i++)value=unchecked(value*31+(row[i]&0xffffff));
            }
        }finally{bitmap.UnlockBits(data);}
        return value;
    }
    public static async Task<Line[]> Inspect(WindowRef target,CancellationToken token=default(CancellationToken),TextCache cache=null) {
        token.ThrowIfCancellationRequested();
        ScreenActions.Check(target);
        Point origin=new Point();
        if(!ClientToScreen(target.Handle,ref origin))throw new Exception("Window moved");
        using(var image=Capture(target)){
            token.ThrowIfCancellationRequested();
            long signature=cache==null?0:Signature(image);
            if(cache!=null && cache.lines!=null && cache.signature==signature && cache.origin==origin && cache.repeats<3){
                cache.repeats++;
                return cache.lines;
            }
            var lines=await Locate(image);
            token.ThrowIfCancellationRequested();
            Point after=new Point();
            if(!ClientToScreen(target.Handle,ref after) || origin!=after)throw new Exception("Window moved");
            foreach(var line in lines){line.X+=origin.X;line.Y+=origin.Y;}
            if(cache!=null){
                cache.signature=signature;cache.origin=origin;cache.lines=lines;cache.repeats=0;cache.Reads++;
            }
            return lines;
        }
    }
    public static Bitmap Capture(WindowRef target) {
        Desktop.Check(target,false);
        Rect r;
        if(!GetClientRect(target.Handle,out r) || r.Right<5 || r.Bottom<5 ||
            r.Right>OcrEngine.MaxImageDimension || r.Bottom>OcrEngine.MaxImageDimension)
            throw new Exception("Restore or resize the target window first.");
        var b=new Bitmap(r.Right,r.Bottom,PixelFormat.Format32bppArgb);
        try {
            using(var g=Graphics.FromImage(b)) {
                var dc=g.GetHdc();
                try {
                    if(!PrintWindow(target.Handle,dc,3)) throw new Exception("Window capture unsupported.");
                } finally {g.ReleaseHdc(dc);}
            }
            return b;
        } catch { b.Dispose(); throw; }
    }
    public static async Task<string[]> Read(Bitmap bitmap) {
        return (await Locate(bitmap)).Select(l=>l.Text).ToArray();
    }
    static async Task<Line[]> Locate(Bitmap bitmap) {
        if(bitmap.Width<1000 && bitmap.Height<1000 && Math.Max(bitmap.Width,bitmap.Height)*2<=OcrEngine.MaxImageDimension) {
            using(var zoom=new Bitmap(bitmap.Width*2,bitmap.Height*2,PixelFormat.Format32bppArgb)) {
                using(var g=Graphics.FromImage(zoom)) {
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(bitmap,0,0,zoom.Width,zoom.Height);
                }
                return await Recognize(zoom,2);
            }
        }
        return await Recognize(bitmap,1);
    }
    static async Task<Line[]> Recognize(Bitmap bitmap,int scale) {
        var engine=OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null) throw new Exception("Install a Windows OCR language pack.");
        var rect=new Rectangle(0,0,bitmap.Width,bitmap.Height);
        var data=bitmap.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        byte[] pixels=new byte[rect.Width*rect.Height*4];
        try {
            for(int y=0;y<rect.Height;y++)
                Marshal.Copy(data.Scan0+y*data.Stride,pixels,y*rect.Width*4,rect.Width*4);
        } finally { bitmap.UnlockBits(data); }
        using(var writer=new Windows.Storage.Streams.DataWriter()) {
        writer.WriteBytes(pixels);
        using(var image=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,
            rect.Width,rect.Height,BitmapAlphaMode.Ignore)) {
            var op=engine.RecognizeAsync(image);
            while(op.Status==Windows.Foundation.AsyncStatus.Started) await Task.Delay(10);
            var result=op.GetResults();
            return result.Lines.Where(l=>l.Text.Length>0 && l.Words.Count>0).Select(l=>{
                var first=l.Words.First().BoundingRect;
                var last=l.Words.Last().BoundingRect;
                return new Line{Text=l.Text,X=(first.X+last.X+last.Width)/(2*scale),Y=(first.Y+first.Height/2)/scale};
            }).ToArray();
        }
        }
    }
}
}

