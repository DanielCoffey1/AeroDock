using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Threading;

// Windows Shell COM contracts. Member order follows exdisp.h and shobjidl_core.h.
// Only Shell automation queries and item selection are supported.
[ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface IShellWindowsList {
    int Count();
    object Item(ref object index);
    object Enumerator();
    int Register([MarshalAs(UnmanagedType.IDispatch)] object window,int hwnd,int kind);
    int RegisterPending(int thread,ref object location,ref object root,int kind);
    void Revoke(int cookie);
    void OnNavigate(int cookie,ref object location);
}

[ComVisible(true),Guid("0002DF05-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IFileBrowserApp {
    void GoBack();void GoForward();void GoHome();void GoSearch();
    void Navigate(string url,ref object flags,ref object frame,ref object data,ref object headers);
    void Refresh();void Refresh2(ref object level);void Stop();
    [DispId(200)] object Application{[return:MarshalAs(UnmanagedType.IDispatch)]get;}
    [DispId(201)] object Parent{[return:MarshalAs(UnmanagedType.IDispatch)]get;}
    [DispId(202)] object Container{[return:MarshalAs(UnmanagedType.IDispatch)]get;}
    [DispId(203)] object Document{[return:MarshalAs(UnmanagedType.IDispatch)]get;}
    [DispId(204)] bool TopLevelContainer{get;}
    [DispId(205)] string Type{get;}
    [DispId(206)] int Left{get;set;}
    [DispId(207)] int Top{get;set;}
    [DispId(208)] int Width{get;set;}
    [DispId(209)] int Height{get;set;}
    [DispId(210)] string LocationName{get;}
    [DispId(211)] string LocationURL{get;}
    [DispId(212)] bool Busy{get;}
    void Quit();void ClientToWindow(ref int width,ref int height);void PutProperty(string key,object value);
    object GetProperty(string key);
    [DispId(0)] string Name{get;}
    [DispId(-515)] IntPtr HWND{get;}
    [DispId(400)] string FullName{get;}
    [DispId(401)] string Path{get;}
    [DispId(402)] bool Visible{get;set;}
    [DispId(403)] bool StatusBar{get;set;}
    [DispId(404)] string StatusText{get;set;}
    [DispId(405)] int ToolBar{get;set;}
    [DispId(406)] bool MenuBar{get;set;}
    [DispId(407)] bool FullScreen{get;set;}
}
[ComVisible(true),Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IViewServices {
    [PreserveSig]int QueryService(ref Guid service,ref Guid iid,out IntPtr result);
}
[ComVisible(true),Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISelectionView {
    IntPtr GetWindow();void ContextSensitiveHelp(int enter);void TranslateAccelerator(IntPtr msg);
    void EnableModeless(int enable);void UIActivate(uint state);void Refresh();
    IntPtr CreateViewWindow(IntPtr prior,IntPtr settings,IntPtr browser,IntPtr rect);
    void DestroyViewWindow();void GetCurrentInfo(IntPtr settings);
    void AddPropertySheetPages(uint reserved,IntPtr callback,IntPtr arg);void SaveViewState();
    void SelectItem(IntPtr relative,uint flags);
    void GetItemObject(uint item,ref Guid iid,out IntPtr value);
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None),ComDefaultInterface(typeof(IFileBrowserApp))]
public sealed class AeroSelectionView:IFileBrowserApp,IViewServices,ISelectionView {
    [DllImport("shell32.dll")]static extern IntPtr ILCombine(IntPtr folder,IntPtr item);
    [DllImport("shell32.dll")]static extern int SHGetNameFromIDList(IntPtr id,uint kind,[MarshalAs(UnmanagedType.LPWStr)]out string path);
    internal readonly string folder;
    readonly byte[] location;
    readonly Action<string,uint> select;
    internal AeroSelectionView(IntPtr hwnd,string path,byte[] id,Action<string,uint> notify){
        HWND=hwnd;folder=path;location=id;select=notify;
    }
    public IntPtr HWND{get;private set;}
    public object Document{get{return this;}}
    public int QueryService(ref Guid service,ref Guid iid,out IntPtr result){
        result=IntPtr.Zero;
        if(iid!=typeof(ISelectionView).GUID)return unchecked((int)0x80004002);
        result=Marshal.GetComInterfaceForObject(this,typeof(ISelectionView));return 0;
    }
    public void SelectItem(IntPtr relative,uint flags){
        if(relative==IntPtr.Zero || (flags&1)==0)return;
        var pin=GCHandle.Alloc(location,GCHandleType.Pinned);
        try{
            var full=ILCombine(pin.AddrOfPinnedObject(),relative);
            if(full==IntPtr.Zero)return;
            try{
                string path;
                if(SHGetNameFromIDList(full,0x80058000,out path)==0 &&
                    String.Equals(System.IO.Path.GetDirectoryName(path),folder,StringComparison.OrdinalIgnoreCase))select(path,flags);
            }finally{Marshal.FreeCoTaskMem(full);}
        }finally{pin.Free();}
    }
    public IntPtr GetWindow(){return HWND;}
    public string LocationURL{get{return new Uri(folder).AbsoluteUri;}}
    public string LocationName{get{return folder;}}
    public string Name{get{return "AeroFiles";}}
    public string FullName{get{return typeof(AeroSelectionView).Assembly.Location;}}
    public string Path{get{return System.IO.Path.GetDirectoryName(FullName);}}
    public object Application{get{return this;}}
    public object Parent{get{return this;}}
    public object Container{get{return this;}}
    public bool TopLevelContainer{get{return true;}}
    public bool Busy{get{return false;}}
    public string Type{get{return "Folder";}}
    public bool Visible{get{return true;}set{}}
    public int Left{get;set;}public int Top{get;set;}public int Width{get;set;}public int Height{get;set;}
    public bool StatusBar{get;set;}public string StatusText{get;set;}public int ToolBar{get;set;}
    public bool MenuBar{get;set;}public bool FullScreen{get;set;}
    static void Unsupported(){throw new NotImplementedException();}
    public void GoBack(){Unsupported();}public void GoForward(){Unsupported();}public void GoHome(){Unsupported();}public void GoSearch(){Unsupported();}
    public void Navigate(string url,ref object flags,ref object frame,ref object data,ref object headers){Unsupported();}
    public void Refresh(){Unsupported();}public void Refresh2(ref object level){Unsupported();}public void Stop(){Unsupported();}
    public void Quit(){Unsupported();}public void ClientToWindow(ref int width,ref int height){Unsupported();}
    public void PutProperty(string key,object value){Unsupported();}
    public object GetProperty(string key){return null;}
    public void ContextSensitiveHelp(int enter){Unsupported();}public void TranslateAccelerator(IntPtr msg){Unsupported();}
    public void EnableModeless(int enable){Unsupported();}public void UIActivate(uint state){Unsupported();}
    public IntPtr CreateViewWindow(IntPtr prior,IntPtr settings,IntPtr browser,IntPtr rect){throw new NotImplementedException();}
    public void DestroyViewWindow(){Unsupported();}public void GetCurrentInfo(IntPtr settings){Unsupported();}
    public void AddPropertySheetPages(uint reserved,IntPtr callback,IntPtr arg){Unsupported();}public void SaveViewState(){Unsupported();}
    public void GetItemObject(uint item,ref Guid iid,out IntPtr value){throw new NotImplementedException();}
}

partial class AeroDock {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr ILCreateFromPathW(string path);
    [DllImport("shell32.dll")]static extern int ILGetSize(IntPtr pidl);
    [DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]static extern int WindowThread(IntPtr window,out int pid);
    sealed class FolderRegistration {
        readonly Dispatcher owner;
        readonly Action<string[]> show;
        readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
        readonly HashSet<string> pending=new HashSet<string>(pathsEqual);
        IShellWindowsList windows;
        int cookie;
        volatile int version;
        string current;
        internal FolderRegistration(Action<string[]> reveal){
            owner=Dispatcher.CurrentDispatcher;show=reveal;
            settle.Tick+=(s,e)=>{settle.Stop();if(pending.Count==0)return;var files=pending.ToArray();pending.Clear();show(files);};
        }
        void Selected(string file,uint flags,int generation){
            owner.BeginInvoke(new Action(()=>{
                if(generation!=version)return;
                if((flags&4)!=0)pending.Clear();
                pending.Add(file);settle.Stop();settle.Start();
            }));
        }
        internal void Set(IntPtr handle,string folder){
            if(pathsEqual.Equals(folder,current))return;
            current=folder;int generation=++version;
            pending.Clear();settle.Stop();
            int pid;int thread=WindowThread(handle,out pid);
            System.Threading.Tasks.Task.Run(()=>{
                lock(this){
                    if(generation!=version)return;
                    try{
                        if(cookie!=0){try{windows.Revoke(cookie);}catch{}cookie=0;}
                        windows=null;
                        if(folder==null)return;
                        IntPtr id=ILCreateFromPathW(folder);
                        if(id==IntPtr.Zero)return;
                        var bytes=new byte[ILGetSize(id)];
                        try{Marshal.Copy(id,bytes,0,bytes.Length);}finally{Marshal.FreeCoTaskMem(id);}
                        object location=bytes,root=null;
                        windows=(IShellWindowsList)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                        int waiting=windows.RegisterPending(thread,ref location,ref root,1);
                        try{
                            var view=new AeroSelectionView(handle,folder,bytes,(path,flags)=>Selected(path,flags,generation));
                            cookie=windows.Register(view,handle.ToInt32(),1);
                            windows.OnNavigate(cookie,ref location);
                        }finally{if(cookie!=waiting)try{windows.Revoke(waiting);}catch{}}
                    }catch(Exception){owner.BeginInvoke(new Action(()=>{if(version==generation)current=null;}));}
                }
            });
        }
    }
    FolderRegistration registration;
    void Advertise(){
        if(registration==null)registration=new FolderRegistration(files=>{if(browser!=null)RevealItems(files);});
        string folder=null;
        IntPtr handle=IntPtr.Zero;
        if(browser!=null){
            handle=new WindowInteropHelper(browser).Handle;
            var pane=browser.Active;
            if(!preview && pane!=null && pane.Current!=null && pane.Current.Term=="" && !pane.SpecialPage && !pane.Current.Path.StartsWith(@"\\")
                && FolderDefault("Directory"))folder=pane.Current.Path;
        }
        registration.Set(handle,folder);
    }
}
