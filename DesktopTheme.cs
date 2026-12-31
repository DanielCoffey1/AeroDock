using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;

partial class AeroDock {
    static readonly string themeFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AeroDock","Twilight");
    static readonly string themeBackup=Path.Combine(themeFolder,"Previous.txt");
    static readonly string themePicture=Path.Combine(themeFolder,"Twilight Lake 4K.png");
    static readonly string themePrefix=themeFolder+Path.DirectorySeparatorChar;
    const string accentKey=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    const string dwmKey=@"Software\Microsoft\Windows\DWM";
    const string modeKey=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    // Windows stores AccentColor in ABGR, ColorizationColor in ARGB and
    // the seven shell shades as RGBA bytes. Preserve the reserved final slot.
    sealed class Tone {
        public string Key,Name;
        public int Color;
        public Tone(string key,string name,uint color){Key=key;Name=name;Color=unchecked((int)color);}
    }
    static readonly Tone[] tones={
        new Tone(@"Control Panel\Desktop","AutoColorization",0),
        new Tone(accentKey,"AccentPalette",0),
        new Tone(accentKey,"AccentColorMenu",0xFFD77893),
        new Tone(accentKey,"StartColorMenu",0xFFB55271),
        new Tone(dwmKey,"AccentColor",0xFFD77893),
        new Tone(dwmKey,"ColorizationColor",0xC49378D7),
        new Tone(dwmKey,"ColorPrevalence",1),
        new Tone(modeKey,"SystemUsesLightTheme",0),
        new Tone(modeKey,"AppsUseLightTheme",0),
        new Tone(modeKey,"ColorPrevalence",1)
    };
    [ComImport,Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
    class WallpaperManager {}
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWallpaperManager {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string path);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]out string path);
        void GetMonitorDevicePathAt(uint index,[MarshalAs(UnmanagedType.LPWStr)]out string id);
        void GetMonitorDevicePathCount(out uint count);
        void GetMonitorRECT(IntPtr id,IntPtr bounds);
        void SetBackgroundColor(uint color);
        void GetBackgroundColor(out uint color);
        void SetPosition(int position);
        void GetPosition(out int position);
        void SetSlideshow(IntPtr items);
        void GetSlideshow(out IntPtr items);
        void SetSlideshowOptions(uint flags,uint interval);
        void GetSlideshowOptions(out uint flags,out uint interval);
        void AdvanceSlideshow(IntPtr id,int direction);
        void GetStatus(out uint status);
    }
    static object CurrentTone(Tone t){
        using(var k=Registry.CurrentUser.OpenSubKey(t.Key))return k==null?null:k.GetValue(t.Name);
    }
    static byte[] TwilightPalette(){
        var palette=new byte[]{0xde,0xd4,0xff,255, 0xc6,0xb6,0xff,255, 0xaf,0x97,0xec,255, 0x93,0x78,0xd7,255,
            0x71,0x52,0xb5,255, 0x52,0x38,0x8d,255, 0x35,0x24,0x5f,255, 0x88,0x17,0x98,0};
        var prior=CurrentTone(tones[1]) as byte[];
        if(prior!=null && prior.Length==32)Array.Copy(prior,28,palette,28,4);
        return palette;
    }
    static void SaveTheme(IWallpaperManager manager){
        // Preserve the original snapshot across opt-in reapplies and future updates.
        if(File.Exists(themeBackup))return;
        uint count;int fit;
        manager.GetMonitorDevicePathCount(out count);
        manager.GetPosition(out fit);
        var lines=new List<string>{"AeroDock Twilight 1",fit.ToString()};
        foreach(var t in tones){
            object old=CurrentTone(t);
            if(old!=null && !(old is int) && !(old is byte[]))throw new IOException("Unexpected color value.");
            lines.Add(old==null?"-":old is byte[]?Convert.ToBase64String((byte[])old):old.ToString());
        }
        var copies=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        for(uint i=0;i<count;i++){
            string id,wall;
            manager.GetMonitorDevicePathAt(i,out id);
            manager.GetWallpaper(id,out wall);
            string ext=Path.GetExtension(wall??"");
            string copy="Previous-"+i+(ext.Length<=8?ext:"");
            // Keep a local fallback even when Windows later rotates its cached wallpaper.
            if(!String.IsNullOrEmpty(wall) && File.Exists(wall)){
                if(copies.ContainsKey(wall))copy=copies[wall];
                else{
                    File.Copy(wall,Path.Combine(themeFolder,copy),true);
                    copies.Add(wall,copy);
                }
            }
            lines.Add(id+"\t"+(wall??"")+"\t"+copy);
        }
        if(count==0)throw new IOException("No desktop display found.");
        File.WriteAllLines(themeBackup+".tmp",lines,Encoding.UTF8);
        File.Move(themeBackup+".tmp",themeBackup);
    }
    static void SetTone(Tone tone,object value){
        using(var k=Registry.CurrentUser.CreateSubKey(tone.Key)){
            if(value==null)k.DeleteValue(tone.Name,false);
            else k.SetValue(tone.Name,value,value is byte[]?RegistryValueKind.Binary:RegistryValueKind.DWord);
        }
    }
    static void NotifyColors(){
        var msg=Marshal.StringToHGlobalUni("ImmersiveColorSet");
        IntPtr unused;
        try{Native.SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,msg,2,160,out unused);}
        finally{Marshal.FreeHGlobal(msg);}
        var color=CurrentTone(tones[5]);
        if(color is int)Native.SendMessageTimeout(new IntPtr(0xffff),0x320,new IntPtr((long)(uint)(int)color),IntPtr.Zero,2,160,out unused);
    }
    static void RestoreTheme(IWallpaperManager manager){
        var lines=File.ReadAllLines(themeBackup);
        if(lines.Length<3+tones.Length || lines[0]!="AeroDock Twilight 1")throw new InvalidDataException();
        int fit=Int32.Parse(lines[1]);
        var palette=tones.Select((t,i)=>lines[i+2]=="-"?null:t.Name=="AccentPalette"?
            (object)Convert.FromBase64String(lines[i+2]):Int32.Parse(lines[i+2])).ToArray();
        var walls=new Dictionary<string,string>();
        foreach(string row in lines.Skip(2+tones.Length)){
            var fields=row.Split('\t');
            if(fields.Length!=3 || fields[2]!=Path.GetFileName(fields[2]))throw new InvalidDataException();
            string path=fields[1];
            if(path!="" && !File.Exists(path))path=Path.Combine(themeFolder,fields[2]);
            if(path!="" && !File.Exists(path))throw new IOException("Previous wallpaper is unavailable.");
            walls[fields[0]]=path;
        }
        manager.SetPosition(fit);
        if(walls.Values.Distinct().Count()==1)manager.SetWallpaper(null,walls.Values.First());
        else{
            uint count;manager.GetMonitorDevicePathCount(out count);
            for(uint i=0;i<count;i++){
                string id;manager.GetMonitorDevicePathAt(i,out id);
                if(walls.ContainsKey(id))manager.SetWallpaper(id,walls[id]);
            }
        }
        for(int i=0;i<tones.Length;i++)SetTone(tones[i],palette[i]);
        NotifyColors();
    }
    static void DesktopTheme(bool restore){
        if(!restore && SystemParameters.HighContrast)throw new InvalidOperationException("High contrast is active.");
        var manager=(IWallpaperManager)new WallpaperManager();
        try{
            if(restore){RestoreTheme(manager);return;}
            uint status;manager.GetStatus(out status);
            if((status&2)!=0)throw new InvalidOperationException("A wallpaper slideshow is active.");
            Directory.CreateDirectory(themeFolder);
            SaveTheme(manager);
            // Regenerate only for an explicit theme application or first install.
            // This also picks up artwork corrections without changing user themes on update.
            var temp=themePicture+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                RenderTwilight(temp);
                if(File.Exists(themePicture))File.Replace(temp,themePicture,null);
                else File.Move(temp,themePicture);
            }finally{if(File.Exists(temp))File.Delete(temp);}
            try{
                SetTone(tones[0],0);
                // IDesktopWallpaper also lists disconnected monitors.
                manager.SetPosition(System.Windows.Forms.Screen.AllScreens.Length>1?5:4);
                manager.SetWallpaper(null,themePicture);
                foreach(var tone in tones)
                    SetTone(tone,tone.Name=="AccentPalette"?(object)TwilightPalette():tone.Color);
                NotifyColors();
            }catch{
                RestoreTheme(manager);
                throw;
            }
        }finally{Marshal.ReleaseComObject(manager);}
    }
    bool changingTheme;
    void ShowThemeMenu(){
        if(changingTheme || preview)return;
        var options=new ContextMenu{Background=Ink(Paper),BorderBrush=Ink(Line),Padding=new Thickness(6)};
        var apply=DockCommand("Apply Twilight","\uE91B");
        var restore=DockCommand("Restore previous desktop","\uE7A7");
        restore.IsEnabled=File.Exists(themeBackup);
        apply.Click+=(s,e)=>ChangeTheme(false);
        restore.Click+=(s,e)=>ChangeTheme(true);
        options.Items.Add(apply);options.Items.Add(restore);
        options.IsOpen=true;
    }
    async void ChangeTheme(bool restore){
        if(preview || changingTheme || preferences==null)return;
        string question=restore?"Replace your current wallpaper and Windows colors with the saved originals?":
            "Apply the 4K mountain wallpaper, dark mode and violet Windows colors? Your first desktop backup will be kept.";
        if(MessageBox.Show(preferences,question,"Desktop theme",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        changingTheme=true;
        if(status!=null)status.Text="Updating desktop…";
        try{
            bool ok=await Task.Run(()=>{
                using(var child=Process.Start(new ProcessStartInfo(typeof(AeroDock).Assembly.Location,
                    restore?"--restore-theme":"--apply-twilight"){UseShellExecute=false,CreateNoWindow=true})){
                    child.WaitForExit();return child.ExitCode==0;
                }
            });
            if(!ok)throw new IOException("Check your wallpaper, slideshow, high contrast and personalization settings.");
            if(status!=null)status.Text=restore?"Desktop restored":"Twilight applied";
        }catch(Exception ex){
            if(status!=null)status.Text="Desktop change failed";
            MessageBox.Show(ex.Message,"Desktop theme");
        }finally{changingTheme=false;}
    }
}
