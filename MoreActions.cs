using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

partial class AeroDock {
    sealed partial class Pane {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct OpenWithInfo {
            public string FileName,ClassName;
            public uint Flags;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHOpenWithDialog(IntPtr owner,ref OpenWithInfo info);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern bool SHObjectProperties(IntPtr owner,uint type,string path,string page);

        void ShellDetails(bool chooser){
            if(busy || Selection.Count!=1 || One==null || (chooser && One.Folder))return;
            string path=One.Full;
            try{
                var handle=new WindowInteropHelper(host).Handle;
                if(chooser){
                    // OAIF_EXEC opens the chosen file without forcing a new default app.
                    var info=new OpenWithInfo{FileName=path,Flags=4};
                    int hr=SHOpenWithDialog(handle,ref info);
                    if(hr!=unchecked((int)0x800704C7))Marshal.ThrowExceptionForHR(hr);
                }else if(!SHObjectProperties(handle,2,path,null)){
                    status.Text="Windows could not display properties for this item.";
                }
            }catch(Exception ex){status.Text=ex.Message;}
        }
        const string BackgroundAction="Set as desktop background";
        [ComImport,Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
        class DesktopWallpaper {}
        [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDesktopWallpaper {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,
                              [MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        static bool settingBackground;
        static bool IsPicture(Row row){
            return row!=null && !row.Folder && pictureExtensions.Contains(Path.GetExtension(row.Name));
        }
        static void ApplyBackground(string path){
            // Ask the installed Windows codecs to recognize the file before changing the desktop.
            using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                if(decoder.Frames.Count==0 || decoder.Frames[0].PixelWidth<1 || decoder.Frames[0].PixelHeight<1)
                    throw new InvalidDataException("The picture has no readable image.");
            }
            var desktop=(IDesktopWallpaper)new DesktopWallpaper();
            try{
                // A null monitor sets the picture on all displays. Leave the user's fit setting alone.
                desktop.SetWallpaper(null,path);
            }finally{Marshal.ReleaseComObject(desktop);}
        }
        async void SetBackground(Row image,TextBlock feedback=null){
            if(!IsPicture(image) || settingBackground)return;
            settingBackground=true;
            string path=image.Full;
            var target=feedback??status;
            target.ToolTip=null;
            target.Text="Setting desktop background…";
            try{
                await Task.Run(()=>ApplyBackground(path));
                target.Text="Desktop background set to "+image.Name;
            }catch(Exception ex){
                target.Text=ex is FileNotFoundException || ex is DirectoryNotFoundException?
                    "This picture is no longer available.":ex is UnauthorizedAccessException?
                    "Access denied. Choose a picture you can open.":
                    "Could not set this background. Try a local JPEG or PNG.";
                target.ToolTip=ex.Message;
            }finally{settingBackground=false;}
        }

        void CopyFullPaths(){
            var paths=Selected();
            if(paths.Length==0)return;
            try{
                Clipboard.SetText(String.Join(Environment.NewLine,paths));
                status.Text=paths.Length==1?"Copied full path":paths.Length+" paths copied";
            }catch(Exception ex){status.Text=ex.Message;}
        }

        static string CreateTextDocument(string parent,string name){
            if(String.IsNullOrWhiteSpace(name))throw new IOException("Enter a document name.");
            if(!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))name+=".txt";
            string dest=ChildName(parent,name);
            using(new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
            return dest;
        }
        void NewTextDocument(){
            if(Current==null || Searching || busy)return;
            string parent=Current.Path;
            var dialog=new Window{Title="New text document",Owner=host,Width=440,SizeToContent=SizeToContent.Height,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#1E202C")};
            var body=new StackPanel{Margin=new Thickness(18)};dialog.Content=body;
            var input=Field("Document name");input.Text="New text document.txt";
            body.Children.Add(input);
            var note=Label(parent,12);note.Margin=new Thickness(0,8,0,14);note.ToolTip=parent;
            body.Children.Add(note);
            var actions=Bar();actions.HorizontalAlignment=HorizontalAlignment.Right;body.Children.Add(actions);
            Add(actions,"Cancel","Cancel",()=>dialog.Close());
            var save=Command("Create","Create text document",()=>{
                try{
                    var file=CreateTextDocument(parent,input.Text.Trim());
                    TransferQueue.RecordNew(file,false);dialog.Close();LoadRows(file);
                }catch(Exception ex){note.Text=ex.Message;note.ToolTip=ex.Message;}
            },true);
            save.IsDefault=true;actions.Children.Add(save);
            dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)dialog.Close();};
            dialog.Loaded+=(s,e)=>{input.Focus();input.Select(0,input.Text.Length-4);};
            dialog.ShowDialog();
        }

        Pane OtherPane{get{return host.LeftPane==this?host.RightPane:host.LeftPane;}}
        static bool WithinSelection(string destination,string[] paths){
            string target=destination.TrimEnd('\\')+"\\";
            return paths.Any(path=>target.StartsWith(path.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
        }
        void SendAcross(bool move){
            var other=OtherPane;
            if(other==null || other.Current==null || other.Searching || other.busy || busy)return;
            var files=Selected();
            if(files.Length==0)return;
            string target=other.Current.Path;
            string verb=move?"Move":"Copy";
            if(WithinSelection(target,files)){
                MessageBox.Show(host,"Choose a destination outside the selected folders.","AeroFiles");
                return;
            }
            string what=files.Length==1?files[0]:files.Length+" selected items";
            if(MessageBox.Show(host,verb+" "+what+" to the other pane?\n\n"+target,"AeroFiles",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            TransferQueue.Enqueue(move?1u:2u,files,target,false);
        }

    }
}
