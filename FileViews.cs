using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

// Realize only visible rows plus one row of overscan, even in very large folders.
public sealed class FileTiles : VirtualizingPanel, IScrollInfo {
    public double TileWidth{get;set;}
    public double TileHeight{get;set;}
    int columns=1;
    public int Across{get{return columns;}}
    public int PageRows{get{return Math.Max(1,(int)(ViewportHeight/TileHeight));}}
    double offset;
    public FileTiles(){TileWidth=120;TileHeight=120;}
    public ScrollViewer ScrollOwner{get;set;}
    public bool CanHorizontallyScroll{get;set;}
    public bool CanVerticallyScroll{get;set;}
    public double ExtentHeight{get;private set;}
    public double ViewportHeight{get;private set;}
    public double ViewportWidth{get;private set;}
    public double ExtentWidth{get{return ViewportWidth;}}
    public double HorizontalOffset{get{return 0;}}
    public double VerticalOffset{get{return offset;}}
    public void SetHorizontalOffset(double value){}
    public void LineLeft(){}
    public void LineRight(){}
    public void PageLeft(){}
    public void PageRight(){}
    public void MouseWheelLeft(){}
    public void MouseWheelRight(){}
    public void LineUp(){SetVerticalOffset(offset-TileHeight);}
    public void LineDown(){SetVerticalOffset(offset+TileHeight);}
    public void MouseWheelUp(){SetVerticalOffset(offset-Math.Max(88,TileHeight));}
    public void MouseWheelDown(){SetVerticalOffset(offset+Math.Max(88,TileHeight));}
    public void PageUp(){SetVerticalOffset(offset-ViewportHeight);}
    public void PageDown(){SetVerticalOffset(offset+ViewportHeight);}
    double Clamp(double y){return Math.Max(0,Math.Min(y,ExtentHeight-ViewportHeight));}
    public void SetVerticalOffset(double value){
        double next=Clamp(value);if(next==offset)return;
        offset=next;InvalidateMeasure();if(ScrollOwner!=null)ScrollOwner.InvalidateScrollInfo();
    }
    protected override void BringIndexIntoView(int index){
        double top=index/columns*TileHeight;
        if(top<offset)SetVerticalOffset(top);
        else if(top+TileHeight>offset+ViewportHeight)SetVerticalOffset(top+TileHeight-ViewportHeight);
    }
    public Rect MakeVisible(Visual visual,Rect rect){
        var child=ItemsControl.ContainerFromElement(ItemsControl.GetItemsOwner(this),visual);
        if(child!=null){
            int i=ItemsControl.GetItemsOwner(this).ItemContainerGenerator.IndexFromContainer(child);
            if(i>=0)BringIndexIntoView(i);
        }
        return rect;
    }
    protected override void OnItemsChanged(object sender,ItemsChangedEventArgs e){
        base.OnItemsChanged(sender,e);
        if(e.ItemUICount>0){
            int at=e.Action==System.Collections.Specialized.NotifyCollectionChangedAction.Move?e.OldPosition.Index:e.Position.Index;
            if(at>=0 && at+e.ItemUICount<=InternalChildren.Count)RemoveInternalChildRange(at,e.ItemUICount);
        }
        InvalidateMeasure();
    }
    protected override Size MeasureOverride(Size size){
        var owner=ItemsControl.GetItemsOwner(this);
        int count=owner.Items.Count;
            var tile=(Size)owner.Tag;TileWidth=tile.Width;TileHeight=tile.Height;
        double width=Double.IsInfinity(size.Width)?TileWidth:size.Width;
        double height=Double.IsInfinity(size.Height)?TileHeight:size.Height;
        columns=TileWidth==0?1:Math.Max(1,(int)(width/TileWidth));
        double extent=Math.Ceiling(count/(double)columns)*TileHeight;
        if(extent!=ExtentHeight || width!=ViewportWidth || height!=ViewportHeight){
            ExtentHeight=extent;ViewportHeight=height;ViewportWidth=width;offset=Clamp(offset);
            if(ScrollOwner!=null)ScrollOwner.InvalidateScrollInfo();
        }
        int first=Math.Max(0,(int)(offset/TileHeight)-1)*columns;
        int end=Math.Min(count,((int)Math.Ceiling((offset+height)/TileHeight)+1)*columns);
        var children=InternalChildren;
        var gen=ItemContainerGenerator;
        for(int i=children.Count-1;i>=0;i--){
            var pos=new GeneratorPosition(i,0);
            int index=gen.IndexFromGeneratorPosition(pos);
            if(index<first || index>=end){gen.Remove(pos,1);RemoveInternalChildRange(i,1);}
        }
        if(first<end){
            var pos=gen.GeneratorPositionFromIndex(first);
            using(gen.StartAt(pos,GeneratorDirection.Forward,true)){
                for(int i=first;i<end;i++){
                    bool fresh;
                    var child=gen.GenerateNext(out fresh) as UIElement;
                    if(child==null)break;
                    if(fresh){InsertInternalChild(i-first,child);gen.PrepareItemContainer(child);}
                    child.Measure(new Size(width/columns,TileHeight));
                }
            }
        }
        return new Size(width,height);
    }
    protected override Size ArrangeOverride(Size size){
        double w=size.Width/columns;
        for(int i=0;i<InternalChildren.Count;i++){
            int n=ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(i,0));
            InternalChildren[i].Arrange(new Rect(n%columns*w,n/columns*TileHeight-offset,w,TileHeight));
        }
        return size;
    }
}

partial class AeroDock {
    sealed partial class Pane {
        static readonly string[] layouts={"Extra large icons","Large icons","Medium icons","Small icons","List","Details"};
        static readonly int[] sizes={160,96,56,26,18,40};
        static readonly int[] widths={204,146,116,180,0,0};
        static readonly int[] heights={222,158,118,44,30,46};
        int mode=5;
        int paneNumber;
        static readonly string viewFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"views.txt");
        readonly ListBox tiles=new ListBox{SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),
            Background=Ink(Paper),Foreground=Brushes.White,Visibility=Visibility.Collapsed};
        readonly Grid surface=new Grid();
        Button viewButton;
        readonly ContextMenu viewMenu=new ContextMenu();
        Selector Listing{get{return mode==5?(Selector)grid:tiles;}}
        IList Selection{get{return mode==5?grid.SelectedItems:tiles.SelectedItems;}}
        void RevealRow(Row row){
            Listing.SelectedItem=row;
            if(mode==5)grid.ScrollIntoView(row);else tiles.ScrollIntoView(row);
        }
        // The first two lines remain the legacy pane defaults. Explicit folder
        // choices are shared by every tab and pane, keyed without storing paths.
        static readonly int[] defaults={5,5};
        static readonly Dictionary<string,int> folderViews=new Dictionary<string,int>();
        static bool loaded;
        static string FolderKey(string path){
            string normalized=Path.GetFullPath(path).TrimEnd('\\').ToUpperInvariant();
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(normalized)));
        }
        static void ReadViews(){
            if(loaded)return;
            if(!((AeroDock)Application.Current).preview){
                try{
                    if(File.Exists(viewFile)){
                        int index=0;
                        foreach(var line in File.ReadLines(viewFile)){
                            if(index<2){
                                int value=Array.IndexOf(layouts,line);
                                if(value>=0)defaults[index]=value;
                            }else{
                                int tab=line.IndexOf('\t');
                                if(tab==44){
                                    int value=Array.IndexOf(layouts,line.Substring(tab+1));
                                    if(value>=0)folderViews[line.Substring(0,tab)]=value;
                                }
                            }
                            index++;
                        }
                    }
                }catch(IOException){return;}catch(UnauthorizedAccessException){return;}
            }
            loaded=true;
        }
        void RestoreView(){
            ReadViews();
            int saved;
            if(Searching){
                if(Current.SearchView<0)Current.SearchView=mode;
                SetView(Current.SearchView,false);
            }else SetView(folderViews.TryGetValue(FolderKey(Current.Path),out saved)?saved:defaults[paneNumber],false);
        }
        void Remember(int layout){
            if(Current==null)return;
            if(Searching){Current.SearchView=layout;return;}
            ReadViews();
            if(!loaded){status.Text="Could not read saved folder views.";return;}
            string key=FolderKey(Current.Path);
            int old;
            bool had=folderViews.TryGetValue(key,out old);
            if(had && old==layout)return;
            folderViews[key]=layout;
            var app=(AeroDock)Application.Current;
            if(app.preview)return;
            if(!app.SaveLines(viewFile,defaults.Select(i=>layouts[i]).Concat(folderViews.Select(pair=>pair.Key+"\t"+layouts[pair.Value])))){
                if(had)folderViews[key]=old;else folderViews.Remove(key);
            }
        }
        void SetupViews(DockPanel top,int number){
            paneNumber=number;
            viewButton=Command("View  ▾","View",()=>{viewMenu.PlacementTarget=viewButton;viewMenu.Placement=PlacementMode.Bottom;viewMenu.IsOpen=true;});
            Place(top,viewButton,Dock.Right);
            for(int i=0;i<layouts.Length;i++){
                int layout=i;
                var option=new MenuItem{Header=layouts[i],InputGestureText="Ctrl+Shift+"+(i+1),IsCheckable=true,MinHeight=30};
                option.Click+=(s,e)=>SetView(layout);viewMenu.Items.Add(option);
            }
            ScrollViewer.SetCanContentScroll(tiles,true);
            ScrollViewer.SetHorizontalScrollBarVisibility(tiles,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(tiles,ScrollBarVisibility.Auto);
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
            style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty,VerticalAlignment.Center));
            style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(3)));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(2,1,2,1)));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding("Full")));
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            content.SetValue(FrameworkElement.MarginProperty,new Thickness(5,1,5,1));
            border.AppendChild(content);
            style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=border}));
            style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));
            var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
            hover.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#292B39")));style.Triggers.Add(hover);
            var selected=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
            selected.Setters.Add(new Setter(Control.BackgroundProperty,Ink("#3B3755")));style.Triggers.Add(selected);
            tiles.ItemContainerStyle=style;
            TextSearch.SetTextPath(tiles,"Name");
            tiles.PreviewMouseRightButtonDown+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(tiles,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item!=null && !item.IsSelected)tiles.SelectedItem=item.Content;
                if(item==null)tiles.UnselectAll();
            };
            tiles.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(tiles,e.OriginalSource as DependencyObject) is ListBoxItem)Launch();};
            surface.PreviewMouseWheel+=(s,e)=>{
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                e.Handled=true;SetView(Math.Max(0,Math.Min(5,mode+(e.Delta>0?-1:1))));
            };
        }
        sealed class TileConverter : IValueConverter {
            internal int Mode;
            public object Convert(object value,Type type,object parameter,System.Globalization.CultureInfo culture){
                var row=value as Row;if(row==null)return null;
                bool inline=Mode>=3;
                var body=new DockPanel();
                var image=Thumbnail(row,sizes[Mode]);
                image.Margin=inline?new Thickness(4,0,10,0):new Thickness(0,1,0,6);
                Place(body,image,inline?Dock.Left:Dock.Top);
                var name=Label(row.Name,13);
                if(!inline){name.TextAlignment=TextAlignment.Center;name.TextWrapping=TextWrapping.Wrap;name.Height=36;}
                body.Children.Add(name);return body;
            }
            public object ConvertBack(object value,Type target,object parameter,System.Globalization.CultureInfo culture){throw new NotSupportedException();}
        }
        static FileTiles TilePanel(DependencyObject parent){
            var panel=parent as FileTiles;
            if(panel!=null)return panel;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                panel=TilePanel(VisualTreeHelper.GetChild(parent,i));
                if(panel!=null)return panel;
            }
            return null;
        }
        bool NavigateTiles(Key key){
            if(mode==5 || !tiles.IsKeyboardFocusWithin || tiles.Items.Count==0)return false;
            if(key!=Key.Left && key!=Key.Right && key!=Key.Up && key!=Key.Down &&
                key!=Key.Home && key!=Key.End && key!=Key.PageUp && key!=Key.PageDown)return false;
            var panel=TilePanel(tiles);if(panel==null)return false;
            int n=tiles.SelectedIndex,across=panel.Across;
            if(key==Key.Home)n=0;
            else if(key==Key.End)n=tiles.Items.Count-1;
            else if(n<0)n=0;
            else if(key==Key.Right)n++;
            else if(key==Key.Left)n--;
            else if(key==Key.Up)n-=across;
            else if(key==Key.Down)n+=across;
            else n+=across*panel.PageRows*(key==Key.PageUp?-1:1);
            var item=(Row)tiles.Items[Math.Max(0,Math.Min(n,tiles.Items.Count-1))];
            RevealRow(item);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                if(One!=item || !tiles.IsKeyboardFocusWithin)return;
                var target=tiles.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
                if(target!=null)target.Focus();
            }));
            return true;
        }
        internal void SetView(int layout,bool save=true){
            for(int i=0;i<layouts.Length;i++)((MenuItem)viewMenu.Items[i]).IsChecked=i==layout;
            viewButton.ToolTip="View  •  "+layouts[layout]+"   Ctrl + mouse wheel";
            if(layoutsQuick!=null){
                ((TextBlock)((StackPanel)layoutsQuick[0].Content).Children[0]).Foreground=Ink(layout==5?Violet:Muted);
                ((TextBlock)((StackPanel)layoutsQuick[1].Content).Children[0]).Foreground=Ink(layout!=5?Violet:Muted);
            }
            if(save)Remember(layout);
            if(mode==layout)return;
            // Keep the current data and selection when swapping the presentation.
            {
                var selected=Selection.Cast<Row>().ToArray();
                var source=Listing.ItemsSource;
                Listing.ItemsSource=null;
                mode=layout;
                grid.Visibility=mode==5?Visibility.Visible:Visibility.Collapsed;
                tiles.Visibility=mode==5?Visibility.Collapsed:Visibility.Visible;
                if(mode!=5){
                    tiles.Tag=new Size(widths[mode],heights[mode]);
                    tiles.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(FileTiles)));
                    var item=new FrameworkElementFactory(typeof(ContentPresenter));
                    item.SetBinding(ContentPresenter.ContentProperty,new Binding{Converter=new TileConverter{Mode=mode}});
                    tiles.ItemTemplate=new DataTemplate{VisualTree=item};
                }
                Listing.ItemsSource=source;
                if(source!=null && orderBy.Length>0)ApplySort();
                if(Current!=null)Fit();
                if(selected.Length>0){
                    RevealRow(selected[0]);
                    foreach(var row in selected.Skip(1))Selection.Add(row);
                }
            }
            if(save)FocusList();
        }
    }
}
