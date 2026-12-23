using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

// Three retained, opaque GDI surfaces. The desktop is captured by Tray exactly once.
internal sealed class SelectionSurface : IDisposable {
    internal sealed class Surface : IDisposable {
        internal IntPtr dc, bitmap, previous;
        internal Surface(IntPtr match,IntPtr bitmap) {
            this.bitmap=bitmap;
            try {
                if(bitmap==IntPtr.Zero)throw new Win32Exception();
                dc=CreateCompatibleDC(match);if(dc==IntPtr.Zero)throw new Win32Exception();
                previous=SelectObject(dc,bitmap);if(previous==IntPtr.Zero||previous==new IntPtr(-1))throw new Win32Exception();
            } catch {Dispose();throw;}
        }
        public void Dispose() {
            if(dc!=IntPtr.Zero&&previous!=IntPtr.Zero&&previous!=new IntPtr(-1))SelectObject(dc,previous);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            dc=bitmap=previous=IntPtr.Zero;
        }
    }
    [StructLayout(LayoutKind.Sequential)]struct RECT { public int l,t,r,b;public RECT(Rectangle x){l=x.Left;t=x.Top;r=x.Right;b=x.Bottom;} }
    [DllImport("gdi32")]static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32")]static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
    [DllImport("gdi32")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32")]static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32")]static extern IntPtr CreateCompatibleBitmap(IntPtr h,int w,int hgt);
    [DllImport("gdi32")]static extern IntPtr CreateSolidBrush(uint color);
    [DllImport("user32")]static extern int FillRect(IntPtr dc,ref RECT r,IntPtr brush);
    [DllImport("gdi32")]static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint rop);
    [DllImport("gdi32")]internal static extern bool GdiFlush();
    Surface original,dim,composite;
    IntPtr edge;
    Rectangle displayed;
    readonly Rectangle[] patches=new Rectangle[16];
    readonly Rectangle bounds;
    internal SelectionSurface(Bitmap source) {
        bounds=new Rectangle(Point.Empty,source.Size);
        try {
            original=new Surface(IntPtr.Zero,source.GetHbitmap());
            dim=new Surface(original.dc,CreateCompatibleBitmap(original.dc,bounds.Width,bounds.Height));
            composite=new Surface(original.dc,CreateCompatibleBitmap(original.dc,bounds.Width,bounds.Height));
            edge=CreateSolidBrush(103u|(227u<<8)|(241u<<16));if(edge==IntPtr.Zero)throw new Win32Exception();
            Copy(dim.dc,original.dc,bounds);
            using(var g=Graphics.FromHdc(dim.dc))using(var veil=new SolidBrush(Color.FromArgb(120,6,13,25)))g.FillRectangle(veil,bounds);
            Copy(composite.dc,dim.dc,bounds);
        } catch {Dispose();throw;}
    }
    static void Copy(IntPtr to,IntPtr from,Rectangle r) {
        if(r.Width>0&&r.Height>0&&!BitBlt(to,r.X,r.Y,r.Width,r.Height,from,r.X,r.Y,0x00CC0020))throw new Win32Exception();
    }
    static bool Good(Rectangle r){return r.Width>1&&r.Height>1;}
    static void Put(Rectangle[] dst,ref int n,Rectangle r){if(r.Width>0&&r.Height>0)dst[n++]=r;}
    internal static Rectangle Inner(Rectangle r){return r.Width>4&&r.Height>4?Rectangle.Inflate(r,-2,-2):Rectangle.Empty;}
    static void Minus(Rectangle a,Rectangle b,Rectangle[] ds,ref int n){
        if(a.Width<=0||a.Height<=0)return;
        Rectangle t=Rectangle.Intersect(a,b);
        if(t.Width<=0||t.Height<=0){Put(ds,ref n,a);return;}
        Put(ds,ref n,Rectangle.FromLTRB(a.Left,a.Top,a.Right,t.Top));
        Put(ds,ref n,Rectangle.FromLTRB(a.Left,t.Bottom,a.Right,a.Bottom));
        Put(ds,ref n,Rectangle.FromLTRB(a.Left,t.Top,t.Left,t.Bottom));
        Put(ds,ref n,Rectangle.FromLTRB(t.Right,t.Top,a.Right,t.Bottom));
    }
    internal static int Damage(Rectangle a,Rectangle b,Rectangle[] ds){
        if(a==b)return 0;
        if(!Good(a))a=Rectangle.Empty;if(!Good(b))b=Rectangle.Empty;
        // Only inner/outer membership changes can alter a pixel: skip stationary edges;
        // don't merge the L-shaped increments into a huge repaint rectangle.
        int n=0;Rectangle ai=Inner(a),bi=Inner(b);
        Minus(ai,bi,ds,ref n);Minus(bi,ai,ds,ref n);
        Minus(a,b,ds,ref n);Minus(b,a,ds,ref n);return n;
    }
    void Redraw(Rectangle patch,Rectangle sel){
        Copy(composite.dc,dim.dc,patch);
        Rectangle covered=Rectangle.Intersect(patch,sel);if(covered.Width<=0||covered.Height<=0)return;
        var rc=new RECT(covered);FillRect(composite.dc,ref rc,edge);
        Copy(composite.dc,original.dc,Rectangle.Intersect(covered,Inner(sel)));
    }
    internal void Prepare(Rectangle next){
        if(!Good(next))next=Rectangle.Empty;
        int n=Damage(displayed,next,patches);
        for(int i=0;i<n;i++)Redraw(patches[i],next);
        displayed=next;
    }
    internal void Present(IntPtr dc,Rectangle clip){Copy(dc,composite.dc,Rectangle.Intersect(bounds,clip));}
    public void Dispose() {
        if(edge!=IntPtr.Zero){DeleteObject(edge);edge=IntPtr.Zero;}
        if(composite!=null)composite.Dispose();if(dim!=null)dim.Dispose();if(original!=null)original.Dispose();
    }
}