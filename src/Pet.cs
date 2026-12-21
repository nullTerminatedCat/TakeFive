using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Forms=System.Windows.Forms;
using static Rest.UI;

namespace Rest {
sealed class PetMessages {
    readonly string[] lines={
        "你休息，我长叶子。","今天也在慢慢扎根。","小小一步，也算进步。","给肩膀放个小假吧。",
        "忙到这里，辛苦啦！","眨眨眼，看看远方。","伸个懒腰，和我一样！","歇一会儿，我帮你守着。",
        "你一放松，我就开心。","慢慢来，花会开的。","给自己留一点阳光。","抬头找找窗外的绿吧。",
        "今天的努力，我看见啦！","偶尔停下，也在成长。","松松手指，和我挥挥手。","下一片新叶，送给你。"
    };
    readonly Random random=new Random();
    int remaining;
    public string Next() {
        if(remaining==0) {
            var last=lines[0];
            for(int i=lines.Length-1;i>0;i--) {
                int j=random.Next(i+1);
                (lines[i],lines[j])=(lines[j],lines[i]);
            }
            if(lines[lines.Length-1]==last)
                (lines[0],lines[lines.Length-1])=(lines[lines.Length-1],lines[0]);
            remaining=lines.Length;
        }
        return lines[--remaining];
    }
}

sealed class Pet : FloatingPanel {
    const int SeedSize=122, SeedHeight=168, GrowthStep=6;
    readonly Grid body=new Grid();
    readonly TextBlock message=T("",13,Green,true);
    readonly TextBlock next=T("",14,Green,true), encouragement=T("",13,Ink);
    readonly PetMessages messages=new PetMessages();
    readonly Border bubble;
    readonly Border sign,fill=Card(null,0,"#9CE6BA",2);
    readonly TextBlock cue=T("",12,"White",true),remaining=T("",12,"#BCF8D6",true);
    readonly Action<double,double> moved;
    int taps;
    Viewbox plant;
    int points=-1,tree=-1,stage;
    Point start,origin;
    bool dragging;
    public Pet(Plan p,Action<double,double> moved,Action garden,Action settings,Action today):base(true,false,true) {
        this.moved=moved;
        Title="歇一会儿 · 桌面树宠";
        SizeToContent=SizeToContent.Manual;
        Width=178;Height=SeedHeight;
        var area=SystemParameters.WorkArea;
        Left=double.IsNaN(p.PetX)?area.Right-Width-28:p.PetX;
        Top=double.IsNaN(p.PetY)?area.Bottom-Height-72:p.PetY;
        SourceInitialized+=(o,e)=>Place(Left,Top);
        bubble=Card(message,7,"#FCF9FFFA",13);
        bubble.Opacity=0;bubble.IsHitTestVisible=false;
        bubble.HorizontalAlignment=HorizontalAlignment.Center;
        bubble.VerticalAlignment=VerticalAlignment.Top;
        bubble.BorderBrush=Color("#A2D8C2");
        body.Children.Add(bubble.Gap(t:5));
        var track=Card(fill,0,"#468878",2);
        track.Height=3;
        track.BorderThickness=fill.BorderThickness=new Thickness(0);
        fill.RenderTransformOrigin=new Point(0,.5);
        sign=Card(Col(Pair(cue,remaining.Gap(5)),track.Gap(t:4)),7,"#155D52",12);
        sign.VerticalAlignment=VerticalAlignment.Top;
        sign.IsHitTestVisible=false;sign.Display(false);
        body.Children.Add(sign.Gap(2,2,2));
        Content=body;
        next.MaxWidth=330;next.TextWrapping=TextWrapping.Wrap;
        var tip=new ToolTip{FontFamily=FontFamily,Template=(ControlTemplate)FindResource("PetTip"),
            Content=Col(next,encouragement.Gap(t:6),Divider().Gap(t:9,b:7),
                T("单击互动   ·   双击设置   ·   拖动移位   ·   右键菜单",12,Grey))};
        body.ToolTip=tip;
        tip.Opened+=(o,e)=>encouragement.Text=messages.Next();
        ToolTipService.SetInitialShowDelay(body,350);
        ToolTipService.SetShowDuration(body,12000);
        Update(p);
        ContextMenu=new ContextMenu{Template=(ControlTemplate)FindResource("PetMenu"),FontFamily=FontFamily};
        void Entry(string title,string icon,Action action) {
            var item=new MenuItem{Header=title,Template=(ControlTemplate)FindResource("PetEntry"),
                Icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(icon),Stroke=Color(Green),
                    StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,
                    StrokeEndLineCap=PenLineCap.Round,Width=21,Height=21}};
            item.Click+=(o,e)=>Dispatcher.BeginInvoke(action);
            ContextMenu.Items.Add(item);
        }
        Entry("提醒设置","M2 5 H6 M11 5 H19 M2 15 H11 M16 15 H19 M6 5 A2.5 2.5 0 1 1 6 5.01 M11 15 A2.5 2.5 0 1 1 11 15.01",settings);
        Entry("今日提醒","M10 2 A8 8 0 1 0 10.01 2 M10 6 V10 L14 12",today);
        Entry("休息花园","M10 19 V12 Q10 4 19 3 Q19 12 10 12 M10 15 Q2 15 2 7 Q10 7 10 15",garden);
        IsVisibleChanged+=(o,e)=>{if(!IsVisible)ContextMenu.IsOpen=false;};
        MouseLeftButtonDown+=(o,e)=>{
            if(e.ClickCount==2) {
                e.Handled=true;
                settings();
                return;
            }
            start=Pointer();origin=new Point(Left,Top);
            dragging=false;CaptureMouse();
        };
        MouseMove+=(o,e)=>{
            if(!IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed)return;
            var delta=Pointer()-start;
            if(!dragging && delta.Length<4)return;
            dragging=true;
            Place(origin.X+delta.X,origin.Y+delta.Y);
        };
        MouseLeftButtonUp+=(o,e)=>{
            if(!IsMouseCaptured)return;
            ReleaseMouseCapture();
            // Save the equivalent seed position so older settings and different stages share a baseline.
            if(dragging)moved(Left,Top+Height-SeedHeight);
            else Interact();
        };
    }
    Point Pointer() => PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(
        PointToScreen(Mouse.GetPosition(this)));
    void Place(double x,double y) {
        var target=PresentationSource.FromVisual(this).CompositionTarget;
        var mid=target.TransformToDevice.Transform(new Point(x+Width/2,y+Height/2));
        var area=Forms.Screen.FromPoint(new System.Drawing.Point((int)mid.X,(int)mid.Y)).WorkingArea;
        var a=target.TransformFromDevice.Transform(new Point(area.Left,area.Top));
        var b=target.TransformFromDevice.Transform(new Point(area.Right,area.Bottom));
        Left=Math.Max(a.X,Math.Min(x,b.X-Width));
        Top=Math.Max(a.Y,Math.Min(y,b.Y-Height));
    }
    public void Update(Plan p,string hint=null) {
        if(hint!=null && next.Text!=hint)next.Text=hint;
        int selected=Garden.Selected(p),total=p.Habits.Points;
        int current=Garden.Stage(Garden.Growth(total,selected));
        bool grew=selected==tree && current>stage;
        if(tree!=selected || current!=stage) {
            if(plant!=null)body.Children.Remove(plant);
            tree=selected;stage=current;
            int growth=stage*GrowthStep;
            double bottom=Top+Height;
            Height=SeedHeight+growth;
            if(PresentationSource.FromVisual(this)==null)Top=bottom-Height;
            else Place(Left,bottom-Height);
            plant=Garden.Art(tree,stage,SeedSize+growth,true);
            plant.VerticalAlignment=VerticalAlignment.Bottom;
            plant.Cursor=Cursors.Hand;
            plant.Effect=new DropShadowEffect{BlurRadius=8,ShadowDepth=3,Opacity=.25};
            body.Children.Insert(0,plant.Gap(b:2));
        }
        if(points>=0 && total>points) {
            string text=grew?Garden.Label(tree,total)+"！":$"休息完成  +{total-points} 分";
            if(Garden.Unlocked(total)>Garden.Unlocked(points))text="丰收啦！新树已解锁";
            React(text);
        }
        points=total;
    }
    internal void ShowSign(string text,int seconds,int total) {
        bool show=seconds>0 && total>0;
        bool entering=show && sign.Visibility!=Visibility.Visible;
        sign.Display(show);bubble.Display(!show);
        if(!show)return;
        cue.Text=text;remaining.Text=seconds+" 秒";
        fill.RenderTransform=new ScaleTransform((double)seconds/total,1);
        if(entering && SystemParameters.ClientAreaAnimation)Garden.Bounce(plant);
    }
    internal void Interact() {
        int effect=taps++%3;
        string line=effect==0?Garden.Label(tree,points)+"  ·  "+points+" 分":messages.Next();
        React(line,effect);
    }
    void React(string text,int effect=0) {
        message.Text=text;
        var fade=new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.3))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.8))));
        bubble.BeginAnimation(OpacityProperty,fade);
        if(!SystemParameters.ClientAreaAnimation)return;
        if(effect==0)Garden.Bounce(plant);
        else {
            plant.RenderTransformOrigin=new Point(.5,.9);
            var motion=new DoubleAnimationUsingKeyFrames();
            void Key(double value,int ms) => motion.KeyFrames.Add(new EasingDoubleKeyFrame(value,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)),new SineEase{EasingMode=EasingMode.EaseInOut}));
            if(effect==1) {
                var wiggle=new RotateTransform();
                plant.RenderTransform=wiggle;
                Key(-10,110);Key(9,300);Key(-5,470);Key(0,620);
                wiggle.BeginAnimation(RotateTransform.AngleProperty,motion);
            } else {
                var pulse=new ScaleTransform();
                plant.RenderTransform=pulse;
                Key(.95,90);Key(1.08,220);Key(1,340);Key(1.05,450);Key(1,600);
                pulse.BeginAnimation(ScaleTransform.ScaleXProperty,motion);
                pulse.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
            }
        }
        for(int i=0;i<5;i++) {
            var star=T(effect==2?"♥":"✦",16+i%3*4,effect==2?(i%2==0?"#F35882":"#FF95AC"):
                i%2==0?"#FFBA37":"#60D7B1",true);
            star.IsHitTestVisible=false;
            var fly=new TranslateTransform();
            star.RenderTransform=fly;
            star.HorizontalAlignment=HorizontalAlignment.Center;
            body.Children.Add(star);
            var time=TimeSpan.FromMilliseconds(700+i*85);
            var burst=new DoubleAnimation(1,0,time);
            burst.Completed+=(o,e)=>body.Children.Remove(star);
            fly.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,(i-2)*38,time));
            fly.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(24,-38+Math.Abs(i-2)*18,time));
            star.BeginAnimation(OpacityProperty,burst);
        }
    }
}
}
