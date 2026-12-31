using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;

partial class AeroDock {
    readonly StackPanel favoritesRow=Lineup();
    readonly TextBlock resultTitle=Caption("All apps",14,Text,true);
    readonly StackPanel pinnedSection=new StackPanel();
    readonly Grid categories=new Grid{Width=178,Background=Ink(Rail),ClipToBounds=true};
    readonly TextBlock launcherHint=Caption("Search apps, settings, files and folders",14,"#AFB1C9");
    static readonly Brush chosenBrush=Ink("#393551");
    static readonly Brush hoverBrush=Ink("#2C2C3F");

    static FrameworkElement Wordmark(){
        var logo=Lineup();
        logo.Children.Add(new UniformGridLogo{Width=23,Height=23});
        var title=Caption("AeroDock",18,Text,true);title.Margin=new Thickness(11,0,0,0);logo.Children.Add(title);return logo;
    }
    void SideState(int i,bool hot){
        var b=tabs[i];bool current=scope==i && !powerOpen;
        b.Background=current?chosenBrush:hot?hoverBrush:Brushes.Transparent;
        var line=(StackPanel)b.Content;
        ((TextBlock)line.Children[0]).Foreground=Ink(current?Violet:"#B5B6CE");
        ((TextBlock)line.Children[1]).Foreground=Ink(current?"#F4F0FF":"#D0D1DF");
        ((TextBlock)line.Children[1]).FontWeight=current?FontWeights.SemiBold:FontWeights.Normal;
    }
    void PickScope(int i){
        if(powerOpen)BackToApps();
        Choose(i);
    }
    void BuildRail(){
        var mountains=Picture(Alpine,188,215);
        mountains.Margin=new Thickness(-5,0,-5,0);mountains.VerticalAlignment=VerticalAlignment.Bottom;
        mountains.Stretch=Stretch.Fill;mountains.IsHitTestVisible=false;
        categories.Children.Add(mountains);
        var group=new StackPanel{Margin=new Thickness(13,0,13,0)};
        var title=Wordmark();title.Height=79;title.Margin=new Thickness(10,0,0,3);group.Children.Add(title);
        string[] marks={"\uE71D","\uECAA","\uE713","\uE8A5","\uE8B7"};
        for(int i=0;i<filters.Length;i++){
            int id=i;
            var b=Command("",filters[i],()=>PickScope(id));Flat(b);
            var line=Lineup();line.Width=120;
            line.Children.Add(Glyph(marks[i],16));
            var titleText=Caption(filters[i],14);titleText.Margin=new Thickness(13,0,0,0);line.Children.Add(titleText);
            b.Content=line;b.Height=39;b.Margin=new Thickness(0,1,0,1);
            b.MouseLeave+=(s,e)=>SideState(id,false);b.MouseEnter+=(s,e)=>SideState(id,true);
            tabs.Add(b);group.Children.Add(b);
        }
        group.Children.Add(TrayButton());
        var viewport=new ScrollViewer{Content=group,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        group.VerticalAlignment=VerticalAlignment.Top;categories.Children.Add(viewport);
        categories.SizeChanged+=(s,e)=>mountains.Opacity=Math.Max(0,Math.Min(1,(categories.ActualHeight-298)/140));
    }
    FrameworkElement LauncherField(){
        var line=new DockPanel();
        var symbol=Glyph("\uE721",17,Violet);symbol.Margin=new Thickness(15,0,12,0);Place(line,symbol,Dock.Left);
        var clear=Tool("\uE8BB","Clear search",()=>{query.Clear();query.Focus();});
        clear.Content=Glyph("\uE8BB",12);clear.Margin=new Thickness(0,0,8,0);clear.Visibility=Visibility.Collapsed;Place(line,clear,Dock.Right);
        AutomationProperties.SetName(query,"Search apps, settings, files and folders");
        var input=new Grid();input.Children.Add(query);input.Children.Add(launcherHint);
        launcherHint.IsHitTestVisible=false;line.Children.Add(input);
        var field=FieldFrame(line);field.Height=46;field.Margin=new Thickness(21,17,21,15);
        field.PreviewMouseDown+=(s,e)=>{if(!clear.IsMouseOver)query.Focus();};
        query.GotKeyboardFocus+=(s,e)=>field.BorderBrush=Ink("#8B7EBE");
        query.LostKeyboardFocus+=(s,e)=>field.BorderBrush=Ink("#3B3B4B");
        query.TextChanged+=(s,e)=>{
            bool empty=query.Text.Length==0;
            launcherHint.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
            clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
            Filter();
        };
        return field;
    }
    FrameworkElement LauncherFooter(){
        var bar=new DockPanel{Margin=new Thickness(20,10,17,10)};
        var power=Tool("\uE7E8","Power",()=>{if(powerOpen)BackToApps();else ShowPower();});
        power.Content=Glyph("\uE7E8",17,"#F9B6BD");Place(bar,power,Dock.Right);
        Place(bar,Divider(),Dock.Right);
        Place(bar,Tool("\uE711","Exit dock and restore the Windows taskbar",()=>Shutdown(),"Exit dock"),Dock.Right);
        Place(bar,Tool("\uE770","Windows settings",()=>{menu.Hide();Process.Start("ms-settings:");}),Dock.Right);
        Place(bar,Tool("\uE713","Customize AeroDock",ShowPreferences,"Dock settings"),Dock.Right);
        var user=Lineup();string name=Environment.UserName;
        var initial=Caption(name.Length==0?"A":name.Substring(0,1).ToUpperInvariant(),13,"#241D39",true);initial.HorizontalAlignment=HorizontalAlignment.Center;
        user.Children.Add(new Border{CornerRadius=new CornerRadius(15),Width=29,Height=29,Background=Fade("#FFD4B7","#B7A0FA",65),Child=initial});
        var label=Caption(name,13,Text,true);label.MaxWidth=108;label.Margin=new Thickness(9,0,0,0);user.Children.Add(label);bar.Children.Add(user);
        return new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=Ink(Line),Child=bar};
    }
    FrameworkElement ComposeLauncher(){
        var frame=new DockPanel{Background=Ink("#F4191B26")};
        BuildRail();Place(frame,categories,Dock.Left);
        var body=new DockPanel();frame.Children.Add(body);
        Place(body,LauncherField(),Dock.Top);Place(body,LauncherFooter(),Dock.Bottom);
        SetupSearch();body.Children.Add(center);
        frame.SizeChanged+=(s,e)=>{
            frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),18,18);
            categories.Width=frame.ActualWidth<670?151:178;
            if(frame.ActualHeight<462)pinnedSection.Visibility=Visibility.Collapsed;
        };
        return new Border{Child=frame,BorderBrush=Ink("#514C69"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(19)};
    }
    void PinnedTiles(){
        favoritesRow.Children.Clear();
        foreach(var app in pins.Take(6)){
            var tile=Command("",app.Name,()=>Open(app));Flat(tile);tile.Padding=new Thickness(0);
            tile.Height=72;tile.Width=79;tile.Margin=new Thickness(0);
            var stack=new StackPanel{Width=75};
            var picture=Picture(app,32);picture.HorizontalAlignment=HorizontalAlignment.Center;stack.Children.Add(picture);
            var label=Caption(app.Name,12,"#DEDEEB");label.TextAlignment=TextAlignment.Center;label.Margin=new Thickness(0,7,0,0);
            stack.Children.Add(label);tile.Content=stack;favoritesRow.Children.Add(tile);
        }
    }
    void SetupSearch(){
        var heading=Caption("Pinned",14,Text,true);heading.Margin=new Thickness(9,0,0,3);pinnedSection.Children.Add(heading);
        pinnedSection.Margin=new Thickness(18,0,14,10);
        favoritesRow.HorizontalAlignment=HorizontalAlignment.Left;
        pinnedSection.Children.Add(new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Left,Child=favoritesRow});
        Place(searchBody,pinnedSection,Dock.Top);
        resultTitle.Margin=new Thickness(28,1,24,5);Place(searchBody,resultTitle,Dock.Top);
        note.Margin=new Thickness(28,9,19,11);note.Foreground=Ink("#A7AAC1");Place(searchBody,note,Dock.Bottom);
        scroll.Content=rows;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        scroll.Margin=new Thickness(18,0,14,0);searchBody.Children.Add(scroll);
        center.Content=searchBody;
    }
    void ResultHeading(){
        bool blank=query.Text.Trim().Length==0;
        bool pinned=blank && scope==0 && pins.Count!=0 && menu.Height>=462;
        pinnedSection.Visibility=pinned?Visibility.Visible:Visibility.Collapsed;
        if(pinned)PinnedTiles();
        resultTitle.Text=scope==0?(blank?"All apps":"Search results"):filters[scope];
    }
}
