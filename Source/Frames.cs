using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class PinGeometry {

    internal static Screen BestScreen(Rectangle grab) {
        var center=new Point(grab.Left+grab.Width/2,grab.Top+grab.Height/2);
        Screen winner=null; long area=0;
        foreach(var monitor in Screen.AllScreens) {
            if(monitor.Bounds.Contains(center))return monitor;
            var r=Rectangle.Intersect(monitor.Bounds,grab);
            long cover=(long)r.Width*r.Height;if(cover>area){area=cover;winner=monitor;}
        }
        return winner??Screen.FromPoint(center);
    }
    internal static Rectangle PlanCurrent(Rectangle grab){
        Screen where=BestScreen(grab);
        var monitors=Array.ConvertAll(Screen.AllScreens,s=>s.Bounds);
        return Plan(grab,where.WorkingArea,monitors);
    }
    internal static Rectangle Plan(Rectangle grab, Rectangle work){
        return Plan(grab,work,new[]{work});
    }
    internal static Rectangle Plan(Rectangle grab, Rectangle work,Rectangle[] monitorBounds){
        // Normal captures keep their exact physical bounds, even at screen edges and at negative origins.
        // If a rectangle spans adjacent monitors with no gaps, it can also stay exactly where captured.
        using(var remainder=new Region(grab))using(var identity=new Matrix()){
            foreach(Rectangle bounds in monitorBounds)remainder.Exclude(bounds);
            if(remainder.GetRegionScans(identity).Length==0)return grab;
        }
        // When a monitor gap or unavailable display would clip a pin, fit its preview on the chosen monitor.
        int aw=Math.Max(1,work.Width),ah=Math.Max(1,work.Height);
        double fit=Math.Min(1,Math.Min((double)aw/grab.Width,(double)ah/grab.Height));
        int w=Math.Max(1,(int)Math.Floor(grab.Width*fit)),h=Math.Max(1,(int)Math.Floor(grab.Height*fit));
        int x=Math.Max(work.Left,Math.Min(work.Right-w,grab.Left));
        int y=Math.Max(work.Top,Math.Min(work.Bottom-h,grab.Top));
        return new Rectangle(x,y,w,h);
    }
    internal static Rectangle Drag(Point from,Point to,Rectangle bounds){
        return Rectangle.Intersect(bounds,Rectangle.FromLTRB(Math.Min(from.X,to.X),Math.Min(from.Y,to.Y),Math.Max(from.X,to.X),Math.Max(from.Y,to.Y)));
    }
    internal static Bitmap Extract(Bitmap frame, Rectangle desktop, Rectangle grab){
        Rectangle local=new Rectangle(grab.X-desktop.X,grab.Y-desktop.Y,grab.Width,grab.Height);
        return frame.Clone(local,PixelFormat.Format24bppRgb);
    }
}
internal sealed class Selection : Form {
    readonly Bitmap source;readonly Rectangle area;readonly Rectangle[] dirty=new Rectangle[16];
    SelectionSurface surface;
    Point start;Rectangle local;bool grabbing,failed;
    public Rectangle Picked {get;private set;}
    public Selection(Bitmap source,Rectangle area){
        this.source=source;this.area=area;
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;TopMost=true;WindowState=FormWindowState.Normal;
        StartPosition=FormStartPosition.Manual;Bounds=area;KeyPreview=true;Cursor=Cursors.Cross;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
        SetStyle(ControlStyles.OptimizedDoubleBuffer,false); // SelectionSurface owns the retained back buffer.
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=area;Activate();}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.Handled=true;DialogResult=DialogResult.Cancel;}base.OnKeyDown(e);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button==MouseButtons.Left){MovePick(Rectangle.Empty);start=e.Location;grabbing=true;Capture=true;}
    }
    void MovePick(Rectangle next){if(local==next)return;int n=SelectionSurface.Damage(local,next,dirty);local=next;for(int i=0;i<n;i++)Invalidate(dirty[i]);}
    protected override void OnMouseMove(MouseEventArgs e){if(grabbing)MovePick(PinGeometry.Drag(start,e.Location,new Rectangle(Point.Empty,source.Size)));}
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||!grabbing)return;
        MovePick(PinGeometry.Drag(start,e.Location,new Rectangle(Point.Empty,source.Size)));grabbing=false;Capture=false;
        if(local.Width<2||local.Height<2){MovePick(Rectangle.Empty);return;}
        Picked=new Rectangle(local.X+area.Left,local.Y+area.Top,local.Width,local.Height);DialogResult=DialogResult.OK;
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        if(!failed)try{
            if(surface==null)surface=new SelectionSurface(source);
            surface.Prepare(local);IntPtr dc=e.Graphics.GetHdc();try{surface.Present(dc,e.ClipRectangle);}finally{e.Graphics.ReleaseHdc(dc);}return;
        }catch(System.ComponentModel.Win32Exception){UseFallback();}catch(OutOfMemoryException){UseFallback();}catch(System.Runtime.InteropServices.ExternalException){UseFallback();}
        // Fall back to classic rendering on resource-constrained or unusual desktop drivers.
        var g=e.Graphics;var c=e.ClipRectangle;g.DrawImage(source,c,c,GraphicsUnit.Pixel);
        using(var b=new SolidBrush(Color.FromArgb(120,6,13,25)))g.FillRectangle(b,c);
        Rectangle r=Rectangle.Intersect(c,local);
        if(local.Width>1&&local.Height>1&&r.Width>0&&r.Height>0){
            using(var edge=new SolidBrush(Color.FromArgb(103,227,241)))g.FillRectangle(edge,r);
            Rectangle inner=Rectangle.Intersect(r,SelectionSurface.Inner(local));
            if(inner.Width>0&&inner.Height>0)g.DrawImage(source,inner,inner,GraphicsUnit.Pixel);
        }
    }
    void UseFallback(){failed=true;if(surface!=null){surface.Dispose();surface=null;}Invalidate();}
    protected override void Dispose(bool disposing){if(disposing&&surface!=null){surface.Dispose();surface=null;}base.Dispose(disposing);}
}
internal static class PinOutline {
    internal static void Paint(Graphics g, Size size){
        if(size.Width<2||size.Height<2)return;
        // One physical pixel, preview only. Do not double-blend the corners.
        using(var p=new SolidBrush(Color.FromArgb(144,62,73,83))){
            g.FillRectangle(p,0,0,size.Width,1);
            g.FillRectangle(p,0,size.Height-1,size.Width,1);
            if(size.Height>2){
                g.FillRectangle(p,0,1,1,size.Height-2);
                g.FillRectangle(p,size.Width-1,1,1,size.Height-2);
            }
        }
    }
}
internal static class PinHandle {
    internal static Rectangle Box(Size size) {
        int edge=Math.Max(1,Math.Min(23,Math.Min(size.Width/2,size.Height)));
        int inset=size.Width>=26 && size.Height>=25 ? 2 : 0;
        return new Rectangle(Math.Max(0,size.Width-edge-inset),inset,edge,edge);
    }
    internal static bool Hit(Size size,Point p){return Box(size).Contains(p);}
}
internal sealed class Pin : Form {
    Bitmap source,annotationBase;
    readonly Rectangle exact;
    readonly InlineSession annotation=new InlineSession();
    readonly ToolTip tip=new ToolTip{InitialDelay=450,ReshowDelay=280,AutoPopDelay=1800,ShowAlways=false};
    Rectangle image,bar;
    internal Rectangle ImageBounds {get{return image;}}
    internal Rectangle ToolbarBounds {get{return bar;}}
    internal Rectangle ImageScreenBounds {get{return new Rectangle(PointToScreen(image.Location),image.Size);}}
    internal Rectangle HandBounds {get{var h=PinHandle.Box(image.Size);h.Offset(image.Location);return h;}}
    internal bool Editing {get{return annotation.Active;}}
    internal int MarkCount {get{return annotation.Marks.Count;}}
    internal Func<IntPtr,Bitmap,bool> AnnotationClipboard=Native.CopyOnlyLocal;
    internal Action AnnotationClipboardFailed;
    bool handlePressed,moving,handleHover,pending,inDrag;
    Point originalLocation,grip,startCursor;
    InlineTool? pressed,hover;
    DragGhost ghost;
    DropDecision decision;

    public Pin(Bitmap source,Rectangle box){
        this.source=source;exact=box;
        FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;DoubleBuffered=true;Text="Local Pin Floating Large";
        Cursor=Cursors.SizeAll;KeyPreview=true;Bounds=box;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void OnShown(EventArgs e){base.OnShown(e);LayoutAt(exact);}
    void LayoutAt(Rectangle picture) {
        var monitor=Screen.FromPoint(new Point(picture.Left+picture.Width/2,picture.Bottom-1)).Bounds;
        var strip=InlineBar.Arrange(picture,monitor);
        var extent=Rectangle.Union(picture,strip);
        image=picture;image.Offset(-extent.Left,-extent.Top);
        bar=strip;bar.Offset(-extent.Left,-extent.Top);
        var previous=Region;
        var shape=new Region(image);InlineBar.AddCutouts(shape,bar);Region=shape;
        if(previous!=null)previous.Dispose();
        Native.SetWindowPos(Handle,new IntPtr(-1),extent.Left,extent.Top,extent.Width,extent.Height,0x210);
        Invalidate();
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x24&&m.LParam!=IntPtr.Zero){
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,24,1);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,28,1);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(source==null||image.IsEmpty)return;
        var g=e.Graphics;
        var gs=g.Save();
        try {
            if(annotation.Active) {
                var original=annotationBase??source;
                g.SetClip(image,CombineMode.Intersect);
                DrawPixels(g,original);
                g.TranslateTransform(image.X,image.Y);
                g.ScaleTransform(image.Width/(float)source.Width,image.Height/(float)source.Height);
                AnnotationPaint.Paint(g,annotation.Marks);
                if(annotation.Stroke!=null){g.SmoothingMode=SmoothingMode.AntiAlias;annotation.Stroke.Paint(g);}
            } else DrawPixels(g,source);
        } finally {g.Restore(gs);}
        g.TranslateTransform(image.X,image.Y);
        PinOutline.Paint(g,image.Size);
        g.TranslateTransform(-image.X,-image.Y);
        if(!annotation.Active)PaleHand.Draw(g,HandBounds,handleHover);
        InlineBar.Paint(g,bar,annotation,hover);
    }
    void DrawPixels(Graphics g,Bitmap pixels){
        if(image.Size==pixels.Size)g.DrawImageUnscaled(pixels,image.Location);
        else {g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(pixels,image);}
    }
    PointF ImagePoint(Point p) {
        return new PointF(Math.Max(0,Math.Min(source.Width-1f,(p.X-image.X)*source.Width/(float)image.Width)),
            Math.Max(0,Math.Min(source.Height-1f,(p.Y-image.Y)*source.Height/(float)image.Height)));
    }
    protected override void OnMouseLeave(EventArgs e){
        if(hover.HasValue||handleHover){
            hover=null;handleHover=false;tip.SetToolTip(this,null);Invalidate();
        }
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||inDrag)return;
        if(bar.Contains(e.Location)) {
            pressed=InlineBar.Hit(bar,e.Location);Capture=pressed.HasValue;return;
        }
        if(!image.Contains(e.Location))return;
        if(annotation.Active){annotation.StartStroke(ImagePoint(e.Location),source.Size);Capture=true;Invalidate(image);return;}
        handlePressed=HandBounds.Contains(e.Location);
        originalLocation=Location;moving=false;grip=e.Location;startCursor=PointToScreen(e.Location);
        pending=true;Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(inDrag)return;
        if(annotation.Stroke!=null){annotation.Stroke.Add(ImagePoint(e.Location));Invalidate(image);return;}
        if(pressed.HasValue)return;
        if(!pending){
            var h=InlineBar.Hit(bar,e.Location);bool hand=!annotation.Active&&!bar.Contains(e.Location)&&HandBounds.Contains(e.Location);
            if(hover!=h||handleHover!=hand){hover=h;handleHover=hand;tip.SetToolTip(this,h.HasValue?InlineBar.Tooltip(h.Value):null);Invalidate();}
            Cursor=h.HasValue||hand?Cursors.Hand:annotation.Active?Cursors.Cross:Cursors.SizeAll;
            return;
        }
        Point at=PointToScreen(e.Location);Size threshold=SystemInformation.DragSize;
        if(!moving&&Math.Abs(at.X-startCursor.X)<Math.Max(3,threshold.Width/2)&&
           Math.Abs(at.Y-startCursor.Y)<Math.Max(3,threshold.Height/2))return;
        if(handlePressed){StartDirectDrag();return;}
        moving=true;Location=new Point(at.X-grip.X,at.Y-grip.Y);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){
            if(annotation.Active)EndEdit(false);else Close();return;
        }
        if(e.Button!=MouseButtons.Left)return;
        if(pressed.HasValue){
            var local=pressed.Value;pressed=null;Capture=false;
            if(InlineBar.Hit(bar,e.Location)==local)Act(local);
            return;
        }
        if(annotation.Stroke!=null){annotation.EndStroke(ImagePoint(e.Location));Capture=false;Invalidate();return;}
        bool relocated=moving;pending=false;moving=false;handlePressed=false;Capture=false;
        if(relocated)LayoutAt(ImageScreenBounds);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture&&annotation.Stroke!=null){annotation.Stroke=null;Invalidate(image);}
        if(!Capture)pressed=null;
        base.OnMouseCaptureChanged(e);
    }
    void Act(InlineTool tool) {
        switch(tool) {
            case InlineTool.Pen:case InlineTool.Box:case InlineTool.Arrow:
                annotation.Begin();annotation.Kind=(MarkKind)(int)tool;break;
            case InlineTool.Color:annotation.InkNext();break;
            case InlineTool.Weight:annotation.WeightNext();break;
            case InlineTool.Undo:annotation.Undo();break;
            case InlineTool.Redo:annotation.Redo();break;
            case InlineTool.Apply:EndEdit(true);return;
            case InlineTool.Cancel:EndEdit(false);return;
        }
        Invalidate();
    }
    void EndEdit(bool commit) {
        if(!annotation.Active)return;
        if(commit&&annotation.Changed()){
            var original=annotationBase??source;
            var result=AnnotationPaint.Render(original,annotation.Marks);
            if(annotationBase==null)annotationBase=source;else source.Dispose();
            source=result;
            if(!AnnotationClipboard(Handle,source)&&AnnotationClipboardFailed!=null)AnnotationClipboardFailed();
        }
        annotation.Finish(commit);Capture=false;Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==(Keys.Control|Keys.Z)){Act(InlineTool.Undo);return true;}
        if(key==(Keys.Control|Keys.Y)||key==(Keys.Control|Keys.Shift|Keys.Z)){Act(InlineTool.Redo);return true;}
        if(annotation.Active&&key==Keys.Enter){EndEdit(true);return true;}
        if(annotation.Active&&key==Keys.Escape){EndEdit(false);return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    public void Escape(){
        if(annotation.Active)EndEdit(false);
        else if(pending||moving){pending=false;moving=false;handlePressed=false;Capture=false;Location=originalLocation;}
        else if(!inDrag)Close();
    }
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)Escape();base.OnKeyDown(e);}
    internal DataObject PreparePinDrop(out string file){return ChatDrop.Prepare(source,out file);}
    void StartDirectDrag(){
        pending=false;Capture=false;inDrag=true;decision=DropDecision.Continue;
        var original=Location;DragDropEffects result=DragDropEffects.None;
        try {
            using(var g=new DragGhost(source)){
                ghost=g;Hide();g.Show();
                string file;var payload=PreparePinDrop(out file);
                result=DoDragDrop(payload,DragDropEffects.Copy);
            }
        } catch(Exception e) {
            decision=DropDecision.Revert;
            MessageBox.Show(e.Message,"贴图拖放失败",MessageBoxButtons.OK,MessageBoxIcon.Information);
        } finally {ghost=null;inDrag=false;}
        if(decision==DropDecision.OfferFileDrop&&(result&DragDropEffects.Copy)!=0){Close();return;}
        Show();ApplyDecision(decision,result,original,original);
    }
    protected override void OnQueryContinueDrag(QueryContinueDragEventArgs e){
        if(!inDrag){base.OnQueryContinueDrag(e);return;}
        decision=DirectPolicy.Decide(e.EscapePressed,(e.KeyState&1)!=0);
        e.Action=decision==DropDecision.Continue?DragAction.Continue:
            decision==DropDecision.OfferFileDrop?DragAction.Drop:DragAction.Cancel;
    }
    protected override void OnGiveFeedback(GiveFeedbackEventArgs e){
        if(!inDrag){base.OnGiveFeedback(e);return;}
        if(ghost!=null)ghost.Follow(Cursor.Position);e.UseDefaultCursors=true;
    }
    internal void ApplyDecision(DropDecision d,DragDropEffects effect,Point original,Point destination){
        if(d==DropDecision.OfferFileDrop&&(effect&DragDropEffects.Copy)!=0){Close();return;}
        Location=original;
    }
    internal void CompleteFileDrop(DragDropEffects effect){if((effect&DragDropEffects.Copy)!=0)Close();}
    protected override void Dispose(bool v){
        if(v){
            if(source!=null){source.Dispose();source=null;}
            if(annotationBase!=null){annotationBase.Dispose();annotationBase=null;}
            tip.Dispose();
        }
        base.Dispose(v);
    }
}
