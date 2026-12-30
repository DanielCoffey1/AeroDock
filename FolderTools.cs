using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32.SafeHandles;

partial class AeroDock {
    sealed partial class Pane {
        sealed class Favorite {
            internal string Name,Target;
            internal Favorite(string name,string target){Name=name;Target=target;}
        }
        static readonly string quickFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"quick-access.txt");
        static List<Favorite> favorites;
        static List<Favorite> ReadFavorites(){
            var list=new List<Favorite>();
            if(!((AeroDock)Application.Current).preview && File.Exists(quickFile)){
                try{
                    foreach(var line in File.ReadAllLines(quickFile)){
                        var parts=line.Split('\t');
                        if(parts.Length==2 && parts[0].Length>0 && Path.IsPathRooted(parts[1]))
                            list.Add(new Favorite(parts[0],parts[1]));
                    }
                    return list;
                }catch(Exception){list.Clear();}
            }
            list.Add(new Favorite("Home",Home));
            list.Add(new Favorite("Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            list.Add(new Favorite("Downloads",Path.Combine(Home,"Downloads")));
            list.Add(new Favorite("Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            list.Add(new Favorite("Pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)));
            list.Add(new Favorite("Music",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)));
            list.Add(new Favorite("Videos",Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)));
            return list.Where(x=>!String.IsNullOrWhiteSpace(x.Target)).ToList();
        }
        bool SaveFavorites(List<Favorite> next){
            var app=(AeroDock)Application.Current;
            if(!app.preview && !app.SaveLines(quickFile,next.Select(f=>f.Name+"\t"+f.Target)))return false;
            favorites=next;
            if(host.LeftPane!=null)host.LeftPane.Sidebar();
            if(host.RightPane!=null)host.RightPane.Sidebar();
            return true;
        }
        void Reorder(Favorite f,int delta){
            var next=favorites.ToList();int at=next.IndexOf(f);
            if(at<0)return;
            next.RemoveAt(at);
            if(delta!=0)next.Insert(Math.Max(0,Math.Min(next.Count,at+delta)),f);
            SaveFavorites(next);
        }
        static string FolderTitle(string path){
            string name=Path.GetFileName(path.TrimEnd('\\'));
            return String.IsNullOrEmpty(name)?path:name;
        }
        void PutFavorite(Favorite old,string name,string path){
            name=name.Trim();
            if(name.Length==0 || name.IndexOfAny(new[]{'\r','\n','\t'})>=0)throw new IOException("Enter a shortcut name.");
            if(!Path.IsPathRooted(path) || !Directory.Exists(path))throw new IOException("Choose an available folder.");
            path=Path.GetFullPath(path);
            if(path.Length>3)path=path.TrimEnd('\\');
            if(favorites.Any(f=>f!=old && String.Equals(f.Target.TrimEnd('\\'),path.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)))
                throw new IOException("This folder is already in Quick Access.");
            var item=new Favorite(name,path);
            var next=favorites.ToList();
            if(old==null)next.Add(item);else next[next.IndexOf(old)]=item;
            if(!SaveFavorites(next))throw new IOException("Unable to save Quick Access.");
        }
        void PinFolder(string path){
            try{PutFavorite(null,FolderTitle(path),path);}
            catch(Exception ex){MessageBox.Show(host,ex.Message,"Quick Access");}
        }
        void EditFavorite(Favorite old){
            var dialog=new Window{Title=old==null?"Add to Quick Access":"Edit Quick Access shortcut",Owner=host,Width=520,
                SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#192331")};
            var body=new StackPanel{Margin=new Thickness(20)};dialog.Content=body;
            var name=Field("Shortcut name");var path=Field("Folder path");
            path.Text=old==null?Current.Path:old.Target;name.Text=old==null?FolderTitle(path.Text):old.Name;
            body.Children.Add(Label("Shortcut name"));name.Margin=new Thickness(0,6,0,14);body.Children.Add(name);
            body.Children.Add(Label("Folder"));var line=new DockPanel{Margin=new Thickness(0,6,0,12)};
            Place(line,Command("Browse","Choose folder",()=>{
                using(var pick=new System.Windows.Forms.FolderBrowserDialog()){
                    pick.SelectedPath=path.Text;
                    if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                    if(name.Text==FolderTitle(path.Text) || String.IsNullOrWhiteSpace(name.Text))name.Text=FolderTitle(pick.SelectedPath);
                    path.Text=pick.SelectedPath;
                }
            }),Dock.Right);
            line.Children.Add(path);body.Children.Add(line);
            var note=Label("This changes only the shortcut in AeroFiles.",13);body.Children.Add(note);
            var actions=Bar();actions.Margin=new Thickness(0,16,0,0);actions.HorizontalAlignment=HorizontalAlignment.Right;
            Add(actions,"Cancel","Cancel",()=>dialog.Close());
            var save=Command("Save","Save shortcut",()=>{
                try{PutFavorite(old,name.Text,Environment.ExpandEnvironmentVariables(path.Text.Trim().Trim('"')));dialog.Close();}
                catch(Exception ex){note.Text=ex.Message;note.ToolTip=ex.Message;}
            },true);
            save.IsDefault=true;actions.Children.Add(save);body.Children.Add(actions);
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            name.SelectAll();name.Focus();dialog.ShowDialog();
        }
        void FavoriteMenu(Button button,Favorite favorite){
            var menu=new ContextMenu();button.ContextMenu=menu;
            Action<string,Action,bool> option=(title,run,enabled)=>{
                var choice=new MenuItem{Header=title,IsEnabled=enabled};
                choice.Click+=(s,e)=>run();menu.Items.Add(choice);
            };
            option("Open in new tab",()=>NewPage(favorite.Target),true);
            option("Edit shortcut…",()=>EditFavorite(favorite),true);
            option("Move up",()=>Reorder(favorite,-1),favorites.IndexOf(favorite)>0);
            option("Move down",()=>Reorder(favorite,1),favorites.IndexOf(favorite)<favorites.Count-1);
            option("Remove from Quick Access",()=>Reorder(favorite,0),true);
        }

        static bool Zip(Row item){
            return item!=null && !item.Folder && item.Name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
        // Carry through the Windows download-zone marker without interpreting its contents.
        static byte[] Zone(string path){
            using(var handle=CreateFileW(path+":Zone.Identifier",0x80000000,7,IntPtr.Zero,3,0,IntPtr.Zero)){
                if(handle.IsInvalid){
                    int error=Marshal.GetLastWin32Error();
                    if(error==2 || error==123 || error==50)return null;
                    throw new IOException("Cannot read the archive's download marker.");
                }
                using(var stream=new FileStream(handle,FileAccess.Read)){
                    if(stream.Length>65536)throw new IOException("Unexpected download marker.");
                    using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
                }
            }
        }
        static void MarkDownload(string path,byte[] zone){
            if(zone==null)return;
            using(var handle=CreateFileW(path+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0,IntPtr.Zero)){
                if(handle.IsInvalid)throw new IOException("Cannot preserve the archive's download marker.");
                using(var stream=new FileStream(handle,FileAccess.Write))stream.Write(zone,0,zone.Length);
            }
        }
        static string Destination(string source){
            string parent=Path.GetDirectoryName(source);
            string stem=Path.GetFileNameWithoutExtension(source).TrimEnd(' ','.');
            if(stem.Length==0)stem="Extracted";
            string path=Path.Combine(parent,stem);
            for(int i=2;File.Exists(path) || Directory.Exists(path);i++)path=Path.Combine(parent,stem+" ("+i+")");
            return path;
        }
        static string EntryPath(string root,string name){
            string relative=name.Replace('/','\\').TrimEnd('\\');
            if(relative.Length==0 || Path.IsPathRooted(relative))throw new IOException("Unsafe path in ZIP.");
            foreach(var part in relative.Split('\\')){
                if(part.Length==0 || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                    System.Text.RegularExpressions.Regex.IsMatch(part,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9]) *(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    throw new IOException("Invalid or unsafe filename in ZIP.");
            }
            var full=Path.GetFullPath(Path.Combine(root,relative));
            if(!full.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe path in ZIP.");
            return full;
        }
        static void Unpack(string source,string destination,IProgress<int> progress){
            var zone=Zone(source);
            string staging=Path.Combine(Path.GetDirectoryName(destination),".af-"+Guid.NewGuid().ToString("N"));
            using(var input=File.OpenRead(source))
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){
                long bytes=0;
                if(zip.Entries.Count>100000)throw new IOException("For archives with over 100,000 entries, use Windows File Explorer.");
                foreach(var entry in zip.Entries){
                    EntryPath(staging,entry.FullName);
                    bytes=checked(bytes+entry.Length);
                    if(bytes>32L*1024*1024*1024)throw new IOException("For archives over 32 GB expanded, use Windows File Explorer.");
                }
                if(destination[1]==':' && new DriveInfo(destination.Substring(0,3)).AvailableFreeSpace<bytes)
                    throw new IOException("Not enough free space to extract this ZIP.");
                Directory.CreateDirectory(staging);
                try{
                    var buffer=new byte[81920];long written=0;int last=-1;
                    foreach(var entry in zip.Entries){
                        string path=EntryPath(staging,entry.FullName);
                        if(entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")){Directory.CreateDirectory(path);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using(var data=entry.Open())
                        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            int n;
                            while((n=data.Read(buffer,0,buffer.Length))>0){
                                if(file.Length+n>entry.Length)throw new InvalidDataException("Invalid ZIP entry length.");
                                file.Write(buffer,0,n);written+=n;
                                int percent=(int)(written*100/Math.Max(1,bytes));
                                if(percent!=last && progress!=null){last=percent;progress.Report(percent);}
                            }
                            if(file.Length!=entry.Length)throw new InvalidDataException("Incomplete ZIP entry.");
                        }
                        MarkDownload(path,zone);
                        File.SetLastWriteTime(path,entry.LastWriteTime.LocalDateTime);
                    }
                    Directory.Move(staging,destination);
                }catch{
                    try{Directory.Delete(staging,true);}catch(IOException){}catch(UnauthorizedAccessException){}
                    throw;
                }
            }
        }
        static string SuggestedZip(string folder,string[] files){
            string stem=files.Length==1?(Directory.Exists(files[0])?Path.GetFileName(files[0]):Path.GetFileNameWithoutExtension(files[0])):"Archive";
            if(String.IsNullOrWhiteSpace(stem))stem="Archive";
            string name=stem+".zip";
            for(int i=2;File.Exists(Path.Combine(folder,name)) || Directory.Exists(Path.Combine(folder,name));i++)
                name=stem+" ("+i+").zip";
            return name;
        }

        // Stage next to the destination. Only publish after the central directory
        // has been written successfully, and never replace an existing archive.
        static void Pack(string[] files,string destination,CancellationToken token,IProgress<string> progress){
            if(files.Length==0)throw new IOException("Select at least one file or folder.");
            string folder=Path.GetDirectoryName(destination);
            string temp=Path.Combine(folder,".af-"+Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try{
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
                        var buffer=new byte[81920];
                        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        var pending=new Stack<KeyValuePair<string,string>>();
                        foreach(var file in files){
                            token.ThrowIfCancellationRequested();
                            string leaf=Path.GetFileName(file);
                            if(String.IsNullOrEmpty(leaf))throw new IOException("Choose a folder or file instead of a drive root.");
                            string name=leaf;
                            string ext=Directory.Exists(file)?"":Path.GetExtension(leaf);
                            for(int i=2;!roots.Add(name);i++)name=leaf.Substring(0,leaf.Length-ext.Length)+" ("+i+")"+ext;
                            pending.Push(new KeyValuePair<string,string>(file,name));
                        }
                        var clock=System.Diagnostics.Stopwatch.StartNew();
                        int count=0;
                        while(pending.Count!=0){
                            token.ThrowIfCancellationRequested();
                            var item=pending.Pop();
                            string path=item.Key;
                            if(String.Equals(path,temp,StringComparison.OrdinalIgnoreCase))continue;
                            var attr=File.GetAttributes(path);
                            if((attr&FileAttributes.ReparsePoint)!=0)
                                throw new IOException("Cannot include a symbolic link, junction or cloud placeholder. Select local files instead.\n"+path);
                            bool dir=(attr&FileAttributes.Directory)!=0;
                            var entry=zip.CreateEntry(item.Value+(dir?"/":""),CompressionLevel.Optimal);
                            var modified=File.GetLastWriteTime(path);
                            if(modified.Year>=1980 && modified.Year<=2107)entry.LastWriteTime=modified;
                            if(dir){
                                foreach(var child in Directory.EnumerateFileSystemEntries(path)){
                                    token.ThrowIfCancellationRequested();
                                    pending.Push(new KeyValuePair<string,string>(child,item.Value+"/"+Path.GetFileName(child)));
                                }
                            }else{
                                using(var input=File.OpenRead(path))
                                using(var data=entry.Open()){
                                    int n;
                                    while((n=input.Read(buffer,0,buffer.Length))>0){
                                        token.ThrowIfCancellationRequested();
                                        data.Write(buffer,0,n);
                                        if(progress!=null && clock.ElapsedMilliseconds>150){
                                            progress.Report(item.Value+"   •   "+(input.Position*100.0/input.Length).ToString("0")+"%");
                                            clock.Restart();
                                        }
                                    }
                                }
                            }
                            count++;
                            if(progress!=null && clock.ElapsedMilliseconds>150){
                                progress.Report(count.ToString("N0")+" entries packed");clock.Restart();
                            }
                        }
                    }
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp,destination);
                created=false;
            }finally{
                if(created)File.Delete(temp);
            }
        }

        void Compress(){
            if(busy || Selection.Count==0)return;
            var files=Selected();
            string folder=Searching?Path.GetDirectoryName(files[0]):Current.Path;
            var dialog=new Window{Owner=host,Title="Compress to ZIP",Width=510,SizeToContent=SizeToContent.Height,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#192331")};
            var body=new StackPanel{Margin=new Thickness(20)};dialog.Content=body;
            body.Children.Add(Heading("Compress "+files.Length+" selected item"+(files.Length==1?"":"s"),17));
            var name=Field("Archive name");name.Margin=new Thickness(0,14,0,10);
            name.Text=SuggestedZip(folder,files);body.Children.Add(name);
            var line=new DockPanel();
            var location=Label(folder,13);location.ToolTip=folder;
            var browse=Command("Browse","Choose destination",()=>{
                using(var pick=new System.Windows.Forms.FolderBrowserDialog()){
                    pick.SelectedPath=folder;
                    if(pick.ShowDialog()==System.Windows.Forms.DialogResult.OK){
                        folder=pick.SelectedPath;location.Text=folder;location.ToolTip=folder;
                    }
                }
            });
            Place(line,browse,Dock.Right);line.Children.Add(location);body.Children.Add(line);
            var note=Label("Folder contents and empty folders are included.",13);
            note.Margin=new Thickness(0,14,0,14);note.Foreground=Ink("#BDD4EB");body.Children.Add(note);
            var bar=Bar();bar.HorizontalAlignment=HorizontalAlignment.Right;body.Children.Add(bar);
            CancellationTokenSource working=null;
            Action cancel=()=>{
                if(working==null)dialog.Close();
                else{working.Cancel();note.Text="Canceling…";}
            };
            Add(bar,"Cancel","Cancel",cancel);
            var create=Command("Create ZIP","Create ZIP",()=>{},true);
            create.IsDefault=true;bar.Children.Add(create);
            string result=null;
            create.Click+=async (s,e)=>{
                if(working!=null)return;
                try{
                    string filename=name.Text.Trim();
                    if(filename.Length==0 || filename.Equals(".zip",StringComparison.OrdinalIgnoreCase))throw new IOException("Enter an archive name.");
                    if(!filename.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))filename+=".zip";
                    string target=ChildName(folder,filename);
                    foreach(var path in files)if(target.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a destination outside the selected folders.");
                    create.IsEnabled=name.IsEnabled=browse.IsEnabled=false;
                    working=new CancellationTokenSource();var token=working.Token;
                    note.Text="Compressing…";
                    var progress=new Progress<string>(message=>{if(working!=null && !token.IsCancellationRequested)note.Text=message;});
                    await Task.Run(()=>Pack(files,target,token,progress));
                    result=target;
                }catch(OperationCanceledException){note.Text="Canceled.";}
                catch(Exception ex){note.Text=ex.Message;note.ToolTip=ex.Message;note.TextWrapping=TextWrapping.Wrap;}
                finally{
                    bool canceled=working!=null && working.IsCancellationRequested;
                    if(working!=null)working.Dispose();
                    working=null;
                    create.IsEnabled=name.IsEnabled=browse.IsEnabled=true;
                    if(result!=null || canceled)dialog.Close();
                }
            };
            dialog.Closing+=(s,e)=>{if(working!=null){e.Cancel=true;cancel();}};
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;cancel();}};
            name.Select(0,name.Text.Length-4);name.Focus();
            busy=true;
            try{dialog.ShowDialog();}finally{busy=false;}
            if(result!=null && !closed)Visit(folder,result);
        }

        async void Extract(){
            if(busy || Selection.Count!=1 || !Zip(One))return;
            try{
                string source=One.Full,target=Destination(source);
                if(MessageBox.Show(host,"Extract all files to a new folder?\n\n"+target,"Extract ZIP",
                    MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
                busy=true;status.Text="Extracting ZIP…";
                var progress=new Progress<int>(value=>{if(busy && !closed)status.Text="Extracting ZIP   "+value+"%";});
                await Task.Run(()=>Unpack(source,target,progress));
                if(!closed)Visit(target);
            }catch(Exception ex){
                if(!closed){status.Text="Extraction failed.";MessageBox.Show(host,ex.Message,"Cannot extract ZIP");}
            }finally{busy=false;}
        }
    }
}
