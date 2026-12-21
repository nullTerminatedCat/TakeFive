using System;
using System.Runtime.InteropServices;

namespace Rest {
// Only the elapsed time since input is sampled. No keyboard or mouse hooks.
sealed class IdleMonitor {
    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size, Tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("kernel32.dll")] static extern long GetTickCount64();
    long? unavailableSince;
    long restEnded;
    public void EndRest() { restEnded=GetTickCount64();unavailableSince=null; }
    public bool Away {get;private set;}

    public bool Poll(Plan plan,bool unavailable) {
        if(!plan.SmartIdle && !Away && !unavailableSince.HasValue)return false;
        var input=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
        bool ok=plan.SmartIdle && GetLastInputInfo(ref input);
        long ticks=GetTickCount64();
        // LASTINPUTINFO wraps every 49.7 days.
        uint elapsed=unchecked((uint)ticks-input.Tick);
        // Hands off during a countdown is expected. Don't reset the hourly schedule on return.
        if(restEnded!=0)elapsed=(uint)Math.Min(elapsed,ticks-restEnded);
        return Observe(plan,DateTime.Now,ticks,ok?(uint?)elapsed:null,unavailable);
    }

    // A lock or suspend may end with fresh input before the next timer tick.
    public bool Observe(Plan plan,DateTime now,long ticks,uint? idleMs,bool unavailable) {
        if(!plan.SmartIdle) {
            bool changed=Away;
            Away=false;unavailableSince=null;
            return changed;
        }
        long threshold=plan.IdleThreshold*60000L;
        long elapsed=idleMs??0;
        if(unavailable && !unavailableSince.HasValue)unavailableSince=ticks-elapsed;
        if(unavailableSince.HasValue)elapsed=Math.Max(elapsed,ticks-unavailableSince.Value);
        if(!unavailable)unavailableSince=null;
        bool entered=!Away && elapsed>=threshold;
        if(entered) {
            Away=true;
            plan.BeginAbsence(now.AddMilliseconds(-elapsed));
        }
        if(Away && !unavailable && idleMs.HasValue && idleMs.Value<threshold) {
            Away=false;
            plan.ReturnFromAbsence(Clock.Floor(now));
            return true;
        }
        return entered;
    }
}
}
