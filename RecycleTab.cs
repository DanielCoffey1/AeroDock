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
            internal string Id;
        }
        internal bool SpecialPage {get{return InPc || InBin;}}
        bool InPc {get{return Current!=null && Current.Path==pcTitle;}}
        ScrollViewer pcView;
        void OpenPc(){
            var page=pages.FirstOrDefault(p=>p.Path==pcTitle);
            if(page==null)NewPage(pcTitle);else Switch(page);
            pcView.Focus();
        }
        void RenderPc(){
            if(!InPc)return;
            if(pcView==null){
                pcView=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                ((Grid)surface.Parent).Children.Add(pcView);
            }
            var body=new StackPanel();pcView.Content=body;
            var head=new DockPanel{Margin=new Thickness(0,0,0,16)};
            Place(head,Command("Devices","Browse phones and devices in Windows",()=>WindowsView("pc")),Dock.Right);
            Place(head,Command("Refresh","Refresh drives   F5",RefreshDrives),Dock.Right);
            head.Children.Add(Heading(pcTitle,20));body.Children.Add(head);
            body.Children.Add(Heading("Folders",15));
            var links=new WrapPanel{Margin=new Thickness(0,10,0,18)};body.Children.Add(links);
            Action<string,string> link=(title,path)=>{
                if(!String.IsNullOrEmpty(path))Add(links,title,path,()=>Visit(path));
            };
            link("Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            link("Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            link("Downloads",System.IO.Path.Combine(Home,"Downloads"));
            link("Pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            link("Music",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            link("Videos",Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
            body.Children.Add(Heading("Devices and drives",15));
            var drives=new WrapPanel{Margin=new Thickness(0,10,0,12)};body.Children.Add(drives);
            foreach(var entry in storage){
                string root=entry.Key;var data=entry.Value;
                var b=Command("",root,()=>Visit(root));b.Height=90;b.Margin=new Thickness(0,0,10,10);
                var group=new StackPanel{Width=235};
                group.Children.Add(Label((String.IsNullOrEmpty(data.Item1)?"Local disk":data.Item1)+" ("+root.Substring(0,2)+")",15));
                if(data.Item3>0){
                    double used=Math.Max(0,Math.Min(1,1-data.Item2/(double)data.Item3));
                    var track=new Grid{Height=6,Background=Shade(32),Margin=new Thickness(0,10,0,7)};
                    track.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=used*235,Background=Ink(used>.9?"#FF9984":"#86D5FF")});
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
            binPanel=new DockPanel();
            ((Grid)surface.Parent).Children.Add(binPanel);
            var title=new DockPanel{Margin=new Thickness(2,0,2,12)};
            binSearch=Field("Filter deleted items");binSearch.Width=166;
            Place(title,binSearch,Dock.Right);title.Children.Add(Heading("Recycle Bin",18));Place(binPanel,title,Dock.Top);
            var bar=new WrapPanel{Margin=new Thickness(0,0,0,10)};
            Add(bar,"Restore","Restore selected items to their original locations",()=>BinAction("undelete"),true);
            Add(bar,"Delete permanently","Permanently delete selected items",()=>BinAction("delete"));
            Add(bar,"Empty Recycle Bin","Empty the entire Recycle Bin on all drives",()=>BinAction("empty"));
            Add(bar,"Refresh","Reload deleted items   F5",()=>LoadBin());
            Place(binPanel,bar,Dock.Top);
            binStatus=Label("",12);binStatus.Foreground=Ink("#AFC5DA");binStatus.Margin=new Thickness(6,10,0,2);
            Place(binPanel,binStatus,Dock.Bottom);
            binList=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,
                HeadersVisibility=DataGridHeadersVisibility.Column,EnableRowVirtualization=true,RowHeight=38,
                GridLinesVisibility=DataGridGridLinesVisibility.None,BorderThickness=new Thickness(0),Foreground=Brushes.White,
                Background=grid.Background,RowBackground=grid.RowBackground,AlternatingRowBackground=grid.AlternatingRowBackground,
                FontSize=14,ColumnHeaderStyle=grid.ColumnHeaderStyle};
            binList.Resources[SystemColors.HighlightBrushKey]=Ink("#305577");
            binList.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=Ink("#32455A");
            VirtualizingPanel.SetVirtualizationMode(binList,VirtualizationMode.Recycling);
            Action<string,string,double,string> column=(label,key,width,format)=>binList.Columns.Add(new DataGridTextColumn{
                Header=label,Binding=new Binding(key){StringFormat=format},SortMemberPath=key,MinWidth=105,
                Width=width<0?new DataGridLength(-width,DataGridLengthUnitType.Star):new DataGridLength(width),
                ElementStyle=TextStyle(Brushes.White)});
            column("Name","Name",-1,null);column("Original location","From",-1.15,null);
            column("Date deleted","DeletedAt",172,"{0:g}");column("Type","Kind",126,null);column("Bytes","Bytes",105,"{0:N0}");
            binPanel.Children.Add(binList);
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
        void BinCount(){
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
            binList.ItemsSource=null;binStatus.Text="Loading deleted items…";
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
