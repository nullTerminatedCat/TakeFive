using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;
using static Rest.UI;

namespace Rest {
sealed class BreakWarning : FloatingPanel {
    internal const int NoticeSeconds=10;
    readonly Stopwatch watch=new Stopwatch();
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
    readonly TextBlock seconds=T("",20,Green,true);
    readonly Border bar=Card(null,0,Green,3);
    readonly Action<bool> decision;
    readonly List<Reminder> items;
    public IEnumerable<Reminder> Tasks=>items;
    public BreakWarning(Plan p,IEnumerable<Reminder> tasks,bool trial,Action<bool> decision,int duration=0,bool longRest=false):base(true,p.CenterPopup) {
        this.decision=decision;
        items=tasks.ToList();
        var title=Describe(p,items);
        var message=T(title,16,Ink,true);
        message.TextWrapping=TextWrapping.Wrap;
        message.MaxHeight=60;message.ToolTip=title;
        var header=Landscape(Col(T(trial?"强制休息预览":longRest?"即将深度休息":"即将休息",17,"White",true),
            T("全屏休息 "+(duration>0?duration:p.BreakDuration)+" 秒",13,"#FAFFFF").Gap(t:3)),68,null,p.Habits.On(Clock.Now).Score);
        var track=Card(bar,0,"#DDEFE9",3);
        track.Height=6;track.BorderThickness=new Thickness(0);
        bar.RenderTransformOrigin=new Point(0,.5);
        var skip=B("拒绝本次",()=>Decide(false));
        var start=B("立即休息",()=>Decide(true),1);
        start.Focusable=skip.Focusable=false;
        var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        actions.Children.Add(skip.Gap(r:5));actions.Children.Add(start.Gap(5));
        Frame(Col(header,Col(Pair(message,seconds.Gap(12)),track.Gap(t:12),
            T("开始后需等倒计时结束才能返回。",13,Grey).Gap(t:12),actions.Gap(t:12)).Gap(11,16,11,12)));
        seconds.Text=NoticeSeconds+" 秒";
        timer.Tick+=(o,e)=>Update(watch.Elapsed);
        Loaded+=(o,e)=>{watch.Restart();timer.Start();};
        Closed+=(o,e)=>{timer.Stop();watch.Stop();};
    }
    public static string Describe(Plan p,IList<Reminder> items) =>
        p.Private?"该休息一下了":items.Count==1?items[0].Text:string.Join("、",items.Select(r=>r.Name));
    internal void Update(TimeSpan elapsed) {
        var left=NoticeSeconds-elapsed.TotalSeconds;
        if(left<=0) {Decide(true);return;}
        seconds.Text=Math.Ceiling(left)+" 秒";
        bar.RenderTransform=new ScaleTransform(left/NoticeSeconds,1);
    }
    void Decide(bool rest) {
        if(!IsVisible)return;
        Close();
        decision(rest);
    }
}

sealed class BreakScreen : Window {
    const uint NoActivate=0x0010, NoMove=0x0002, NoSize=0x0001;
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    readonly TextBlock countdown=T("",72,"White",true);
    readonly Border progress=Card(null,0,"#A6EDCC",4);
    IntPtr handle;
    public BreakScreen(string message,bool preview,ImageSource wallpaper=null) {
        Title="歇一会儿 · 全屏休息";
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Topmost=true;ShowInTaskbar=false;
        FontFamily=new FontFamily("Microsoft YaHei UI");
        FontSize=15;
        var canvas=new Grid{Background=new LinearGradientBrush(
            System.Windows.Media.Color.FromRgb(13,57,55),System.Windows.Media.Color.FromRgb(28,111,94),90)};
        Background=canvas.Background;
        var hills=new Canvas{Width=1200,Height=250};
        void Ridge(string data,string fill) => hills.Children.Add(new Path{Data=Geometry.Parse(data),Fill=Color(fill)});
        Ridge("M0,110 Q180,10 370,110 T800,118 Q1060,5 1200,82 V250 H0Z","#357F70");
        Ridge("M0,70 C260,80 400,240 620,140 S990,200 1200,80 V250 H0Z","#246B5F");
        Ridge("M0,180 Q170,85 380,169 T835,174 Q1020,104 1200,147 V250 H0Z","#14574F");
        Ridge("M0,160 Q260,245 560,191 T1200,200 V250 H0Z","#104942");
        if(wallpaper==null) {
            canvas.Children.Add(new Viewbox{Child=hills,Stretch=Stretch.Fill,Height=220,VerticalAlignment=VerticalAlignment.Bottom});
        } else {
            canvas.Background=new ImageBrush(wallpaper){Stretch=Stretch.UniformToFill};
            canvas.Children.Add(new Border{Background=new RadialGradientBrush(
                System.Windows.Media.Color.FromArgb(170,7,21,33),System.Windows.Media.Color.FromArgb(55,6,16,28)){
                    RadiusX=.54,RadiusY=.7
                }});
        }
        var label=T(message,24,"#EFFDF9");
        label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.Wrap;
        label.MaxHeight=78;label.MaxWidth=620;
        countdown.FontFamily=new FontFamily("Segoe UI");
        var track=Card(progress,0,"#40786D",4);
        track.Width=310;track.Height=7;track.BorderThickness=new Thickness(0);
        progress.RenderTransformOrigin=new Point(0,.5);
        var heading=T(preview?"全屏休息预览":"歇一会儿",34,"White",true);
        var hint=T("倒计时结束后自动返回",15,"#EFFDF9");
        var center=Col(Badge(5),heading.Gap(t:18),label.Gap(t:12),countdown.Gap(t:20),
            track.Gap(t:15),hint.Gap(t:16));
        foreach(FrameworkElement e in center.Children)e.HorizontalAlignment=HorizontalAlignment.Center;
        canvas.Children.Add(new Viewbox{Child=center,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(28)});
        Content=canvas;
    }
    public void Place(Screen screen) {
        if(!screen.Primary)ShowActivated=false;
        var rect=screen.Bounds;
        handle=new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(handle,new IntPtr(-1),rect.Left,rect.Top,rect.Width,rect.Height,NoActivate);
        Show();
        SetWindowPos(handle,new IntPtr(-1),rect.Left,rect.Top,rect.Width,rect.Height,NoActivate);
    }
    public void RenderRemaining(double left,int total) {
        var seconds=(int)Math.Ceiling(left);
        countdown.Text=$"{seconds/60:00}:{seconds%60:00}";
        progress.RenderTransform=new ScaleTransform(left/total,1);
        // Refresh the overlay's Z order without taking keyboard focus from system dialogs.
        if(handle!=IntPtr.Zero && IsVisible)
            SetWindowPos(handle,new IntPtr(-1),0,0,0,0,NoMove|NoSize|NoActivate);
    }
}

sealed class BreakSession {
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
    readonly Stopwatch clock=new Stopwatch();
    readonly List<BreakScreen> windows=new List<BreakScreen>();
    readonly int seconds;
    readonly Action ended;
    bool stopped;
    public bool Completed { get; private set; }
    public BreakSession(int seconds,Action ended) {
        this.seconds=Math.Max(1,Math.Min(3600,seconds));
        this.ended=ended;
        timer.Tick+=(o,e)=>Update(clock.Elapsed);
    }
    public void Start(string message,bool preview,string wallpaper="rotate") {
        try {
            Application.Current.SessionEnding+=SessionEnding;
            var background=Wallpapers.Next(wallpaper);
            foreach(var screen in Screen.AllScreens.OrderBy(s=>s.Primary)) {
                var window=new BreakScreen(message,preview,background);
                windows.Add(window);
                // Only the session owns the lifetime of its individual display windows.
                window.Closing+=(o,e)=>e.Cancel=!stopped && !window.Dispatcher.HasShutdownStarted;
                window.RenderRemaining(seconds,seconds);
                window.Place(screen);
            }
            clock.Start();
            timer.Start();
        } catch {
            Stop();
            throw;
        }
    }
    void SessionEnding(object sender,SessionEndingCancelEventArgs e) => Stop();
    internal void Update(TimeSpan elapsed) {
        double left=seconds-elapsed.TotalSeconds;
        if(stopped)return;
        if(left<=0){Completed=true;Stop();return;}
        foreach(var window in windows)window.RenderRemaining(left,seconds);
    }
    public void Stop() {
        if(stopped)return;
        stopped=true;
        if(Application.Current!=null)Application.Current.SessionEnding-=SessionEnding;
        timer.Stop();
        clock.Stop();
        foreach(var window in windows)if(window.IsVisible)window.Close();
        windows.Clear();
        ended();
    }
}
}
