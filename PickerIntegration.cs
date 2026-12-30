using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

partial class AeroDock {
    readonly string dialogsOption=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dialogs.enabled");
    bool dialogHotkey;
    Window picker;
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out DialogBounds bounds);
    [StructLayout(LayoutKind.Sequential)] struct DialogBounds {internal int left,top,right,bottom;}

    static void CenterPicker(Window window,IntPtr target){
        var handle=new WindowInteropHelper(window).Handle;
        var area=System.Windows.Forms.Screen.FromHandle(target).WorkingArea;
        DialogBounds b;
        if(!GetWindowRect(handle,out b))return;
        int width=Math.Min(b.right-b.left,area.Width),height=Math.Min(b.bottom-b.top,area.Height);
        SetWindowPos(handle,IntPtr.Zero,area.Left+(area.Width-width)/2,area.Top+(area.Height-height)/2,width,height,0x14);
    }
    void ManualPick(){
        if(picker!=null){picker.Activate();return;}
        PickDialog();
    }
    void ShowDialogPicker(DialogRequest request){
        if(picker!=null || !request.IsOpen || Native.GetForegroundWindow()!=request.Handle){request.Cancel();return;}
        bool sent=false;
        var watch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        Window window=null;
        try{
            string action=request.FoldersOnly?"Select folder":request.Save?"Save as":"Open";
            window=CreateFilePicker(action+" · "+request.AppName,request.Folder,request.FileName,request.TypeHint,
                request.Save,request.Multiple,request.FoldersOnly,async paths=>{
                    watch.Stop();
                    sent=await request.ApplyAsync(paths);
                    if(!sent && window.IsVisible){
                        if(!request.IsOpen){window.Close();return false;}
                        if(MessageBox.Show(window,"The app could not accept this selection. Copy the path to paste into its dialog?",
                            "AeroFiles",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)==MessageBoxResult.Yes
                            && CopyForPicker(window,paths))return true;
                        watch.Start();
                    }
                    return sent;
                });
            picker=window;
            watch.Tick+=(s,e)=>{
                if(!request.IsOpen){watch.Stop();if(window.IsVisible)window.Close();}
            };
            window.Closing+=(s,e)=>{if(!sent)request.Cancel();};
            window.Closed+=(s,e)=>{watch.Stop();picker=null;};
            window.SourceInitialized+=(s,e)=>CenterPicker(window,request.Handle);
            if(Native.GetForegroundWindow()!=request.Handle || !request.IsOpen){window.Close();return;}
            window.Show();window.Activate();
            if(window.IsVisible)watch.Start();
        }catch(Exception){
            watch.Stop();picker=null;
            if(window!=null && window.IsVisible)window.Close();
            request.Cancel();
        }
    }
    static bool CopyForPicker(Window owner,string[] paths){
        try{
            Clipboard.SetText(paths.Length==1?paths[0]:String.Join(" ",paths.Select(path=>"\""+path+"\"")));
            return true;
        }catch(Exception ex){MessageBox.Show(owner,ex.Message,"Copy path");return false;}
    }
    // Custom pickers have no standard file name field. Copy only on an explicit button click.
    void DialogUnavailable(string reason){
        if(picker!=null){picker.Activate();return;}
        try{
            var target=Native.GetForegroundWindow();
            Window window=null;
            window=CreateFilePicker("Copy a path",null,"","",
                true,false,false,paths=>Task.FromResult(CopyForPicker(window,paths)),"Copy path");
            picker=window;
            window.Closed+=(s,e)=>{picker=null;};
            window.SourceInitialized+=(s,e)=>CenterPicker(window,target);
            window.Show();window.Activate();
        }catch(Exception){picker=null;MessageBox.Show(reason,"AeroFiles");}
    }
    string ChooseFolder(Window owner,string title,string path){
        string selected=null;
        var window=CreateFilePicker(title,path,"","",false,false,true,paths=>{
            selected=paths[0];
            return Task.FromResult(true);
        },"Select folder");
        window.Owner=owner;
        window.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        window.ShowDialog();
        return selected;
    }
}
