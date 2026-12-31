using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class AeroDock {
    readonly TextBlock trayClock=Caption("",12);
    readonly DispatcherTimer trayTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
    readonly Stopwatch trayIdle=new Stopwatch();
    Button trayButton;
    IntPtr shownTray;
    long lastMinute=-1;

    Button TrayButton(){
        trayButton=Command("","System tray",ShowTray);
        Flat(trayButton);
        trayButton.IsEnabled=!preview;
        trayButton.Margin=new Thickness(0,12,0,0);
        trayButton.Height=56;
        var row=new Grid{Width=120};
        var glyph=Glyph("\uE70E",15,Violet);
        glyph.HorizontalAlignment=HorizontalAlignment.Left;
        row.Children.Add(glyph);
        var text=new StackPanel{Margin=new Thickness(29,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(Caption("System tray",14,Text,true));
        trayClock.Margin=new Thickness(0,2,0,0);
        text.Children.Add(trayClock);
        row.Children.Add(text);
        trayButton.Content=row;
        trayTimer.Tick+=(s,e)=>{
            bool over=Native.TrayInUse(shownTray);
            if(over)trayIdle.Restart();
            if(Native.Tray!=shownTray || !Native.IsWindowVisible(shownTray) ||
               Native.TrayDismissed(over) || trayIdle.ElapsedMilliseconds>=15000)DismissTray();
        };
        return trayButton;
    }

    void UpdateTrayTime(){
        var now=DateTime.Now;
        long minute=now.Ticks/TimeSpan.TicksPerMinute;
        if(lastMinute==minute)return;
        lastMinute=minute;
        trayClock.Text=now.ToString("t");
        trayButton.ToolTip=now.ToString("D")+"\nShow Windows tray icons and controls. Esc to dismiss.";
    }
    void ShowTray(){
        menu.Hide();
        if(preview || !hidden)return;
        shownTray=Native.Tray;
        if(shownTray==IntPtr.Zero)return;
        Native.ShowTrayCorner(shownTray);
        trayIdle.Restart();
        trayTimer.Start();
    }
    void DismissTray(){
        if(!trayTimer.IsEnabled)return;
        trayTimer.Stop();
        if(shownTray==Native.Tray)Native.ShowWindow(shownTray,0);
        Native.UnclipTray();
        shownTray=IntPtr.Zero;
        trayIdle.Reset();
    }
}

internal static partial class Native {
    const string ClipMarker="AeroDock.TemporaryTrayRegion";
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string name,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h,string name);
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h,IntPtr rgn);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")] static extern int GetRgnBox(IntPtr region,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point pt);

    // Use the actual notification area, so icon menus, overflow, quick settings
    // and the calendar remain owned by Windows. Leave custom taskbar shapes alone.
    internal static void ShowTrayCorner(IntPtr bar){
        IntPtr tray=FindWindowEx(bar,IntPtr.Zero,"TrayNotifyWnd",null);
        Bounds b,t;
        if(tray!=IntPtr.Zero && GetWindowRect(bar,out b) && GetWindowRect(tray,out t) &&
           t.Right<=b.Right && t.Left>b.Left+(b.Right-b.Left)/2 && t.Right-t.Left>50 &&
           t.Bottom<=b.Bottom && t.Top>=b.Top && t.Bottom>t.Top){
            var check=CreateRectRgn(0,0,0,0);
            if(check!=IntPtr.Zero){
                Bounds prior;
                int type=GetWindowRgn(bar,check);
                bool plain=type==0 || (type==2 && GetRgnBox(check,out prior)==2 &&
                    prior.Left==0 && prior.Top==0 && prior.Right==b.Right-b.Left && prior.Bottom==b.Bottom-b.Top);
                DeleteObject(check);
                if(plain){
                    var r=CreateRoundRectRgn(t.Left-b.Left-6,0,b.Right-b.Left+1,b.Bottom-b.Top+1,16,16);
                    if(r!=IntPtr.Zero){
                        if(!SetProp(bar,ClipMarker,new IntPtr(type==2?2:1)) || SetWindowRgn(bar,r,true)==0){
                            DeleteObject(r);RemoveProp(bar,ClipMarker);
                        }
                    }
                }
            }
        }
        ShowWindow(bar,8);
    }

    // The recovery process also runs this if the dock exits during a reveal.
    internal static void UnclipTray(){
        var bar=Tray;
        if(bar==IntPtr.Zero)return;
        var original=GetProp(bar,ClipMarker);
        if(original==IntPtr.Zero)return;
        Bounds b;
        var rect=original==new IntPtr(2) && GetWindowRect(bar,out b)?
            CreateRectRgn(0,0,b.Right-b.Left,b.Bottom-b.Top):IntPtr.Zero;
        if(SetWindowRgn(bar,rect,true)!=0)RemoveProp(bar,ClipMarker);
        else if(rect!=IntPtr.Zero)DeleteObject(rect);
    }
    internal static bool TrayInUse(IntPtr bar){
        System.Drawing.Point cursor;
        if(!GetCursorPos(out cursor))return false;
        Bounds area;
        var target=GetProp(bar,ClipMarker)==IntPtr.Zero?bar:FindWindowEx(bar,IntPtr.Zero,"TrayNotifyWnd",null);
        if(GetWindowRect(target,out area) && cursor.X>=area.Left-8 && cursor.X<area.Right &&
            cursor.Y>=area.Top-3 && cursor.Y<area.Bottom)return true;
        // Keep native flyouts and context menus open while the user interacts.
        var fg=GetForegroundWindow();
        var cls=new StringBuilder(128);
        GetClassName(fg,cls,cls.Capacity);
        switch(cls.ToString()){
            case "TopLevelWindowForOverflowXamlIsland":case "NotifyIconOverflowWindow":
            case "ControlCenterWindow":case "Windows.UI.Core.CoreWindow":case "#32768":
                return GetWindowRect(fg,out area) && cursor.X>=area.Left && cursor.X<area.Right &&
                    cursor.Y>=area.Top && cursor.Y<area.Bottom;
        }
        return false;
    }
    internal static bool TrayDismissed(bool over){
        return GetAsyncKeyState(27)<0 || (!over && (GetAsyncKeyState(1)<0 || GetAsyncKeyState(2)<0));
    }
}
