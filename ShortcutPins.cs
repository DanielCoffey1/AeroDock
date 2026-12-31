using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class AeroDock {
    // Keep the original path as the pin identity. A different folder can contain
    // an identically named shortcut, including another game from the same launcher.
    static readonly string shortcutDir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PinnedShortcuts");
    static readonly string shortcutPrefix=shortcutDir+Path.DirectorySeparatorChar;
    static bool IsShortcut(string path){
        string ext=Path.GetExtension(path);
        return String.Equals(ext,".lnk",StringComparison.OrdinalIgnoreCase) ||
               String.Equals(ext,".url",StringComparison.OrdinalIgnoreCase);
    }
    static string ShortcutCopy(string path){
        using(var hash=SHA256.Create()){
            var key=hash.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
            return Path.Combine(shortcutDir,BitConverter.ToString(key).Replace("-","")+Path.GetExtension(path).ToLowerInvariant());
        }
    }
    static bool CacheReady(){
        return Directory.Exists(shortcutDir) && (File.GetAttributes(shortcutDir)&FileAttributes.ReparsePoint)==0;
    }
    static bool RegularFile(string path){
        return File.Exists(path) && (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0;
    }
    static string PinLocation(Item item){
        if(!item.PathShortcut || !IsShortcut(item.Id))return item.Id;
        try{
            if(NameIndex.LocalType(new DriveInfo(item.Id.Substring(0,3)).DriveType) &&
               (File.Exists(item.Id) || Directory.Exists(item.Id)))return item.Id;
            var copy=ShortcutCopy(item.Id);
            if(CacheReady() && RegularFile(copy))return copy;
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
        return item.Id;
    }

    // Steam and other launchers set a per-game .ico in the Internet shortcut.
    // Only use a local icon path. Never open the URL to obtain an image.
    static ImageSource ShortcutIcon(string path){
        try{
            if(path.EndsWith(".url",StringComparison.OrdinalIgnoreCase) && new FileInfo(path).Length<=65536){
                foreach(var line in File.ReadAllLines(path)){
                    if(!line.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))continue;
                    var icon=Environment.ExpandEnvironmentVariables(line.Substring(9).Trim().Trim('"'));
                    if(icon.Length>3 && Char.IsLetter(icon[0]) && icon[1]==':' && icon[2]=='\\' &&
                       icon.EndsWith(".ico",StringComparison.OrdinalIgnoreCase) &&
                       NameIndex.LocalType(new DriveInfo(icon.Substring(0,3)).DriveType) && RegularFile(icon)){
                        var image=Native.Icon(icon);
                        if(image!=null)return image;
                    }
                    break;
                }
            }
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
        return Native.Icon(path);
    }
    static BitmapSource ReadPinImage(string path){
        try{
            if(!RegularFile(path) || new FileInfo(path).Length>262144)return null;
            using(var stream=File.OpenRead(path)){
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.DecodePixelWidth=48;image.DecodePixelHeight=48;
                image.StreamSource=stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }catch(Exception){return null;}
    }
    static void StorePinFile(string path,Action<string> write){
        var temp=Path.Combine(shortcutDir,Guid.NewGuid().ToString("N")+".tmp");
        try{
            write(temp);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void RememberShortcut(Item item){
        if(!item.PathShortcut || !IsShortcut(item.Id))return;
        try{
            var source=item.Id;
            string copy=ShortcutCopy(source),png=Path.ChangeExtension(copy,".png");
            bool available=NameIndex.LocalType(new DriveInfo(source.Substring(0,3)).DriveType) && RegularFile(source);
            bool ready=CacheReady();
            bool saved=ready && RegularFile(copy);
            bool changed=available && (!saved || File.GetLastWriteTimeUtc(source)!=File.GetLastWriteTimeUtc(copy)
                || new FileInfo(source).Length!=new FileInfo(copy).Length);
            var cached=ready?ReadPinImage(png):null;
            if(item.Image==null && !changed)item.Image=cached;
            if(item.Image==null && (available || saved))item.Image=ShortcutIcon(available?source:copy);
            if(item.Image==null)item.Image=cached;
            if(!changed && cached!=null)return;
            if(!available && !saved && item.Image==null)return;
            Directory.CreateDirectory(shortcutDir);
            if(!CacheReady())return;
            // Copy the shortcut as-is, including its arguments and download marker.
            // Do not copy executable targets or other dropped files.
            if(changed && new FileInfo(source).Length<=2*1024*1024)
                StorePinFile(copy,temp=>{
                    File.Copy(source,temp);
                    var attributes=File.GetAttributes(temp);
                    if((attributes&FileAttributes.ReadOnly)!=0)File.SetAttributes(temp,attributes&~FileAttributes.ReadOnly);
                });
            var bitmap=item.Image as BitmapSource;
            if(bitmap!=null)StorePinFile(png,temp=>{
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
            });
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
    }
    void ForgetShortcut(Item item){
        if(!item.PathShortcut || !IsShortcut(item.Id))return;
        apps.Remove(item);
        try{
            if(!CacheReady())return;
            var copy=ShortcutCopy(item.Id);
            foreach(string path in new[]{copy,Path.ChangeExtension(copy,".png")})
                if(RegularFile(path))File.Delete(path);
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
    }
}
