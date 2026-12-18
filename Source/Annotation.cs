using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

internal enum MarkKind { Pen, Box, Arrow }
internal sealed class Mark {
    internal readonly MarkKind Kind;
    internal readonly Color Ink;
    internal readonly float Width;
    internal readonly List<PointF> Points;
    internal Mark(MarkKind kind,Color ink,float width,PointF p){
        Kind=kind;Ink=ink;Width=width;Points=new List<PointF>{p};
    }
    internal void Add(PointF p){
        if(Kind==MarkKind.Pen) {
            PointF last=Points[Points.Count-1];
            if(Math.Abs(last.X-p.X)+Math.Abs(last.Y-p.Y)>.3f)Points.Add(p);
        } else if(Points.Count==1)Points.Add(p);
        else Points[1]=p;
    }
    internal void Paint(Graphics g) {
        PointF a=Points[0], b=Points[Points.Count-1];
        using(var p=new Pen(Ink,Width){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            if(Kind==MarkKind.Pen) {
                if(Points.Count>1)g.DrawLines(p,Points.ToArray());
                else using(var brush=new SolidBrush(Ink))g.FillEllipse(brush,a.X-Width/2,a.Y-Width/2,Width,Width);
            } else if(Kind==MarkKind.Box) {
                float w=Math.Abs(b.X-a.X),h=Math.Abs(b.Y-a.Y);
                if(w<1||h<1){g.DrawLine(p,a,b);return;}
                g.DrawRectangle(p,Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),w,h);
            } else {
                float dx=b.X-a.X,dy=b.Y-a.Y;
                float len=(float)Math.Sqrt(dx*dx+dy*dy);
                if(len<2)return;
                float length=Math.Min(len*.72f,Math.Max(Width*3.2f,10f)), wide=length*.44f;
                float ux=dx/len,uy=dy/len;
                var neck=new PointF(b.X-ux*length*.65f,b.Y-uy*length*.65f);
                g.DrawLine(p,a,neck);
                using(var brush=new SolidBrush(Ink)){
                    g.FillPolygon(brush,new[]{b,
                       new PointF(b.X-ux*length-uy*wide,b.Y-uy*length+ux*wide),
                       new PointF(b.X-ux*length+uy*wide,b.Y-uy*length-ux*wide)});
                }
            }
        }
    }
}

internal static class AnnotationPaint {
    internal static Bitmap Render(Bitmap original,IList<Mark> marks) {
        var result=original.Clone(new Rectangle(Point.Empty,original.Size),PixelFormat.Format24bppRgb);
        try { using(var g=Graphics.FromImage(result))Paint(g,marks);return result; }
        catch {result.Dispose();throw;}
    }
    internal static void Paint(Graphics g,IList<Mark> marks) {
        var state=g.Save();
        try {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(var m in marks)m.Paint(g);
        } finally {g.Restore(state);}
    }
}

internal enum InlineTool { Pen, Box, Arrow, Color, Weight, Undo, Redo, Apply, Cancel }
internal static class InlineBar {
    internal const int Width=260,Height=30,Gap=4;
    internal static Rectangle Arrange(Rectangle image,Rectangle view) {
        int width=Math.Min(Width,view.Width);
        int centered=image.Left+(int)Math.Floor((image.Width-width)/2.0);
        int x=Math.Max(view.Left,Math.Min(view.Right-width,centered));
        int y=image.Bottom+Gap;
        if(y+Height>view.Bottom) {
            y=image.Top-Height-Gap>=view.Top?image.Top-Height-Gap:image.Bottom-Height;
        }
        y=Math.Max(view.Top,Math.Min(view.Bottom-Height,y));
        return new Rectangle(x,y,width,Height);
    }
    internal static Rectangle Cell(Rectangle bar,InlineTool tool) {
        int i=(int)tool,w=bar.Width-6;
        int x=bar.Left+3+i*w/9;
        return Rectangle.FromLTRB(x,bar.Top+2,bar.Left+3+(i+1)*w/9,bar.Bottom-2);
    }
    internal static Rectangle Dot(Rectangle cell) {
        int width=Math.Max(1,Math.Min(cell.Width-3,cell.Height-2));
        return new Rectangle(cell.Left+(cell.Width-width)/2,cell.Top+(cell.Height-width)/2,width,width);
    }
    internal static void AddCutouts(Region region,Rectangle bar) {
        for(int i=0;i<9;i++) {
            using(var shape=new GraphicsPath()) {
                shape.AddEllipse(Dot(Cell(bar,(InlineTool)i)));region.Union(shape);
            }
        }
    }
    internal static InlineTool? Hit(Rectangle bar,Point p){
        if(!bar.Contains(p))return null;
        for(int i=0;i<9;i++){
            var dot=Dot(Cell(bar,(InlineTool)i));
            double dx=(p.X+.5-dot.Left-dot.Width/2.0)/(dot.Width/2.0);
            double dy=(p.Y+.5-dot.Top-dot.Height/2.0)/(dot.Height/2.0);
            if(dx*dx+dy*dy<1)return (InlineTool)i;
        }
        return null;
    }
    internal static string Tooltip(InlineTool t) {
        return new[]{"画笔","方框","箭头","颜色（点击切换）","笔宽（点击切换）","撤销 Ctrl+Z","重做 Ctrl+Y","完成并复制 Enter","取消 Esc"}[(int)t];
    }
    internal static void Paint(Graphics g,Rectangle rect,InlineSession state,InlineTool? hover) {
        // No shared background, outline, or rectangular interactive region.
        var saved=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        try {
            for(int i=0;i<9;i++){
                var tool=(InlineTool)i;var cell=Cell(rect,tool);
                bool selected=state.Active&&i<3&&(int)state.Kind==i;
                bool enabled=i<5||(i==5&&(state.Marks.Count>0))||(i==6&&state.RedoCount>0)||(i>=7&&state.Active);
                Color c=enabled?Color.FromArgb(45,65,91):Color.FromArgb(163,176,194);
                Color bubble=selected?Color.FromArgb(205,226,250):
                    enabled&&hover.HasValue&&hover.Value==tool?Color.FromArgb(228,238,251):
                    Color.FromArgb(248,250,253);
                using(var fill=new SolidBrush(bubble))g.FillEllipse(fill,Dot(cell));
                var coordinates=g.Save();
                g.TranslateTransform(cell.Left+cell.Width/2f,cell.Top+cell.Height/2f);
                float scale=Math.Min(1.21f,Dot(cell).Width/19f);
                g.ScaleTransform(scale,scale);
                const int x=0,y=0;
                using(var p=new Pen(c,1.45f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                    switch(tool) {
                        case InlineTool.Pen:
                            g.DrawPolygon(p,new[]{new Point(x-6,y+6),new Point(x-5,y+2),new Point(x+2,y-5),new Point(x+5,y-2),new Point(x-2,y+5)});
                            g.DrawLine(p,x+1,y-4,x+4,y-1);break;
                        case InlineTool.Box:g.DrawRectangle(p,x-6,y-4,12,9);break;
                        case InlineTool.Arrow:
                            g.DrawLines(p,new[]{new Point(x-5,y+5),new Point(x+5,y-5),new Point(x,y-5)});
                            g.DrawLine(p,x+5,y-5,x+5,y);break;
                        case InlineTool.Color:
                            using(var ink=new SolidBrush(state.Ink))g.FillEllipse(ink,x-5,y-5,10,10);
                            g.DrawEllipse(p,x-5,y-5,10,10);break;
                        case InlineTool.Weight:
                            using(var ink=new SolidBrush(c)){int size=4+2*state.Weight;g.FillEllipse(ink,x-size/2f,y-size/2f,size,size);}break;
                        case InlineTool.Undo:case InlineTool.Redo:
                            int d=tool==InlineTool.Undo?-1:1;
                            g.DrawBezier(p,x+5*d,y-3,x-7*d,y-6,x-8*d,y+7,x+3*d,y+5);
                            g.DrawLines(p,new[]{new Point(x+2*d,y-6),new Point(x+6*d,y-3),new Point(x+2*d,y+1)});break;
                        case InlineTool.Apply:
                            if(enabled)p.Color=Color.FromArgb(25,118,88);
                            g.DrawLines(p,new[]{new Point(x-5,y),new Point(x-1,y+4),new Point(x+6,y-4)});break;
                        case InlineTool.Cancel:
                            g.DrawLine(p,x-4,y-4,x+4,y+4);g.DrawLine(p,x+4,y-4,x-4,y+4);break;
                    }
                }
                g.Restore(coordinates);
            }
        } finally {g.Restore(saved);}
    }
}
internal sealed class InlineSession {
    static readonly Color[] Colors={Color.FromArgb(230,52,63),Color.FromArgb(214,110,0),Color.FromArgb(10,127,98),Color.FromArgb(31,105,224),Color.White,Color.FromArgb(35,41,48)};
    readonly Stack<Mark> redo=new Stack<Mark>();
    List<Mark> before=new List<Mark>();
    internal List<Mark> Marks=new List<Mark>();
    internal bool Active;
    internal MarkKind Kind=MarkKind.Pen;
    internal Mark Stroke;
    int color;
    internal int Weight=1;
    internal Color Ink{get {return Colors[color];}}
    internal int RedoCount{get{return redo.Count;}}
    internal void Begin(){if(Active)return;before=new List<Mark>(Marks);redo.Clear();Active=true;}
    internal void InkNext(){color=(color+1)%Colors.Length;}
    internal void WeightNext(){Weight=(Weight+1)%3;}
    internal void StartStroke(PointF p,Size s){
        float b=Math.Max(2,Math.Min(9,Math.Min(s.Width,s.Height)/220f));
        Stroke=new Mark(Kind,Ink,b*(Weight==0?.55f:Weight==2?1.9f:1),p);
    }
    internal void EndStroke(PointF p){
        var m=Stroke;if(m==null)return;Stroke=null;m.Add(p);
        if(m.Kind==MarkKind.Pen||(m.Points.Count==2&&m.Points[0]!=m.Points[1])){Marks.Add(m);redo.Clear();}
    }
    internal void Undo(){if(Marks.Count>0){Begin();int i=Marks.Count-1;redo.Push(Marks[i]);Marks.RemoveAt(i);}}
    internal void Redo(){if(Active&&redo.Count>0)Marks.Add(redo.Pop());}
    internal bool Changed() {
        if(before.Count!=Marks.Count)return true;
        for(int i=0;i<before.Count;i++)if(!Object.ReferenceEquals(before[i],Marks[i]))return true;
        return false;
    }
    internal void Finish(bool commit){Stroke=null;if(!commit)Marks=before;before=new List<Mark>();redo.Clear();Active=false;}
}
