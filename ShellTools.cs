using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

partial class AeroDock {
    sealed partial class Pane {
        static string[] cloudRoots=new string[0];
        static DateTime checkedCloud;
        static string[] FindCloudRoots(){
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string> include=path=>{
                if(String.IsNullOrWhiteSpace(path))return;
                path=Environment.ExpandEnvironmentVariables(path).TrimEnd('\\');
                if(path.Length>3 && path[1]==':' && path[2]=='\\' && NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType)
                    && Directory.Exists(path))paths.Add(path);
            };
            foreach(string key in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"})include(Environment.GetEnvironmentVariable(key));
            using(var accounts=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts")){
                if(accounts!=null)foreach(var id in accounts.GetSubKeyNames()){
                    using(var account=accounts.OpenSubKey(id))if(account!=null)include(account.GetValue("UserFolder") as string);
                }
            }
            string sid=WindowsIdentity.GetCurrent().User.Value;
            foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser}){
                using(var providers=hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager")){
                    if(providers==null)continue;
                    foreach(var name in providers.GetSubKeyNames()){
                        using(var roots=providers.OpenSubKey(name+@"\UserSyncRoots"))
                            if(roots!=null)include(roots.GetValue(sid) as string);
                    }
                }
            }
            return paths.OrderBy(x=>x).ToArray();
        }
        async void DiscoverCloud(){
            if(DateTime.UtcNow<checkedCloud)return;
            checkedCloud=DateTime.UtcNow.AddSeconds(30);
            try{
                cloudRoots=await Task.Run(()=>FindCloudRoots());
                if(!closed && host.LeftPane!=null){host.LeftPane.Sidebar();if(host.LeftPane.Current!=null)host.LeftPane.Fit();if(host.RightPane!=null)host.RightPane.Sidebar();}
            }catch(Exception ex){Debug.WriteLine(ex.Message);}
        }
        static bool InCloud(string path){
            return cloudRoots.Any(root=>String.Equals(root,path,StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase));
        }
        static string Availability(FileAttributes attr){
            int flags=(int)attr;
            if((flags&(0x1000|0x400000|0x40000))!=0)return "Online only";
            if((flags&0x80000)!=0)return "Keep offline";
            if((flags&0x100000)!=0)return "Freeable";
            return "";
        }
        void WindowsView(string kind,params string[] paths){
            try{ShellWindow.Open(kind,paths);}
            catch(Exception ex){MessageBox.Show(host,ex.Message,"Windows shell");}
        }
        void NativeTools(ContextMenu menu,MenuItem extra){
            extra.Items.Add(new Separator());
            var security=new MenuItem{Header="Permissions…"};
            var windows=new MenuItem{Header="Windows actions…",InputGestureText="Shift+F10"};
            var provider=new MenuItem{Header="Cloud provider actions…"};
            extra.Items.Add(security);extra.Items.Add(provider);extra.Items.Add(windows);
            security.Click+=(s,e)=>{if(One!=null)Permissions(One.Full);};
            windows.Click+=(s,e)=>NativeSelection();
            provider.Click+=(s,e)=>NativeSelection();
            menu.Opened+=(s,e)=>{
                security.IsEnabled=Selection.Count==1 && One!=null;
                provider.Visibility=One!=null && InCloud(One.Full)?Visibility.Visible:Visibility.Collapsed;
            };
        }
        void NativeSelection(){
            var paths=Selected();
            if(paths.Length==0){WindowsView("folder",Current.Path);return;}
            try{
                string parent=Path.GetDirectoryName(paths[0]);
                if(paths.Any(p=>!String.Equals(Path.GetDirectoryName(p),parent,StringComparison.OrdinalIgnoreCase))){
                    MessageBox.Show(host,"Select items from the same folder for Windows actions.","AeroFiles");return;
                }
                WindowsView("menu",paths);
            }catch(Exception ex){status.Text=ex.Message;}
        }
        static string[] SecuritySummary(string path){
            const AccessControlSections parts=AccessControlSections.Owner|AccessControlSections.Access;
            FileSystemSecurity rules=Directory.Exists(path)?(FileSystemSecurity)Directory.GetAccessControl(path,parts):File.GetAccessControl(path,parts);
            var owner=(SecurityIdentifier)rules.GetOwner(typeof(SecurityIdentifier));
            var list=new List<string>();
            Func<IdentityReference,string> account=id=>{
                try{return id.Translate(typeof(NTAccount)).Value;}catch(IdentityNotMappedException){return id.Value;}
            };
            list.Add("Owner    "+account(owner));
            list.Add("Inheritance    "+(rules.AreAccessRulesProtected?"Disabled":"Enabled"));
            foreach(FileSystemAccessRule entry in rules.GetAccessRules(true,true,typeof(SecurityIdentifier))){
                string flags=entry.IsInherited?"Inherited":"Explicit";
                list.Add(account(entry.IdentityReference)+"\n"+flags+"   •   "+entry.AccessControlType+"   •   "+entry.FileSystemRights+
                    (entry.InheritanceFlags==InheritanceFlags.None?"":"\n"+entry.InheritanceFlags+"   "+entry.PropagationFlags));
            }
            return list.ToArray();
        }
        void Permissions(string path){
            var dialog=new Window{Title="Permissions",Owner=host,Width=675,Height=520,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Background=Ink("#191B25"),MinWidth=490,MinHeight=340};
            var body=new DockPanel{Margin=new Thickness(20)};dialog.Content=body;
            var heading=Heading(Path.GetFileName(path),18);heading.ToolTip=path;Place(body,heading,Dock.Top);
            var note=Label("Windows access rules. Group membership and deny rules can affect effective access.",12);
            note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,8,0,14);Place(body,note,Dock.Top);
            var actions=Bar();actions.Margin=new Thickness(0,12,0,0);actions.HorizontalAlignment=HorizontalAlignment.Right;
            var list=new ListBox{Background=Ink("#242633"),Foreground=System.Windows.Media.Brushes.White,BorderThickness=new Thickness(0)};
            var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(12,8,12,8)));list.ItemContainerStyle=style;
            Func<Task> refresh=async ()=>{
                list.ItemsSource=new[]{"Reading access rules…"};
                try{list.ItemsSource=await Task.Run(()=>SecuritySummary(path));}
                catch(Exception ex){list.ItemsSource=new[]{ex.Message};}
            };
            Add(actions,"Refresh","Reload permissions",async ()=>await refresh());
            Add(actions,"Windows Security…","Edit permissions in Windows Security properties",()=>{
                try{
                    if(!SHObjectProperties(new System.Windows.Interop.WindowInteropHelper(dialog).Handle,2,path,"Security"))
                        WindowsView("menu",path);
                }catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Permissions");}
            },true);
            Add(actions,"Close","Close",()=>dialog.Close());
            Place(body,actions,Dock.Bottom);body.Children.Add(list);
            dialog.Loaded+=async (s,e)=>await refresh();
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            dialog.ShowDialog();
        }
    }
}
