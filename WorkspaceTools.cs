using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

partial class AeroDock {
    sealed partial class Pane {

        sealed class RenameStep {
            internal string Before,After;
            internal bool Folder;
            internal void Rename(bool undo){
                string a=undo?After:Before,b=undo?Before:After;
                if(Folder)Directory.Move(a,b);else File.Move(a,b);
            }
        }
        static List<RenameStep> PlanBatch(Row[] selected,string title,int start,int mode,string replacement){
            if(String.IsNullOrEmpty(title) || (mode==0 && String.IsNullOrWhiteSpace(title)))
                throw new IOException(mode==1?"Enter text to find.":"Enter a name or text.");
            if(start<0 || start>99999999)throw new IOException("Choose a starting number from 0 to 99999999.");
            var jobs=new List<RenameStep>();int number=start;
            var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int width=Math.Max(2,(start+selected.Length-1).ToString().Length);
            foreach(var item in selected){
                string original=Path.GetFileName(item.Full);
                string suffix=item.Folder || original.LastIndexOf('.')<=0?"":Path.GetExtension(original);
                string stem=original.Substring(0,original.Length-suffix.Length);
                if(mode==0)stem=title+" "+number.ToString("D"+width);
                else if(mode==1)stem=stem.Replace(title,replacement);
                else if(mode==2)stem=title+stem;
                else stem+=title;
                string leaf=stem+suffix;
                if(String.IsNullOrWhiteSpace(stem) || leaf.Length>255 || leaf.Trim()!=leaf || leaf.EndsWith(".") ||
                    leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                    System.Text.RegularExpressions.Regex.IsMatch(leaf,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9]) *(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    throw new IOException("Invalid name for "+original);
                string dest=Path.Combine(Path.GetDirectoryName(item.Full),leaf);
                if(dest.Length>=260)throw new IOException("A destination path is too long.");
                if(!targets.Add(dest))throw new IOException("Duplicate name: "+leaf);
                if(dest!=item.Full && String.Equals(dest,item.Full,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Case-only changes aren't supported in bulk rename.");
                jobs.Add(new RenameStep{Before=item.Full,After=dest,Folder=item.Folder});
                number++;
            }
            return jobs;
        }
        static void ApplyBatch(List<RenameStep> jobs){
            var pending=jobs.Where(x=>x.Before!=x.After).ToList();
            foreach(var step in pending){
                if(File.Exists(step.After) || Directory.Exists(step.After))throw new IOException("Already exists: "+step.After);
                if(step.Folder?!Directory.Exists(step.Before):!File.Exists(step.Before))throw new IOException("Missing item: "+step.Before);
            }
            var completed=new Stack<RenameStep>();
            try{
                foreach(var step in pending){step.Rename(false);completed.Push(step);}
            }catch(Exception ex){
                var failed=new List<string>();
                foreach(var step in completed)try{step.Rename(true);}catch(Exception){failed.Add(step.After);}
                if(failed.Count!=0)throw new IOException(ex.Message+"\nCould not restore "+failed.Count+" item(s):\n"+String.Join("\n",failed.Take(6)));
                throw;
            }
        }
        void BatchRename(){
            if(busy || SpecialPage)return;
            if(Selection.Count<2){status.Text="Select at least two files or folders to bulk rename.";return;}
            if(Searching){MessageBox.Show(host,"Open the containing folder before renaming multiple items.","AeroFiles");return;}
            var chosen=new HashSet<Row>(Selection.Cast<Row>());
            var selected=Listing.Items.Cast<Row>().Where(chosen.Contains).ToArray();
            var dialog=new Window{Title="Bulk rename",Owner=host,Width=650,Height=520,MinWidth=530,MinHeight=360,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#192331")};
            var body=new DockPanel{Margin=new Thickness(20)};dialog.Content=body;
            Place(body,Heading("Bulk rename  •  "+selected.Length+" items",18),Dock.Top);
            var modes=Bar();modes.Margin=new Thickness(0,12,0,0);Place(body,modes,Dock.Top);
            int mode=0;
            var replacement=Field("Replace with");replacement.Width=165;
            var replaceLabel=Label("Replace with");replaceLabel.Margin=new Thickness(10,0,8,0);
            var prompt=Label("Base name");prompt.Margin=new Thickness(0,0,8,0);
            var fields=new DockPanel{Margin=new Thickness(0,14,0,12)};
            var input=Field("Base name");var start=Field("Start at");start.Width=74;start.Text="1";
            Place(fields,start,Dock.Right);var caption=Label("Start at");caption.Margin=new Thickness(12,0,8,0);Place(fields,caption,Dock.Right);
            Place(fields,replacement,Dock.Right);Place(fields,replaceLabel,Dock.Right);
            Place(fields,prompt,Dock.Left);fields.Children.Add(input);Place(body,fields,Dock.Top);
            var info=Label("Extensions stay unchanged. Existing items are never overwritten.",13);
            info.Margin=new Thickness(0,0,0,12);Place(body,info,Dock.Top);
            var actions=Bar();actions.HorizontalAlignment=HorizontalAlignment.Right;actions.Margin=new Thickness(0,14,0,0);
            Add(actions,"Cancel","Cancel",()=>dialog.Close());
            var confirm=Command("Rename "+selected.Length+" items","Apply these names",delegate{},true);
            actions.Children.Add(confirm);Place(body,actions,Dock.Bottom);
            var list=new ListBox{Background=Ink("#121A24"),Foreground=Brushes.White,BorderThickness=new Thickness(0),FontSize=14};
            body.Children.Add(list);
            List<RenameStep> plan=null;
            Action update=()=>{
                try{
                    int n=1;if(mode==0 && !Int32.TryParse(start.Text,out n))throw new IOException("Enter a starting number.");
                    plan=PlanBatch(selected,input.Text,n,mode,replacement.Text);
                    list.ItemsSource=plan.Select(x=>Path.GetFileName(x.Before)+"     →     "+Path.GetFileName(x.After)).ToArray();
                    int count=plan.Count(x=>x.Before!=x.After);
                    confirm.Content="Rename "+count+" item"+(count==1?"":"s");
                    info.Text=(mode==1?"Case-sensitive. ":"")+"Extensions stay unchanged. "+(count==0?"No changes.":"Existing items are never overwritten.");
                    confirm.IsEnabled=count>0;
                }catch(Exception ex){info.Text=ex.Message;list.ItemsSource=null;confirm.IsEnabled=false;}
            };
            bool working=false;
            confirm.Click+=async (s,e)=>{
                if(working || plan==null)return;
                working=true;modes.IsEnabled=actions.IsEnabled=fields.IsEnabled=false;
                try{
                    await Task.Run(()=>ApplyBatch(plan));
                    var changed=plan.Where(x=>x.Before!=x.After).ToArray();
                    TransferQueue.RecordRename(changed.Select(x=>x.Before).ToArray(),changed.Select(x=>x.After).ToArray());
                    working=false;dialog.Close();LoadRows(plan[0].After);
                }catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Batch rename");}
                finally{working=false;modes.IsEnabled=actions.IsEnabled=fields.IsEnabled=true;}
            };
            dialog.Closing+=(s,e)=>e.Cancel=working;
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            var debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(130)};
            debounce.Tick+=(s,e)=>{debounce.Stop();update();};
            dialog.Closed+=(s,e)=>debounce.Stop();
            TextChangedEventHandler edited=(s,e)=>{
                plan=null;confirm.IsEnabled=false;debounce.Stop();debounce.Start();
            };
            input.TextChanged+=edited;start.TextChanged+=edited;replacement.TextChanged+=edited;
            Action<int> choose=i=>{
                mode=i;
                for(int j=0;j<modes.Children.Count;j++)modes.Children[j].Opacity=i==j?1:.65;
                start.Visibility=caption.Visibility=i==0?Visibility.Visible:Visibility.Collapsed;
                replacement.Visibility=replaceLabel.Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
                prompt.Text=new[]{"Base name","Find","Prefix","Suffix"}[i];
                input.ToolTip=prompt.Text;System.Windows.Automation.AutomationProperties.SetName(input,prompt.Text);
                input.Text=i==0?"Item":"";input.SelectAll();input.Focus();debounce.Stop();update();
            };
            Add(modes,"Number","Number in display order",()=>choose(0));
            Add(modes,"Find and replace","Replace matching text",()=>choose(1));
            Add(modes,"Prefix","Add text before names",()=>choose(2));
            Add(modes,"Suffix","Add text before extensions",()=>choose(3));
            choose(0);
            busy=true;try{dialog.ShowDialog();}finally{busy=false;}
        }
        string DropFolder(DragEventArgs e){
            if(busy || !e.Data.GetDataPresent(DataFormats.FileDrop) || (e.AllowedEffects&DragDropEffects.Copy)==0)return null;
            var element=ItemsControl.ContainerFromElement(Listing,e.OriginalSource as DependencyObject) as FrameworkElement;
            var row=element==null?null:element.DataContext as Row;
            if(row!=null && row.Folder)return row.Full;
            return ownDrag || Searching?null:Current.Path;
        }
        void FileDrop(object sender,DragEventArgs e){
            e.Handled=true;
            string folder=DropFolder(e);
            e.Effects=DragDropEffects.None;
            if(folder==null)return;
            try{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files==null || files.Length==0 || WithinSelection(folder,files))return;
                if(MessageBox.Show(host,"Copy "+files.Length+" item(s) into "+folder+"?","AeroFiles",
                    MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                e.Effects=DragDropEffects.Copy;Run(2,files,false,folder);
            }catch(Exception ex){MessageBox.Show(host,ex.Message,"AeroFiles");}
        }
        readonly List<Page> recentlyClosed=new List<Page>();
        void RestoreTab(){
            if(recentlyClosed.Count==0)return;
            int last=recentlyClosed.Count-1;
            var p=recentlyClosed[last];recentlyClosed.RemoveAt(last);
            pages.Add(p);Switch(p);FocusList();
        }
        void TabOptions(Button button,Page page){
            var menu=new ContextMenu();button.ContextMenu=menu;
            Action<string,Action> option=(title,run)=>{
                var entry=new MenuItem{Header=title};entry.Click+=(s,e)=>run();menu.Items.Add(entry);
            };
            option("Duplicate tab",()=>NewPage(page.Path));
            option("Open in other pane",()=>{
                if(host.RightPane==null)host.ToggleSplit();
                var other=host.LeftPane==this?host.RightPane:host.LeftPane;
                other.Visit(page.Path);other.FocusList();
            });
            option("Close other tabs",()=>{
                foreach(var p in pages.Where(x=>x!=page).ToList()){recentlyClosed.Add(p);pages.Remove(p);}
                while(recentlyClosed.Count>20)recentlyClosed.RemoveAt(0);
                Switch(page);
            });
            option("Reopen closed tab    Ctrl+Shift+T",RestoreTab);
            option("Close tab",()=>ClosePage(page));
            button.PreviewMouseDown+=(s,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;ClosePage(page);}};
        }

        readonly Dictionary<string,Tuple<string,long,long>> storage=new Dictionary<string,Tuple<string,long,long>>();
        int driveRequest;
        async void RefreshDrives(){
            int request=++driveRequest;
            try{
                var info=await Task.Run(()=>{
                    var result=new Dictionary<string,Tuple<string,long,long>>();
                    foreach(var d in DriveInfo.GetDrives()){
                        try{
                            if(d.DriveType==DriveType.Network)result[d.Name]=Tuple.Create("Mapped drive",0L,0L);
                            else if(NameIndex.LocalType(d.DriveType) && d.IsReady)
                                result[d.Name]=Tuple.Create(d.VolumeLabel,d.AvailableFreeSpace,d.TotalSize);
                        }catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                    return result;
                });
                if(closed || driveRequest!=request)return;
                storage.Clear();foreach(var pair in info)storage[pair.Key]=pair.Value;
                Sidebar();RenderPc();
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static string Amount(long n){
            double value=n;int unit=0;
            while(value>=1024 && unit<5){value/=1024;unit++;}
            return value.ToString("0.#")+" "+new[]{"B","KB","MB","GB","TB","PB"}[unit];
        }
        void DriveLinks(){
            foreach(var pair in storage){
                string root=pair.Key;var data=pair.Value;
                var button=Command("",root,()=>Visit(root));button.Height=data.Item3>0?61:34;
                button.Margin=new Thickness(0,2,0,2);
                var group=new StackPanel{Width=124};
                group.Children.Add(Label(root.Substring(0,2)+"   "+(data.Item1.Length==0?"Local disk":data.Item1),13));
                if(data.Item3>0){
                    double used=Math.Max(0,Math.Min(1,1-data.Item2/(double)data.Item3));
                    var track=new Grid{Height=4,Background=Shade(32),Margin=new Thickness(0,6,0,4)};
                    track.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=used*124,
                        Background=Ink(used>.9?"#FF9984":"#86D5FF")});
                    group.Children.Add(track);group.Children.Add(Label(Amount(data.Item2)+" free",11));
                }
                button.Content=group;side.Children.Add(button);
            }
            var bin=Command("Recycle Bin","View deleted items in AeroFiles",OpenBin,InBin);
            bin.Margin=new Thickness(0,10,0,0);side.Children.Add(bin);
        }
        readonly StackPanel information=new StackPanel{Width=192,Margin=new Thickness(12,0,0,0)};
        readonly ScrollViewer inspector=new ScrollViewer{Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        readonly TextBlock selectionInfo=Label("",12);
        bool queued;
        internal void ShowInformation(){
            inspector.Visibility=inspector.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
            Fit();UpdateInformation();
        }
        void UpdateInformation(){
            if(queued)return;
            queued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                queued=false;if(closed)return;
                int count=Selection.Count;
                var item=One;
                long bytes=0;int sized=0;
                foreach(Row row in Selection)if(row.Bytes.HasValue){bytes+=row.Bytes.Value;sized++;}
                selectionInfo.Text=count==0?"":count.ToString("N0")+" selected"+(sized==0?"":"   •   "+Amount(bytes));
                information.Children.Clear();
                if(inspector.Visibility!=Visibility.Visible)return;
                Action<string,string> detail=(name,value)=>{
                    var title=Label(name,11);title.Foreground=Ink("#91BAD5");title.Margin=new Thickness(0,15,0,4);
                    information.Children.Add(title);
                    var line=Label(value,13);line.TextWrapping=TextWrapping.Wrap;line.ToolTip=value;
                    information.Children.Add(line);
                };
                information.Children.Add(Heading("Details",16));
                if(count==1 && item!=null){
                    var picture=Thumbnail(item,158);picture.Margin=new Thickness(0,18,0,2);information.Children.Add(picture);
                    detail("NAME",item.Name);
                    detail("LOCATION",item.Full.Substring(0,Math.Max(3,item.Full.LastIndexOf('\\'))));
                    if(!String.IsNullOrEmpty(item.CloudState))detail("AVAILABILITY",item.CloudState);
                    if(item.Bytes.HasValue)detail("SIZE",Amount(item.Bytes.Value)+"  ("+item.Bytes.Value.ToString("N0")+" bytes)");
                    if(item.Modified.HasValue)detail("MODIFIED",item.Modified.Value.ToString("g"));
                    var preview=Command("Quick preview","Quick preview",PreviewFile);preview.Margin=new Thickness(0,18,0,0);information.Children.Add(preview);
                }else if(count>1){
                    detail("SELECTION",selectionInfo.Text);
                    detail("FOLDERS",Selection.Cast<Row>().Count(x=>x.Folder).ToString("N0"));
                    detail("FILES",Selection.Cast<Row>().Count(x=>!x.Folder).ToString("N0"));
                    detail("SIZE","Includes files with known sizes. Folder contents are excluded.");
                }else if(Current!=null){
                    detail("FOLDER",Current.Path);detail("ITEMS",Listing.Items.Count.ToString("N0"));
                }
            }));
        }
        bool showHidden=true;
        string orderBy="";
        bool descending;
        void SortRows(string key,bool reverse){
            orderBy=key;descending=reverse;
            if(Listing.ItemsSource!=null)ApplySort();
        }
        void ApplySort(){
            using(Listing.Items.DeferRefresh()){
                Listing.Items.SortDescriptions.Clear();
                if(orderBy.Length>0){
                    Listing.Items.SortDescriptions.Add(new SortDescription("Folder",ListSortDirection.Descending));
                    Listing.Items.SortDescriptions.Add(new SortDescription(orderBy,descending?ListSortDirection.Descending:ListSortDirection.Ascending));
                    if(orderBy!="Name")Listing.Items.SortDescriptions.Add(new SortDescription("Name",ListSortDirection.Ascending));
                }
            }
            foreach(var col in grid.Columns)
                col.SortDirection=orderBy.Length>0 && col.SortMemberPath==orderBy?(descending?ListSortDirection.Descending:ListSortDirection.Ascending):(ListSortDirection?)null;
        }
        void WorkspaceOptions(){
            viewMenu.Items.Add(new Separator());
            var sort=new MenuItem{Header="Sort by"};
            foreach(string key in new[]{"","Name","Location","Modified","Bytes"}){
                var entry=new MenuItem{Header=key==""?"Default":key=="Location"?"Type / location":key=="Bytes"?"Size":key};
                entry.Click+=(s,e)=>SortRows(key,descending);
                sort.SubmenuOpened+=(s,e)=>{entry.IsChecked=orderBy==key;entry.IsEnabled=!Searching || (key!="Modified" && key!="Bytes");};
                sort.Items.Add(entry);
            }
            var reverse=new MenuItem{Header="Descending",IsCheckable=true};
            reverse.Click+=(s,e)=>SortRows(orderBy==""?"Name":orderBy,reverse.IsChecked);
            sort.SubmenuOpened+=(s,e)=>reverse.IsChecked=descending;
            sort.Items.Add(new Separator());sort.Items.Add(reverse);viewMenu.Items.Add(sort);
            var hidden=new MenuItem{Header="Show hidden items in folders",IsCheckable=true,IsChecked=showHidden};
            hidden.Click+=(s,e)=>{showHidden=hidden.IsChecked;if(!Searching)LoadRows();};
            viewMenu.Items.Add(hidden);
            var info=new MenuItem{Header="Details pane",InputGestureText="Alt+Shift+D"};
            info.Click+=(s,e)=>ShowInformation();viewMenu.Items.Add(info);
            viewMenu.Opened+=(s,e)=>info.IsChecked=inspector.Visibility==Visibility.Visible;
            grid.Sorting+=(s,e)=>{
                e.Handled=true;string key=e.Column.SortMemberPath;
                if(!String.IsNullOrEmpty(key))SortRows(key,key==orderBy?!descending:key=="Modified" || key=="Bytes");
            };
            grid.SelectionChanged+=(s,e)=>UpdateInformation();tiles.SelectionChanged+=(s,e)=>UpdateInformation();
        }
        static ScrollViewer Scroller(DependencyObject root){
            if(root is ScrollViewer)return (ScrollViewer)root;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var match=Scroller(VisualTreeHelper.GetChild(root,i));if(match!=null)return match;
            }
            return null;
        }
    }
}
