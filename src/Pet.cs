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
sealed class Pet : FloatingPanel {
    readonly Grid body=new Grid();
    readonly TextBlock message=T("",13,Green,true);
    readonly Border bubble;
    readonly Action<double,double> moved;
    readonly Action garden;
    Viewbox plant;
    int points=-1,tree=-1,stage;
    Point start,origin;
    bool dragging;
    public Pet(Plan p,Action<double,double> moved,Action garden):base(true,false,true) {
        this.moved=moved;this.garden=garden;
        Title="歇一会儿 · 桌面树宠";
        SizeToContent=SizeToContent.Manual;
        Width=178;Height=168;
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
        Content=body;
        Update(p);
        MouseLeftButtonDown+=(o,e)=>{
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
            if(dragging)moved(Left,Top);
            else React(Garden.Label(tree,points)+"  ·  "+points+" 分");
        };
        MouseRightButtonUp+=(o,e)=>this.garden();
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
    public void Update(Plan p) {
        int selected=Garden.Selected(p),total=p.Habits.Points;
        int current=Garden.Stage(Garden.Growth(total,selected));
        bool grew=selected==tree && current>stage;
        if(tree!=selected || current!=stage) {
            if(plant!=null)body.Children.Remove(plant);
            tree=selected;stage=current;
            plant=Garden.Art(tree,stage,122,true);
            plant.VerticalAlignment=VerticalAlignment.Bottom;
            plant.Cursor=Cursors.Hand;
            plant.ToolTip="单击互动  ·  拖动移位  ·  右键打开花园";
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
    internal void React(string text) {
        message.Text=text;
        Garden.Bounce(plant);
        var fade=new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.3))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.8))));
        bubble.BeginAnimation(OpacityProperty,fade);
        if(!SystemParameters.ClientAreaAnimation)return;
        for(int i=0;i<5;i++) {
            var star=T("✦",16+i%3*4,i%2==0?"#FFBA37":"#60D7B1",true);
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
