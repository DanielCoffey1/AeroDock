using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

partial class AeroDock {
    static readonly string executable=typeof(AeroDock).Assembly.Location;
    static readonly string[] folderClasses={"Directory","Drive"};
    const string pcClass=@"CLSID\{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    const string binClass=@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}";
    static readonly string[] desktopClasses={pcClass,binClass};
    const string pcTitle="This PC",binTitle="Recycle Bin";
    static bool Special(string path){return path==pcTitle || path==binTitle;}
    static string OpenCommand(string kind){
        if(kind==pcClass || kind==binClass)return "\""+executable+"\" "+(kind==pcClass?"--this-pc":"--recycle-bin");
        return FolderCommand;
    }
    const string classes=@"Software\Classes\";
    static string FolderCommand {get{return "\""+executable+"\" --open-folder \"%1\\.\"";}}
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int id,uint flags,IntPtr a,IntPtr b);
    static string ReadDefault(RegistryKey key){
        return key==null?null:key.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
    static bool OwnVerb(string kind,RegistryKey shell,string verb){
        if(shell==null || (verb!="open" && verb!="AeroDock.Open"))return false;
        using(var v=shell.OpenSubKey(verb))
        using(var c=shell.OpenSubKey(verb+@"\command"))
            return v!=null && String.Equals(v.GetValue("AeroDockOwner") as string,executable,StringComparison.OrdinalIgnoreCase)
                && String.Equals(ReadDefault(c),OpenCommand(kind),StringComparison.OrdinalIgnoreCase);
    }
    static bool FolderDefault(string kind){
        using(var shell=Registry.CurrentUser.OpenSubKey(classes+kind+@"\shell"))
            return OwnVerb(kind,shell,ReadDefault(shell));
    }
    static void RestoreDefault(string kind){
        string key=classes+kind+@"\shell";
        using(var shell=Registry.CurrentUser.OpenSubKey(key,true)){
            if(shell==null)return;
            foreach(string name in new[]{"open","AeroDock.Open"}){
                if(!OwnVerb(kind,shell,name))continue;
                using(var v=shell.OpenSubKey(name,true)){
                    if(ReadDefault(shell)==name){
                        var old=v.GetValue("Previous",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if(old==null)shell.DeleteValue("",false);
                        else shell.SetValue("",old,v.GetValueKind("Previous"));
                    }
                    using(var c=v.OpenSubKey("command",true)){
                        c.DeleteValue("",false);
                        if(c.ValueCount==0 && c.SubKeyCount==0)v.DeleteSubKey("command");
                    }
                    foreach(var value in new[]{"","Previous","AeroDockOwner"})v.DeleteValue(value,false);
                    if(v.ValueCount==0 && v.SubKeyCount==0)shell.DeleteSubKey(name);
                }
            }
        }
    }
    static void SetDefaults(bool enable,bool desktop=false){
        var added=new System.Collections.Generic.List<string>();
        try{
            foreach(string kind in (desktop?desktopClasses:folderClasses)){
                if(!enable){RestoreDefault(kind);continue;}
                if(FolderDefault(kind))continue;
                RestoreDefault(kind);
                string path=kind+@"\shell";
                using(var shell=Registry.CurrentUser.CreateSubKey(classes+path)){
                    string name="open";
                    using(var existing=Registry.ClassesRoot.OpenSubKey(path+@"\open"))
                        if(desktop || existing!=null)name="AeroDock.Open";
                    using(var conflict=shell.OpenSubKey(name))
                        if(conflict!=null)throw new IOException("Folder command already in use.");
                    var old=shell.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if(old!=null && !(old is string))throw new IOException("Unsupported folder association.");
                    using(var verb=shell.CreateSubKey(name)){
                        if(old!=null)verb.SetValue("Previous",old,shell.GetValueKind(""));
                        verb.SetValue("AeroDockOwner",executable);
                        verb.SetValue("","Open in AeroFiles");
                        using(var command=verb.CreateSubKey("command"))command.SetValue("",OpenCommand(kind));
                    }
                    added.Add(kind);
                    shell.SetValue("",name);
                }
            }
        }catch{foreach(var kind in added)RestoreDefault(kind);throw;}
        finally{SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}
    }
    static string FolderPath(string path){
        if(Special(path))return path;
        if(String.IsNullOrEmpty(path) || path.IndexOf('"')>=0 || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\") ||
            !(path.StartsWith(@"\\") || (path.Length>=3 && path[1]==':' && path[2]=='\\')))throw new IOException("Invalid folder.");
        path=Path.GetFullPath(path);
        return path.Length>3?path.TrimEnd('\\'):path;
    }
    void OpenLocation(string path){
        if(Special(path)){ShowFiles(path);return;}
        if(browser!=null){
            var pane=browser.Active;
            if(pane.Current!=null && (pane.Current.Term!="" || !String.Equals(pane.Current.Path,path,StringComparison.OrdinalIgnoreCase)))
                pane.NewPage(path);
            else pane.Visit(path);
            ShowFiles();
        }else ShowFiles(path);
    }
    static string PipeName(){
        using(var user=WindowsIdentity.GetCurrent())
        using(var self=Process.GetCurrentProcess())return "AeroDock.Folders."+user.User.Value+"."+self.SessionId;
    }
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle handle,out uint id);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    static int ForwardFolder(string path){
        try{
            using(var pipe=new NamedPipeClientStream(".",PipeName(),PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)){
                pipe.Connect(3500);
                uint id;
                if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out id))throw new IOException();
                using(var server=Process.GetProcessById((int)id))
                    if(!String.Equals(executable,server.MainModule.FileName,StringComparison.OrdinalIgnoreCase))throw new IOException();
                AllowSetForegroundWindow(id);
                byte[] data=Encoding.Unicode.GetBytes(path);
                pipe.Write(data,0,data.Length);pipe.WaitForPipeDrain();
                return 0;
            }
        }catch{if(Special(path))ShellWindow.Open(path==pcTitle?"pc":"bin");else ShellWindow.Open("folder",path);return 1;}
    }
    void ListenFolders(){
        var acl=new PipeSecurity();
        using(var user=WindowsIdentity.GetCurrent())
            acl.AddAccessRule(new PipeAccessRule(user.User,PipeAccessRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        var name=PipeName();
        new Thread(()=>{
            byte[] data=new byte[65536];
            while(true){
                try{
                    using(var pipe=new NamedPipeServerStream(name,PipeDirection.In,1,PipeTransmissionMode.Message,PipeOptions.Asynchronous,data.Length,0,acl)){
                        pipe.WaitForConnection();
                        var read=pipe.BeginRead(data,0,data.Length,null,null);
                        int n;
                        using(var signal=read.AsyncWaitHandle){
                            if(!signal.WaitOne(2000))continue;
                            n=pipe.EndRead(read);
                        }
                        if(n==0 || n%2!=0 || !pipe.IsMessageComplete)continue;
                        string target=FolderPath(Encoding.Unicode.GetString(data,0,n));
                        Dispatcher.BeginInvoke(new Action(()=>OpenLocation(target)));
                    }
                }catch(Exception){Thread.Sleep(250);}
            }
        }){IsBackground=true}.Start();
    }
}
