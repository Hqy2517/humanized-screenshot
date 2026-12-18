using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
internal static class AnnotationTests {
    static void Check(bool ok,string reason){if(!ok)throw new Exception("Inline annotation: "+reason);}
    static bool Same(byte[] a,byte[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
    static IntPtr XY(Point a){return new IntPtr((a.Y<<16)|(a.X&65535));}
    static void Click(Pin pin,InlineTool tool) {
        var r=InlineBar.Cell(pin.ToolbarBounds,tool);
        var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
        Check(InlineBar.Hit(pin.ToolbarBounds,p)==tool,"button hit "+tool);
        Native.SendMessage(pin.Handle,0x201,new IntPtr(1),XY(p));
        Native.SendMessage(pin.Handle,0x202,IntPtr.Zero,XY(p));
    }
    static void Stroke(Pin pin,int x,int y,int tx,int ty) {
        var view=pin.ImageBounds;
        var a=new Point(view.X+x,view.Y+y);var b=new Point(view.X+tx,view.Y+ty);
        Native.SendMessage(pin.Handle,0x201,new IntPtr(1),XY(a));
        Native.SendMessage(pin.Handle,0x200,new IntPtr(1),XY(b));
        Native.SendMessage(pin.Handle,0x202,IntPtr.Zero,XY(b));
    }
    static bool ColorNear(Bitmap b,int x,int y,Func<Color,bool> matches) {
        for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)if(matches(b.GetPixel(i,j)))return true;
        return false;
    }
    internal static void Run(List<string> notes) {
        var simulated=new Rectangle(-1500,-250,1440,900);
        var low=new Rectangle(-292,603,218,34);
        var fallback=InlineBar.Arrange(low,simulated);
        Check(simulated.Contains(fallback)&&fallback.Bottom==low.Top-InlineBar.Gap,"bottom edge toolbar stays visible above without moving the image");
        var compactScreen=new Rectangle(-110,22,250,360);
        var compactImage=new Rectangle(-35,99,80,47);
        var compactBar=InlineBar.Arrange(compactImage,compactScreen);
        Check(compactBar.Width==compactScreen.Width&&compactScreen.Contains(compactBar),"fits narrow view instead of clipping enlarged toolbar");
        var narrow=new Rectangle(-68,-57,8,14);
        var shifted=InlineBar.Arrange(narrow,simulated);
        Check(simulated.Contains(shifted)&&shifted.Top==narrow.Bottom+InlineBar.Gap&&shifted.Right==simulated.Right,"narrow right edge toolbar grows left");
        using(var synthetic=new Bitmap(240,160,PixelFormat.Format24bppRgb)){
            Color paper=Color.FromArgb(238,244,249);
            using(var g=Graphics.FromImage(synthetic)){g.Clear(paper);g.FillRectangle(Brushes.DarkSlateBlue,0,132,240,28);}
            var screen=Screen.PrimaryScreen.WorkingArea;
            Rectangle position=new Rectangle(screen.Left+80,screen.Top+85,240,160);
            using(var pin=new Pin((Bitmap)synthetic.Clone(),position)){
                byte[][] copied=null;int copies=0;
                pin.AnnotationClipboard=(h,img)=>{copies++;copied=Native.Encode(img);return true;};
                pin.Show();Application.DoEvents();
                var handle=pin.Handle;int windows=Application.OpenForms.Count;
                Check(pin.ImageScreenBounds==position&&pin.ToolbarBounds.Top==pin.ImageBounds.Bottom+InlineBar.Gap,"same image origin and size, tools directly below");
                Check(!pin.ToolbarBounds.IntersectsWith(pin.HandBounds),"separate hand and toolbar hits");
                Rectangle bar=pin.ToolbarBounds, image=pin.ImageBounds;
                Check(Math.Abs((bar.Left+bar.Right)-(image.Left+image.Right))<=1,"toolbar horizontally centered below the image");
                Check(!pin.Region.IsVisible(bar.Left,bar.Top)&&!pin.Region.IsVisible(bar.Right-1,bar.Bottom-1),"no enclosing region or frame");
                for(int i=0;i<9;i++){
                    Rectangle cell=InlineBar.Cell(bar,(InlineTool)i);int x=cell.Left+cell.Width/2,y=cell.Top+cell.Height/2;
                    Check(pin.Region.IsVisible(x,y)&&InlineBar.Hit(bar,new Point(x,y))==(InlineTool)i,"floating icon remains clickable");
                    Check(InlineBar.Dot(cell).Width>=24&&pin.Region.IsVisible(x+10,y)&&InlineBar.Hit(bar,new Point(x+10,y))==(InlineTool)i,"larger hit circle reaches ten pixels from center");
                    Check(!pin.Region.IsVisible(cell.Left,y)&&!InlineBar.Hit(bar,new Point(cell.Left,y)).HasValue,"gap visually transparent and click-through");
                }
                using(var bitmap=new Bitmap(pin.ClientSize.Width,pin.ClientSize.Height)){
                    pin.DrawToBitmap(bitmap,pin.ClientRectangle);
                    using(var background=new Bitmap(pin.ClientSize.Width,pin.ClientSize.Height))
                    using(var g=Graphics.FromImage(background)){
                        g.Clear(Color.FromArgb(248,193,133));g.SetClip(pin.Region,System.Drawing.Drawing2D.CombineMode.Replace);g.DrawImageUnscaled(bitmap,0,0);
                        var bg=Color.FromArgb(248,193,133);
                        Check(background.GetPixel(bar.Left,bar.Top).ToArgb()==bg.ToArgb(),"actual native region leaves desktop untouched at toolbar corner");
                        for(int i=0;i<9;i++){
                            var cell=InlineBar.Cell(bar,(InlineTool)i);int y=cell.Top+cell.Height/2;
                            Check(background.GetPixel(cell.Left,y).ToArgb()==bg.ToArgb(),"desktop unchanged between floating icons");
                            Check(background.GetPixel(cell.Left+cell.Width/2,y).ToArgb()!=bg.ToArgb(),"isolated icon visible");
                        }
                    }
                }
                Click(pin,InlineTool.Pen);
                Check(pin.Editing&&pin.Handle==handle&&Application.OpenForms.Count==windows,"no separate form opened");
                Stroke(pin,20,29,66,29);
                using(var draft=new Bitmap(pin.ClientSize.Width,pin.ClientSize.Height)){
                    pin.DrawToBitmap(draft,pin.ClientRectangle);
                    Check(ColorNear(draft,pin.ImageBounds.X+43,pin.ImageBounds.Y+29,c=>c.R>195&&c.R>c.G*2),"live in-place preview before apply");
                }
                Click(pin,InlineTool.Box);Click(pin,InlineTool.Color);Click(pin,InlineTool.Color);
                Stroke(pin,99,49,122,70);
                Click(pin,InlineTool.Arrow);Click(pin,InlineTool.Color);
                Stroke(pin,140,98,185,76);
                Check(pin.MarkCount==3,"direct mouse drew pen, small box and arrow");
                Click(pin,InlineTool.Undo);Check(pin.MarkCount==2,"undo removes last stroke");
                Click(pin,InlineTool.Redo);Check(pin.MarkCount==3,"redo restores last stroke");
                Check(copies==0,"draft does not overwrite clipboard");
                Click(pin,InlineTool.Apply);
                Check(!pin.Editing&&copies==1&&copied!=null,"apply sent commit to clipboard encoder");
                Check(pin.ImageScreenBounds==position&&pin.Handle==handle&&Application.OpenForms.Count==windows,"same HWND and screen location throughout");
                Check(BitConverter.ToInt32(copied[1],4)==240&&BitConverter.ToInt32(copied[1],8)==160,"DIB native size");
                string staged;
                var data=pin.PreparePinDrop(out staged);
                try {
                    Check(Same(copied[0],File.ReadAllBytes(staged)),"file drag PNG identical to clipboard payload");
                    Check(ShellDropProbe.ReceiveNative(data)==staged,"native file-drop payload");
                    using(var b=new Bitmap(staged)){
                        Check(b.Size==synthetic.Size,"original PNG size");
                        Check(ColorNear(b,43,29,c=>c.R>195&&c.R>c.G*2),"red brush exported");
                        Check(ColorNear(b,108,49,c=>c.G>c.R*1.35&&c.G>c.B*1.18),"small green box exported");
                        Check(ColorNear(b,183,77,c=>c.B>160&&c.B>c.R*1.5),"blue arrow exported");
                        Check(b.GetPixel(105,60).ToArgb()==paper.ToArgb(),"box center untouched");
                        Check(b.GetPixel(239,0).ToArgb()==paper.ToArgb(),"no preview border or icons in PNG");
                    }
                } finally {ChatDrop.DeleteSynthetic(staged);}
                Click(pin,InlineTool.Undo);Check(pin.MarkCount==2&&pin.Editing,"reedit vector history");
                Stroke(pin,20,86,60,88);
                Native.SendMessage(pin.Handle,0x100,new IntPtr((int)Keys.Escape),IntPtr.Zero);
                Check(copies==1&&pin.MarkCount==3&&!pin.Editing&&pin.Visible,"Escape restores previous annotated pin");
                Click(pin,InlineTool.Pen);Stroke(pin,21,85,57,86);Click(pin,InlineTool.Cancel);
                Check(copies==1&&pin.MarkCount==3&&!pin.Editing,"cancel did not copy or close the pin");
                pin.PreparePinDrop(out staged);
                try {Check(Same(copied[0],File.ReadAllBytes(staged)),"cancel kept previous committed PNG");}
                finally {ChatDrop.DeleteSynthetic(staged);}
                Check(synthetic.GetPixel(43,29).ToArgb()==paper.ToArgb(),"untouched base image");
            }
        }
        notes.Add("PASS: native WinForms toolbar centered beneath original image, clear/transparent between nine enlarged clickable icons (24 to 26 px); same HWND and origin/size during editing; narrow right-edge and near-bottom fallback checked.");
        notes.Add("PASS: native mouse draws pen, small box and arrow visibly on the live pin; undo, redo, cancel and Escape tested; no new editor form opens.");
        notes.Add("PASS: finish uses the same original-size PNG for clipboard and native file drop, plus DIB, without toolbars or borders. Real clipboard untouched.");
    }
}
