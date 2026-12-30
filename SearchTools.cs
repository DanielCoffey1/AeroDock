using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class AeroDock {
    sealed partial class Pane {
        // Settings belong to this pane. Each worker receives a snapshot, so
        // changing a filter cannot alter an already-running query.
        bool searchTree;
        int searchKind;
        string searchSuffix;
        Button SearchOptions(){
            Button button=null;
            button=Command("","Search options",()=>ConfigureSearch(button));
            button.Content=Symbol("\uE71C",15);
            button.Padding=new Thickness(8,0,8,0);
            button.ToolTip="Search options   •   All local drives";
            return button;
        }
        static RadioButton SearchChoice(string caption,bool selected){
            return new RadioButton{Content=caption,IsChecked=selected,Foreground=Brushes.White,
                Margin=new Thickness(0,4,22,6),VerticalContentAlignment=VerticalAlignment.Center};
        }
        void ConfigureSearch(Button button){
            var win=new Window{Owner=host,Title="Search options",Width=475,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,SizeToContent=SizeToContent.Height,
                Background=Ink("#192331")};
            var body=new StackPanel{Margin=new Thickness(20)};win.Content=body;
            body.Children.Add(Heading("Search in",15));
            var where=Bar();body.Children.Add(where);
            var index=SearchChoice("All local drives",!searchTree);
            var tree=SearchChoice("This folder and subfolders",searchTree);
            where.Children.Add(index);where.Children.Add(tree);
            body.Children.Add(Heading("Include",15));
            var what=Bar();body.Children.Add(what);
            var all=SearchChoice("Everything",searchKind==0);
            var files=SearchChoice("Files",searchKind==3);
            var folders=SearchChoice("Folders",searchKind==4);
            what.Children.Add(all);what.Children.Add(files);what.Children.Add(folders);
            body.Children.Add(Heading("File extension (optional)",15));
            var suffix=Field("Example: pdf or tar.gz");suffix.Text=searchSuffix??"";
            suffix.Margin=new Thickness(0,6,0,8);body.Children.Add(suffix);
            suffix.IsEnabled=folders.IsChecked!=true;
            folders.Checked+=(s,e)=>suffix.IsEnabled=false;
            folders.Unchecked+=(s,e)=>suffix.IsEnabled=true;
            var help=Label("Use pdf or tar.gz to match files by extension. Type * to list all matches.",13);
            help.TextWrapping=TextWrapping.Wrap;help.Foreground=Ink("#BDD4EB");body.Children.Add(help);
            var actions=Bar();actions.Margin=new Thickness(0,20,0,0);actions.HorizontalAlignment=HorizontalAlignment.Right;
            Add(actions,"Reset","Clear filters",()=>{index.IsChecked=all.IsChecked=true;suffix.Clear();});
            Add(actions,"Cancel","Cancel",()=>win.Close());
            var apply=Command("Apply","Apply search options",()=>{
                string ext=folders.IsChecked==true?"":suffix.Text.Trim();
                if(ext.StartsWith("*."))ext=ext.Substring(1);
                if(ext.Length>0){
                    if(ext.StartsWith("."))ext=ext.Substring(1);
                    if(ext.Length==0 || ext.Contains("..") || ext.StartsWith(".") || ext.EndsWith(".") ||
                       ext.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || ext.Any(Char.IsWhiteSpace)){
                        help.Text="Enter one extension such as pdf, .png or tar.gz.";
                        help.Foreground=Ink("#FFC778");suffix.Focus();return;
                    }
                }
                searchTree=tree.IsChecked==true;
                searchSuffix=ext.Length>0?"."+ext:null;
                searchKind=folders.IsChecked==true?4:files.IsChecked==true || searchSuffix!=null?3:0;
                string scope=(searchTree?"This folder and subfolders":"All local drives")+
                    (searchKind==4?"   •   Folders":searchKind==3?"   •   Files":"")+
                    (searchSuffix??"");
                button.ToolTip="Search options   •   "+scope;
                search.ToolTip=scope+"   •   Ctrl+F";
                var glyph=Symbol("\uE71C",15);
                if(searchTree || searchKind!=0)glyph.Foreground=Ink("#FFCF72");
                button.Content=glyph;
                win.DialogResult=true;
            },true);
            apply.IsDefault=true;actions.Children.Add(apply);body.Children.Add(actions);
            win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
            if(win.ShowDialog()!=true || Current==null)return;
            search.Focus();
            if(!Searching && searchSuffix!=null){search.Text="*";search.SelectAll();}
            else if(Searching)LoadRows(null,true);
        }

        SearchJob SearchPlan(string term,string path,CancellationToken token){
            return new SearchJob(names,term,path,token,searchTree,searchKind,searchSuffix);
        }
        sealed class SearchJob {
            const int TreeLimit=500;
            readonly NameIndex index;
            readonly string term,root,suffix;
            readonly int kind;
            readonly bool tree;
            readonly CancellationToken token;
            int skipped;
            internal SearchJob(NameIndex index,string term,string root,CancellationToken token,bool tree,int kind,string suffix){
                this.index=index;this.root=root;this.tree=tree;this.kind=kind;this.token=token;
                this.term=term=="*"?"":term;this.suffix=suffix;
            }
            internal string Pending{get{return tree?"Searching this folder and subfolders…":"Searching the AeroDock index…";}}
            internal string Summary(int count){
                string total=count==(tree?TreeLimit:60)?(tree?"First 500 matches":"Top 60 matches"):count+(count==1?" match":" matches");
                string filter=suffix!=null?"   •   *"+suffix:kind==4?"   •   Folders":kind==3?"   •   Files":"";
                return total+filter+"   •   "+(tree?"This folder and subfolders   •   F5 to refresh":index.Status)+
                    (skipped>0?"   •   "+skipped+" unavailable":"");
            }
            internal List<Row> Run(){
                token.ThrowIfCancellationRequested();
                if(!tree)return index.Search(term,kind,token,suffix).Select(x=>new Row{
                    Name=x.Name,Full=x.Id,Folder=x.Folder,Location=x.Id.Substring(0,Math.Max(3,x.Id.LastIndexOf('\\')))
                }).ToList();
                if(root.StartsWith(@"\\") || !NameIndex.LocalType(new DriveInfo(Path.GetPathRoot(root)).DriveType))
                    throw new IOException("Folder search is available on local drives only.");
                var start=new DirectoryInfo(root);
                for(var part=start;part!=null;part=part.Parent){
                    token.ThrowIfCancellationRequested();
                    if((part.Attributes&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Open the original folder to search inside a linked location.");
                }
                var result=new List<Row>();
                var words=term.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                var pending=new Stack<DirectoryInfo>();
                pending.Push(start);
                while(pending.Count>0){
                    token.ThrowIfCancellationRequested();
                    DirectoryInfo parent=pending.Pop();
                    try{
                        if((File.GetAttributes(parent.FullName)&FileAttributes.ReparsePoint)!=0)continue;
                        foreach(var entry in parent.EnumerateFileSystemInfos()){
                            token.ThrowIfCancellationRequested();
                            var attr=entry.Attributes;
                            if((attr&(FileAttributes.System|FileAttributes.ReparsePoint))!=0)continue;
                            bool folder=(attr&FileAttributes.Directory)!=0;
                            if(folder)pending.Push((DirectoryInfo)entry);
                            if(folder?kind==3:kind==4)continue;
                            string name=entry.Name;
                            if(suffix!=null && (folder || !name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)))continue;
                            bool ok=true;
                            foreach(string word in words)if(name.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0){ok=false;break;}
                            if(!ok)continue;
                            result.Add(new Row{Name=name,Full=entry.FullName,Folder=folder,Location=parent.FullName});
                            if(result.Count==TreeLimit)return result;
                        }
                    }catch(UnauthorizedAccessException){skipped++;}
                    catch(IOException){skipped++;}
                    catch(System.Security.SecurityException){skipped++;}
                }
                return result;
            }
        }
    }
}
