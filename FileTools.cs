using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class AeroDock {
    sealed partial class Pane {
        static readonly SemaphoreSlim decoders=new SemaphoreSlim(3);
        static readonly HashSet<string> pictureExtensions=new HashSet<string>(
            ".jpg .jpeg .jpe .jfif .png .bmp .gif .tif .tiff .webp .heic .heif .avif".Split(' '),StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> visual=new HashSet<string>(
            pictureExtensions.Concat(".mp4 .mov .mkv .avi .wmv .pdf .mp3 .m4a .flac".Split(' ')),StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> plain=new HashSet<string>(
            ".txt .md .log .csv .json .xml .ini .cs .ps1 .py .js .ts .css .html .yaml .yml .toml .sql .cpp .h .rs .java .bat .cmd .config".Split(' '),StringComparer.OrdinalIgnoreCase);
        static bool LocalMedia(string path){
            if(path.Length>=260 || path.StartsWith(@"\\") || !NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType))return false;
            return (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0;
        }
        static async Task<ImageSource> PictureAsync(string path,int size,CancellationToken token){
            await decoders.WaitAsync(token);
            try{
                return await Task.Run(()=>LocalMedia(path)?Native.Icon(path,size,8):null,token);
            }finally{decoders.Release();}
        }
        // Bounded in-memory cache shared by tabs. Entries are invalidated by
        // file metadata and never written to the user's folder.
        static readonly Dictionary<string,ImageSource> imageCache=new Dictionary<string,ImageSource>();
        static async Task<ImageSource> RowImage(Row row,int size,bool media,CancellationToken token){
            string key=row.Full+"\0"+row.Modified.GetValueOrDefault().Ticks+"|"+row.Bytes+"|"+size;
            ImageSource image;
            if(row.Modified.HasValue && imageCache.TryGetValue(key,out image))return image;
            if(media)image=await PictureAsync(row.Full,Math.Max(48,size*2),token);
            else{
                await decoders.WaitAsync(token);
                try{image=await Task.Run(()=>LocalMedia(row.Full)?Native.Icon(row.Full,Math.Max(32,size),4):null,token);}
                finally{decoders.Release();}
            }
            if(image!=null && row.Modified.HasValue && !token.IsCancellationRequested){
                if(imageCache.Count>=160)imageCache.Remove(imageCache.Keys.First());
                imageCache[key]=image;
            }
            return image;
        }
        static FrameworkElement Thumbnail(Row row,int size=40){
            var placeholder=Picture(FileArt(row.Folder,row.Name),size==40?24:size*.84,size==40?23:size*.8);
            if(row.Folder){
                if(size>40 && new[]{"Desktop","Documents","Downloads","Pictures","Videos","Music"}.Contains(row.Name))
                    return LibraryIcon(row.Name,size*.84);
                return placeholder;
            }
            string ext=Path.GetExtension(row.Name);
            bool media=visual.Contains(ext);
            if(!media && !String.Equals(ext,".exe",StringComparison.OrdinalIgnoreCase))return placeholder;
            var frame=new Grid{Width=size==40?29:size,Height=size==40?29:size};frame.Children.Add(placeholder);
            CancellationTokenSource source=null;
            frame.Loaded+=async (s,e)=>{
                if(source!=null || frame.Children[0]!=placeholder)return;
                var job=source=new CancellationTokenSource();
                try{
                    await Task.Delay(65,job.Token);
                    var image=await RowImage(row,size,media,job.Token);
                    if(image!=null && !job.IsCancellationRequested){
                        frame.Children.Clear();frame.Children.Add(new Image{Source=image,Stretch=Stretch.Uniform});
                    }
                }catch(Exception){/* Keep the standard icon for unsupported formats. */}
                finally{if(source==job)source=null;job.Dispose();}
            };
            frame.Unloaded+=(s,e)=>{if(source!=null){source.Cancel();source=null;}};
            return frame;
        }
        static string TextSample(string path){
            if(!LocalMedia(path))return null;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream,true)){
                char[] chars=new char[32769];int n=reader.ReadBlock(chars,0,chars.Length);
                return new string(chars,0,Math.Min(32768,n))+(n>32768?"\n\n… Preview truncated":"");
            }
        }
        internal void PreviewFile(){
            var row=One;
            if(row==null){status.Text="Select an item to preview.";return;}
            var popup=new Window{Owner=host,Title="Quick preview",WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=Math.Min(host.ActualWidth*.86,940),Height=Math.Min(host.ActualHeight*.86,680),
                Background=Ink("#181A24"),ShowInTaskbar=false};
            var body=new DockPanel{Margin=new Thickness(18)};popup.Content=body;
            var title=Heading(row.Name,19);title.Margin=new Thickness(0,0,0,8);Place(body,title,Dock.Top);
            var actions=new DockPanel{Margin=new Thickness(0,10,0,0)};
            var footer=Label("Space or Esc to close",12);
            if(IsPicture(row)){
                var background=Tool("\uE91B",BackgroundAction,()=>SetBackground(row,footer),BackgroundAction);
                background.ToolTip="Apply this picture to all monitors";
                Place(actions,background,Dock.Right);
            }
            actions.Children.Add(footer);Place(body,actions,Dock.Bottom);
            var box=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
            body.Children.Add(box);
            var details=Label("Loading preview…",15);details.TextWrapping=TextWrapping.Wrap;box.Content=details;
            var cancel=new CancellationTokenSource();
            popup.Closed+=(s,e)=>cancel.Cancel();
            popup.PreviewKeyDown+=(s,e)=>{if((e.Key==Key.Space && !(Keyboard.FocusedElement is Button)) || e.Key==Key.Escape){e.Handled=true;popup.Close();}};
            popup.Loaded+=async (s,e)=>{
                try{
                    string ext=Path.GetExtension(row.Name);
                    details.Text=row.Full+"\n\n"+(row.Folder?"Folder":row.SizeText)+"   "+row.Modified;
                    if(row.Folder)return;
                    if(plain.Contains(ext)){
                        var text=await Task.Run(()=>TextSample(row.Full),cancel.Token);
                        if(text!=null && !cancel.IsCancellationRequested)box.Content=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                            Background=Ink("#242633"),Foreground=Brushes.White,FontFamily=new FontFamily("Consolas"),FontSize=15,
                            BorderThickness=new Thickness(0),Padding=new Thickness(14),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                    }else if(visual.Contains(ext)){
                        var image=await PictureAsync(row.Full,1280,cancel.Token);
                        if(image!=null && !cancel.IsCancellationRequested)box.Content=new Image{Source=image,Stretch=Stretch.Uniform};
                    }
                    if(box.Content==details)details.Text+="\n\nNo preview available for this file.";
                }catch(Exception){details.Text="Preview unavailable.\n"+row.Full;}
            };
            popup.ShowDialog();
        }

        bool ownDrag;
        void WireDrag(){
            Point start=new Point();Row pending=null;
            surface.PreviewMouseLeftButtonDown+=(s,e)=>{
                var container=ItemsControl.ContainerFromElement(Listing,e.OriginalSource as DependencyObject) as FrameworkElement;
                pending=container==null?null:container.DataContext as Row;
                start=e.GetPosition(surface);
            };
            surface.PreviewMouseLeftButtonUp+=(s,e)=>pending=null;
            surface.PreviewMouseMove+=(s,e)=>{
                if(pending==null || ownDrag || e.LeftButton!=MouseButtonState.Pressed)return;
                var delta=e.GetPosition(surface)-start;
                if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                var paths=Selection.Contains(pending)?Selected():new[]{pending.Full};
                pending=null;
                var app=(AeroDock)Application.Current;
                try{
                    ownDrag=true;app.filesDragging=true;app.UpdateVisibility();
                    DragDrop.DoDragDrop(Listing,new DataObject(DataFormats.FileDrop,paths),DragDropEffects.Copy|DragDropEffects.Link);
                }catch(Exception ex){status.Text=ex.Message;}
                finally{ownDrag=false;app.filesDragging=false;app.UpdateVisibility();}
            };
        }
    }

    bool filesDragging;
    Item PathPin(string source,bool restore){
        try{
            if(String.IsNullOrWhiteSpace(source) || source.Length>=260 || source.Length<3 ||
                source[1]!=':' || source[2]!='\\' || source.IndexOfAny(new[]{'\r','\n','\0'})>=0)return null;
            string path=Path.GetFullPath(source);
            var existing=apps.FirstOrDefault(x=>String.Equals(x.Id,path,StringComparison.OrdinalIgnoreCase));
            if(existing!=null)return existing;
            bool local=NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType);
            bool available=local && (File.Exists(path) || Directory.Exists(path));
            if(!restore && !available)return null;
            string ext=Path.GetExtension(path).ToLowerInvariant();
            string title=ext==".lnk" || ext==".url" || ext==".exe"?Path.GetFileNameWithoutExtension(path):Path.GetFileName(path);
            var pin=new Item{Name=String.IsNullOrEmpty(title)?path:title,Id=path,PathShortcut=true};
            if(IsShortcut(path) && !(available && Directory.Exists(path))){
                if(restore)RememberShortcut(pin);
                else pin.Image=ShortcutIcon(path);
            }
            if(available && pin.Image==null)pin.Image=Native.Icon(path);
            return pin;
        }catch(Exception){return null;}
    }
    void PinPaths(string[] paths,int position){
        var items=new List<Item>();
        foreach(var path in paths){
            var item=PathPin(path,false);
            if(item!=null && !pins.Contains(item) && !items.Any(x=>String.Equals(x.Id,item.Id,StringComparison.OrdinalIgnoreCase)))items.Add(item);
        }
        if(items.Count==0)return;
        ChangePins(()=>pins.InsertRange(Math.Min(position,pins.Count),items));
        foreach(var item in items)if(pins.Contains(item) && !apps.Contains(item))apps.Add(item);
        if(pinnedList!=null)RenderLists();
    }
    void EnableDrops(){
        dock.AllowDrop=true;
        DragEventHandler over=(s,e)=>{
            e.Handled=true;
            e.Effects=!e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.None:
                (e.AllowedEffects&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffects&DragDropEffects.Copy;
            strip.Opacity=e.Effects==DragDropEffects.None?1:.75;
        };
        dock.PreviewDragEnter+=over;dock.PreviewDragOver+=over;
        dock.PreviewDragLeave+=(s,e)=>strip.Opacity=1;
        dock.PreviewDrop+=(s,e)=>{
            strip.Opacity=1;e.Handled=true;e.Effects=DragDropEffects.None;
            try{
                var data=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(data==null || data.Length==0 || (e.AllowedEffects&(DragDropEffects.Link|DragDropEffects.Copy))==0)return;
                int slot=(int)Math.Round(e.GetPosition(strip).X/(iconSize+gap)-1);
                int position=visibleSlots.Take(Math.Max(0,slot)).Count(x=>x.Pinned);
                PinPaths(data,position);
                e.Effects=(e.AllowedEffects&DragDropEffects.Link)!=0?DragDropEffects.Link:DragDropEffects.Copy;
            }catch(Exception ex){MessageBox.Show(ex.Message,"Pin to AeroDock");}
        };
    }
    void OpenPin(Item item){
        string path=PinLocation(item);
        if(!NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType))throw new IOException("This drive is unavailable.");
        if(Directory.Exists(path)){OpenLocation(path);return;}
        if(!File.Exists(path))throw new IOException("Pinned item unavailable. If it moved, unpin it and drag it here again.");
        if(TryBrowseArchive(path))return;
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext!=".lnk" && ext!=".url" && ext!=".exe" && !Direct(item) &&
            MessageBox.Show("Open this file with Windows?\n\n"+path,"AeroDock",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)});
    }
}
