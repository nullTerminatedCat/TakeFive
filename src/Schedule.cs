using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Xml.Serialization;

namespace Rest {
public enum RestStyle { Default, Popup, Forced, Pet }

public sealed class Plan {
    public int Start = 540, End = 1080, Days = 127;
    public bool Quiet, Private, Nearby, FullScreen, CenterPopup;
    public bool AutoGame=true,AutoMeeting=true;
    public FocusMode Mode;
    public DateTime ModeUntil;
    [XmlIgnore] public FocusMode Automatic;
    public bool ForceBreak;
    public string Wallpaper="rotate";
    public int PopupSeconds=60, BreakSeconds=300;
    public bool Alternate,LongNext;
    public int LongSeconds=300,CooldownMinutes;
    public DateTime LastBreakEnd;
    [XmlIgnore] public int LongDuration => Math.Max(1,Math.Min(3600,LongSeconds));
    [XmlIgnore] public int Cooldown => Math.Max(0,Math.Min(120,CooldownMinutes));
    [XmlIgnore] public int PopupDuration => Math.Max(10,Math.Min(600,PopupSeconds));
    [XmlIgnore] public int BreakDuration => Math.Max(1,Math.Min(3600,BreakSeconds));
    public bool Plant = true;
    public int PlantIndex;
    public bool DesktopPet;
    public double PetX=double.NaN, PetY=double.NaN;
    public DateTime IntervalAnchor;
    public bool SmartIdle = true;
    public int IdleMinutes = 5;
    [XmlIgnore] public int IdleThreshold => Math.Max(1,Math.Min(60,IdleMinutes));
    public int QuietStart = 720, QuietEnd = 810;
    public DateTime PauseUntil;
    public HabitBook Habits=new HabitBook();
    public List<Reminder> Items = new List<Reminder>();

    public static Plan Defaults() => new Plan {
        Start=9*60+30, End=18*60+30, Days=31,
        Quiet=true, QuietStart=11*60+30, QuietEnd=13*60,
        Nearby=true,
        Items = new List<Reminder> {
            new Reminder { Name="喝水", Text="喝口水吧", Kind=0 },
            new Reminder { Name="上厕所", Text="去趟洗手间，顺便走两步", Kind=1, Times="10:30 15:30 17:30" },
            new Reminder { Name="起身活动", Text="站起来，伸个懒腰", Kind=2, Minutes=90 },
            new Reminder { Name="休息眼睛", Text="移开视线，看看远处", Kind=3, Minutes=45 }
        }
    };
    public Plan Copy() {
        var p = (Plan)MemberwiseClone();
        p.Habits=Habits.Copy();
        p.Items = Items.Select(r => r.Copy()).ToList();
        return p;
    }
    public static string ModeName(FocusMode mode) => mode==FocusMode.Game?"游戏模式":"会议模式";
    public static int[] Presets(FocusMode mode) => mode==FocusMode.Game?new[]{30,60,120}:new[]{15,30,60};
    public static string DurationLabel(int minutes) => minutes<60?minutes+" 分钟":(minutes/60)+" 小时";
    public bool TimedMode(DateTime now) => Mode!=FocusMode.None && now<ModeUntil;
    public bool Focused(DateTime now) => TimedMode(now) || Automatic!=FocusMode.None;
    public string FocusLabel(DateTime now) => TimedMode(now)?ModeName(Mode)+"至 "+Clock.Label(ModeUntil):
        Automatic!=FocusMode.None?ModeName(Automatic)+" · 自动":null;
    public void SetMode(FocusMode mode,DateTime until) {
        Mode=mode;ModeUntil=mode==FocusMode.None?default:until;
    }
    public void Withdraw(IEnumerable<Reminder> tasks) {
        foreach(var r in tasks)r.Pending=false;
        Habits.Retain(Items);
    }
    public bool Silent(DateTime time) => time < PauseUntil || TimedMode(time) ||
        (Quiet && Clock.Minute(time) >= QuietStart && Clock.Minute(time) < QuietEnd);
    public bool Cooling(DateTime now) => LastBreakEnd!=default && now>=LastBreakEnd &&
        now-LastBreakEnd<TimeSpan.FromMinutes(Cooldown);
    public bool IsLongTurn(DateTime now) => Alternate && LongNext && LastBreakEnd.Date==now.Date &&
        !(Quiet && Clock.Minute(LastBreakEnd)<QuietStart && Clock.Minute(now)>=QuietEnd);
    public int RoundSeconds(IEnumerable<Reminder> items,DateTime now,bool trial=false) {
        if(!ForceBreak || (!trial && Cooling(now)))return 0;
        int seconds=items.Where(r=>r.CanForce).Select(r=>r.Style==RestStyle.Forced?r.Duration:BreakDuration)
            .DefaultIfEmpty(0).Max();
        return seconds>0 && !trial && IsLongTurn(now)?Math.Max(seconds,LongDuration):seconds;
    }
    public void FinishRest(DateTime ended,bool wasLong) {
        LastBreakEnd=ended;
        LongNext=Alternate && !wasLong;
    }
    public bool Roll(DateTime today) {
        bool changed = Habits.Rollover(today);
        if(IntervalAnchor.Date!=today.Date)IntervalAnchor=default;
        foreach(var r in Items.Where(x => x.Day != today.Date)) {
            r.Day = today.Date;
            r.Count = 0;
            r.Pending = false;
            r.Completed = r.Skip = DateTime.MinValue;
            r.Fired.Clear();
            changed = true;
        }
        return changed;
    }

    public void BeginAbsence(DateTime since) {
        // Withdraw unanswered notices offered while the user was already away.
        var unseen=new HashSet<string>(Habits.Open.Where(x=>x.At>=since).SelectMany(x=>x.Tasks));
        foreach(var r in Items.Where(x=>unseen.Contains(x.Id))) {
            r.Pending=false;
            r.Later=default;
        }
        Habits.Retain(Items);
    }
    public void ReturnFromAbsence(DateTime now) {
        IntervalAnchor=now;
        foreach(var r in Items.Where(x=>!x.Fixed))r.Later=r.Skip=default;
        Habits.Retain(Items);
    }

    // Called once per local minute. Never replay a range of missed reminders.
    public List<Reminder> Tick(DateTime now, bool blocked) {
        Roll(now);
        var due = new List<Reminder>();
        var repeated = new HashSet<string>();
        foreach(var r in Items.Where(x => x.Enabled)) {
            bool later = r.Later == now;
            if(r.Later <= now) r.Later = DateTime.MinValue;
            if(!r.Active(this, now) || r.Fired.Contains(now)) continue;
            if(!later && !r.Scheduled(this, now)) continue;
            r.Fired.Add(now);
            if(blocked || Automatic!=FocusMode.None || Silent(now)) continue;
            if(r.Passive) {due.Add(r);continue;}
            if(later)repeated.Add(r.Id);
            r.Pending = true;
            r.Later = DateTime.MinValue;
            due.Add(r);
        }
        if(Nearby && due.Any(r => !r.Fixed && !r.Passive)) {
            foreach(var r in Items.Where(x => x.Enabled && !x.Fixed && !x.Passive && !x.Pending && x.Later == default)) {
                if(ForceBreak && !due.Any(x=>!x.Passive && !x.Fixed && x.CanForce==r.CanForce))continue;
                var next = r.Next(this, now);
                if(r.Active(this, now) && !r.Fired.Contains(now) && next.Date == now.Date && next <= now.AddMinutes(5)) {
                    r.Skip = next;
                    r.Pending = true;
                    due.Add(r);
                }
            }
        }
        Habits.Offer(now,due.Where(r=>!r.Passive).ToList(),repeated);
        Habits.Retain(Items);
        return due;
    }
    public void Complete(Reminder r, DateTime now, DateTime early=default) {
        if(r.Passive)return;
        if(early!=default) {
            if(r.Pending || r.Fixed || r.Later!=default || early<=now || early>now.AddMinutes(10) ||
               early!=r.Next(this,now) || r.Completed==now)return;
        } else if(!r.Pending)return;
        Habits.Complete(r.Id,now,early!=default);
        r.Finish(now,early);
    }
    public void Dismiss(Reminder r) {
        Habits.Skip(r.Id);
        r.Pending=false;
    }
}

public sealed class Reminder {
    public RestStyle Style;
    public int RestSeconds=20;
    [XmlIgnore] public int Duration => Math.Max(1,Math.Min(3600,RestSeconds));
    [XmlIgnore] public bool Passive => Style==RestStyle.Pet;
    [XmlIgnore] public bool CanForce => Style==RestStyle.Default || Style==RestStyle.Forced;
    public string RestLabel(Plan p) => Passive?$"树宠 {Duration} 秒":
        !p.ForceBreak || !CanForce?"普通弹窗":
        $"强制 {(Style==RestStyle.Forced?Duration:p.BreakDuration)} 秒";
    public string Id = Guid.NewGuid().ToString("N");
    public int Kind = 4;
    public string Name = "", Text = "", Times = "";
    public bool Enabled = true, Reset, Own;
    public int Minutes = 60, Start = 540, End = 1080, Days = 127;
    public DateTime Day, Later, Completed, Skip;
    public List<DateTime> Fired = new List<DateTime>();
    public int Count;
    public bool Pending;
    [XmlIgnore] public bool Fixed => !string.IsNullOrEmpty(Times);
    public Reminder Copy() {
        var r = (Reminder)MemberwiseClone();
        r.Fired = new List<DateTime>(Fired);
        return r;
    }
    public string Rule => Fixed ? Times.Replace(" ", "  ·  ") : $"每 {Minutes} 分钟" + (Reset ? " · 完成后重新计时" : "");
    public int Begin(Plan p) => Own ? Start : p.Start;
    public int Stop(Plan p) => Own ? End : p.End;
    public bool Active(Plan p, DateTime t) =>
        ((Own ? Days : p.Days) & (1 << (((int)t.DayOfWeek+6)%7))) != 0 &&
        Clock.Minute(t) >= Begin(p) && Clock.Minute(t) < Stop(p);

    int Anchor(Plan p, DateTime t) {
        int anchor=Begin(p);
        if(Reset && Completed.Date==t.Date)anchor=Math.Max(anchor,Clock.Minute(Completed));
        if(p.SmartIdle && p.IntervalAnchor.Date==t.Date)
            anchor=Math.Max(anchor,Clock.Minute(p.IntervalAnchor));
        return anchor;
    }

    public bool Scheduled(Plan p, DateTime t) {
        if(t == Skip) return false;
        if(Fixed) return Times.Split(' ').Contains(t.ToString("HH:mm", CultureInfo.InvariantCulture));
        int delta = Clock.Minute(t) - Anchor(p,t);
        return delta > 0 && delta % Minutes == 0;
    }
    public DateTime Next(Plan p, DateTime after) {
        var start = after.AddMinutes(1);
        if(p.PauseUntil > start) start = p.PauseUntil;
        if(p.TimedMode(start))start=p.ModeUntil;
        for(var day = start.Date; day <= start.Date.AddDays(8); day=day.AddDays(1)) {
            if(!Active(p,day.AddMinutes(Begin(p)))) continue;
            int first = Math.Max(Begin(p), day == start.Date ? Clock.Minute(start) : 0);
            IEnumerable<int> slots;
            if(Fixed) slots = Times.Split(' ').Select(x => Clock.Parse(x));
            else {
                int anchor = Anchor(p,day);
                int from = anchor + Math.Max(1,(first-anchor+Minutes-1)/Minutes)*Minutes;
                if(from>=Stop(p))continue;
                slots = Enumerable.Range(0,(Stop(p)-1-from)/Minutes+1).Select(i=>from+i*Minutes);
            }
            foreach(var m in slots) {
                if(m < first || m >= Stop(p)) continue;
                var time = day.AddMinutes(m);
                if(time != Skip && !p.Silent(time) && !Fired.Contains(time)) return time;
            }
        }
        return DateTime.MaxValue;
    }
    public DateTime Upcoming(Plan p, DateTime now) {
        var n = Next(p,now);
        return Later > now && Later < n && Active(p,Later) && !p.Silent(Later) ? Later : n;
    }
    public DateTime SnoozeTime(Plan p, DateTime now, int mins) {
        var time = now.AddMinutes(mins);
        var next = Next(p,now);
        return time >= next || !Active(p,time) || p.Silent(time) ? next : time;
    }
    public void Snooze(Plan p, DateTime now, int mins) {
        var time = SnoozeTime(p,now,mins);
        Later = time == Next(p,now) ? default : time;
        if(Later==default)p.Habits.Skip(Id);
        else p.Habits.Snooze(Id);
        Pending = false;
    }
    public void Finish(DateTime now, DateTime early = default) {
        if(early != default) Skip = early;
        if(Reset && !Fixed) Skip = default;
        Completed = now;
        Count++;
        Pending = false;
        Later = default;
    }
}

public static class Clock {
    public static DateTime Now => Floor(DateTime.Now);
    public static DateTime Floor(DateTime t) => new DateTime(t.Year,t.Month,t.Day,t.Hour,t.Minute,0);
    public static int Minute(DateTime t) => t.Hour*60+t.Minute;
    public static string Format(int m) => $"{m/60:00}:{m%60:00}";
    public static int Parse(string s, bool end=false) {
        if(end && s.Trim()=="24:00") return 1440;
        DateTime t;
        return DateTime.TryParseExact(s.Trim().Replace('：',':'),new[]{"H:mm","HH:mm"}, CultureInfo.InvariantCulture,
            DateTimeStyles.None,out t) ? Minute(t) : -1;
    }
    public static string Normalize(string s) {
        var slots = s.Split(new[]{' ',',','，','、',';','；','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(x=>Parse(x)).Distinct().OrderBy(x=>x).ToArray();
        if(slots.Length==0 || slots[0]<0) return null;
        return string.Join(" ",slots.Select(Format));
    }
    public static string Label(DateTime time) => time == DateTime.MaxValue ? "暂无提醒" :
        (time.Date == Now.Date ? "" : time.Date == Now.Date.AddDays(1) ? "明天 " : time.ToString("M月d日 ")) + Format(Minute(time));
}

public sealed class Store {
    readonly string path;
    static readonly XmlSerializer Xml = new XmlSerializer(typeof(Plan));
    public Store(string path) { this.path = path; }
    public Plan Load() {
        using(var input = File.OpenRead(path)) return (Plan)Xml.Deserialize(input);
    }
    public void Save(Plan p) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using(var output = File.Create(path+".tmp")) Xml.Serialize(output,p);
        if(File.Exists(path)) File.Replace(path+".tmp",path,path+".bak");
        else File.Move(path+".tmp",path);
    }
}
}
