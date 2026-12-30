using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Globalization;

partial class AeroDock {
    const string Paper="#1A1C26", Rail="#151621", Line="#30313F", Text="#F2F1FA", Muted="#B1B3C7", Violet="#C6B6FF";
    static Color Hue(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static LinearGradientBrush Fade(string a,string b,double angle=90){return new LinearGradientBrush(Hue(a),Hue(b),angle);}
    static void Shape(DrawingContext dc,Brush color,string data){dc.DrawGeometry(color,null,Geometry.Parse(data));}
    static DrawingImage Art(double w,double h,Action<DrawingContext> draw){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));draw(dc);
        }
        var image=new DrawingImage(group);image.Freeze();return image;
    }
    static Image Picture(ImageSource source,double width,double height){
        return new Image{Source=source,Width=width,Height=height,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
    }
    static readonly DrawingImage Emblem=Art(40,40,dc=>{
        Shape(dc,Fade("#FED5AB","#ED86C8",60),"M3 26 L16 6 Q18 3 21 7 L25 14 19 22 15 17 9 26Z");
        Shape(dc,Fade("#DAD0FF","#846CF9",70),"M3 31 L14 18 20 24 28 11 38 30 Q39 33 36 33 H5 Q2 33 3 31Z");
        Shape(dc,Ink("#F6E6FF"),"M3 31 L14 18 20 24 28 11 21 29 14 23Z");
    });
    static readonly DrawingImage Alpine=Art(224,252,dc=>{
        var sky=Fade(Rail,"#F2A09D");
        sky.GradientStops.Add(new GradientStop(Hue("#211E3B"),.26));
        sky.GradientStops.Add(new GradientStop(Hue("#6253A7"),.52));
        sky.GradientStops.Add(new GradientStop(Hue("#D28BC2"),.69));
        sky.GradientStops.Add(new GradientStop(Hue("#FCAF98"),.77));
        dc.DrawRectangle(sky,null,new Rect(0,0,224,252));
        var glow=new RadialGradientBrush(Hue("#9DFFB999"),Hue("#00FF9C8D"));
        dc.DrawEllipse(glow,null,new Point(144,151),80,74);
        var r=new Random(338);
        for(int i=0;i<82;i++){
            double x=r.Next(4,220),y=r.Next(51,152),rad=r.NextDouble()*.76+.15;
            dc.DrawEllipse(Shade((byte)r.Next(65,211)),null,new Point(x,y),rad,rad);
        }
        Shape(dc,Fade("#00FFFFFF","#DDFDF0FF",150),"M31 118 L83 95 34 118Z M170 99 L203 84 172 99Z");
        Shape(dc,Ink("#EFF2FF"),"M69 115 L70 119 74 120 70 121 69 125 68 121 64 120 68 119Z M177 112 L178 115 181 116 178 117 177 120 176 117 173 116 176 115Z");
        dc.DrawEllipse(Fade("#FFF3D3","#FFC1B4"),null,new Point(144,151),18,18);
        Shape(dc,Ink("#C18AC6"),"M0 176L31 151 52 162 82 144 99 157 106 154 128 166 150 155 155 156 175 142 202 165 224 151 V218H0Z");
        Shape(dc,Fade("#896ABC","#CF8EB6"),"M0 132L15 147 19 145 52 169 72 157 84 167 94 164 109 176 130 167 139 169 150 166 172 175 224 149 V210H0Z");
        Shape(dc,Fade("#594691","#9973C1"),"M0 154L24 161 51 176 83 182 96 177 111 184 144 176 168 160 174 162 201 140 211 143 224 133 V211H0Z");
        Shape(dc,Fade("#FFC3BA","#6F61BB"),"M0 187H224V252H0Z");
        for(int i=0;i<78;i++){
            double y=r.Next(187,238),w=r.NextDouble()*(y-181)*.48;
            dc.DrawRectangle(Shade((byte)r.Next(20,125)),null,new Rect(141+r.Next(-9,10)-w*.5,y,w,.8));
        }
        Shape(dc,Fade("#594493","#443B82"),"M0 145Q18 160 45 169L74 185 101 191 0 193Z M224 158L208 161 187 177 164 183 151 190 224 191Z");
        Shape(dc,Ink("#302D62"),"M0 173L32 182 54 193 93 200 118 204 0 205Z M224 171L188 182 176 190 153 195 224 196Z");
        Shape(dc,Ink("#211F47"),"M0 186L18 193 42 199 63 210 91 215 103 219 0 224Z M224 181 L202 192 181 200 159 205 135 209 224 212Z");
        Action<double,double,double,Brush> pine=(x,y,h,brush)=>{
            dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new ScaleTransform(h/50,h/50));
            Shape(dc,brush,"M0 -50 L-4 -35 -2 -36 -7 -26 -4 -27 -10 -14 -6 -16 -12 -4 -1 -7 -1 0 1 0 1 -7 12 -4 6 -16 10 -14 4 -27 7 -26 2 -36 4 -35Z");
            dc.Pop();dc.Pop();
        };
        for(int i=0;i<85;i++){double x=r.Next(1,67);pine(x,194+x*.25,r.Next(4,21),Ink("#302D62"));}
        for(int i=0;i<66;i++){double x=r.Next(174,223);pine(x,199-(x-174)*.31,r.Next(5,23),Ink("#211F47"));}
        Shape(dc,Ink("#15182F"),"M0 206 Q43 207 87 228 L114 234 152 230 190 219 224 212V252H0Z");
        for(int i=0;i<39;i++){double x=r.Next(4,86);pine(x,219+x*.22,r.Next(7,22)+Math.Max(0,36-x)*.7,Ink("#15182F"));}
        for(int i=0;i<30;i++){double x=r.Next(143,218);pine(x,237-(x-143)*.24,r.Next(13,34),Ink("#15182F"));}
        pine(19,219,73,Ink("#10132A"));pine(35,224,51,Ink("#10132A"));pine(202,234,61,Ink("#10132A"));pine(214,221,50,Ink("#10132A"));
        Shape(dc,Ink("#10132A"),"M0 217L48 223 99 240 131 243 171 233 224 217V252H0Z");
    });
    static readonly Dictionary<string,DrawingImage> pictures=new Dictionary<string,DrawingImage>();
    static DrawingImage FileArt(bool folder,string name){
        string key=folder?"folder":Path.GetExtension(name).ToLowerInvariant();
        string color="#A4B5DB",light="#E3EAFF";
        if(folder){color="#F1A45F";light="#FFE1A0";}
        else if(new[]{".xlsx",".csv",".xls",".tsv"}.Contains(key)){color="#57B9A1";light="#9BE1C0";}
        else if(new[]{".pdf",".pptx",".ppt"}.Contains(key)){color="#F08087";light="#FFC5BD";}
        else if(new[]{".zip",".rar",".7z",".gz"}.Contains(key)){color="#E7AC5B";light="#FFE7A0";}
        else if(new[]{".docx",".doc",".rtf",".md"}.Contains(key)){color="#729FEF";light="#BBD9FF";}
        else if(new[]{".cs",".js",".py",".ps1",".html",".json",".xml"}.Contains(key)){color="#A081ED";light="#D4BEFF";}
        string id=color;DrawingImage image;
        if(pictures.TryGetValue(id,out image))return image;
        image=Art(28,26,dc=>{
            if(folder){
                Shape(dc,Fade("#E38F50","#DC8438"),"M1 6Q1 3 4 3H11L14 6H24Q27 6 27 9V20Q27 23 24 23H4Q1 23 1 20Z");
                Shape(dc,Ink("#FFF2CC"),"M3 8H25V13H3Z");
                Shape(dc,Fade(light,color,76),"M1 11Q1 9 3 9H25Q27 9 27 11V20Q27 23 24 23H4Q1 23 1 20Z");
            }else{
                Shape(dc,Fade(light,color,72),"M5 4Q5 1 8 1H17L23 7V22Q23 25 20 25H8Q5 25 5 22Z");
                Shape(dc,Ink("#DFFFFFFF"),"M16 1L23 8H18Q16 8 16 6Z");
                Shape(dc,Ink("#73232647"),"M9 12H19V13.5H9Z M9 15.5H19V17H9Z M9 19H15V20.5H9Z");
            }
        });pictures[id]=image;return image;
    }
    static TextBlock Glyph(string code,int width=16,string color=Muted){
        var t=Symbol(code,width);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.Foreground=Ink(color);return t;
    }
    static TextBlock Caption(string title,double size=13,string color=Muted,bool strong=false){
        var text=Label(title,size);text.Foreground=Ink(color);if(strong)text.FontWeight=FontWeights.SemiBold;return text;
    }
    static StackPanel Lineup(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
    static void Flat(Button b,bool active=false,bool primary=false){
        Brush bg=primary?Ink(Violet):active?Ink("#383452"):Brushes.Transparent;
        b.Background=bg;b.Height=32;b.Padding=new Thickness(8,0,8,0);b.Margin=new Thickness(0);
        b.MouseEnter+=(s,e)=>b.Background=primary?Ink("#DACFFF"):active?Ink("#474163"):Ink("#30313F");
        b.MouseLeave+=(s,e)=>b.Background=bg;
    }
    static Button Tool(string icon,string name,Action action,string title="",bool arrow=false,bool main=false){
        var b=Command("",name,action);Flat(b,false,main);var row=Lineup();
        string fg=main?"#241B3F":"#D0D1E2";
        if(icon!="")row.Children.Add(Glyph(icon,16,fg));
        if(title!=""){
            var t=Caption(title,13,fg,true);t.Margin=new Thickness(icon==""?0:8,0,0,0);row.Children.Add(t);
        }
        if(arrow){var t=Glyph("\uE70D",10,fg);t.Margin=new Thickness(7,0,0,0);row.Children.Add(t);}
        b.Content=row;ToolTipService.SetInitialShowDelay(b,320);
        return b;
    }
    static Border Divider(){return new Border{Width=1,Height=17,Background=Ink("#393A49"),Margin=new Thickness(9,0,9,0)};}
    static Border FieldFrame(UIElement ui){
        return new Border{Child=ui,Background=Ink("#242633"),BorderBrush=Ink("#323440"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(9),Height=36};
    }
    static MenuItem MenuAction(ItemsControl menu,string title,Action run,string glyph="",string hint=""){
        var option=new MenuItem{Header=title,InputGestureText=hint};
        if(glyph!="")option.Icon=Glyph(glyph,14,Violet);
        option.Click+=(s,e)=>run();menu.Items.Add(option);return option;
    }
    static void PopupAt(Button b,ContextMenu menu){
        menu.Placement=PlacementMode.Bottom;menu.PlacementTarget=b;menu.VerticalOffset=5;menu.IsOpen=true;
    }
    void LoadTheme(){
        Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='ScrollBar'>
  <Setter Property='Width' Value='9'/><Setter Property='MinHeight' Value='16'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='ScrollBar'>
    <Grid Background='Transparent'>
     <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='{TemplateBinding Orientation}'>
      <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
      <Track.Thumb><Thumb Background='#484959'><Thumb.Template><ControlTemplate TargetType='Thumb'>
       <Border x:Name='Grip' Background='{TemplateBinding Background}' Margin='2' CornerRadius='3'/>
       <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#928CA8'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
      <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
     </Track>
    </Grid>
    <ControlTemplate.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/></Trigger></ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
  <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='9'/><Setter Property='MinHeight' Value='0'/></Trigger></Style.Triggers>
 </Style>
 <Style TargetType='ContextMenu'>
  <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/><Setter Property='FontSize' Value='13'/>
  <Setter Property='Foreground' Value='#EEEEFA'/><Setter Property='Background' Value='#252734'/>
  <Setter Property='BorderThickness' Value='1'/><Setter Property='BorderBrush' Value='#414354'/>
  <Setter Property='HasDropShadow' Value='True'/><Setter Property='MaxHeight' Value='620'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='ContextMenu'>
    <Border CornerRadius='10' BorderThickness='1' BorderBrush='#424354' Background='#242531' Padding='5'>
     <ScrollViewer CanContentScroll='False' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
      <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/>
     </ScrollViewer>
    </Border>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='MenuItem'>
  <Setter Property='Foreground' Value='#EEEFFA'/><Setter Property='Background' Value='Transparent'/>
  <Setter Property='MinHeight' Value='31'/><Setter Property='MinWidth' Value='164'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='MenuItem'>
    <Border x:Name='Entry' CornerRadius='5' Padding='6,4' Background='Transparent'>
     <Grid>
      <Grid.ColumnDefinitions><ColumnDefinition Width='24'/><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
      <ContentPresenter x:Name='Picture' ContentSource='Icon' HorizontalAlignment='Center' VerticalAlignment='Center'/>
      <TextBlock x:Name='Check' Visibility='Collapsed' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='#C9BDFF' Text='✓'/>
      <ContentPresenter ContentSource='Header' Grid.Column='1' Margin='5,0,10,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
      <TextBlock x:Name='Key' Grid.Column='2' Margin='9,0,5,0' Foreground='#ACAFC6' VerticalAlignment='Center' Text='{TemplateBinding InputGestureText}' FontSize='12'/>
      <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Right' IsOpen='{Binding IsSubmenuOpen,RelativeSource={RelativeSource TemplatedParent}}' Focusable='False'>
       <Border Padding='5' CornerRadius='10' BorderThickness='1' BorderBrush='#424354' Background='#242531'>
        <ScrollViewer MaxHeight='520' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
       </Border>
      </Popup>
     </Grid>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='HasItems' Value='True'><Setter TargetName='Key' Property='Text' Value='›'/></Trigger>
     <Trigger Property='IsChecked' Value='True'><Setter TargetName='Picture' Property='Visibility' Value='Collapsed'/><Setter TargetName='Check' Property='Visibility' Value='Visible'/></Trigger>
     <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Entry' Property='Background' Value='#423C60'/></Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.46'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style TargetType='DataGridCell'>
  <Setter Property='BorderThickness' Value='0'/><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#EAEAF4'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='DataGridCell'><Border Background='Transparent'><ContentPresenter VerticalAlignment='Center'/></Border></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='DataGridRow'>
  <Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0,0,0,1'/><Setter Property='BorderBrush' Value='#242631'/>
  <Style.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#252735'/></Trigger>
   <Trigger Property='IsSelected' Value='True'><Setter Property='Background' Value='#393652'/><Setter Property='BorderBrush' Value='#524972'/></Trigger>
  </Style.Triggers>
 </Style>
</ResourceDictionary>"));
    }
    sealed partial class Browser {
        StackPanel windowActions;
        internal void WindowLayout(){
            FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            UseLayoutRounding=true;SnapsToDevicePixels=true;Icon=Emblem;Background=Ink(Rail);
            WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=48,GlassFrameThickness=new Thickness(0),
                CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
            var shell=new Grid{Background=Ink(Rail)};Content=shell;shell.Children.Add(layout);
            windowActions=Lineup();windowActions.HorizontalAlignment=HorizontalAlignment.Right;windowActions.VerticalAlignment=VerticalAlignment.Top;
            windowActions.Height=50;windowActions.Margin=new Thickness(0,0,4,0);shell.Children.Add(windowActions);
            WindowChrome.SetIsHitTestVisibleInChrome(windowActions,true);
            var transfer=TransferQueue.ButtonFor(this);Flat(transfer);windowActions.Children.Add(transfer);
            split=Tool("\uE89F","Toggle split view   F3",ToggleSplit);windowActions.Children.Add(split);
            windowActions.Children.Add(Divider());
            var splitLine=Lineup();
            var symbol=new Border{Width=17,Height=14,BorderThickness=new Thickness(1.3),BorderBrush=Ink("#DADBEA"),CornerRadius=new CornerRadius(2)};
            symbol.Child=new Border{Width=1,Background=Ink("#DADBEA")};splitLine.Children.Add(symbol);
            var splitCaption=Caption("Split",13,"#DADBEA",true);splitCaption.Margin=new Thickness(8,0,0,0);
            splitLine.Children.Add(splitCaption);split.Content=splitLine;
            SizeChanged+=(s,e)=>splitCaption.Visibility=ActualWidth<1020?Visibility.Collapsed:Visibility.Visible;
            Action<string,string,Action> caption=(glyph,title,action)=>{
                var btn=Tool(glyph,title,action);btn.Width=40;btn.Content=Glyph(glyph,12,"#D2D1DE");
                if(title=="Close")btn.MouseEnter+=(s,e)=>btn.Background=Ink("#B63D56");
                windowActions.Children.Add(btn);
            };
            caption("\uE921","Minimize",()=>SystemCommands.MinimizeWindow(this));
            caption("\uE922","Maximize or restore",()=>{if(WindowState==WindowState.Normal)SystemCommands.MaximizeWindow(this);else SystemCommands.RestoreWindow(this);});
            caption("\uE8BB","Close",()=>Close());
            StateChanged+=(s,e)=>{
                bool max=WindowState==WindowState.Maximized;
                shell.Margin=new Thickness(max?7:0);
                ((Button)windowActions.Children[4]).Content=Glyph(max?"\uE923":"\uE922",12,"#D2D1DE");
            };
            windowActions.SizeChanged+=(s,e)=>{if(LeftPane!=null)ActivatePane(Active);};
        }
        internal double ActionSpace{get{return Math.Max(208,windowActions.ActualWidth+8);}}
    }
    sealed partial class Pane {
        FrameworkElement rail,landscape;
        DockPanel tabline;
        Button compactHome,previewButton,infoButton,sortButton,newButton;
        Border findBox,pathFrame;
        Button plusTab,tabPicker;
        FrameworkElement navButtons;
        TextBlock searchPrompt;
        StackPanel actions;
        Button[] editTools;
        ScrollViewer tabScroll;
        Button[] layoutsQuick;
        void MountSidebar(DockPanel body){
            var background=new Grid{Background=Ink(Rail),Width=222};rail=background;
            background.ClipToBounds=true;
            var scene=Picture(Alpine,232,250);scene.Margin=new Thickness(-5,0,-5,0);scene.Stretch=Stretch.Fill;scene.VerticalAlignment=VerticalAlignment.Bottom;scene.IsHitTestVisible=false;
            background.Children.Add(scene);landscape=scene;
            background.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Right,Width=1,Background=Ink("#373446")});
            var stack=new DockPanel{Margin=new Thickness(14,0,14,0)};background.Children.Add(stack);
            var brand=Lineup();brand.Height=53;brand.Margin=new Thickness(8,0,0,4);
            brand.Children.Add(Picture(Emblem,30,30));var title=Caption("AeroFiles",18,Text,true);title.Margin=new Thickness(9,0,0,1);
            brand.Children.Add(title);Place(stack,brand,Dock.Top);
            side.VerticalAlignment=VerticalAlignment.Top;
            sidebar=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            stack.Children.Add(sidebar);Place(body,background,Dock.Left);
            background.SizeChanged+=(s,e)=>SpaceForArt();
        }
        void SpaceForArt(){
            if(rail==null || rail.ActualHeight<=0)return;
            double room=rail.ActualHeight-65-side.DesiredSize.Height;
            double bottom=Math.Max(14,Math.Min(118,room));
            sidebar.Margin=new Thickness(0,0,0,bottom);
            landscape.Opacity=Math.Max(.08,Math.Min(1,room/94));
        }
        static FrameworkElement LibraryIcon(string title,double width){
            string a,b;
            switch(title){
                case "Desktop":a="#B2E4FF";b="#6B95EB";break;
                case "Documents":a="#DFCCFF";b="#9D78ED";break;
                case "Downloads":a="#ABF1E6";b="#4CB4A5";break;
                case "Pictures":a="#FFD0E1";b="#DE7AB1";break;
                case "Music":a="#FFE0B8";b="#E98B61";break;
                default:a="#C7CCFF";b="#8880EA";break;
            }
            string key="library."+title;DrawingImage icon;
            if(!pictures.TryGetValue(key,out icon)){
                icon=Art(54,47,dc=>{
                    Shape(dc,Fade(b,a),"M2 10Q2 5 7 5H20L26 10H47Q52 10 52 15V37H2Z");
                    Shape(dc,Ink("#E1E4F5FF"),"M5 17L49 13V25H5Z");
                    Shape(dc,Fade(a,b,75),"M1 21Q1 17 6 17H48Q53 17 53 21L52 38Q52 43 47 43H7Q2 43 2 38Z");
                    Shape(dc,Shade(98),"M1 21Q1 17 6 17H48Q53 17 53 21Q52 18 48 18H6Q2 18 1 21Z");
                });pictures[key]=icon;
            }
            var item=new Grid{Width=width,Height=width*.87};item.Children.Add(Picture(icon,width,width*.87));
            var sign=Glyph(FolderGlyph(title),Math.Max(12,(int)(width*.31)),"#A51F1839");
            sign.Margin=new Thickness(0,width*.25,0,0);item.Children.Add(sign);return item;
        }
        static string FolderGlyph(string name){
            switch(name){
                case "Home":return "\uE80F";case "Downloads":return "\uE896";case "Desktop":return "\uE7F4";
                case "Pictures":return "\uE91B";case "Videos":return "\uE8B2";case "Music":return "\uE8D6";
                case "Documents":return "\uE8A5";case "This PC":return "\uE7F8";case "Recycle Bin":return "\uE74D";
                default:return "\uE8B7";
            }
        }
        Button RailItem(string name,string path,string icon,string tint,Action run,bool current){
            var b=Command("",path,run);Flat(b,current);b.Height=36;b.Margin=new Thickness(0,1,0,1);
            b.Padding=new Thickness(0);var row=Lineup();row.Width=156;
            var mark=Glyph(icon,16,current?Violet:tint);mark.Width=20;row.Children.Add(mark);
            var text=Caption(name,14,current?"#ECE7FF":"#D8D9E7",current);text.MaxWidth=124;text.Margin=new Thickness(12,0,0,0);row.Children.Add(text);
            b.Content=row;side.Children.Add(b);return b;
        }
        void GroupTitle(string text,bool plus=false){
            var section=new DockPanel{Height=33,Margin=new Thickness(11,13,6,1)};
            if(plus){
                var add=Tool("\uE710","Add a Quick Access folder",()=>EditFavorite(null));add.Content=Glyph("\uE710",13);add.Height=26;
                Place(section,add,Dock.Right);
            }
            section.Children.Add(Caption(text,12,"#9799B3",true));side.Children.Add(section);
        }
        void DrawSide(){
            side.Children.Clear();
            RailItem("This PC","View folders and drives in AeroFiles",FolderGlyph("This PC"),"#BFAEF6",OpenPc,InPc);
            RailItem("Recycle Bin","View deleted items in AeroFiles",FolderGlyph("Recycle Bin"),"#BFAEF6",OpenBin,InBin);
            if(favorites==null)favorites=ReadFavorites();
            GroupTitle("Quick access",true);
            var colors=new Dictionary<string,string>{{"Home","#C2AEFF"},{"Desktop","#8EBFFF"},{"Downloads","#86D8C7"},{"Pictures","#EEAACE"},{"Videos","#B6A7F2"},{"Documents","#9FBFFB"},{"Music","#FBB99E"}};
            foreach(var favorite in favorites){
                var item=favorite;
                var b=RailItem(item.Name,item.Target,FolderGlyph(item.Name),colors.ContainsKey(item.Name)?colors[item.Name]:"#F0C696",()=>Visit(item.Target),Current!=null && pathsEqual.Equals(Current.Path,item.Target));
                FavoriteMenu(b,item);
            }
            if(cloudRoots.Length>0){
                GroupTitle("Cloud");
                foreach(var path in cloudRoots)RailItem(FolderTitle(path),path,"\uE753","#9BBBE6",()=>Visit(path),Current!=null && Current.Path==path);
            }
            if(storage.Count>0)GroupTitle("Drives");
            foreach(var pair in storage){
                string path=pair.Key;var data=pair.Value;
                string label=(String.IsNullOrEmpty(data.Item1)?"Local disk":data.Item1)+" ("+path.Substring(0,2)+")";
                var b=RailItem(label,path,"\uEDA2","#B5B7D0",()=>Visit(path),Current!=null && Current.Path==path);
                if(data.Item3<=0)continue;
                var group=new StackPanel();var name=(StackPanel)b.Content;b.Content=null;group.Children.Add(name);
                double used=Math.Max(0,Math.Min(1,1-data.Item2/(double)data.Item3));
                var bar=new Grid{Height=3,Width=122,Margin=new Thickness(32,6,2,0),Background=Ink("#393954")};
                bar.Children.Add(new Border{Width=122*used,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2),
                    Background=used>.9?(Brush)Ink("#FF898D"):Fade("#8678F1","#D8ACFF",0)});
                group.Children.Add(bar);b.Height=44;b.Content=group;b.ToolTip=path+"   "+Amount(data.Item2)+" free of "+Amount(data.Item3);
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(SpaceForArt));
        }

        void TopLine(DockPanel body){
            tabline=new DockPanel{Height=50,Background=Ink(Rail),LastChildFill=true};
            Place(body,new Border{Child=tabline,Background=Ink(Rail)},Dock.Top);
            compactHome=Tool("\uE80F","Home and locations",()=>Visit(Home));compactHome.Visibility=Visibility.Collapsed;
            compactHome.Margin=new Thickness(7,0,2,0);WindowChrome.SetIsHitTestVisibleInChrome(compactHome,true);
            var menu=new ContextMenu();compactHome.ContextMenu=menu;
            menu.Opened+=(s,e)=>{
                menu.Items.Clear();MenuAction(menu,"This PC",OpenPc);MenuAction(menu,"Recycle Bin",OpenBin);
                menu.Items.Add(new Separator());
                foreach(var f in favorites)MenuAction(menu,f.Name,()=>Visit(f.Target));
                foreach(var pair in storage)MenuAction(menu,pair.Key,()=>Visit(pair.Key));
                MenuAction(menu,"Add folder…",()=>EditFavorite(null));
            };
            Place(tabline,compactHome,Dock.Left);
            plusTab=Tool("\uE710","New tab   Ctrl+T",()=>NewPage(Home));plusTab.Content=Glyph("\uE710",14);
            WindowChrome.SetIsHitTestVisibleInChrome(plusTab,true);
            var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left};
            tabPicker=Tool("\uE70D","Switch tabs",()=>{
                var m=new ContextMenu();
                foreach(var p in pages){
                    var page=p;var option=MenuAction(m,Special(page.Path)?page.Path:page.Path==Home?"Home":page.Path,()=>Switch(page));
                    option.IsChecked=page==Current;
                }
                m.Items.Add(new Separator());MenuAction(m,"Close tab",()=>ClosePage(Current),"","Ctrl+W");
                MenuAction(m,"Reopen closed tab",RestoreTab,"","Ctrl+Shift+T");PopupAt(tabPicker,m);
            });
            WindowChrome.SetIsHitTestVisibleInChrome(tabPicker,true);
            tabline.SizeChanged+=(s,e)=>KeepTabsVisible();
            tabScroll=new ScrollViewer{Content=tabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,5,0)};
            tabScroll.PreviewMouseWheel+=(s,e)=>{tabScroll.ScrollToHorizontalOffset(tabScroll.HorizontalOffset-e.Delta);e.Handled=true;};
            WindowChrome.SetIsHitTestVisibleInChrome(tabScroll,true);strip.Children.Add(tabScroll);strip.Children.Add(tabPicker);strip.Children.Add(plusTab);tabline.Children.Add(strip);
        }
        void KeepTabsVisible(){
            if(tabScroll==null)return;
            double room=tabline.ActualWidth-(compactHome.Visibility==Visibility.Visible?90:46);
            bool narrow=room<156;
            bool pick=narrow || tabs.DesiredSize.Width>room;
            tabPicker.Visibility=pick?Visibility.Visible:Visibility.Collapsed;
            if(narrow && Current!=null){
                var name=Current.Path==Home?"Home":Current.Path.Length==3?Current.Path:Path.GetFileName(Current.Path);
                var content=Lineup();var label=Caption(name,12,Text,true);label.MaxWidth=Math.Max(24,room-27);
                content.Children.Add(label);content.Children.Add(Glyph("\uE70D",11));tabPicker.Content=content;
                var proxy=new Button();TabOptions(proxy,Current);tabPicker.ContextMenu=proxy.ContextMenu;
            }else if(pick){tabPicker.Content=Glyph("\uE70D",12);tabPicker.ContextMenu=null;}
            tabScroll.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
            tabScroll.MaxWidth=Math.Max(40,room-(pick?32:0));
            if(Current==null)return;
            int i=pages.IndexOf(Current);
            if(i>=0 && i<tabs.Children.Count)((FrameworkElement)tabs.Children[i]).BringIntoView();
        }
        void DrawTabs(){
            tabs.Children.Clear();
            foreach(var p in pages){
                var page=p;
                bool focus=page==Current;
                var tab=new DockPanel{Height=34};
                var close=Tool("\uE8BB","Close tab   Ctrl+W",()=>ClosePage(page));
                close.Content=Glyph("\uE8BB",10,focus?Text:Muted);close.Width=25;close.Height=25;close.Padding=new Thickness(0);
                close.Margin=new Thickness(0,0,4,0);Place(tab,close,Dock.Right);
                var b=Command("",page.Path,()=>Switch(page));Flat(b);b.Padding=new Thickness(8,0,10,0);
                var line=Lineup();string title=page.Term.Length>0?"Search results":page.Path==Home?"Home":page.Path.Length==3?page.Path:Path.GetFileName(page.Path);
                line.Children.Add(Glyph(page.Term.Length>0?"\uE721":page.Path==Home || Special(page.Path)?FolderGlyph(title):"\uE8B7",15,focus?Violet:Muted));
                var t=Caption(title,13,focus?Text:Muted,focus);t.Margin=new Thickness(9,0,0,0);
                t.MinWidth=host.RightPane==null?72:35;t.MaxWidth=host.RightPane==null?142:82;
                line.Children.Add(t);b.Content=line;TabOptions(b,page);tab.Children.Add(b);
                var bg=new Border{Child=tab,CornerRadius=new CornerRadius(8),Padding=new Thickness(3,0,0,0),Margin=new Thickness(0,0,4,0),
                    Background=focus?Ink("#30313F"):Brushes.Transparent};
                tabs.Children.Add(bg);if(focus)Dispatcher.BeginInvoke(new Action(()=>bg.BringIntoView()));
            }
            tabs.Measure(new Size(Double.PositiveInfinity,36));KeepTabsVisible();
            back.IsEnabled=Current.Back.Count>0;next.IsEnabled=Current.Forward.Count>0;
        }
        Border NavLine(out TextBlock prompt){
            var nav=new DockPanel{Margin=new Thickness(14,13,18,4)};
            var arrows=new DockPanel();navButtons=arrows;Place(nav,arrows,Dock.Left);
            Place(arrows,back=Tool("\uE72B","Back   Alt+Left",()=>History(false)),Dock.Left);
            Place(arrows,next=Tool("\uE72A","Forward   Alt+Right",()=>History(true)),Dock.Left);
            Place(arrows,Tool("\uE74A","Parent folder   Alt+Up",Up),Dock.Left);
            Place(arrows,Tool("\uE72C","Refresh   F5",()=>LoadRows()),Dock.Left);
            var input=new DockPanel();var glass=Glyph("\uE721",15);
            glass.Margin=new Thickness(12,0,3,0);Place(input,glass,Dock.Left);
            filterControl=SearchOptions();Flat(filterControl);filterControl.Content=Glyph("\uE71C",15,Violet);
            Place(input,filterControl,Dock.Right);
            var find=new Grid();search.Width=Double.NaN;search.Padding=new Thickness(7,0,0,0);search.Margin=new Thickness(0);
            search.Background=Brushes.Transparent;find.Children.Add(search);
            prompt=searchPrompt=Caption("Search files",13,"#A9ACBE");prompt.Margin=new Thickness(8,0,0,0);
            prompt.IsHitTestVisible=false;find.Children.Add(prompt);input.Children.Add(find);
            findBox=FieldFrame(input);findBox.Margin=new Thickness(10,0,0,0);findBox.Width=212;
            Place(nav,findBox,Dock.Right);
            findBox.PreviewMouseDown+=(s,e)=>{if(!filterControl.IsMouseOver)search.Focus();};
            search.GotKeyboardFocus+=(s,e)=>{findBox.BorderBrush=Ink(Violet);Responsive();};
            search.LostKeyboardFocus+=(s,e)=>{findBox.BorderBrush=Ink("#323440");Responsive();};
            var path=pathFrame=FieldFrame(NavigationBar());path.Margin=new Thickness(9,0,0,0);nav.Children.Add(path);
            return new Border{Child=nav};
        }
        StackPanel blank;
        void BlankView(Grid views){
            blank=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
                IsHitTestVisible=false,Visibility=Visibility.Collapsed,Margin=new Thickness(0,0,0,44)};
            views.Children.Add(blank);
        }
        void EmptyMessage(string message,string hint,string glyph){
            blank.Children.Clear();
            blank.Children.Add(Glyph(glyph,34,Violet));
            var label=Caption(message,16,Text,true);label.HorizontalAlignment=HorizontalAlignment.Center;
            label.Margin=new Thickness(0,14,0,5);blank.Children.Add(label);var line=Caption(hint);
            line.HorizontalAlignment=HorizontalAlignment.Center;blank.Children.Add(line);blank.Visibility=Visibility.Visible;
        }
        void More(Button button){
            var m=new ContextMenu();int n=Selection.Count;
            if(n>0){
                if(n==1)MenuAction(m,"Quick preview",PreviewFile,"\uE890","Space");
                if(n==1 && IsPicture(One)){
                    var picture=One;
                    MenuAction(m,BackgroundAction,()=>SetBackground(picture),"\uE91B").IsEnabled=!settingBackground;
                }
                MenuAction(m,"Cut",()=>Copy(true),"\uE8C6","Ctrl+X");
                MenuAction(m,"Copy",()=>Copy(false),"\uE8C8","Ctrl+C");
                MenuAction(m,n>1?"Bulk rename…":"Rename",()=>Edit(false),"\uE8AC","F2");
                MenuAction(m,"Delete…",Delete,"\uE74D","Del");
                MenuAction(m,"Compress to ZIP…",Compress);
                if(n==1 && Zip(One))MenuAction(m,"Extract ZIP…",Extract);
                if(n==1 && One.Folder)MenuAction(m,"Pin to Quick Access",()=>PinFolder(One.Full));
                if(n==1)MenuAction(m,"Properties",()=>ShellDetails(false),"","Alt+Enter");
                m.Items.Add(new Separator());
            }
            MenuAction(m,"Paste",Paste,"\uE77F","Ctrl+V");
            MenuAction(m,"Undo",()=>TransferQueue.History(false),"\uE7A7","Ctrl+Z");
            MenuAction(m,"Redo",()=>TransferQueue.History(true),"\uE7A6","Ctrl+Y");
            m.Items.Add(new Separator());
            MenuAction(m,"Details pane",ShowInformation,"\uE946","Alt+Shift+D");
            MenuAction(m,"Copy folder path",()=>CopyFolderPath(Current.Path),"\uE71B");
            MenuAction(m,"Open in Windows Explorer",Explorer,"\uE8B7");
            MenuAction(m,"Windows actions…",NativeSelection,"","Shift+F10");PopupAt(button,m);
        }
        void ContextActions(ContextMenu menu){
            var open=MenuAction(menu,"Open",Launch,"\uE8E5","Enter");
            var tab=MenuAction(menu,"Open in new tab",()=>{if(One!=null && One.Folder)NewPage(One.Full);},"\uE78B");
            var quick=MenuAction(menu,"Quick preview",PreviewFile,"\uE890","Space");
            Row picture=null;
            var background=MenuAction(menu,BackgroundAction,()=>SetBackground(picture),"\uE91B");
            background.ToolTip="Apply this picture to all monitors";
            var pin=MenuAction(menu,"Pin to Quick Access",()=>{if(One!=null && One.Folder)PinFolder(One.Full);},"\uE718");
            var reveal=MenuAction(menu,"Show containing folder",()=>{
                var paths=Selected();
                if(paths.Length==0)return;
                if(paths.Any(p=>!pathsEqual.Equals(Path.GetDirectoryName(p),Path.GetDirectoryName(paths[0])))){
                    status.Text="Choose items from one folder.";return;
                }
                ((AeroDock)Application.Current).RevealItems(paths);
            },"\uE8B7");
            var folder=MenuAction(menu,"New folder",()=>Edit(true),"\uE8B7","Ctrl+Shift+N");
            var create=MenuAction(menu,"New text document",NewTextDocument,"\uE8A5");
            var top=new Separator();menu.Items.Add(top);
            var cut=MenuAction(menu,"Cut",()=>Copy(true),"\uE8C6","Ctrl+X");
            var copy=MenuAction(menu,"Copy",()=>Copy(false),"\uE8C8","Ctrl+C");
            var paste=MenuAction(menu,"Paste",Paste,"\uE77F","Ctrl+V");
            var rename=MenuAction(menu,"Rename",()=>Edit(false),"\uE8AC","F2");
            var remove=MenuAction(menu,"Delete…",Delete,"\uE74D","Del");
            var pack=MenuAction(menu,"Compress to ZIP…",Compress,"\uE7B8");
            var browse=MenuAction(menu,"Browse archive…",()=>BrowseArchive(One),"\uE8B7");
            var unpack=MenuAction(menu,"Extract ZIP…",Extract,"\uE896");
            menu.Items.Add(new Separator());
            var properties=MenuAction(menu,"Properties",()=>ShellDetails(false),"\uE946","Alt+Enter");
            var extra=new MenuItem{Header="More actions",Icon=Glyph("\uE712",14,Violet)};
            menu.Items.Add(extra);
            var with=MenuAction(extra,"Open with…",()=>ShellDetails(true));
            var full=MenuAction(extra,"Copy full path",CopyFullPaths,"","Ctrl+Shift+C");
            var move=MenuAction(extra,"Move to other pane…",()=>SendAcross(true));
            var across=MenuAction(extra,"Copy to other pane…",()=>SendAcross(false));
            var location=MenuAction(extra,"Show containing folder",()=>reveal.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
            MenuAction(extra,"Open in Windows Explorer",Explorer);
            NativeTools(menu,extra);
            menu.Opened+=(s,e)=>{
                int n=Selection.Count;bool single=n==1 && One!=null;
                Visibility yes=Visibility.Visible,no=Visibility.Collapsed;
                open.Visibility=quick.Visibility=properties.Visibility=single?yes:no;
                picture=single && IsPicture(One)?One:null;
                background.Visibility=picture!=null?yes:no;
                background.IsEnabled=!settingBackground;
                tab.Visibility=pin.Visibility=single && One.Folder?yes:no;
                cut.Visibility=copy.Visibility=rename.Visibility=remove.Visibility=pack.Visibility=n>0?yes:no;
                folder.Visibility=create.Visibility=n==0 && !Searching?yes:no;
                top.Visibility=n==0 && Searching || n>1 && !Searching?no:yes;
                paste.IsEnabled=!busy && !Searching;
                folder.IsEnabled=create.IsEnabled=pack.IsEnabled=remove.IsEnabled=rename.IsEnabled=!busy;
                rename.Header=n>1?"Bulk rename…":"Rename";
                browse.Visibility=single && IsArchive(One)?yes:no;
                unpack.Visibility=single && Zip(One)?yes:no;
                reveal.Visibility=Searching && n>0?yes:no;
                location.Visibility=!Searching && n>0?yes:no;
                with.Visibility=single && !One.Folder?yes:no;
                full.Header=n>1?"Copy full paths":"Copy full path";full.Visibility=n>0?yes:no;
                var other=OtherPane;
                move.Visibility=across.Visibility=other!=null && n>0?yes:no;
                move.IsEnabled=across.IsEnabled=!busy && other!=null && other.Current!=null && !other.Searching && !other.SpecialPage && !other.busy;
            };
            PreviewKeyDown+=(s,e)=>{
                if(e.Handled || !Listing.IsKeyboardFocusWithin)return;
                var key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers==ModifierKeys.Alt && key==Key.Enter){e.Handled=true;ShellDetails(false);}
                else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift) && key==Key.C){e.Handled=true;CopyFullPaths();}
            };
        }
        Button bulk,extract;
        Border Toolbar(int number){
            var bar=new DockPanel{Margin=new Thickness(18,8,17,9)};
            SetupViews(bar,number);
            Flat(viewButton);var viewTag=Tool("\uE8FD","View",delegate{},"View",true);var label=viewTag.Content;viewTag.Content=null;viewButton.Content=label;
            infoButton=Tool("\uE946","Details pane   Alt+Shift+D",ShowInformation);
            Place(bar,infoButton,Dock.Right);
            previewButton=Tool("\uE890","Quick preview   Space",PreviewFile,"Preview");Place(bar,previewButton,Dock.Right);
            sortButton=Tool("\uE8CB","Sort by",()=>{
                var m=new ContextMenu();
                foreach(string key in new[]{"","Name","Location","Modified","Bytes"}){
                    var opt=MenuAction(m,key==""?"Default":key=="Location"?"Type or location":key=="Bytes"?"Size":key,()=>SortRows(key,descending));
                    opt.IsChecked=key==orderBy;opt.IsEnabled=!Searching || (key!="Modified" && key!="Bytes");
                }
                m.Items.Add(new Separator());
                MenuAction(m,"Ascending",()=>SortRows(orderBy==""?"Name":orderBy,false)).IsChecked=!descending;
                MenuAction(m,"Descending",()=>SortRows(orderBy==""?"Name":orderBy,true)).IsChecked=descending;
                PopupAt(sortButton,m);
            },"Sort",true);
            Place(bar,sortButton,Dock.Right);
            actions=Lineup();bar.Children.Add(actions);
            newButton=Tool("\uE710","New folder or document",()=>{
                var m=new ContextMenu();
                MenuAction(m,"Folder",()=>Edit(true),"\uE8B7","Ctrl+Shift+N");
                MenuAction(m,"Text document",NewTextDocument,"\uE8A5");PopupAt(newButton,m);
            },"New",true,true);newButton.Padding=new Thickness(12,0,12,0);
            actions.Children.Add(newButton);actions.Children.Add(Divider());
            editTools=new[]{Tool("\uE8C6","Cut   Ctrl+X",()=>Copy(true)),Tool("\uE8C8","Copy   Ctrl+C",()=>Copy(false)),
                Tool("\uE77F","Paste   Ctrl+V",Paste),Tool("\uE8AC","Rename   F2",()=>Edit(false)),Tool("\uE74D","Delete   Del",Delete)};
            foreach(var tool in editTools){tool.Margin=new Thickness(1,0,1,0);actions.Children.Add(tool);}
            Button more=null;more=Tool("\uE712","More actions",()=>More(more));actions.Children.Add(more);
            bulk=Tool("","Rename selected items together   F2",BatchRename,"Bulk rename");
            extract=Tool("","Extract all to a new folder",Extract,"Extract ZIP");
            actions.Children.Add(bulk);actions.Children.Add(extract);
            grid.SelectionChanged+=(s,e)=>AdjustActions();tiles.SelectionChanged+=(s,e)=>AdjustActions();
            AdjustActions();
            return new Border{Child=bar,BorderBrush=Ink(Line),BorderThickness=new Thickness(0,0,0,1)};
        }
        void AdjustActions(){
            if(editTools==null)return;
            int n=Selection.Count;
            foreach(var tool in editTools)tool.IsEnabled=n!=0 || tool==editTools[2];
            previewButton.IsEnabled=n==1;
            bulk.Visibility=n>1 && Available>780?Visibility.Visible:Visibility.Collapsed;
            extract.Visibility=n==1 && Zip(One) && Available>780?Visibility.Visible:Visibility.Collapsed;
        }
        double Available{get{return Math.Max(0,ActualWidth-(rail.Visibility==Visibility.Visible?rail.Width:0));}}
        void Responsive(){
            double width=Available;
            bool typing=width<645 && search.IsKeyboardFocusWithin;
            navButtons.Visibility=typing?Visibility.Collapsed:Visibility.Visible;
            pathFrame.Visibility=typing?Visibility.Collapsed:Visibility.Visible;
            findBox.Width=typing?Math.Max(145,width-45):width<505?78:width<645?149:width<760?179:231;
            searchPrompt.Text=width<505 && !typing?"":width<650?"Search":"Search files";
            infoButton.Visibility=width<512?Visibility.Collapsed:Visibility.Visible;
            sortButton.Visibility=width<675?Visibility.Collapsed:Visibility.Visible;
            previewButton.Visibility=width<588?Visibility.Collapsed:Visibility.Visible;
            foreach(var tool in editTools)tool.Visibility=width>=465 || tool==editTools[1] || tool==editTools[2]?Visibility.Visible:Visibility.Collapsed;
            AdjustActions();
        }
        Border Footer(){
            var foot=new DockPanel{Margin=new Thickness(22,4,16,4)};
            var switches=Lineup();Place(foot,switches,Dock.Right);
            layoutsQuick=new Button[2];int idx=0;
            foreach(var layout in new[]{5,2}){
                int id=layout;var b=Tool(layout==5?"\uE9D5":"\uECA5",layouts[id],()=>SetView(id));
                b.Height=27;b.Width=31;switches.Children.Add(b);layoutsQuick[idx++]=b;
            }
            status.Foreground=Ink("#AAAEC4");selectionInfo.Foreground=Ink(Violet);
            selectionInfo.Margin=new Thickness(4,0,9,0);Place(foot,selectionInfo,Dock.Right);foot.Children.Add(status);
            return new Border{Child=foot,BorderBrush=Ink(Line),BorderThickness=new Thickness(0,1,0,0)};
        }
    }
}
