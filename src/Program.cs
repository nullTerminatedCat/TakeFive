using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using static Rest.UI;

[assembly:AssemblyVersion("1.3.1.0")]
[assembly:AssemblyFileVersion("1.3.1.0")]
[assembly:AssemblyProduct("TakeFive")]

namespace Rest {
static class Program {
    [STAThread] public static void Main() {
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Rest.Healthy.F8B2D9.Settings",out bool first)) {
            if(!first) {signal.Set();return;}
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try {
                Theme();
                using(var host=new Host(signal)) {
                    host.Start();
                    app.Run();
                }
            } catch(Exception ex) {
                MessageBox.Show("无法继续运行。\n"+ex.Message,"歇一会儿",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }
}

static class Startup {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run", Name="RestHealthyReminder";
    public static bool Enabled {
        get {using(var key=Registry.CurrentUser.OpenSubKey(Key)) return key?.GetValue(Name)!=null;}
        set {
            using(var key=Registry.CurrentUser.CreateSubKey(Key)) {
                if(value)key.SetValue(Name,"\""+Assembly.GetExecutingAssembly().Location+"\"");
                else key.DeleteValue(Name,false);
            }
        }
    }
}

sealed class Host : IDisposable {
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
    readonly EventWaitHandle signal;
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    readonly Store store;
    readonly string historyFile;
    PathHotkey hotkey;
    QuickOpen opener;
    readonly IdleMonitor idle=new IdleMonitor();
    readonly FocusDetector focus=new FocusDetector();
    Plan plan;
    DateTime last=Clock.Now;
    Settings settings;
    Today today;
    Pet pet;
    readonly System.Diagnostics.Stopwatch signTime=new System.Diagnostics.Stopwatch();
    string signText;
    int signSeconds;
    string petHint;
    Toast toast;
    Window preview;
    BreakWarning warning;
    BreakSession rest;
    bool started,exiting,locked,sleeping,saveFailed;

    public Host(EventWaitHandle signal,string file=null) {
        this.signal=signal;
        if(file==null)file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HealthyRest","plan.xml");
        store=new Store(file);
        historyFile=Path.Combine(Path.GetDirectoryName(file),"recent-paths.txt");
        started=File.Exists(file);
        plan=started?store.Load():Plan.Defaults();
        plan.Roll(Clock.Now);
        foreach(var r in plan.Items.Where(r=>r.Later<=last))r.Later=default;
    }
    public void Start() {
        hotkey=new PathHotkey(ShowPaths);
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left)ShowToday();};
        menu.Font=new System.Drawing.Font("Microsoft YaHei UI",10);
        menu.Opening+=(o,e)=>{BuildMenu();e.Cancel=false;};
        UpdateFocus();BuildMenu();Hint();
        tray.Visible=true;
        SystemEvents.SessionSwitch+=Session;
        SystemEvents.PowerModeChanged+=Power;
        SystemEvents.TimeChanged+=TimeChanged;
        SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        timer.Tick+=(o,e)=>Pump();
        timer.Start();
        if(!started)Open();
    }
    internal Forms.ContextMenuStrip BuildMenu() {
        foreach(var item in menu.Items.Cast<Forms.ToolStripItem>().ToArray())item.Dispose();
        menu.Items.Clear();
        void Add(string label,Action click) {
            menu.Items.Add(label,null,(o,e)=>ui.BeginInvoke(click));
        }
        Add("快速打开    "+(hotkey?.Active==true?"Ctrl + Alt + O":"快捷键被占用"),ShowPaths);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Add("今日提醒",ShowToday);
        Add("习惯记录",ShowHistory);
        Add("休息花园",ShowGarden);
        Add("新增提醒",()=>Open(true));
        menu.Items.Add(new Forms.ToolStripSeparator());
        if(started) {
            if(plan.TimedMode(Clock.Now)) {
                Add("结束"+Plan.ModeName(plan.Mode)+" · "+Clock.Label(plan.ModeUntil),()=>SetMode(FocusMode.None,default));
                Add("延长 15 分钟",()=>SetMode(plan.Mode,plan.ModeUntil.AddMinutes(15)));
            }
            foreach(var mode in new[]{FocusMode.Game,FocusMode.Meeting}) {
                var group=new Forms.ToolStripMenuItem(Plan.ModeName(mode)){Checked=plan.Automatic==mode || (mode==plan.Mode && plan.TimedMode(Clock.Now))};
                foreach(int minutes in Plan.Presets(mode))
                    group.DropDownItems.Add(Plan.DurationLabel(minutes),null,(o,e)=>ui.BeginInvoke(new Action(()=>SetMode(mode,Clock.Now.AddMinutes(minutes)))));
                menu.Items.Add(group);
            }
            Add("游戏与会议设置",()=>{Open();settings?.ShowFocus();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            if(plan.PauseUntil>Clock.Now) Add("恢复提醒 · 原定 "+Clock.Label(plan.PauseUntil),()=>Pause(default));
            else {
                Add("暂停 30 分钟",()=>Pause(Clock.Now.AddMinutes(30)));
                Add("暂停 1 小时",()=>Pause(Clock.Now.AddHours(1)));
                Add("暂停到指定时间…",PauseDialog);
                Add("今天不再提醒",()=>Pause(Clock.Now.Date.AddDays(1)));
            }
            menu.Items.Add(new Forms.ToolStripSeparator());
        }
        Add("提醒设置",()=>Open());
        Add("支持作者",()=>{
            if(exiting || locked || sleeping || rest!=null)return;
            today?.Close();
            SupportWindow.Open();
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        Add("退出",Quit);
        return menu;
    }
    internal void SetMode(FocusMode mode,DateTime until) {
        if(!started)return;
        plan.SetMode(mode,until);
        UpdateFocus(true);
    }
    void UpdateFocus(bool changed=false) {
        if(!started)return;
        var now=Clock.Now;
        if(plan.Mode!=FocusMode.None && !plan.TimedMode(now)) {
            plan.SetMode(FocusMode.None,default);
            changed=true;
        }
        var detected=rest==null?focus.Poll(plan):FocusMode.None;
        if(!changed && detected==plan.Automatic)return;
        plan.Automatic=detected;
        if(plan.Focused(now)) {
            if(warning!=null)plan.Withdraw(warning.Tasks);
            if(toast!=null)plan.Withdraw(toast.VisibleTasks);
            toast?.Close();CancelNotices();
        }
        Save();Hint();today?.Draw();
    }
    void PauseDialog() {
        var w=new Window();
        UI.WindowStyle(w,"暂停到指定时间",330);
        var box=Box(Clock.Format(Clock.Minute(Clock.Now.AddHours(1))),92,5);
        w.Content=Col(T("输入恢复时间，已过的时刻按明天算。",13,Grey),
            Pair(box,B("确认暂停",()=>{
                int m=Clock.Parse(box.Text);
                if(m<0){MessageBox.Show(w,"请填写有效时间，例如 14:30。");return;}
                var until=Clock.Now.Date.AddMinutes(m);
                Pause(until>Clock.Now?until:until.AddDays(1)); w.Close();
            },1)).Gap(t:16)).Gap(18,18,18,18);
        w.ShowDialog();
    }
    void Pause(DateTime until) {
        plan.PauseUntil=until;
        foreach(var r in plan.Items.Where(r=>r.Later<until))r.Later=default;
        plan.Habits.Retain(plan.Items);
        toast?.Close();
        CancelNotices();
        Save(); Hint(); today?.Draw();
    }
    void ShowPaths() {
        if(exiting || locked || sleeping || rest!=null)return;
        today?.Close();
        if(opener==null) {
            opener=new QuickOpen(new PathHistory(historyFile),hotkey.Active);
            opener.Closed+=(o,e)=>opener=null;
        }
        opener.Summon();
    }
    void Open(bool add=false) {
        today?.Close();
        if(settings==null) {
            settings=new Settings(plan,!started,Startup.Enabled,Commit,Trial,SetMode);
            settings.Closed+=(o,e)=>{
                settings=null;
                preview?.Close();
                if(!started && !exiting)Quit();
            };
            settings.Show();
        }
        if(settings==null)return;
        settings.WindowState=WindowState.Normal;
        settings.Activate();
        if(add && settings.IsEnabled)settings.Add();
    }
    void ShowHistory() {
        Open();
        settings?.ShowHistory();
    }
    void ShowGarden() {
        Open();
        settings?.ShowGarden();
    }
    internal void ShowToday() {
        if(!started){Open();return;}
        if(today!=null){today.Close();return;}
        today=new Today(plan,()=>{Save();Hint();Sync();},()=>Open(),ShowHistory,ShowGarden);
        today.Closed+=(o,e)=>today=null;
        today.Show();
        today.Activate();
    }
    bool Commit(Plan next,bool startup) {
        // A reminder may have been handled while the settings window was open.
        next.Roll(Clock.Now);
        next.PauseUntil=plan.PauseUntil;
        next.SetMode(plan.Mode,plan.ModeUntil);
        next.Automatic=plan.Automatic;
        next.IntervalAnchor=next.SmartIdle?plan.IntervalAnchor:default;
        next.PetX=plan.PetX;next.PetY=plan.PetY;
        next.LastBreakEnd=plan.LastBreakEnd;
        next.LongNext=next.Alternate && plan.Alternate && plan.LongNext;
        foreach(var r in next.Items) {
            var old=plan.Items.FirstOrDefault(x=>x.Id==r.Id);
            if(old==null)continue;
            r.Count=old.Count;r.Day=old.Day;r.Fired=old.Fired;
            bool keep=r.Enabled && old.Enabled && !r.Passive && r.Rule==old.Rule && r.Begin(next)==old.Begin(plan);
            r.Completed=keep?old.Completed:default;
            r.Pending=keep && old.Pending;
            r.Skip=keep?old.Skip:default;
            r.Later=keep && old.Later>Clock.Now && r.Active(next,old.Later) &&
                (!next.Silent(old.Later) || next.TimedMode(old.Later))?old.Later:default;
        }
        next.Habits=plan.Habits.Copy();
        next.Habits.Rollover(Clock.Now);
        next.Habits.Retain(next.Items);
        try {
            if(startup!=Startup.Enabled)Startup.Enabled=startup;
            store.Save(next);
        } catch(Exception e) {MessageBox.Show(settings,"保存失败，请检查设置和目录权限。\n"+e.Message,"歇一会儿");return false;}
        var showing=warning?.Tasks ?? toast?.VisibleTasks;
        var pending=showing?.Select(r=>r.Id).ToArray();
        bool refreshingTrial=preview!=null;
        today?.Close();toast?.Close();CancelNotices();
        plan=next;started=true;last=Clock.Now;UpdateFocus();CheckIdle();Hint();
        if(plan.Focused(last)) {
            if(pending!=null) {
                plan.Withdraw(plan.Items.Where(r=>pending.Contains(r.Id)));
                Save();Hint();
            }
            return true;
        }
        if(pending!=null && !idle.Away && !plan.Silent(last)) {
            var items=plan.Items.Where(r=>r.Pending && pending.Contains(r.Id) && r.Active(plan,last)).ToArray();
            if(items.Length>0) {
                Deliver(items);
            }
        } else if(refreshingTrial && plan.Items.Any(r=>r.Enabled))Trial(plan.Copy());
        return true;
    }
    void Save() {
        if(!started)return;
        try {store.Save(plan);saveFailed=false;}
        catch(Exception e) {
            if(!saveFailed)MessageBox.Show("无法保存今日记录。\n"+e.Message,"歇一会儿");
            saveFailed=true;
        }
    }
    internal void Trial(Plan draft) {
        if(warning!=null || rest!=null || plan.Focused(Clock.Now))return;
        preview?.Close();
        EndSign();
        var items=draft.Items.Where(r=>r.Enabled && !r.Passive).ToList();
        if(items.Count==0) {
            var sign=draft.Items.FirstOrDefault(r=>r.Enabled && r.Passive);
            if(sign!=null)ShowSign(draft,sign);
            return;
        }
        int duration=draft.RoundSeconds(items,DateTime.Now,true);
        if(duration>0) {
            preview=new BreakWarning(draft,items,true,accept=>{
                if(accept)StartBreak(draft,items,true,duration,false);
            },duration);
        } else preview=new Toast(draft,items,()=>{},true);
        preview.Closed+=(o,e)=>preview=null;
        preview.Show();
    }
    void CancelNotices() {
        EndSign();
        warning?.Close();
        preview?.Close();
    }
    void StartBreak(Plan p,List<Reminder> items,bool trial,int duration,bool longRest) {
        if(rest!=null || exiting || locked || sleeping)return;
        UpdateFocus();
        if(plan.Focused(Clock.Now)) {
            if(!trial){plan.Withdraw(items);Save();Hint();today?.Draw();}
            return;
        }
        if(!trial && (CheckIdle() || p.Silent(Clock.Now)))return;
        today?.Close();
        opener?.Close();
        pet?.Hide();
        var round=trial?null:plan.Habits.TakeBreak(items);
        if(round!=null)Save();
        rest=new BreakSession(duration,()=>{
            bool completed=rest.Completed;
            rest=null;
            idle.EndRest();
            if(trial || !completed)return;
            plan.FinishRest(DateTime.Now,longRest);
            plan.Habits.FinishBreak(round);
            Save();Hint();today?.Draw();
        });
        rest.Start(BreakWarning.Describe(p,items),trial,p.Wallpaper);
    }
    internal void Deliver(IEnumerable<Reminder> due) {
        var items=due.Where(r=>!r.Passive).ToList();
        var now=DateTime.Now;
        int duration=plan.RoundSeconds(items,now);
        if(duration>0) {
            EndSign();
            toast?.Close();
            Warn(items,duration,plan.IsLongTurn(now));
            return;
        }
        var sign=due.Where(r=>r.Passive).OrderByDescending(r=>r.Duration).FirstOrDefault();
        if(sign!=null && warning==null)ShowSign(plan,sign);
        if(items.Count>0)ShowToast(toast==null?items:toast.VisibleTasks.Concat(items));
    }
    void Warn(List<Reminder> items,int duration,bool longRest) {
        preview?.Close();
        warning?.Close();
        warning=new BreakWarning(plan,items,false,accept=>{
            var pending=items.Where(x=>x.Pending).ToList();
            if(pending.Count==0)return;
            if(accept && pending.Any(x=>x.CanForce))StartBreak(plan,pending,false,duration,longRest);
            else if(accept)ShowToast(pending);
            else {
                foreach(var r in pending)plan.Dismiss(r);
                Save();Hint();today?.Draw();
            }
        },duration,longRest);
        warning.Closed+=(o,e)=>warning=null;
        warning.Show();
    }
    void ShowToast(IEnumerable<Reminder> due) {
        var items=due.Distinct().ToArray();
        toast?.Close();
        if(items.Length==0)return;
        toast=new Toast(plan,items,()=>{Save();Hint();today?.Draw();});
        toast.Closed+=(o,e)=>toast=null;
        toast.Show();
    }
    void Sync() {
        if(toast!=null)ShowToast(toast.VisibleTasks.Where(r=>r.Pending));
        if(warning!=null && !warning.Tasks.Any(r=>r.Pending))warning.Close();
    }
    void ShowSign(Plan p,Reminder r) {
        signText=p.Private?"放松一下":string.IsNullOrWhiteSpace(r.Text)?r.Name:r.Text;
        signSeconds=r.Duration;
        signTime.Restart();
        SyncPet();
    }
    void EndSign() {
        if(!signTime.IsRunning)return;
        signTime.Reset();
        pet?.ShowSign(null,0,0);
        if(!plan.DesktopPet)pet?.Close();
    }
    void SyncPet() {
        int left=signSeconds-(int)signTime.Elapsed.TotalSeconds;
        if(signTime.IsRunning && (left<=0 || plan.Silent(Clock.Now) || plan.Focused(Clock.Now) ||
           locked || sleeping || idle.Away || rest!=null || Native.Full()))EndSign();
        if(!started || (!plan.DesktopPet && !signTime.IsRunning) || exiting) {
            pet?.Close();pet=null;
            return;
        }
        if(locked || sleeping || idle.Away || plan.Focused(Clock.Now) || rest!=null || Native.Full()) {
            if(pet!=null && pet.IsVisible)pet.Hide();
            return;
        }
        if(pet==null) {
            pet=new Pet(plan,(x,y)=>{plan.PetX=x;plan.PetY=y;Save();},ShowGarden,()=>Open(),ShowToday);
            pet.Closed+=(o,e)=>pet=null;
        }
        if(!pet.IsVisible)pet.Show();
        pet.Update(plan,petHint);
        if(signTime.IsRunning)pet.ShowSign(signText,left,signSeconds);
    }
    void Hint() {
        settings?.RefreshFocus(plan);
        settings?.RefreshHabits(plan.Habits,plan.IntervalAnchor);
        var now=Clock.Now;
        var r=plan.Items.Where(x=>x.Enabled).OrderBy(x=>x.Upcoming(plan,now)).FirstOrDefault();
        var next=r?.Upcoming(plan,now)??DateTime.MaxValue;
        string tip=!started?"请先设置提醒":plan.Focused(now)?plan.FocusLabel(now):plan.PauseUntil>now?"暂停至 "+Clock.Label(plan.PauseUntil):
            idle.Away?"离席中 · 回来后重新计时":next==DateTime.MaxValue?"暂无提醒":Clock.Label(next)+" · "+(plan.Private?"该休息一下了":r.Name);
        int count=plan.Items.Count(x=>x.Pending);
        if(count>0 && !plan.Focused(now))tip+=" · 待处理 "+count;
        tray.Text="歇一会儿 · "+tip;
        petHint=started && plan.PauseUntil<=now && !idle.Away && next!=DateTime.MaxValue?"下次提醒  "+tip:tip;
        SyncPet();
    }
    bool CheckIdle() {
        if(started && rest==null && idle.Poll(plan,locked||sleeping)) {
            if(idle.Away){toast?.Close();CancelNotices();}
            Save();Hint();today?.Draw();
        }
        return idle.Away;
    }
    void Pump() {
        if(signal.WaitOne(0))Open();
        UpdateFocus();
        bool away=CheckIdle();
        if(plan.DesktopPet || signTime.IsRunning)SyncPet();
        var now=Clock.Now;
        if(!started || last==now)return;
        bool gap=last.AddMinutes(1)!=now;
        last=now;
        bool blocked=away||locked||sleeping||gap||rest!=null||plan.Focused(now);
        bool changed=plan.Roll(now);
        bool hadLater=plan.Items.Any(r=>r.Later!=default && r.Later<=now);
        var due=plan.Tick(now,blocked);
        if(blocked||plan.Silent(now)||changed) {toast?.Close();warning?.Close();}
        if(due.Count>0)Deliver(due);
        if(changed || due.Count>0 || hadLater || saveFailed)Save();
        Hint();today?.Draw();
    }
    void ResetClock() {
        if(locked || sleeping)opener?.Close();
        UpdateFocus();
        CheckIdle();
        last=Clock.Now;
        plan.Roll(last);
        toast?.Close();CancelNotices();
        Hint();today?.Draw();
    }
    void Session(object sender,SessionSwitchEventArgs e) {
        ui.BeginInvoke(new Action(()=>{
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect ||
               e.Reason==SessionSwitchReason.ConsoleDisconnect)locked=true;
            else if(e.Reason==SessionSwitchReason.SessionUnlock || e.Reason==SessionSwitchReason.RemoteConnect ||
               e.Reason==SessionSwitchReason.ConsoleConnect)locked=false;
            ResetClock();
        }));
    }
    void Power(object sender,PowerModeChangedEventArgs e) {
        if(e.Mode==PowerModes.StatusChange)return;
        ui.BeginInvoke(new Action(()=>{sleeping=e.Mode==PowerModes.Suspend;ResetClock();}));
    }
    void TimeChanged(object sender,EventArgs e) => ui.BeginInvoke(new Action(()=>{
        TimeZoneInfo.ClearCachedData();ResetClock();
    }));
    void DisplaysChanged(object sender,EventArgs e) => ui.BeginInvoke(new Action(()=>{
        pet?.Close();
        CancelNotices();
        rest?.Stop();
    }));
    void Quit() {
        exiting=true;
        CancelNotices();
        rest?.Stop();
        tray.Visible=false;
        Application.Current.Shutdown();
    }
    public void Dispose() {
        timer.Stop();
        hotkey?.Dispose();
        SystemEvents.SessionSwitch-=Session;
        SystemEvents.PowerModeChanged-=Power;
        SystemEvents.TimeChanged-=TimeChanged;
        SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
        rest?.Stop();
        tray.Visible=false;
        tray.Icon?.Dispose();tray.Dispose();menu.Dispose();
    }
}
}
