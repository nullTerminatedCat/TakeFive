using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Shapes;
using static Rest.UI;

namespace Rest {
public static class Native {
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [StructLayout(LayoutKind.Sequential)] struct RectEdges { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RectEdges rect);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder buffer,int count);
    public static bool Full() {
        var h=GetForegroundWindow();
        if(h==IntPtr.Zero || h==GetShellWindow())return false;
        var name=new System.Text.StringBuilder(100);
        GetClassName(h,name,100);
        if(name.ToString()=="WorkerW" || name.ToString()=="Progman")return false;
        RectEdges r;
        if(!GetWindowRect(h,out r))return false;
        var screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
        return r.Left<=screen.Left && r.Top<=screen.Top && r.Right>=screen.Right && r.Bottom>=screen.Bottom;
    }
}

abstract class FloatingPanel : Window {
    readonly bool centered;
    protected FloatingPanel(bool silent,bool centered=false) {
        this.centered=centered;
        UI.WindowStyle(this,"歇一会儿",silent?424:446);
        WindowStartupLocation=WindowStartupLocation.Manual;
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        Background=Color("Transparent");
        ShowInTaskbar=false;
        Topmost=true;
        ShowActivated=!silent;
        if(silent) PreviewGotKeyboardFocus+=(o,e)=>e.Handled=true;
        if(silent) SourceInitialized+=(o,e)=>{
            var h=new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x08000000|0x80);
            HwndSource.FromHwnd(h).AddHook(NoFocus);
        };
        SizeChanged+=(o,e)=>Position();
        Loaded+=(o,e)=>Position();
    }
    void Position() {
        var area=SystemParameters.WorkArea;
        if(centered) {
            Left=area.Left+(area.Width-ActualWidth)/2;
            Top=area.Top+(area.Height-ActualHeight)/2;
            return;
        }
        Left=Math.Max(area.Left,area.Right-ActualWidth-14);
        Top=Math.Max(area.Top,area.Bottom-ActualHeight-12);
    }
    IntPtr NoFocus(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x21) {handled=true;return new IntPtr(3);} // WM_MOUSEACTIVATE, MA_NOACTIVATE
        return IntPtr.Zero;
    }
    protected void Frame(UIElement content) {
        var border=Card(content,9,"White",20);
        border.BorderBrush=Color("#D4E3DF");
        border.Margin=new Thickness(10);
        border.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=17,ShadowDepth=2,
            Opacity=.23,Color=System.Windows.Media.Color.FromRgb(13,53,46)};
        Content=border;
    }
}

sealed class Toast : FloatingPanel {
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly Plan plan;
    readonly List<Reminder> tasks;
    readonly Action changed;
    readonly bool trial;
    int remain;
    public IEnumerable<Reminder> VisibleTasks => tasks;
    public Toast(Plan p,IEnumerable<Reminder> items,Action changed,bool trial=false):base(true,p.CenterPopup) {
        plan=p;tasks=items.ToList();this.changed=changed;this.trial=trial;
        timer.Tick+=(o,e)=>{if(!IsMouseOver && --remain<=0)Close();};
        Loaded+=(o,e)=>timer.Start();
        Closed+=(o,e)=>timer.Stop();
        Draw();
    }
    void Act(Reminder r,int minutes) {
        if(!trial) {
            if(minutes==0)plan.Complete(r,Clock.Now);
            else r.Snooze(plan,Clock.Now,minutes);
            changed();
        }
        tasks.Remove(r);
        if(tasks.Count==0) Close();else Draw();
    }
    void Draw() {
        remain=plan.PopupDuration;
        var rows=Col();
        var close=B("×",Close);
        close.FontSize=18;close.Padding=new Thickness(0);
        close.Width=close.Height=30;close.ToolTip="收起";
        var header=Landscape(Col(T(trial?"试弹预览":"歇一会儿",17,"White",true),
            T(trial?"不会计入今日记录":DateTime.Now.ToString("HH:mm")+"   ·   休息时间",12,"#FAFFFF").Gap(t:3)),68,close,plan.Habits.On(Clock.Now).Score);
        if(tasks.Count>1) {
            var all=B("全部完成",()=>{
                if(!trial) {foreach(var r in tasks)plan.Complete(r,Clock.Now); changed();}
                Close();
            },2);
            all.Padding=new Thickness(12,5,12,5);
            rows.Children.Add(Pair(T(tasks.Count+" 项提醒",13,Grey,true),all).Gap(10,10,10,2));
        }
        foreach(var task in tasks) {
            if(task!=tasks[0])rows.Children.Add(Divider().Gap(10,0,10));
            var title=T(plan.Private?"该休息一下了":task.Text,18,Ink,true);
            title.TextWrapping=TextWrapping.Wrap;
            var n=task.Next(plan,Clock.Now);
            var subtitle=task.Reset && !task.Fixed ? $"完成后 {task.Minutes} 分钟重新提醒" : "下次常规提醒  "+Clock.Label(n);
            var intro=Pair(Col(title,T(subtitle,13,Grey).Gap(t:5)),null,Badge(plan.Private?5:task.Kind).Gap(r:14));
            var more=Row();
            more.Display(false);
            foreach(int m in new[]{5,15,30}) {
                var opt=B(m+" 分钟",()=>Act(task,m),2).Gap(r:6);
                if(!trial)opt.ToolTip=Clock.Label(task.SnoozeTime(plan,Clock.Now,m));
                more.Children.Add(opt);
            }
            var later=B("",()=>Act(task,10),2).Gap(10);
            Action label=()=>{
                var now=Clock.Now;
                var time=task.SnoozeTime(plan,now,10);
                later.Content=trial||time==now.AddMinutes(10)?"10 分钟后提醒":time==DateTime.MaxValue?"跳过本次":"合并至 "+Clock.Label(time);
            };
            label();later.MouseEnter+=(o,e)=>label();
            var arrow=B("▾",()=>more.Display(more.Visibility!=Visibility.Visible),2).Gap(4);
            arrow.FontFamily=new System.Windows.Media.FontFamily("Segoe UI Symbol");
            arrow.Width=40;arrow.Padding=new Thickness(0);
            arrow.ToolTip="其他稍后时间";
            var complete=B("完成",()=>Act(task,0),1);
            complete.Width=116;
            complete.Height=arrow.Height=later.Height=39;
            var actions=Pair(later,arrow,complete);
            rows.Children.Add(Col(intro,actions.Gap(t:15),more.Gap(t:8)).Gap(10,15,10,13));
        }
        var scroll=Scroll(rows);scroll.MaxHeight=Math.Max(60,SystemParameters.WorkArea.Height-150);
        Frame(Col(header,scroll));
        foreach(var button in Buttons((DependencyObject)Content))button.Focusable=false;
    }
    static IEnumerable<Button> Buttons(DependencyObject root) {
        if(root is Button b)yield return b;
        foreach(var node in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var child in Buttons(node)) yield return child;
    }
}

sealed class Today : FloatingPanel {
    readonly Plan plan;
    readonly Action changed,settings,history;
    public Today(Plan p,Action changed,Action settings,Action history=null):base(false) {
        plan=p;this.changed=changed;this.settings=settings;this.history=history??settings;
        Deactivated+=Dismiss;
        // Closing the active panel also deactivates it. Don't re-enter Close.
        Closing+=(o,e)=>Deactivated-=Dismiss;
        Draw();
    }
    void Dismiss(object sender,EventArgs e) => Close();
    static Canvas Sprout(int count) {
        var plant=new Canvas{Width=66,Height=68};
        int leaves=Math.Min(8,count);
        var stem=new Line{X1=33,Y1=58,X2=33,Y2=51-leaves*5,Stroke=Color(Green),StrokeThickness=2};
        plant.Children.Add(stem);
        for(int i=0;i<leaves;i++) {
            var leaf=new Ellipse{Width=22,Height=10,Fill=Color(i%2==0?"#58AE74":Green),
                RenderTransform=new System.Windows.Media.RotateTransform(i%2==0?28:-28,11,5)};
            Canvas.SetLeft(leaf,i%2==0?12:32);Canvas.SetTop(leaf,42-i*5);plant.Children.Add(leaf);
        }
        var pot=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M19,52 L47,52 L43,67 L23,67 Z"),Fill=Color("#DD9569")};
        plant.Children.Add(pot);
        return plant;
    }
    public void Draw() {
        var now=Clock.Now;
        int count=plan.Items.Sum(r=>r.Count);
        var d=plan.Habits.On(now);
        var top=Landscape(Col(T("习惯分  "+HabitView.ScoreText(d),20,"White",true),
            T(plan.PauseUntil>now?"暂停至 "+Clock.Label(plan.PauseUntil):plan.Silent(now)?"午休免打扰":
                $"今日 +{d.Points} 积分   ·   连续 {plan.Habits.Streak} 轮",13,"#FAFFFF").Gap(t:5)),
            86,plan.Plant?Card(Sprout(Math.Max(count,d.Timely+d.Late)),0,"#DBF6EDE0",24):null,d.Score);
        var list=Col();
        foreach(var r in plan.Items.Where(r=>r.Enabled).OrderByDescending(r=>r.Pending).ThenBy(r=>r.Upcoming(plan,now))) {
            var n=r.Upcoming(plan,now);
            var sub=T((r.Pending?"待处理":r.Later==n?"稍后 "+Clock.Label(n):"下次 "+Clock.Label(n))+"  ·  已完成 "+r.Count+" 次",12,r.Pending?Green:Grey).Gap(t:4);
            var label=Col(T(r.Name,15,Ink,true),sub);
            UIElement right=null;
            if(r.Pending) {
                right=Row(B("跳过",()=>{plan.Dismiss(r);Update();},3),B("完成",()=>{plan.Complete(r,Clock.Now);Update();},1));
            } else if(!r.Fixed && r.Later==default && n.Date==now.Date && n<=now.AddMinutes(10) && !plan.Silent(now) && r.Skip<=now && r.Completed!=now) {
                var early=B(r.Kind==0?"刚喝过了":"提前完成",()=>{plan.Complete(r,Clock.Now,n);Update();},2);
                early.ToolTip="跳过 "+Clock.Label(n)+" 的提醒";
                right=early;
            }
            if(list.Children.Count>0)list.Children.Add(Divider().Gap(10,0,10));
            list.Children.Add(Pair(label,right,Badge(r.Kind).Gap(r:14)).Gap(10,12,10,12));
        }
        if(list.Children.Count==0)list.Children.Add(T("尚未启用提醒",14,Grey).Gap(t:12));
        var scroll=Scroll(list);scroll.MaxHeight=Math.Min(430,SystemParameters.WorkArea.Height-230);
        Frame(Col(top,scroll,Divider(),Pair(T("已完成 "+count+" 项",13,Grey,true),
            Row(B("习惯记录",()=>{Close();history();},3),B("提醒设置",()=>{Close();settings();},2))).Gap(10,10,6,4)));
    }
    void Update() {changed();Draw();}
}
}
