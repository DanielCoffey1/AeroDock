using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// Exercises the real launcher, file watcher and Windows Apps folder. No global
// shortcuts, dock, startup links, user settings or application launches.
class CatalogTests {
    [STAThread] public static int Main(string[] args){
        var app=new AeroDock{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Startup+=async (s,e)=>{
            try{await app.TestCatalog(args.FirstOrDefault());app.Shutdown(0);}
            catch(Exception ex){Console.Error.WriteLine(ex);app.Shutdown(1);}
        };
        return app.Run();
    }
}

partial class AeroDock {
    static void AssertCatalog(bool ok,string message){
        if(!ok)throw new Exception(message);
        Console.WriteLine("PASS  "+message);
    }
    async Task WaitForCatalog(Func<bool> done){
        long stop=appClock.ElapsedMilliseconds+12000;
        while(!done()){
            if(appClock.ElapsedMilliseconds>=stop)throw new TimeoutException("Catalog refresh timed out");
            await Task.Delay(40);
        }
    }
    internal async Task TestCatalog(string name){
        LoadTheme();
        StartAppCatalog();
        var target=apps.First(a=>name==null?(a.Name!="Settings" && !a.Name.StartsWith("ms-resource:")):a.Name==name);
        string id=target.Id;
        AssertCatalog((string)RegisteredEntry(id).Path==id,"Shell can resolve the registered app for launch");
        foreach(var w in appWatchers)w.Dispose();
        appWatchers.Clear();
        var other=apps.First(a=>a.Id!=id);
        var custom=new Item{Id=@"C:\Example\test.txt",Name="Example",PathShortcut=true};
        apps.Add(filesApp);apps.Add(custom);
        pins.Add(other);pins.Add(custom);pins.Add(filesApp);
        var original=pins.ToArray();
        apps.Remove(target);
        menu=new Window{Content=ComposeLauncher(),ShowInTaskbar=false,ShowActivated=false,
            Width=712,Height=582,Left=-30000,Top=-30000,Opacity=0};
        menu.Show();
        query.Text=target.Name;
        Choose(1);
        pinnedList=new StackPanel();catalogList=new StackPanel();
        searchBox=new TextBox{Text=target.Name};
        RenderLists();
        AssertCatalog(!matches.Any(a=>a.Id==id),"Stale launcher reproduced");
        string dir=Path.Combine(Path.GetTempPath(),"AeroDock-test-"+Guid.NewGuid().ToString("N"));
        string marker=Path.Combine(dir,"sample.lnk");
        Directory.CreateDirectory(dir);
        try{
            WatchStartMenu(dir);
            Interlocked.Exchange(ref appChangeDue,Int64.MaxValue);
            File.WriteAllText(marker,"");
            File.AppendAllText(marker,"change");
            await WaitForCatalog(()=>Interlocked.Read(ref appChangeDue)!=Int64.MaxValue);
            CheckApps();
            AssertCatalog(!scanningApps,"Installer changes are coalesced");
            await WaitForCatalog(()=>{CheckApps();return matches.Any(a=>a.Id==id);});
            AssertCatalog(query.Text==target.Name && matches.Count(a=>a.Id==id)==1,"Apps refreshes in place without losing the query");
            AssertCatalog(catalogList.Children.OfType<DockPanel>().Any(row=>row.Children.OfType<TextBlock>().Any(t=>t.Text==target.Name)),
                "Find apps refreshes in place");
            AssertCatalog(pins.SequenceEqual(original) && apps.Contains(custom) && apps.Contains(filesApp),"Pins, paths and AeroFiles are preserved");
            var installed=apps.Single(a=>a.Id==id);
            var all=ReadRegisteredApps();
            AssertCatalog(!MergeRegisteredApps(all),"Unchanged scans do not rebuild the UI");
            pins.Add(installed);
            all.First(a=>a.Id==id).Name="Updated name";
            AssertCatalog(MergeRegisteredApps(all) && installed.Name=="Updated name","Renamed apps keep pin identity");
            all.RemoveAll(a=>a.Id==id);
            AssertCatalog(MergeRegisteredApps(all) && !apps.Any(a=>a.Id==id),"Uninstalled apps leave search");
            Choose(0);
            await WaitForCatalog(()=>running==null);
            lastAppScan=appClock.ElapsedMilliseconds-31000;
            CheckApps();
            await WaitForCatalog(()=>!scanningApps && running==null);
            AssertCatalog(matches.Any(a=>a==installed && a.Name==target.Name),"All recovers registrations without a shortcut notification");
            apps.Remove(installed);
            CheckApps(true);
            await WaitForCatalog(()=>!scanningApps && running==null);
            AssertCatalog(apps.Count(a=>a==installed)==1,"Manual refresh restores the app without duplicates");
        }finally{
            foreach(var w in appWatchers)w.Dispose();
            appWatchers.Clear();
            File.Delete(marker);Directory.Delete(dir);
        }
    }
}
