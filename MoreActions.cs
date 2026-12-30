using System;
using System.IO;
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
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#192331")};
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
                    dialog.Close();LoadRows(file);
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
        async void SendAcross(bool move){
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
            busy=other.busy=true;
            try{
                bool done=await Transfer(new WindowInteropHelper(host).Handle,move?1u:2u,files,target);
                if(!closed && !done)status.Text="Transfer canceled.";
            }catch(Exception ex){if(!closed)MessageBox.Show(host,ex.Message,"AeroFiles");}
            finally{
                busy=other.busy=false;
                if(!other.closed && !other.Searching && other.Current.Path==target)other.LoadRows();
                if(move && !closed)LoadRows();
            }
        }

        void AddMoreActions(ContextMenu menu){
            menu.Items.Add(new Separator());
            Func<string,Action,MenuItem> entry=(title,run)=>{
                var item=new MenuItem{Header=title};
                item.Click+=(s,e)=>run();menu.Items.Add(item);return item;
            };
            var create=entry("New text document…",NewTextDocument);
            var chooser=entry("Open with…",()=>ShellDetails(true));
            var copy=entry("Copy full path",CopyFullPaths);
            copy.InputGestureText="Ctrl+Shift+C";
            var across=entry("Copy to other pane…",()=>SendAcross(false));
            var move=entry("Move to other pane…",()=>SendAcross(true));
            var properties=entry("Properties",()=>ShellDetails(false));
            properties.InputGestureText="Alt+Enter";
            menu.Opened+=(s,e)=>{
                bool single=Selection.Count==1 && One!=null;
                create.IsEnabled=!busy && Current!=null && !Searching;
                chooser.Visibility=single && !One.Folder?Visibility.Visible:Visibility.Collapsed;
                chooser.IsEnabled=!busy;
                copy.IsEnabled=Selection.Count>0;
                copy.Header=Selection.Count>1?"Copy full paths":"Copy full path";
                var other=OtherPane;
                across.Visibility=move.Visibility=other==null?Visibility.Collapsed:Visibility.Visible;
                across.IsEnabled=move.IsEnabled=Selection.Count>0 && !busy && other!=null &&
                    other.Current!=null && !other.Searching && !other.busy;
                properties.IsEnabled=single && !busy;
            };
            PreviewKeyDown+=(s,e)=>{
                if(e.Handled || !Listing.IsKeyboardFocusWithin)return;
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers==ModifierKeys.Alt && key==Key.Enter){e.Handled=true;ShellDetails(false);}
                else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.C){e.Handled=true;CopyFullPaths();}
            };
        }
    }
}
