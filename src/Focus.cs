using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static Rest.UI;

namespace Rest {
public enum FocusMode { None,Game,Meeting }

sealed class FocusDetector {
    // QUERY_USER_NOTIFICATION_STATE, shellapi.h. No process or device enumeration.
    internal const int Direct3D=3, Presenting=4;
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    FocusMode recent;
    bool ordinaryFullScreen;
    DateTime holdUntil;
    public FocusMode Poll(Plan p) {
        int state=0;
        if((p.AutoGame || p.AutoMeeting) && SHQueryUserNotificationState(out state)!=0)state=0;
        return Observe(p,state,p.FullScreen && Native.Full(),DateTime.UtcNow);
    }
    public FocusMode Observe(Plan p,int state,bool full,DateTime now) {
        var detected=p.AutoMeeting && state==Presenting?FocusMode.Meeting:
            (p.AutoGame && state==Direct3D) || (p.FullScreen && full)?FocusMode.Game:FocusMode.None;
        if(detected!=FocusMode.None) {
            recent=detected;
            ordinaryFullScreen=full && !(p.AutoGame && state==Direct3D);
            holdUntil=now.AddSeconds(15);
        } else if(now>=holdUntil || holdUntil>now.AddSeconds(15) ||
            (recent==FocusMode.Meeting?!p.AutoMeeting:ordinaryFullScreen?!p.FullScreen:!p.AutoGame))recent=FocusMode.None;
        return recent;
    }
}

sealed class FocusView {
    readonly CheckBox game,meeting;
    readonly TextBlock title=T("",17,Ink,true),detail=T("",13,Grey);
    readonly StackPanel actions;
    readonly Action<FocusMode,DateTime> change;
    public readonly StackPanel Body;
    public FocusView(Plan p,Action<FocusMode,DateTime> change) {
        this.change=change;
        game=Toggle("自动识别独占全屏游戏",p.AutoGame);
        meeting=Toggle("自动识别 Windows 演示模式",p.AutoMeeting);
        actions=Row();
        var state=Card(Pair(Col(title,detail.Gap(t:5)),actions),16,Mint);
        var modes=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        modes.Children.Add(ModeCard(FocusMode.Game,game,"适合对局和窗口化游戏","独占全屏游戏",false).Gap(r:6));
        modes.Children.Add(ModeCard(FocusMode.Meeting,meeting,"适合视频会议和屏幕共享"," Windows 演示模式",true).Gap(6));
        var note=Card(Col(T("免打扰期间",14,Ink,true),
            T("收起桌面树宠和弹窗，暂停新的强制休息。跳过的提醒不计分，结束后不补弹。",13,Grey).Gap(t:5),
            T("自动识别结束后保留 15 秒缓冲。普通视频会议请手动开启，自动识别选项需保存。",13,Grey).Gap(t:4)),14);
        Body=Col(state,modes.Gap(t:12),note.Gap(t:12));
        Refresh(p);
    }
    Border ModeCard(FocusMode mode,CheckBox toggle,string sub,string detector,bool isMeeting) {
        string tone=isMeeting?"#166DA3":"#6457AC";
        var path=new Path{Data=Geometry.Parse(isMeeting?
            "M4 9 Q4 6 7 6 H24 Q27 6 27 9 V23 Q27 26 24 26 H7 Q4 26 4 23Z M27 13 L36 8 V24 L27 19":
            "M8 8 Q10 4 17 7 H23 Q30 4 32 8 L37 23 Q38 31 32 28 L25 21 H15 L8 28 Q2 31 3 23Z M9 14 H17 M13 10 V18 M26 15 H27 M30 11 H31"),
            Stroke=Color(tone),StrokeThickness=2.2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var canvas=new Canvas{Width=40,Height=32};canvas.Children.Add(path);
        var icon=Card(canvas,8,isMeeting?"#E5F3FD":"#F0EDFF",14);
        var head=Row(icon,Col(T(Plan.ModeName(mode),17,tone,true),T(sub,13,Grey).Gap(t:4)).Gap(13));
        var starts=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(int minutes in Plan.Presets(mode)) {
            var b=B(Plan.DurationLabel(minutes),()=>change(mode,Clock.Now.AddMinutes(minutes)),2);
            b.IsEnabled=change!=null;
            b.Padding=new Thickness(3,8,3,8);
            b.ToolTip="立即开启"+Plan.ModeName(mode);
            b.Background=Color(isMeeting?"#EAF6FF":"#F1EEFF");b.Foreground=Color(tone);
            starts.Children.Add(b.Gap(3,0,3));
        }
        return Card(Col(head,Divider().Gap(t:14,b:12),Pair(T("自动识别"+detector,13),toggle),
            T("选择时长立即开启",12,Grey).Gap(t:17,b:7),starts),16);
    }
    public void Read(Plan draft) {
        draft.AutoGame=game.On();draft.AutoMeeting=meeting.On();
    }
    public void Refresh(Plan p) {
        var now=Clock.Now;
        bool manual=p.TimedMode(now);
        title.Text=p.FocusLabel(now)??"游戏和会议模式未开启";
        detail.Text=change==null?"先开始提醒，即可手动开启模式。":
            manual?"到时自动结束，也可延长或提前结束。":
            p.Automatic!=FocusMode.None?"系统状态恢复后自动结束。":"可从这里或托盘右键菜单快速开启。";
        actions.Children.Clear();
        if(manual && change!=null) {
            actions.Children.Add(B("延长 15 分钟",()=>change(p.Mode,p.ModeUntil.AddMinutes(15)),2));
            actions.Children.Add(B("结束模式",()=>change(FocusMode.None,default),1).Gap(8));
        }
    }
}
}
