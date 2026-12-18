using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

internal static class Native {
    [DllImport("user32", SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32", SetLastError=true)] internal static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32", SetLastError=true)] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32")] internal static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32")] internal static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr p,IntPtr q);
    [DllImport("user32", SetLastError=true)] static extern bool OpenClipboard(IntPtr hwnd);
    [DllImport("user32", SetLastError=true)] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32", SetLastError=true)] static extern IntPtr SetClipboardData(uint format, IntPtr mem);
    [DllImport("user32", CharSet=CharSet.Unicode, SetLastError=true)] static extern uint RegisterClipboardFormat(string text);
    [DllImport("kernel32", SetLastError=true)] static extern IntPtr GlobalAlloc(uint mode, UIntPtr size);
    [DllImport("kernel32", SetLastError=true)] static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(IntPtr h);
    [DllImport("kernel32")] static extern IntPtr GlobalFree(IntPtr h);
    internal static void InitDpi() {
        try { if(SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }
        catch (EntryPointNotFoundException) { }
        SetProcessDPIAware();
    }
    internal static byte[][] Encode(Bitmap image) {
        using(var p=new MemoryStream()) using(var b=new MemoryStream()){
            image.Save(p,ImageFormat.Png);
            image.Save(b,ImageFormat.Bmp);
            byte[] bmp=b.ToArray(),dib=new byte[bmp.Length-14];
            Buffer.BlockCopy(bmp,14,dib,0,dib.Length);
            return new [] { p.ToArray(),dib };
        }
    }
    internal static bool CopyOnlyLocal(IntPtr hwnd, Bitmap image){
        uint block=RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        uint noHistory=RegisterClipboardFormat("CanIncludeInClipboardHistory");
        uint noCloud=RegisterClipboardFormat("CanUploadToCloudClipboard");
        uint pngFormat=RegisterClipboardFormat("PNG");
        if(block==0 || noHistory==0 || noCloud==0 || pngFormat==0)return false;
        var args=Encode(image);
        for(int i=0;i<12;i++){
            if(OpenClipboard(hwnd)){
                try{
                    if(!EmptyClipboard())return false;
                    if(!Put(block,new byte[]{1,0,0,0}) || !Put(noHistory,new byte[4]) || !Put(noCloud,new byte[4]))return false;
                    bool dib=Put(8,args[1]),png=Put(pngFormat,args[0]);
                    return dib||png;
                }
                finally{CloseClipboard();}
            }
            Thread.Sleep(30);
        }
        return false;
    }
    static bool Put(uint format, byte[] data){
        IntPtr mem=GlobalAlloc(2,new UIntPtr((uint)data.Length));
        if(mem==IntPtr.Zero)return false;
        try{
            IntPtr dst=GlobalLock(mem);
            if(dst==IntPtr.Zero)return false;
            try{Marshal.Copy(data,0,dst,data.Length);}
            finally{GlobalUnlock(mem);}
            if(SetClipboardData(format,mem)==IntPtr.Zero)return false;
            mem=IntPtr.Zero;
            return true;
        } finally {if(mem!=IntPtr.Zero)GlobalFree(mem);}
    }
}
