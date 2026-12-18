using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Rest.UI;

namespace Rest {
sealed class Hours {
    readonly TextBox start,end;
    readonly CheckBox[] days;
    public StackPanel Body;
    public Hours(int a,int b,int mask) {
        start=Box(Clock.Format(a),76,5);end=Box(Clock.Format(b),76,5);
        days="一二三四五六日".Select((c,i)=>{
            var day=Check(c.ToString(),(mask&(1<<i))!=0);
            day.Style=(Style)Application.Current.FindResource("Choice");
            day.ToolTip="周"+c;
            day.Width=37;day.Padding=new Thickness(0,6,0,6);
            return day.Gap(r:5);
        }).ToArray();
        var all=B("全天",()=>{start.Text="00:00";end.Text="24:00";},3);
        var daily=B("每天",()=>Choose(127),3);
        var weekly=B("仅工作日",()=>Choose(31),3);
        foreach(var btt in new[]{all,daily,weekly})btt.Padding=new Thickness(7,4,7,4);
        Body=Col(Pair(T("生效时段",15,Ink,true),all),Row(start,T("至",13,Grey).Gap(12,0,12),end).Gap(t:6),
            Pair(T("重复星期",14,Ink,true),Row(daily,weekly)).Gap(t:12),Row(days).Gap(t:6));
    }
    void Choose(int n) { for(int i=0;i<7;i++) days[i].IsChecked=(n&(1<<i))!=0; }
    public string Read(out int a,out int b,out int mask) {
        a=Clock.Parse(start.Text);b=Clock.Parse(end.Text,true);
        mask=0;
        for(int i=0;i<7;i++) if(days[i].On())mask|=1<<i;
        if(a<0 || b<=a) return "请填写当天的起止时间，例如 09:00 至 18:00。结束时间可填 24:00。";
        if(mask==0) return "请至少选择一个星期。";
        return null;
    }
}

sealed class Editor : Window {
    readonly Reminder task;
    readonly Plan plan;
    readonly TextBox name,message,minutes,times;
    readonly RadioButton interval,fixedTime;
    readonly CheckBox reset,own,enabled;
    readonly Hours hours;
    readonly TextBlock preview;
    readonly StackPanel intervalFields,timeFields;
    public bool Remove;
    public Editor(Plan p,Reminder task, bool adding) {
        this.task=task; plan=p;
        WindowStyle(this,adding?"新增提醒":"编辑提醒",584,645);
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        name=Box(task.Name,0,22);message=Box(task.Text,0,64);
        minutes=Box(task.Minutes.ToString(),80,4);
        times=Box(task.Fixed?task.Times:"10:30 15:30",0,240);
        reset=Check("完成后重新计时",task.Reset);
        enabled=Check("启用",task.Enabled);
        own=Check("单独设置生效时段和星期",task.Own);
        hours=new Hours(task.Begin(p),task.Stop(p),task.Own?task.Days:p.Days);
        interval=new RadioButton{Content="按间隔",IsChecked=!task.Fixed,VerticalContentAlignment=VerticalAlignment.Center};
        fixedTime=new RadioButton{Content="按固定时刻",IsChecked=task.Fixed,VerticalContentAlignment=VerticalAlignment.Center};
        intervalFields=Col(Row(T("每").Gap(r:10),minutes,T("分钟").Gap(10,0,24),reset).Gap(t:14),
            T("从生效时段开始计时，默认按原时间表重复。",13,Grey).Gap(t:8));
        timeFields=Col(times.Gap(t:14),T("用空格或逗号分开多个时刻，例如 10:30，15:30",13,Grey).Gap(t:8));
        preview=T("",13,Green,true);
        preview.TextWrapping=TextWrapping.Wrap;
        var del=B("删除提醒",()=>{
            if(MessageBox.Show(this,"删除「"+task.Name+"」及其今日记录？","删除提醒",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes) {
                Remove=true;DialogResult=true;
            }
        },3);
        del.Foreground=Color("#AE4343");del.Display(!adding);
        Content=Page(Pair(T(Title,21,Ink,true),enabled).Gap(24,16,24,14),
            Col(Card(Col(T("提醒名称",13,Grey),name.Gap(t:6),
                T("弹窗文案",13,Grey).Gap(t:12),message.Gap(t:6),
                Row(interval.Gap(r:25),fixedTime).Gap(t:18),intervalFields,timeFields)),
            Card(Col(own,hours.Body.Gap(t:8))).Gap(t:10),
            Card(Col(T("接下来三次",13,Green),preview.Gap(t:6)),14,Mint).Gap(t:10)).Gap(24,0,24,6),
            Pair(del,Row(B("取消",Close), B("确定",Save,1).Gap(10))).Gap(24,12,24,18));
        AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((o,e)=>Refresh()));
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent,new RoutedEventHandler((o,e)=>Refresh()));
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent,new RoutedEventHandler((o,e)=>Refresh()));
        Refresh();
    }
    string Read(Reminder r) {
        r.Name=name.Text.Trim();
        r.Text=string.IsNullOrWhiteSpace(message.Text)?r.Name:message.Text.Trim();
        r.Own=own.On();r.Enabled=enabled.On();
        if(r.Own) {
            string error=hours.Read(out r.Start,out r.End,out r.Days);
            if(error!=null)return error;
        }
        if(fixedTime.IsChecked==true) {
            r.Times=Clock.Normalize(times.Text);
            if(r.Times==null)return "请填写有效时刻，例如 08:30 15:30。";
            r.Reset=false;
        } else {
            r.Times="";
            if(!int.TryParse(minutes.Text,out r.Minutes)||r.Minutes<1||r.Minutes>1439)return "间隔应为 1 至 1439 分钟。";
            r.Reset=reset.On();
        }
        if(r.Rule!=task.Rule || r.Begin(plan)!=task.Begin(plan)) {
            r.Completed=r.Later=r.Skip=default;
        }
        return null;
    }
    void Refresh() {
        intervalFields.Display(fixedTime.IsChecked!=true);timeFields.Display(fixedTime.IsChecked==true);
        hours.Body.Display(own.On());
        var r=task.Copy();
        var error=Read(r);
        var labels=new List<string>();
        DateTime after=Clock.Now;
        if(error==null) for(int i=0;i<3;i++) {
            after=r.Next(plan,after);
            if(after==DateTime.MaxValue) {error="没有可用时间，请检查间隔、生效时段或免打扰设置。";break;}
            labels.Add((after.Date==Clock.Now.Date?"今天 ":after.ToString("M月d日 "))+Clock.Format(Clock.Minute(after)));
        }
        preview.Foreground=Color(error==null?Green:"#A14B21");
        preview.Text=error??string.Join("    /    ",labels);
    }
    void Save() {
        var temp=task.Copy();
        var error=Read(temp);
        if(temp.Name.Length==0)error="请填写提醒名称。";
        if(error==null && temp.Enabled && temp.Next(plan,Clock.Now)==DateTime.MaxValue)error=preview.Text;
        if(error!=null) {MessageBox.Show(this,error,Title);return;}
        Read(task);
        DialogResult=true;
    }
}

sealed class Settings : Window {
    readonly Plan draft;
    readonly StackPanel list = Col(), timing, breaks;
    readonly Hours hours;
    readonly TextBox quietA,quietB;
    readonly CheckBox quiet,privacy,plant,nearby,full,run;
    readonly Button tabA,tabB,tabC,tabD,tabE,tabF,add,test;
    readonly FocusView focus;
    readonly Border header=new Border(),history=new Border(),garden=new Border();
    readonly CheckBox smartIdle;
    readonly TextBox idleMinutes;
    int species;
    HabitBook book;
    int? sample;
    readonly TextBox popupSeconds,breakSeconds;
    readonly CheckBox forceBreak;
    readonly RadioButton center;
    readonly TextBlock summary,status;
    readonly StackPanel heading;
    readonly bool first;
    readonly Func<Plan,bool,bool> commit;
    readonly Action<Plan> trial;
    public Settings(Plan p,bool first,bool startup,Func<Plan,bool,bool> commit,Action<Plan> trial,
        Action<FocusMode,DateTime> changeMode=null) {
        this.commit=commit;this.trial=trial;this.first=first;draft=p.Copy();
        book=p.Habits;
        WindowStyle(this,"歇一会儿 · 提醒设置",768,722);
        hours=new Hours(p.Start,p.End,p.Days);
        quiet=Toggle("午休免打扰",p.Quiet);
        quietA=Box(Clock.Format(p.QuietStart),76,5);
        quietB=Box(Clock.Format(p.QuietEnd),76,5);
        privacy=Toggle("隐私模式",p.Private);
        plant=Toggle("今日面板显示植物",p.Plant);
        species=Garden.Selected(p);
        smartIdle=Toggle("智能离席检测",p.SmartIdle);
        idleMinutes=Box(p.IdleThreshold.ToString(),54,2);
        idleMinutes.IsEnabled=p.SmartIdle;
        smartIdle.Checked+=(o,e)=>idleMinutes.IsEnabled=true;
        smartIdle.Unchecked+=(o,e)=>idleMinutes.IsEnabled=false;
        var idleCard=Card(Pair(Col(T("智能离席检测",16,Ink,true),
            T("离席时暂停提醒，回来后间隔重新计时，固定时刻不变。",12,Grey).Gap(t:4)),
            Row(T("键鼠空闲",13,Grey),idleMinutes.Gap(10),T("分钟",13,Grey).Gap(8,0,19),smartIdle)),10);
        idleMinutes.ToolTip="连续 1 至 60 分钟没有键鼠操作视为离席";
        nearby=Toggle("顺路提醒",p.Nearby);
        full=Toggle("所有全屏窗口启用游戏模式",p.FullScreen);
        run=Toggle("登录 Windows 时自动启动",first || startup);
        var bottom=LocationChoice("右下角",false,!p.CenterPopup);
        center=LocationChoice("屏幕居中",true,p.CenterPopup);
        var position=Card(Pair(Col(T("弹窗位置",16,Ink,true),T("主屏幕 · 静音提醒",13,Grey).Gap(t:5)),
            Row(bottom,center.Gap(10))),10);
        void SetQuiet() { quietA.IsEnabled=quietB.IsEnabled=quiet.On(); }
        quiet.Click+=(o,e)=>SetQuiet();SetQuiet();
        var timeCard=Card(Col(hours.Body,Divider().Gap(t:9,b:9),Preference(quiet),
            Row(quietA,T("至",13,Grey).Gap(12,0,12),quietB).Gap(t:6)),12);
        var options=Card(Col(T("使用偏好",15,Ink,true),Preference(run).Gap(t:12),
            Preference(privacy,"隐藏弹窗和托盘提示中的具体内容").Gap(t:12),
            Preference(nearby,"合并 5 分钟内的其他间隔提醒").Gap(t:12),
            Preference(full).Gap(t:12),Preference(plant).Gap(t:12)),12);
        var columns=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        columns.Children.Add(timeCard.Gap(r:6));columns.Children.Add(options.Gap(6));
        timing=Col(position,idleCard.Gap(t:10),columns.Gap(t:10));
        popupSeconds=Box(p.PopupDuration.ToString(),76,3);
        breakSeconds=Box(p.BreakDuration.ToString(),76,4);
        forceBreak=Toggle("强制休息",p.ForceBreak);
        var normal=Card(Pair(Col(T("普通弹窗停留时间",16,Ink,true),T("可设 10 至 600 秒。鼠标停在弹窗上时暂停计时。",13,Grey).Gap(t:5)),
            Row(popupSeconds,T("秒").Gap(10))),14);
        var duration=Pair(Col(T("每次休息",15,Ink,true),T("可设 1 至 3600 秒，同一时刻的提醒合并休息一次。",13,Grey).Gap(t:4)),
            Row(breakSeconds,T("秒").Gap(10)));
        void Mode() {
            popupSeconds.IsEnabled=!forceBreak.On();
            duration.IsEnabled=forceBreak.On();
            duration.Opacity=forceBreak.On()?1:.65;
        }
        forceBreak.Checked+=(o,e)=>Mode();forceBreak.Unchecked+=(o,e)=>Mode();Mode();
        breaks=Col(normal,Wallpapers.Picker(draft).Gap(t:10),Card(Col(
            Pair(Col(T("强制休息",16,Ink,true),T("适用于所有开启的提醒。预告固定 10 秒，悬停不会暂停。",13,Grey).Gap(t:5)),forceBreak),
            Divider().Gap(t:9,b:9),duration,
            Card(Col(T("10 秒内可拒绝本次。进入全屏后，需等倒计时结束才能返回。",13,Green,true),
                T("「试弹一次」使用上方填写的时长，不计入习惯分和完成记录。",13,Grey).Gap(t:5)),10,Mint).Gap(t:10)),14).Gap(t:10));
        tabA=B("我的提醒",()=>Switch(0),3);tabB=B("时间与偏好",()=>Switch(1),3).Gap(4);
        tabC=B("休息模式",()=>Switch(2),3).Gap(4);
        tabD=B("习惯记录",()=>Switch(3),3).Gap(4);
        tabE=B("休息花园",()=>Switch(4),3).Gap(4);
        tabF=B("游戏与会议",()=>Switch(5),3).Gap(4);
        focus=new FocusView(p,first?null:changeMode);
        test=B("试弹一次",Try);
        test.IsEnabled=!p.Focused(Clock.Now);
        summary=T("",13,"#D4F3E7").Gap(t:6);
        heading=Col(T("歇一会儿",25,"White",true),summary);
        add=B("＋  新增提醒",Add);
        add.Foreground=Color(Green);
        var body=new Grid();
        body.Children.Add(list);body.Children.Add(timing);body.Children.Add(breaks);body.Children.Add(history);
        body.Children.Add(garden);
        body.Children.Add(focus.Body);
        foreach(var button in new[]{tabA,tabB,tabC,tabD,tabE,tabF})button.Padding=new Thickness(11,8,11,8);
        var tabs=Card(Row(tabA,tabB,tabC,tabF,tabD,tabE),3,"#E5EDEA",12);
        tabs.HorizontalAlignment=HorizontalAlignment.Left;
        status=T(first?"开始后常驻系统托盘":"设置仅保存在本机",13,Grey);
        Content=Page(Col(header,Pair(tabs,add).Gap(t:15,b:14)).Gap(24,20,24),
            body.Gap(24,0,24,0),
            Col(Divider(),Pair(status,
                Row(test,B(first?"开始提醒":"保存设置",Save,1).Gap(10))).Gap(0,14,0,18)).Gap(24,8,24));
        Switch(0);
        AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((o,e)=>MarkChanged()));
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent,new RoutedEventHandler((o,e)=>MarkChanged()));
        AddHandler(System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent,new RoutedEventHandler((o,e)=>MarkChanged()));
    }
    void MarkChanged() {
        if(first)return;
        status.Text="有未保存的修改";
        status.Foreground=Color(Grey);
    }
    static DockPanel Preference(CheckBox toggle,string detail=null) =>
        Pair(Col(T((string)toggle.Content),detail==null?null:T(detail,12,Grey).Gap(t:3)),toggle);
    static RadioButton LocationChoice(string text,bool middle,bool selected) {
        var panel=new Grid{Width=51,Height=32};
        var marker=Card(null,0,Green,3);
        marker.Width=18;marker.Height=11;
        if(!middle) {
            marker.HorizontalAlignment=HorizontalAlignment.Right;marker.VerticalAlignment=VerticalAlignment.Bottom;
            marker.Gap(0,0,3,3);
        }
        panel.Children.Add(marker);
        var monitor=Card(panel,0,"White",5);
        monitor.BorderBrush=Color("#7BA69F");
        var choice=new RadioButton{GroupName="PopupPosition",Content=Row(monitor,new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center}.Gap(12)),
            Style=(Style)Application.Current.FindResource("Choice"),IsChecked=selected,Width=165,Padding=new Thickness(8,5,8,5)};
        System.Windows.Automation.AutomationProperties.SetName(choice,text);
        return choice;
    }
    public void ShowHistory() => Switch(3);
    public void ShowFocus() => Switch(5);
    public void RefreshFocus(Plan p) {
        bool changed=draft.Mode!=p.Mode || draft.ModeUntil!=p.ModeUntil || draft.Automatic!=p.Automatic;
        draft.SetMode(p.Mode,p.ModeUntil);draft.Automatic=p.Automatic;
        focus.Refresh(p);
        test.IsEnabled=!p.Focused(Clock.Now);
        if(changed && list.Visibility==Visibility.Visible)Draw();
    }
    public void ShowGarden() => Switch(4);
    void DrawGarden() {
        garden.Child=Garden.View(book,species,draft.PlantIndex,plant.On(),
            i=>{species=i;DrawGarden();},
            ()=>{draft.PlantIndex=species;plant.IsChecked=true;MarkChanged();DrawGarden();});
    }
    public void RefreshHabits(HabitBook current,DateTime anchor=default) {
        book=current;
        bool returned=draft.IntervalAnchor!=anchor;
        draft.IntervalAnchor=anchor;
        if(returned && list.Visibility==Visibility.Visible)Draw();
        if(garden.Visibility==Visibility.Visible) {
            var pet=Toggle("桌面树宠",draft.DesktopPet);
            pet.Click+=(o,e)=>{draft.DesktopPet=pet.On();MarkChanged();};
            pet.ToolTip="保存后显示当前植物。单击互动，双击设置，右键打开菜单";
            var control=Card(Row(T("桌面树宠",14,Ink,true).Gap(r:12),pet),12,"#F5FFFFFF");
            header.Child=Landscape(Col(T("休息花园",24,"White",true),
                T($"累计 {book.Points} 积分    ·    今日 +{book.On(Clock.Now).Points}    ·    已解锁 {Garden.Unlocked(book.Points)} / 3",13,"#D4F3E7").Gap(t:6)),100,control,book.On(Clock.Now).Score);
            DrawGarden();
        } else if(history.Visibility==Visibility.Visible) {
            header.Child=HabitView.Banner(book,sample);
            history.Child=HabitView.Details(book,score=>{
                sample=score;
                header.Child=HabitView.Banner(book,score);
            });
        } else {
            if(heading.Parent is Panel parent)parent.Children.Remove(heading);
            header.Child=Landscape(heading,100,null,book.On(Clock.Now).Score);
        }
    }
    void Switch(int page) {
        if(!ReadTime())return;
        list.Display(page==0);timing.Display(page==1);breaks.Display(page==2);
        history.Display(page==3);garden.Display(page==4);
        focus.Body.Display(page==5);
        if(page!=4)garden.Child=null;
        sample=null;
        RefreshHabits(book,draft.IntervalAnchor);
        add.Display(page==0);
        var buttons=new[]{tabA,tabB,tabC,tabD,tabE,tabF};
        for(int i=0;i<buttons.Length;i++) {
            buttons[i].Background=Color(i==page?"White":"Transparent");
            buttons[i].Foreground=Color(i==page?Green:Grey);
        }
        if(page==0)Draw();
        else summary.Text=page==1?"选择提醒出现的位置和时间":page==5?"游戏和开会时安静下来，到时自动恢复提醒":"设置弹窗停留时间和全屏休息时长";
        summary.ToolTip=summary.Text;
        if(Content is DockPanel panel && panel.Children[2] is ScrollViewer view)view.ScrollToTop();
    }
    bool ReadTime() {
        var error=hours.Read(out draft.Start,out draft.End,out draft.Days);
        draft.Quiet=quiet.On();
        if(draft.Quiet) {
            draft.QuietStart=Clock.Parse(quietA.Text);
            draft.QuietEnd=Clock.Parse(quietB.Text,true);
            if(draft.QuietStart<0||draft.QuietEnd<=draft.QuietStart) error="请检查午休开始和结束时间。";
        }
        draft.Private=privacy.On();draft.Plant=plant.On();draft.Nearby=nearby.On();draft.FullScreen=full.On();
        focus.Read(draft);
        draft.CenterPopup=center.IsChecked==true;
        draft.SmartIdle=smartIdle.On();
        if(int.TryParse(idleMinutes.Text,out int mins) && mins>=1 && mins<=60)draft.IdleMinutes=mins;
        else if(draft.SmartIdle)error="离席时间应为 1 至 60 分钟的整数。";
        draft.ForceBreak=forceBreak.On();
        if(int.TryParse(popupSeconds.Text,out int seconds) && seconds>=10 && seconds<=600)draft.PopupSeconds=seconds;
        else if(!draft.ForceBreak)error="普通弹窗停留时间应为 10 至 600 秒的整数。";
        if(int.TryParse(breakSeconds.Text,out int duration) && duration>=1 && duration<=3600)draft.BreakSeconds=duration;
        else if(draft.ForceBreak)error="每次休息时间应为 1 至 3600 秒的整数。";
        if(error==null)return true;
        MessageBox.Show(this,error,Title);return false;
    }
    void Draw() {
        list.Children.Clear();
        string days=draft.Days==127?"每天":draft.Days==31?"周一至周五":string.Join("、","一二三四五六日".Where((c,i)=>(draft.Days&(1<<i))!=0).Select(c=>"周"+c));
        summary.Text=$"{days}    {Clock.Format(draft.Start)} – {Clock.Format(draft.End)}"+(draft.Quiet?$"    ·    午休 {Clock.Format(draft.QuietStart)} – {Clock.Format(draft.QuietEnd)}":"");
        summary.MaxWidth=430;summary.HorizontalAlignment=HorizontalAlignment.Left;summary.ToolTip=summary.Text;
        foreach(var r in draft.Items) {
            var toggle=Toggle("启用或停用"+r.Name,r.Enabled);
            var next=T("",14,Grey,true);
            var badge=Badge(r.Kind).Gap(r:16);
            var name=T(r.Name,16,Ink,true);
            Action refresh=()=> {
                r.Enabled=toggle.On();
                badge.Opacity=r.Enabled?1:0.5;
                name.Foreground=Color(r.Enabled?Ink:Grey);
                next.Text=r.Enabled?Clock.Label(r.Upcoming(draft,Clock.Now)):"已停用";
                next.Foreground=Color(r.Enabled?Green:Grey);
            };
            toggle.Click+=(o,e)=>refresh(); refresh();
            var desc=T(r.Rule+(r.Own?"  ·  独立时段":""),13,Grey).Gap(t:5);desc.ToolTip=desc.Text;
            var upcoming=Col(T("下次提醒",12,Grey),next.Gap(t:4));upcoming.Width=142;
            list.Children.Add(Card(Pair(Col(name,desc),
                Row(upcoming.Gap(10),B("编辑",()=>Edit(r,false),3).Gap(r:16),toggle),badge),18).Gap(b:10));
        }
        if(draft.Items.Count==0)list.Children.Add(T("还没有提醒，点击右上角新增。",14,Grey).Gap(t:30));
    }
    public void Add() {if(ReadTime()) Edit(new Reminder(),true);}
    void Edit(Reminder r,bool adding) {
        var dialog=new Editor(draft,r,adding){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        if(dialog.Remove) draft.Items.Remove(r);
        else if(adding)draft.Items.Add(r);
        MarkChanged();
        Switch(0);
    }
    void Try() {
        if(!ReadTime())return;
        if(!draft.Items.Any(r=>r.Enabled)) {MessageBox.Show(this,"请先开启一项提醒。",Title);return;}
        trial(draft.Copy());
    }
    void Save() {
        if(!ReadTime())return;
        var bad=draft.Items.FirstOrDefault(r=>r.Enabled && r.Next(draft,Clock.Now)==DateTime.MaxValue);
        if(bad!=null) {MessageBox.Show(this,"「"+bad.Name+"」没有可用的提醒时间，请检查生效时段、午休时间或间隔。",Title);return;}
        // Editing continues after saving. Never share the mutable draft with the scheduler.
        if(!commit(draft.Copy(),run.On()))return;
        if(first){Close();return;}
        status.Text=focus.Body.Visibility==Visibility.Visible?"已保存 · 自动识别设置已生效":
            draft.ForceBreak?"已保存 · 每次休息 "+draft.BreakDuration+" 秒":"已保存 · 普通弹窗 "+draft.PopupDuration+" 秒";
        status.Foreground=Color(Green);
    }
}
}
