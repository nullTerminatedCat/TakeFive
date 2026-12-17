using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using static Rest.UI;

namespace Rest {
static class HabitView {
    public static int Theme(int? score) => score==null?4:score<60?0:score<80?1:score<95?2:3;
    static readonly string[] names={"月光湖畔","日出山谷","晴日松林","极光雪峰","晨雾初开"};
    static readonly string[] colors={"#487293","#B95D32","#087961","#6250AC",Grey};
    static readonly string[] ranges={"0–59","60–79","80–94","95–100"};
    public static string Name(int? score) => names[Theme(score)];
    public static string ScoreText(HabitDay day) => day.Score.HasValue?day.Score+" 分":"待记录";

    public static Border Banner(HabitBook book,int? sample=null) {
        var d=book.On(Clock.Now);
        var score=sample??d.Score;
        string title=sample!=null?"主题预览   ·   "+Name(score):"今日习惯分    "+ScoreText(d)+"    ·    "+Name(score);
        string line=sample!=null?"预览不会改变实际分数，点「回到今天」返回":
            d.Total==0?"从第一次休息开始，记录自己的节奏":
            score==100?"每一轮都准时完成，保持这个节奏":
            "下一轮准时完成，可得 10 积分，今日习惯分将达到 "+d.NextScore+" 分";
        return Landscape(Col(T(title,23,"White",true),T(line,13,"#FAFFFF").Gap(t:7)),100,null,score);
    }
    static StackPanel Number(string label,string value,string color) {
        var text=T(value,21,color,true);
        text.HorizontalAlignment=HorizontalAlignment.Center;
        var title=T(label,12,Grey);
        title.HorizontalAlignment=HorizontalAlignment.Center;
        return Col(text,title.Gap(t:2));
    }
    public static UIElement Details(HabitBook book,Action<int?> preview) {
        var today=Clock.Now.Date;
        var d=book.On(today);
        var stats=new UniformGrid{Rows=1};
        var color=colors[Theme(d.Score)];
        stats.Children.Add(Number("今天积分","+"+d.Points,color));
        stats.Children.Add(Number("累计积分",book.Points.ToString(),Ink));
        stats.Children.Add(Number("连续完成",book.Streak+" 轮",Ink));
        stats.Children.Add(Number("最佳连续",book.Best+" 轮",Ink));
        var chart=new UniformGrid{Rows=1};
        var week=Enumerable.Range(0,7).Select(i=>book.On(today.AddDays(i-6))).ToArray();
        foreach(var day in week) {
            var fill=colors[Theme(day.Score)];
            var caption=T(day.Score?.ToString()??"—",13,fill,true);
            var bar=Card(null,0,day.Score==null?"#E5EFEB":fill,5);
            bar.Width=30;bar.Height=Math.Max(3,(day.Score??0)*.52);
            var date=T(day.Date==today?"今天":day.Date.ToString("M/d"),12,day.Date==today?Ink:Grey);
            var col=Col(caption,bar.Gap(t:4),date.Gap(t:4));
            col.VerticalAlignment=VerticalAlignment.Bottom;
            foreach(FrameworkElement child in col.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
            col.ToolTip=day.Total==0?"暂无记录":$"准时 {day.Timely} 轮，补做 {day.Late} 轮，错过 {day.Skipped} 轮";
            chart.Children.Add(col);
        }
        chart.Height=92;
        int days=week.Count(x=>x.Score>=80);
        var graph=Card(Col(Pair(T("近 7 天习惯分",15,Ink,true),T($"达到 80 分   {days} 天",13,Green,true)),chart),13);
        var themes=new UniformGrid{Rows=1};
        for(int i=0;i<4;i++) {
            int index=i;
            var button=B(names[i]+"  "+ranges[i],()=>preview(new[]{50,70,85,100}[index]),0);
            button.Padding=new Thickness(2,7,2,7);button.FontSize=13;
            button.Foreground=Color(colors[i]);
            themes.Children.Add(button.Gap(3,0,3));
        }
        var reset=B("回到今天",()=>preview(null),3);
        reset.Padding=new Thickness(6,3,6,3);
        var rules=Col(Pair(T("预览分数主题",14,Ink,true),reset),themes.Gap(t:8),
            T("习惯分 = 今日积分 ÷ 已结算轮次 ÷ 10 × 100。只反映休息习惯，不评估身体状况。",12,Grey).Gap(t:10),
            T("同轮只记一次。提前、5 分钟内完成或完整休息 +10，推迟或超时后完成 +7，跳过或错过 +0。",12,Grey).Gap(t:4));
        var summary=T($"今天    准时 {d.Timely}    ·    补做 {d.Late}    ·    错过 {d.Skipped}    ·    待处理 {book.Open.Count}",13,Grey);
        summary.HorizontalAlignment=HorizontalAlignment.Center;
        return Col(Card(Col(stats,summary.Gap(t:10)),13),graph.Gap(t:10),Card(rules,13).Gap(t:10));
    }
}
}
