using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

partial class AeroDock {
    readonly List<FileSystemWatcher> appWatchers=new List<FileSystemWatcher>();
    readonly Stopwatch appClock=Stopwatch.StartNew();
    long appChangeDue=Int64.MaxValue, appRetryDue=Int64.MaxValue, lastAppScan;
    bool scanningApps;

    // Never hand an apartment-bound Shell object from the scanner to the UI.
    // Resolve the current registration when opening, including after an update.
    static dynamic RegisteredEntry(string id){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        dynamic folder=shell.NameSpace("shell:AppsFolder");
        try{
            dynamic entry=folder.ParseName(id);
            if(entry!=null && String.Equals((string)entry.Path,id,StringComparison.OrdinalIgnoreCase))return entry;
        }catch(COMException){}
        // Some shell providers list an entry without supporting ParseName for its ID.
        foreach(dynamic item in folder.Items()){
            try{if(String.Equals((string)item.Path,id,StringComparison.OrdinalIgnoreCase))return item;}
            catch(COMException){}
        }
        throw new InvalidOperationException("Windows can no longer find this app. Press F5 in Apps to refresh.");
    }

    static List<Item> ReadRegisteredApps(){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        dynamic folder=shell.NameSpace("shell:AppsFolder");
        var found=new List<Item>();
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(dynamic entry in folder.Items()){
            try{
                string name=entry.Name,id=entry.Path;
                if(String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(id) || !ids.Add(id))continue;
                string target=null;
                try{target=entry.ExtendedProperty("System.Link.TargetParsingPath") as string;}catch(COMException){}
                found.Add(new Item{Name=name,Id=id,Target=target,RegisteredApp=true});
            }catch(COMException){}
        }
        return found;
    }

    void StartAppCatalog(){
        foreach(var special in new[]{Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu})
            WatchStartMenu(Environment.GetFolderPath(special));
        try{apps.AddRange(ReadRegisteredApps());}
        catch(Exception ex){Debug.WriteLine(ex.Message);}
        lastAppScan=appClock.ElapsedMilliseconds;
        if(apps.Count==0)appRetryDue=lastAppScan+5000;
    }

    void WatchStartMenu(string folder){
        if(String.IsNullOrEmpty(folder) || !Directory.Exists(folder))return;
        FileSystemWatcher watcher=null;
        try{
            watcher=new FileSystemWatcher(folder);
            watcher.IncludeSubdirectories=true;
            watcher.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite;
            watcher.Created+=AppChange;
            watcher.Deleted+=AppChange;
            watcher.Renamed+=AppChange;
            watcher.Changed+=AppChange;
            watcher.Error+=AppChange;
            watcher.EnableRaisingEvents=true;
            appWatchers.Add(watcher);
        }catch(Exception ex){
            if(watcher!=null)watcher.Dispose();
            Debug.WriteLine(ex.Message);
        }
    }

    void AppChange(object sender,EventArgs e){
        // Collapse bursts of installer writes. The shell can lag behind the shortcut.
        Interlocked.Exchange(ref appChangeDue,appClock.ElapsedMilliseconds+1200);
    }

    void CheckApps(bool force=false){
        long now=appClock.ElapsedMilliseconds;
        if(scanningApps){
            if(force)appRetryDue=now;
            return;
        }
        long change=Interlocked.Read(ref appChangeDue);
        // Store apps need not create a shortcut. Poll less often when nobody is searching.
        long interval=(menu.IsVisible || preferences!=null)?30000:300000;
        if(!force && now<change && now<appRetryDue && now-lastAppScan<interval)return;
        if(now>=appRetryDue)appRetryDue=Int64.MaxValue;
        if(now>=change){
            Interlocked.CompareExchange(ref appChangeDue,Int64.MaxValue,change);
            appRetryDue=now+9000;
        }
        scanningApps=true;
        var worker=new Thread(()=>{
            List<Item> snapshot=null;
            try{snapshot=ReadRegisteredApps();}
            catch(Exception ex){Debug.WriteLine(ex.Message);}
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                scanningApps=false;
                lastAppScan=appClock.ElapsedMilliseconds;
                if(snapshot==null || snapshot.Count==0){
                    appRetryDue=lastAppScan+15000;
                    return;
                }
                if(!MergeRegisteredApps(snapshot))return;
                signature=null;
                if(menu.IsVisible && scope<=1)Filter(true,true);
                if(pinnedList!=null)RenderLists();
            }));
        }){IsBackground=true,Name="AeroDock app refresh"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    bool MergeRegisteredApps(List<Item> snapshot){
        // Keep object identity for dock slots, pins and a selected result. Never reimport
        // Windows pins or remove user-added paths, executables or the built-in AeroFiles.
        var known=new Dictionary<string,Item>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in apps.Concat(pins))if(item.RegisteredApp)known[item.Id]=item;
        var next=apps.Where(a=>!a.RegisteredApp).ToList();
        var seen=new HashSet<string>(next.Select(a=>a.Id),StringComparer.OrdinalIgnoreCase);
        bool changed=false;
        foreach(var current in snapshot){
            if(!seen.Add(current.Id))continue;
            Item prior;
            if(known.TryGetValue(current.Id,out prior)){
                if(prior.Name!=current.Name || prior.Target!=current.Target || prior.Id!=current.Id){
                    prior.Name=current.Name;prior.Target=current.Target;prior.Id=current.Id;
                    prior.Image=null;
                    changed=true;
                }
                next.Add(prior);
            }else{
                next.Add(current);
                changed=true;
            }
        }
        if(!changed && apps.Count==next.Count && apps.All(a=>seen.Contains(a.Id)))return false;
        next.Sort((a,b)=>String.Compare(a.Name,b.Name,true));
        apps.Clear();apps.AddRange(next);
        return true;
    }
}
