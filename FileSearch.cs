using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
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
        allowExplorerUntil=Stopwatch.GetTimestamp()+3*Stopwatch.Frequency;
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
            "/select,\""+path+"\""){UseShellExecute=false});
    }
    void Open(Item item,bool reveal=false){
        try{
            if(reveal && LocationOf(item)!=null){RevealItems(new[]{LocationOf(item)});return;}
            if(item.PathShortcut){menu.Hide();OpenPin(item);return;}
            if(item==computerLink || item==recycleLink){ShowFiles(item.Name);return;}
            if(item==filesApp){ShowFiles();return;}
            if(item.Local){
                if(!File.Exists(item.Id) && !Directory.Exists(item.Id) && item.Id.Length<260)throw new IOException("This item has moved or is no longer available.");
                if(!reveal && !item.Folder && TryBrowseArchive(item.Id))return;
                if(reveal || !Direct(item))RevealItems(new[]{item.Id});
                else if(item.Folder)OpenLocation(item.Id);
                else Process.Start(new ProcessStartInfo(item.Id){UseShellExecute=true});
            }else if(item.Keywords!=null)Process.Start(new ProcessStartInfo(item.Id){UseShellExecute=true});
            else{
                if(item.Id=="Microsoft.Windows.Explorer")allowExplorerUntil=Stopwatch.GetTimestamp()+3*Stopwatch.Frequency;
                if(item.RegisteredApp)RegisteredEntry(item.Id).InvokeVerb();
                else item.ShellItem.InvokeVerb();
            }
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
        for(int i=0;i<tabs.Count;i++)SideState(i,false);
        launcherHint.Text=scope==0?"Search apps, settings, files and folders":"Search "+filters[scope].ToLowerInvariant();
        query.Focus();Filter();
    }
    int displayedVersion;
    TextBlock indexLabel;
    void IndexTick(){
        if(indexLabel!=null)indexLabel.Text=fileIndex.Status;
        if(menu.IsVisible && running==null && displayedVersion!=fileIndex.Version &&
            scope!=1 && scope!=2 && query.Text.Trim().Length>=(scope==0?2:1))Filter(true);
    }
    async void Filter(bool refresh=false,bool appsChanged=false){
        displayedVersion=fileIndex.Version;
        if(running!=null)running.Cancel();
        if(!menu.IsVisible)return;
        var source=running=new CancellationTokenSource();
        var token=source.Token;
        try{
            string q=query.Text.Trim();
            var builtins=scope>=3?new List<Item>():q.Length==0 && scope==2?pages.OrderBy(x=>x.Name).ToList():
                Lookup(q).Where(x=>scope==0 || (scope==1)==(x.Keywords==null)).ToList();
            bool search=scope!=1 && scope!=2 && q.Length>=(scope==0?2:1);
            if(!refresh || (appsChanged && !search)){
                note.Text=search?"Searching this PC…":scope>=3?"Type a name to search this PC":"↑ ↓  Select     Enter  Open     Esc  Close";
                double offset=scroll.VerticalOffset;
                Render(builtins,appsChanged && index>0 && index<matches.Count?matches[index]:null,search);
                if(appsChanged && offset>0)scroll.ScrollToVerticalOffset(offset);
            }
            if(!search)return;
            if(!refresh)await Task.Delay(35,token);
            int filter=scope;
            var files=await Task.Run(()=>fileIndex.Search(q,filter,token),token);
            if(token.IsCancellationRequested || !menu.IsVisible)return;
            var list=builtins.Take(3).Concat(files.Take(6)).Concat(builtins.Skip(3)).Concat(files.Skip(6)).ToList();
            if(!refresh || appsChanged || !matches.Select(x=>x.Id).SequenceEqual(list.Select(x=>x.Id))){
                var selected=matches.Count>index && !(appsChanged && index==0)?matches[index]:null;
                double offset=scroll.VerticalOffset;
                Render(list,selected==null?null:list.FirstOrDefault(x=>x.Id==selected.Id),false);
                if(offset>0)scroll.ScrollToVerticalOffset(offset);
            }
            note.Text=(files.Count==60?"Top 60":"Local matches: "+files.Count)+"   ·   "+fileIndex.Status+
                (files.Count>0?"   ·   Ctrl+Enter  Show in AeroFiles":"");
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!token.IsCancellationRequested)note.Text="File search unavailable. "+ex.Message;}
        finally{if(running==source)running=null;source.Dispose();}
    }
    void Render(List<Item> list,Item prior,bool pending){
        ResultHeading();matches=list;
        rows.Children.Clear();choices.Clear();
        index=prior==null?0:Math.Max(0,list.IndexOf(prior));
        string section="";
        foreach(var item in list){
            if(query.Text.Trim().Length==0 && item.Name.Length>0){
                string first=item.Name.Substring(0,1).ToUpper();
                if(first!=section){
                    section=first;
                    var header=Caption(first,12,Violet,true);header.Margin=new Thickness(13,8,0,3);
                    rows.Children.Add(header);
                }
            }
            var line=new DockPanel();
            var icon=new ContentControl{Width=26,Height=26,VerticalContentAlignment=VerticalAlignment.Center,
                HorizontalContentAlignment=HorizontalAlignment.Center,Margin=new Thickness(12,0,12,0)};
            bool shortcut=item==computerLink || item==recycleLink;
            if(shortcut)icon.Content=Glyph(item==computerLink?"\uE7F8":"\uE74D",18,Violet);
            else if(item.Local)icon.Content=Picture(FileArt(item.Folder,item.Name),24,23);
            Button reveal=null;
            if(LocationOf(item)!=null){
                reveal=Tool("\uE8A7","Show in AeroFiles",()=>Open(item,true));reveal.Opacity=item.Local?1:0;
                reveal.Width=36;reveal.Margin=new Thickness(6,0,8,0);
                Place(line,reveal,Dock.Right);
            }else if(item.Keywords!=null)icon.Content=Symbol("\uE713",17);
            var kind=Label(shortcut?"AeroFiles":item.Local?(item.Folder?"Folder":Pane.IsArchive(new Pane.Row{Name=item.Name})?"Archive":Direct(item)?"File":"Show in AeroFiles"):item.Keywords!=null?"Settings":"App",12);
            kind.Foreground=Ink("#ADAFC7");kind.Margin=new Thickness(6,0,10,0);Place(line,kind,Dock.Right);
            if(query.Text.Length==0)kind.Visibility=Visibility.Collapsed;
            line.Children.Add(icon);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            text.Children.Add(Label(item.Name));
            if(item.Local){
                var parent=Label(item.Id.Substring(0,Math.Max(3,item.Id.LastIndexOf('\\'))),12);
                parent.Foreground=Ink("#B6B6CC");parent.Margin=new Thickness(0,2,0,0);text.Children.Add(parent);
            }
            line.Children.Add(text);
            var row=ActionBox(line,()=>Open(item,Keyboard.Modifiers==ModifierKeys.Control),item.Local?item.Id:item.Name);
            row.Height=item.Local?56:44;
            row.MouseEnter+=(s,e)=>{row.Background=hoverBrush;if(reveal!=null)reveal.Opacity=1;};
            if(reveal!=null && !item.Local){
                reveal.GotKeyboardFocus+=(s,e)=>reveal.Opacity=1;
                reveal.LostKeyboardFocus+=(s,e)=>{if(!row.IsMouseOver)reveal.Opacity=0;};
                row.MouseLeave+=(s,e)=>{if(!reveal.IsKeyboardFocusWithin)reveal.Opacity=0;};
            }
            row.MouseLeave+=(s,e)=>{if(choices.Count>index && choices[index]==row)row.Background=chosenBrush;};
            if(!shortcut && !item.Local && item.Keywords==null)row.IsVisibleChanged+=(s,e)=>{if(row.IsVisible && icon.Content==null)icon.Content=Picture(item,24);};
            choices.Add(row);rows.Children.Add(row);
        }
        if(matches.Count==0){
            var empty=Label(pending?"Searching…":query.Text.Trim().Length==0?"Search for a "+(scope==4?"folder":"file")+" by name":"No results. Try a shorter name.");
            empty.Margin=new Thickness(12,20,12,0);empty.Opacity=.75;rows.Children.Add(empty);
        }
        if(index==0)scroll.ScrollToTop();
        if(choices.Count>0){choices[index].Background=chosenBrush;if(index>0)choices[index].BringIntoView();}
    }
    readonly DockPanel searchBody=new DockPanel();
}
