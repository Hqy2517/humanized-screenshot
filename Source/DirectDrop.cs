using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal enum DropDecision {Continue,Revert,OfferFileDrop}
internal static class DirectPolicy {
    internal static DropDecision Decide(bool escape,bool leftDown){
        if(escape)return DropDecision.Revert;
        return leftDown?DropDecision.Continue:DropDecision.OfferFileDrop;
    }
}
// Validate the native CF_HDROP path without a real destination, clipboard or chat.
internal static class ShellDropProbe {
    [DllImport("shell32",CharSet=CharSet.Unicode)] static extern uint DragQueryFile(IntPtr drop,uint index,StringBuilder buf,uint len);
    [DllImport("ole32")] static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM medium);
    internal static string ReceiveNative(DataObject data){
        var f=new System.Runtime.InteropServices.ComTypes.FORMATETC {
            cfFormat=15, ptd=IntPtr.Zero,lindex=-1,
            dwAspect=System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
            tymed=System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL};
        var native=(System.Runtime.InteropServices.ComTypes.IDataObject)data;
        if(native.QueryGetData(ref f)!=0)throw new InvalidOperationException("Native receiver did not see CF_HDROP");
        System.Runtime.InteropServices.ComTypes.STGMEDIUM content;
        native.GetData(ref f,out content);
        try {
            if(DragQueryFile(content.unionmember,0xffffffff,null,0)!=1)throw new InvalidOperationException("Wrong native file count");
            uint length=DragQueryFile(content.unionmember,0,null,0);
            var s=new StringBuilder((int)length+1);
            if(DragQueryFile(content.unionmember,0,s,(uint)s.Capacity)==0)throw new InvalidOperationException("Native shell could not read the path");
            return s.ToString();
        } finally {ReleaseStgMedium(ref content);}
    }
}
internal sealed class DragGhost : Form {
    readonly Bitmap img;
    internal DragGhost(Bitmap source) {
        img=source; AutoScaleMode=AutoScaleMode.None; FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false; TopMost=true; Enabled=false; Opacity=.72;
        double s=Math.Min(.75,Math.Min(215.0/source.Width,157.0/source.Height));
        ClientSize=new Size(Math.Max(1,(int)Math.Round(source.Width*s)),Math.Max(1,(int)Math.Round(source.Height*s)));
        StartPosition=FormStartPosition.Manual;
        Follow(Cursor.Position);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080000a0;return p;}}
    internal void Follow(Point p){Location=new Point(p.X+16,p.Y+16);}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(img,ClientRectangle);
    }
}
