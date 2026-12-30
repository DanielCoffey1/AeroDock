using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

partial class AeroDock {
    // Only these fixed destinations can be opened. Search text never becomes a URI.
    const string PageCatalog=@"Windows Settings||pc settings system settings control panel
Display|display|screen resolution brightness scale scaling monitors multiple displays orientation
Advanced display|display-advanced|refresh rate hz fps monitor
Graphics|display-advancedgraphics|gpu graphics card performance
Night light|nightlight|blue light filter
Sound|sound|volume audio speakers headphones output input microphone sound settings
Volume mixer|apps-volume|app volume audio levels sound
Sound devices|sound-devices|manage audio speakers headphones
Notifications|notifications|alerts do not disturb
Power and battery|powersleep|power sleep screen timeout energy shut down shutdown
Storage|storagesense|disk space temporary files drives
Storage Sense|storagepolicies|automatically clean files
Disks and volumes|disksandvolumes|partitions drives disk management
Multitasking|multitasking|snap windows desktops alt tab
Clipboard|clipboard|copy paste history
Remote Desktop|remotedesktop|rdp
About this PC|about|system information device specifications processor ram version computer name
Bluetooth and devices|bluetooth|pair headphones wireless devices
Connected devices|connecteddevices|add device
Printers and scanners|printers|printing
Mouse|mousetouchpad|pointer speed scroll wheel
Touchpad|devices-touchpad|gestures trackpad
Cameras|camera|webcam
USB|usb|devices
AutoPlay|autoplay|removable drives
Network and internet|network-status|connection adapter status
Wi-Fi|network-wifi|wifi wireless internet network
Manage known networks|network-wifisettings|saved wifi forget password
Ethernet|network-ethernet|wired lan network
VPN|network-vpn|virtual private network
Mobile hotspot|network-mobilehotspot|share internet
Airplane mode|network-airplanemode|flight
Proxy|network-proxy|network server
Advanced network settings|network-advancedsettings|adapters reset
Personalization|personalization|customize appearance
Desktop background|personalization-background|wallpaper slideshow
Colors|personalization-colors|dark mode light accent transparency colour
Themes|themes|desktop icons
Lock screen|lockscreen|screen saver wallpaper
Start menu|personalization-start|windows start
Taskbar|taskbar|tray task bar alignment
Fonts|fonts|typeface
Installed apps|appsfeatures|add or remove programs uninstall applications apps features
Default apps|defaultapps|browser file associations
Startup apps|startupapps|start up launch login boot
Optional features|optionalfeatures|windows components
Video playback|videoplayback|streaming
Your account|yourinfo|your info microsoft profile local user photo
Sign-in options|signinoptions|login password pin fingerprint windows hello
Other users|otherusers|accounts family
Email and accounts|emailandaccounts|mail
Access work or school|workplace|organization
Windows Backup|backup|sync
Date and time|dateandtime|clock timezone time zone
Language and region|regionlanguage|country keyboard layout
Typing|typing|keyboard autocorrect spelling
Advanced keyboard settings|keyboard-advanced|input language
Speech|speech|voice
Game Mode|gaming-gamemode|gaming
Game Bar|gaming-gamebar|xbox gaming
Captures|gaming-gamedvr|recording gaming clips
Text size|easeofaccess-display|accessibility font
Visual effects|easeofaccess-visualeffects|animations transparency accessibility
Mouse pointer|easeofaccess-mousepointer|cursor size color accessibility
Magnifier|easeofaccess-magnifier|zoom accessibility
Color filters|easeofaccess-colorfilter|accessibility colour blind
Contrast themes|easeofaccess-highcontrast|high contrast accessibility
Narrator|easeofaccess-narrator|screen reader accessibility
Keyboard accessibility|easeofaccess-keyboard|sticky keys filter keys on screen
Captions|easeofaccess-closedcaptioning|subtitles accessibility
Privacy and security|privacy|permissions
Location privacy|privacy-location|gps permissions
Camera privacy|privacy-webcam|webcam permissions
Microphone privacy|privacy-microphone|mic permissions
Windows Security|windowsdefender|antivirus firewall defender protection
Search permissions|search-permissions|windows search privacy
Windows Update|windowsupdate|updates check for updates
Update history|windowsupdate-history|installed updates
Advanced update options|windowsupdate-options|updates
Optional updates|windowsupdate-optionalupdates|drivers
Activation|activation|product key license
Recovery|recovery|reset this pc advanced startup
Troubleshoot|troubleshoot|fix problems";
    readonly List<Item> pages=PageCatalog.Split('\n').Select(line=>{
        var parts=line.TrimEnd('\r').Split('|');
        return new Item{Name=parts[0],Id="ms-settings:"+parts[1],Keywords=parts[2]};
    }).ToList();

    static string NormalizeQuery(string value){
        return new string(value.ToLowerInvariant().Where(Char.IsLetterOrDigit).ToArray());
    }
    static int Score(Item entry,string needle,string[] words){
        if(entry.Name.StartsWith("ms-resource:",StringComparison.OrdinalIgnoreCase))return 99;
        string title=NormalizeQuery(entry.Name);
        if(entry.Id=="ms-settings:appsfeatures" && (needle=="uninstall" || needle=="removeprograms" || needle=="uninstallapps"))return 0;
        if(entry.Id=="ms-settings:" && (needle=="settings" || needle=="pcsettings"))return 0;
        if(entry.Keywords==null && entry.Name=="Settings" && needle.Contains("settings"))return 99;
        if(title==needle)return 0;
        if(title.StartsWith(needle,StringComparison.Ordinal))return 1;
        if(title.Contains(needle))return 2;
        string full=title+NormalizeQuery(entry.Keywords??"");
        if(entry.Keywords!=null && full.Contains(needle))return 3;
        return words.Length>0 && words.All(w=>full.Contains(w))?4:99;
    }
    readonly Item computerLink=new Item{Name=pcTitle,Id="AeroDock.ThisPC"};
    readonly Item recycleLink=new Item{Name=binTitle,Id="AeroDock.RecycleBin"};
    List<Item> Lookup(string q){
        if(q.Length==0)return apps.ToList();
        string term=NormalizeQuery(q);
        if(term.Length==0)return apps.Where(x=>x.Name.Contains(q)).ToList();
        var words=q.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizeQuery).Where(w=>w.Length>0 && w!="settings" && w!="setting" && w!="and" && w!="or" && w!="the").ToArray();
        // Prefer the chosen file manager while keeping the native Explorer result available.
        bool preferFiles=(term=="explorer" || term=="fileexplorer" || term=="windowsexplorer") && FolderDefault("Directory");
        return apps.Concat(pages).Concat(new[]{computerLink,recycleLink}).Select(x=>new{Entry=x,
            Rank=(x==filesApp && preferFiles) || (x==computerLink && term=="mycomputer") ? -1 : Score(x,term,words)})
            .Where(x=>x.Rank<99).OrderBy(x=>x.Rank).ThenBy(x=>x.Entry.Keywords==null?0:1)
            .ThenBy(x=>x.Entry.Name.Length).Select(x=>x.Entry).ToList();
    }
    static TextBlock Symbol(string code,int size){
        var text=Label(code,size);
        text.FontFamily=new FontFamily("Segoe MDL2 Assets");text.Foreground=Ink("#C6B6FF");
        text.TextAlignment=TextAlignment.Center;return text;
    }

    [DllImport("user32.dll",SetLastError=true)] static extern bool LockWorkStation();
    enum PowerAction {Lock,Sleep,SignOut,Restart,ShutDown}
    static readonly string[] PowerNames={"Lock","Sleep","Sign out","Restart","Shut down"};
    static readonly string[] PowerGlyphs={"\uE72E","\uE708","\uF3B1","\uE777","\uE7E8"};
    readonly ContentControl center=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,
        VerticalContentAlignment=VerticalAlignment.Stretch};
    bool powerOpen,confirming;
    void BackToApps(){
        powerOpen=confirming=false;
        for(int i=0;i<tabs.Count;i++)SideState(i,false);
        center.Content=searchBody;
        if(menu.IsVisible)query.Focus();
    }
    void ShowPower(){
        powerOpen=true;confirming=false;
        for(int i=0;i<tabs.Count;i++)SideState(i,false);
        var list=new StackPanel{Width=310,VerticalAlignment=VerticalAlignment.Center};
        var heading=Heading("Power",20);heading.Margin=new Thickness(8,0,0,10);list.Children.Add(heading);
        foreach(PowerAction action in Enum.GetValues(typeof(PowerAction))){
            int i=(int)action;
            var line=new DockPanel();
            var symbol=Symbol(PowerGlyphs[i],17);symbol.Width=32;symbol.Margin=new Thickness(0,0,10,0);
            line.Children.Add(symbol);line.Children.Add(Label(PowerNames[i],15));
            var b=Command("",PowerNames[i],()=>ConfirmPower(action));
            b.Height=39;b.Margin=new Thickness(0,2,0,2);b.Content=line;line.Width=272;
            list.Children.Add(b);
        }
        var back=Command("Back to apps","Back to apps",BackToApps);
        back.Margin=new Thickness(0,12,0,0);list.Children.Add(back);
        center.Content=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        back.Focus();
    }
    void ConfirmPower(PowerAction action){
        confirming=true;
        string name=PowerNames[(int)action];
        var card=new StackPanel{Width=360,VerticalAlignment=VerticalAlignment.Center};
        card.Children.Add(Symbol(PowerGlyphs[(int)action],30));
        var title=Heading(name+"?",22);title.TextAlignment=TextAlignment.Center;title.Margin=new Thickness(0,16,0,8);
        card.Children.Add(title);
        string info=action==PowerAction.Lock?"Your apps will stay open. Sign in to continue.":
            action==PowerAction.Sleep?"Your PC will enter sleep mode.":
            "Save your work first. Windows will close your apps.";
        var copy=Label(info);copy.TextWrapping=TextWrapping.Wrap;copy.TextAlignment=TextAlignment.Center;
        copy.Opacity=.8;card.Children.Add(copy);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(0,22,0,0)};
        var cancel=Command("Cancel","Cancel",ShowPower);
        var accept=Command(name,"Confirm "+name,()=>{
            if(!menu.IsVisible || !confirming || preview)return;
            confirming=false;menu.Hide();
            try{RunPower(action);}
            catch(Exception ex){MessageBox.Show(ex.Message,"AeroDock");}
        },true);
        cancel.Width=accept.Width=120;cancel.Height=accept.Height=36;
        actions.Children.Add(cancel);actions.Children.Add(accept);card.Children.Add(actions);
        if(preview){
            accept.IsEnabled=false;
            var note=Label("Power actions are disabled in preview.",12);note.TextAlignment=TextAlignment.Center;
            note.Margin=new Thickness(0,12,0,0);card.Children.Add(note);
        }
        center.Content=card;cancel.Focus();
    }
    static void RunPower(PowerAction action){
        if(action==PowerAction.Lock){
            if(!LockWorkStation())throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return;
        }
        if(action==PowerAction.Sleep){
            if(!System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend,false,false))
                throw new InvalidOperationException("Windows could not put this PC to sleep.");
            return;
        }
        string args;
        switch(action){
            case PowerAction.SignOut:args="/l";break;
            case PowerAction.Restart:args="/r /t 0";break;
            case PowerAction.ShutDown:args="/s /t 0";break;
            default:throw new ArgumentOutOfRangeException("action");
        }
        using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),args){
            UseShellExecute=false,CreateNoWindow=true})){
            if(p.WaitForExit(1500) && p.ExitCode!=0)throw new System.ComponentModel.Win32Exception(p.ExitCode);
        }
    }
}
