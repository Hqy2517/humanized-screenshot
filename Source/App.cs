using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;

internal static class App {
    [STAThread] static int Main(string[] args){
        Native.InitDpi();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1 && args[0]=="--selection-bench"){try{SelectionBench.Run();return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SelectionBench.txt"),ex.ToString());return 1;}}
        if(args.Length==1 && args[0]=="--self-test"){
            try{Tests();return 0;}
            catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SelfTest.txt"),e.ToString());return 1;}
        }
        try{ChatDrop.Cleanup();using(var app=new Tray()){Application.Run(app);}return 0;}
        catch(Exception e){Status("FAILED "+e.Message);MessageBox.Show(e.Message,"F1 本地截图贴图",MessageBoxButtons.OK,MessageBoxIcon.Information);return 1;}
    }
    internal static void Status(string message){
        try{File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Runtime.txt"),DateTimeOffset.Now.ToString("o")+" | "+System.Diagnostics.Process.GetCurrentProcess().Id+" | session "+System.Diagnostics.Process.GetCurrentProcess().SessionId+" | "+message);}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static void Check(bool c,string why){if(!c)throw new Exception(why);}
    static bool Same(byte[] a,byte[] b){
        if(a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }
    static void Tests(){
        var notes=new List<string>();
        var work=new Rectangle(0,0,1920,1040);
        var upper=new Rectangle(120,120,100,90);
        var lower=new Rectangle(1660,890,100,90);
        var centered=new Rectangle(860,470,200,100);
        Check(PinGeometry.Plan(upper,work)==upper&&PinGeometry.Plan(lower,work)==lower&&PinGeometry.Plan(centered,work)==centered,"no offset at corners or center");
        var negativeWork=new Rectangle(-1920,-700,1920,1040);
        var negativeGrab=new Rectangle(-1710,-530,140,120);
        Check(PinGeometry.Plan(negativeGrab,negativeWork)==negativeGrab,"negative-origin capture exactly preserved");
        var simulatedMonitor=new Rectangle(0,0,1920,1080);
        var nearTaskbar=new Rectangle(400,1049,180,31);
        Check(PinGeometry.Plan(nearTaskbar,work,new[]{simulatedMonitor})==nearTaskbar,"visible selection at physical edge not shifted");
        var across=new Rectangle(-155,100,420,230);
        Check(PinGeometry.Plan(across,work,new[]{new Rectangle(-1920,0,1920,1080),simulatedMonitor})==across,"adjacent monitors preserve exact spanning capture");
        var clipped=PinGeometry.Plan(across,work,new[]{new Rectangle(-1920,410,1920,1080),simulatedMonitor});
        Check(clipped.X==0&&clipped.Y==across.Y&&work.Contains(clipped),"reposition only when monitor gap actually clips");
        var small=new Rectangle(0,20,600,400);var fitted=PinGeometry.Plan(new Rectangle(-20,-40,900,700),small);
        Check(small.Contains(fitted)&&fitted.Height==400&&fitted.Width==514,"oversized fallback");
        notes.Add("PASS: exact capture origin and size at screen corners, center, physical edge, and negative monitor coordinates; gap-free spanning unchanged; fit only if clipped.");
        using(var frame=new Bitmap(320,240,PixelFormat.Format24bppRgb)){
            using(Graphics g=Graphics.FromImage(frame)){g.Clear(Color.DodgerBlue);g.FillRectangle(Brushes.Orange,73,71,4,4);}
            var desktop=new Rectangle(-240,90,320,240);
            var grab=new Rectangle(-167,161,92,78);
            var selected=PinGeometry.Drag(new Point(165,149),new Point(73,71),new Rectangle(Point.Empty,frame.Size));
            Check(selected==new Rectangle(73,71,92,78),"reversed drag");
            using(Bitmap img=PinGeometry.Extract(frame,desktop,grab)){
                Check(img.Size==grab.Size && img.GetPixel(0,0).ToArgb()==Color.Orange.ToArgb(),"exact pixels");
                var clip=Native.Encode(img);
                using(var pm=new MemoryStream(clip[0]))using(var pp=new Bitmap(pm)){
                    Check(pp.Size==img.Size&&pp.GetPixel(0,0).ToArgb()==Color.Orange.ToArgb(),"synthetic clipboard PNG");
                }
                Check(BitConverter.ToInt32(clip[1],4)==92&&BitConverter.ToInt32(clip[1],8)==78,"synthetic DIB dimensions");
                notes.Add("PASS: exact synthetic crop in PNG and DIB; system clipboard was not read or written.");
                string staged;
                var nativePayload=ChatDrop.Prepare(img,out staged);
                try {
                    using(var box=new SyntheticChatTarget()){
                        Check(box.Test(nativePayload)&&box.FileSize==img.Size&&box.OriginColor==Color.Orange.ToArgb(),"WinForms receiving app");
                    }
                    string fromShell=ShellDropProbe.ReceiveNative(nativePayload);
                    using(var open=new Bitmap(fromShell)){
                        Check(fromShell==staged&&open.Size==img.Size&&open.GetPixel(0,0).ToArgb()==Color.Orange.ToArgb(),"native shell receiving exact PNG");
                    }
                    notes.Add("PASS: both the local WinForms receiver and generic native COM/CF_HDROP receiver read the same original PNG.");
                    var w=Screen.PrimaryScreen.WorkingArea;var place=PinGeometry.Plan(new Rectangle(w.Left+32,w.Top+38,img.Width,img.Height),w);
                    using(var oldPin=new Pin((Bitmap)img.Clone(),place)){
                        oldPin.Show();Application.DoEvents();
                        Point o=oldPin.Location,n=new Point(o.X+33,o.Y+36);
                        oldPin.ApplyDecision(DirectPolicy.Decide(true,false),DragDropEffects.None,o,n);
                        Check(oldPin.Visible&&oldPin.Location==o,"Escape restores only");
                        oldPin.ApplyDecision(DirectPolicy.Decide(false,false),DragDropEffects.None,o,n);
                        Check(oldPin.Visible&&oldPin.Location==o,"rejected drop preserves pin");
                        oldPin.ApplyDecision(DirectPolicy.Decide(false,false),DragDropEffects.Copy,o,n);
                        Check(!oldPin.Visible&&File.Exists(staged),"accepted drop closes only source and retains PNG");
                        Check(DirectPolicy.Decide(false,true)==DropDecision.Continue,"held button not release");
                    }
                    notes.Add("PASS: Escape/rejected drop preserve pin; accepted drop closes source and retains file.");
                }finally{ChatDrop.DeleteSynthetic(staged);}
                var screen=Screen.PrimaryScreen.WorkingArea;
                var expected=PinGeometry.Plan(new Rectangle(screen.Left+26,screen.Top+35,img.Width,img.Height),screen);
                using(var p=new Pin((Bitmap)img.Clone(),expected)){
                    p.Show();Application.DoEvents();
                    Check(p.ImageScreenBounds==expected&&(Native.GetWindowLong(p.Handle,-20)&8)!=0,"native topmost + location: expected "+expected+" actual "+p.ImageScreenBounds+" exstyle 0x"+Native.GetWindowLong(p.Handle,-20).ToString("x"));
                    notes.Add("PASS: WinForms pinned at exact expected native bounds and WS_EX_TOPMOST present.");
                    Rectangle hand=p.HandBounds;
                    Check(hand.Right>=p.ImageBounds.Right-2&&hand.Top<=p.ImageBounds.Top+2&&hand.Width<=23,"small top-right icon zone");
                    Check(hand.Contains(new Point(hand.Left+hand.Width/2,hand.Top+hand.Height/2))&&!hand.Contains(new Point(8,24)),"handle routes; the rest does not");
                    using(var painted=new Bitmap(p.ClientSize.Width,p.ClientSize.Height)){
                        p.DrawToBitmap(painted,p.ClientRectangle);
                        int visible=0;
                        for(int i=hand.Left;i<hand.Right;i++)for(int j=hand.Top;j<hand.Bottom;j++){
                            Color px=painted.GetPixel(i,j);
                            if(px.R>220&&px.G>220&&px.B>220)visible++;
                        }
                        Check(visible>=5,"visible ivory hand drawn inside the small icon");
                    }
                    notes.Add("PASS: real paint contains the small hand icon; hit zone is top-right only.");
                    byte[][] before=Native.Encode(img);
                    using(var checkImage=(Bitmap)img.Clone())using(var preview=new Pin(checkImage,expected))
                    using(var paint=new Bitmap(280,140)){
                        preview.Show();Application.DoEvents();preview.DrawToBitmap(paint,preview.ClientRectangle);
                        int x=img.Width/2,y=img.Height/2, ox=preview.ImageBounds.X, oy=preview.ImageBounds.Y;
                        Check(paint.GetPixel(ox,oy+y).ToArgb()!=img.GetPixel(0,y).ToArgb(),"left edge has muted border");
                        Check(paint.GetPixel(ox+img.Width-1,oy+y).ToArgb()!=img.GetPixel(img.Width-1,y).ToArgb(),"right edge has muted border");
                        Check(paint.GetPixel(ox+x,oy).ToArgb()!=img.GetPixel(x,0).ToArgb()&&paint.GetPixel(ox+x,oy+img.Height-1).ToArgb()!=img.GetPixel(x,img.Height-1).ToArgb(),"top and bottom border");
                        Check(paint.GetPixel(ox+1,oy+y).ToArgb()==img.GetPixel(1,y).ToArgb()&&paint.GetPixel(ox+x,oy+1).ToArgb()==img.GetPixel(x,1).ToArgb(),"outline is one pixel: rect="+preview.ImageBounds+" native="+preview.Bounds+" got2 "+paint.GetPixel(ox+1,oy+y)+" expected "+img.GetPixel(1,y)+" and got3 "+paint.GetPixel(ox+x,oy+1)+" expected "+img.GetPixel(x,1));
                        Check(paint.GetPixel(ox,oy+y).B>110&&paint.GetPixel(ox,oy+y).B<230,"visible but not opaque black");
                        var after=Native.Encode(checkImage);Check(Same(before[0],after[0])&&Same(before[1],after[1]),"same rendered source PNG and DIB bytes");
                        string file;ChatDrop.Prepare(checkImage,out file);
                        try{Check(Same(before[0],File.ReadAllBytes(file)),"drag file is bit-identical to unbordered PNG");}
                        finally{ChatDrop.DeleteSynthetic(file);}
                    }
                    notes.Add("PASS: native preview has a one-pixel muted outline; encoded PNG, DIB, and file-drop PNG are byte-identical to the unbordered original.");
                    int ix=p.ImageBounds.X,iy=p.ImageBounds.Y;
                    Native.SendMessage(p.Handle,0x201,new IntPtr(1),new IntPtr(((iy+24)<<16)|(ix+8)));
                    Native.SendMessage(p.Handle,0x200,new IntPtr(1),new IntPtr(((iy+47)<<16)|(ix+41)));
                    Native.SendMessage(p.Handle,0x202,IntPtr.Zero,new IntPtr(((iy+47)<<16)|(ix+41)));
                    Application.DoEvents();
                    Check(p.ImageScreenBounds.Location==new Point(expected.X+33,expected.Y+23),"normal body drag moves without attachment");
                    notes.Add("PASS: an actual WinForms drag outside the hand moved the window, no file drag.");
                    ix=p.ImageBounds.X;iy=p.ImageBounds.Y;
                    Native.SendMessage(p.Handle,0x204,new IntPtr(2),new IntPtr(((iy+6)<<16)|(ix+5)));
                    Native.SendMessage(p.Handle,0x205,IntPtr.Zero,new IntPtr(((iy+6)<<16)|(ix+5)));
                    Application.DoEvents();
                    Check(p.IsDisposed||!p.Visible,"right click closed");
                    notes.Add("PASS: right-click closed the test pin.");
                }
            }
        }
        foreach(Color shade in new[]{Color.FromArgb(248,249,252),Color.FromArgb(27,39,55)}){
            using(var frame=new Bitmap(95,78,PixelFormat.Format24bppRgb)){
                var box=PinHandle.Box(frame.Size);
                using(var g=Graphics.FromImage(frame)){g.Clear(shade);PaleHand.Draw(g,box,false);}
                int changed=0;
                var possibleGlyph=new Rectangle(box.Left+4,box.Top+2,box.Width-5,box.Height-3);
                for(int x=0;x<frame.Width;x++)for(int y=0;y<frame.Height;y++){
                    if(frame.GetPixel(x,y).ToArgb()==shade.ToArgb())continue;
                    Check(possibleGlyph.Contains(x,y),"underlying pixels outside silhouette remain exact");
                    changed++;
                }
                var palm=frame.GetPixel(box.Left+13,box.Top+15);
                Check(changed>55&&changed<190&&palm.R>210&&palm.G>210&&palm.B>210,"minimal accent with light fill");
            }
        }
        notes.Add("PASS: on both white and dark synthetic images only the hand silhouette changed; the corner retains original pixels outside the glyph.");
        AnnotationTests.Run(notes);
        File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SelfTest.txt"),notes);
    }
}
internal sealed class Tray : ApplicationContext {
    readonly Hook hook;readonly NotifyIcon icon;readonly ContextMenuStrip menu;readonly Timer cleanup;
    readonly List<Pin> pins=new List<Pin>();
    bool busy;
    internal Tray(){
        hook=new Hook(Capture);
        menu=new ContextMenuStrip();
        menu.Items.Add("框选截图（F1）",null,(o,e)=>Capture());
        menu.Items.Add("关闭所有贴图",null,(o,e)=>{foreach(var p in pins.ToArray())p.Close();});
        menu.Items.Add("退出并释放 F1",null,(o,e)=>ExitThread());
        icon=new NotifyIcon{Icon=SystemIcons.Application,ContextMenuStrip=menu,Text="F1 截图贴图 · 可标注",Visible=true};
        cleanup=new Timer{Interval=3600000};cleanup.Tick+=(o,e)=>ChatDrop.Cleanup();cleanup.Start();
        App.Status("F1_REGISTERED_SMOOTH_120");

    }
    protected override void ExitThreadCore(){
        foreach(var p in pins.ToArray())p.Close();
        icon.Visible=false;cleanup.Dispose();icon.Dispose();menu.Dispose();hook.Dispose();App.Status("F1_RELEASED");base.ExitThreadCore();
    }
    void Capture(){
        if(busy)return;busy=true;
        try{
            Rectangle area=SystemInformation.VirtualScreen;
            using(var whole=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(whole))g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
                Rectangle grab;
                using(var select=new Selection(whole,area)){
                    if(select.ShowDialog()!=DialogResult.OK)return;grab=select.Picked;
                }

                using(var shot=PinGeometry.Extract(whole,area,grab)){
                    var p=new Pin((Bitmap)shot.Clone(),PinGeometry.PlanCurrent(grab));pins.Add(p);
                    p.AnnotationClipboardFailed=()=>icon.ShowBalloonTip(3000,"标注已更新","剪贴板暂时不可写；也可以拖右上角小手导出 PNG。",ToolTipIcon.Warning);
                    p.FormClosed+=(o,e)=>pins.Remove(p);
                    p.Show();
                    if(!Native.CopyOnlyLocal(p.Handle,shot))icon.ShowBalloonTip(3300,"截图已贴，但没写入剪贴板","剪贴板被占用或本地保护不可用。",ToolTipIcon.Warning);
                }
            }
        }catch(Exception e){icon.ShowBalloonTip(3000,"本地截图失败",e.Message,ToolTipIcon.Warning);}
        finally{busy=false;}
    }
    sealed class Hook : NativeWindow,IDisposable {
        const int Id=7714;readonly Action run;
        public Hook(Action run){
            this.run=run;CreateHandle(new CreateParams{Caption="F1PinOffsetListener",Parent=new IntPtr(-3)});
            if(!Native.RegisterHotKey(Handle,Id,0x4000,0x70)){
                DestroyHandle();
                throw new InvalidOperationException("F1 已被 Windows 或其他程序占用。先在 ShareX 里仅解除现有 F1 绑定，再重开本程序。原有设置未更改。");
            }
        }
        protected override void WndProc(ref Message m){if(m.Msg==0x312&&m.WParam.ToInt32()==Id){run();return;}base.WndProc(ref m);}
        public void Dispose(){if(Handle!=IntPtr.Zero){Native.UnregisterHotKey(Handle,Id);DestroyHandle();}}
    }
}
