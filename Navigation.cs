using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

partial class AeroDock {
    sealed partial class Pane {
        // Intentionally memory-only and shared across panes for this app session.
        static readonly List<string> recentFolders=new List<string>();
        readonly StackPanel crumbs=new StackPanel{Orientation=Orientation.Horizontal,ClipToBounds=true};
        readonly Grid pathSurface=new Grid{Height=34,Focusable=true,ClipToBounds=true,Margin=new Thickness(4,0,0,0)};
        readonly Button pathOptions=Command("⌄","Folder actions and recent locations",delegate{});
        string breadcrumbPath;

        void EditPath(){
            address.Focus();address.SelectAll();
        }
        void CopyFolderPath(string path){
            try{Clipboard.SetText(path);status.Text="Copied folder path   •   "+path;}
            catch(System.Runtime.InteropServices.ExternalException){status.Text="Clipboard unavailable. Try again.";}
        }
        static void LocationAction(ContextMenu menu,string title,Action run){
            var item=new MenuItem{Header=Label(title,13),Background=Ink("#242531")};
            System.Windows.Automation.AutomationProperties.SetName(item,title);
            item.Click+=(s,e)=>run();
            menu.Items.Add(item);
        }
        static ContextMenu LocationMenu(){
            return new ContextMenu{Placement=PlacementMode.Bottom,MaxWidth=560,MaxHeight=430,
                Background=Ink("#242531"),BorderBrush=Ink("#424354"),Padding=new Thickness(2)};
        }
        void ShowLocations(){
            if(Current==null)return;
            var menu=LocationMenu();
            LocationAction(menu,"Edit path    Ctrl+L",EditPath);
            LocationAction(menu,"Copy folder path",()=>CopyFolderPath(Current.Path));
            LocationAction(menu,"Open in new tab",()=>NewPage(Current.Path));
            if(recentFolders.Count>0){
                menu.Items.Add(new Separator());
                menu.Items.Add(new MenuItem{Header="Recent locations",IsEnabled=false});
                foreach(string path in recentFolders){
                    string target=path;
                    LocationAction(menu,target,()=>Visit(target));
                }
                menu.Items.Add(new Separator());
                LocationAction(menu,"Clear recent locations",()=>recentFolders.Clear());
            }
            menu.PlacementTarget=pathOptions;menu.IsOpen=true;
        }
        FrameworkElement NavigationBar(){
            var panel=new DockPanel{Background=System.Windows.Media.Brushes.Transparent};
            Flat(pathOptions);pathOptions.Content=Glyph("\uE70D",11);
            pathOptions.Margin=new Thickness(1,2,2,2);pathOptions.Padding=new Thickness(6,0,6,0);
            pathOptions.Click+=(s,e)=>ShowLocations();
            Place(panel,pathOptions,Dock.Right);
            panel.Children.Add(crumbs);
            pathSurface.Children.Add(panel);
            // Keep the editor in the focus tree so Ctrl+L can always activate it.
            address.Margin=new Thickness(0);address.Opacity=0;address.IsHitTestVisible=false;
            pathSurface.Children.Add(address);
            address.GotKeyboardFocus+=(s,e)=>{address.Opacity=1;address.IsHitTestVisible=true;panel.Visibility=Visibility.Hidden;};
            address.LostKeyboardFocus+=(s,e)=>{
                address.Opacity=0;address.IsHitTestVisible=false;panel.Visibility=Visibility.Visible;
                if(Current!=null)address.Text=Current.Path;
            };
            address.AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler((s,e)=>{
                if(e.Key==Key.Escape && address.IsKeyboardFocusWithin)pathSurface.Focus();
            }),true);
            panel.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;EditPath();};
            panel.MouseRightButtonUp+=(s,e)=>{e.Handled=true;ShowLocations();};
            pathSurface.SizeChanged+=(s,e)=>{if(e.WidthChanged)DrawBreadcrumbs();};
            PreviewMouseDown+=(s,e)=>{
                if(Current==null || (e.ChangedButton!=MouseButton.XButton1 && e.ChangedButton!=MouseButton.XButton2))return;
                e.Handled=true;History(e.ChangedButton==MouseButton.XButton2);
            };
            return pathSurface;
        }
        void UpdatePathBar(){
            if(address.IsKeyboardFocusWithin){pathSurface.Focus();FocusList();}
            var path=Current.Path;
            if(String.Equals(path,breadcrumbPath,StringComparison.Ordinal))return;
            breadcrumbPath=path;
            recentFolders.RemoveAll(f=>String.Equals(path,f,StringComparison.OrdinalIgnoreCase));
            recentFolders.Insert(0,path);
            if(recentFolders.Count>12)recentFolders.RemoveAt(12);
            DrawBreadcrumbs();
        }
        static Button Segment(string name,string path,Action open,double width){
            var button=Command("",path,open);Flat(button);
            var label=Caption(name,13,"#D9DAE6");
            label.MaxWidth=Math.Max(1,width-12);button.Content=label;
            button.Padding=new Thickness(5,0,5,0);button.Margin=new Thickness(1,0,1,0);
            button.MaxWidth=Math.Max(1,width-2);
            return button;
        }
        void DrawBreadcrumbs(){
            crumbs.Children.Clear();
            double space=pathSurface.ActualWidth-48;
            if(String.IsNullOrEmpty(breadcrumbPath) || space<1)return;
            // Work backwards from the current folder to keep it visible in split view.
            var paths=new List<string>();
            string path=breadcrumbPath;
            string root=Path.GetPathRoot(path);
            while(!String.IsNullOrEmpty(path)){
                paths.Add(path);
                if(path.Length<=root.Length)break;
                path=Path.GetDirectoryName(path);
            }
            for(int i=0;i<paths.Count;i++){
                string target=paths[i];
                string title=i==paths.Count-1?target:Path.GetFileName(target);
                double limit=i==0?Math.Min(206,space-(paths.Count>1 && space>=68?30:0)):150;
                bool current=i==0;
                var segment=Segment(title,target,()=>{
                    if((Keyboard.Modifiers&ModifierKeys.Control)!=0)NewPage(target);
                    else if(current)EditPath();
                    else Visit(target);
                },limit);
                if(current){
                    var titleLabel=(TextBlock)segment.Content;
                    titleLabel.FontWeight=FontWeights.SemiBold;titleLabel.Foreground=Ink(Text);
                }
                segment.Measure(new Size(Double.PositiveInfinity,34));
                double needed=segment.DesiredSize.Width+(i==0?0:13);
                if(i>0 && (i>=4 || needed+(i<paths.Count-1?30:0)>space)){
                    if(space>=28){
                        var menu=LocationMenu();
                        for(int j=i;j<paths.Count;j++){
                            string ancestor=paths[j];
                            LocationAction(menu,ancestor,()=>Visit(ancestor));
                        }
                        var more=Segment("…","Parent folders",()=>menu.IsOpen=true,28);
                        menu.PlacementTarget=more;crumbs.Children.Insert(0,more);
                    }
                    break;
                }
                if(i>0){
                    var arrow=Label("›",15);arrow.Width=13;arrow.TextAlignment=TextAlignment.Center;
                    arrow.Foreground=Ink("#A4BBD4");crumbs.Children.Insert(0,arrow);
                }
                crumbs.Children.Insert(0,segment);space-=needed;
            }
        }
    }
}
