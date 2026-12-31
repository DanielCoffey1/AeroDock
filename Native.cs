using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

internal static partial class Native {
    // Only track whether a Windows key is held alone. Route plain Win+E to AeroFiles.
    internal const int ToggleLauncher = 0x8001;
    delegate IntPtr KeyCallback(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SetWindowsHookEx(int kind, KeyCallback callback, IntPtr module, uint thread);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    static readonly KeyCallback winCallback=OnWinKey;
    static IntPtr keyHook, dockHandle;
    static int held;
    static bool solo,filesKey;
    internal const int OpenFiles=0x8002;
    internal static void BindWindowsKey(IntPtr window) {
        dockHandle=window;
        keyHook=SetWindowsHookEx(13,winCallback,GetModuleHandle(null),0);
        if(keyHook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    internal static void ReleaseWindowsKey(){
        if(keyHook!=IntPtr.Zero)UnhookWindowsHookEx(keyHook);
        keyHook=IntPtr.Zero;
    }
    static IntPtr OnWinKey(int code,IntPtr msg,IntPtr data){
        if(code==0){
            int key=Marshal.ReadInt32(data);
            bool down=msg.ToInt32()==0x100 || msg.ToInt32()==0x104;
            if(key==0x45 && (filesKey || (down && held!=0 && solo && GetAsyncKeyState(16)>=0 && GetAsyncKeyState(17)>=0 && GetAsyncKeyState(18)>=0))){
                if(down && !filesKey){
                    solo=false;
                    keybd_event(0xA2,0x1D,0,UIntPtr.Zero);
                    keybd_event(0xA2,0x1D,2,UIntPtr.Zero);
                    PostMessage(dockHandle,OpenFiles,IntPtr.Zero,IntPtr.Zero);
                }
                filesKey=down;return new IntPtr(1);
            }
            if(key==0x5B || key==0x5C){
                if(down && held==0){
                    held=key;
                    solo=GetAsyncKeyState(16)>=0 && GetAsyncKeyState(17)>=0 && GetAsyncKeyState(18)>=0;
                    // Leave Win down until we know whether this is a shortcut.
                }else if(key!=held)solo=false;
                else if(!down){
                    held=0;
                    if(solo){
                        solo=false;
                        // Cancel native Start with a brief Ctrl modifier before releasing Win.
                        keybd_event(0xA2,0x1D,0,UIntPtr.Zero);
                        keybd_event(0xA2,0x1D,2,UIntPtr.Zero);
                        keybd_event((byte)key,(byte)key,3,UIntPtr.Zero);
                        PostMessage(dockHandle,ToggleLauncher,IntPtr.Zero,IntPtr.Zero);
                        return new IntPtr(1);
                    }
                }
            }else if(held!=0)solo=false;
        }
        return CallNextHookEx(IntPtr.Zero,code,msg,data);
    }
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] internal static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll")] internal static extern IntPtr GetClassLongPtr(IntPtr h,int index);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
    internal delegate bool Callback(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(Callback f,IntPtr p);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int val,int size);
    [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int size);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bmp,uint start,uint count,byte[] pixels,int[] header,uint mode);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x,int y,int w,int h,int rx,int ry);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool repaint);
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr h,ref AttributeData value);
    [StructLayout(LayoutKind.Sequential)] struct AttributeData { public int Attribute;public IntPtr Data;public int Length; }
    internal static void Frost(IntPtr h,int width,int height,int radius){
        var region=CreateRoundRectRgn(0,0,width+1,height+1,radius*2,radius*2);
        if(SetWindowRgn(h,region,true)==0) DeleteObject(region);
        var data=new AttributeData{Attribute=19,Data=Marshal.AllocHGlobal(16),Length=16};
        try {
            Marshal.Copy(new int[]{4,2,unchecked((int)0x76221F1D),0},0,data.Data,4);
            SetWindowCompositionAttribute(h,ref data);
        }catch(EntryPointNotFoundException){}
        finally{Marshal.FreeHGlobal(data.Data);}
    }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ImageFactory { void GetImage(System.Drawing.Size size, uint flags,out IntPtr bitmap); }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out ImageFactory factory);
    internal static ImageSource Icon(string path,int size=48,uint flags=4) {
        IntPtr bmp=IntPtr.Zero;
        ImageFactory f=null;
        try {
            Guid id=typeof(ImageFactory).GUID;
            SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out f);
            f.GetImage(new System.Drawing.Size(size,size),flags,out bmp);
            using(var b=System.Drawing.Image.FromHbitmap(bmp)){
                var bytes=new byte[b.Width*b.Height*4];
                var header=new int[12];
                header[0]=40;header[1]=b.Width;header[2]=-b.Height;header[3]=0x200001;
                var dc=GetDC(IntPtr.Zero);
                try {if(GetDIBits(dc,bmp,0,(uint)b.Height,bytes,header,0)==0)return null;}
                finally{ReleaseDC(IntPtr.Zero,dc);}
                // Some shell icons have straight alpha. Treating them as premultiplied
                // clips translucent pixels when the dock saves the image as PNG.
                var format=PixelFormats.Pbgra32;
                if(flags==4)for(int i=0;i<bytes.Length;i+=4){
                    byte alpha=bytes[i+3];
                    if(bytes[i]>alpha || bytes[i+1]>alpha || bytes[i+2]>alpha){
                        format=PixelFormats.Bgra32;
                        break;
                    }
                }
                var src=BitmapSource.Create(b.Width,b.Height,96,96,format,null,bytes,b.Width*4);
                src.Freeze(); return src;
            }
        } catch { return null; }
        finally { if(bmp!=IntPtr.Zero) DeleteObject(bmp); if(f!=null) Marshal.ReleaseComObject(f); }
    }
    internal static ImageSource WindowIcon(IntPtr h) {
        IntPtr icon;
        SendMessageTimeout(h,127,new IntPtr(1),IntPtr.Zero,2,40,out icon);
        if(icon==IntPtr.Zero) icon=GetClassLongPtr(h,-14);
        if(icon==IntPtr.Zero) return null;
        try{return Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
        catch{return null;}
    }
    internal static IntPtr Tray { get{return FindWindow("Shell_TrayWnd",null);} }
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorData {public int Size;public Bounds Screen,Work;public uint Flags;}
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData info);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int length);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,ref Bounds rect,uint flags);
    static bool Primary(out MonitorData info){
        info=new MonitorData{Size=Marshal.SizeOf(typeof(MonitorData))};
        return GetMonitorInfo(MonitorFromWindow(IntPtr.Zero,1),ref info);
    }
    internal static bool CoversDock(IntPtr window,int own){
        if(window==IntPtr.Zero || !IsWindowVisible(window) || IsIconic(window))return false;
        int pid,cloaked;
        GetWindowThreadProcessId(window,out pid);
        if(pid==own || (DwmGetWindowAttribute(window,14,out cloaked,4)==0 && cloaked!=0))return false;
        var cls=new StringBuilder(128);
        GetClassName(window,cls,cls.Capacity);
        switch(cls.ToString()){
            case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return false;
        }
        if(IsZoomed(window) && MonitorFromWindow(window,0)==MonitorFromWindow(IntPtr.Zero,1))return true;
        MonitorData monitor;Bounds r;
        if(!Primary(out monitor) || !GetWindowRect(window,out r))return false;
        var m=monitor.Screen;
        return r.Left<=m.Left+2 && r.Top<=m.Top+2 && r.Right>=m.Right-2 && r.Bottom>=m.Bottom-2;
    }

    // Only release the bottom strip belonging to the primary taskbar. Do not
    // persist work area changes or alter the user's taskbar auto-hide setting.
    internal static bool HasTrayStrip(bool released){
        MonitorData m;Bounds bar;
        if(!Primary(out m) || !GetWindowRect(Tray,out bar))return false;
        return bar.Left==m.Screen.Left && bar.Right==m.Screen.Right && bar.Bottom==m.Screen.Bottom &&
            bar.Top<m.Screen.Bottom-2 && bar.Top>m.Screen.Top &&
            m.Work.Bottom==(released?m.Screen.Bottom:bar.Top);
    }
    internal static void SetTrayStrip(bool release){
        MonitorData m;Bounds bar;
        if(!HasTrayStrip(!release) || !Primary(out m) || !GetWindowRect(Tray,out bar))return;
        m.Work.Bottom=release?m.Screen.Bottom:bar.Top;
        // Broadcasting on release prompts Explorer to reclaim the strip.
        // Notify maximized apps directly and broadcast normally on restore.
        if(!SystemParametersInfo(47,0,ref m.Work,release?0u:2u) || !release)return;
        EnumWindows((window,param)=>{
            if(IsWindowVisible(window) && IsZoomed(window) && !IsIconic(window) &&
               MonitorFromWindow(window,0)==MonitorFromWindow(IntPtr.Zero,1))
                PostMessage(window,0x1A,new IntPtr(47),IntPtr.Zero);
            return true;
        },IntPtr.Zero);
    }
    internal static void RestoreTray(bool released){
        UnclipTray();
        if(released)SetTrayStrip(false);
        ShowWindow(Tray,8);
    }
    internal static void Recover(int pid,bool released) {
        try {using(var process=Process.GetProcessById(pid)) process.WaitForExit();}
        catch(ArgumentException){}
        RestoreTray(released);
    }
}
