using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("AeroDock")]
[assembly: System.Reflection.AssemblyProduct("AeroDock")]
[assembly: System.Reflection.AssemblyCompany("DanielCoffey1")]
[assembly: System.Reflection.AssemblyVersion("1.18.0.0")]

partial class AeroDock : Application {
    class Item {
        public string Name, Id, Target, Keywords;
        public dynamic ShellItem;
        public ImageSource Image;
        public IntPtr Handle;
        public bool PathShortcut,LocalExe, Local, Folder;
        public ImageSource Picture() {
            if(PathShortcut)return Image;
            return Image ?? (Image=Native.Icon("shell:AppsFolder\\"+Id));
        }
    }
    readonly List<Item> apps=new List<Item>();
    readonly List<Item> pins=new List<Item>();
    readonly StackPanel strip=new StackPanel{Orientation=Orientation.Horizontal};
    readonly StackPanel rows=new StackPanel();
    readonly TextBox query=new TextBox{FontSize=15,Foreground=Brushes.White,Background=Brushes.Transparent,
        BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,CaretBrush=Brushes.White};
    readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
    readonly int own=Process.GetCurrentProcess().Id;
    Window dock, menu;
    bool preview, hidden, released;
    readonly DispatcherTimer visibilityTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(140)};
    void UpdateVisibility(){
        if(pressed!=null || popupOpen)return;
        var active=Native.GetForegroundWindow();
        if(active==IntPtr.Zero)return;
        bool conceal=!filesDragging && !menu.IsVisible && Native.CoversDock(active,browser!=null && new WindowInteropHelper(browser).Handle==active?-1:own);
        if(conceal && dock.IsVisible)dock.Hide();
        else if(!conceal && !dock.IsVisible){
            RefreshDock();dock.Show();
        }
    }
    string signature;
    IntPtr foreground;
    int index;
    List<Item> matches=new List<Item>();
    List<Border> choices=new List<Border>();
    static Brush Shade(byte alpha){return new SolidColorBrush(Color.FromArgb(alpha,255,255,255));}
    static TextBlock Label(string s,double size=14) {
        return new TextBlock{Text=s,Foreground=Brushes.White,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static Border ActionBox(UIElement content,Action click,string hint) {
        var box=new Border{Background=Brushes.Transparent,CornerRadius=new CornerRadius(8),Child=content,ToolTip=hint,Cursor=Cursors.Hand};
        box.MouseEnter+=(s,e)=>box.Background=Shade(24);
        box.MouseLeave+=(s,e)=>box.Background=Brushes.Transparent;
        box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true; click();};
        return box;
    }
    static FrameworkElement Picture(Item item,int px) {
        var source=item.Picture();
        if(source!=null)return new Image{Source=source,Height=px,Width=px,Stretch=Stretch.Uniform};
        var t=Label(item.Name.Substring(0,1),15); t.TextAlignment=TextAlignment.Center;
        return new Border{Width=px,Height=px,Child=t,CornerRadius=new CornerRadius(5),Background=Brushes.SlateBlue};
    }
    static Window Glass(string title,UIElement child) {
        var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
            Topmost=true,Background=Brushes.Transparent,Title=title,FontFamily=new FontFamily("Segoe UI Variable Text"),
            Content=child,UseLayoutRounding=true};
        WindowChrome.SetWindowChrome(w,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),
            GlassFrameThickness=new Thickness(-1),UseAeroCaptionButtons=false});
        w.SourceInitialized+=(s,e)=>{
            var h=new WindowInteropHelper(w).Handle;
            HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor=Colors.Transparent;
            int dark=1, acrylic=3, round=2;
            Native.DwmSetWindowAttribute(h,20,ref dark,4);
            Native.DwmSetWindowAttribute(h,33,ref round,4);
            if(Native.DwmSetWindowAttribute(h,38,ref acrylic,4)!=0)w.Background=new SolidColorBrush(Color.FromRgb(32,33,36));
        };
        w.SizeChanged+=(s,e)=>{
            var source=PresentationSource.FromVisual(w);
            if(source==null)return;
            double scale=source.CompositionTarget.TransformToDevice.M11;
            w.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{
                if(w.IsVisible) Native.Frost(new WindowInteropHelper(w).Handle,(int)Math.Round(w.ActualWidth*scale),
                    (int)Math.Round(w.ActualHeight*scale),(int)((title=="AeroDock"?9:30)*scale));
            }));
        };
        return w;
    }
    bool explicitExplorer;
    void Catalog() {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        dynamic folder=shell.NameSpace("shell:AppsFolder");
        foreach(dynamic app in folder.Items()){
            try {
                string name=app.Name, id=app.Path;
                if(!String.IsNullOrWhiteSpace(name) && !String.IsNullOrEmpty(id))
                {
                    string target=null;
                    try{target=app.ExtendedProperty("System.Link.TargetParsingPath") as string;}catch{}
                    apps.Add(new Item{Name=name,Id=id,ShellItem=app,Target=target});
                }
            } catch(System.Runtime.InteropServices.COMException){}
        }
        filesApp.Image=Native.Icon("shell:AppsFolder\\Microsoft.Windows.Explorer")??Native.Icon(Pane.Home);
        apps.Add(filesApp);
        apps.Sort((a,b)=>String.Compare(a.Name,b.Name,true));
        LoadPreferences();
        var imported=WindowsPins();
        if(!File.Exists(pinFile)){
            pins.AddRange(imported);
            SavePins();
            return;
        }
        foreach(string line in File.ReadAllLines(pinFile)){
            string name=line.Trim();
            if(name.Length==0 || name.StartsWith("#"))continue;
            if(name=="native:explorer"){explicitExplorer=true;name="Microsoft.Windows.Explorer";}
            var a=apps.FirstOrDefault(x=>x.Id==name || String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase) ||
                (name=="File Explorer" && x.Id=="Microsoft.Windows.Explorer"));
            if(a==null && name.StartsWith("path:",StringComparison.Ordinal)){
                a=PathPin(name.Substring(5),true);if(a!=null && !apps.Contains(a))apps.Add(a);
            }
            if(a==null && name.StartsWith("exe:",StringComparison.Ordinal)){
                a=LocalProgram(name.Substring(4));if(a!=null && !apps.Contains(a))apps.Add(a);
            }
            if(a!=null && !pins.Contains(a))pins.Add(a);
        }
    }
    void SelectRow(int next){
        if(choices.Count==0)return;
        index=Math.Max(0,Math.Min(choices.Count-1,next));
        for(int i=0;i<choices.Count;i++)choices[i].Background=i==index?Shade(30):Brushes.Transparent;
        choices[index].BringIntoView();
    }
    void MakeMenu(){
        var panel=new DockPanel{Background=new SolidColorBrush(Color.FromArgb(110,12,14,18))};
        var bottom=new DockPanel{Height=60,Background=Shade(14)};
        var power=Command("","Power",()=>{if(powerOpen)BackToApps();else ShowPower();});
        power.Content=Symbol("\uE7E8",18);power.Width=40;power.Height=36;
        power.Margin=new Thickness(4,0,18,0);Place(bottom,power,Dock.Right);
        var exit=ActionBox(Label("  Exit dock  "),()=>Shutdown(),"Restore the Windows taskbar");
        exit.Margin=new Thickness(12);DockPanel.SetDock(exit,Dock.Right);bottom.Children.Add(exit);
        var windows=ActionBox(Label("  Windows settings  "),()=>{menu.Hide();Process.Start("ms-settings:");},"Windows Settings");
        windows.Margin=new Thickness(0,12,0,12);DockPanel.SetDock(windows,Dock.Right);bottom.Children.Add(windows);
        var settings=ActionBox(Label("  Dock settings  "),ShowPreferences,"Customize AeroDock");
        settings.Margin=new Thickness(0,12,0,12);DockPanel.SetDock(settings,Dock.Right);bottom.Children.Add(settings);
        var user=Label(Environment.UserName);user.Margin=new Thickness(32,0,0,0);bottom.Children.Add(user);
        DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
        var field=new DockPanel();
        var glyph=Label("\uE721",16);glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");glyph.Margin=new Thickness(15,0,12,0);
        field.Children.Add(glyph);field.Children.Add(query);
        var placeholder=Label("Search apps, settings, files and folders");placeholder.IsHitTestVisible=false;placeholder.Opacity=.66;placeholder.Margin=new Thickness(43,0,0,0);
        var grid=new Grid();grid.Children.Add(field);grid.Children.Add(placeholder);
        var bar=new Border{Background=Shade(18),Height=38,CornerRadius=new CornerRadius(19),Child=grid,
            Margin=new Thickness(24,20,24,8),BorderThickness=new Thickness(1),BorderBrush=Shade(28)};
        DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
        SetupSearch();panel.Children.Add(center);
        menu=Glass("AeroDock Apps",panel);
        menu.Deactivated+=(s,e)=>menu.Hide();
        menu.IsVisibleChanged+=(s,e)=>{if(!menu.IsVisible){
                if(running!=null)running.Cancel();
                if(powerOpen)BackToApps();
                query.Clear();matches.Clear();choices.Clear();rows.Children.Clear();
            }};
        query.GotKeyboardFocus+=(s,e)=>{if(powerOpen)BackToApps();};
        query.TextChanged+=(s,e)=>{placeholder.Visibility=query.Text.Length==0?Visibility.Visible:Visibility.Hidden;Filter();};
        menu.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control)ShowPreferences();
            else if(powerOpen){
                if(e.Key!=Key.Escape)return;
                if(confirming)ShowPower();else BackToApps();
            }
            else if(e.Key==Key.Escape)menu.Hide();
            else if(e.Key==Key.Tab && (Keyboard.Modifiers&ModifierKeys.Control)!=0)
                Choose((scope+((Keyboard.Modifiers&ModifierKeys.Shift)!=0?4:1))%5);
            else if(!query.IsKeyboardFocusWithin)return;
            else if(e.Key==Key.Down)SelectRow(index+1);
            else if(e.Key==Key.Up)SelectRow(index-1);
            else if(e.Key==Key.Enter && matches.Count>0)Open(matches[index],(Keyboard.Modifiers&ModifierKeys.Control)!=0);
            else return;
            e.Handled=true;
        };
    }
    void Toggle(){
        if(menu.IsVisible){menu.Hide();return;}
        menu.Width=Math.Min(640,SystemParameters.PrimaryScreenWidth-24);
        menu.Height=Math.Min(550,dock.Top-28);
        menu.Left=(SystemParameters.PrimaryScreenWidth-menu.Width)/2;
        menu.Top=dock.Top-menu.Height-9;
        menu.Show();Native.SetForegroundWindow(new WindowInteropHelper(menu).Handle);menu.Activate();Choose(0);
    }
    void AddButton(FrameworkElement icon,string name,Action click,bool running,bool active,Slot slot=null){
        var grid=new Grid{Width=iconSize+gap,Height=iconSize+22};
        grid.Children.Add(icon);
        if(running)grid.Children.Add(new Border{Background=active?Brushes.Wheat:Shade(135),Width=active?16:6,Height=3,
            CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,2)});
        var box=ActionBox(grid,click,name);
        if(active){box.Background=Shade(16);box.MouseLeave+=(s,e)=>box.Background=Shade(16);}
        if(slot!=null)WireSlot(box,slot,click);
        strip.Children.Add(box);
    }
    List<Item> WindowsList(){
        var result=new List<Item>();
        Native.EnumWindows((h,p)=>{
            int pid,cloaked;
            Native.GetWindowThreadProcessId(h,out pid);
            if(pid==own || !Native.IsWindowVisible(h) || (Native.GetWindowLong(h,-20)&0x80)!=0 ||
                Native.GetWindow(h,4)!=IntPtr.Zero || (Native.DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0))return true;
            var buf=new StringBuilder(512);
            if(Native.GetWindowText(h,buf,512)==0 || buf.ToString()=="Program Manager")return true;
            string proc="";
            try{using(var process=Process.GetProcessById(pid)) proc=process.ProcessName;}catch{}
            result.Add(new Item{Handle=h,Name=buf.ToString(),Id=proc});
            return true;
        },IntPtr.Zero);
        return result.OrderBy(a=>a.Handle.ToInt64()).ToList();
    }
    void RefreshDock(){
        if(pressed!=null || popupOpen)return;
        var fg=Native.GetForegroundWindow();
        int pid;Native.GetWindowThreadProcessId(fg,out pid);
        if(pid!=own || (browser!=null && new WindowInteropHelper(browser).Handle==fg))foreground=fg;
        var windows=WindowsList();
        if(browser!=null)windows.Add(new Item{Handle=new WindowInteropHelper(browser).Handle,Name="AeroFiles",Id=filesApp.Id});
        string key=foreground+"|"+SystemParameters.PrimaryScreenWidth+"|"+SystemParameters.PrimaryScreenHeight+"|"+
            String.Join("|",windows.Select(a=>a.Handle+":"+a.Name));
        if(key==signature)return;
        signature=key;
        strip.Children.Clear();
        var logo=new UniformGridLogo{Width=iconSize+1,Height=iconSize+1};
        AddButton(logo,"Apps   Ctrl + Alt + Space",Toggle,false,false);
        visibleSlots=Arrange(windows);
        foreach(var slot in visibleSlots){
            var a=slot.Window??slot.App;
            var h=a.Handle;
            if(h!=IntPtr.Zero && slot.App==null)a.Image=Native.WindowIcon(h);
            AddButton(Picture(slot.App??a,iconSize),a.Name,()=>{
                if(h==IntPtr.Zero){Open(a);return;}
                if(foreground==h && !Native.IsIconic(h)){Native.ShowWindow(h,6);return;}
                if(Native.IsIconic(h))Native.ShowWindow(h,9);
                Native.SetForegroundWindow(h);
            },h!=IntPtr.Zero,h!=IntPtr.Zero && h==foreground,slot);
        }
        dock.Height=iconSize+24;
        dock.Width=Math.Min(SystemParameters.PrimaryScreenWidth,strip.Children.Count*(iconSize+gap)+14);
        dock.Left=(SystemParameters.PrimaryScreenWidth-dock.Width)/2;
        dock.Top=SystemParameters.PrimaryScreenHeight-dock.Height-(preview?60:0);
    }
    class UniformGridLogo : System.Windows.Controls.Primitives.UniformGrid {
        internal UniformGridLogo(){
            Rows=Columns=2;Width=Height=25;
            foreach(string c in new[]{"#67DDFF","#38C0FA","#25ACF6","#1685EE"})
                Children.Add(new Border{Background=(Brush)new BrushConverter().ConvertFromString(c),Margin=new Thickness(.55)});
        }
    }
    void Begin(bool test){
        preview=test;Catalog();
        // Reuse the existing folder slot without writing to the user's pin file on startup.
        var folder=pins.FindIndex(a=>a.Id=="Microsoft.Windows.Explorer");
        if(folder>=0 && !explicitExplorer && !pins.Contains(filesApp))pins[folder]=filesApp;
        MakeMenu();
        var fit=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=strip};
        dock=Glass("AeroDock",new Border{Child=fit,Padding=new Thickness(7,1,7,1),Background=dockBrush});
        EnableDrops();dock.Height=48;dock.ShowActivated=false;
        dock.Closed+=(s,e)=>Shutdown();
        dock.MouseRightButtonUp+=(s,e)=>ShowPreferences();
        dock.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && pressed!=null){e.Handled=true;FinishDrag(false);}};
        RefreshDock();dock.Show();
        var handle=new WindowInteropHelper(dock).Handle;
        HwndSource.FromHwnd(handle).AddHook(delegate(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==Native.OpenFiles){handled=true;Dispatcher.BeginInvoke(new Action(()=>ShowFiles()));}
            if(msg==0x312 || msg==Native.ToggleLauncher){handled=true;Dispatcher.BeginInvoke(new Action(Toggle));}return IntPtr.Zero;
        });
        Native.RegisterHotKey(handle,1,0x4003,32);
        if(!test){
            if(!Native.IsWindowVisible(Native.Tray))throw new InvalidOperationException("The primary taskbar is already hidden.");
            Native.BindWindowsKey(handle);
            released=Native.HasTrayStrip(false);
            Process.Start(typeof(AeroDock).Assembly.Location,"--watch "+own+(released?" strip":""));
            hidden=true;Native.ShowWindow(Native.Tray,0);
        }
        UpdateVisibility();
        visibilityTimer.Tick+=(s,e)=>UpdateVisibility();
        visibilityTimer.Start();
        if(released)Native.SetTrayStrip(true);
        fileIndex.Start(test);
        if(!test && File.Exists(revealOption))EnableReveals(true);
        timer.Tick+=(s,e)=>{
            IndexTick();
            if(hidden && Native.IsWindowVisible(Native.Tray))Native.ShowWindow(Native.Tray,0);
            if(released)Native.SetTrayStrip(true);
            if(dock.IsVisible)RefreshDock();
        };
        timer.Start();
    }
    protected override void OnExit(ExitEventArgs e){
        EnableReveals(false);TransferQueue.Stop();Native.ReleaseWindowsKey();
        visibilityTimer.Stop();timer.Stop();if(hidden)Native.RestoreTray(released);fileIndex.Dispose();base.OnExit(e);
    }
    [STAThread] public static int Main(string[] args){
        Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Length>=2 && args[0]=="--shell-view")return ShellWindow.Run(args);
        if(args.Length>=2 && args[0]=="--watch"){Native.Recover(Int32.Parse(args[1]),args.Length==3 && args[2]=="strip");return 0;}
        string target=null;
        try{
            if(args.Length==1 && (args[0]=="--default-folders" || args[0]=="--restore-folders")){
                SetDefaults(args[0]=="--default-folders");
                if(args[0]=="--restore-folders")SetDefaults(false,true);
                return 0;
            }
            if(args.Length==1 && (args[0]=="--default-desktop" || args[0]=="--restore-desktop")){
                SetDefaults(args[0]=="--default-desktop",true);return 0;
            }
            if(args.Length==1 && args[0]=="--this-pc")target=pcTitle;
            if(args.Length==1 && args[0]=="--recycle-bin")target=binTitle;
            if(args.Length>=2 && (args[0]=="--select" || args[0]=="--reveal" || args[0]=="/select,"))target=SelectionMessage(args.Skip(1));
            if(args.Length==1 && args[0].StartsWith("/select,",StringComparison.OrdinalIgnoreCase))target=SelectionMessage(new[]{args[0].Substring(8)});
            if(args.Length==2 && args[0]=="--open-folder")target=FolderPath(args[1]);
        }catch(Exception){return 2;}
        bool first;
        using(var guard=new Mutex(true,@"Local\AeroDock.Main",out first)){
            if(!first)return target==null?0:ForwardFolder(target);
            var app=new AeroDock{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=(s,e)=>{
                app.ListenFolders();
                app.Begin(args.Contains("--preview"));
                if(target!=null)app.OpenLocation(target);
            };
            try{return app.Run();}
            catch(Exception ex){if(app.hidden)Native.RestoreTray(app.released);MessageBox.Show(ex.ToString(),"AeroDock");return 1;}
        }
    }
}
