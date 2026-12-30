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
        if(menu!=null)menu.Hide();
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
        }else if(path!=null || browser.Active.Current==null)browser.Active.Visit(path??pcTitle,select);
        signature=null;
    }
    sealed partial class Browser : Window {
        readonly Grid layout=new Grid();
        Button split;
        internal Pane Active,LeftPane,RightPane;
        readonly NameIndex index;
        internal Browser(NameIndex names){
            index=names;Title="AeroFiles";Background=Ink("#141A22");FontFamily=new FontFamily("Segoe UI");
            Width=Math.Min(1220,SystemParameters.WorkArea.Width*.92);Height=Math.Min(804,SystemParameters.WorkArea.Height*.88);
            MinWidth=820;MinHeight=480;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            SourceInitialized+=(s,e)=>{int dark=1;Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);};
            WindowLayout();
            layout.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=385});
            layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
            LeftPane=Active=MakePane(0);
            var divider=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Background=Ink("#353344"),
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
            split.Background=Ink("#45415F");split.ToolTip="Single view   F3";ActivatePane(RightPane);RightPane.FocusList();
        }
        internal void RemovePane(Pane pane){
            if(RightPane==null){Close();return;}
            pane.StopPane();layout.Children.Remove(pane);
            if(pane==LeftPane){LeftPane=RightPane;Grid.SetColumn(LeftPane,0);}
            RightPane=null;
            layout.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
            layout.ColumnDefinitions[2].MinWidth=0;
            layout.ColumnDefinitions[1].Width=layout.ColumnDefinitions[2].Width=new GridLength(0);
            split.Background=Brushes.Transparent;split.ToolTip="Split view   F3";ActivatePane(LeftPane);LeftPane.FocusList();
        }
    }
    sealed partial class Pane : UserControl {
        readonly Browser host;
        ScrollViewer sidebar;
        internal void FocusList(){if(InPc)pcView.Focus();else if(InBin)binList.Focus();else Listing.Focus();}
        internal void Mark(bool dual,bool active){
            rail.Visibility=dual?Visibility.Collapsed:Visibility.Visible;
            compactHome.Visibility=dual?Visibility.Visible:Visibility.Collapsed;
            tabline.Margin=new Thickness(0,0,dual && host.RightPane!=this?0:host.ActionSpace,0);
            if(Current!=null)Fit();
            BorderThickness=new Thickness(0,2,0,0);BorderBrush=dual && active?Ink(Violet):Brushes.Transparent;
        }
        void Fit(){
            Responsive();
            double width=Available-(inspector.Visibility==Visibility.Visible?206:0);
            bool compact=width<670;
            grid.Columns[2].Visibility=width<485 && !Searching?Visibility.Collapsed:Visibility.Visible;
            grid.Columns[3].Visibility=compact || Searching?Visibility.Collapsed:Visibility.Visible;
            grid.Columns[4].Visibility=width<390 || Searching?Visibility.Collapsed:Visibility.Visible;
            grid.Columns[5].Visibility=Current!=null && !Searching && InCloud(Current.Path) && !compact?Visibility.Visible:Visibility.Collapsed;
            SizeColumns();
        }
        void SizeColumns(){
            if(grid.ActualWidth<=0)return;
            double available=grid.ActualWidth-77;
            if(grid.Columns[5].Visibility==Visibility.Visible)available-=118;
            if(grid.Columns[3].Visibility==Visibility.Visible)available-=162;
            if(grid.Columns[4].Visibility==Visibility.Visible)available-=98;
            double secondary=grid.Columns[2].Visibility==Visibility.Visible?Math.Max(85,Math.Floor(available*(Searching?.48:.32))):0;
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
            EnableRowVirtualization=true,RowHeight=43,GridLinesVisibility=DataGridGridLinesVisibility.None,
            BorderThickness=new Thickness(0),Foreground=Brushes.White,Background=Ink(Paper),FontSize=14,SelectionUnit=DataGridSelectionUnit.FullRow};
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
                Background=Ink("#292B38"),BorderThickness=new Thickness(0),Foreground=Brushes.White,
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
            if(property=="Modified")binding.StringFormat="MMM d, yyyy   h:mm tt";
            grid.Columns.Add(new DataGridTextColumn{Header=caption,Binding=binding,SortMemberPath=sort??property,
                Width=width<0?new DataGridLength(160):new DataGridLength(width),
                ElementStyle=TextStyle(Ink(property=="Name"?Text:Muted))});
        }
        internal Pane(Browser owner,NameIndex index,int number){
            host=owner;names=index;Focusable=false;
            var body=new DockPanel{Background=Ink(Paper)};Content=body;
            MountSidebar(body);side.SizeChanged+=(s,e)=>SpaceForArt();
            TopLine(body);
            TextBlock prompt;var nav=NavLine(out prompt);Place(body,nav,Dock.Top);
            var tools=Toolbar(number);Place(body,tools,Dock.Top);
            var foot=Footer();Place(body,foot,Dock.Bottom);
            var header=new Style(typeof(DataGridColumnHeader));
            header.Setters.Add(new Setter(Control.BackgroundProperty,Ink(Paper)));
            header.Setters.Add(new Setter(Control.ForegroundProperty,Ink("#A0A3BA")));
            header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,8,0,8)));
            header.Setters.Add(new Setter(Control.FontSizeProperty,12.0));header.Setters.Add(new Setter(Control.HeightProperty,38.0));
            header.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0,0,0,1)));
            header.Setters.Add(new Setter(Control.BorderBrushProperty,Ink(Line)));
            grid.ColumnHeaderStyle=header;
            Column("","Glyph",54);Column("Name","Name",-1.3);Column("Type","Location",-1);
            Column("Date modified","Modified",162);Column("Size","Size",98,"Bytes");Column("Availability","CloudState",118);grid.Columns[5].Visibility=Visibility.Collapsed;
            grid.Resources[SystemColors.HighlightBrushKey]=Ink("#3B3655");
            grid.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Ink("#37334E");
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
                if(row==null)grid.UnselectAll();
            };
            var menu=new ContextMenu();grid.ContextMenu=menu;
            ContextActions(menu);
            tiles.ContextMenu=menu;
            WorkspaceOptions();inspector.Background=Ink("#20222E");inspector.Padding=new Thickness(2,8,12,10);inspector.Content=information;Place(body,inspector,Dock.Right);
            surface.Children.Add(grid);surface.Children.Add(tiles);var views=new Grid{Margin=new Thickness(14,0,12,0)};views.Children.Add(surface);BlankView(views);body.Children.Add(views);
            ordinary=new FrameworkElement[]{nav,tools,foot,surface};
            SetView(5,false);
            address.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){Visit(Environment.ExpandEnvironmentVariables(address.Text.Trim().Trim('"')));e.Handled=true;}};
            search.TextChanged+=(s,e)=>{prompt.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
                if(!switching && Current!=null){bool was=Searching;Current.Term=search.Text;if(was!=Searching)Tabs();LoadRows(null,true);}};
            PreviewKeyDown+=Keys;
            changes.Tick+=(s,e)=>{
                if(Current==null || loading!=null || busy)return;
                if(Searching?!searchTree && !searchContents && revision!=names.Version:stale)LoadRows(null,false,true);
            };
            tabline.Margin=new Thickness(0,0,host.ActionSpace,0);
            changes.Start();Sidebar();Drives();SizeChanged+=(s,e)=>{if(Current!=null)Fit();};
        }
        internal void StopPane(){closed=true;changes.Stop();Cancel();Unwatch();
        }
        internal void Drives(){RefreshDrives();DiscoverCloud();}
        void Sidebar(){DrawSide();}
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
        void Tabs(){DrawTabs();}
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
            blank.Visibility=Visibility.Collapsed;BinLayout();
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
                    (result.Count==0?"This folder is empty":result.Count.ToString("N0")+(result.Count==1?" item":" items"));
                if(result.Count==0)EmptyMessage(find?"No matches":"This folder is empty",find?"Try another name or search scope.":"Use New or drop files here.",find?"\uE721":"\uE8B7");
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
                if(ready!=null && targets!=null && targets.Length==0)ready();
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
                allowExplorerUntil=Stopwatch.GetTimestamp()+3*Stopwatch.Frequency;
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
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#1E202C")};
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
                else if(InPc && mods==ModifierKeys.Control && key==Key.F){pcSearch.Focus();pcSearch.SelectAll();}
                else if(InBin && mods==ModifierKeys.Control && key==Key.F){binSearch.Focus();binSearch.SelectAll();}
                else if(mods==ModifierKeys.Control && key==Key.W)ClosePage(Current);
                else if(mods==ModifierKeys.Control && key==Key.T)NewPage(Home);
                else if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.T)RestoreTab();
                else if(mods==ModifierKeys.Control && key==Key.Tab)Switch(pages[(pages.IndexOf(Current)+1)%pages.Count]);
                else return;
                e.Handled=true;return;
            }
            if(mods==(ModifierKeys.Control|ModifierKeys.Shift) && key>=Key.D1 && key<=Key.D6)SetView((int)key-(int)Key.D1);
            else if(mods==ModifierKeys.Control && key==Key.L){if(search.IsKeyboardFocusWithin)FocusList();address.Focus();address.SelectAll();}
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
