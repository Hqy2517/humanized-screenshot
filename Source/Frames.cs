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
    readonly Bitmap source;
    readonly Rectangle area;
    Point start;Rectangle local;
    bool grabbing;
    public Rectangle Picked {get;private set;}
    public Selection(Bitmap source, Rectangle area){
        this.source=source;this.area=area;
        FormBorderStyle=FormBorderStyle.None; AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false; TopMost=true; WindowState=FormWindowState.Normal;
        StartPosition=FormStartPosition.Manual; Bounds=area; KeyPreview=true;
        Cursor=Cursors.Cross;DoubleBuffered=true;
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=area;Activate();}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.Handled=true;DialogResult=DialogResult.Cancel;}base.OnKeyDown(e);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button==MouseButtons.Left){start=e.Location;grabbing=true;Capture=true;}
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(grabbing){local=PinGeometry.Drag(start,e.Location,new Rectangle(Point.Empty,source.Size));Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left || !grabbing)return;
        local=PinGeometry.Drag(start,e.Location,new Rectangle(Point.Empty,source.Size));
        grabbing=false;Capture=false;
        if(local.Width<2||local.Height<2){Invalidate();return;}
        Picked=new Rectangle(local.X+area.Left,local.Y+area.Top,local.Width,local.Height);
        DialogResult=DialogResult.OK;
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.DrawImageUnscaled(source,0,0);
        using(var tint=new SolidBrush(Color.FromArgb(120,6,13,25)))e.Graphics.FillRectangle(tint,ClientRectangle);
        if(local.Width>1 && local.Height>1){
            e.Graphics.DrawImage(source,local,local,GraphicsUnit.Pixel);
            using(var line=new Pen(Color.FromArgb(103,227,241),2))e.Graphics.DrawRectangle(line,local.X,local.Y,local.Width-1,local.Height-1);
        }
    }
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
    Bitmap source; readonly Rectangle exact;
    bool handlePressed, moving, handleHover; Point originalLocation;
    Point grip, startCursor, releasedAt;
    bool pending, inDrag;
    DragGhost ghost;
    DropDecision decision;
    public Pin(Bitmap source, Rectangle box){
        this.source=source;
        FormBorderStyle=FormBorderStyle.None; AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false; TopMost=true; StartPosition=FormStartPosition.Manual;
        exact=box; Bounds=box; DoubleBuffered=true; Text="Local Pin Origin";
        Cursor=Cursors.SizeAll; KeyPreview=true;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        Native.SetWindowPos(Handle,new IntPtr(-1),exact.Left,exact.Top,exact.Width,exact.Height,0x210);
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x24 && m.LParam!=IntPtr.Zero){
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,24,1);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam,28,1);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(source==null)return;
        if(source.Size==ClientSize)e.Graphics.DrawImageUnscaled(source,0,0);
        else {e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;e.Graphics.DrawImage(source,ClientRectangle);}
        PinOutline.Paint(e.Graphics,ClientSize);
        PaleHand.Draw(e.Graphics,PinHandle.Box(ClientSize),handleHover);
    }
    protected override void OnMouseLeave(EventArgs e){
        if(handleHover){handleHover=false;Invalidate(PinHandle.Box(ClientSize));}
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){
            handlePressed=PinHandle.Hit(ClientSize,e.Location);
            originalLocation=Location;moving=false;
            grip=e.Location;startCursor=PointToScreen(e.Location);
            pending=true;Capture=true;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(inDrag)return;
        if(!pending){
            bool hovered=PinHandle.Hit(ClientSize,e.Location);
            if(hovered!=handleHover){handleHover=hovered;Invalidate(PinHandle.Box(ClientSize));}
            Cursor=hovered?Cursors.Hand:Cursors.SizeAll;return;
        }
        Point at=PointToScreen(e.Location);Size threshold=SystemInformation.DragSize;
        if(!moving&&Math.Abs(at.X-startCursor.X)<Math.Max(3,threshold.Width/2)&&
           Math.Abs(at.Y-startCursor.Y)<Math.Max(3,threshold.Height/2))return;
        if(handlePressed){StartDirectDrag();return;}
        moving=true;
        Location=new Point(at.X-grip.X,at.Y-grip.Y);
    }
    void StartDirectDrag(){
        pending=false;Capture=false;inDrag=true;decision=DropDecision.Continue;
        var original=Location;DragDropEffects result=DragDropEffects.None;
        try {
            // The temporary ghost is disabled and offset from the cursor. It never takes drops.
            using(var g=new DragGhost(source)){
                ghost=g;Hide();g.Show();
                string file;var payload=ChatDrop.Prepare(source,out file);
                // Standard Windows file drop. Any receiving app may accept or reject the PNG.
                result=DoDragDrop(payload,DragDropEffects.Copy);
            }
        } catch(Exception e) {
            decision=DropDecision.Revert;
            MessageBox.Show(e.Message,"贴图拖放失败",MessageBoxButtons.OK,MessageBoxIcon.Information);
        } finally {
            ghost=null;inDrag=false;
        }
        if(decision==DropDecision.OfferFileDrop && (result&DragDropEffects.Copy)!=0){Close();return;}
        Show();ApplyDecision(decision,result,original,original);
    }
    protected override void OnQueryContinueDrag(QueryContinueDragEventArgs e){
        if(!inDrag){base.OnQueryContinueDrag(e);return;}
        releasedAt=Cursor.Position;
        decision=DirectPolicy.Decide(e.EscapePressed,(e.KeyState&1)!=0);
        e.Action=decision==DropDecision.Continue?DragAction.Continue:
            decision==DropDecision.OfferFileDrop?DragAction.Drop:DragAction.Cancel;
    }
    protected override void OnGiveFeedback(GiveFeedbackEventArgs e){
        if(!inDrag){base.OnGiveFeedback(e);return;}
        if(ghost!=null)ghost.Follow(Cursor.Position);
        e.UseDefaultCursors=true;
    }
    internal void ApplyDecision(DropDecision d,DragDropEffects effect,Point original,Point destination){
        if(d==DropDecision.OfferFileDrop&&(effect&DragDropEffects.Copy)!=0){Close();return;}
        Location=original;
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){Close();return;}
        if(e.Button==MouseButtons.Left){pending=false;moving=false;handlePressed=false;Capture=false;}
    }
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode!=Keys.Escape)return;
        if(pending||moving){pending=false;moving=false;handlePressed=false;Capture=false;Location=originalLocation;}
        else if(!inDrag)Close();
    }
    internal void CompleteFileDrop(DragDropEffects effect){if((effect&DragDropEffects.Copy)!=0)Close();}
    protected override void Dispose(bool v){if(v){if(source!=null){source.Dispose();source=null;}}base.Dispose(v);}
}
