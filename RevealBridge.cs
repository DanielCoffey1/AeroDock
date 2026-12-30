using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

partial class AeroDock {
    static readonly StringComparer pathsEqual=StringComparer.OrdinalIgnoreCase;
    static string LocationOf(Item item){
        if(item==null || item.Keywords!=null)return null;
        string path=item.Local || item.PathShortcut || item.LocalExe?item.Id:item.Target;
        if(String.IsNullOrEmpty(path) || path.Length<3 || path[1]!=':' || path[2]!='\\')return null;
        return path;
    }
    static string SelectionMessage(IEnumerable<string> files){
        string[] paths=files.Select(FolderPath).Distinct(pathsEqual).ToArray();
        if(paths.Length==0 || paths.Any(p=>Special(p) || p.IndexOfAny(new[]{'\n','\r','\0'})>=0 ||
            String.IsNullOrEmpty(Path.GetDirectoryName(p)) || !pathsEqual.Equals(Path.GetDirectoryName(p),Path.GetDirectoryName(paths[0]))))
            throw new IOException("Select items in a single folder.");
        return "\n"+String.Join("\n",paths);
    }
    static string ParseLocation(string value){
        return value.StartsWith("\n",StringComparison.Ordinal)?SelectionMessage(value.Substring(1).Split('\n')):FolderPath(value);
    }
    void RevealItems(string[] files,Action ready=null){
        string path=Path.GetDirectoryName(files[0]);
        if(String.IsNullOrEmpty(path)){OpenLocation(files[0]);return;}
        ShowFiles(path,null,files,ready);
    }
    sealed partial class Pane {
        internal bool HasLocation(string folder){
            return pages.Any(p=>p.Term=="" && pathsEqual.Equals(p.Path,folder));
        }
        internal void ExternalLocation(string folder,string[] targets,Action ready){
            if(Special(folder)){Visit(folder);return;}
            var match=Current!=null && Current.Term=="" && pathsEqual.Equals(Current.Path,folder)?Current:
                pages.FirstOrDefault(p=>p.Term=="" && pathsEqual.Equals(p.Path,folder));
            if(match!=null && match==Current && loading==null && !stale && Listing.ItemsSource!=null && targets.Length>0){
                var wanted=new HashSet<string>(targets,pathsEqual);
                var hits=Listing.Items.Cast<Row>().Where(r=>wanted.Contains(r.Full)).ToArray();
                if(hits.Length==wanted.Count){
                    Selection.Clear();RevealRow(hits[0]);
                    foreach(var hit in hits.Skip(1))Selection.Add(hit);
                    FocusList();
                    if(ready!=null && Selection.Count==wanted.Count && wanted.SetEquals(Selected()))ready();
                    return;
                }
            }
            if(match==null){match=new Page{Path=folder};pages.Add(match);}
            Current=match;switching=true;search.Clear();switching=false;
            LoadRows(null,false,false,targets,ready);
        }
    }

    // Only consider brand-new Explorer frames. A Windows selection request
    // doesn't carry a caller ID, so leave ambiguous and existing views alone.
    delegate void WindowEvent(IntPtr hook,uint evt,IntPtr hwnd,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WindowEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int count);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint size,tick;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    static bool Untouched(uint start){
        var i=new LastInput{size=8};
        return GetLastInputInfo(ref i) && unchecked((int)(i.tick-start))<=0;
    }
    static bool ExplorerFrame(IntPtr window){
        var name=new StringBuilder(64);
        return GetClassName(window,name,64)>0 && name.ToString()=="CabinetWClass";
    }
    static readonly string revealOption=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"reveal.enabled");
    readonly string redirectOption=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"redirect-folders.enabled");
    volatile bool redirectFolders;
    IntPtr revealHook;
    WindowEvent onFrame;
    volatile int revealGeneration;
    static long allowExplorerUntil;
    readonly HashSet<IntPtr> existingFrames=new HashSet<IntPtr>();
    void EnableReveals(bool enable){
        revealGeneration++;
        if(revealHook!=IntPtr.Zero)UnhookWinEvent(revealHook);
        revealHook=IntPtr.Zero;existingFrames.Clear();
        if(!enable)return;
        onFrame=FrameShown;
        revealHook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,onFrame,0,0,2);
        Native.EnumWindows((h,p)=>{if(ExplorerFrame(h))existingFrames.Add(h);return true;},IntPtr.Zero);
    }
    void FrameShown(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time){
        if(obj!=0 || child!=0 || window==IntPtr.Zero || hook!=revealHook)return;
        try{
            if(!ExplorerFrame(window))return;
            existingFrames.RemoveWhere(h=>!IsWindow(h));
            if(!existingFrames.Add(window) || Stopwatch.GetTimestamp()<allowExplorerUntil || !Untouched(time))return;
            int pid;Native.GetWindowThreadProcessId(window,out pid);
            int generation=revealGeneration;
            new Thread(()=>WatchSelection(window,pid,time,generation)){IsBackground=true}.Start();
        }catch(Exception){}
    }
    sealed class ExplorerLocation {
        internal string Folder;
        internal string[] Selected;
        internal bool Same(ExplorerLocation other){
            return other!=null && pathsEqual.Equals(Folder,other.Folder) && Selected.SequenceEqual(other.Selected,pathsEqual);
        }
    }
    ExplorerLocation ReadSelection(object windows,IntPtr handle,ExplorerLocation expected,uint time,int generation){
        dynamic frame=null;
        foreach(dynamic view in (dynamic)windows){
            try{if(new IntPtr((long)view.HWND)!=handle)continue;}catch(Exception){continue;}
            if(frame!=null)return null;
            frame=view;
        }
        if(frame==null || frame.Busy || !IsWindowEnabled(handle))return null;
        dynamic doc=frame.Document;
        string folder=FolderPath((string)doc.Folder.Self.Path);
        if(folder.StartsWith(@"\\") || Special(folder))return null;
        dynamic selected=doc.SelectedItems();
        int count=selected.Count;
        if(count>1024)return null;
        if(count==0 && (!redirectFolders || folder.Length<3 || !NameIndex.LocalType(new DriveInfo(folder.Substring(0,3)).DriveType)))return null;
        var paths=new string[count];
        for(int n=0;n<count;n++){
            string file=FolderPath((string)selected.Item(n).Path);
            if(!pathsEqual.Equals(folder,Path.GetDirectoryName(file)))return null;
            paths[n]=file;
        }
        Array.Sort(paths,pathsEqual);
        var shown=new ExplorerLocation{Folder=folder,Selected=paths};
        if(shown.Same(expected) && generation==revealGeneration && Untouched(time) && IsWindowEnabled(handle))
            frame.Quit();
        return shown;
    }
    void WatchSelection(IntPtr window,int pid,uint time,int generation){
        try{
            using(var proc=Process.GetProcessById(pid))
                if(!pathsEqual.Equals(proc.MainModule.FileName,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")))return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            object windows=shell.Windows();
            ExplorerLocation previous=null;
            int stable=0;
            for(int attempt=0;attempt<12;attempt++){
                Thread.Sleep(90);
                if(!IsWindow(window) || !Untouched(time) || generation!=revealGeneration)return;
                if(Native.GetForegroundWindow()!=window){stable=0;continue;}
                ExplorerLocation items;
                try{items=ReadSelection(windows,window,null,time,generation);}catch(Exception){stable=0;continue;}
                if(items==null || !items.Same(previous)){stable=0;previous=items;continue;}
                // Give /select requests time to populate their selection before routing a bare folder.
                if(++stable<(items.Selected.Length==0?6:1))continue;
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(generation!=revealGeneration || !Untouched(time) || Native.GetForegroundWindow()!=window)return;
                    try{
                        if(items.Selected.Length==0 && (!redirectFolders || !FolderDefault("Directory")))return;
                        ShowFiles(items.Folder,null,items.Selected,()=>{
                            if(generation!=revealGeneration || browser==null || !Untouched(time))return;
                            IntPtr self=new WindowInteropHelper(browser).Handle;
                            Task.Run(()=>{
                                try{
                                    var fg=Native.GetForegroundWindow();
                                    if(generation!=revealGeneration || (fg!=window && fg!=self) || !IsWindow(window))return;
                                    dynamic again=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                                    ReadSelection((object)again.Windows(),window,items,time,generation);
                                }catch(Exception){}
                            });
                        });
                    }catch(Exception){}
                }));
                return;
            }
        }catch(Exception){}
    }
}
