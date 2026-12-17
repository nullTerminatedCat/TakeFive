using System;
using System.Collections.Generic;
using System.Linq;

namespace Rest {
public sealed class HabitDay {
    public DateTime Date;
    public int Timely, Late, Skipped;
    public HabitDay Copy() => (HabitDay)MemberwiseClone();
    public int Total => Timely+Late+Skipped;
    public int Points => Timely*10+Late*7;
    public int? Score => Total==0 ? (int?)null : Percent(Points,Total);
    public int NextScore => Percent(Points+10,Total+1);
    static int Percent(int points,int total) => (int)Math.Round(points*10.0/total,MidpointRounding.AwayFromZero);
}

public sealed class Opportunity {
    public DateTime At;
    public List<string> Tasks=new List<string>();
    public bool Snoozed;
}

public sealed class HabitBook {
    public List<HabitDay> Days=new List<HabitDay>();
    public List<Opportunity> Open=new List<Opportunity>();
    public int Streak,Best,Points;
    public HabitBook Copy() {
        var book=(HabitBook)MemberwiseClone();
        book.Days=Days.Select(d=>d.Copy()).ToList();
        book.Open=Open.Select(r=>new Opportunity{At=r.At,Snoozed=r.Snoozed,Tasks=r.Tasks.ToList()}).ToList();
        return book;
    }
    public HabitDay On(DateTime date) => Days.FirstOrDefault(d=>d.Date==date.Date) ?? new HabitDay{Date=date.Date};

    // A merged notification represents one opportunity, even when several tasks are confirmed.
    void Record(DateTime at,int points) {
        var day=On(at);
        if(day.Total==0)Days.Add(day);
        if(points==10)day.Timely++;
        else if(points==7)day.Late++;
        else day.Skipped++;
        Streak=points>0?Streak+1:0;
        Best=Math.Max(Best,Streak);
        Points+=points;
    }
    public bool Rollover(DateTime now) {
        bool changed=false;
        foreach(var round in Open.Where(x=>x.At.Date<now.Date).ToArray()) {
            Open.Remove(round);
            Record(round.At,0);
            changed=true;
        }
        return Days.RemoveAll(d=>d.Date<now.Date.AddDays(-89))>0 || changed;
    }
    public void Offer(DateTime now,List<Reminder> due,HashSet<string> repeated) {
        if(due.Count==0)return;
        var fresh=due.Select(r=>r.Id).Where(id=>!repeated.Contains(id)).ToList();
        foreach(var id in fresh)Skip(id);
        // Re-displaying a snoozed item carries the original opportunity forward.
        var carried=Open.Where(x=>x.Tasks.Any(repeated.Contains)).ToArray();
        if(fresh.Count==0 && carried.Length==0)return;
        foreach(var old in carried)Open.Remove(old);
        Open.Add(new Opportunity {
            At=carried.Length==0?now:carried.Min(x=>x.At),
            Tasks=fresh.Concat(carried.SelectMany(x=>x.Tasks)).Distinct().ToList(),
            Snoozed=carried.Length>0
        });
    }
    public void Snooze(string id) {
        var round=Open.Find(x=>x.Tasks.Contains(id));
        if(round!=null)round.Snoozed=true;
    }
    public void Skip(string id) {
        var round=Open.Find(x=>x.Tasks.Contains(id));
        if(round==null)return;
        round.Tasks.Remove(id);
        if(round.Tasks.Count==0) {
            Open.Remove(round);
            Record(round.At,0);
        }
    }
    public void Complete(string id,DateTime now,bool early=false) {
        var round=Open.Find(x=>x.Tasks.Contains(id));
        if(round!=null) {
            Open.Remove(round);
            Record(round.At,round.Snoozed || now>round.At.AddMinutes(5)?7:10);
        } else if(early)Record(now,10);
    }
    // The countdown owns the opportunity until it ends, including across midnight.
    public Opportunity TakeBreak(IEnumerable<Reminder> items) {
        var ids=new HashSet<string>(items.Select(r=>r.Id));
        var round=Open.Find(x=>x.Tasks.Any(ids.Contains));
        if(round!=null)Open.Remove(round);
        return round;
    }
    public void FinishBreak(Opportunity round) {
        if(round!=null)Record(round.At,round.Snoozed?7:10);
    }
    public void Retain(IEnumerable<Reminder> items) {
        var live=new HashSet<string>(items.Where(r=>r.Enabled && (r.Pending || r.Later!=default)).Select(r=>r.Id));
        foreach(var round in Open)round.Tasks.RemoveAll(id=>!live.Contains(id));
        Open.RemoveAll(x=>x.Tasks.Count==0);
    }
}
}
