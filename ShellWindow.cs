using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Drawing;
using Forms=System.Windows.Forms;

// Host the Windows namespace view out of process. Explorer extensions are
// loaded only on request, and never into the main dock's UI thread.
internal sealed class ShellWindow : Forms.Form {
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct Settings {public uint ViewMode,Flags;}
    [ComImport,Guid("DFD3B6B5-C10C-4BE9-85F6-A66969F402F6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBrowser {
        void Initialize(IntPtr parent,ref Rect bounds,ref Settings settings);
        void Destroy();
        void SetRect(IntPtr defer,Rect bounds);
        void SetPropertyBag([MarshalAs(UnmanagedType.LPWStr)]string name);
        void SetEmptyText([MarshalAs(UnmanagedType.LPWStr)]string text);
        void SetFolderSettings(ref Settings value);
        void Advise(IntPtr sink,out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void BrowseToIDList(IntPtr pidl,uint flags);
        void BrowseToObject(IntPtr item,uint flags);
        void FillFromObject(IntPtr source,int flags);
        void RemoveAll();
        void GetCurrentView(ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellView view);
    }
    [ComImport,Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellView {
        void GetWindow(out IntPtr window);
        void ContextSensitiveHelp(bool enter);
        void TranslateAccelerator(IntPtr message);
        void EnableModeless(bool enable);
        void UIActivate(uint state);
        void Refresh();
        void CreateViewWindow(IntPtr previous,IntPtr settings,IntPtr browser,IntPtr bounds,out IntPtr window);
        void DestroyViewWindow();
        void GetCurrentInfo(IntPtr settings);
        void AddPropertySheetPages(uint reserved,IntPtr callback,IntPtr data);
        void SaveViewState();
        [PreserveSig] int SelectItem(IntPtr child,uint flags);
        void GetItemObject(uint selection,ref Guid iid,out IntPtr obj);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHParseDisplayName(string name,IntPtr context,out IntPtr pidl,uint mask,out uint attrs);
    [DllImport("shell32.dll")]static extern IntPtr ILFindLastID(IntPtr pidl);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);
    const string Computer="::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    const string Bin="::{645FF040-5081-101B-9F08-00AA002F954E}";
    readonly Forms.Panel surface=new Forms.Panel{Dock=Forms.DockStyle.Fill};
    readonly Forms.Label caption=new Forms.Label{AutoSize=true,ForeColor=Color.White,Margin=new Forms.Padding(14,10,0,0)};
    readonly Forms.Timer ready=new Forms.Timer{Interval=160};
    readonly string[] args;
    IBrowser browser;
    int attempts;
    Rect BoundsForView(){return new Rect{Right=surface.ClientSize.Width,Bottom=surface.ClientSize.Height};}
    ShellWindow(string[] options){
        args=options;
        Text="AeroFiles  •  Windows shell";
        Font=new Font("Segoe UI",10);
        StartPosition=Forms.FormStartPosition.CenterScreen;
        AutoScaleMode=Forms.AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1010,640);MinimumSize=new Size(640,380);
        BackColor=Color.FromArgb(22,29,39);
        var bar=new Forms.FlowLayoutPanel{Dock=Forms.DockStyle.Top,Height=52,Padding=new Forms.Padding(8,4,0,0),WrapContents=false};
        Action<string,Action> add=(name,run)=>{
            var b=new Forms.Button{Text=name,AutoSize=true,Height=34,FlatStyle=Forms.FlatStyle.Flat,ForeColor=Color.White,
                BackColor=Color.FromArgb(44,58,76),Padding=new Forms.Padding(4,0,4,0)};
            b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{ready.Stop();try{run();}catch(Exception ex){caption.Text=ex.Message;}};
            bar.Controls.Add(b);
        };
        add("Back",()=>Navigate(null,0x4000));add("Forward",()=>Navigate(null,0x8000));
        add("Up",()=>Navigate(null,0x2000));add("This PC",()=>Navigate(Computer,0));
        add("Recycle Bin",()=>Navigate(Bin,0));
        bar.Controls.Add(caption);Controls.Add(surface);Controls.Add(bar);
        surface.Resize+=(s,e)=>{if(browser!=null && surface.ClientSize.Width>0 && surface.ClientSize.Height>0)
            try{browser.SetRect(IntPtr.Zero,BoundsForView());}catch(COMException){}};
        ready.Tick+=(s,e)=>SelectRequested();
        Shown+=(s,e)=>StartView();
        FormClosed+=(s,e)=>{
            ready.Stop();ready.Dispose();
            if(browser!=null){
                var active=browser;browser=null;
                try{active.Destroy();}catch(COMException){}
                Marshal.FinalReleaseComObject(active);
            }
        };
    }
    void StartView(){
        try{
            browser=(IBrowser)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("71F96385-DDD6-48D3-A0C1-AE06E8B055FB")));
            var area=BoundsForView();var settings=new Settings{ViewMode=4,Flags=1};
            browser.Initialize(surface.Handle,ref area,ref settings);
            browser.SetOptions(0xC6);
            browser.SetPropertyBag("AeroFiles.Native");
            string location=args[1]=="bin"?Bin:Computer;
            if(args.Length>=3 && (args[1]=="folder" || args[1]=="menu")){
                location=args[1]=="folder"?args[2]:Path.GetDirectoryName(args[2]);
                if(!Path.IsPathRooted(location) || !Directory.Exists(location))throw new IOException("Folder unavailable.");
            }
            Navigate(location,0);
            if(args[1]=="menu")ready.Start();
        }catch(Exception ex){caption.Text="Windows view unavailable";Forms.MessageBox.Show(this,ex.Message,"AeroFiles");Close();}
    }
    void Navigate(string name,uint flags){
        IntPtr id=IntPtr.Zero;
        try{
            uint attributes;
            if(name!=null)SHParseDisplayName(name,IntPtr.Zero,out id,0,out attributes);
            browser.BrowseToIDList(id,flags);
            caption.Text=name==Computer?"Connect and unlock a device to browse its files.":"Right-click for Windows actions";
        }finally{if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);}
    }
    void SelectRequested(){
        if(++attempts>20){ready.Stop();caption.Text="Right-click the item for Windows actions";return;}
        IShellView view=null;
        try{
            Guid iid=typeof(IShellView).GUID;browser.GetCurrentView(ref iid,out view);
            IntPtr hwnd;view.GetWindow(out hwnd);
            for(int i=2;i<args.Length;i++){
                IntPtr id=IntPtr.Zero;
                try{
                    uint attributes;SHParseDisplayName(args[i],IntPtr.Zero,out id,0,out attributes);
                    if(view.SelectItem(ILFindLastID(id),i==2?0x1Du:1u)!=0)return;
                }finally{if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);}
            }
            ready.Stop();caption.Text="Windows actions";
            PostMessage(hwnd,0x007B,hwnd,new IntPtr(-1));
        }catch(COMException){}finally{if(view!=null)Marshal.ReleaseComObject(view);}
    }
    internal static int Run(string[] args){
        if(args.Length<2)return 1;
        Forms.Application.EnableVisualStyles();
        Forms.Application.Run(new ShellWindow(args));return 0;
    }
    internal static void Open(string kind,params string[] paths){
        if(paths.Any(p=>p.Contains("\"") || !Path.IsPathRooted(p)))throw new IOException("Invalid shell path.");
        string line="--shell-view "+kind+" "+String.Join(" ",paths.Select(p=>"\""+p+(p.EndsWith("\\")?"\\":"")+"\""));
        if(line.Length>30000)throw new IOException("Select fewer items to open the Windows menu.");
        Process.Start(new ProcessStartInfo(typeof(ShellWindow).Assembly.Location,line){UseShellExecute=false});
    }
}
