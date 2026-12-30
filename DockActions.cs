using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class AeroDock {
    sealed class Slot {
        public Item Window, App;
        public bool Pinned;
        public string Key {get{return Pinned ? "app:"+App.Id : "window:"+Window.Handle;}}
    }
    readonly List<string> sessionOrder=new List<string>();
    Border pressed;
    bool dragging, popupOpen;
    Point origin;
    int sourceIndex, targetIndex;
    List<Slot> visibleSlots=new List<Slot>();

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetApplicationUserModelId(IntPtr process,ref uint size,StringBuilder id);

    Item LocalProgram(string path){
        if(String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
           !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(path))return null;
        var existing=apps.FirstOrDefault(a=>String.Equals(a.Id,path,StringComparison.OrdinalIgnoreCase));
        if(existing!=null)return existing;
        try {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic entry=shell.NameSpace(Path.GetDirectoryName(path)).ParseName(Path.GetFileName(path));
            if(entry==null)return null;
            return new Item{Id=path,Name=Path.GetFileNameWithoutExtension(path),ShellItem=entry,
                Image=Native.Icon(path),LocalExe=true};
        }catch{return null;}
    }
    Item Resolve(Item win){
        if(win.Id==filesApp.Id)return filesApp;
        if(win.Id=="explorer")return apps.FirstOrDefault(x=>x.Id=="Microsoft.Windows.Explorer");
        string path=null;
        int pid;Native.GetWindowThreadProcessId(win.Handle,out pid);
        try{
            using(var p=Process.GetProcessById(pid)){
                var id=new StringBuilder(512);uint n=512;
                if(GetApplicationUserModelId(p.Handle,ref n,id)==0){
                    var match=apps.FirstOrDefault(a=>String.Equals(a.Id,id.ToString(),StringComparison.OrdinalIgnoreCase));
                    if(match!=null)return match;
                }
                path=p.MainModule.FileName;
            }
        }catch{}
        if(path!=null){
            var match=apps.FirstOrDefault(a=>String.Equals(a.Id,path,StringComparison.OrdinalIgnoreCase));
            if(match!=null)return match;
            var shortcuts=apps.Where(a=>String.Equals(a.Target,path,StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
            if(shortcuts.Count==1)return shortcuts[0];
        }
        var byName=apps.Where(a=>String.Equals(a.Name,win.Id,StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        return byName.Count==1 ? byName[0] : null;
    }
    Item ProgramForWindow(Item win){
        int pid;Native.GetWindowThreadProcessId(win.Handle,out pid);
        try{
            using(var p=Process.GetProcessById(pid)){
                if(new[]{"applicationframehost","rundll32","dllhost","svchost","conhost","systemsettings"}
                    .Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase))return null;
                var path=p.MainModule.FileName;
                if(path.IndexOf(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)>=0)return null;
                return LocalProgram(path);
            }
        }catch{return null;}
    }
    List<Slot> Arrange(List<Item> windows){
        var remaining=windows.Select(w=>new Slot{App=Resolve(w),Window=w}).ToList();
        var slots=new List<Slot>();
        foreach(var pin in pins){
            var match=remaining.FirstOrDefault(x=>x.App==pin);
            if(match==null)match=new Slot{App=pin};
            else remaining.Remove(match);
            match.Pinned=true;
            slots.Add(match);
        }
        if(showRunning)slots.AddRange(remaining);
        if(sessionOrder.Count>0){
            sessionOrder.RemoveAll(key=>!slots.Any(s=>s.Key==key));
            slots=slots.OrderBy(s=>{int i=sessionOrder.IndexOf(s.Key);return i<0?Int32.MaxValue:i;}).ToList();
        }
        return slots;
    }
    void CommitOrder(List<Slot> order){
        var sorted=order.Where(x=>x.Pinned).Select(x=>x.App).ToList();
        if(!pins.SequenceEqual(sorted)){
            var old=pins.ToList();pins.Clear();pins.AddRange(sorted);
            if(!SavePins()){pins.Clear();pins.AddRange(old);Redraw();return;}
            if(pinnedList!=null)RenderLists();
        }
        sessionOrder.Clear();sessionOrder.AddRange(order.Select(x=>x.Key));
        Redraw();
    }
    void TogglePin(Slot slot,Item app){
        if(pins.Contains(app)){
            ChangePins(()=>pins.Remove(app));
        }else{
            if(!apps.Contains(app))apps.Add(app);
            int position=visibleSlots.TakeWhile(x=>x!=slot).Count(x=>x.Pinned);
            ChangePins(()=>pins.Insert(Math.Min(position,pins.Count),app));
        }
    }
    static MenuItem DockCommand(string caption,string glyph){
        var line=new DockPanel();
        var symbol=Label(glyph,15);symbol.FontFamily=new FontFamily("Segoe MDL2 Assets");
        symbol.Width=27;symbol.Foreground=Ink("#85D7FF");line.Children.Add(symbol);
        line.Children.Add(Label(caption,13));
        var item=new MenuItem{Header=line,Height=34,Cursor=Cursors.Hand,Background=Brushes.Transparent};
        System.Windows.Automation.AutomationProperties.SetName(item,caption);
        var row=new FrameworkElementFactory(typeof(Border));
        row.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        row.SetValue(Border.PaddingProperty,new Thickness(11,0,10,0));
        row.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentSourceProperty,"Header");
        content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        row.AppendChild(content);
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=row};
        var highlight=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};
        highlight.Setters.Add(new Setter(Control.BackgroundProperty,Shade(28)));
        template.Triggers.Add(highlight);item.Template=template;
        return item;
    }
    void AppMenu(Border box,Slot slot){
        var app=slot.App ?? ProgramForWindow(slot.Window);
        var menuBox=new ContextMenu{PlacementTarget=box,Placement=PlacementMode.Top,MinWidth=184,
            HorizontalOffset=(box.ActualWidth-184)/2,VerticalOffset=-5};
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));
        frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        frame.SetValue(Border.BorderBrushProperty,Ink("#484C54"));
        frame.SetValue(Border.BackgroundProperty,Ink("#21242B"));
        frame.SetValue(Border.PaddingProperty,new Thickness(5));
        frame.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        menuBox.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=frame};
        var action=DockCommand(app==null?"Choose app to pin...":pins.Contains(app)?"Unpin from dock":"Pin to dock",
            app!=null && pins.Contains(app)?"\uE77A":"\uE718");
        action.Click+=(s,e)=>{
            if(app==null)ShowPreferences();
            else TogglePin(slot,app);
        };
        var settings=DockCommand("Dock settings","\uE713");
        settings.Click+=(s,e)=>ShowPreferences();
        menuBox.Items.Add(action);
        var location=LocationOf(app);
        if(location!=null){
            var show=DockCommand("Show in AeroFiles","\uE8A7");
            show.Click+=(s,e)=>RevealItems(new[]{location});
            menuBox.Items.Add(show);
        }
        menuBox.Items.Add(settings);
        menuBox.Closed+=(s,e)=>{popupOpen=false;if(signature==null)RefreshDock();};
        popupOpen=true;menuBox.IsOpen=true;
    }
    void FinishDrag(bool commit){
        if(pressed==null)return;
        var box=pressed;pressed=null;
        bool move=commit && dragging && targetIndex!=sourceIndex;
        dragging=false;
        box.Opacity=1;box.Cursor=Cursors.Hand;Panel.SetZIndex(box,0);
        foreach(UIElement child in strip.Children)child.RenderTransform=Transform.Identity;
        if(box.IsMouseCaptured)box.ReleaseMouseCapture();
        if(move){
            var order=visibleSlots.ToList();
            var slot=order[sourceIndex];
            order.RemoveAt(sourceIndex);order.Insert(targetIndex,slot);
            CommitOrder(order);
        }
    }
    void WireSlot(Border box,Slot slot,Action click){
        box.PreviewMouseRightButtonUp+=(s,e)=>{
            e.Handled=true;
            if(pressed!=null){FinishDrag(false);return;}
            AppMenu(box,slot);
        };
        box.PreviewMouseLeftButtonDown+=(s,e)=>{
            e.Handled=true;
            if(!box.CaptureMouse())return;
            pressed=box;origin=e.GetPosition(strip);
            sourceIndex=targetIndex=visibleSlots.IndexOf(slot);
        };
        box.LostMouseCapture+=(s,e)=>{if(pressed==box)FinishDrag(false);};
        box.MouseMove+=(s,e)=>{
            if(pressed!=box || e.LeftButton!=MouseButtonState.Pressed)return;
            var delta=e.GetPosition(strip)-origin;
            if(!dragging && Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance &&
               Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            dragging=true;
            double step=iconSize+gap;
            double offset=Math.Max(-sourceIndex*step,Math.Min((visibleSlots.Count-1-sourceIndex)*step,delta.X));
            targetIndex=sourceIndex+(int)Math.Round(offset/step,MidpointRounding.AwayFromZero);
            box.Cursor=Cursors.SizeWE;box.Opacity=.78;Panel.SetZIndex(box,1);
            for(int i=0;i<visibleSlots.Count;i++){
                double shift=i==sourceIndex?offset:i>sourceIndex && i<=targetIndex?-step:i<sourceIndex && i>=targetIndex?step:0;
                strip.Children[i+1].RenderTransform=new TranslateTransform(shift,0);
            }
        };
        box.PreviewMouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            if(pressed!=box)return;
            var point=e.GetPosition(strip);
            bool inside=point.Y>=-12 && point.Y<=strip.ActualHeight+12 && point.X>=0 && point.X<=strip.ActualWidth+12;
            bool launch=!dragging && inside && new Rect(box.RenderSize).Contains(e.GetPosition(box));
            FinishDrag(inside);
            if(launch)click();
        };
    }
}
