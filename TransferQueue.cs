using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

partial class AeroDock {
    sealed partial class Pane {
        internal void RefreshAfterQueue(){
            if(!closed && Current!=null && !busy && loading==null)LoadRows(null,false,true);
        }
    }

    // Queue state belongs to the UI dispatcher. Worker tasks receive immutable
    // source/destination snapshots, never the current pane or clipboard.
    static class TransferQueue {
        sealed class Job {
            internal uint Kind;
            internal string[] Files;
            internal string Target;
            internal bool Interrupted,Clear;
            public override string ToString(){
                return (this==running?"Running":Interrupted?"Interrupted • check files":paused?"Paused":"Waiting")+
                    "    "+(Kind==1?"Move ":"Copy ")+Files.Length+"    →    "+Target;
            }
            internal string Details{get{return ToString()+Environment.NewLine+String.Join(Environment.NewLine,Files);}}
        }
        sealed class Change {
            internal string[] Before,After;
            internal string Signature,Verb;
            internal bool Created{get{return Verb=="New folder" || Verb=="New text file";}}
            internal bool Copy{get{return Verb=="Copy";}}
            internal string Caption{get{return Verb+" "+(Before.Length==1?Path.GetFileName(Before[0]):Before.Length+" items");}}
        }
        static readonly List<Job> jobs=new List<Job>();
        static readonly List<Change> undo=new List<Change>(),redo=new List<Change>();
        static readonly string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"transfers.dat");
        static bool paused,loaded,stopping,checking,unreadable;
        static Job running;
        static string notice="The queue is empty.";
        static Button indicator,hold,remove,back,forward;
        static Window panel;
        static ListBox list;
        static TextBox detail;
        static TextBlock summary;
        static AeroDock App{get{return (AeroDock)Application.Current;}}
        static IntPtr Owner{get{return App.browser==null?IntPtr.Zero:new WindowInteropHelper(App.browser).Handle;}}

        static void Load(){
            if(loaded)return;
            loaded=true;
            if(App.preview || !File.Exists(file))return;
            try{
                var bytes=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
                using(var reader=new BinaryReader(new MemoryStream(bytes))){
                    if(reader.ReadString()!="AeroDock transfers 1")throw new InvalidDataException();
                    int n=reader.ReadInt32();
                    if(n<0 || n>10000)throw new InvalidDataException();
                    while(n-->0){
                        var job=new Job{Kind=reader.ReadUInt32(),Target=reader.ReadString(),Interrupted=reader.ReadBoolean()};
                        int count=reader.ReadInt32();
                        if((job.Kind!=1 && job.Kind!=2) || count<1 || count>1000000)throw new InvalidDataException();
                        job.Files=new string[count];
                        for(int i=0;i<count;i++)job.Files[i]=reader.ReadString();
                        jobs.Add(job);
                    }
                }
                paused=jobs.Count!=0;
                if(paused)notice="Review saved transfers before resuming. Interrupted jobs cannot be replayed.";
            }catch(Exception){
                jobs.Clear();unreadable=true;
                notice="Saved queue unreadable. Use Windows Explorer for transfers or discard the saved queue.";
            }
        }
        static void Persist(){
            if(App.preview)return;
            if(unreadable)throw new IOException(notice);
            if(jobs.Count==0){File.Delete(file);return;}
            using(var memory=new MemoryStream()){
                using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true)){
                    writer.Write("AeroDock transfers 1");writer.Write(jobs.Count);
                    foreach(var job in jobs){
                        writer.Write(job.Kind);writer.Write(job.Target);writer.Write(job.Interrupted || job==running);
                        writer.Write(job.Files.Length);foreach(var path in job.Files)writer.Write(path);
                    }
                }
                var data=ProtectedData.Protect(memory.ToArray(),null,DataProtectionScope.CurrentUser);
                File.WriteAllBytes(file+".tmp",data);
                if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);
            }
        }
        static bool Save(){
            try{Persist();return true;}
            catch(Exception ex){paused=true;notice="Queue paused. "+ex.Message;Update();return false;}
        }
        internal static void Stop(){stopping=true;}
        internal static Button ButtonFor(Browser browser){
            Load();
            var button=Command("Transfers","Transfers, undo and redo",Show);
            button.Tag=browser.Width>1040;browser.SizeChanged+=(s,e)=>button.Tag=browser.ActualWidth>1040;
            indicator=button;
            browser.Closed+=(s,e)=>{if(indicator==button)indicator=null;};
            Update();return button;
        }
        static void Show(){
            if(panel!=null){panel.Activate();return;}
            var window=new Window{Title="AeroFiles transfers",Owner=App.browser,Width=700,Height=478,
                MinWidth=600,MinHeight=380,Background=Ink("#1E202C"),WindowStartupLocation=WindowStartupLocation.CenterOwner};
            panel=window;
            var body=new DockPanel{Margin=new Thickness(20)};window.Content=body;
            var toolbar=new StackPanel{Orientation=Orientation.Horizontal};
            hold=Command("Pause","Pause after the current job or resume waiting jobs",Pause);
            remove=Command("Remove","Remove a queued job without touching files",Remove);
            back=Command("Undo","Undo verified transfer or rename",()=>History(false));
            forward=Command("Redo","Repeat an undone transfer or rename",()=>History(true));
            foreach(var button in new[]{hold,remove,back,forward})toolbar.Children.Add(button);
            Place(body,toolbar,Dock.Top);
            summary=Label("",13);summary.TextWrapping=TextWrapping.Wrap;summary.Margin=new Thickness(4,12,4,12);Place(body,summary,Dock.Top);
            var hint=Label("Undo is available this session for verified, conflict-free changes. Windows handles in-progress cancellation.",12);
            hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(4,12,4,0);Place(body,hint,Dock.Bottom);
            detail=new TextBox{Height=112,Background=Ink("#2A2C39"),Foreground=Brushes.White,BorderThickness=new Thickness(0),
                IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
            Place(body,detail,Dock.Bottom);
            list=new ListBox{Background=Ink("#151621"),Foreground=Brushes.White,BorderThickness=new Thickness(0)};
            list.Resources[SystemColors.HighlightBrushKey]=Ink("#3E395C");
            list.SelectionChanged+=(s,e)=>Selection();body.Children.Add(list);
            window.Closed+=(s,e)=>{panel=null;list=null;summary=null;detail=null;hold=remove=back=forward=null;};
            Update();window.Show();
        }
        static void Selection(){
            var item=list.SelectedItem as Job;
            remove.IsEnabled=unreadable || (item!=null && item!=running);
            detail.Text=item!=null?item.Details:
                (undo.Count==0?"":"Undo    "+undo.Last().Caption+"\r\n")+(redo.Count==0?"":"Redo    "+redo.Last().Caption);
        }
        static void Update(){
            if(indicator!=null){
                var row=Lineup();row.Children.Add(Glyph("\uE895",16,"#DADBEA"));
                var caption=Caption(unreadable?"Transfers !":jobs.Count==0?"Transfers":"Transfers ("+jobs.Count+")",13,"#DADBEA",true);
                caption.Margin=new Thickness(8,0,0,0);row.Children.Add(caption);indicator.Content=row;
                var responsive=new Style(typeof(TextBlock));responsive.Setters.Add(new Setter(TextBlock.VisibilityProperty,Visibility.Collapsed));
                var show=new DataTrigger{Binding=new System.Windows.Data.Binding("Tag"){Source=indicator},Value=true};
                show.Setters.Add(new Setter(TextBlock.VisibilityProperty,Visibility.Visible));responsive.Triggers.Add(show);caption.Style=responsive;
                indicator.ToolTip="Transfers, undo and redo   •   "+notice;
            }
            if(panel==null)return;
            var current=list.SelectedItem as Job;
            list.ItemsSource=jobs.ToArray();list.SelectedItem=current!=null && jobs.Contains(current)?current:jobs.FirstOrDefault();
            summary.Text=notice;
            hold.Content=paused?"Resume":"Pause";hold.IsEnabled=!unreadable && (paused || jobs.Count!=0);
            remove.Content=unreadable?"Discard saved queue":"Remove";
            back.IsEnabled=!checking && running==null && undo.Count>0;
            forward.IsEnabled=!checking && running==null && redo.Count>0;
            Selection();
        }
        static bool Confirm(string text){
            var owner=panel??(Window)App.browser;
            return owner!=null && MessageBox.Show(owner,text,"AeroFiles transfers",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        static void Remove(){
            if(unreadable){
                if(!Confirm("Discard the unreadable queue? This leaves your files alone."))return;
                unreadable=false;
                if(!Save())unreadable=true;else notice="Saved queue discarded.";
            }else{
                var job=list.SelectedItem as Job;
                if(job==null || job==running)return;
                int index=jobs.IndexOf(job);jobs.Remove(job);
                if(!Save())jobs.Insert(index,job);else notice="Removed from queue. No files changed.";
            }
            Update();
        }
        static void Pause(){
            if(paused){
                if(jobs.Any(j=>j.Interrupted)){notice="Check interrupted transfers and remove them before resuming.";Update();return;}
                if(jobs.Count>0 && !Confirm("Resume "+jobs.Count+" waiting transfer(s), including "+jobs.Count(j=>j.Kind==1)+" move(s)?\n\nCheck the source and destination paths first. Files at those paths may have changed."))return;
            }
            paused=!paused;notice=paused?"Paused after the current transfer.":"Queue ready.";
            Update();Pump();
        }
        internal static void Enqueue(uint kind,string[] files,string target,bool clear){
            Load();
            if(kind!=1 && kind!=2 || files.Length==0 || stopping)return;
            if(unreadable){Show();return;}
            if(files.Length>1000000 || jobs.Count>=10000){MessageBox.Show("Queue limit reached.","AeroFiles");return;}
            var job=new Job{Kind=kind,Files=files.ToArray(),Target=target,Clear=clear};
            jobs.Add(job);
            if(!Save()){jobs.Remove(job);Show();Update();return;}
            if(paused){notice="Saved and paused. Review and resume when ready.";Show();}
            Update();Pump();
        }

        // Only small local trees whose entire contents can be checked are
        // journaled. Network locations, links and merges remain shell operations.
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct StreamData {
            internal long Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=296)] internal string Name;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr FindFirstStreamW(string name,int level,out StreamData data,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool FindNextStreamW(IntPtr handle,out StreamData data);
        [DllImport("kernel32.dll")]static extern bool FindClose(IntPtr handle);
        static bool HasOnlyDefaultStream(string path){
            StreamData data;
            var handle=FindFirstStreamW(path,0,out data,0);
            if(handle==new IntPtr(-1))return Marshal.GetLastWin32Error()==38;
            try{
                if(data.Name!="::$DATA" || FindNextStreamW(handle,out data))return false;
                return Marshal.GetLastWin32Error()==38;
            }finally{FindClose(handle);}
        }
        static void HashEntry(BinaryWriter writer,string path,string relative,ref long bytes,ref int entries){
            if(--entries<0)throw new IOException();
            var attr=File.GetAttributes(path);
            if((attr&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System))!=0 || !HasOnlyDefaultStream(path))throw new IOException();
            writer.Write(relative);writer.Write((int)(attr & (FileAttributes.Directory|FileAttributes.Hidden|FileAttributes.ReadOnly)));
            if((attr&FileAttributes.Directory)!=0){
                var children=Directory.EnumerateFileSystemEntries(path).Take(entries+1).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                if(children.Length>entries)throw new IOException();
                writer.Write(children.Length);
                foreach(var child in children)HashEntry(writer,child,relative+"\\"+Path.GetFileName(child),ref bytes,ref entries);
            }else{
                using(var input=File.OpenRead(path)){
                    bytes-=input.Length;if(bytes<0)throw new IOException();
                    writer.Write(input.Length);writer.Write(File.GetLastWriteTimeUtc(path).Ticks);
                    using(var hash=SHA256.Create())writer.Write(hash.ComputeHash(input));
                }
            }
        }
        static string Fingerprint(string[] paths){
            try{
                if(paths.Length==0 || paths.Length>512)return null;
                using(var memory=new MemoryStream())
                using(var writer=new BinaryWriter(memory)){
                    long bytes=64*1024*1024;int entries=512;
                    foreach(var path in paths){
                        if(path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return null;
                        for(var parent=Directory.GetParent(path);parent!=null;parent=parent.Parent)
                            if((parent.Attributes&FileAttributes.ReparsePoint)!=0)return null;
                        HashEntry(writer,path,"",ref bytes,ref entries);
                    }
                    writer.Flush();
                    using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(memory.ToArray()));
                }
            }catch(Exception){return null;}
        }
        static bool Free(string[] paths){
            foreach(string path in paths){
                try{File.GetAttributes(path);return false;}
                catch(FileNotFoundException){}
            }
            return true;
        }
        static Change Plan(Job job){
            try{
                if(job.Files.Length>512)return null;
                if(job.Kind==1 && job.Files.Any(p=>Directory.Exists(p) &&
                    !String.Equals(Path.GetPathRoot(p),Path.GetPathRoot(job.Target),StringComparison.OrdinalIgnoreCase)))return null;
                string[] dest=job.Files.Select(path=>Path.Combine(job.Target,Path.GetFileName(path))).ToArray();
                if(dest.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=dest.Length || !Free(dest))return null;
                string signature=Fingerprint(job.Files);
                return signature==null?null:new Change{Before=job.Files,After=dest,Signature=signature,Verb=job.Kind==1?"Move":"Copy"};
            }catch(Exception){return null;}
        }
        static bool Matches(Change change,bool reversed){
            if(change==null || change.Signature==null)return false;
            try{
                if(change.Created)return reversed?Free(change.After):EmptySignature(change)==change.Signature;
                if(reversed)return Free(change.After) && Fingerprint(change.Before)==change.Signature;
                return Fingerprint(change.After)==change.Signature &&
                    (change.Copy?Fingerprint(change.Before)==change.Signature:Free(change.Before));
            }catch(Exception){return false;}
        }
        static void Push(List<Change> stack,Change change){
            stack.Add(change);if(stack.Count>20)stack.RemoveAt(0);
        }
        static void Refresh(){
            var window=App.browser;
            if(window!=null){
                window.LeftPane.RefreshAfterQueue();
                if(window.RightPane!=null)window.RightPane.RefreshAfterQueue();
            }
        }
        static async void Pump(){
            if(stopping || paused || checking || running!=null || jobs.Count==0)return;
            var job=jobs[0];if(job.Interrupted){paused=true;Update();return;}
            running=job;
            if(!Save()){running=null;Update();Show();return;}
            notice="Checking "+job.Files.Length+" item(s)…";Update();
            bool done=false;
            try{
                var plan=await Task.Run(()=>Plan(job));
                if(stopping)return;
                notice=job.ToString();Update();redo.Clear();
                done=await Pane.Transfer(Owner,job.Kind,job.Files,job.Target);
                if(stopping)return;
                if(!done){paused=true;notice="Windows canceled the operation. Check both folders before continuing.";}
                else{
                    if(job.Clear)try{
                        if(Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Cast<string>().SequenceEqual(job.Files))Clipboard.Clear();
                    }catch(Exception){}
                    if(plan!=null && await Task.Run(()=>Matches(plan,false))){
                        Push(undo,plan);notice=plan.Caption+" completed. Undo available.";
                    }else notice="Transfer completed without a verified undo record.";
                }
            }catch(Exception ex){paused=true;notice="Transfer stopped. Check both folders. "+ex.Message;}
            finally{
                if(!stopping){
                    jobs.Remove(job);running=null;
                    bool saved=Save();Refresh();Update();
                    if((!done || !saved) && App.browser!=null)Show();
                    Pump();
                }
            }
        }
        internal static async void RecordRename(string[] before,string[] after){
            redo.Clear();
            if(checking || running!=null || before.Length==0 || before.Length!=after.Length)return;
            var change=new Change{Before=before.ToArray(),After=after.ToArray(),Verb="Rename"};
            checking=true;Update();
            try{
                change.Signature=await Task.Run(()=>Fingerprint(change.After));
                if(change.Signature!=null){Push(undo,change);notice="Rename completed. Undo available.";}
                else notice="Rename completed without a verified undo record.";
            }finally{checking=false;Update();Pump();}
        }
        static string EmptySignature(Change change){
            try{
                string path=change.After[0];
                bool folder=change.Verb=="New folder";
                if(folder?Directory.EnumerateFileSystemEntries(path).Any():new FileInfo(path).Length!=0)return null;
                var signature=Fingerprint(change.After);
                return signature==null?null:signature+":"+File.GetCreationTimeUtc(path).Ticks;
            }catch(Exception){return null;}
        }
        internal static async void RecordNew(string path,bool folder){
            redo.Clear();
            if(checking || running!=null || stopping)return;
            checking=true;Update();
            var change=new Change{Before=new[]{path},After=new[]{path},Verb=folder?"New folder":"New text file"};
            try{
                change.Signature=await Task.Run(()=>EmptySignature(change));
                if(change.Signature!=null){Push(undo,change);notice="Created. Undo available while the item remains empty.";}
            }finally{checking=false;Update();Pump();}
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateDirectoryW(string path,IntPtr attributes);
        internal static void CreateEmptyFolder(string path){
            if(!CreateDirectoryW(path,IntPtr.Zero))throw new IOException(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message);
        }
        static void MoveBack(string[] from,string[] to){
            for(int i=0;i<from.Length;i++){
                if(Directory.Exists(from[i]))Directory.Move(from[i],to[i]);
                else File.Move(from[i],to[i]);
            }
        }
        internal static async void History(bool repeat){
            if(stopping || checking || running!=null)return;
            var stack=repeat?redo:undo;
            if(stack.Count==0){notice="No verified change available.";Show();Update();return;}
            var change=stack.Last();
            string prompt=(repeat?"Redo ":"Undo ")+change.Caption+"?\n\n"+
                String.Join("\n",change.After.Take(4))+(change.After.Length>4?"\n…":"");
            if(!repeat && change.Created)prompt+="\n\nThis removes the empty item after verification.";
            if(!repeat && change.Copy)prompt+="\n\nThis removes the copies only after checking the originals. Windows uses the Recycle Bin where available. Removal may be permanent.";
            checking=true;Update();
            bool started=false;
            try{
                if(!Confirm(prompt))return;
                notice="Checking for changed files…";Update();
                if(!await Task.Run(()=>Matches(change,repeat))){
                    notice="Nothing changed. Files differ, are inaccessible, or a destination is occupied.";
                    if(App.browser!=null)Show();
                    return;
                }
                if(stopping)return;
                started=true;
                if(change.Created){
                    await Task.Run(()=>{
                        string path=change.After[0];bool folder=change.Verb=="New folder";
                        if(repeat){
                            if(folder)CreateEmptyFolder(path);
                            else using(File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
                            change.Signature=EmptySignature(change);
                        }else if(folder)Directory.Delete(path,false);
                        else{
                            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Delete)){
                                if(file.Length!=0)throw new IOException("The new document is no longer empty.");
                                File.Delete(path);
                            }
                        }
                    });
                }else if(change.Copy){
                    bool done=repeat?await Pane.Transfer(Owner,2,change.Before,Path.GetDirectoryName(change.After[0])):
                        await Pane.Transfer(Owner,3,change.After,null);
                    if(!done)throw new IOException("Operation canceled.");
                }else await Task.Run(()=>MoveBack(repeat?change.Before:change.After,repeat?change.After:change.Before));
                if(!await Task.Run(()=>Matches(change,!repeat)))throw new IOException("Could not verify the result.");
                stack.Remove(change);
                Push(repeat?undo:redo,change);
                notice=(repeat?"Redid ":"Undid ")+change.Caption;
            }catch(Exception ex){
                if(started)stack.Remove(change);
                notice="Check both locations before continuing. "+ex.Message;
                if(App.browser!=null)Show();
            }finally{checking=false;Refresh();Update();Pump();}
        }
    }
}
