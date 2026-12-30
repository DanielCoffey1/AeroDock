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

partial class AeroDock {
    bool TryBrowseArchive(string path){
        var row=new Pane.Row{Full=path,Name=Path.GetFileName(path)};
        if(!Pane.IsArchive(row))return false;
        RevealItems(new[]{path},()=>{
            if(browser!=null)browser.Active.BrowseArchive(row);
        });
        return true;
    }
    sealed partial class Pane {
        internal static bool IsArchive(Row row){
            if(row==null || row.Folder)return false;
            string n=row.Name.ToLowerInvariant();
            return new[]{".zip",".7z",".rar",".tar",".tar.gz",".tgz",".tar.bz2",".tbz2",".tar.xz",".txz",".tar.zst"}.Any(s=>n.EndsWith(s,StringComparison.Ordinal));
        }

        // Windows builds with the system archive reader expose libarchive's C interface.
        // Register only the requested codecs and never use native disk writers or shell commands.
        static class WindowsArchive {
            const string Library="archiveint.dll";
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern IntPtr archive_read_new();
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_open_filename_w(IntPtr a,[MarshalAs(UnmanagedType.LPWStr)]string path,UIntPtr blockSize);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_filter_gzip(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_filter_bzip2(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_filter_xz(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_filter_zstd(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_format_7zip(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_format_tar(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_format_rar(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_support_format_rar5(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_next_header(IntPtr a,out IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_data_skip(IntPtr a);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern IntPtr archive_read_data(IntPtr a,[Out] byte[] bytes,UIntPtr capacity);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern IntPtr archive_entry_pathname_w(IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern long archive_entry_size(IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_entry_filetype(IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern IntPtr archive_entry_hardlink_w(IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_entry_is_encrypted(IntPtr entry);
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32),DllImport(Library,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
            static extern int archive_read_free(IntPtr a);
            static void Check(int code){
                if(code!=0)throw new InvalidDataException("Windows could not read this archive. It may be encrypted, unsupported or damaged.");
            }
            internal static void Read(string path,Action<string,bool,long,Func<byte[],int>> accept,CancellationToken token){
                IntPtr a=archive_read_new();
                if(a==IntPtr.Zero)throw new IOException("Windows archive reader unavailable.");
                try{
                    string ext=Path.GetExtension(path).ToLowerInvariant();
                    if(ext==".7z")Check(archive_read_support_format_7zip(a));
                    else if(ext==".rar"){Check(archive_read_support_format_rar(a));Check(archive_read_support_format_rar5(a));}
                    else{
                        Check(archive_read_support_format_tar(a));
                        switch(ext){
                            case ".gz":case ".tgz":Check(archive_read_support_filter_gzip(a));break;
                            case ".bz2":case ".tbz2":Check(archive_read_support_filter_bzip2(a));break;
                            case ".xz":case ".txz":Check(archive_read_support_filter_xz(a));break;
                            case ".zst":Check(archive_read_support_filter_zstd(a));break;
                        }
                    }
                    Check(archive_read_open_filename_w(a,path,new UIntPtr(65536)));
                    while(true){
                        token.ThrowIfCancellationRequested();
                        IntPtr entry;
                        int result=archive_read_next_header(a,out entry);
                        if(result==1)break;
                        Check(result);
                        int kind=archive_entry_filetype(entry);
                        if((kind!=0x8000 && kind!=0x4000) || archive_entry_hardlink_w(entry)!=IntPtr.Zero || archive_entry_is_encrypted(entry)!=0)
                            throw new InvalidDataException("This archive contains links, special files or encrypted entries. Use a dedicated archive tool.");
                        string name=Marshal.PtrToStringUni(archive_entry_pathname_w(entry));
                        accept(name,kind==0x4000,archive_entry_size(entry),buffer=>{
                            int count=archive_read_data(a,buffer,new UIntPtr((uint)buffer.Length)).ToInt32();
                            if(count<0)throw new InvalidDataException("Cannot decode this entry.");
                            return count;
                        });
                        Check(archive_read_data_skip(a));
                    }
                }finally{archive_read_free(a);}
            }
        }

        sealed class Member {
            internal string Path;
            internal bool Folder;
            internal long Size;
            public string LabelText{get{
                return (Folder?"▸   ":"     ")+Path.Substring(Path.LastIndexOf('/')+1)+(Folder?"":"     ·     "+Size.ToString("N0")+" B");
            }}
        }
        static void ReadArchive(string source,Action<Member,Func<byte[],int>> consume,CancellationToken token){
            long bytes=0;int count=0;
            Action<string,bool,long,Func<byte[],int>> accept=(raw,folder,size,read)=>{
                token.ThrowIfCancellationRequested();
                if(++count>100000 || size<0 || size>32L*1024*1024*1024-bytes)
                    throw new InvalidDataException("This archive exceeds 100,000 entries or 32 GiB expanded.");
                bytes+=size;
                if(String.IsNullOrEmpty(raw))throw new InvalidDataException("Missing archive entry name.");
                string name=raw.Replace('\\','/');
                while(name.StartsWith("./",StringComparison.Ordinal))name=name.Substring(2);
                if(folder && (name=="" || name=="."))return;
                EntryPath(@"C:\AeroFiles",name);
                consume(new Member{Path=name.TrimEnd('/'),Folder=folder,Size=size},read);
            };
            if(source.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){
                using(var stream=File.OpenRead(source))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                    foreach(var item in zip.Entries){
                        Stream input=null;
                        try{
                            accept(item.FullName,item.FullName.EndsWith("/")||item.FullName.EndsWith("\\"),item.Length,buffer=>{
                                if(input==null)input=item.Open();
                                return input.Read(buffer,0,buffer.Length);
                            });
                        }finally{if(input!=null)input.Dispose();}
                    }
                }
            }else{
                try{WindowsArchive.Read(source,accept,token);}
                catch(DllNotFoundException){throw new IOException("This version of Windows does not include the archive reader for this format.");}
                catch(EntryPointNotFoundException){throw new IOException("Your Windows archive reader does not support this format.");}
            }
        }
        static List<Member> FolderMembers(List<Member> entries,string prefix){
            var children=new Dictionary<string,Member>(StringComparer.Ordinal);
            foreach(var item in entries){
                if(!item.Path.StartsWith(prefix,StringComparison.Ordinal))continue;
                int slash=item.Path.IndexOf('/',prefix.Length);
                var child=slash<0?item:new Member{Path=item.Path.Substring(0,slash),Folder=true};
                if(!children.ContainsKey(child.Path))children.Add(child.Path,child);
                else if(!child.Folder || !children[child.Path].Folder)throw new InvalidDataException("Duplicate archive entry names.");
            }
            return children.Values.OrderByDescending(x=>x.Folder).ThenBy(x=>x.Path,StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static void UnpackMembers(string source,string target,Member[] selection,CancellationToken token){
            var exact=new HashSet<string>(selection.Select(x=>x.Path),StringComparer.Ordinal);
            var prefixes=selection.Where(x=>x.Folder).Select(x=>x.Path+"/").ToArray();
            var zone=Zone(source);
            string stage=Path.Combine(Path.GetDirectoryName(target),".af-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try{
                int extracted=0;
                byte[] buffer=new byte[81920];
                ReadArchive(source,(entry,read)=>{
                    if(selection.Length>0 && !exact.Contains(entry.Path) && !prefixes.Any(prefix=>entry.Path.StartsWith(prefix,StringComparison.Ordinal)))return;
                    string path=EntryPath(stage,entry.Path);
                    extracted++;
                    if(entry.Folder){Directory.CreateDirectory(path);return;}
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        int n;
                        while((n=read(buffer))>0){
                            token.ThrowIfCancellationRequested();
                            if(file.Length+n>entry.Size)throw new InvalidDataException("Incorrect archive entry size.");
                            file.Write(buffer,0,n);
                        }
                        if(file.Length!=entry.Size)throw new InvalidDataException("Incomplete archive entry.");
                    }
                    MarkDownload(path,zone);
                },token);
                if(extracted==0 && selection.Length>0)throw new IOException("The selected entries are no longer present.");
                token.ThrowIfCancellationRequested();
                Directory.Move(stage,target);
            }catch{
                try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
        }

        internal void BrowseArchive(Row item){
            if(!IsArchive(item) || busy)return;
            var dialog=new Window{Title="AeroFiles   •   "+item.Name,Owner=host,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Ink("#161E29"),Width=Math.Min(host.ActualWidth*.94,840),Height=Math.Min(host.ActualHeight*.94,600),MinWidth=480,MinHeight=330};
            var body=new DockPanel{Margin=new Thickness(18)};dialog.Content=body;
            var nav=new DockPanel{Margin=new Thickness(0,0,0,12)};Place(body,nav,Dock.Top);
            var actions=Bar();Place(body,actions,Dock.Bottom);
            var note=Label("Reading archive…",13);note.Margin=new Thickness(4,12,0,12);Place(body,note,Dock.Bottom);
            var files=new ListBox{Background=Ink("#202C3D"),Foreground=Brushes.White,BorderThickness=new Thickness(0),
                SelectionMode=SelectionMode.Extended,DisplayMemberPath="LabelText",FontSize=15,Padding=new Thickness(6)};
            VirtualizingPanel.SetVirtualizationMode(files,VirtualizationMode.Recycling);
            var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(6,7,6,7)));
            files.ItemContainerStyle=style;body.Children.Add(files);
            string prefix="",result=null;
            var entries=new List<Member>();
            var cancel=new CancellationTokenSource();
            bool working=true;
            var title=Label(item.Name,15);title.Margin=new Thickness(12,0,0,0);
            Action refresh=null;
            Action parent=()=>{
                if(prefix.Length==0 || working)return;
                string path=prefix.TrimEnd('/');
                prefix=path.Substring(0,path.LastIndexOf('/')+1);
                refresh();
            };
            var up=Command("↑","Parent folder",parent);up.IsEnabled=false;Place(nav,up,Dock.Left);nav.Children.Add(title);
            var all=Command("Extract all","Extract archive",()=>{},true);
            var selected=Command("Extract selected","Extract selection",()=>{});
            all.IsEnabled=selected.IsEnabled=false;
            actions.Children.Add(all);actions.Children.Add(selected);
            Add(actions,"Close","Close or cancel",()=>dialog.Close());
            refresh=()=>{
                try{
                    var children=FolderMembers(entries,prefix);
                    files.ItemsSource=children;title.ToolTip=title.Text=item.Name+"   /   "+prefix;
                    up.IsEnabled=prefix.Length>0;
                    note.Text=children.Count.ToString("N0")+" items    •    Enter opens folders    •    Backspace goes up";
                    note.ToolTip=note.Text;
                    if(children.Count>0)files.ScrollIntoView(children[0]);
                }catch(Exception ex){note.ToolTip=note.Text=ex.Message;files.ItemsSource=null;}
            };
            Action open=()=>{
                var member=files.SelectedItem as Member;if(member==null || working)return;
                if(member.Folder){prefix=member.Path+"/";refresh();}
                else note.ToolTip=note.Text="Extract the selected file to open it outside the archive.";
            };
            files.SelectionChanged+=(s,e)=>selected.IsEnabled=!working && files.SelectedItems.Count>0;
            files.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(files,e.OriginalSource as DependencyObject) is ListBoxItem)open();};
            dialog.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape)dialog.Close();
                else if(e.Key==Key.Back)parent();
                else if(e.Key==Key.Enter && files.IsKeyboardFocusWithin)open();
                else return;
                e.Handled=true;
            };
            dialog.Loaded+=async (s,e)=>{
                try{
                    await Task.Run(()=>ReadArchive(item.Full,(entry,read)=>entries.Add(entry),cancel.Token));
                    if(cancel.IsCancellationRequested)return;
                    all.IsEnabled=true;refresh();files.Focus();
                }catch(Exception ex){note.ToolTip=note.Text=ex.Message;}
                finally{working=false;}
            };
            Action<bool> extract=async onlySelected=>{
                if(working || (onlySelected && files.SelectedItems.Count==0))return;
                string target;
                try{target=Destination(item.Full);}
                catch(Exception ex){note.ToolTip=note.Text=ex.Message;return;}
                var subset=onlySelected?files.SelectedItems.Cast<Member>().ToArray():new Member[0];
                if(MessageBox.Show(dialog,"Extract "+(onlySelected?"selected entries":"all entries")+" to a new folder?\n\n"+target,
                    "Extract archive",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
                working=true;files.IsEnabled=selected.IsEnabled=all.IsEnabled=false;
                note.Text="Extracting…";
                try{
                    await Task.Run(()=>UnpackMembers(item.Full,target,subset,cancel.Token));
                    result=target;dialog.Close();
                }catch(Exception ex){note.ToolTip=note.Text=ex.Message;}
                finally{working=false;files.IsEnabled=all.IsEnabled=true;selected.IsEnabled=files.SelectedItems.Count>0;}
            };
            all.Click+=(s,e)=>extract(false);selected.Click+=(s,e)=>extract(true);
            dialog.Closed+=(s,e)=>cancel.Cancel();
            dialog.ShowDialog();
            if(result!=null && !closed)Visit(result);
        }
    }
}
