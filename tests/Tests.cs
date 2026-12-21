using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;

namespace Rest {
class Tests {
    static int count;
    static void Check(bool ok,string message) {
        if(!ok) throw new Exception("FAILED: "+message);
        Console.WriteLine("OK "+message);count++;
    }
    static DateTime At(int h,int m=0) => new DateTime(2026,12,14,h,m,0);
    [STAThread] public static int Main(string[] args) {
        try {
            Logic();
            HabitChecks();
            IdleAndGarden();
            FocusChecks();
            PathChecks();
            RestChecks();
            if(args.Contains("themes"))Themes();
            if(args.Contains("ui") || args.Contains("desktop"))Visuals(args.Contains("desktop"));
            Console.WriteLine($"Passed {count} checks.");
            return 0;
        } catch(Exception e) {
            var cause=e.GetBaseException();
            Console.WriteLine(cause.GetType().FullName+" "+cause.Message);
            Console.WriteLine(cause.StackTrace);
            return 1;
        }
    }
    static Plan SampleSchedule() => new Plan {
        Items = new List<Reminder> {
            new Reminder(), new Reminder { Times="10:30 15:30" },
            new Reminder { Enabled=false }, new Reminder { Enabled=false }
        }
    };
    static void Logic() {
        var p=Plan.Defaults();
        Check(!p.ForceBreak && p.PopupDuration==60 && p.BreakDuration==300,"normal 60 seconds, force break off");
        var oldPath=Path.GetFullPath("build/older-plan.xml");
        File.WriteAllText(oldPath,"<Plan><Start>570</Start><CenterPopup>true</CenterPopup></Plan>");
        var prior=new Store(oldPath).Load();
        Check(prior.CenterPopup && !prior.ForceBreak && prior.PopupDuration==60 && prior.BreakDuration==300,"old plan migration");
        prior.BreakSeconds=-1;prior.PopupSeconds=99999;
        Check(prior.BreakDuration==1 && prior.PopupDuration==600,"duration bounds");
        Check(p.Start==570 && p.End==1110 && p.Days==31 && p.Quiet && p.QuietStart==690 &&
            p.QuietEnd==780 && p.Nearby && p.Plant && !p.Private && !p.FullScreen,"first-run hours and preferences");
        Check(p.Items.Count==4 && p.Items.All(r=>r.Enabled && !r.Own && !r.Reset) &&
            p.Items[0].Minutes==60 && p.Items[1].Times=="10:30 15:30 17:30" &&
            p.Items[2].Minutes==90 && p.Items[3].Minutes==45,"first-run reminder rules");
        Check(p.Tick(At(10,30),false).Count==2 && !p.Tick(At(11,30),false).Any() &&
            p.Items[0].Next(p,At(11,30))==At(13,30) && p.Tick(At(17,30),false).Contains(p.Items[1]),
            "first-run schedule respects lunch and last fixed time");
        p=SampleSchedule();
        var water=p.Items[0];var fixedTask=p.Items[1];
        Check(Clock.Normalize("15:30，10:30 10:30 9：00")=="09:00 10:30 15:30","sort and normalize");
        Check(Clock.Normalize("25:00")==null && Clock.Normalize("10:63")==null && Clock.Normalize("24:00")==null, "invalid times");
        Check(water.Next(p,At(9))==At(10) && water.Next(p,At(10,20))==At(11),"hourly start");
        Check(fixedTask.Next(p,At(10,30))==At(15,30),"fixed schedule");
        Check(water.Next(p,At(17))==At(10).AddDays(1),"exclusive end");
        Check(p.Tick(At(10),false).Single()==water,"first due");
        Check(!p.Tick(At(10),false).Any(),"clock repeat suppressed");
        water.Snooze(p,At(10),10);
        Check(!water.Pending && water.Upcoming(p,At(10))==At(10,10),"snooze");
        Check(p.Tick(At(10,10),false).Single()==water,"snooze delivered");
        water.Finish(At(10,10));
        Check(water.Count==1 && water.Next(p,At(10,10))==At(11),"unchanged anchor");
        water.Reset=true;
        Check(water.Next(p,At(10,10))==At(11,10),"completion anchor");
        water.Reset=false;
        water.Snooze(p,At(10,55),10);
        Check(water.Later==default && water.Upcoming(p,At(10,55))==At(11),"collision");
        water.Finish(At(10,56),At(11));
        Check(p.Tick(At(11),false).Count==0 && water.Next(p,At(11))==At(12),"early completion");
        p.Quiet=true;
        Check(p.Tick(At(12),false).Count==0 && water.Next(p,At(12))==At(14),"lunch");
        Check(water.SnoozeTime(p,At(11,55),10)==At(14),"snooze into lunch");
        p.PauseUntil=At(15);
        Check(p.Tick(At(14),false).Count==0 && water.Next(p,At(14))==At(15),"manual pause");
        Check(!p.Tick(At(15),true).Any() && !p.Tick(At(15),false).Any(),"lock and resume");
        fixedTask.Times="16:00";
        Check(p.Tick(At(16),false).Count==2 && water.Pending && fixedTask.Pending,"two due");
        fixedTask.Finish(At(16));
        Check(water.Pending && !fixedTask.Pending,"independent completion");
        water.Snooze(p,At(16),15);
        var store=new Store(Path.GetFullPath("build/test-plan.xml"));
        store.Save(p);store.Save(p);
        p=store.Load();
        Check(p.Items.Count==4 && p.Items[0].Later==At(16,15) && p.Items[1].Count==1 && p.PauseUntil==At(15),"saved and restored");
        p.Tick(At(16,15),false);
        p.Roll(At(0).AddDays(1));
        Check(p.Items.All(r=>r.Count==0 && !r.Pending && r.Fired.Count==0),"midnight");
        p=SampleSchedule();water=p.Items[0];
        p.Days=31;
        Check(water.Next(p,At(17).AddDays(4))==At(10).AddDays(7),"weekdays");
        water.Own=true;water.Days=32;water.Start=480;water.End=600;
        Check(water.Next(p,At(17))==At(9).AddDays(5),"override");
        water.End=540;
        Check(water.Next(p,At(17))==DateTime.MaxValue,"unreachable window");
        p=SampleSchedule();p.Nearby=true;
        p.Items[2].Enabled=true;p.Items[2].Minutes=65;
        p.Items[1].Times="10:03";
        Check(p.Tick(At(10),false).Count==2 && p.Items[2].Skip==At(10,5) && !p.Items[1].Pending,"nearby only intervals");
        Check(!p.Tick(At(10,5),false).Any(),"avoid duplicate nearby");
        p.Start=0;p.End=1440;p.Items[1].Times="00:00 23:59";
        Check(p.Items[1].Next(p,At(23,59))==At(0).AddDays(1),"full day midnight");
        using(var a=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Rest.Test."+System.Diagnostics.Process.GetCurrentProcess().Id,out bool first))
        using(var b=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Rest.Test."+System.Diagnostics.Process.GetCurrentProcess().Id,out bool second)) {
            b.Set();
            Check(first && !second && a.WaitOne(0),"single instance signaling");
        }
    }
    static void HabitChecks() {
        var p=Plan.Defaults();
        var h=p.Habits;
        var monday=At(10,30);
        Check(h.On(monday).Score==null && HabitView.Theme(null)==4,"no invented score on empty days");
        var group=p.Tick(monday,false);
        Check(group.Count==2 && h.Open.Count==1,"one opportunity for simultaneous tasks");
        p.Complete(group[0],monday.AddMinutes(5));p.Complete(group[1],monday.AddMinutes(6));
        Check(h.On(monday).Score==100 && h.Points==10 && h.Streak==1,"no double points for merged tasks");
        var next=p.Tick(At(11),false);
        Check(next.Count==2,"scheduled simultaneous intervals");
        foreach(var item in next)p.Dismiss(item);
        Check(h.On(monday).Score==50 && h.Points==10 && h.Streak==0 && h.Best==1,"refusal resets streak but retains earnings");
        p.Tick(At(12),false);p.Tick(At(13,30),true);
        Check(h.Open.Count==0 && h.On(monday).Total==2,"quiet and blocked reminders excluded");
        p=SampleSchedule();h=p.Habits;
        var r=p.Tick(At(10),false).Single();
        r.Snooze(p,At(10),5);
        p.Tick(At(10,5),false);
        p.Complete(r,At(10,5));
        Check(h.On(monday).Score==70 && h.Points==7,"snooze counts once with partial credit");
        p.Complete(r,At(10,55),At(11));p.Complete(r,At(10,55),At(11));
        Check(h.On(monday).Score==85 && h.Points==17 && h.Streak==2,"early completion single credit");
        p.Tick(At(12),false);
        p.Tick(At(13),false);
        Check(h.On(monday).Skipped==1 && h.Open.Count==1,"overdue replaced opportunity");
        var store=new Store(Path.GetFullPath("build/habit-check.xml"));
        store.Save(p);p=store.Load();h=p.Habits;
        Check(h.Open.Count==1 && h.Points==17 && h.Best==2,"restore history and outstanding round");
        p.Roll(monday.AddDays(1));
        Check(h.On(monday).Skipped==2 && h.On(monday.AddDays(1)).Score==null,"midnight settles outstanding round");
        p=Plan.Defaults();p.ForceBreak=true;
        group=p.Tick(monday,false);
        var round=p.Habits.TakeBreak(group);
        p.Habits.FinishBreak(round);
        Check(p.Habits.Points==10 && group.All(x=>x.Pending && x.Count==0),"full break rewards rest without inventing task completions");
        foreach(var item in group)p.Complete(item,monday);
        Check(p.Habits.Points==10 && p.Habits.Open.Count==0,"manual task confirmations after force break do not award twice");
        Check(new[]{0,59,60,79,80,94,95,100}.Select(x=>HabitView.Theme(x)).SequenceEqual(new[]{0,0,1,1,2,2,3,3}),"scene score boundaries");
    }
    static void IdleAndGarden() {
        var old=new Store(Path.GetFullPath("build/older-plan.xml")).Load();
        Check(old.SmartIdle && old.IdleThreshold==5 && old.Plant && old.PlantIndex==0,"safe defaults for old XML");
        var p=SampleSchedule();
        var water=p.Items[0];
        var fixedTask=p.Items[1];
        var idle=new IdleMonitor();
        new IdleMonitor().Poll(p.Copy(),false);
        Check(!idle.Observe(p,At(9,59),300000,299999,false) && !idle.Away,"short pauses ignored");
        p.Tick(At(10),false);
        Check(idle.Observe(p,At(10,2),600000,300000,false) && idle.Away && !water.Pending &&
            !p.Habits.Open.Any(),"unseen reminder withdrawn at threshold");
        Check(!idle.Observe(p,At(10,10),1080000,780000,false) && idle.Away,"long absence entered once");
        Check(idle.Observe(p,At(10,20).AddSeconds(37),1717000,200,false) && !idle.Away &&
            water.Next(p,At(10,20))==At(11,20) && fixedTask.Next(p,At(10,20))==At(10,30),"return anchors intervals only");
        Check(!idle.Observe(p,At(10,21),1740000,1000,false) && p.IntervalAnchor==At(10,20) &&
            p.Habits.Points==0 && p.Habits.On(At(10)).Total==0 && water.Count==0,"no repeated reset or invented points");
        Check(p.Tick(At(10,30),false).Single()==fixedTask && !p.Tick(At(11),false).Any() &&
            p.Tick(At(11,20),false).Single()==water,"actual schedule agrees with next time");
        water.Snooze(p,At(11,20),30);
        idle.Observe(p,At(11,21),6000000,0,true);
        idle.Observe(p,At(11,29),6480000,0,false);
        Check(water.Upcoming(p,At(11,29))==At(12,29) && fixedTask.Pending && p.IntervalAnchor==At(11,29),
            "resume after suspend cancels interval snooze and retains prior fixed task");
        water.Reset=true;water.Completed=At(11,40);
        Check(water.Next(p,At(11,40))==At(12,40),"later completion takes precedence");
        p.Habits.Points=5310;p.PlantIndex=1;
        var store=new Store(Path.GetFullPath("build/garden.xml"));
        store.Save(p);p=store.Load();
        Check(p.IntervalAnchor==At(11,29) && Garden.Selected(p)==1 &&
            Garden.Stage(Garden.Growth(p.Habits.Points,1))==2,"return and tree selection survive restart");
        p.Roll(At(10).AddDays(1));
        Check(p.Items[0].Next(p,At(18))==At(10).AddDays(1) && p.IntervalAnchor==default,
            "new day resets the interval anchor");
        p=SampleSchedule();p.IdleMinutes=1;
        idle.Observe(p,At(10),7000000,60000,false);
        Check(idle.Away && !p.Tick(At(10),idle.Away).Any() && !p.Habits.Open.Any(),"custom threshold blocks due round");
        p.SmartIdle=false;
        idle.Observe(p,At(10,1),7060000,0,false);
        Check(!idle.Away && p.IntervalAnchor==default && !idle.Observe(p,At(11),9000000,999999,false),
            "disabling while away does not create a return");
        Check(new[]{0,99,100,299,300,799,800,1499,1500,2999,3000,4999,5000}.Select(Garden.Stage)
            .SequenceEqual(new[]{0,0,1,1,2,2,3,3,4,4,5,5,6}),"seven garden growth stages");
        p.PlantIndex=2;p.Habits.Points=5000;
        Check(Garden.Selected(p)==1 && Garden.Growth(5000,0)==5000 && Garden.Growth(5000,1)==0 &&
            Garden.Growth(16000,2)==5000,"mature trees retained, locked trees cannot be pinned");
        var messages=new PetMessages();
        var lines=Enumerable.Range(0,32).Select(i=>messages.Next()).ToArray();
        Check(lines.Take(16).Distinct().Count()==16 && lines.Skip(16).Distinct().Count()==16 &&
            lines[15]!=lines[16] && lines.All(s=>s.Length<=12),"sixteen non-repeating short encouragements per cycle");
    }
    static void FocusChecks() {
        var p=SampleSchedule();
        var detector=new FocusDetector();
        Check(Enum.IsDefined(typeof(FocusMode),new FocusDetector().Poll(p)),"read actual Windows notification state");
        var old=new Store(Path.GetFullPath("build/older-plan.xml")).Load();
        Check(old.AutoGame && old.AutoMeeting && old.Mode==FocusMode.None && !old.FullScreen,"old plans keep full screen preference and acquire automatic modes");
        Check(detector.Observe(p,0,true,At(10))==FocusMode.None,"ordinary full screen follows existing opt-in");
        Check(detector.Observe(p,FocusDetector.Direct3D,false,At(10))==FocusMode.Game,"exclusive game detected");
        Check(detector.Observe(p,0,false,At(10).AddSeconds(14))==FocusMode.Game &&
            detector.Observe(p,0,false,At(10).AddSeconds(15))==FocusMode.None,"brief task switching protected, then auto release");
        p.FullScreen=true;
        var screenDetector=new FocusDetector();
        screenDetector.Observe(p,0,true,At(10));
        p.FullScreen=false;
        Check(screenDetector.Observe(p,0,true,At(10))==FocusMode.None,"turning off generic fullscreen releases its hold");
        p.FullScreen=true;
        Check(detector.Observe(p,0,true,At(11))==FocusMode.Game &&
            detector.Observe(p,FocusDetector.Presenting,true,At(11))==FocusMode.Meeting,"presentation wins over ordinary full screen");
        p.AutoMeeting=p.AutoGame=p.FullScreen=false;
        Check(detector.Observe(p,FocusDetector.Presenting,true,At(11))==FocusMode.None &&
            detector.Observe(p,FocusDetector.Direct3D,true,At(11))==FocusMode.None,"automatic switches opt out immediately");
        p.ForceBreak=true;
        var notice=p.Tick(At(10),false);
        p.SetMode(FocusMode.Meeting,At(11));p.Withdraw(notice);
        Check(!p.Items[0].Pending && !p.Habits.Open.Any() && p.Habits.On(At(10)).Total==0,"active pre-break notice withdrawn without penalty");
        Check(p.Items[1].Next(p,At(10))==At(15,30) && !p.Tick(At(10,30),false).Any() && !p.Habits.Open.Any(),
            "timed meeting skips fixed task and predicts next eligible time");
        p.Automatic=FocusMode.Game;
        var store=new Store(Path.GetFullPath("build/modes.xml"));store.Save(p);p=store.Load();
        Check(p.TimedMode(At(10,59)) && p.Mode==FocusMode.Meeting && !p.AutoGame && !p.AutoMeeting &&
            p.Automatic==FocusMode.None,"restart retains only timed session and preferences");
        Check(!p.Focused(At(11)) && p.Tick(At(11),false).Single()==p.Items[0],"scheduled time at end is eligible, no missed backlog");
        p.Complete(p.Items[0],At(11));
        p.Automatic=FocusMode.Game;
        Check(!p.Tick(At(12),false).Any() && p.Habits.Streak==1 && p.Habits.Open.Count==0,"game suppresses force break without harming streak");
        p.SetMode(FocusMode.Meeting,At(14));p.SetMode(FocusMode.None,default);
        Check(p.Focused(At(13)),"ending manual mode retains automatic protection");
        p.Automatic=FocusMode.None;
        p.PauseUntil=At(14);p.SetMode(FocusMode.Game,At(13,45));
        Check(p.Items[0].Next(p,At(13))==At(14) && p.Silent(At(13,55)),"normal pause remains independent of modes");
        p.SetMode(FocusMode.Game,At(1).AddDays(1));p.Roll(At(0).AddDays(1));
        Check(p.Focused(At(0,30).AddDays(1)) && !p.Focused(At(1).AddDays(1)),"timed mode spans midnight");
    }
    static void PathChecks() {
        string root=Path.GetFullPath(@"build\quick open 中文,示例");
        Directory.CreateDirectory(root);
        string doc=Path.Combine(root,"笔记 & 计划.txt");
        File.WriteAllText(doc,"TakeFive");
        var directory=PathEntry.Resolve("\""+root+"\\\"");
        var file=PathEntry.Resolve("  \""+doc+"\"  ");
        var explorer=directory.LaunchInfo();
        Check(directory.Folder && directory.FullName==root && explorer.FileName.EndsWith("explorer.exe") &&
            !explorer.UseShellExecute && explorer.Arguments=="/n,\""+root+"\"","new Explorer window with quoted path");
        Check(!file.Folder && file.FullName==doc && file.LaunchInfo().UseShellExecute &&
            file.LaunchInfo().FileName==doc && file.LaunchInfo().Arguments=="","default application for files, no command string");
        Check(PathEntry.Normalize("~")==Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) &&
            PathEntry.Normalize("%USERPROFILE%")==PathEntry.Normalize("~") &&
            PathEntry.Normalize(@"C:\")==@"C:\" && PathEntry.Normalize(@"\\host\share\folder\")==@"\\host\share\folder",
            "user home, drive root and UNC paths");
        foreach(var bad in new[]{"https://example.com","cmd /c test","C:abc",@"\\.\pipe\test","\"C:\\test\" /extra"}) {
            bool rejected=false;
            try {PathEntry.Normalize(bad);} catch(ArgumentException){rejected=true;}
            Check(rejected,"reject non-path input "+bad);
        }
        string historyPath=Path.GetFullPath("build/test-paths.txt");
        var history=new PathHistory(historyPath);
        history.Remove(null);
        history.Remember(file);history.Remember(directory);history.Remember(file);
        history=new PathHistory(historyPath);
        Check(history.Count==2 && history.Search("计划").Single().FullName==doc && history.Search("QUICK OPEN").First().FullName==doc &&
            history.Search("").Last().Folder,"mixed history persisted and most recent first");
        history.Remember(new PathEntry(doc.ToUpperInvariant(),false));
        Check(history.Count==2,"history deduplicated ignoring case");
        for(int i=0;i<33;i++)history.Remember(new PathEntry(Path.Combine(root,"file"+i+".txt"),false));
        history=new PathHistory(historyPath);
        Check(history.Count==30 && history.Search("").Last().Name=="file3.txt","history capped at thirty entries");
        history.Remove(history.Search("").First());history.Remove(null);
        Check(new PathHistory(historyPath).Count==0 && File.Exists(doc),"clear only history and leave original files intact");
    }
    static Plan RestPlan() {
        var p=Plan.Defaults();
        p.ForceBreak=true;p.BreakSeconds=120;p.Alternate=true;p.CooldownMinutes=15;
        p.Items[1].Style=RestStyle.Popup;
        p.Items[2].Minutes=60;
        p.Items[3].Minutes=20;p.Items[3].Style=RestStyle.Pet;p.Items[3].Text="看向 6 米外";
        return p;
    }
    static void RestChecks() {
        var prior=new Store(Path.GetFullPath("build/older-plan.xml")).Load();
        Check(prior.Cooldown==0 && !prior.Alternate && new Reminder().Style==RestStyle.Default,"legacy plans keep earlier schedule");
        var p=RestPlan();var eye=p.Items[3];var stand=p.Items[2];var water=p.Items[0];
        var due=p.Tick(At(9,50),false);
        Check(due.Single()==eye && eye.Duration==20 && !eye.Pending && !p.Habits.Open.Any() &&
            p.RoundSeconds(due,At(9,50))==0,"20 second pet reminder, no forced screen or pending round");
        p.Complete(eye,At(10),At(10,10));
        Check(eye.Count==0 && p.Habits.Points==0,"no early pet points");
        p.Tick(At(10,10),false);
        due=p.Tick(At(10,30),false);
        Check(due.Count==4 && p.RoundSeconds(due,At(10,30))==120 && p.Habits.Open.Single().Tasks.Count==3,
            "one short break for water, movement and simultaneous fixed reminder");
        p.Habits.FinishBreak(p.Habits.TakeBreak(due));p.FinishRest(At(10,32).AddSeconds(10),false);
        Check(p.Habits.Points==10 && p.LongNext && !eye.Pending && p.Habits.On(At(11)).Skipped==0,"one score for combined break");
        Check(p.RoundSeconds(due,At(10,47))==0 && p.RoundSeconds(due,At(10,47).AddSeconds(10))==300,
            "cooldown ends exactly 15 minutes after completion");
        Check(p.RoundSeconds(due,At(10,40),true)==120 && p.LongNext,"preview does not use up a long break");
        Check(!p.Tick(At(11,30),false).Any() && !p.Tick(At(12,10),false).Any(),"lunch suppresses pet and breaks");
        p.ReturnFromAbsence(At(13));
        due=p.Tick(At(14),false);
        Check(p.RoundSeconds(due,At(14))==120,"first break after lunch is short");
        p.FinishRest(At(14,2),false);
        var storage=new Store(Path.GetFullPath("build/rest-cycle.xml"));
        storage.Save(p);p=storage.Load();
        due=p.Tick(At(15),false);
        Check(p.Items[3].Passive && p.Items[1].Style==RestStyle.Popup && p.RoundSeconds(due,At(15))==300,
            "long replaces second short after restart");
        foreach(var r in due.Where(r=>!r.Passive))p.Dismiss(r);
        Check(p.IsLongTurn(At(16)) && p.RoundSeconds(p.Tick(At(15,30),false),At(15,30))==0,
            "decline and plain toilet notice do not consume long break");
        p.FinishRest(At(16,5),true);
        Check(p.RoundSeconds(due,At(17))==120,"long followed by short");
        p.FinishRest(At(17,2),false);
        Check(!p.IsLongTurn(At(10).AddDays(1)),"new day starts short");
        p=RestPlan();stand=p.Items[2];water=p.Items[0];
        stand.Style=RestStyle.Forced;stand.RestSeconds=150;
        Check(p.RoundSeconds(new[]{water,stand},At(10))==150 && p.RoundSeconds(new[]{water},At(10))==120,
            "custom duration wins only when applicable, no stacking");
        p.ForceBreak=false;
        Check(p.RoundSeconds(new[]{stand},At(10))==0,"master switch disables forced screen");
        p=RestPlan();p.Items[0].Minutes=24;
        Check(p.Tick(At(9,50),false).Count==1 && !p.Items[0].Pending && p.Items[0].Next(p,At(9,50))==At(9,54),
            "passive cue never pulls a full break forward");
        p=RestPlan();p.Items[3].Style=RestStyle.Popup;p.Items[0].Minutes=24;
        Check(p.Tick(At(9,50),false).Single()==p.Items[3],"ordinary reminders cannot bring a nearby forced reminder forward");
        p=RestPlan();p.Mode=FocusMode.Meeting;p.ModeUntil=At(11);
        Check(!p.Tick(At(9,50),false).Any() && !p.Tick(At(10,30),false).Any() && !p.LongNext,
            "meeting suppresses both tiers without advancing rotation");
    }
    static void Themes() {
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        UI.Theme();
        var p=Plan.Defaults();
        Plan saved=null;
        var w=new Settings(p,false,false,(draft,startup)=>{saved=draft;return true;},draft=>{});
        w.ShowActivated=false;w.ShowInTaskbar=false;w.Opacity=0;w.Show();
        Click(w,"习惯记录");
        Capture(w,"habits-empty");
        Click(w,"休息花园");Capture(w,"garden-seed");Click(w,"习惯记录");
        var book=p.Habits;
        for(int i=6;i>=0;i--) {
            if(i==4 || i==3)continue;
            var d=new HabitDay{Date=Clock.Now.Date.AddDays(-i),Timely=10-i,Late=1,Skipped=i};
            book.Days.Add(d);book.Points+=d.Points;
        }
        book.Streak=6;book.Best=12;
        w.RefreshHabits(book);Capture(w,"habits");
        int index=0;
        foreach(string title in new[]{"月光湖畔  0–59","日出山谷  60–79","晴日松林  80–94","极光雪峰  95–100"}) {
            Click(w,title);Capture(w,"scene-"+index++);
        }
        Click(w,"回到今天");
        Check(Find<TextBlock>(w).Any(t=>t.Text.Contains("97 分")),"return from scene preview");
        Click(w,"休息花园");Capture(w,"garden");
        void Tree(string name) {
            var b=Find<Button>(w).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)==name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
        }
        Tree("樱桃");Capture(w,"garden-locked");
        Check(!Find<Button>(w).Any(x=>x.IsVisible && x.Content as string=="选为伙伴"),"locked tree preview only");
        book.Points=8200;w.RefreshHabits(book);w.UpdateLayout();
        Click(w,"选为伙伴");Capture(w,"garden-bloom");
        Check(Find<TextBlock>(w).Any(t=>t.Text=="樱桃  ·  开花") && p.PlantIndex==0,"live growth refresh and isolated pin draft");
        var toggle=Find<CheckBox>(w).Single(c=>c.Content as string=="桌面树宠");
        Check(!toggle.On(),"pet is opt-in");
        toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(w,"保存设置");
        Check(saved!=null && saved.DesktopPet && saved.PlantIndex==1,"save selected companion");
        Tree("柠檬");book.Points=15010;w.RefreshHabits(book);Capture(w,"garden-ripe");
        Check(Find<TextBlock>(w).Any(t=>t.Text=="柠檬  ·  结果"),"final harvest");
        // Other windows may change focus while this test pumps the dispatcher.
        bool petActivated=false;
        saved.PetX=-99999;saved.PetY=-99999;saved.Habits.Points=7999;
        string opened=null;
        Pet Companion() => new Pet(saved,(x,y)=>{},()=>opened="休息花园",()=>opened="提醒设置",()=>opened="今日提醒");
        var pet=Companion();
        pet.Activated+=(o,e)=>petActivated=true;
        Preview(pet,"pet");
        Check(pet.Left>-99999 && pet.Top>-99999 && !pet.ShowActivated && !pet.ShowInTaskbar &&
            (Native.GetWindowLong(new WindowInteropHelper(pet).Handle,-20)&0x08000000)!=0,"pet safely repositions and does not activate");
        saved.Habits.Points+=10;pet.Update(saved);
        var frame=new DispatcherFrame();
        var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(360)};
        wait.Tick+=(o,e)=>{wait.Stop();frame.Continue=false;};
        wait.Start();Dispatcher.PushFrame(frame);Capture(pet,"pet-reward");
        Check(Find<TextBlock>(pet).Any(t=>t.Text.Contains("樱桃 · 开花")) && !petActivated &&
            Native.GetForegroundWindow()!=new WindowInteropHelper(pet).Handle,
            "growth animation reports new stage without stealing focus");
        pet.Hide();pet.Show();pet.Close();
        var area=SystemParameters.WorkArea;
        saved.PetX=area.Left+80;saved.PetY=area.Top+100;
        saved.PlantIndex=0;saved.Habits.Points=0;
        pet=Companion();
        Preview(pet,"pet-seed");
        double baseline=pet.Top+pet.Height;
        int expected=122;
        foreach(int total in new[]{0,100,300,800,1500,3000,5000}) {
            saved.Habits.Points=total;
            pet.Update(saved);pet.UpdateLayout();
            var art=Find<Viewbox>(pet).Single();
            Check(art.Width==expected && art.Height==expected && pet.Width>=expected &&
                pet.Height>=expected+46 && Math.Abs(pet.Top+pet.Height-baseline)<1.1,
                "proportional desktop growth with stable base at "+total);
            expected+=6;
        }
        pet.Close();
        pet=Companion();
        Preview(pet,"pet-mature");
        Check(Math.Abs(pet.Top+pet.Height-baseline)<1.1,"mature companion restores at seed baseline");
        saved.PlantIndex=1;pet.Update(saved);pet.UpdateLayout();
        Check(Find<Viewbox>(pet).Single().Width==122 && Math.Abs(pet.Top-saved.PetY)<1.1,
            "switching to a new seed restores original size and position");
        var tip=(ToolTip)((Grid)pet.Content).ToolTip;
        pet.Update(saved,"下次提醒  15:30 · 喝水");
        tip.Opacity=0;tip.PlacementTarget=pet;tip.IsOpen=true;tip.UpdateLayout();
        Check(Find<TextBlock>(tip).Any(t=>t.Text=="下次提醒  15:30 · 喝水") &&
            Find<TextBlock>(tip).All(t=>t.Text.Length>0),"hover displays upcoming time and an encouragement");
        pet.Update(saved,"暂停至 16:30");
        Check(Find<TextBlock>(tip).Any(t=>t.Text=="暂停至 16:30") && !Find<TextBlock>(tip).Any(t=>t.Text.Contains("喝水")),
            "hover updates existing tip without stale task names");
        tip.IsOpen=false;
        pet.Interact();
        var speech=Find<TextBlock>(pet).First(t=>t.Text.Contains("5000 分"));
        Check(speech.Text.Contains("樱桃"),"tap shows tree and points");
        pet.Interact();
        string encouragement=speech.Text;
        Check(encouragement.Length>0 && !encouragement.Contains("5000 分"),"second tap shows encouragement");
        pet.Interact();
        Check(speech.Text!=encouragement && saved.Habits.Points==5000,"heart interaction rotates text without awarding points");
        var menu=pet.ContextMenu;
        menu.ApplyTemplate();
        Check(menu.Items.Count==3,"three desktop shortcuts");
        foreach(MenuItem entry in menu.Items) {
            entry.ApplyTemplate();
            entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
            Check(opened==(string)entry.Header && Find<TextBlock>(entry).Any(x=>x.Text==opened),"pet menu routes "+opened);
        }
        pet.Close();
        Click(w,"我的提醒");w.Close();app.Shutdown();
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    static IEnumerable<T> Find<T>(DependencyObject parent) where T:DependencyObject {
        if(parent is T node)yield return node;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            foreach(var item in Find<T>(VisualTreeHelper.GetChild(parent,i)))yield return item;
    }
    static void Click(Window window,string action) {
        var b=Find<Button>(window).First(b=>b.Content as string==action);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
    }
    static void Preview(Window w,string name) {
        w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;
        w.Show(); Capture(w,name);
    }
    static void Capture(Window w,string name) {
        GC.Collect();GC.WaitForPendingFinalizers();
        w.UpdateLayout();
        var view=(FrameworkElement)w.Content;
        if(view is DockPanel panel)panel.Background=w.Background;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth+view.Margin.Left+view.Margin.Right),(int)Math.Ceiling(view.ActualHeight+view.Margin.Top+view.Margin.Bottom),96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create("build/"+name+".png"))enc.Save(file);
        Check(view.ActualWidth>100 && view.ActualHeight>80,name+" layout");
    }
    static void SupportUI(Window settings) {
        var app=Application.Current;
        var hidden=new Style(typeof(SupportWindow));
        hidden.Setters.Add(new Setter(Window.OpacityProperty,0d));
        hidden.Setters.Add(new Setter(Window.ShowActivatedProperty,false));
        hidden.Setters.Add(new Setter(Window.ShowInTaskbarProperty,false));
        app.Resources[typeof(SupportWindow)]=hidden;
        Click(settings,"支持作者");
        var dialog=app.Windows.OfType<SupportWindow>().Single();
        Capture(dialog,"support");
        Check(Find<TextBlock>(dialog).Any(t=>t.IsVisible && t.Text.Contains("自愿支持 5 元") &&
            t.Text.Contains("不影响任何功能")),"support discloses fixed amount and optional nature");
        var code=Find<Image>(dialog).Single();
        Check(code.Source is BitmapSource source && source.PixelWidth>0 && code.ActualHeight>250 &&
            code.Stretch==Stretch.Uniform,"offline payment image displayed at original aspect ratio");
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var host=new Host(signal,Path.GetFullPath("build/support-plan.xml"))) {
            var item=host.BuildMenu().Items.Cast<System.Windows.Forms.ToolStripItem>().Single(x=>x.Text=="支持作者");
            void FromTray() {
                item.PerformClick();
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
            }
            FromTray();
            Check(app.Windows.OfType<SupportWindow>().Single()==dialog,"tray reuses settings support window");
            Click(dialog,"关闭");
            Check(!app.Windows.OfType<SupportWindow>().Any() && settings.IsVisible,"closing support keeps settings open");
            FromTray();
            var reopened=app.Windows.OfType<SupportWindow>().Single();
            Check(reopened.IsVisible && reopened!=dialog,"tray opens support after close");
            reopened.Close();
        }
        app.Resources.Remove(typeof(SupportWindow));
    }
    static void Visuals(bool desktop) {
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        UI.Theme();
        var p=Plan.Defaults();
        p.Roll(Clock.Now);
        ModeUI(p.Copy());
        QuickUI();
        bool saved=false;
        Plan trial=null,committed=null;
        var w=new Settings(p,true,false,(draft,startup)=>{saved=startup;committed=draft;return true;},draft=>trial=draft);
        Preview(w,"main");
        Click(w,"时间与偏好");Capture(w,"time");
        var smart=Find<CheckBox>(w).Single(x=>x.Content as string=="智能离席检测");
        var threshold=Find<TextBox>(w).Single(x=>x.IsVisible && x.MaxLength==2);
        smart.IsChecked=false;
        Check(!threshold.IsEnabled,"idle threshold disabled by switch");
        smart.IsChecked=true;threshold.Text="12";
        SupportUI(w);
        Check(threshold.Text=="12" && threshold.IsVisible && committed==null,"support preserves unsaved edits");
        var choices=Find<RadioButton>(w).Where(x=>x.GroupName=="PopupPosition").ToArray();
        Check(choices.Length==2 && choices[0].IsChecked==true && !p.CenterPopup,"bottom right by default");
        choices[1].IsChecked=true;
        Click(w,"试弹一次");
        Check(trial.CenterPopup && !p.CenterPopup,"center preview without changing saved plan");
        Capture(w,"position");
        Click(w,"休息模式");
        var force=Find<CheckBox>(w).Single(c=>c.Content as string=="强制休息");
        var durations=Find<TextBox>(w).Where(c=>c.IsVisible).ToArray();
        Check(durations.Length==4 && durations[0].IsEnabled && !durations[1].IsEnabled && !durations[3].IsEnabled,"normal duration input");
        durations[0].Text="95";
        force.IsChecked=true;
        Check(durations[0].IsEnabled && durations[1].IsEnabled && !durations[2].IsEnabled && durations[3].IsEnabled,"mixed reminder duration inputs");
        durations[1].Text="47";
        var wallpapers=Find<RadioButton>(w).Where(x=>x.GroupName=="RestWallpaper").ToArray();
        Check(wallpapers.Length==8 && wallpapers[0].IsChecked==true,"rotate plus six wallpapers and original");
        wallpapers[2].IsChecked=true;
        Capture(w,"break-mode");
        Click(w,"试弹一次");
        Check(trial.ForceBreak && trial.BreakDuration==47 && !p.ForceBreak,"force preview isolated");
        Click(w,"我的提醒");
        var editor=new Editor(p,p.Items[1],false);
        Preview(editor,"editor");editor.Close();
        Click(w,"开始提醒");Check(saved,"first-run startup selected");
        var store=new Store(Path.GetFullPath("build/position.xml"));
        store.Save(committed);
        var restored=store.Load();
        Check(restored.CenterPopup,"center preference persisted");
        Check(restored.SmartIdle && restored.IdleMinutes==12,"idle threshold persisted");
        Check(restored.ForceBreak && restored.PopupDuration==95 && restored.BreakDuration==47,"seconds persist");
        Check(restored.Wallpaper==Wallpapers.Names[1],"wallpaper selection persisted");
        BreakChecks(restored);
        var area=SystemParameters.WorkArea;
        bool Centered(Window x) => Math.Abs(x.Left+(x.ActualWidth-area.Width)/2-area.Left)<1.1 &&
            Math.Abs(x.Top+(x.ActualHeight-area.Height)/2-area.Top)<1.1;
        var centered=new Toast(restored,restored.Items.Take(2),()=>{});
        Preview(centered,"center");
        Check(Centered(centered),"centered in work area");
        Click(centered,"完成");
        Check(Centered(centered),"center after completing one task");
        Click(centered,"▾");
        Check(Centered(centered),"center after snooze options expand");
        centered.Close();
        var reset=new Settings(restored,false,false,(draft,startup)=>{committed=draft;return true;},draft=>{});
        reset.ShowActivated=false;reset.ShowInTaskbar=false;reset.Opacity=0;
        reset.Show();Click(reset,"时间与偏好");
        var restoredOptions=Find<RadioButton>(reset).Where(x=>x.GroupName=="PopupPosition").ToArray();
        Check(restoredOptions[1].IsChecked==true,"center selected on reopen");
        restoredOptions[0].IsChecked=true;
        Click(reset,"保存设置");Check(!committed.CenterPopup,"switch back to bottom right");
        Check(reset.IsVisible && restoredOptions[0].IsVisible,"save keeps current settings tab open");
        Check(Find<TextBlock>(reset).Any(t=>t.Text=="已保存 · 每次休息 47 秒"),"save confirmation with actual seconds");
        Click(reset,"休息模式");
        var seconds=Find<TextBox>(reset).Single(c=>c.IsVisible && c.IsEnabled && c.MaxLength==4);
        seconds.Text="10";
        Click(reset,"保存设置");
        Check(reset.IsVisible && seconds.IsVisible && committed.BreakDuration==10,"save changed duration in place");
        seconds.Text="23";
        Click(reset,"我的提醒");
        Check(committed.BreakDuration==10 && Find<TextBlock>(reset).Any(t=>t.Text=="有未保存的修改"),
            "edits after save stay isolated from running plan");
        reset.Close();
        TierUI();
        var existing=new Settings(p,false,false,(draft,startup)=>{saved=startup;return true;},draft=>{});
        existing.Opacity=0;existing.ShowInTaskbar=false;existing.ShowActivated=false;
        existing.Show();existing.UpdateLayout();
        Click(existing,"保存设置");Check(!saved,"respect existing startup opt-out");
        existing.Close();
        p.Items[0].Pending=p.Items[1].Pending=true;
        p.Items[0].Count=5;
        int opened=0,closed=0;
        var today=new Today(restored,()=>{},()=>opened++);
        Preview(today,"today");
        Check(today.Left>area.Left+area.Width/2-today.ActualWidth/2 && !Centered(today),"tray stays in corner");
        // Hidden test windows never actually take focus. Replay the loss of
        // activation that Windows delivers while closing the foreground panel.
        var deactivate=typeof(Window).GetMethod("OnDeactivated",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Exception closeError=null;
        today.Closing+=(o,e)=>{
            try {deactivate.Invoke(today,new object[]{EventArgs.Empty});}
            catch(Exception ex) {closeError=ex.GetBaseException();}
        };
        today.Closed+=(o,e)=>closed++;
        Click(today,"提醒设置");
        if(closeError!=null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(closeError).Throw();
        Check(closed==1 && opened==1 && !today.IsVisible,"today closes once and opens settings");
        var outside=new Today(p,()=>{},()=>opened++){ShowActivated=false,Opacity=0};
        outside.Show();
        deactivate.Invoke(outside,new object[]{EventArgs.Empty});
        Check(!outside.IsVisible && opened==1,"ordinary focus loss still dismisses the panel");
        var foreground=Native.GetForegroundWindow();
        var popup=new Toast(p,p.Items.Take(2),()=>{});
        Preview(popup,"toast");
        Check(Math.Abs(area.Right-popup.Left-popup.ActualWidth-14)<1.1 &&
              Math.Abs(area.Bottom-popup.Top-popup.ActualHeight-12)<1.1,"popup bottom right in work area");
        var handle=new WindowInteropHelper(popup).Handle;
        Check((Native.GetWindowLong(handle,-20)&0x08000000)!=0 && !popup.ShowActivated,"WS_EX_NOACTIVATE");
        Check(SendMessage(handle,0x21,IntPtr.Zero,new IntPtr(0x02010001)).ToInt32()==3,"mouse no activate");
        Click(popup,"完成");
        Check(p.Items[0].Count==6 && popup.VisibleTasks.Count()==1,"complete single row");
        Click(popup,"▾");Click(popup,"5 分钟");
        Check(!popup.IsVisible && !p.Items[1].Pending,"snooze action");
        Check(foreground==Native.GetForegroundWindow(),"foreground preserved");
        var demo=new Toast(p,p.Items.Take(2),()=>{},true);
        demo.Opacity=0;demo.Show();demo.UpdateLayout();
        Check(Find<Button>(demo).Any(x=>x.Content as string=="10 分钟后提醒"),"snooze visible in preview");
        Check(Find<Button>(demo).All(x=>!x.Focusable),"toast buttons cannot take focus");
        Click(demo,"全部完成");Check(p.Items[0].Count==6,"trial does not save");
        if(desktop) {
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var host=new Host(signal,Path.GetFullPath("build/test-plan.xml"))) {
                for(int i=0;i<3;i++) {
                    host.ShowToday();
                    var panel=app.Windows.OfType<Today>().Single();
                    panel.UpdateLayout();
                    Check(panel.IsActive,"desktop panel is active before settings click");
                    Click(panel,"提醒设置");
                    var settings=app.Windows.OfType<Settings>().Single();
                    Check(settings.IsVisible && !panel.IsVisible,"active panel opens real settings");
                    settings.Close();
                }
            }
        }
        app.Shutdown();
    }
    static void TierUI() {
        var p=RestPlan();Plan saved=null;
        var w=new Settings(p,false,false,(draft,startup)=>{saved=draft;return true;},draft=>{});
        Preview(w,"tier-list");
        Click(w,"休息模式");Capture(w,"tier-settings");
        var fields=Find<TextBox>(w).Where(t=>t.IsVisible).ToArray();
        Check(fields.Length==4 && fields[1].Text=="120" && fields[2].Text=="300" && fields[3].Text=="15","recommended settings visible");
        fields[2].Text="360";fields[3].Text="12";Click(w,"保存设置");
        Check(saved.Alternate && saved.LongSeconds==360 && saved.CooldownMinutes==12,"custom cycle and cooldown saved");
        w.Close();
        var editor=new Editor(p,p.Items[3],false);
        Preview(editor,"tier-editor");
        Check(Find<RadioButton>(editor).Single(x=>x.Content as string=="树宠轻提醒").IsChecked==true,
            "pet style shown in reminder editor");
        editor.Close();
        var pet=new Pet(p,(x,y)=>{},()=>{},()=>{},()=>{});
        bool activated=false;
        pet.Activated+=(o,e)=>activated=true;
        Preview(pet,"tier-pet");
        pet.ShowSign("看向 6 米外",20,20);Capture(pet,"eye-sign");
        pet.ShowSign("看向 6 米外",7,20);Capture(pet,"eye-progress");
        Check(!pet.ShowActivated && !activated && Find<TextBlock>(pet).Any(t=>t.Text=="7 秒" && t.IsVisible),"non-activating pet sign counts down");
        pet.ShowSign(null,0,0);pet.UpdateLayout();
        Check(!Find<TextBlock>(pet).Any(t=>t.Text=="7 秒" && t.IsVisible),"sign clears at timeout");
        pet.Close();
        var warning=new BreakWarning(p,p.Items.Take(3),false,ok=>{},300,true);
        Preview(warning,"tier-warning");
        Check(Find<TextBlock>(warning).Any(t=>t.Text=="全屏休息 300 秒"),"long break duration on warning");
        warning.Close();
    }
    static void QuickUI() {
        using(var first=new PathHotkey(()=>{}))
        using(var conflict=new PathHotkey(()=>{}))
            Check(!conflict.Active,"hotkey conflict is handled without stealing it");
        var history=new PathHistory(Path.GetFullPath("build/quick-ui.txt"));
        history.Remove(null);
        string root=Path.GetFullPath(@"build\quick open 中文,示例");
        string doc=Path.Combine(root,"笔记 & 计划.txt");
        PathEntry opened=null;
        var w=new QuickOpen(history,true,x=>opened=x);
        Preview(w,"paths-empty");
        void SubmitAndWait(QuickOpen window,Func<bool> done) {
            var loop=new DispatcherFrame();
            var start=DateTime.UtcNow;
            var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
            wait.Tick+=(o,e)=>{
                if(done() || DateTime.UtcNow-start>TimeSpan.FromSeconds(4)){wait.Stop();loop.Continue=false;}
            };
            window.Dispatcher.BeginInvoke(new Action(()=>Click(window,"打开  ↵")));
            wait.Start();Dispatcher.PushFrame(loop);
        }
        var input=Find<TextBox>(w).Single();
        input.Text=root+@"\missing.file";
        SubmitAndWait(w,()=>Find<TextBlock>(w).Any(t=>t.Text.StartsWith("找不到")));
        Check(opened==null && history.Count==0 && w.IsVisible && input.IsEnabled,"invalid absolute target leaves history untouched");
        input.Text=root;
        SubmitAndWait(w,()=>!w.IsVisible);
        Check(opened?.Folder==true && opened.FullName==root && history.Count==1,"folder submission succeeds");
        history.Remember(new PathEntry(@"F:\work\healthy\README.md",false));
        history.Remember(new PathEntry(@"F:\work\healthy",true));
        history.Remember(PathEntry.Resolve(doc));
        w=new QuickOpen(history,true,x=>opened=x);
        Preview(w,"paths");
        input=Find<TextBox>(w).Single();
        input.Text="笔记";
        Capture(w,"paths-search");
        SubmitAndWait(w,()=>!w.IsVisible);
        Check(opened?.FullName==doc && !opened.Folder && history.Count==4,"filtered row opens correct document");
        w=new QuickOpen(history,false,x=>{throw new System.ComponentModel.Win32Exception(1155);});
        Preview(w,"paths-fallback");
        Find<TextBox>(w).Single().Text=root;
        SubmitAndWait(w,()=>Find<TextBlock>(w).Any(t=>t.Text.StartsWith("无法打开")));
        Check(w.IsVisible && history.Search("").First().FullName==doc,"association failure does not update recency");
        Click(w,"×");Check(history.Count==3,"remove one history item");
        Click(w,"清空记录");Click(w,"确认清空");
        Check(history.Count==0 && File.Exists(doc),"clear history with confirmation");
        w.Close();
    }
    static void ModeUI(Plan p) {
        Settings w=null;
        Plan saved=null;
        w=new Settings(p,false,false,(draft,startup)=>{saved=draft;return true;},draft=>{},(mode,until)=>{
            p.SetMode(mode,until);w.RefreshFocus(p);
        });
        Preview(w,"main-modes");
        Click(w,"游戏与会议");Capture(w,"modes");
        Click(w,"2 小时");
        Check(p.Mode==FocusMode.Game && p.ModeUntil>Clock.Now.AddMinutes(118),"start windowed game manually");
        Click(w,"15 分钟");Capture(w,"meeting");
        Check(p.Mode==FocusMode.Meeting && !Find<Button>(w).Single(b=>b.Content as string=="试弹一次").IsEnabled,
            "manual meeting replaces game and disables preview");
        var until=p.ModeUntil;
        Click(w,"延长 15 分钟");
        Check(p.ModeUntil==until.AddMinutes(15),"extend from original deadline");
        var today=new Today(p,()=>{},()=>{});
        Preview(today,"meeting-today");
        Check(!Find<TextBlock>(today).Any(t=>p.Items.Any(r=>r.Name==t.Text)),"meeting panel hides private tasks");
        today.Close();
        Find<CheckBox>(w).Single(c=>c.Content as string=="自动识别独占全屏游戏").IsChecked=false;
        Click(w,"保存设置");
        Check(!saved.AutoGame && saved.AutoMeeting && saved.ModeUntil==p.ModeUntil,"saving detection preferences keeps live timer");
        Click(w,"结束模式");
        Check(!p.Focused(Clock.Now) && Find<Button>(w).Single(b=>b.Content as string=="试弹一次").IsEnabled,"end mode immediately");
        w.Close();
        var path=Path.GetFullPath("build/focus-host.xml");
        p.AutoMeeting=p.AutoGame=false;
        var store=new Store(path);store.Save(p);
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var host=new Host(signal,path)) {
            var draft=p.Copy();draft.ForceBreak=true;
            var style=new Style(typeof(BreakWarning));
            style.Setters.Add(new Setter(Window.OpacityProperty,0d));
            Application.Current.Resources[typeof(BreakWarning)]=style;
            host.Trial(draft);
            Check(Application.Current.Windows.OfType<BreakWarning>().Any(),"preview visible before mode starts");
            host.SetMode(FocusMode.Meeting,Clock.Now.AddMinutes(30));
            host.Trial(draft);
            Check(!Application.Current.Windows.OfType<BreakWarning>().Any() && store.Load().Mode==FocusMode.Meeting,
                "entering meeting closes and blocks pre-break windows");
            host.SetMode(FocusMode.None,default);
            Check(store.Load().Mode==FocusMode.None,"end mode persisted");
            Application.Current.Resources.Remove(typeof(BreakWarning));
        }
    }
    static void LiveCycle() {
        var p=RestPlan();
        p.SmartIdle=p.Quiet=p.AutoGame=p.AutoMeeting=false;
        p.BreakSeconds=1;
        p.Roll(Clock.Now);
        var items=p.Items.Take(1).ToList();
        items[0].Pending=true;
        p.Habits.Offer(Clock.Now,items,new HashSet<string>());
        var path=Path.GetFullPath("build/tier-host.xml");
        var store=new Store(path);store.Save(p);
        var app=Application.Current;
        var hidden=new Style(typeof(Toast));hidden.Setters.Add(new Setter(Window.OpacityProperty,0d));
        app.Resources[typeof(Toast)]=hidden;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var host=new Host(signal,path)) {
            host.Deliver(items.Concat(new[]{p.Items[3]}));
            var notice=app.Windows.OfType<BreakWarning>().Single();
            Check(!app.Windows.OfType<Pet>().Any(),"no duplicate pet cue alongside full break");
            notice.Update(TimeSpan.FromSeconds(10));
            var frame=new DispatcherFrame();
            var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
            var until=DateTime.UtcNow.AddSeconds(4);
            wait.Tick+=(o,e)=>{
                if(!app.Windows.OfType<BreakScreen>().Any() || DateTime.UtcNow>=until) {
                    wait.Stop();frame.Continue=false;
                }
            };
            wait.Start();Dispatcher.PushFrame(frame);
            var saved=store.Load();
            Check(saved.Habits.Points==10 && saved.LongNext && saved.Cooling(DateTime.Now),
                "completed dispatcher session persists next round and actual cooldown timestamp");
            host.Deliver(items);
            var toast=app.Windows.OfType<Toast>().Single();
            Check(!app.Windows.OfType<BreakWarning>().Any(),"live cooldown routes forced task to a normal toast");
            toast.Close();
        }
        app.Resources.Remove(typeof(Toast));
    }
    static void BreakChecks(Plan p) {
        int declined=0,accepted=0;
        BreakWarning Warning()=>new BreakWarning(p,p.Items.Take(2),false,ok=>{if(ok)accepted++;else declined++;});
        var reject=Warning();
        Preview(reject,"notice");
        reject.Update(TimeSpan.FromMilliseconds(9999));
        Check(reject.IsVisible && accepted==0,"full ten seconds to refuse");
        Click(reject,"拒绝本次");
        reject.Update(TimeSpan.FromSeconds(11));
        Check(!reject.IsVisible && declined==1 && accepted==0,"refusal cancels rest");
        var auto=Warning();
        Preview(auto,"countdown");
        auto.Update(TimeSpan.FromSeconds(10));
        auto.Update(TimeSpan.FromSeconds(11));
        Check(!auto.IsVisible && accepted==1,"timeout starts exactly one break");
        var direct=Warning();
        Preview(direct,"notice");
        Click(direct,"立即休息");
        Check(accepted==2 && !direct.IsVisible,"start now");
        int stopped=0;
        var rest=new BreakSession(47,()=>stopped++);
        rest.Update(TimeSpan.FromMilliseconds(46999));
        Check(stopped==0,"rest lasts configured seconds");
        rest.Update(TimeSpan.FromSeconds(47));rest.Stop();
        Check(stopped==1,"rest expires once");
        Check(Wallpapers.Names.Length==6 && Wallpapers.Names.All(n=>Wallpapers.Load(n)?.PixelWidth==1920),
            "all six embedded wallpapers decode at original resolution");
        Check(Wallpapers.Next("original")==null && Wallpapers.Next("rotate")!=null,"wallpaper fallback and rotation");
        var screen=new BreakScreen("喝水、休息眼睛",false,Wallpapers.Next(p.Wallpaper)){Width=960,Height=580,Topmost=false};
        screen.RenderRemaining(47,47);
        Preview(screen,"rest-screen");
        Check(Find<TextBlock>(screen).Any(t=>t.Text=="00:47"),"break seconds on screen");
        Check(!Find<Button>(screen).Any(),"no in-break exit button");
        screen.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(screen),0,System.Windows.Input.Key.Escape){
                RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
        Check(screen.IsVisible,"Esc leaves countdown running");
        screen.Close();
        // Run the real dispatcher and screen placement with invisible, non-activating windows.
        var invisible=new Style(typeof(BreakScreen));
        invisible.Setters.Add(new Setter(Window.OpacityProperty,0d));
        invisible.Setters.Add(new Setter(Window.ShowActivatedProperty,false));
        invisible.Setters.Add(new Setter(Window.IsHitTestVisibleProperty,false));
        invisible.Setters.Add(new Setter(Window.AllowsTransparencyProperty,true));
        var app=Application.Current;
        app.Resources[typeof(BreakScreen)]=invisible;
        var frame=new DispatcherFrame();
        var demoPlan=p.Copy();demoPlan.BreakSeconds=10;
        var silentWarning=new Style(typeof(BreakWarning));
        silentWarning.Setters.Add(new Setter(Window.OpacityProperty,0d));
        app.Resources[typeof(BreakWarning)]=silentWarning;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var host=new Host(signal,Path.GetFullPath("build/test-plan.xml"))) {
            host.Trial(demoPlan);
            var notice=app.Windows.OfType<BreakWarning>().Single();
            notice.UpdateLayout();
            Check(Find<TextBlock>(notice).Any(t=>t.Text=="全屏休息 10 秒"),"trial warning uses configured seconds");
            notice.Update(TimeSpan.FromSeconds(10));
            var displays=app.Windows.OfType<BreakScreen>().ToArray();
            Check(displays.Length>0 && displays.All(s=>Find<TextBlock>(s).Any(t=>t.Text=="00:10")),
                "trial starts with ten seconds instead of fixed five");
        }
        LiveCycle();
        app.Resources.Remove(typeof(BreakWarning));
        bool expired=false;
        var live=new BreakSession(1,()=>{expired=true;frame.Continue=false;});
        var watchdog=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        watchdog.Tick+=(o,e)=>frame.Continue=false;
        try {
            live.Start("测试",false);
            var windows=app.Windows.OfType<BreakScreen>().ToArray();
            Check(windows.Length==System.Windows.Forms.Screen.AllScreens.Length &&
                windows.All(x=>x.IsVisible && x.Topmost && x.Opacity==0 && !x.ShowActivated),"invisible topmost overlay on each display");
            windows[0].Close();
            Check(windows.All(x=>x.IsVisible) && !expired,"individual close does not end rest");
            watchdog.Start();
            Dispatcher.PushFrame(frame);
            Check(expired && windows.All(x=>!x.IsVisible),"dispatcher closed all overlays after one second");
        } finally {
            watchdog.Stop();
            live.Stop();
            app.Resources.Remove(typeof(BreakScreen));
        }
    }
}
}
