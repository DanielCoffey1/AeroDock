using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

partial class AeroDock {
    Window CreateFilePicker(string title,string folder,string fileName,string typeHint,bool save,bool multiple,
        bool foldersOnly,Func<string[],Task<bool>> chosen,string actionLabel=null){
        return new Pane.PickerWindow(title,folder,fileName,typeHint,save,multiple,foldersOnly,chosen,actionLabel);
    }

    sealed partial class Pane {
        // Reuse the browser's folder reader, pinned locations and artwork without exposing
        // its file operations. The calling app owns file formats and overwrite confirmation.
        internal sealed class PickerWindow : Window {
            readonly bool saving,folders,multi,copyPath;
            readonly Func<string[],Task<bool>> submit;
            readonly Stack<string> history=new Stack<string>();
            readonly TextBox pathBox=InputField("Folder path"),filter=InputField("Filter files"),newName=InputField("New folder name"),name;
            readonly DataGrid list=new DataGrid();
            readonly TextBlock status=Caption("",12),blank=Caption("",14);
            readonly DispatcherTimer debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(130)};
            readonly List<Button> locations=new List<Button>();
            readonly string[] extensions;
            readonly Button accept,goBack,up,makeFolder;
            readonly Border creation;
            readonly string help;
            bool syncing,sending,closed,allTypes;
            CancellationTokenSource pending;
            string current;
            List<Row> items;

            internal PickerWindow(string title,string folder,string fileName,string typeHint,bool save,bool multiple,
                bool foldersOnly,Func<string[],Task<bool>> chosen,string actionLabel){
                saving=save;folders=foldersOnly;multi=multiple && !saving && !folders;submit=chosen;
                copyPath=actionLabel=="Copy path";
                Title="AeroFiles · "+title;Icon=Emblem;Background=Ink(Rail);
                Width=Math.Min(970,SystemParameters.WorkArea.Width*.94);Height=Math.Min(664,SystemParameters.WorkArea.Height*.9);
                MinWidth=Math.Min(596,Width);MinHeight=Math.Min(405,Height);
                WindowStartupLocation=WindowStartupLocation.CenterScreen;
                FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
                UseLayoutRounding=true;SnapsToDevicePixels=true;
                TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
                WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=47,GlassFrameThickness=new Thickness(0),
                    ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
                SourceInitialized+=(s,e)=>{int dark=1;Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);};
                var root=new DockPanel();Content=root;
                StateChanged+=(s,e)=>root.Margin=new Thickness(WindowState==WindowState.Maximized?7:0);
                var side=Sidebar();
                Place(root,side,Dock.Left);
                var main=new DockPanel{Background=Ink(Paper)};root.Children.Add(main);
                var header=new DockPanel{Height=49,Background=Ink(Rail)};
                var controls=Lineup();WindowChrome.SetIsHitTestVisibleInChrome(controls,true);
                controls.Children.Add(Tool("\uE922","Maximize or restore",()=>WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal));
                controls.Children.Add(Tool("\uE8BB","Close",Close));controls.Margin=new Thickness(4,0,8,0);Place(header,controls,Dock.Right);
                var caption=Caption(title,15,Text,true);caption.Margin=new Thickness(18,0,0,0);header.Children.Add(caption);
                Place(main,header,Dock.Top);

                var nav=new DockPanel{Margin=new Thickness(12,11,16,10)};
                goBack=Tool("\uE72B","Back",Back);up=Tool("\uE74A","Up one folder",Up);
                Place(nav,goBack,Dock.Left);Place(nav,up,Dock.Left);
                Place(nav,Tool("\uE72C","Refresh",()=>Visit(current,false)),Dock.Left);
                makeFolder=Tool("\uE8F4","New folder",StartFolder);
                if(save || folders)Place(nav,makeFolder,Dock.Left);
                var searchBox=new DockPanel();var magnifier=Glyph("\uE721",14);magnifier.Margin=new Thickness(9,0,0,0);Place(searchBox,magnifier,Dock.Left);
                var prompt=Caption("Filter here",13);prompt.Margin=new Thickness(9,0,0,0);prompt.IsHitTestVisible=false;
                var input=new Grid();input.Children.Add(filter);input.Children.Add(prompt);searchBox.Children.Add(input);
                var searchFrame=FieldFrame(searchBox);searchFrame.Width=164;searchFrame.Margin=new Thickness(8,0,0,0);Place(nav,searchFrame,Dock.Right);
                var path=FieldFrame(pathBox);path.Margin=new Thickness(6,0,0,0);nav.Children.Add(path);
                Place(main,nav,Dock.Top);
                pathBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Visit(pathBox.Text);}};
                filter.TextChanged+=(s,e)=>{prompt.Visibility=filter.Text==""?Visibility.Visible:Visibility.Collapsed;debounce.Stop();debounce.Start();};
                debounce.Tick+=(s,e)=>{debounce.Stop();FilterRows();};
                creation=FolderEditor();Place(main,creation,Dock.Top);
                name=InputField(folders?"Folder":"File name");
                name.Text=fileName??"";
                name.TextChanged+=(s,e)=>{
                    if(syncing)return;
                    syncing=true;list.UnselectAll();syncing=false;
                    CheckReady();
                };
                name.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;ChoosePath();}};
                var action=actionLabel??"Continue";
                accept=Command(action,action,ChoosePath,true);accept.MinWidth=98;accept.Height=34;
                help=copyPath?"Paste in the app with Ctrl+V.":actionLabel==null?"Confirm in the original dialog to finish.":multi?"Ctrl or Shift selects multiple files.":"";
                typeHint=typeHint??"";
                extensions=folders || copyPath || typeHint.Contains("*.*")?new string[0]:
                    Regex.Matches(typeHint,@"\*(\.[\w.-]+)").Cast<Match>().Select(m=>m.Groups[1].Value).ToArray();
                Place(main,FooterPanel(typeHint,actionLabel==null?"Use original dialog":"Cancel"),Dock.Bottom);
                ConfigureGrid();
                var rows=new Grid{Margin=new Thickness(12,0,12,0)};
                rows.Children.Add(list);blank.HorizontalAlignment=HorizontalAlignment.Center;blank.IsHitTestVisible=false;rows.Children.Add(blank);
                main.Children.Add(rows);
                SizeChanged+=(s,e)=>{
                    side.Visibility=ActualWidth<780?Visibility.Collapsed:Visibility.Visible;
                    searchFrame.Width=ActualWidth<840?124:164;
                };
                PreviewKeyDown+=KeysForPicker;
                Loaded+=(s,e)=>{
                    name.Focus();name.SelectAll();
                    Visit(folder,false,true);
                };
                Closed+=(s,e)=>{closed=true;debounce.Stop();if(pending!=null)pending.Cancel();};
            }

            static TextBox InputField(string label){
                var box=Field(label);box.Background=Brushes.Transparent;box.FontSize=13;
                return box;
            }
            FrameworkElement Sidebar(){
                var rail=new Grid{Width=190,ClipToBounds=true,Background=Ink(Rail)};
                var art=Picture(Alpine,192,214);art.VerticalAlignment=VerticalAlignment.Bottom;art.Stretch=Stretch.Fill;
                rail.Children.Add(art);
                var body=new DockPanel{Margin=new Thickness(11,0,11,0)};rail.Children.Add(body);
                var brand=Lineup();brand.Height=49;brand.Margin=new Thickness(8,0,0,0);
                brand.Children.Add(Picture(Emblem,28,28));var label=Caption("AeroFiles",18,Text,true);label.Margin=new Thickness(9,0,0,0);
                brand.Children.Add(label);Place(body,brand,Dock.Top);
                var stack=new StackPanel();
                var scroll=new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
                body.Children.Add(scroll);
                Action<string> heading=title=>{var t=Caption(title,12,Muted,true);t.Margin=new Thickness(11,17,0,6);stack.Children.Add(t);};
                Action<string,string,string> add=(title,location,icon)=>{
                    var b=Command("",location,()=>Visit(location));Flat(b);
                    var row=Lineup();row.Width=136;row.Children.Add(Glyph(icon,15,Violet));
                    var t=Caption(title,13,Text);t.Margin=new Thickness(11,0,0,0);t.MaxWidth=108;row.Children.Add(t);
                    b.Content=row;b.Tag=location;b.Height=34;b.Margin=new Thickness(0,1,0,1);
                    b.MouseLeave+=(s,e)=>HighlightLocations();locations.Add(b);stack.Children.Add(b);
                };
                var pins=favorites??ReadFavorites();
                if(pins.Count>0)heading("Quick access");
                foreach(var pin in pins)add(pin.Name,pin.Target,FolderGlyph(pin.Name));
                heading("Drives");
                try{foreach(string drive in Directory.GetLogicalDrives())add(drive,drive,"\uEDA2");}catch(IOException){}
                rail.SizeChanged+=(s,e)=>{
                    var room=rail.ActualHeight-55-stack.DesiredSize.Height;
                    scroll.Margin=new Thickness(0,0,0,Math.Max(12,Math.Min(120,room)));art.Opacity=Math.Max(.07,Math.Min(1,room/120));
                };
                return rail;
            }
            void HighlightLocations(){
                foreach(var b in locations)b.Background=pathsEqual.Equals((string)b.Tag,current)?Ink("#383452"):Brushes.Transparent;
            }
            FrameworkElement FooterPanel(string typeHint,string cancelLabel){
                var footer=new StackPanel();
                var input=new DockPanel();
                var label=Caption(folders?"Folder":"File name",13,Text);label.Margin=new Thickness(0,0,13,0);Place(input,label,Dock.Left);
                if(typeHint.Length>0 && !folders && !copyPath){
                    var types=Command("","File type",()=>{});
                    types.MaxWidth=175;types.ToolTip=typeHint;types.Height=34;types.Margin=new Thickness(8,0,0,0);
                    var hint=Caption(typeHint,12,Text);types.Content=hint;
                    if(extensions.Length==0)types.IsHitTestVisible=types.Focusable=false;
                    else{
                        types.ToolTip="Toggle all file types";
                        types.Click+=(s,e)=>{allTypes=!allTypes;hint.Text=allTypes?"All files":typeHint;FilterRows();};
                    }
                    Place(input,types,Dock.Right);
                }
                input.Children.Add(FieldFrame(name));footer.Children.Add(input);
                var actions=new DockPanel{Margin=new Thickness(0,12,0,0)};
                Place(actions,accept,Dock.Right);
                var cancel=Command(cancelLabel,cancelLabel,Close);cancel.Margin=new Thickness(5,0,5,0);cancel.Height=34;
                Place(actions,cancel,Dock.Right);
                status.Text=help;status.TextWrapping=TextWrapping.Wrap;status.MaxHeight=46;
                actions.Children.Add(status);footer.Children.Add(actions);
                return new Border{Child=footer,BorderBrush=Ink(Line),BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(18,13,18,14)};
            }

            sealed class RowIcon : IValueConverter {
                public object Convert(object value,Type target,object param,CultureInfo culture){
                    var item=value as Row;
                    return item==null?null:FileArt(item.Folder,item.Name);
                }
                public object ConvertBack(object value,Type target,object param,CultureInfo culture){return Binding.DoNothing;}
            }
            void ConfigureGrid(){
                AutomationProperties.SetName(list,"Files and folders");
                list.AutoGenerateColumns=false;list.IsReadOnly=true;list.CanUserAddRows=list.CanUserDeleteRows=false;
                list.CanUserResizeRows=list.CanUserReorderColumns=false;
                list.HeadersVisibility=DataGridHeadersVisibility.Column;list.EnableRowVirtualization=true;
                list.RowHeight=38;list.GridLinesVisibility=DataGridGridLinesVisibility.None;
                list.BorderThickness=new Thickness(0);list.Background=Ink(Paper);list.FontSize=13.5;
                list.SelectionMode=multi?DataGridSelectionMode.Extended:DataGridSelectionMode.Single;
                list.SelectionUnit=DataGridSelectionUnit.FullRow;
                var header=new Style(typeof(DataGridColumnHeader));
                header.Setters.Add(new Setter(Control.BackgroundProperty,Ink(Paper)));
                header.Setters.Add(new Setter(Control.ForegroundProperty,Ink(Muted)));
                header.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,8,0,8)));
                header.Setters.Add(new Setter(Control.FontSizeProperty,12.0));
                header.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0,0,0,1)));
                header.Setters.Add(new Setter(Control.BorderBrushProperty,Ink(Line)));
                list.ColumnHeaderStyle=header;
                var icon=new FrameworkElementFactory(typeof(Image));icon.SetValue(FrameworkElement.WidthProperty,22.0);
                icon.SetBinding(Image.SourceProperty,new Binding{Converter=new RowIcon()});
                list.Columns.Add(new DataGridTemplateColumn{Width=42,CellTemplate=new DataTemplate{VisualTree=icon}});
                list.Columns.Add(new DataGridTextColumn{Header="Name",Binding=new Binding("Name"),Width=new DataGridLength(1,DataGridLengthUnitType.Star),ElementStyle=TextStyle(Ink(Text))});
                list.Columns.Add(new DataGridTextColumn{Header="Date modified",Binding=new Binding("Modified"){StringFormat="MMM d, yyyy   h:mm tt"},Width=160,ElementStyle=TextStyle(Ink(Muted))});
                if(!folders)list.Columns.Add(new DataGridTextColumn{Header="Size",Binding=new Binding("SizeText"){Mode=BindingMode.OneWay},SortMemberPath="Bytes",Width=88,ElementStyle=TextStyle(Ink(Muted))});
                list.SelectionChanged+=(s,e)=>Selection();
                list.MouseDoubleClick+=(s,e)=>{
                    var source=e.OriginalSource as DependencyObject;
                    var row=source==null?null:ItemsControl.ContainerFromElement(list,source) as DataGridRow;
                    if(row!=null && e.ChangedButton==MouseButton.Left){e.Handled=true;ActivateRow((Row)row.Item);}
                };
            }

            void CheckReady(){
                accept.IsEnabled=!sending && items!=null && pending==null && (folders || !String.IsNullOrWhiteSpace(name.Text) || list.SelectedItems.Count>0);
            }
            void Message(string text,bool failed=false){
                status.Text=text;status.ToolTip=text;status.Foreground=Ink(failed?"#FFB3BB":Muted);
            }
            void Selection(){
                if(syncing || pending!=null || sending)return;
                var chosen=list.SelectedItems.Cast<Row>().ToArray();
                syncing=true;
                if(folders)name.Text=chosen.Length==1?chosen[0].Full:current;
                else if(chosen.Length>1)name.Text=String.Join(" ",chosen.Select(r=>"\""+r.Name+"\""));
                else if(chosen.Length==1 && (copyPath || !chosen[0].Folder))name.Text=chosen[0].Name;
                else if(!saving)name.Clear();
                syncing=false;
                CheckReady();
                Message(chosen.Length>1?chosen.Length+" selected":help);
            }
            void ActivateRow(Row row){
                if(row==null)return;
                if(row.Folder)Visit(row.Full);else ChoosePath();
            }
            void FilterRows(){
                if(items==null || pending!=null)return;
                string term=filter.Text.Trim();
                var matches=items.Where(r=>(!folders || r.Folder) && (term.Length==0 || r.Name.IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0)
                    && (r.Folder || allTypes || extensions.Length==0 || extensions.Any(ext=>r.Name.EndsWith(ext,StringComparison.OrdinalIgnoreCase)))).ToList();
                list.ItemsSource=matches;
                blank.Text=matches.Count>0?"":term==""?"No items to show":"No matches in this folder";
            }
            static string Resolve(string value,string folder){
                var path=value.Trim().Trim('"').Replace('/','\\');
                if(path.Length==0 || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\"))
                    throw new IOException("Enter a folder or file path.");
                if(!Path.IsPathRooted(path) && folder!=null)path=Path.Combine(folder,path);
                return FolderPath(path);
            }
            static bool SafeInitial(string path){
                if(String.IsNullOrEmpty(path) || path.Length<3 || path[1]!=':' || path[2]!='\\')return false;
                try{
                    var kind=new DriveInfo(path.Substring(0,3)).DriveType;
                    return kind==DriveType.Fixed || kind==DriveType.Removable;
                }catch(Exception){return false;}
            }
            async void Visit(string path,bool remember=true,bool initial=false){
                if(sending || closed)return;
                if(pending!=null)pending.Cancel();
                var request=pending=new CancellationTokenSource();var token=request.Token;
                var before=current;
                creation.Visibility=Visibility.Collapsed;makeFolder.IsEnabled=false;
                items=null;list.ItemsSource=null;blank.Text="Loading…";
                CheckReady();
                try{
                    bool fallback=false;
                    if(initial && !SafeInitial(path)){
                        fallback=!String.IsNullOrWhiteSpace(path);
                        path=SafeInitial(Home)?Home:Path.GetPathRoot(Environment.SystemDirectory);
                    }
                    var target=Resolve(path,before);
                    if(Special(target))throw new IOException("Choose a folder on a drive.");
                    if(remember && before!=null && !pathsEqual.Equals(before,target))history.Push(before);
                    current=target;
                    goBack.IsEnabled=history.Count>0;
                    up.IsEnabled=Directory.GetParent(target)!=null;
                    pathBox.Text=target;pathBox.CaretIndex=target.Length;pathBox.ScrollToEnd();
                    filter.Clear();debounce.Stop();HighlightLocations();
                    if(folders)name.Text=target;
                    else if(!initial && (!saving || copyPath))name.Clear();
                    Message(fallback?"Choose the original folder manually.":help);
                    var result=await Task.Run(()=>ReadFolder(target,token,false),token);
                    if(token.IsCancellationRequested)return;
                    items=result;pending=null;makeFolder.IsEnabled=true;
                    FilterRows();
                }catch(OperationCanceledException){}
                catch(Exception ex){
                    if(!token.IsCancellationRequested){
                        blank.Text="Unable to open this folder";Message(ex.Message,true);
                    }
                }finally{
                    if(request==pending)pending=null;
                    request.Dispose();
                    if(!closed)CheckReady();
                }
            }
            void Back(){
                if(history.Count>0)Visit(history.Pop(),false);
            }
            void Up(){
                if(current==null)return;
                var parent=Directory.GetParent(current);if(parent!=null)Visit(parent.FullName);
            }
            async void ChoosePath(){
                if(sending || pending!=null || current==null || items==null || closed)return;
                if(!pathsEqual.Equals(pathBox.Text,current)){Visit(pathBox.Text);return;}
                string[] paths;
                try{
                    var selected=list.SelectedItems.Cast<Row>().ToArray();
                    if(selected.Length==1 && selected[0].Folder && !folders && !copyPath){Visit(selected[0].Full);return;}
                    if(selected.Length>1 && selected.Any(r=>r.Folder))throw new IOException("Select files from one folder.");
                    paths=selected.Length>0?selected.Select(r=>r.Full).ToArray():
                        new[]{folders && name.Text.Trim()==""?current:Resolve(name.Text,current)};
                    if(paths.Length==1 && !folders && Path.GetFileName(paths[0]).IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                        throw new IOException("Enter a valid file name.");
                    sending=true;((FrameworkElement)Content).IsEnabled=false;
                    bool directory=await Task.Run(()=>{
                        if(paths.Length==1 && Directory.Exists(paths[0]))return true;
                        if(folders)throw new IOException("Choose an existing folder.");
                        if(saving){
                            if(!Directory.Exists(Path.GetDirectoryName(paths[0])))throw new IOException("Choose an existing destination folder.");
                        }else if(paths.Any(p=>!File.Exists(p)))throw new IOException("Choose an existing file.");
                        return false;
                    });
                    if(closed)return;
                    if(directory && !folders && !copyPath){sending=false;Visit(paths[0]);return;}
                    if(await submit(paths)){if(!closed)Close();}
                    else if(!closed)Message(copyPath?"Could not copy the path. Try again.":"Could not send the path. Try again or use the original dialog.",true);
                }catch(Exception ex){if(!closed)Message(ex.Message,true);}
                finally{sending=false;if(!closed){((FrameworkElement)Content).IsEnabled=true;CheckReady();}}
            }
            Border FolderEditor(){
                var row=new DockPanel{Margin=new Thickness(16,0,16,10)};
                Place(row,Command("Create","Create folder",CreateFolder,true),Dock.Right);
                Place(row,Command("Cancel","Cancel new folder",EndFolder),Dock.Right);
                row.Children.Add(FieldFrame(newName));
                newName.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;CreateFolder();}};
                return new Border{Child=row,Visibility=Visibility.Collapsed};
            }
            void StartFolder(){
                if(current==null || items==null || sending)return;
                if(!pathsEqual.Equals(pathBox.Text,current)){Visit(pathBox.Text);return;}
                creation.Visibility=Visibility.Visible;newName.Text="New folder";newName.Focus();newName.SelectAll();
            }
            void EndFolder(){creation.Visibility=Visibility.Collapsed;name.Focus();Message(help);}
            async void CreateFolder(){
                if(sending || current==null || pending!=null || creation.Visibility!=Visibility.Visible)return;
                if(!pathsEqual.Equals(pathBox.Text,current)){Visit(pathBox.Text);return;}
                try{
                    string value=newName.Text.Trim();
                    if(value.Length==0 || value.EndsWith(".") || value.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                        throw new IOException("Enter a single folder name.");
                    var target=Path.Combine(current,value);
                    sending=true;((FrameworkElement)Content).IsEnabled=false;
                    await Task.Run(()=>{
                        if(Directory.Exists(target) || File.Exists(target))throw new IOException("That name is already in use.");
                        Directory.CreateDirectory(target);
                    });
                    if(!closed){sending=false;EndFolder();Visit(target);}
                }catch(Exception ex){if(!closed)Message(ex.Message,true);}
                finally{sending=false;if(!closed)((FrameworkElement)Content).IsEnabled=true;}
            }
            void KeysForPicker(object sender,KeyEventArgs e){
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                var mods=Keyboard.Modifiers;
                if(key==Key.Escape){
                    if(creation.Visibility==Visibility.Visible)EndFolder();else Close();
                }else if(sending)return;
                else if(mods==ModifierKeys.Control && key==Key.L){pathBox.Focus();pathBox.SelectAll();}
                else if(mods==ModifierKeys.Control && key==Key.F){filter.Focus();filter.SelectAll();}
                else if(key==Key.F5)Visit(current,false);
                else if(mods==ModifierKeys.Alt && key==Key.Left)Back();
                else if(mods==ModifierKeys.Alt && key==Key.Up)Up();
                else if((mods==(ModifierKeys.Control|ModifierKeys.Shift)) && key==Key.N && (saving || folders))StartFolder();
                else if(list.IsKeyboardFocusWithin && key==Key.Back)Up();
                else if(list.IsKeyboardFocusWithin && key==Key.Enter){
                    if(list.SelectedItems.Count==1)ActivateRow(list.SelectedItem as Row);
                    else ChoosePath();
                }else return;
                e.Handled=true;
            }
        }
    }
}
