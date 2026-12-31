using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Run each phase in a separate process. The test executable has its own pins
// and does not start the dock, change the user's desktop or launch a shortcut.
class ShortcutPinTests {
    [STAThread] public static int Main(string[] args){
        try{new AeroDock().TestPins(args[0]);return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

partial class AeroDock {
    static byte[] PinPixels(Item item){
        var src=item.Picture() as BitmapSource;
        if(src==null || !(Picture(item,32) is Image))throw new Exception("Letter placeholder for "+item.Name);
        var bitmap=new FormatConvertedBitmap(src,PixelFormats.Pbgra32,null,0);
        var bytes=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];
        bitmap.CopyPixels(bytes,bitmap.PixelWidth*4,0);
        if(!bytes.Any(b=>b!=0))throw new Exception("Empty icon");
        return bytes;
    }
    internal void TestPins(string phase){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string[] files={"Sample.url","Sample.lnk","Example.txt"};
        var paths=files.Select(f=>Path.Combine(root,f)).ToArray();
        dock=new Window();
        showRunning=false;
        if(phase=="drop"){
            PinPaths(paths,0);
            PinPaths(paths,0);
        }else Catalog();
        if(!pins.Select(a=>a.Id).SequenceEqual(paths))throw new Exception("Pin identity or order changed");
        if(Directory.GetFiles(shortcutDir).Length!=4)throw new Exception("Unexpected number of saved files");
        for(int i=0;i<2;i++){
            var p=pins[i];
            var saved=ShortcutCopy(p.Id);
            bool missing=phase=="missing";
            if(PinLocation(p)!=(missing?saved:p.Id))throw new Exception("Incorrect launch path");
            if(!missing && !File.ReadAllBytes(saved).SequenceEqual(File.ReadAllBytes(p.Id)))
                throw new Exception("Shortcut contents differ");
            var reference=paths[i]+".pixels";
            byte[] pixels=PinPixels(p);
            if(phase=="drop")File.WriteAllBytes(reference,pixels);
            else{
                var expected=File.ReadAllBytes(reference);
                if(expected.Length!=pixels.Length || pixels.Where((b,k)=>Math.Abs(b-expected[k])>1).Any())
                    throw new Exception("Icon changed after restart for "+files[i]+", sizes "+expected.Length+" / "+pixels.Length+
                        ", differences "+String.Join(", ",pixels.Select((b,k)=>new{idx=k,value=b}).Where(v=>v.idx<expected.Length &&
                            Math.Abs(v.value-expected[v.idx])>1).Select(v=>v.idx+"="+expected[v.idx]+"->"+v.value).Take(10)));
            }
        }
        if(phase=="restart"){
            ChangePins(()=>pins.RemoveAt(0));
            if(!File.Exists(paths[0]) || Directory.GetFiles(shortcutDir).Length!=2)
                throw new Exception("Unpin should only remove its cached files");
            PinPaths(new[]{paths[0]},0);
            if(!pins.Select(p=>p.Id).SequenceEqual(paths))throw new Exception("Re-pin failed");
            // Simulate a legacy pin with no cache and an unreadable image on another pin.
            var first=ShortcutCopy(paths[0]);
            File.Delete(first);File.Delete(Path.ChangeExtension(first,".png"));
            File.WriteAllText(Path.ChangeExtension(ShortcutCopy(paths[1]),".png"),"broken");
        }
        if(phase=="missing"){
            ChangePins(()=>pins.RemoveAt(0));
            if(Directory.GetFiles(shortcutDir).Length!=2)throw new Exception("Unpin removed the wrong files");
            ChangePins(()=>pins.Clear());
            if(Directory.GetFiles(shortcutDir).Length!=0 || !File.Exists(paths[2]))throw new Exception("Unpin cleanup failed");
        }
        Console.WriteLine("PASS  "+phase+"  .url and .lnk icons, launch paths and pin order");
    }
}
