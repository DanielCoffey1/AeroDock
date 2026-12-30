using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

partial class AeroDock {
    // Observe foreground transitions out of process. No replacement of shell DLLs,
    // injected code, simulated keystrokes, clipboard access or automatic confirmation.
    bool dialogsEnabled;
    int dialogGeneration;
    IntPtr previousForeground;
    DialogRequest activeDialog;
    readonly Dictionary<IntPtr,IntPtr> offeredDialogs=new Dictionary<IntPtr,IntPtr>();

    void EnableDialogs(bool enabled){
        dialogGeneration++;
        dialogsEnabled=enabled;
        previousForeground=IntPtr.Zero;
        offeredDialogs.Clear();
    }
    // The dock already samples the foreground window to handle fullscreen apps.
    // A new handle is cheap to screen before inspecting any controls.
    void CheckDialog(IntPtr window){
        if(!dialogsEnabled || window==previousForeground)return;
        previousForeground=window;
        if(window==IntPtr.Zero || picker!=null || !DialogRequest.Candidate(window,own))return;
        foreach(var key in offeredDialogs.Keys.Where(h=>!IsWindow(h) || !IsWindow(offeredDialogs[h])).ToArray())
            offeredDialogs.Remove(key);
        if(!offeredDialogs.ContainsKey(window))ProbeDialog(window,false);
    }
    void PickDialog(){ProbeDialog(Native.GetForegroundWindow(),true);}
    async void ProbeDialog(IntPtr window,bool manual){
        if(activeDialog!=null && activeDialog.IsOpen)return;
        int version=++dialogGeneration;
        try{
            if(DialogRequest.Candidate(window,own)){
                // Common Item Dialog windows gain focus before their child HWNDs exist.
                // Keep UI Automation off the dispatcher, including calls to other apps.
                var elapsed=Stopwatch.StartNew();
                foreach(int delay in new[]{manual?0:85,200,400,600}){
                    if(delay!=0)await Task.Delay(delay);
                    if(version!=dialogGeneration || Native.GetForegroundWindow()!=window)return;
                    var target=await Task.Run(()=>DialogRequest.Read(window,own));
                    if(version!=dialogGeneration || Native.GetForegroundWindow()!=window)return;
                    if(!manual && elapsed.ElapsedMilliseconds>3000)return;
                    if(target==null || !target.IsOpen)continue;
                    offeredDialogs[window]=target.Edit;
                    activeDialog=target;
                    ShowDialogPicker(target);
                    return;
                }
            }
        }catch(Exception){
            activeDialog=null;
        }
        if(manual && version==dialogGeneration)
            DialogUnavailable("Focus a standard Windows Open or Save As dialog with an editable file name and try again.");
    }

    internal sealed class DialogRequest {
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr window,Native.Callback callback,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
        [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr window);
        const int FileCombo=1148,FileEdit=1152,TypeCombo=1136;
        internal IntPtr Handle,Edit;
        internal string Folder,FileName,Title,AppName,TypeHint="";
        internal bool Save,FoldersOnly,Multiple;
        IntPtr accept,addressBar;
        int pid,own,busy;
        uint thread;
        int[] runtimeId;
        string original;
        volatile bool finished;

        static string ClassOf(IntPtr h){
            var s=new StringBuilder(80);
            GetClassName(h,s,s.Capacity);return s.ToString();
        }
        static bool Usable(IntPtr h){
            return h!=IntPtr.Zero && Native.IsWindowVisible(h) && IsWindowEnabled(h);
        }
        internal static bool Candidate(IntPtr h,int own){
            int pid;
            return h!=IntPtr.Zero && Native.GetWindowThreadProcessId(h,out pid)!=0 && pid!=own &&
                ClassOf(h)=="#32770";
        }
        static bool FloatCombo(IntPtr h){
            return GetDlgCtrlID(h)==0 && ClassOf(GetParent(h))=="FloatNotifySink";
        }
        static bool NameEntry(IntPtr h){
            if((Native.GetWindowLong(h,-16)&(0x20|0x800))!=0)return false; // password, read-only
            int id=GetDlgCtrlID(h);
            var parent=GetParent(h);
            return id==FileEdit || id==FileCombo || (ClassOf(parent)=="ComboBox" &&
                (GetDlgCtrlID(parent)==FileCombo || GetDlgCtrlID(GetParent(parent))==FileCombo ||
                 (id==1001 && FloatCombo(parent))));
        }
        internal bool IsOpen{
            get{
                int current;
                return !finished && Usable(Handle) && Native.GetWindowThreadProcessId(Handle,out current)==thread &&
                    current==pid && ClassOf(Handle)=="#32770" && IsChild(Handle,Edit) && IsChild(Handle,accept) &&
                    ClassOf(Edit)=="Edit" && NameEntry(Edit) && GetDlgCtrlID(accept)==1 && Usable(Edit);
            }
        }
        static ValuePattern Editable(AutomationElement element,int process){
            object value;
            if(element.Current.ProcessId!=process || element.Current.IsPassword ||
                element.Current.ControlType!=ControlType.Edit || !element.TryGetCurrentPattern(ValuePattern.Pattern,out value))
                return null;
            var pattern=(ValuePattern)value;
            return pattern.Current.IsReadOnly?null:pattern;
        }
        static string ComboText(IntPtr combo){
            try{
                object pattern;
                var control=AutomationElement.FromHandle(combo);
                if(control.TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return ((ValuePattern)pattern).Current.Value;
                if(control.TryGetCurrentPattern(SelectionPattern.Pattern,out pattern)){
                    var chosen=((SelectionPattern)pattern).Current.GetSelection();
                    if(chosen.Length==1)return chosen[0].Current.Name;
                }
            }catch(Exception){}
            return "";
        }
        static bool AllowsMultiple(IntPtr view){
            try{
                var host=AutomationElement.FromHandle(view);
                var list=host.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List));
                object pattern;
                if(list!=null && list.TryGetCurrentPattern(SelectionPattern.Pattern,out pattern))
                    return ((SelectionPattern)pattern).Current.CanSelectMultiple;
            }catch(Exception){}
            return false;
        }
        string Address(IEnumerable<IntPtr> bars){
            // Use only a real, local path. A virtual breadcrumb or a remote share
            // is not an invitation to access a network location.
            foreach(var bar in bars){
                try{
                    string label=AutomationElement.FromHandle(bar).Current.Name;
                    int i=label.IndexOf(@":\",StringComparison.Ordinal);
                    if(i<1 || !Char.IsLetter(label[i-1]))continue;
                    string path=Path.GetFullPath(label.Substring(i-1));
                    if(NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType) && Directory.Exists(path)){
                        addressBar=bar;
                        return path;
                    }
                }catch(Exception){}
            }
            return null;
        }
        internal static DialogRequest Read(IntPtr h,int owner){
            try{
                if(!Candidate(h,owner) || !Usable(h) || Native.IsIconic(h))return null;
                var r=new DialogRequest{Handle=h,own=owner};
                r.thread=Native.GetWindowThreadProcessId(h,out r.pid);
                var bars=new List<IntPtr>();
                IntPtr view=IntPtr.Zero,types=IntPtr.Zero,legacyFolder=IntPtr.Zero;
                var floatCombos=new List<IntPtr>();
                bool duplicate=false;
                EnumChildWindows(h,(child,state)=>{
                    if(!Native.IsWindowVisible(child))return true;
                    int id=GetDlgCtrlID(child);
                    switch(ClassOf(child)){
                        case "SHELLDLL_DefView":if(id==1121)view=child;break;
                        case "ToolbarWindow32":bars.Add(child);break;
                        case "ComboBox":
                            if(id==TypeCombo)types=child;
                            else if(id==1137)legacyFolder=child;
                            else if(FloatCombo(child))floatCombos.Add(child);
                            break;
                        case "Button":if(id==1)r.accept=child;break;
                        case "Edit":
                            if(NameEntry(child) && IsWindowEnabled(child)){
                                if(r.Edit!=IntPtr.Zero)duplicate=true;
                                r.Edit=child;
                            }
                            break;
                    }
                    return true;
                },IntPtr.Zero);
                if(duplicate || view==IntPtr.Zero || !r.IsOpen)return null;
                if(types==IntPtr.Zero)types=floatCombos.FirstOrDefault(c=>!IsChild(c,r.Edit));
                var field=AutomationElement.FromHandle(r.Edit);
                var edit=Editable(field,r.pid);
                if(edit==null)return null;
                var caption=new StringBuilder(256);
                Native.GetWindowText(h,caption,caption.Capacity);
                r.Title=caption.ToString();
                var action=AutomationElement.FromHandle(r.accept).Current.Name.Replace("&","").Trim().ToLowerInvariant();
                var title=r.Title.ToLowerInvariant();
                r.Save=action.StartsWith("save") || action.StartsWith("export") || title.StartsWith("save as");
                r.FoldersOnly=!r.Save && types==IntPtr.Zero && GetDlgCtrlID(r.Edit)==FileEdit &&
                    (GetParent(r.Edit)==h || action.Contains("folder") || title.Contains("select folder") ||
                    title.Contains("choose folder") || title.Contains("browse for folder"));
                if(!r.Save && !r.FoldersOnly && !(action.StartsWith("open") || title.StartsWith("open") ||
                    action=="select" || action=="choose" || action=="import" || action=="insert" ||
                    action=="attach" || action=="upload" || action=="load"))return null;
                using(var process=Process.GetProcessById(r.pid))r.AppName=process.ProcessName;
                r.runtimeId=field.GetRuntimeId();
                r.original=edit.Current.Value;
                r.FileName=r.FoldersOnly?"":r.original;
                r.Folder=r.Address(bars);
                if(r.Folder==null && legacyFolder!=IntPtr.Zero){
                    string location=ComboText(legacyFolder);
                    if(location.Length>=3 && location[1]==':' && location[2]==Path.DirectorySeparatorChar &&
                        NameIndex.LocalType(new DriveInfo(location.Substring(0,3)).DriveType) && Directory.Exists(location))
                        r.Folder=location;
                }
                if(types!=IntPtr.Zero)r.TypeHint=ComboText(types);
                r.Multiple=!r.Save && !r.FoldersOnly && AllowsMultiple(view);
                return r;
            }catch(Exception){return null;}
        }

        bool OwnsFocus(){
            int process;
            IntPtr fg=Native.GetForegroundWindow();
            return fg==Handle || (Native.GetWindowThreadProcessId(fg,out process)!=0 && process==own);
        }
        internal void Cancel(){
            if(IsOpen && OwnsFocus())Native.SetForegroundWindow(Handle);
            finished=true;
        }
        string FormatPaths(string[] paths){
            if(paths==null || paths.Length==0 || paths.Length>256 || (paths.Length>1 && !Multiple))return null;
            var absolute=new List<string>();
            string parent=null;
            foreach(string path in paths){
                if(String.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[]{'"','\n','\r','\0','*','?'})>=0 || Special(path))return null;
                string full=FolderPath(path);
                if(FoldersOnly?!Directory.Exists(full):!Save && !File.Exists(full))return null;
                string folder=Path.GetDirectoryName(full);
                if(parent!=null && !pathsEqual.Equals(parent,folder))return null;
                parent=folder;absolute.Add(full);
            }
            if(absolute.Count==1)return absolute[0];
            bool relative=Folder!=null && pathsEqual.Equals(Folder.TrimEnd('\\'),parent.TrimEnd('\\'));
            return String.Join(" ",absolute.Select(p=>"\""+(relative?Path.GetFileName(p):p)+"\""));
        }
        bool WriteSelection(string[] paths){
            // Relative multi-selection must never resolve in a different directory.
            if(paths.Length>1 && Folder!=null && addressBar!=IntPtr.Zero &&
               (!IsChild(Handle,addressBar) || !pathsEqual.Equals(Folder,Address(new[]{addressBar}))))return false;
            string text=FormatPaths(paths);
            if(String.IsNullOrEmpty(text) || text.Length>=32767 || !IsOpen || !OwnsFocus())return false;
            var field=AutomationElement.FromHandle(Edit);
            if(!runtimeId.SequenceEqual(field.GetRuntimeId()))return false;
            var value=Editable(field,pid);
            // If the user edited the original field or changed the dialog, do not overwrite it.
            if(value==null || value.Current.Value!=original || !IsOpen || !OwnsFocus())return false;
            value.SetValue(text);
            return IsOpen && value.Current.Value==text;
        }
        internal Task<bool> ApplyAsync(string path){return ApplyAsync(new[]{path});}
        internal async Task<bool> ApplyAsync(string[] paths){
            if(Interlocked.Exchange(ref busy,1)!=0)return false;
            try{
                if(!IsOpen || !OwnsFocus() || !await Task.Run(()=>WriteSelection(paths)))return false;
                if(!IsOpen)return false;
                if(OwnsFocus())Native.SetForegroundWindow(Handle);
                finished=true;
                return true;
            }catch(Exception){return false;}
            finally{Interlocked.Exchange(ref busy,0);}
        }
    }
}
