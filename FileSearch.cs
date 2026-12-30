using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

partial class AeroDock {
    static readonly HashSet<string> documents=new HashSet<string>(
        ".txt .pdf .doc .docx .xlsx .xls .ppt .pptx .odt .ods .odp .rtf .csv .md .png .jpg .jpeg .gif .bmp .webp .tif .tiff .heic .mp3 .wav .flac .m4a .mp4 .mkv .mov .webm .avi .zip".Split(' '),
        StringComparer.OrdinalIgnoreCase);
    static bool Direct(Item file){
        return file.Folder || documents.Contains(Path.GetExtension(file.Id));
    }
    static void Reveal(string path){
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
            "/select,\""+path+"\""){UseShellExecute=false});
    }
    void Open(Item item,bool reveal=false){
        try{
            if(item.Local){
                if(!File.Exists(item.Id) && !Directory.Exists(item.Id) && item.Id.Length<260)throw new IOException("This item has moved or is no longer available.");
                if(reveal || !Direct(item))Reveal(item.Id);
                else Process.Start(new ProcessStartInfo(item.Id){UseShellExecute=true});
            }else if(item.Keywords!=null)Process.Start(new ProcessStartInfo(item.Id){UseShellExecute=true});
            else item.ShellItem.InvokeVerb();
            menu.Hide();
        }catch(Exception ex){MessageBox.Show(ex.Message,"AeroDock Search");}
    }
    readonly string[] filters={"All","Apps","Settings","Files","Folders"};
    readonly List<Button> tabs=new List<Button>();
    readonly TextBlock note=Label("",12);
    int scope;
    CancellationTokenSource running;
    void Choose(int value){
        scope=value;
        for(int i=0;i<tabs.Count;i++){
            tabs[i].Background=i==scope?Ink("#8BDCFF"):Shade(16);
            tabs[i].Foreground=i==scope?Ink("#112636"):Brushes.White;
        }
        query.Focus();Filter();
    }
    async void Filter(){
        if(running!=null)running.Cancel();
        if(!menu.IsVisible)return;
        var source=running=new CancellationTokenSource();
        var token=source.Token;
        try{
            string q=query.Text.Trim();
            var builtins=scope>=3?new List<Item>():q.Length==0 && scope==2?pages.OrderBy(x=>x.Name).ToList():
                Lookup(q).Where(x=>scope==0 || (scope==1)==(x.Keywords==null)).ToList();
            bool search=scope!=1 && scope!=2 && q.Length>=(scope==0?2:1);
            note.Text=search?"Searching this PC…":scope>=3?"Type a name to search this PC":"↑ ↓  Select     Enter  Open     Esc  Close";
            Render(builtins,null,search);
            if(!search)return;
            await Task.Delay(180,token);
            int filter=scope;
            var roots=await Task.Run(()=>DriveQuery.LocalRoots(),token);
            token.ThrowIfCancellationRequested();
            if(roots.Length==0){note.Text="No ready local drives";Render(builtins,null,false);return;}
            var scan=new DriveQuery(q,filter,roots,token);
            var task=scan.Run();
            int version=0;
            var files=new List<Item>();
            bool done;
            do{
                await Task.WhenAny(task,Task.Delay(300,token));
                if(token.IsCancellationRequested || !menu.IsVisible)return;
                done=task.IsCompleted;
                if(done)await task;
                string progress;
                var update=scan.Snapshot(ref version,out progress);
                if(update!=null && !files.SequenceEqual(update)){
                    var selected=matches.Count>index?matches[index]:null;
                    files=update;
                    var list=builtins.Take(3).Concat(files.Take(6)).Concat(builtins.Skip(3)).Concat(files.Skip(6)).ToList();
                    double scrollPosition=scroll.VerticalOffset;
                    Render(list,selected,false);
                    if(scrollPosition>0)scroll.ScrollToVerticalOffset(scrollPosition);
                }else if(done && files.Count==0 && builtins.Count==0)Render(builtins,null,false);
                string summary=scan.Truncated?"Top 60 matches":files.Count==0?"No local matches":files.Count+" local match"+(files.Count==1?"":"es");
                if(!done){
                    note.Text=(progress.Length==0?"Finishing search":"Searching "+progress)+"   ·   "+
                        Interlocked.Read(ref scan.Checked).ToString("N0")+" items checked"+(files.Count>0?"   ·   "+summary:"");
                }else{
                    note.Text=summary+"   ·   "+(scan.Unavailable>0?"Some drives unavailable":String.Join(", ",roots.Select(x=>x.TrimEnd('\\')))+" searched")+
                        (files.Count>0?"   ·   Ctrl+Enter  Show in Explorer":"");
                }
            }while(!done);
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!token.IsCancellationRequested)note.Text="File search unavailable. "+ex.Message;}
        finally{if(running==source)running=null;source.Dispose();}
    }
    static FrameworkElement FileGlyph(bool folder){
        var path=new System.Windows.Shapes.Path{Width=21,Height=20,Stretch=Stretch.Uniform,
            Fill=folder?Ink("#FFD078"):Ink("#A6DAFF")};
        path.Data=Geometry.Parse(folder?
            "M1,5 Q1,3 3,3 L9,3 12,6 21,6 Q23,6 23,8 L23,9 1,9 Z M1,10 L23,10 23,19 Q23,21 21,21 L3,21 Q1,21 1,19 Z":
            "M4,1 H14 L20,7 V23 H4 Z M13,3 V8 H18 Z M7,12 H17 V13.5 H7 Z M7,16 H15 V17.5 H7 Z");
        return path;
    }
    void Render(List<Item> list,Item prior,bool pending){
        matches=list;
        rows.Children.Clear();choices.Clear();
        index=prior==null?0:Math.Max(0,list.IndexOf(prior));
        string section="";
        foreach(var item in list){
            if(query.Text.Trim().Length==0 && item.Name.Length>0){
                string first=item.Name.Substring(0,1).ToUpper();
                if(first!=section){
                    section=first;
                    var header=Label(first,12);header.Margin=new Thickness(13,10,0,5);
                    header.Opacity=.78;rows.Children.Add(header);
                }
            }
            var line=new DockPanel();
            var icon=new ContentControl{Width=26,Height=26,VerticalContentAlignment=VerticalAlignment.Center,
                HorizontalContentAlignment=HorizontalAlignment.Center,Margin=new Thickness(12,0,12,0)};
            if(item.Local){
                icon.Content=FileGlyph(item.Folder);
                var reveal=Command("","Show in File Explorer",()=>Open(item,true));reveal.Content=Symbol("\uE8A7",15);
                reveal.Width=36;reveal.Margin=new Thickness(6,0,8,0);
                Place(line,reveal,Dock.Right);
            }else if(item.Keywords!=null)icon.Content=Symbol("\uE713",17);
            var kind=Label(item.Local?(item.Folder?"Folder":Direct(item)?"File":"Show in Explorer"):item.Keywords!=null?"Settings":"App",12);
            kind.Opacity=.7;kind.Margin=new Thickness(6,0,10,0);Place(line,kind,Dock.Right);
            line.Children.Add(icon);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            text.Children.Add(Label(item.Name));
            if(item.Local){
                var parent=Label(item.Id.Substring(0,Math.Max(3,item.Id.LastIndexOf('\\'))),12);
                parent.Foreground=Ink("#AABAC9");parent.Margin=new Thickness(0,2,0,0);text.Children.Add(parent);
            }
            line.Children.Add(text);
            var row=ActionBox(line,()=>Open(item,Keyboard.Modifiers==ModifierKeys.Control),item.Local?item.Id:item.Name);
            row.Height=item.Local?55:43;
            row.MouseLeave+=(s,e)=>{if(choices.Count>index && choices[index]==row)row.Background=Shade(30);};
            if(!item.Local && item.Keywords==null)row.IsVisibleChanged+=(s,e)=>{if(row.IsVisible && icon.Content==null)icon.Content=Picture(item,24);};
            choices.Add(row);rows.Children.Add(row);
        }
        if(matches.Count==0){
            var empty=Label(pending?"Searching…":query.Text.Trim().Length==0?"Search for a "+(scope==4?"folder":"file")+" by name":"No results. Try a shorter name.");
            empty.Margin=new Thickness(12,20,12,0);empty.Opacity=.75;rows.Children.Add(empty);
        }
        if(index==0)scroll.ScrollToTop();
        if(choices.Count>0){choices[index].Background=Shade(30);if(index>0)choices[index].BringIntoView();}
    }
    readonly DockPanel searchBody=new DockPanel();
    void SetupSearch(){
        var chips=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(20,0,20,5)};
        for(int i=0;i<filters.Length;i++){
            int tab=i;
            var b=Command(filters[i],filters[i],()=>Choose(tab));
            b.MouseLeave+=(s,e)=>b.Background=scope==tab?Ink("#8BDCFF"):Shade(16);
            b.MouseEnter+=(s,e)=>b.Background=scope==tab?Ink("#8BDCFF"):Shade(40);
            tabs.Add(b);chips.Children.Add(b);
        }
        Place(searchBody,chips,Dock.Top);
        note.Margin=new Thickness(28,6,20,8);note.Foreground=Ink("#BDD0DD");Place(searchBody,note,Dock.Bottom);
        scroll.Content=rows;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
        scroll.Margin=new Thickness(22,0,22,0);searchBody.Children.Add(scroll);

        center.Content=searchBody;
    }
}
