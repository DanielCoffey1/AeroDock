using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

partial class AeroDock {
    readonly string pinFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pins.txt");
    readonly string appearanceFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"appearance.txt");
    readonly SolidColorBrush dockBrush=new SolidColorBrush();
    int iconSize=24, gap=20, darkness=55;
    bool showRunning=true;
    Window preferences;
    TextBlock status;
    StackPanel pinnedList, catalogList;
    TextBox searchBox;

    // Windows stores ordered taskbar entries in a version-dependent binary format.
    // Match existing local catalog IDs and shortcut names only. Never execute registry data.
    List<Item> WindowsPins(){
        var result=new List<Item>();
        var links=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
        try {
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if(Directory.Exists(path)){
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder=shell.NameSpace(path);
                foreach(string file in Directory.GetFiles(path,"*.lnk")){
                    string name=Path.GetFileNameWithoutExtension(file);
                    dynamic entry=folder.ParseName(Path.GetFileName(file));
                    string id=null;
                    try{id=entry.ExtendedProperty("System.AppUserModel.ID") as string;}catch{}
                    var app=apps.FirstOrDefault(a=>String.Equals(a.Id,id,StringComparison.OrdinalIgnoreCase))
                        ?? apps.FirstOrDefault(a=>String.Equals(a.Name,name,StringComparison.OrdinalIgnoreCase));
                    if(app==null)app=apps.FirstOrDefault(a=>a.Id==file);
                    if(app==null && entry!=null){
                        app=new Item{Name=name,Id=file,ShellItem=entry,Image=Native.Icon(file)};
                        apps.Add(app);
                    }
                    if(app!=null)links[Path.GetFileName(file)]=app;
                }
            }
        } catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        try{
            var data=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband",
                "Favorites",null) as byte[];
            for(int i=0;data!=null && i<=data.Length-5;){
                int n=BitConverter.ToInt32(data,i+1); i+=5;
                if(n<2 || n>data.Length-i)break;
                string text=Encoding.Unicode.GetString(data,i,n)+"\0"+Encoding.Unicode.GetString(data,i+1,n-1);
                var app=links.Where(pair=>text.IndexOf(pair.Key+"\0",StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderByDescending(pair=>pair.Key.Length).Select(pair=>pair.Value).FirstOrDefault();
                if(app==null)app=apps.FirstOrDefault(a=>a.Id.Length>5 && text.IndexOf(a.Id+"\0",StringComparison.OrdinalIgnoreCase)>=0);
                if(app!=null && !result.Contains(app))result.Add(app);
                i+=n;
            }
        }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}
        foreach(var a in links.Values)if(!result.Contains(a))result.Add(a);
        // Route the imported folder button before saving. A later explicit Windows Explorer pin stays native.
        return result.Select(a=>a.Id=="Microsoft.Windows.Explorer"?filesApp:a).Distinct().ToList();
    }
    void LoadPreferences(){
        try {
            if(File.Exists(appearanceFile)){
                var lines=File.ReadAllLines(appearanceFile);
                if(lines.Length==4){
                    int v;
                    if(int.TryParse(lines[0],out v) && v>=16 && v<=40)iconSize=v;
                    if(int.TryParse(lines[1],out v) && v>=8 && v<=32)gap=v;
                    if(int.TryParse(lines[2],out v) && v>=0 && v<=100)darkness=v;
                    showRunning=lines[3]!="0";
                }
            }
        }catch(IOException){}
        ApplyTint();
    }
    void ApplyTint(){dockBrush.Color=Color.FromArgb((byte)Math.Round(darkness*2.55),24,23,39);}
    bool SaveLines(string file,IEnumerable<string> lines){
        string tmp=file+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllLines(tmp,lines,Encoding.UTF8);
            if(File.Exists(file))File.Replace(tmp,file,null);
            else File.Move(tmp,file);
            if(status!=null)status.Text="Saved";
            return true;
        }catch(Exception ex){
            if(status!=null)status.Text="Could not save changes";
            MessageBox.Show(ex.Message,"AeroDock settings");return false;
        }
    }
    bool SavePins(){
        return SaveLines(pinFile,pins.Select(a=>a.PathShortcut?"path:"+a.Id:a.Id=="Microsoft.Windows.Explorer"?"native:explorer":a.LocalExe?"exe:"+a.Id:apps.Count(b=>b.Name==a.Name)>1 || a.Name.StartsWith("#")?a.Id:a.Name));
    }
    void Redraw(){signature=null;RefreshDock();}
    void SaveAppearance(){
        ApplyTint();Redraw();
        SaveLines(appearanceFile,new[]{iconSize.ToString(),gap.ToString(),darkness.ToString(),showRunning?"1":"0"});
    }
    void ChangePins(Action change){
        var before=pins.ToArray();
        change();
        if(!SavePins()){pins.Clear();pins.AddRange(before);}
        else{
            foreach(var item in before.Except(pins))ForgetShortcut(item);
            foreach(var item in pins.Except(before))RememberShortcut(item);
        }
        sessionOrder.Clear();Redraw();if(pinnedList!=null)RenderLists();
    }
    static SolidColorBrush Ink(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static TextBlock Heading(string title,int size){
        var text=Label(title,size);text.FontWeight=FontWeights.SemiBold;return text;
    }
    static Button Command(string title,string hint,Action run,bool accent=false){
        var b=new Button{Content=title,ToolTip=hint,Foreground=accent?Ink("#10232E"):Brushes.White,
            Background=accent?Ink("#C6B6FF"):Shade(21),BorderThickness=new Thickness(0),Height=30,FontSize=13,
            Padding=new Thickness(10,0,10,0),Margin=new Thickness(4,0,0,0),Cursor=Cursors.Hand};
        AutomationProperties.SetName(b,hint);
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        frame.AppendChild(presenter);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        Brush normal=b.Background;
        b.MouseEnter+=(s,e)=>b.Background=accent?Ink("#DFD4FF"):Shade(48);
        b.MouseLeave+=(s,e)=>b.Background=normal;
        b.IsEnabledChanged+=(s,e)=>b.Opacity=b.IsEnabled?1:.3;
        b.Click+=(s,e)=>run();return b;
    }
    static void Place(DockPanel parent,FrameworkElement child,Dock side){
        DockPanel.SetDock(child,side);parent.Children.Add(child);
    }
    void RenderLists(){
        pinnedList.Children.Clear();catalogList.Children.Clear();
        if(pins.Count==0)pinnedList.Children.Add(Label("Choose Pin beside an app to add it.",13));
        foreach(var a in pins.ToArray()){
            int i=pins.IndexOf(a);
            var row=new DockPanel{Height=44};
            Place(row,Command("Unpin","Unpin "+a.Name,()=>ChangePins(()=>pins.Remove(a))),Dock.Right);
            var down=Command("\u2193","Move "+a.Name+" down",()=>ChangePins(()=>{pins.Remove(a);pins.Insert(i+1,a);}));
            down.IsEnabled=i<pins.Count-1;Place(row,down,Dock.Right);
            var up=Command("\u2191","Move "+a.Name+" up",()=>ChangePins(()=>{pins.Remove(a);pins.Insert(i-1,a);}));
            up.IsEnabled=i>0;Place(row,up,Dock.Right);
            var icon=Picture(a,22);icon.Margin=new Thickness(2,0,10,0);row.Children.Add(icon);
            var label=Label(a.Name);label.ToolTip=a.Name;row.Children.Add(label);pinnedList.Children.Add(row);
        }
        foreach(var a in apps.Where(x=>x.Name.IndexOf(searchBox.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)){
            var row=new DockPanel{Height=44};
            bool saved=pins.Contains(a);
            var pin=Command(saved?"Pinned":"Pin",(saved?"Pinned ":"Pin ")+a.Name,()=>ChangePins(()=>pins.Add(a)),!saved);
            pin.IsEnabled=!saved;Place(row,pin,Dock.Right);
            var icon=Picture(a,22);icon.Margin=new Thickness(2,0,10,0);row.Children.Add(icon);
            var label=Label(a.Name);label.ToolTip=a.Name;row.Children.Add(label);catalogList.Children.Add(row);
        }
        if(catalogList.Children.Count==0)catalogList.Children.Add(Label("No matching apps",13));
    }
    void ImportPins(){
        var found=WindowsPins();
        if(found.Count==0){status.Text="No Windows pins found";return;}
        if(MessageBox.Show(preferences,"Replace AeroDock pins with these Windows apps?\n\n"+
            String.Join(", ",found.Select(a=>a.Name)),"Import Windows pins",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        ChangePins(()=>{pins.Clear();pins.AddRange(found);});
    }
    static Slider Setting(Panel host,string title,string unit,int min,int max,int value,Action<int> changed){
        var group=new StackPanel{Margin=new Thickness(0,0,18,0)};
        var caption=new DockPanel();
        var readout=Label(value+unit,13);readout.Foreground=Ink("#C6B6FF");
        Place(caption,readout,Dock.Right);caption.Children.Add(Label(title,13));group.Children.Add(caption);
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,
            Margin=new Thickness(0,9,0,0)};
        AutomationProperties.SetName(slider,title);
        slider.ValueChanged+=(s,e)=>{int v=(int)Math.Round(slider.Value);readout.Text=v+unit;changed(v);};
        group.Children.Add(slider);host.Children.Add(group);return slider;
    }
    void ShowPreferences(){
        menu.Hide();
        if(preferences!=null){preferences.Activate();return;}
        var root=new DockPanel{Background=Ink("#191B26")};
        var body=new DockPanel{Margin=new Thickness(26,20,26,22)};root.Children.Add(body);
        var top=new DockPanel{Margin=new Thickness(0,0,0,18)};
        Place(top,Command("Done","Close dock settings",()=>preferences.Close(),true),Dock.Right);
        var theme=Command("Desktop theme","Apply Twilight or restore the previous desktop",ShowThemeMenu);
        theme.IsEnabled=!preview;
        Place(top,theme,Dock.Right);
        status=Label("Changes save automatically",12);status.Foreground=Ink("#ADC0CD");status.Margin=new Thickness(8,0,14,0);
        Place(top,status,Dock.Right);var mark=Wordmark();Place(top,mark,Dock.Left);
        var heading=Caption("Settings",17,Muted);heading.Margin=new Thickness(10,0,0,0);top.Children.Add(heading);Place(body,top,Dock.Top);
        var appearance=new DockPanel();
        var head=new DockPanel{Margin=new Thickness(0,0,0,14)};
        var running=new CheckBox{Content="Show unpinned running apps",Foreground=Brushes.White,IsChecked=showRunning,
            VerticalAlignment=VerticalAlignment.Center,FontSize=13,VerticalContentAlignment=VerticalAlignment.Center};
        running.Click+=(s,e)=>{showRunning=running.IsChecked==true;SaveAppearance();};
        var sliders=new UniformGrid{Rows=1,Columns=3};
        var size=Setting(sliders,"Icon size"," px",16,40,iconSize,v=>{iconSize=v;SaveAppearance();});
        var space=Setting(sliders,"Spacing"," px",8,32,gap,v=>{gap=v;SaveAppearance();});
        var tint=Setting(sliders,"Background darkness","%",0,100,darkness,v=>{darkness=v;SaveAppearance();});
        Place(head,Command("Reset","Reset appearance",()=>{size.Value=24;space.Value=20;tint.Value=55;running.IsChecked=showRunning=true;SaveAppearance();}),Dock.Right);
        running.Margin=new Thickness(0,0,12,0);Place(head,running,Dock.Right);
        head.Children.Add(Heading("Appearance",16));Place(appearance,head,Dock.Top);appearance.Children.Add(sliders);
        Place(body,new Border{Child=appearance,Background=Shade(12),CornerRadius=new CornerRadius(14),
            Padding=new Thickness(18,12,12,16),Margin=new Thickness(0,0,0,16)},Dock.Top);
        var indexing=new DockPanel{Margin=new Thickness(4,0,4,12)};
        indexLabel=Label(fileIndex.Status,13);
        Place(indexing,Command("Rebuild index","Refresh all local file and folder names",()=>fileIndex.Rebuild()),Dock.Right);
        indexing.Children.Add(indexLabel);Place(body,indexing,Dock.Top);
        var folders=new CheckBox{Content="Open Windows folders and drives in AeroFiles by default",
            Margin=new Thickness(6,0,0,14),Foreground=Brushes.White,IsChecked=folderClasses.All(FolderDefault),
            IsEnabled=String.Equals(executable,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AeroDock","AeroDock.exe"),StringComparison.OrdinalIgnoreCase)};
        folders.Click+=(s,e)=>{
            try{SetDefaults(folders.IsChecked==true);}
            catch(Exception ex){MessageBox.Show(preferences,ex.Message,"Folder defaults");}
            folders.IsChecked=folderClasses.All(FolderDefault);Advertise();
        };
        Place(body,folders,Dock.Top);
        var desktopIcons=new CheckBox{Content="Open This PC and Recycle Bin in AeroFiles",
            Margin=new Thickness(6,0,0,14),Foreground=Brushes.White,IsChecked=desktopClasses.All(FolderDefault),IsEnabled=folders.IsEnabled};
        desktopIcons.Click+=(s,e)=>{
            try{SetDefaults(desktopIcons.IsChecked==true,true);}
            catch(Exception ex){MessageBox.Show(preferences,ex.Message,"Desktop icons");}
            desktopIcons.IsChecked=desktopClasses.All(FolderDefault);
        };
        Place(body,desktopIcons,Dock.Top);
        var reveals=new CheckBox{Content="Show selected files from new Explorer windows in AeroFiles",
            Margin=new Thickness(6,0,0,14),Foreground=Brushes.White,IsChecked=revealHook!=IntPtr.Zero,IsEnabled=folders.IsEnabled,
            ToolTip="Close the new Explorer window after confirming the same selection in AeroFiles."};
        reveals.Click+=(s,e)=>{
            try{
                bool enabled=reveals.IsChecked==true;
                EnableReveals(enabled);
                if(enabled && revealHook==IntPtr.Zero)throw new IOException("Windows could not enable Show in folder.");
                if(enabled)File.WriteAllText(revealOption,"1");else File.Delete(revealOption);
            }catch(Exception ex){EnableReveals(File.Exists(revealOption));MessageBox.Show(preferences,ex.Message,"Show in folder");}
            reveals.IsChecked=revealHook!=IntPtr.Zero;
        };
        Place(body,reveals,Dock.Top);
        var redirect=new CheckBox{Content="Also redirect new Explorer windows showing local folders",
            Margin=new Thickness(23,0,0,14),Foreground=Brushes.White,IsChecked=redirectFolders,
            IsEnabled=folders.IsChecked==true && reveals.IsChecked==true,
            ToolTip="Only newly opened, untouched local folders transfer. Use Open in Windows Explorer to bypass."};
        RoutedEventHandler syncRedirect=(s,e)=>redirect.IsEnabled=folders.IsChecked==true && reveals.IsChecked==true;
        folders.Click+=syncRedirect;reveals.Click+=syncRedirect;
        redirect.Click+=(s,e)=>{
            try{
                if(redirect.IsChecked==true)File.WriteAllText(redirectOption,"1");else File.Delete(redirectOption);
                redirectFolders=redirect.IsChecked==true;
            }catch(Exception ex){redirect.IsChecked=redirectFolders;MessageBox.Show(preferences,ex.Message,"Explorer folders");}
        };
        Place(body,redirect,Dock.Top);
        var dialogs=new CheckBox{Content="Use AeroFiles for compatible Open, Save As and folder dialogs",
            Margin=new Thickness(6,0,0,14),Foreground=Brushes.White,IsChecked=dialogsEnabled,IsEnabled=folders.IsEnabled,
            ToolTip="Browse in AeroFiles, then confirm in your app. Choose Use original dialog to go back."};
        dialogs.Click+=(s,e)=>{
            try{
                bool enabled=dialogs.IsChecked==true;
                EnableDialogs(enabled);
                if(enabled)File.WriteAllText(dialogsOption,"1");else File.Delete(dialogsOption);
            }catch(Exception ex){EnableDialogs(File.Exists(dialogsOption));MessageBox.Show(preferences,ex.Message,"AeroFiles dialogs");}
            dialogs.IsChecked=dialogsEnabled;
        };
        var pickerRow=new DockPanel();
        var help=Caption(dialogHotkey?"Ctrl+Alt+O   Browse manually":"Ctrl+Alt+O unavailable",12,Muted);
        help.Margin=new Thickness(6,0,6,14);
        help.ToolTip="With a custom dialog, choose Copy path and paste it into the app.";
        Place(pickerRow,help,Dock.Right);
        pickerRow.Children.Add(dialogs);Place(body,pickerRow,Dock.Top);
        var columns=new UniformGrid{Rows=1,Columns=2};body.Children.Add(columns);
        pinnedList=new StackPanel();catalogList=new StackPanel();
        searchBox=new TextBox{Background=Shade(18),BorderThickness=new Thickness(0),Foreground=Brushes.White,CaretBrush=Brushes.White,
            VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,0,8,0),Height=30,FontSize=14};
        AutomationProperties.SetName(searchBox,"Search installed apps");
        foreach(bool left in new[]{true,false}){
            var col=new DockPanel();
            var title=new DockPanel{Height=36,Margin=new Thickness(0,0,0,10)};
            if(left){
                Place(title,Command("Import Windows pins","Import Windows pins",ImportPins),Dock.Right);
                title.Children.Add(Heading("Pinned apps",16));
            }else{
                var caption=Heading("Find apps",16);caption.Margin=new Thickness(0,0,12,0);
                title.Children.Add(caption);title.Children.Add(searchBox);
            }
            Place(col,title,Dock.Top);
            (left?pinnedList:catalogList).Margin=new Thickness(0,0,7,0);
            var list=new ScrollViewer{Content=left?pinnedList:catalogList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            col.Children.Add(list);
            if(!left)searchBox.TextChanged+=(s,e)=>{RenderLists();list.ScrollToTop();};
            columns.Children.Add(new Border{Child=col,Background=Shade(12),Padding=new Thickness(15,12,14,12),
                CornerRadius=new CornerRadius(14),Margin=left?new Thickness(0,0,7,0):new Thickness(7,0,0,0)});
        }
        preferences=Glass("AeroDock Settings",root);
        CheckApps();
        preferences.Width=Math.Min(850,SystemParameters.PrimaryScreenWidth-16);
        preferences.Height=Math.Min(742,dock.Top-30);
        preferences.Left=(SystemParameters.PrimaryScreenWidth-preferences.Width)/2;
        preferences.Top=Math.Max(0,(dock.Top-preferences.Height)/2);
        top.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)preferences.DragMove();};
        preferences.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;preferences.Close();}
            else if(e.Key==Key.F5){e.Handled=true;CheckApps(true);}
        };
        preferences.Closed+=(s,e)=>{preferences=null;indexLabel=null;status=null;pinnedList=null;catalogList=null;searchBox=null;};
        RenderLists();preferences.Show();preferences.Activate();searchBox.Focus();
    }
}
