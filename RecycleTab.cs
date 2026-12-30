using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

partial class AeroDock {
    sealed partial class Pane {
        const string BinPath="Recycle Bin";
        internal bool InBin {get{return Current!=null && Current.Path==BinPath;}}
        DockPanel binPanel;
        DataGrid binList;
        TextBlock binStatus;
        TextBox binSearch;
        FrameworkElement[] ordinary;
        bool binBusy;
        int binVersion;
        sealed class Deleted {
            public string Name{get;set;}
            public string From{get;set;}
            public DateTime? DeletedAt{get;set;}
            public string Kind{get;set;}
            public long? Bytes{get;set;}
            public string FileSize{get{return Bytes.HasValue?Amount(Bytes.Value):"";}}
            internal string Id;
        }
        internal bool SpecialPage {get{return InPc || InBin;}}
        bool InPc {get{return Current!=null && Current.Path==pcTitle;}}
        ScrollViewer pcView;
        TextBox pcSearch;
        void SearchPc(){
            var q=pcSearch.Text.Trim();
            if(q==""){pcSearch.Focus();return;}
            searchTree=false;searchKind=0;searchSuffix="";searchContents=false;
            filterControl.ToolTip="Search options   •   All local drives";filterControl.Content=Glyph("\uE71C",15,Violet);
            var page=new Page{Path=Home,Term=q};pages.Add(page);Switch(page);
            search.Focus();search.SelectAll();
        }
        void OpenPc(){
            var page=pages.FirstOrDefault(p=>p.Path==pcTitle);
            if(page==null)NewPage(pcTitle);else Switch(page);
            pcView.Focus();
        }
        void RenderPc(){
            if(!InPc)return;
            if(pcView==null){
                pcView=new ScrollViewer{Margin=new Thickness(10,17,8,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                ((Grid)surface.Parent).Children.Add(pcView);
            }
            var body=new StackPanel();pcView.Content=body;
            var head=new DockPanel{Margin=new Thickness(0,0,10,20)};
            Place(head,Tool("\uE8CC","Browse phones and devices in Windows",()=>WindowsView("pc"),"Devices"),Dock.Right);
            Place(head,Tool("\uE72C","Refresh drives   F5",RefreshDrives),Dock.Right);
            head.Children.Add(Heading(pcTitle,21));body.Children.Add(head);
            if(pcSearch==null){
                pcSearch=Field("Search all drives   Ctrl+F");
                pcSearch.Background=Brushes.Transparent;
                pcSearch.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){SearchPc();e.Handled=true;}else if(e.Key==Key.Escape)pcSearch.Clear();};
            }
            var old=pcSearch.Parent as Grid;if(old!=null)old.Children.Remove(pcSearch);
            var find=new DockPanel();
            var glass=Glyph("\uE721",16);glass.Margin=new Thickness(13,0,2,0);Place(find,glass,Dock.Left);
            var go=Tool("\uE72A","Start search   Enter",SearchPc);go.Margin=new Thickness(0,0,4,0);Place(find,go,Dock.Right);
            var input=new Grid();input.Children.Add(pcSearch);
            var prompt=Caption("Search all drives",13);prompt.IsHitTestVisible=false;prompt.Margin=new Thickness(11,0,0,0);
            var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));
            var empty=new DataTrigger{Binding=new Binding("Text"){Source=pcSearch},Value=""};empty.Setters.Add(new Setter(VisibilityProperty,Visibility.Visible));
            style.Triggers.Add(empty);prompt.Style=style;input.Children.Add(prompt);find.Children.Add(input);
            var field=FieldFrame(find);field.Height=43;field.Margin=new Thickness(0,0,12,24);body.Children.Add(field);
            field.PreviewMouseDown+=(s,e)=>{if(!go.IsMouseOver)pcSearch.Focus();};
            body.Children.Add(Caption("Folders",14,Muted,true));
            var links=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,12,0,22)};
            links.SizeChanged+=(s,e)=>links.Columns=links.ActualWidth>565?3:links.ActualWidth>374?2:1;
            body.Children.Add(links);
            Action<string,string> link=(title,path)=>{
                if(String.IsNullOrEmpty(path))return;
                var entry=Command("",path,()=>Visit(path));Flat(entry);
                entry.Height=90;entry.Margin=new Thickness(0,0,12,12);
                var row=Lineup();row.Children.Add(LibraryIcon(title,52));
                var caption=Caption(title,14,Text,true);caption.Margin=new Thickness(15,0,0,0);row.Children.Add(caption);
                entry.Content=row;
                entry.Background=Ink("#242633");entry.MouseLeave+=(s,e)=>entry.Background=Ink("#242633");
                links.Children.Add(entry);
            };
            link("Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            link("Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            link("Downloads",System.IO.Path.Combine(Home,"Downloads"));
            link("Pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            link("Music",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            link("Videos",Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
            body.Children.Add(Caption("Devices and drives",14,Muted,true));
            var drives=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,12,0,12)};
            drives.SizeChanged+=(s,e)=>drives.Columns=drives.ActualWidth>=610?2:1;
            body.Children.Add(drives);
            foreach(var entry in storage){
                string root=entry.Key;var data=entry.Value;
                var b=Command("",root,()=>Visit(root));b.Background=Ink("#272937");b.MouseLeave+=(s,e)=>b.Background=Ink("#272937");b.Height=108;b.Padding=new Thickness(0);b.Margin=new Thickness(0,0,12,12);
                var group=new StackPanel{Width=228};b.SizeChanged+=(s,e)=>group.Width=Math.Max(110,b.ActualWidth-46);
                var headRow=Lineup();var mark=Glyph("\uEDA2",17,Violet);mark.Margin=new Thickness(0,0,10,0);headRow.Children.Add(mark);
                headRow.Children.Add(Label((String.IsNullOrEmpty(data.Item1)?"Local disk":data.Item1)+" ("+root.Substring(0,2)+")",15));group.Children.Add(headRow);
                if(data.Item3>0){
                    double used=Math.Max(0,Math.Min(1,1-data.Item2/(double)data.Item3));
                    var track=new Grid{Height=6,Background=Shade(32),Margin=new Thickness(0,10,0,7)};
                    track.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=used*235,CornerRadius=new CornerRadius(3),Background=used>.9?(Brush)Ink("#FF9984"):Fade("#9285F1","#E1B2F7",0)});
                    track.SizeChanged+=(s,e)=>((Border)track.Children[0]).Width=used*track.ActualWidth;
                    group.Children.Add(track);group.Children.Add(Label(Amount(data.Item2)+" free of "+Amount(data.Item3),12));
                }
                b.Content=group;drives.Children.Add(b);
            }
        }
        void OpenBin(){
            var page=pages.FirstOrDefault(p=>p.Path==BinPath);
            if(page==null)NewPage(BinPath);else Switch(page);
            binList.Focus();
        }
        void BinLayout(){
            foreach(var element in ordinary)element.Visibility=SpecialPage?Visibility.Collapsed:Visibility.Visible;
            if(pcView!=null)pcView.Visibility=InPc?Visibility.Visible:Visibility.Collapsed;
            if(binPanel!=null)binPanel.Visibility=InBin?Visibility.Visible:Visibility.Collapsed;
            if(!InBin){binVersion++;return;}
            if(binPanel!=null)return;
            binPanel=new DockPanel{Margin=new Thickness(9,16,8,6)};
            ((Grid)surface.Parent).Children.Add(binPanel);
            var title=new DockPanel{Margin=new Thickness(2,0,2,12)};
            binSearch=Field("Filter deleted items");binSearch.Width=166;
            var filter=new Grid();var hint=Caption("Filter deleted items",13);hint.Margin=new Thickness(11,0,0,0);hint.IsHitTestVisible=false;filter.Children.Add(binSearch);binSearch.Background=Brushes.Transparent;filter.Children.Add(hint);binSearch.TextChanged+=(s,e)=>hint.Visibility=binSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Place(title,FieldFrame(filter),Dock.Right);title.Children.Add(Heading("Recycle Bin",18));Place(binPanel,title,Dock.Top);
            var bar=new WrapPanel{Margin=new Thickness(0,0,0,10)};
            bar.Children.Add(Tool("\uE7A7","Restore selected items to their original locations",()=>BinAction("undelete"),"Restore",false,true));
            Add(bar,"Delete permanently","Permanently delete selected items",()=>BinAction("delete"));
            Add(bar,"Empty Recycle Bin","Empty the entire Recycle Bin on all drives",()=>BinAction("empty"));
            bar.Children.Add(Tool("\uE72C","Reload deleted items   F5",()=>LoadBin()));
            Place(binPanel,bar,Dock.Top);
            binStatus=Label("",12);binStatus.Foreground=Ink("#AFC5DA");binStatus.Margin=new Thickness(6,10,0,2);
            Place(binPanel,binStatus,Dock.Bottom);
            binList=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,
                HeadersVisibility=DataGridHeadersVisibility.Column,EnableRowVirtualization=true,RowHeight=38,
                GridLinesVisibility=DataGridGridLinesVisibility.None,BorderThickness=new Thickness(0),Foreground=Brushes.White,
                Background=grid.Background,RowBackground=grid.RowBackground,AlternatingRowBackground=grid.AlternatingRowBackground,
                FontSize=14,ColumnHeaderStyle=grid.ColumnHeaderStyle};
            binList.Resources[SystemColors.HighlightBrushKey]=Ink("#3B3655");
            binList.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Ink("#37334E");
            VirtualizingPanel.SetVirtualizationMode(binList,VirtualizationMode.Recycling);
            Action<string,string,double,string> column=(label,key,width,format)=>binList.Columns.Add(new DataGridTextColumn{
                Header=label,Binding=new Binding(key){StringFormat=format},SortMemberPath=key=="FileSize"?"Bytes":key,MinWidth=105,
                Width=width<0?new DataGridLength(-width,DataGridLengthUnitType.Star):new DataGridLength(width),
                ElementStyle=TextStyle(Ink(key=="Name"?Text:Muted))});
            column("Name","Name",-1,null);column("Original location","From",-1.15,null);
            column("Date deleted","DeletedAt",172,"{0:g}");column("Type","Kind",126,null);column("Size","FileSize",105,null);
            var bucket=new Grid();bucket.Children.Add(binList);binPanel.Children.Add(bucket);
            binBlank=Caption("Recycle Bin is empty",16,Muted,true);binBlank.IsHitTestVisible=false;binBlank.Visibility=Visibility.Collapsed;
            binBlank.HorizontalAlignment=HorizontalAlignment.Center;bucket.Children.Add(binBlank);
            binList.ContextMenu=new ContextMenu{Background=Ink("#263142"),Foreground=Brushes.White};
            Action<string,string> option=(label,verb)=>{
                var m=new MenuItem{Header=label};m.Click+=(s,e)=>BinAction(verb);binList.ContextMenu.Items.Add(m);
            };
            option("Restore","undelete");option("Delete permanently…","delete");option("Properties","properties");
            binList.PreviewMouseRightButtonDown+=(s,e)=>{
                var r=ItemsControl.ContainerFromElement(binList,e.OriginalSource as DependencyObject) as DataGridRow;
                if(r!=null && !r.IsSelected)binList.SelectedItem=r.Item;
                if(r==null)binList.UnselectAll();
            };
            binSearch.TextChanged+=(s,e)=>FilterBin();
            binList.SelectionChanged+=(s,e)=>BinCount();
        }
        TextBlock binBlank;
        void BinCount(){
            binBlank.Text=binSearch.Text.Trim()==""?"Recycle Bin is empty":"No matching items";
            binBlank.Visibility=binList.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
            binStatus.Text=binList.Items.Count+(binList.Items.Count==1?" item":" items")+"   •   "+binList.SelectedItems.Count+" selected";
        }
        void FilterBin(){
            string q=binSearch.Text.Trim();
            binList.Items.Filter=o=>{
                var d=(Deleted)o;
                return d.Name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0 || d.From.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0;
            };
            BinCount();
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr owner,string root,uint flags);
        static Task<List<Deleted>> BinWork(string verb,Deleted[] selected,IntPtr owner,CancellationToken token){
            var done=new TaskCompletionSource<List<Deleted>>();
            var thread=new Thread(()=>{
                try{
                    var rows=new List<Deleted>();
                    if(verb=="empty"){
                        int hr=SHEmptyRecycleBin(owner,null,1);
                        if(hr<0 && hr!=unchecked((int)0x800704C7))Marshal.ThrowExceptionForHR(hr);
                    }else{
                        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                        dynamic bin=shell.NameSpace(10);
                        var wanted=selected==null?null:selected.ToDictionary(x=>x.Id,StringComparer.OrdinalIgnoreCase);
                        var jobs=new List<object>();
                        foreach(dynamic item in bin.Items()){
                            token.ThrowIfCancellationRequested();
                            bool keep=false;
                            try{
                                string id=item.Path;
                                if(wanted!=null && (String.IsNullOrEmpty(id) || !wanted.ContainsKey(id)))continue;
                                var d=new Deleted{Id=id,Name=item.Name,From=Convert.ToString(item.ExtendedProperty("System.Recycle.DeletedFrom"))??"",
                                    DeletedAt=item.ExtendedProperty("System.Recycle.DateDeleted") as DateTime?};
                                if(wanted==null){
                                    d.Kind=item.Type;
                                    object size=item.ExtendedProperty("System.Size");
                                    long bytes;
                                    if(Int64.TryParse(Convert.ToString(size),out bytes))d.Bytes=bytes;
                                    rows.Add(d);
                                }else{
                                    var previous=wanted[id];
                                    if(d.Name!=previous.Name || d.From!=previous.From || d.DeletedAt!=previous.DeletedAt)continue;
                                    jobs.Add(item);keep=true;
                                }
                            }finally{if(!keep)Marshal.ReleaseComObject(item);}
                        }
                        if(wanted!=null && jobs.Count!=wanted.Count)throw new InvalidOperationException("Selection changed. Refresh and try again.");
                        foreach(dynamic item in jobs)item.InvokeVerb(verb);
                        GC.KeepAlive(shell);
                    }
                    done.SetResult(rows);
                }catch(Exception ex){done.SetException(ex);}
            }){IsBackground=true};
            thread.SetApartmentState(ApartmentState.STA);thread.Start();return done.Task;
        }
        async void LoadBin(string note=""){
            if(!InBin || binBusy)return;
            Cancel();
            int version=++binVersion;
            var request=loading=new CancellationTokenSource();
            binList.ItemsSource=null;binBlank.Visibility=Visibility.Collapsed;binStatus.Text="Loading deleted items…";
            try{
                var rows=await BinWork(null,null,IntPtr.Zero,request.Token);
                if(request.IsCancellationRequested || version!=binVersion)return;
                binList.ItemsSource=rows.OrderByDescending(x=>x.DeletedAt).ToList();FilterBin();
                if(note!="")binStatus.Text=note+"   •   "+binStatus.Text;
            }catch(Exception ex){if(!request.IsCancellationRequested)binStatus.Text=ex.Message;}
            finally{if(loading==request)loading=null;request.Dispose();}
        }
        async void BinAction(string verb){
            if(binBusy || !InBin || loading!=null)return;
            var selected=binList.SelectedItems.Cast<Deleted>().ToArray();
            if(verb!="empty" && selected.Length==0){binStatus.Text="Select an item first.";return;}
            if(verb=="properties" && selected.Length!=1){binStatus.Text="Select one item for properties.";return;}
            if(verb=="delete" || verb=="empty"){
                string prompt=verb=="empty"?"Permanently delete ALL items on every drive, including filtered items?":
                    "Permanently delete "+selected.Length+" selected item(s)?";
                if(MessageBox.Show(host,prompt+"\n\nThis cannot be undone.",BinPath,MessageBoxButton.YesNo,MessageBoxImage.Warning,
                    MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            }
            binBusy=true;binPanel.IsEnabled=false;binStatus.Text="Waiting for Windows…";
            string note="";
            try{
                await BinWork(verb,selected,new WindowInteropHelper(host).Handle,CancellationToken.None);
                await Task.Delay(600);
            }catch(Exception ex){note=ex.Message;}
            finally{binBusy=false;binPanel.IsEnabled=true;if(!closed && InBin)LoadBin(note);}
        }
    }
}
