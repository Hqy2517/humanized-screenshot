using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Specialized;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class ChatDrop {
    static readonly Regex Owned=new Regex(@"^F1PinOffset-\d{8}-\d{6}-[a-f0-9]{32}\.png$",RegexOptions.CultureInvariant);
    static string Folder {get{return Path.Combine(Path.GetTempPath(),"F1PinOffset-Drag");}}
    static string Name(){return "F1PinOffset-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")+".png";}
    static void Ensure(){
        Directory.CreateDirectory(Folder);
        if((File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("拖放临时目录为重解析点，已停止。");
    }
    internal static DataObject Prepare(Bitmap image,out string path){
        Ensure();
        path=Path.Combine(Folder,Name());
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))image.Save(file,ImageFormat.Png);
        var data=new DataObject();var paths=new StringCollection();paths.Add(path);data.SetFileDropList(paths);
        return data;
    }
    internal static void Cleanup(){
        try{
            if(!Directory.Exists(Folder)||(File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)return;
            var limit=DateTime.UtcNow.AddHours(-24);
            foreach(string p in Directory.EnumerateFiles(Folder,"F1PinOffset-*.png",SearchOption.TopDirectoryOnly)){
                try{
                    if(Owned.IsMatch(Path.GetFileName(p))&&
                       (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0&&File.GetLastWriteTimeUtc(p)<limit)File.Delete(p);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void DeleteSynthetic(string path){
        if(Owned.IsMatch(Path.GetFileName(path))&&String.Equals(Path.GetDirectoryName(path),Folder,StringComparison.OrdinalIgnoreCase))File.Delete(path);
    }
}
// Test receives the same WinForms DragEventArgs/FileDrop a destination window receives.
// Test never uses the real clipboard, a real conversation, or out-of-process drag.
internal sealed class SyntheticChatTarget : Form {
    public Size FileSize {get;private set;}
    public int OriginColor {get;private set;}
    public SyntheticChatTarget(){AllowDrop=true;Text="Synthetic local chat target";}
    protected override void OnDragEnter(DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
    protected override void OnDragDrop(DragEventArgs e){
        var files=(string[])e.Data.GetData(DataFormats.FileDrop);
        using(var bmp=new Bitmap(files[0])){FileSize=bmp.Size;OriginColor=bmp.GetPixel(0,0).ToArgb();}
    }
    internal bool Test(IDataObject data){
        var x=new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.None);
        OnDragEnter(x);if(x.Effect!=DragDropEffects.Copy)return false;
        OnDragDrop(x);return true;
    }
}
