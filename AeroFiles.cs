using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class AeroDock {
    readonly Item filesApp=new Item{Name="AeroFiles",Id="AeroDock.Files"};
    Browser browser;
    void ShowFiles(string path=null,string select=null,string[] targets=null,Action ready=null){
        menu.Hide();
        if(browser==null){
            browser=new Browser(fileIndex);
            browser.Closed+=(s,e)=>{browser=null;Advertise();signature=null;};
            browser.Show();
        }
        if(browser.WindowState==WindowState.Minimized)browser.WindowState=WindowState.Normal;
        browser.Activate();Native.SetForegroundWindow(new WindowInteropHelper(browser).Handle);
        if(targets!=null){
            var other=browser.Active==browser.LeftPane?browser.RightPane:browser.LeftPane;
            if(other!=null && !browser.Active.HasLocation(path) && other.HasLocation(path))browser.ActivatePane(other);
            browser.Active.ExternalLocation(path,targets,ready);
        }else if(path!=null || browser.Active.Current==null)browser.Active.Visit(path??Pane.Home,select);
        signature=null;
    }
    sealed class Browser : Window {
        readonly Grid layout=new Grid();
        readonly Button split;
        internal Pane Active,LeftPane,RightPane;
        readonly NameIndex index;
        internal Browser(NameIndex names){
            index=names;Title="AeroFiles";Background=Ink("#141A22");FontFamily=new FontFamily("Segoe UI");
            Width=Math.Min(1180,SystemParameters.WorkArea.Width*.92);Height=Math.Min(750,SystemParameters.WorkArea.Height*.88);
            MinWidth=820;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            SourceInitialized+=(s,e)=>{int dark=1;Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);};
            var root=new DockPanel();Content=root;
            var top=new DockPanel{Margin=new Thickness(18,12,18,0)};
            Place(top,Heading("AeroFiles",20),Dock.Left);
            split=Command("Split view","Toggle split view   F3",ToggleSplit,true);Place(top,split,Dock.Right);
            Place(top,Command("Preview","Quick preview   Space",()=>{if(!Active.SpecialPage)Active.PreviewFile();}),Dock.Right);
            Place(top,Command("Details pane","Show selection details   Alt+Shift+D",()=>{if(!Active.SpecialPage)Active.ShowInformation();}),Dock.Right);
            Place(top,TransferQueue.ButtonFor(this),Dock.Right);
            var hint=Label("Space to preview   •   F3 to split",12);hint.Foreground=Ink("#A1B8CD");
            hint.Margin=new Thickness(22,0,0,0);top.Children.Add(hint);Place(root,top,Dock.Top);
            root.Children.Add(layout);
            layout.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=385});
            layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            LeftPane=Active=MakePane(0);
            var divider=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ink("#34485D"),
                ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
            Grid.SetColumn(divider,1);layout.Children.Add(divider);
            Activated+=(s,e)=>{LeftPane.Drives();if(RightPane!=null)RightPane.Drives();};
            Closed+=(s,e)=>{LeftPane.StopPane();if(RightPane!=null)RightPane.StopPane();};
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.F3){e.Handled=true;ToggleSplit();}
                else if(e.Key==Key.F6 && RightPane!=null){e.Handled=true;ActivatePane(Active==LeftPane?RightPane:LeftPane);Active.FocusList();}
                else if(!Active.IsKeyboardFocusWithin && e.Key!=Key.Enter)Active.Keys(s,e);
            };
            Loaded+=(s,e)=>Active.FocusList();
        }
        Pane MakePane(int column){
            var p=new Pane(this,index,column/2);
            Grid.SetColumn(p,column);layout.Children.Add(p);
            p.PreviewMouseDown+=(s,e)=>ActivatePane(p);
            p.GotKeyboardFocus+=(s,e)=>ActivatePane(p);
            return p;
        }
        internal void ActivatePane(Pane pane){
            if(Active!=pane){Active=pane;((AeroDock)Application.Current).Advertise();}
            LeftPane.Mark(RightPane!=null,Active==LeftPane);
            if(RightPane!=null)RightPane.Mark(true,Active==RightPane);
        }
        internal void ToggleSplit(){
            if(RightPane!=null){RemovePane(RightPane);return;}
            RightPane=MakePane(2);
            layout.ColumnDefinitions[1].Width=new GridLength(5);
            layout.ColumnDefinitions[2].MinWidth=385;
            layout.ColumnDefinitions[2].Width=new GridLength(1,GridUnitType.Star);
            RightPane.Visit(LeftPane.Current.Path);
            split.Content="Single view";ActivatePane(RightPane);RightPane.FocusList();
        }
        internal void RemovePane(Pane pane){
            if(RightPane==null){Close();return;}
            pane.StopPane();layout.Children.Remove(pane);
            if(pane==LeftPane){LeftPane=RightPane;Grid.SetColumn(LeftPane,0);}
            RightPane=null;
            layout.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
            layout.ColumnDefinitions[2].MinWidth=0;
            layout.ColumnDefinitions[1].Width=layout.ColumnDefinitions[2].Width=new GridLength(0);
            split.Content="Split view";ActivatePane(LeftPane);LeftPane.FocusList();
        }
    }
    sealed partial class Pane : UserControl {
        readonly Browser host;
        ScrollViewer sidebar;
        internal void FocusList(){if(InPc)pcView.Focus();else if(InBin)binList.Focus();else Listing.Focus();}
        internal void Mark(bool dual,bool active){
            sidebar.Visibility=dual?Visibility.Collapsed:Visibility.Visible;
            BorderThickness=new Thickness(0,2,0,0);BorderBrush=dual && active?Ink("#85D7FF"):Brushes.Transparent;
        }
        void Fit(){
            bool compact=ActualWidth<850 || inspector.Visibility==Visibility.Visible && ActualWidth<1050;
            grid.Columns[2].Visibility=ActualWidth<545 && !Searching?Visibility.Collapsed:Visibility.Visible;
            grid.Columns[3].Visibility=compact || Searching?Visibility.Collapsed:Visibility.Visible;
            grid.Columns[4].Visibility=ActualWidth<525 || Searching?Visibility.Collapsed:Visibility.Visible;
            search.Width=ActualWidth<480?88:ActualWidth<670?120:178;
            grid.Columns[5].Visibility=Current!=null && !Searching && InCloud(Current.Path) && !compact?Visibility.Visible:Visibility.Collapsed;
            SizeColumns();
        }
        void SizeColumns(){
            if(grid.ActualWidth<=0)return;
            double available=grid.ActualWidth-78;
            if(grid.Columns[5].Visibility==Visibility.Visible)available-=118;
            if(grid.Columns[3].Visibility==Visibility.Visible)available-=162;
            if(grid.Columns[4].Visibility==Visibility.Visible)available-=98;
            double secondary=grid.Columns[2].Visibility==Visibility.Visible?Math.Max(85,Math.Floor(available*(Searching?.48:.34))):0;
            grid.Columns[1].Width=new DataGridLength(Math.Max(128,available-secondary));
            if(secondary>0)grid.Columns[2].Width=new DataGridLength(secondary);
        }

        internal static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        internal sealed class Page {
            internal string Path,Term="";
            internal int SearchView=-1;
            internal Stack<string> Back=new Stack<string>(),Forward=new Stack<string>();
        }
        internal sealed class Row {
            public string Full{get;set;}
            public string Name{get;set;}
            public bool Folder{get;set;}
            public FrameworkElement Glyph{get{return Thumbnail(this);}}
            public string Location{get;set;}
            public string CloudState{get;set;}
            public DateTime? Modified{get;set;}
            public long? Bytes{get;set;}
            public string SizeText{get{
                if(!Bytes.HasValue)return "";
                double value=Bytes.Value;
                string[] units={"B","KB","MB","GB","TB","PB"};
                int i=0;while(value>=1024 && i<5){value/=1024;i++;}
                return value.ToString("0.#")+" "+units[i];
            }}
        }
        internal Page Current;
        readonly NameIndex names;
        readonly List<Page> pages=new List<Page>();
        readonly StackPanel tabs=new StackPanel{Orientation=Orientation.Horizontal},side=new StackPanel();
        readonly TextBox address=Field("Folder path   •   Ctrl+L"),search=Field("Search all drives   •   Ctrl+F");
        readonly DataGrid grid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,
            CanUserReorderColumns=false,CanUserResizeRows=false,HeadersVisibility=DataGridHeadersVisibility.Column,
            EnableRowVirtualization=true,RowHeight=46,GridLinesVisibility=DataGridGridLinesVisibility.None,
            BorderThickness=new Thickness(0),Foreground=Brushes.White,Background=Ink("#191F28"),RowBackground=Ink("#191F28"),
            AlternatingRowBackground=Ink("#1D2430"),FontSize=14,SelectionUnit=DataGridSelectionUnit.FullRow};
        readonly TextBlock status=Label("",12);
        readonly DispatcherTimer changes=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
        FileSystemWatcher watcher;
        CancellationTokenSource loading;
        bool switching,closed,busy;
        volatile bool stale;
        int revision;

        Button back,next,filterControl;
        static TextBox Field(string hint){
            var box=new TextBox{ToolTip=hint,Padding=new Thickness(10,0,6,0),Height=34,
                Background=Ink("#283342"),BorderThickness=new Thickness(0),Foreground=Brushes.White,
                CaretBrush=Brushes.White,VerticalContentAlignment=VerticalAlignment.Center,FontSize=14};
            System.Windows.Automation.AutomationProperties.SetName(box,hint);return box;
        }
        static StackPanel Bar(){return new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};}
        static void Add(Panel panel,string label,string hint,Action run,bool accent=false){
            panel.Children.Add(Command(label,hint,run,accent));
        }
        static Style TextStyle(Brush color,string font=null){
            var style=new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty,color));
            style.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center));
            style.Setters.Add(new Setter(TextBlock.MarginProperty,new Thickness(font==null?8:4,0,0,0)));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
            if(font!=null)style.Setters.Add(new Setter(TextBlock.FontFamilyProperty,new FontFamily(font)));
            return style;
        }
        void Column(string caption,string property,double width,string sort=null){
            var binding=new Binding(property){Mode=BindingMode.OneWay};
            if(property=="Glyph"){
                var icon=new FrameworkElementFactory(typeof(ContentPresenter));
                icon.SetBinding(ContentPresenter.ContentProperty,binding);
                grid.Columns.Add(new DataGridTemplateColumn{Width=width,CellTemplate=new DataTemplate{VisualTree=icon}});
                return;
            }
            if(property=="Modified")binding.StringFormat="g";
            grid.Columns.Add(new DataGridTextColumn{Header=caption,Binding=binding,SortMemberPath=sort??property,
                Width=width<0?new DataGridLength(160):new DataGridLength(width),
                ElementStyle=TextStyle(property=="Name"?Brushes.White:Ink("#C1CDDC"))});
        }
        internal Pane(Browser owner,NameIndex index,int number){
            host=owner;names=index;Focusable=false;
            var body=new DockPanel{Margin=new Thickness(16,14,16,10)};Content=body;
            var top=new DockPanel{Margin=new Thickness(0,0,0,12)};
            var locations=Command("Home","Home • right-click for locations",()=>Visit(Home));
            locations.ContextMenu=new ContextMenu();
            locations.ContextMenuOpening+=(s,e)=>{
                locations.ContextMenu.Items.Clear();
                foreach(var link in side.Children.OfType<Button>()){
                    string target=link.ToolTip as string;
                    if(!Path.IsPathRooted(target))continue;
                    var option=new MenuItem{Header=target};
                    option.Click+=(sender,args)=>Visit(target);locations.ContextMenu.Items.Add(option);
                }
            };
            Place(top,locations,Dock.Left);SetupViews(top,number);
            Place(top,Command("+","New tab   Ctrl+T",()=>NewPage(Home)),Dock.Right);
            top.Children.Add(new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=50});Place(body,top,Dock.Top);
            var nav=new DockPanel{Margin=new Thickness(0,0,0,12)};
            Place(nav,back=Command("←","Back",()=>History(false)),Dock.Left);
            Place(nav,next=Command("→","Forward",()=>History(true)),Dock.Left);
            Place(nav,Command("↑","Parent folder   Alt+Up",Up),Dock.Left);
            Place(nav,Command("↻","Refresh   F5",()=>LoadRows()),Dock.Left);
            search.Width=235;search.Margin=new Thickness(12,0,0,0);
            var find=new Grid();find.Children.Add(search);
            var prompt=Label("Search",13);prompt.Margin=new Thickness(24,0,0,0);
            prompt.Opacity=.65;prompt.IsHitTestVisible=false;find.Children.Add(prompt);Place(nav,filterControl=SearchOptions(),Dock.Right);Place(nav,find,Dock.Right);
            nav.Children.Add(NavigationBar());Place(body,nav,Dock.Top);
            status.Foreground=Ink("#AFC5DA");status.Margin=new Thickness(6,10,0,2);var foot=new DockPanel();selectionInfo.Margin=new Thickness(6,10,6,2);selectionInfo.Foreground=Ink("#85D7FF");
            Place(foot,selectionInfo,Dock.Right);foot.Children.Add(status);Place(body,foot,Dock.Bottom);
            Place(body,sidebar=new ScrollViewer{Content=side,Width=166,Margin=new Thickness(0,0,12,0),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Dock.Left);
            var tools=new WrapPanel{Margin=new Thickness(0,0,0,9)};Place(body,tools,Dock.Top);
            Add(tools,"+ Folder","New folder   Ctrl+Shift+N",()=>Edit(true),true);
            Add(tools,"+ Text","New text document",NewTextDocument);
            Add(tools,"Cut","Cut   Ctrl+X",()=>Copy(true));Add(tools,"Copy","Copy   Ctrl+C",()=>Copy(false));
            Add(tools,"Paste","Paste   Ctrl+V",Paste);Add(tools,"Rename","Rename   F2",()=>Edit(false));
            var bulk=Command("Bulk rename","Rename selected items together   F2",BatchRename,true);
            bulk.Visibility=Visibility.Collapsed;tools.Children.Add(bulk);
            SelectionChangedEventHandler bulkChanged=(s,e)=>bulk.Visibility=Selection.Count>1?Visibility.Visible:Visibility.Collapsed;
            grid.SelectionChanged+=bulkChanged;tiles.SelectionChanged+=bulkChanged;
            Add(tools,"Delete","Delete selected items",Delete);
            Add(tools,"Explorer","Open in Windows File Explorer",Explorer);
            var extract=Command("Extract ZIP","Extract all to a new folder",Extract,true);
            tools.Children.Add(extract);
            extract.Visibility=Visibility.Collapsed;
            SelectionChangedEventHandler changed=(s,e)=>extract.Visibility=Selection.Count==1 && Zip(One)?Visibility.Visible:Visibility.Collapsed;
            grid.SelectionChanged+=changed;tiles.SelectionChanged+=changed;
            var header=new Style(typeof(DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#263142")));
            header.Setters.Add(new Setter(Control.ForegroundProperty,Ink("#BDD4EB")));
            header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,8,0,8)));
            grid.ColumnHeaderStyle=header;
            Column("","Glyph",54);Column("Name","Name",-1.3);Column("Type","Location",-1);
            Column("Modified","Modified",162);Column("Size","Size",98,"Bytes");Column("Availability","CloudState",118);grid.Columns[5].Visibility=Visibility.Collapsed;
            grid.Resources[SystemColors.HighlightBrushKey]=Ink("#305577");
            grid.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Ink("#32455A");
            VirtualizingPanel.SetVirtualizationMode(grid,VirtualizationMode.Recycling);
            grid.SizeChanged+=(s,e)=>{if(Current!=null)SizeColumns();};
            WireDrag();
            surface.AllowDrop=true;
            surface.DragOver+=(s,e)=>{e.Handled=true;e.Effects=DropFolder(e)==null?DragDropEffects.None:DragDropEffects.Copy;};
            surface.Drop+=FileDrop;
            grid.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow)Launch();};
            grid.PreviewMouseRightButtonDown+=(s,e)=>{
                var row=ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) as DataGridRow;
                if(row!=null && !row.IsSelected)grid.SelectedItem=row.Item;
            };
            var menu=new ContextMenu();grid.ContextMenu=menu;
            Action<string,Action> action=(label,run)=>{var m=new MenuItem{Header=label};m.Click+=(s,e)=>run();menu.Items.Add(m);};
            var pack=new MenuItem{Header="Compress to ZIP…"};pack.Click+=(s,e)=>Compress();menu.Items.Add(pack);
            var browseArchive=new MenuItem{Header="Browse archive…"};browseArchive.Click+=(s,e)=>BrowseArchive(One);menu.Items.Add(browseArchive);
            var unpack=new MenuItem{Header="Extract ZIP…"};unpack.Click+=(s,e)=>Extract();menu.Items.Add(unpack);
            var pin=new MenuItem{Header="Pin to Quick Access"};pin.Click+=(s,e)=>{if(One!=null && One.Folder)PinFolder(One.Full);};menu.Items.Add(pin);
            menu.Opened+=(s,e)=>{
                browseArchive.Visibility=Selection.Count==1 && IsArchive(One)?Visibility.Visible:Visibility.Collapsed;
                pack.IsEnabled=!busy && Selection.Count>0;
                unpack.Visibility=Selection.Count==1 && Zip(One)?Visibility.Visible:Visibility.Collapsed;
                pin.Visibility=Selection.Count==1 && One!=null && One.Folder?Visibility.Visible:Visibility.Collapsed;
            };
            action("Quick preview",PreviewFile);
            action("Open",Launch);action("Open folder in new tab",()=>{if(One!=null && One.Folder)NewPage(One.Full);});
            action("Show containing folder",()=>{
                var paths=Selected();
                if(paths.Length==0)return;
                if(paths.Any(p=>!pathsEqual.Equals(Path.GetDirectoryName(p),Path.GetDirectoryName(paths[0])))){
                    status.Text="Choose items from one folder.";return;
                }
                ((AeroDock)Application.Current).RevealItems(paths);
            });
            action("Cut",()=>Copy(true));action("Copy",()=>Copy(false));action("Paste",Paste);
            var rename=new MenuItem{Header="Rename"};rename.Click+=(s,e)=>Edit(false);menu.Items.Add(rename);
            menu.Opened+=(s,e)=>rename.Header=Selection.Count>1?"Bulk rename…":"Rename";
            action("Delete",Delete);action("Open in Windows File Explorer",Explorer);
            AddMoreActions(menu);NativeTools(menu);
            tiles.ContextMenu=menu;
            WorkspaceOptions();inspector.Content=information;Place(body,inspector,Dock.Right);
            surface.Children.Add(grid);surface.Children.Add(tiles);var views=new Grid();views.Children.Add(surface);body.Children.Add(views);
            ordinary=new FrameworkElement[]{nav,tools,foot,viewButton,surface};
            SetView(5,false);
            address.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Visit(Environment.ExpandEnvironmentVariables(address.Text.Trim().Trim('"')));e.Handled=true;}};
            search.TextChanged+=(s,e)=>{prompt.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                if(!switching && Current!=null){Current.Term=search.Text;LoadRows(null,true);}};
            PreviewKeyDown+=Keys;
            changes.Tick+=(s,e)=>{
                if(Current==null || loading!=null || busy)return;
                if(Searching?!searchTree && !searchContents && revision!=names.Version:stale)LoadRows(null,false,true);
            };
            changes.Start();Sidebar();Drives();SizeChanged+=(s,e)=>{if(Current!=null)Fit();};
        }
        internal void StopPane(){closed=true;changes.Stop();Cancel();Unwatch();
        }
        internal void Drives(){RefreshDrives();DiscoverCloud();}
        void Sidebar(){
            side.Children.Clear();
            Action<string> section=title=>{var t=Label(title,11);t.Foreground=Ink("#8EB3CD");t.Margin=new Thickness(12,12,0,7);side.Children.Add(t);};
            Action<string,string> link=(name,path)=>{
                if(String.IsNullOrEmpty(path))return;
                var button=Command(name,path,()=>Visit(path));
                var line=new StackPanel{Orientation=Orientation.Horizontal,Width=125};
                var icon=Symbol(name.Length==3?"\uEDA2":name=="Home"?"\uE80F":name=="Downloads"?"\uE896":name=="Documents"?"\uE8A5":name=="Pictures"?"\uE91B":name=="Music"?"\uE8D6":name=="Videos"?"\uE8B2":name=="Desktop"?"\uE7F4":"\uE8B7",15);
                icon.Margin=new Thickness(0,0,12,0);line.Children.Add(icon);var caption=Label(name,13);caption.MaxWidth=96;line.Children.Add(caption);button.Content=line;button.Margin=new Thickness(0,2,0,2);
                var bg=Current!=null && Current.Path==path?Ink("#31506A"):Shade(10);button.Background=bg;
                button.MouseLeave+=(s,e)=>button.Background=bg;
                side.Children.Add(button);
            };
            section("QUICK ACCESS");
            if(favorites==null)favorites=ReadFavorites();
            foreach(var favorite in favorites){
                link(favorite.Name,favorite.Target);
                FavoriteMenu((Button)side.Children[side.Children.Count-1],favorite);
            }
            var add=Command("+ Add folder","Add a Quick Access folder",()=>EditFavorite(null));
            add.Margin=new Thickness(0,5,0,4);side.Children.Add(add);
            if(cloudRoots.Length!=0){
                section("CLOUD");
                foreach(var root in cloudRoots)link(FolderTitle(root),root);
            }
            section("DRIVES");
            var devices=Command("This PC","View folders and drives in AeroFiles",OpenPc,InPc);
            devices.Margin=new Thickness(0,2,0,4);side.Children.Add(devices);DriveLinks();
        }
        internal void NewPage(string path){
            var p=new Page{Path=path};pages.Add(p);Switch(p);
        }
        void Switch(Page page){
            Current=page;switching=true;search.Text=page.Term;switching=false;LoadRows();
        }
        void ClosePage(Page p){
            int i=pages.IndexOf(p);if(i<0)return;pages.Remove(p);recentlyClosed.Add(p);if(recentlyClosed.Count>20)recentlyClosed.RemoveAt(0);
            if(pages.Count==0){host.RemovePane(this);return;}
            if(p==Current)Switch(pages[Math.Min(i,pages.Count-1)]);else Tabs();
        }
        void Tabs(){
            tabs.Children.Clear();
            foreach(var p in pages){
                var b=Command(Path.GetFileName(p.Path)??"",p.Path,()=>Switch(p),p==Current);
                if(p.Path.Length==3)b.Content=p.Path;
                else if(b.Content.ToString().Length>18)b.Content=b.Content.ToString().Substring(0,17)+"…";
                b.MaxWidth=166;TabOptions(b,p);tabs.Children.Add(b);
                Add(tabs,"×","Close tab   Ctrl+W",()=>ClosePage(p));
                if(p==Current)b.Dispatcher.BeginInvoke(new Action(()=>b.BringIntoView()));
            }
            back.Opacity=Current.Back.Count==0?.45:1;next.Opacity=Current.Forward.Count==0?.45:1;
        }
        internal void Visit(string path,string select=null){
            try{
                if(String.IsNullOrWhiteSpace(path))return;
                if(path==pcTitle){OpenPc();return;}
                if(path==BinPath){OpenBin();return;}
                if(SpecialPage){NewPage(Path.GetFullPath(path));return;}
                
                if(!Path.IsPathRooted(path) && Current!=null)path=Path.Combine(Current.Path,path);
                path=Path.GetFullPath(path);
                if(path.Length>3)path=path.TrimEnd('\\');
                if(Current==null){Current=new Page();pages.Add(Current);Navigate(path,select);return;}
                if(Current.Path!=path){Current.Back.Push(Current.Path);Current.Forward.Clear();}
                Navigate(path,select);
            }catch(Exception ex){status.Text=ex.Message;}
        }
        void Navigate(string path,string select=null){
            Current.Path=path;Current.Term="";switching=true;search.Clear();switching=false;LoadRows(select);
        }
        void History(bool forward){
            var from=forward?Current.Forward:Current.Back;
            if(from.Count==0)return;
            (forward?Current.Back:Current.Forward).Push(Current.Path);Navigate(from.Pop());
        }
        void Up(){
            var parent=Path.GetDirectoryName(Current.Path);
            if(parent!=null)Visit(parent,Current.Path);
        }
        bool Searching{get{return Current.Term.Trim().Length>0;}}
        void Cancel(){if(loading!=null)loading.Cancel();}
        void Unwatch(){if(watcher!=null){watcher.Dispose();watcher=null;}}
        void Watch(string path){
            try{
                watcher=new FileSystemWatcher(path);
                watcher.Created+=(s,e)=>stale=true;watcher.Renamed+=(s,e)=>stale=true;
                watcher.Deleted+=(s,e)=>stale=true;watcher.Changed+=(s,e)=>stale=true;
                watcher.Error+=(s,e)=>stale=true;watcher.EnableRaisingEvents=true;
            }catch(Exception){Unwatch();}
        }
        static List<Row> ReadFolder(string path,CancellationToken token,bool includeHidden=true,HashSet<string> wanted=null){
            var result=new List<Row>();
            foreach(var file in new DirectoryInfo(path).EnumerateFileSystemInfos()){
                token.ThrowIfCancellationRequested();
                try{
                    if(((file.Attributes&FileAttributes.System)!=0 || (!includeHidden && (file.Attributes&FileAttributes.Hidden)!=0))
                        && (wanted==null || !wanted.Contains(file.FullName)))continue;
                    bool folder=file is DirectoryInfo;
                    string ext=file.Extension.TrimStart('.').ToUpperInvariant();
                    result.Add(new Row{Full=file.FullName,Name=file.Name,Folder=folder,CloudState=Availability(file.Attributes),
                        Location=folder?"Folder":ext.Length==0?"File":ext+" file",Modified=file.LastWriteTime,
                        Bytes=folder?(long?)null:((FileInfo)file).Length});
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return result.OrderByDescending(r=>r.Folder).ThenBy(r=>r.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        async void LoadRows(string select=null,bool typing=false,bool refresh=false,string[] targets=null,Action ready=null){
            Cancel();Unwatch();stale=false;
            if(host.Active==this && !refresh && (!typing || search.Text.Length<=1))((AeroDock)Application.Current).Advertise();
            BinLayout();
            if(SpecialPage){
                Listing.ItemsSource=null;inspector.Visibility=Visibility.Collapsed;
                Tabs();Sidebar();if(InPc){RenderPc();RefreshDrives();}else LoadBin();return;
            }
            var request=loading=new CancellationTokenSource();var token=request.Token;
            string path=Current.Path,term=Current.Term.Trim();
            bool find=Searching;revision=names.Version;
            var lookup=SearchPlan(term,path,token);
            bool includeHidden=showHidden;
            var wanted=targets!=null && targets.Length!=0?new HashSet<string>(targets,pathsEqual):null;
            try{
                HashSet<string> selected=null;
                if(!typing && !refresh){address.Text=path;UpdatePathBar();Tabs();Sidebar();}
                if(!refresh){
                    Listing.ItemsSource=null;
                    RestoreView();
                }
                status.Text=find?lookup.Pending:"Opening "+path;
                grid.Columns[2].Header=find?"Location":"Type";
                Fit();
                if(typing)await Task.Delay(100,token);
                if(!find && !path.StartsWith(@"\\") && path.Length>=3 && NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType))Watch(path);
                var result=await Task.Run(()=>find?lookup.Run():ReadFolder(path,token,includeHidden,wanted),token);
                token.ThrowIfCancellationRequested();
                if(refresh && find && orderBy=="" && Listing.Items.Cast<Row>().Select(r=>r.Full).SequenceEqual(result.Select(r=>r.Full))){
                    status.Text=lookup.Summary(result.Count);return;
                }
                var viewer=refresh?Scroller(Listing):null;
                double offset=viewer==null?0:viewer.VerticalOffset;
                if(refresh)selected=new HashSet<string>(Selected());
                Listing.ItemsSource=result;
                if(orderBy!="")ApplySort();
                if(viewer!=null && offset>0)viewer.ScrollToVerticalOffset(offset);
                UpdateInformation();
                if(refresh)foreach(var r in result)if(selected.Contains(r.Full))Selection.Add(r);
                status.Text=find?lookup.Summary(result.Count):
                    (result.Count==0?"This folder is empty":result.Count.ToString("N0")+(result.Count==1?" item":" items"))+"    •    "+path;
                if(wanted!=null){
                    var hits=result.Where(x=>wanted.Contains(x.Full)).ToArray();
                    if(hits.Length>0){
                        RevealRow(hits[0]);
                        foreach(var hit in hits.Skip(1))Selection.Add(hit);
                        FocusList();
                    }
                    if(hits.Length!=wanted.Count)status.Text="Some requested items are unavailable in "+path;
                    else if(ready!=null && Selection.Count==wanted.Count && wanted.SetEquals(Selected()))ready();
                    return;
                }
                var focus=result.FirstOrDefault(r=>String.Equals(r.Full,select,StringComparison.OrdinalIgnoreCase));
                if(focus!=null){RevealRow(focus);}
            }catch(OperationCanceledException){}
            catch(Exception ex){if(!token.IsCancellationRequested)status.Text="Cannot display this location. "+ex.Message;}
            finally{if(loading==request)loading=null;request.Dispose();}
        }
        Row One{get{return Listing.SelectedItem as Row;}}
        string[] Selected(){return Selection.Cast<Row>().Select(r=>r.Full).ToArray();}
        void Launch(){
            var row=One;if(row==null)return;
            if(row.Folder){Visit(row.Full);return;}
            if(IsArchive(row)){BrowseArchive(row);return;}
            try{
                if(row.Full.Length>=260)throw new IOException("Long path. Use Windows File Explorer.");
                if(!File.Exists(row.Full))throw new IOException("This file is no longer available.");
                if(!Direct(new Item{Id=row.Full}) && MessageBox.Show(host,"Open this file with Windows?\n\n"+row.Full,
                    "AeroFiles",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                Process.Start(new ProcessStartInfo(row.Full){UseShellExecute=true});
            }catch(Exception ex){status.Text=ex.Message;}
        }
        void Explorer(){
            try{
                if(One!=null)Reveal(One.Full);
                else Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"..\explorer.exe"),
                    "\""+Current.Path+"\""){UseShellExecute=false});
            }catch(Exception ex){status.Text=ex.Message;}
        }
        internal static string ChildName(string parent,string input){
            if(String.IsNullOrWhiteSpace(input) || input.Trim()!=input || input.EndsWith(".") ||
                input.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                System.Text.RegularExpressions.Regex.IsMatch(input,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new IOException("Enter a valid file or folder name.");
            var path=Path.Combine(parent,input);
            if(File.Exists(path) || Directory.Exists(path))throw new IOException("That name already exists.");
            return path;
        }
        void Edit(bool create){
            if(busy)return;
            if(!create && Selection.Count>1){BatchRename();return;}
            if(!create && One==null)return;
            if(create && Searching){status.Text="Clear search to create a folder.";return;}
            var row=One;
            if(!create && row.Full.Length>=260){status.Text="Long path. Use Windows File Explorer.";return;}
            string parent=create?Current.Path:Path.GetDirectoryName(row.Full);
            var dialog=new Window{Title=create?"New folder":"Rename",Owner=host,Width=435,SizeToContent=SizeToContent.Height,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#192331")};
            var body=new StackPanel{Margin=new Thickness(18)};dialog.Content=body;
            var input=Field("Name");input.Text=create?"New folder":row.Name;
            body.Children.Add(input);var message=Label(parent,12);message.Margin=new Thickness(0,8,0,14);body.Children.Add(message);
            var actions=Bar();actions.HorizontalAlignment=HorizontalAlignment.Right;body.Children.Add(actions);
            Add(actions,"Cancel","Cancel",()=>dialog.Close());
            var save=Command(create?"Create":"Rename","Save",()=>{
                try{
                    var dest=ChildName(parent,input.Text);
                    if(create)TransferQueue.CreateEmptyFolder(dest);
                    else if(row.Folder)Directory.Move(row.Full,dest);
                    else File.Move(row.Full,dest);
                    if(create)TransferQueue.RecordNew(dest,true);
                    else TransferQueue.RecordRename(new[]{row.Full},new[]{dest});
                    dialog.Close();LoadRows(dest);
                }catch(Exception ex){message.Text=ex.Message;message.ToolTip=ex.Message;}
            },true);
            save.IsDefault=true;actions.Children.Add(save);
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            if(!create && !row.Folder && input.Text.LastIndexOf('.')>0)input.Select(0,input.Text.LastIndexOf('.'));
            else input.SelectAll();input.Focus();dialog.ShowDialog();
        }
        void Copy(bool cut){
            try{
                var files=Selected();if(files.Length==0)return;
                var data=new DataObject();data.SetData(DataFormats.FileDrop,files);
                data.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(cut?2:1)));
                Clipboard.SetDataObject(data,true);
                status.Text=files.Length+(cut?" selected for move":" copied to clipboard");
            }catch(Exception ex){status.Text=ex.Message;}
        }
        // Use Explorer's transfer UI for conflicts, progress, cancellation and undo.
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Operation {
            public IntPtr Owner;
            public uint Kind;
            public string Sources,Destination;
            public ushort Flags;
            [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
            public IntPtr Mappings,Title;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHFileOperation(ref Operation op);
        internal static Task<bool> Transfer(IntPtr owner,uint kind,string[] files,string target){
            var completion=new TaskCompletionSource<bool>();
            var thread=new Thread(()=>{
                try{
                    if(files.Length==0 || files.Any(p=>String.IsNullOrEmpty(p) || p.IndexOf('\0')>=0 || !Path.IsPathRooted(p) || p.Length>=260 || p==Path.GetPathRoot(p)
                        || p.IndexOfAny(new[]{'*','?'})>=0 || (!File.Exists(p) && !Directory.Exists(p))))
                        throw new IOException("Invalid or unavailable selection. Try Windows File Explorer.");
                    if(kind!=3 && (!Directory.Exists(target) || target.Length>=260))throw new IOException("Destination unavailable.");
                    var op=new Operation{Owner=owner,Kind=kind,Sources=String.Join("\0",files)+"\0\0",
                        Destination=target==null?null:target+"\0\0",Flags=0x40};
                    int code=SHFileOperation(ref op);
                    if(code!=0)throw new IOException("Windows did not complete the operation ("+code+").");
                    completion.SetResult(!op.Aborted);
                }catch(Exception ex){completion.SetException(ex);}
            });
            thread.SetApartmentState(ApartmentState.STA);thread.Start();return completion.Task;
        }
        async void Run(uint kind,string[] files,bool clear=false,string destination=null){
            if(busy || files.Length==0)return;
            if(kind==1 || kind==2){TransferQueue.Enqueue(kind,files,destination??Current.Path,clear);return;}
            busy=true;
            try{
                bool done=await Transfer(new WindowInteropHelper(host).Handle,kind,files,kind==3?null:(destination??Current.Path));
                if(done && clear && Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Cast<string>().SequenceEqual(files))Clipboard.Clear();
                if(!closed){LoadRows();if(!done)status.Text="Operation canceled.";}
            }catch(Exception ex){if(!closed)MessageBox.Show(host,ex.Message,"AeroFiles");}
            finally{busy=false;}
        }
        void Paste(){
            if(Searching){status.Text="Clear search to paste into the current folder.";return;}
            try{
                if(!Clipboard.ContainsFileDropList())return;
                var paths=Clipboard.GetFileDropList().Cast<string>().ToArray();
                var effect=Clipboard.GetData("Preferred DropEffect") as MemoryStream;
                bool move=effect!=null && effect.Length>=4 && BitConverter.ToInt32(effect.ToArray(),0)==2;
                Run(move?1u:2u,paths,move);
            }catch(Exception ex){status.Text=ex.Message;}
        }
        void Delete(){
            var paths=Selected();
            if(paths.Length==0 || busy)return;
            if(MessageBox.Show(host,"Delete "+(paths.Length==1?paths[0]:paths.Length+" selected items")+"?\n\nWindows uses the Recycle Bin when available. Other deletions can be permanent.",
                "AeroFiles",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes)Run(3,paths);
        }
        internal void Keys(object sender,KeyEventArgs e){
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            var mods=Keyboard.Modifiers;
            if(SpecialPage){
                if(key==Key.F5){if(InPc)RefreshDrives();else LoadBin();}
                else if(InBin && key==Key.Delete && !binSearch.IsKeyboardFocusWithin)BinAction("delete");
                else if(InBin && mods==ModifierKeys.Control && key==Key.F){binSearch.Focus();binSearch.SelectAll();}
                else if(mods==ModifierKeys.Control && key==Key.W)ClosePage(Current);
                else if(mods==ModifierKeys.Control && key==Key.T)NewPage(Home);
                else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.T)RestoreTab();
                else if(mods==ModifierKeys.Control && key==Key.Tab)Switch(pages[(pages.IndexOf(Current)+1)%pages.Count]);
                else return;
                e.Handled=true;return;
            }
            if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key>=Key.D1 && key<=Key.D6)SetView((int)key-(int)Key.D1);
            else if(mods==ModifierKeys.Control && key==Key.L){address.Focus();address.SelectAll();}
            else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.F)ConfigureSearch(filterControl);
            else if(mods==ModifierKeys.Control && key==Key.F){search.Focus();search.SelectAll();}
            else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.T)RestoreTab();
            else if(mods==(ModifierKeys.Alt|ModifierKeys.Shift) && key==Key.D)ShowInformation();
            else if(mods==ModifierKeys.Control && key==Key.T)NewPage(Home);
            else if(mods==ModifierKeys.Control && key==Key.W)ClosePage(Current);
            else if(mods==ModifierKeys.Control && key==Key.Tab)Switch(pages[(pages.IndexOf(Current)+1)%pages.Count]);
            else if(mods==ModifierKeys.Alt && key==Key.Left)History(false);
            else if(mods==ModifierKeys.Alt && key==Key.Right)History(true);
            else if(mods==ModifierKeys.Alt && key==Key.Up)Up();
            else if(key==Key.F5)LoadRows();
            else if(key==Key.Escape){search.Clear();address.Text=Current.Path;Listing.Focus();}
            else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.N)Edit(true);
            else if(address.IsKeyboardFocusWithin || search.IsKeyboardFocusWithin)return;
            else if(mods==ModifierKeys.Control && key==Key.Z)TransferQueue.History(false);
            else if(mods==ModifierKeys.Control && key==Key.Y)TransferQueue.History(true);
            else if(mods==ModifierKeys.Shift && key==Key.F10)NativeSelection();
            else if(mods==ModifierKeys.Control && key==Key.A){if(mode==5)grid.SelectAll();else tiles.SelectAll();}
            else if(mods==ModifierKeys.Control && key==Key.C)Copy(false);
            else if(mods==ModifierKeys.Control && key==Key.X)Copy(true);
            else if(mods==ModifierKeys.Control && key==Key.V)Paste();
            else if(mods!=ModifierKeys.None)return;
            else if(NavigateTiles(key)){e.Handled=true;return;}
            else if(key==Key.Space)PreviewFile();
            else if(key==Key.Enter && Listing.IsKeyboardFocusWithin)Launch();
            else if(key==Key.Back)Up();
            else if(key==Key.Delete && Listing.IsKeyboardFocusWithin)Delete();
            else if(key==Key.F2)Edit(false);
            else return;
            e.Handled=true;
        }
    }
}
