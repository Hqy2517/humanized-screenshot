using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
internal static class SelectionBench {
    static double Us(long delta){return 1000.0*delta/Stopwatch.Frequency;}
    static double Q(List<double> v,int pct){v.Sort();return v[(v.Count-1)*pct/100];}
    static Rectangle Sel(int i,Size z){
        int w=z.Width,h=z.Height; int dx=(i%64<32?i%32:32-i%32)*4,dy=(i%40<20?i%20:20-i%20)*3;
        return Rectangle.FromLTRB(w/8,h/6,w*3/4+dx,h*3/4+dy);
    }
    static void Old(Graphics g,Bitmap frame,Rectangle r){
        g.DrawImageUnscaled(frame,0,0);
        using(var b=new SolidBrush(Color.FromArgb(120,6,13,25)))g.FillRectangle(b,new Rectangle(Point.Empty,frame.Size));
        g.DrawImage(frame,r,r,GraphicsUnit.Pixel);
        using(var p=new Pen(Color.FromArgb(103,227,241),2))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);
        g.Flush(FlushIntention.Sync);SelectionSurface.GdiFlush();
    }
    static string Bench(Size z){
        using(var frame=new Bitmap(z.Width,z.Height))
        using(var canvas=new Bitmap(z.Width,z.Height)){
            using(var f=Graphics.FromImage(frame))using(var b=new LinearGradientBrush(new Point(0,0),new Point(z.Width,z.Height),Color.Orange,Color.SteelBlue))f.FillRectangle(b,new Rectangle(Point.Empty,z));
            long init=Stopwatch.GetTimestamp();
            using(var s=new SelectionSurface(frame)) {
                SelectionSurface.GdiFlush();double setup=Us(Stopwatch.GetTimestamp()-init);
                using(var g=Graphics.FromImage(canvas)){
                    Rectangle prev=Rectangle.Empty;Rectangle[] damage=new Rectangle[16];
                    var orig=new List<double>();var newer=new List<double>();
                    for(int i=-4;i<96;i++){var r=Sel(i+4,z);
                        long a=Stopwatch.GetTimestamp();Old(g,frame,r);double t=Us(Stopwatch.GetTimestamp()-a);
                        long start=Stopwatch.GetTimestamp();int n=SelectionSurface.Damage(prev,r,damage);
                        var clip=Rectangle.Empty;for(int j=0;j<n;j++)clip=j==0?damage[j]:Rectangle.Union(clip,damage[j]);
                        s.Prepare(r);IntPtr dc=g.GetHdc();try{s.Present(dc,clip);}finally{g.ReleaseHdc(dc);}SelectionSurface.GdiFlush();
                        double u=Us(Stopwatch.GetTimestamp()-start);if(i>=0){orig.Add(t);newer.Add(u);}prev=r;
                    }
                    // This measures repaint work, not input-to-display or DWM presentation.
                    return String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0}x{1} old median/p95 {2:F2}/{3:F2} ms, new {4:F2}/{5:F2} ms, one-off cache {6:F1} ms",z.Width,z.Height,Q(orig,50),Q(orig,95),Q(newer,50),Q(newer,95),setup);
                }
            }
        }
    }
    static void Correctness(){
        Size z=new Size(127,79);Rectangle bounds=new Rectangle(Point.Empty,z);Color orig=Color.FromArgb(201,78,19);
        using(var frame=new Bitmap(z.Width,z.Height))using(var output=new Bitmap(z.Width,z.Height)){
            using(var f=Graphics.FromImage(frame))f.Clear(orig);
            using(var s=new SelectionSurface(frame)){
                Rectangle[] updates={Rectangle.Empty,new Rectangle(5,8,93,55),new Rectangle(5,8,43,31),new Rectangle(0,0,2,3),new Rectangle(100,20,1,15),new Rectangle(0,6,4,65),Rectangle.Empty,new Rectangle(14,19,93,57)};
                int shade=0,edge=Color.FromArgb(103,227,241).ToArgb();
                foreach(var r in updates){s.Prepare(r);using(var g=Graphics.FromImage(output)){var dc=g.GetHdc();try{s.Present(dc,bounds);}finally{g.ReleaseHdc(dc);}}SelectionSurface.GdiFlush();
                    if(shade==0){shade=output.GetPixel(0,0).ToArgb();if(shade==orig.ToArgb())throw new Exception("shade missing");}
                    for(int y=0;y<z.Height;y++)for(int x=0;x<z.Width;x++){
                        int expected=r.Width>1&&r.Height>1&&r.Contains(x,y)?(SelectionSurface.Inner(r).Contains(x,y)?orig.ToArgb():edge):shade;
                        if(output.GetPixel(x,y).ToArgb()!=expected)throw new Exception("dirty pixel mismatch");
                    }
                }
            }
        }
    }
    internal static void Run(){
        Correctness();var rows=new List<string>{"PASS incremental pixels: grow, shrink, reversal, thin and edge selections; synthetic input only; no clipboard or screen access."};
        foreach(var z in new[]{new Size(1920,1080),new Size(2560,1440),new Size(3840,2160)})rows.Add(Bench(z));
        File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SelectionBench.txt"),rows);
    }
}