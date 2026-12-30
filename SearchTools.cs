using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class AeroDock {
    sealed partial class Pane {
        // Settings belong to this pane. Each worker receives a snapshot, so
        // changing a filter cannot alter an already-running query.
        bool searchTree,searchContents;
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
            var contents=new CheckBox{Content="Search document contents instead of names",
                IsChecked=searchContents,Foreground=Brushes.White,Margin=new Thickness(0,0,0,5)};
            body.Children.Add(contents);
            var tip=Label("All drives uses Windows Search. Folder mode reads local text, DOCX, XLSX and PPTX files within scan limits.",12);
            tip.Foreground=Ink("#BDD4EB");tip.TextWrapping=TextWrapping.Wrap;
            tip.Margin=new Thickness(0,0,0,12);body.Children.Add(tip);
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
            Action toggle=()=>{
                bool active=contents.IsChecked==true;
                if(active)files.IsChecked=true;
                all.IsEnabled=folders.IsEnabled=!active;
            };
            contents.Click+=(s,e)=>toggle();toggle();
            var help=Label("Use pdf or tar.gz to match files by extension. Type * to list all matches.",13);
            help.TextWrapping=TextWrapping.Wrap;help.Foreground=Ink("#BDD4EB");body.Children.Add(help);
            var actions=Bar();actions.Margin=new Thickness(0,20,0,0);actions.HorizontalAlignment=HorizontalAlignment.Right;
            Add(actions,"Reset","Clear filters",()=>{contents.IsChecked=false;toggle();index.IsChecked=all.IsChecked=true;suffix.Clear();});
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
                searchContents=contents.IsChecked==true;
                searchSuffix=ext.Length>0?"."+ext:null;
                searchKind=folders.IsChecked==true?4:files.IsChecked==true || searchSuffix!=null?3:0;
                string scope=(searchTree?"This folder and subfolders":"All local drives")+
                    (searchContents?"   •   Contents":"")+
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
            if(searchContents && search.Text.Trim()=="*")search.Clear();
            else if(!Searching && !searchContents && searchSuffix!=null){search.Text="*";search.SelectAll();}
            else if(Searching)LoadRows(null,true);
        }

        SearchJob SearchPlan(string term,string path,CancellationToken token){
            return new SearchJob(names,term,path,token,searchTree,searchKind,searchSuffix,searchContents);
        }
        sealed class SearchJob {
            const int TreeLimit=500;
            readonly NameIndex index;
            readonly string term,root,suffix;
            readonly int kind;
            readonly bool tree,contents;
            readonly CancellationToken token;
            int skipped;
            internal SearchJob(NameIndex index,string term,string root,CancellationToken token,bool tree,int kind,string suffix,bool contents=false){
                this.contents=contents;
                this.index=index;this.root=root;this.tree=tree;this.kind=kind;this.token=token;
                this.term=term=="*"?"":term;this.suffix=suffix;
            }
            internal string Pending{get{return contents?(tree?"Reading local documents…":"Searching indexed document text…"):
                tree?"Searching this folder and subfolders…":"Searching the AeroDock index…";}}
            internal string Summary(int count){
                if(contents)return ContentSummary(count);
                string total=count==(tree?TreeLimit:60)?(tree?"First 500 matches":"Top 60 matches"):count+(count==1?" match":" matches");
                string filter=suffix!=null?"   •   *"+suffix:kind==4?"   •   Folders":kind==3?"   •   Files":"";
                return total+filter+"   •   "+(tree?"This folder and subfolders   •   F5 to refresh":index.Status)+
                    (skipped>0?"   •   "+skipped+" unavailable":"");
            }
            const int MiB=1024*1024, MaxDocuments=512, MaxMatches=100;
            const FileAttributes Unavailable=FileAttributes.ReparsePoint|FileAttributes.Offline|
                (FileAttributes)0x40000|(FileAttributes)0x400000;
            static readonly HashSet<string> TextTypes=new HashSet<string>(
                ".txt .md .log .csv .tsv .ini .json .yaml .yml .toml .xml .html .htm .css .sql .cs .py .js .ts .cpp .h .java .ps1 .cmd .bat .rs .config .rtf".Split(' '),
                StringComparer.OrdinalIgnoreCase);
            static readonly SemaphoreSlim contentWorkers=new SemaphoreSlim(2);
            int checkedFiles,visited;
            long remaining=64*MiB;
            bool limited;
            string notice;
            string ContentSummary(int count){
                if(notice!=null)return notice;
                return count+(count==1?" content match":" content matches")+
                    (limited?"   •   Limit reached":"")+
                    (tree?"   •   "+checkedFiles+" documents checked":"   •   Windows Search index")+
                    (skipped>0?"   •   "+skipped+" skipped":"")+"   •   F5 to refresh";
            }
            List<Row> ContentSearch(){
                if(term.Length<2 || term.Length>200){
                    notice="Enter 2–200 characters to search document text.";return new List<Row>();
                }
                // Wait for a pause in typing. Holding an index lock or firing an
                // uncancellable Windows Search request per keystroke stalls the UI.
                if(token.WaitHandle.WaitOne(220))token.ThrowIfCancellationRequested();
                contentWorkers.Wait(token);
                try{
                    var words=term.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if(words.Length==0 || words.Length>12){
                        notice="Use up to 12 words to search document text.";return new List<Row>();
                    }
                    return tree?ScanDocuments(words):IndexedDocuments(words);
                }finally{contentWorkers.Release();}
            }
            bool SafeFolder(string path){
                if(path.Length<3 || path[1]!=':' || path[2]!='\\' ||
                    !NameIndex.LocalType(new DriveInfo(path.Substring(0,3)).DriveType))return false;
                // Check ancestors from the root before touching a child. A local
                // drive letter can contain a junction leading to another volume.
                var parents=new Stack<DirectoryInfo>();
                for(var part=new DirectoryInfo(path);part!=null;part=part.Parent)parents.Push(part);
                foreach(var part in parents){
                    token.ThrowIfCancellationRequested();
                    if((File.GetAttributes(part.FullName)&Unavailable)!=0)return false;
                }
                return true;
            }
            List<Row> IndexedDocuments(string[] words){
                var hits=new List<Row>();
                var roots=DriveInfo.GetDrives().Where(d=>NameIndex.LocalType(d.DriveType) && d.IsReady)
                    .Select(d=>d.Name).ToArray();
                if(roots.Length==0)return hits;
                try{
                    using(var db=new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")){
                        db.Open();
                        token.ThrowIfCancellationRequested();
                        string sql="SELECT TOP 500 System.ItemPathDisplay FROM SYSTEMINDEX WHERE ("+
                            String.Join(" OR ",roots.Select(r=>"SCOPE='file:"+r.Substring(0,2)+"/'"))+
                            ") AND "+String.Join(" AND ",words.Select(w=>"CONTAINS(System.Search.Contents, '\""+
                                w.Replace("'","''").Replace("\""," ").Replace("*"," ")+"\"')"))+
                            " ORDER BY System.DateModified DESC";
                        using(var cmd=new OleDbCommand(sql,db)){
                            cmd.CommandTimeout=4;
                            using(var reader=cmd.ExecuteReader()){
                                while(reader.Read()){
                                    token.ThrowIfCancellationRequested();
                                    checkedFiles++;
                                    var full=reader[0] as string;
                                    if(full==null || full.Length<4 || !roots.Contains(full.Substring(0,3),StringComparer.OrdinalIgnoreCase))continue;
                                    if(suffix!=null && !full.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))continue;
                                    try{
                                        string parent=Path.GetDirectoryName(full);
                                        if(!SafeFolder(parent) || (File.GetAttributes(full)&(Unavailable|FileAttributes.Directory|FileAttributes.System))!=0)continue;
                                        hits.Add(new Row{Full=full,Name=Path.GetFileName(full),Location=parent});
                                        if(hits.Count>=MaxMatches){limited=true;break;}
                                    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                                }
                            }
                        }
                    }
                    if(checkedFiles>=500)limited=true;
                }catch(OperationCanceledException){throw;}
                catch(Exception){notice="Windows Search unavailable or query unsupported. Choose This folder and subfolders.";hits.Clear();}
                return hits;
            }
            List<Row> ScanDocuments(string[] words){
                if(!SafeFolder(root))throw new IOException("Select a local folder without linked or offline parents.");
                var hits=new List<Row>();
                var dirs=new Stack<DirectoryInfo>();dirs.Push(new DirectoryInfo(root));
                while(dirs.Count>0){
                    token.ThrowIfCancellationRequested();
                    var dir=dirs.Pop();
                    try{
                        if((File.GetAttributes(dir.FullName)&Unavailable)!=0)continue;
                        foreach(var entry in dir.EnumerateFileSystemInfos()){
                            token.ThrowIfCancellationRequested();
                            if(++visited>30000 || checkedFiles>=MaxDocuments || remaining<=0){limited=true;return hits;}
                            if((entry.Attributes&(Unavailable|FileAttributes.System))!=0)continue;
                            var child=entry as DirectoryInfo;
                            if(child!=null){dirs.Push(child);continue;}
                            if(suffix!=null && !entry.Name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))continue;
                            string ext=entry.Extension.ToLowerInvariant();
                            bool office=ext==".docx" || ext==".pptx" || ext==".xlsx";
                            if(!office && !TextTypes.Contains(ext))continue;
                            checkedFiles++;
                            try{
                                if(!ContainsWords(entry.FullName,words,office,ext))continue;
                                hits.Add(new Row{Full=entry.FullName,Name=entry.Name,Location=dir.FullName});
                                if(hits.Count>=MaxMatches){limited=true;return hits;}
                            }catch(InvalidDataException){skipped++;}
                            catch(IOException){skipped++;}
                            catch(UnauthorizedAccessException){skipped++;}
                            catch(XmlException){skipped++;}
                            catch(NotSupportedException){skipped++;}
                            catch(ArgumentException){skipped++;}
                        }
                    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
                }
                return hits;
            }
            bool ContainsWords(string path,string[] words,bool office,string ext){
                if((File.GetAttributes(path)&Unavailable)!=0)return false;
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                    if(input.Length>remaining || input.Length>(office?8:2)*MiB){skipped++;return false;}
                    remaining-=input.Length;
                    string text;
                    if(office)text=OfficeText(input,ext);
                    else{
                        var content=new StringBuilder();
                        using(var reader=new StreamReader(input,true)){
                            var chars=new char[8192];
                            int count;
                            while((count=reader.Read(chars,0,chars.Length))>0){
                                token.ThrowIfCancellationRequested();content.Append(chars,0,count);
                            }
                        }
                        text=content.ToString();
                    }
                    foreach(string word in words){
                        token.ThrowIfCancellationRequested();
                        if(text.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return false;
                    }
                    return true;
                }
            }
            static bool OfficePart(string ext,string part){
                if(!part.EndsWith(".xml",StringComparison.Ordinal))return false;
                if(ext==".docx")return part=="word/document.xml" || part.StartsWith("word/header") || part.StartsWith("word/footer");
                if(ext==".pptx")return part.StartsWith("ppt/slides/slide");
                return part=="xl/sharedStrings.xml" || part.StartsWith("xl/worksheets/sheet");
            }
            string OfficeText(Stream input,string ext){
                var text=new StringBuilder();
                using(var doc=new ZipArchive(input,ZipArchiveMode.Read)){
                    if(doc.Entries.Count>2048)throw new InvalidDataException();
                    long budget=4*MiB;
                    foreach(var entry in doc.Entries){
                        token.ThrowIfCancellationRequested();
                        if(!OfficePart(ext,entry.FullName))continue;
                        if(entry.Length>budget || entry.Length>remaining)throw new InvalidDataException();
                        budget-=entry.Length;remaining-=entry.Length;
                        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,
                            MaxCharactersInDocument=Math.Max(1,entry.Length),IgnoreComments=true};
                        using(var stream=entry.Open())
                        using(var xml=XmlReader.Create(stream,settings)){
                            while(xml.Read()){
                                token.ThrowIfCancellationRequested();
                                if(xml.NodeType==XmlNodeType.Text || xml.NodeType==XmlNodeType.CDATA)text.Append(xml.Value);
                                if(xml.NodeType==XmlNodeType.EndElement && (xml.LocalName=="p" || xml.LocalName=="c" ||
                                    xml.LocalName=="si" || xml.LocalName=="v"))text.Append(' ');
                            }
                        }
                        text.Append(' ');
                    }
                }
                return text.ToString();
            }
            internal List<Row> Run(){
                token.ThrowIfCancellationRequested();
                if(contents)return ContentSearch();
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
