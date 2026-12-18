using System.Drawing;
using System.Drawing.Drawing2D;

internal static class PaleHand {
    // An ivory pointer with a grey-blue contour. No background, circle or shadow plate.
    internal static void Draw(Graphics canvas, Rectangle box, bool hover) {
        if(box.Width<5 || box.Height<5)return;
        var gs=canvas.Save();
        try {
            canvas.SmoothingMode=SmoothingMode.AntiAlias;
            canvas.PixelOffsetMode=PixelOffsetMode.HighQuality;
            canvas.TranslateTransform(box.X,box.Y);
            canvas.ScaleTransform(box.Width/24f,box.Height/24f);
            using(var shape=new GraphicsPath()){
                shape.StartFigure();
                shape.AddLine(10.25f,20.15f,6.18f,16.15f);
                shape.AddBezier(6.18f,16.15f,5.72f,15.66f,5.32f,14.82f,5.91f,14.19f);
                shape.AddBezier(5.91f,14.19f,6.35f,13.68f,7.23f,13.63f,7.79f,14.15f);
                shape.AddLine(7.79f,14.15f,9.37f,15.61f);
                shape.AddLine(9.37f,15.61f,9.37f,5.80f);
                shape.AddBezier(9.37f,5.80f,9.37f,4.78f,9.93f,4.10f,10.80f,4.10f);
                shape.AddBezier(10.80f,4.10f,11.65f,4.10f,12.23f,4.72f,12.23f,5.72f);
                shape.AddLine(12.23f,5.72f,12.23f,10.45f);
                shape.AddBezier(12.23f,10.45f,12.63f,9.96f,13.25f,9.83f,13.76f,9.99f);
                shape.AddBezier(13.76f,9.99f,14.28f,10.10f,14.58f,10.45f,14.74f,10.92f);
                shape.AddBezier(14.74f,10.92f,15.11f,10.58f,15.68f,10.43f,16.18f,10.63f);
                shape.AddBezier(16.18f,10.63f,16.71f,10.81f,17.13f,11.26f,17.17f,11.67f);
                shape.AddBezier(17.17f,11.67f,17.49f,11.39f,18.02f,11.36f,18.44f,11.55f);
                shape.AddBezier(18.44f,11.55f,19.05f,11.84f,19.35f,12.36f,19.35f,13.02f);
                shape.AddLine(19.35f,13.02f,19.35f,16.25f);
                shape.AddBezier(19.35f,16.25f,19.35f,17.71f,18.78f,18.91f,17.70f,20.15f);
                shape.CloseFigure();
                using(var fill=new SolidBrush(hover?Color.White:Color.FromArgb(250,249,248,244)))
                using(var edge=new Pen(hover?Color.FromArgb(121,151,170):Color.FromArgb(132,148,161),.96f)){
                    edge.LineJoin=LineJoin.Round;canvas.FillPath(fill,shape);canvas.DrawPath(edge,shape);
                }
            }
        }finally{canvas.Restore(gs);}
    }
}
