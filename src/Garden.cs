using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Rest.UI;

namespace Rest {
static class Garden {
    static readonly string[] Trees={"金橘","樱桃","柠檬"};
    static readonly string[] Steps={"种子","发芽","幼苗","成长","大树","开花","结果"};
    static readonly int[] Targets={0,100,300,800,1500,3000,5000};
    const int Cycle=5000;
    public static int Unlocked(int total) => Math.Min(Trees.Length,1+total/Cycle);
    public static string Label(int tree,int points) => Trees[tree]+" · "+Steps[Stage(Growth(points,tree))];
    public static int Stage(int points) => Math.Max(0,Array.FindLastIndex(Targets,x=>x<=points));
    public static int Growth(int total,int tree) => Math.Max(0,Math.Min(Cycle,total-tree*Cycle));
    public static int Selected(Plan p) => Math.Max(0,Math.Min(Math.Min(Trees.Length-1,p.PlantIndex),p.Habits.Points/Cycle));
    public static Button Mini(Plan p,Action open) {
        int i=Selected(p),stage=Stage(Growth(p.Habits.Points,i));
        var b=B("",open,3);
        b.Background=Color("#E9F6FAE8");
        b.Padding=new Thickness(3,0,3,0);
        b.Content=Art(i,stage,64);
        b.ToolTip=Trees[i]+" · "+Steps[stage]+"   查看休息花园";
        System.Windows.Automation.AutomationProperties.SetName(b,"休息花园");
        return b;
    }

    public static UIElement View(HabitBook book,int tree,int pinned,bool panel,Action<int> select,Action pin) {
        int total=book.Points,basePoints=tree*Cycle,points=Growth(total,tree),stage=Stage(points);
        bool locked=total<basePoints,ripe=points==Cycle;
        var shelf=new UniformGrid{Columns=Trees.Length};
        for(int i=0;i<Trees.Length;i++) {
            int index=i;
            string sub=total<i*Cycle?$"{i*Cycle} 分解锁":Steps[Stage(Growth(total,i))]+(pinned==i?"  ·  当前":"");
            var button=B("",()=>select(index),i==tree?2:0);
            button.Content=Row(Art(i,6,48),Col(T(Trees[i],15,i==tree?Green:Ink,true),T(sub,12,Grey).Gap(t:3)).Gap(12));
            button.Padding=new Thickness(4,6,4,6);
            if(i==tree)button.BorderBrush=Color("#63AE98");
            System.Windows.Automation.AutomationProperties.SetName(button,Trees[i]);
            shelf.Children.Add(button.Gap(i==0?0:5,0,i==Trees.Length-1?0:5));
        }
        string goal=locked?$"再积 {basePoints-total} 分就能播种":ripe?
            (tree==Trees.Length-1?"三棵果树都已结果，花园丰收了！":"已解锁"+Trees[tree+1]+"，去看看新植物吧！"):
            $"再积 {Targets[stage+1]-points} 分进入「{Steps[stage+1]}」";
        var progress=new Grid{Height=8};
        double fraction=ripe?1:(double)points/Targets[stage+1];
        progress.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(fraction,GridUnitType.Star)});
        progress.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-fraction,GridUnitType.Star)});
        var track=Card(null,0,"#E5EFEB",4);Grid.SetColumnSpan(track,2);
        progress.Children.Add(track);progress.Children.Add(Card(null,0,"#199875",4));
        var title=T(Trees[tree]+"  ·  "+(locked?"待解锁":Steps[stage]),22,Ink,true);
        var action=B("选为伙伴",pin,2);
        action.Display(!locked && (tree!=pinned || !panel));
        var caption=locked?"成熟形态预览":ripe?"这棵树会一直留在花园里":$"本株成长值   {points} / {Targets[stage+1]}";
        var details=Col(Pair(title,action),T(goal,15,Green,true).Gap(t:14),
            progress.Gap(t:12),T(caption,12,Grey).Gap(t:7),
            T("完成休息获得积分，点点小树和它打个招呼吧。",13,Grey).Gap(t:10));
        details.VerticalAlignment=VerticalAlignment.Center;
        var art=Art(tree,locked?6:stage,146,true);
        var scene=new Canvas{Width=213,Height=152,Clip=new RectangleGeometry(new Rect(0,0,213,152),15,15)};
        void Layer(string data,string fill) => scene.Children.Add(new Path{Data=Geometry.Parse(data),Fill=Color(fill)});
        Layer("M168 13 A20 20 0 1 0 168.1 13","#A0FFFFFF");
        Layer("M-5 52 Q1 41 13 44 C21 22 42 26 47 41 Q60 40 65 52Z M139 63 Q144 53 153 56 C161 41 177 38 183 55 Q198 51 202 63Z","#B0FFFFFF");
        Layer("M0 105 Q25 70 86 98 T213 84 V152 H0Z",new[]{"#CFDFAD","#F4C8C8","#D4E6B1"}[tree]);
        Layer("M0 102 Q58 126 111 111 T213 104 V152 H0Z",new[]{"#ADD6BA","#EBB4BA","#B3D4A7"}[tree]);
        Layer("M0 130 Q102 113 213 130 V152 H0Z","#65FFFFED");
        Layer("M18 129 Q9 122 12 116 Q20 118 18 129 Q19 118 27 118 Q25 126 18 129 M179 117 Q170 112 170 106 Q178 105 179 117 Q180 106 190 106 Q186 115 179 117","#9CFFFFFF");
        Canvas.SetLeft(art,33);Canvas.SetTop(art,4);scene.Children.Add(art);
        var picture=Card(scene,0,new[]{"#F7F2D8","#FDEDEE","#F0F5DF"}[tree],16);
        picture.Width=215;
        picture.Cursor=System.Windows.Input.Cursors.Hand;
        picture.MouseLeftButtonUp+=(o,e)=>Bounce(art);
        var hero=Card(Pair(details.Gap(24,0,12),null,picture),12);
        var steps=new UniformGrid{Columns=Steps.Length};
        for(int i=0;i<Steps.Length;i++) {
            bool current=!locked && i==stage;
            var label=Col(Art(tree,i,48),T(Steps[i],13,current?Green:Ink,true),
                T((basePoints+Targets[i])+" 分",12,Grey).Gap(t:2));
            foreach(FrameworkElement child in label.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
            steps.Children.Add(Card(label,4,current?Mint:"White",10).Gap(3,0,3));
        }
        return Col(shelf,hero.Gap(t:10),Card(Col(T("生长图鉴  ·  累计积分",13,Grey,true).Gap(6,0,0,5),steps),10).Gap(t:10));
    }

    // A shared vector illustration keeps the small tray preview and full garden in sync.
    public static void Bounce(FrameworkElement item) {
        var hop=new TranslateTransform();
        item.RenderTransform=hop;
        var motion=new DoubleAnimation(0,-10,TimeSpan.FromMilliseconds(230)){
            AutoReverse=true,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
        hop.BeginAnimation(TranslateTransform.YProperty,motion);
    }
    public static Viewbox Art(int tree,int stage,int size,bool alive=false) {
        var root=new Canvas{Width=180,Height=180};
        var c=root;
        string dark=new[]{"#165E50","#276658","#466C36"}[tree];
        string green=new[]{"#299565","#41946A","#79A636"}[tree];
        string light=new[]{"#8DD069","#ADD876","#C3DC65"}[tree];
        string pot=new[]{"#DA8053","#BE6970","#388B85"}[tree];
        void Put(FrameworkElement item,double x,double y) {
            Canvas.SetLeft(item,x);Canvas.SetTop(item,y);c.Children.Add(item);
        }
        void Dot(double x,double y,double rx,double ry,string fill) =>
            Put(new Ellipse{Width=2*rx,Height=2*ry,Fill=Color(fill)},x-rx,y-ry);
        void Draw(string data,string fill,double x=0,double y=0,double angle=0) =>
            Put(new Path{Data=Geometry.Parse(data),Fill=Color(fill),RenderTransform=new RotateTransform(angle)},x,y);
        void Leaf(int x,int y,int angle,string tone) {
            Draw("M0 0 Q-12 -21 11 -34 Q25 -9 0 0",tone,x,y,angle);
            Draw("M0 0 Q1 -15 9 -29 Q4 -15 3 0","#70F3FFC0",x,y,angle);
        }
        Dot(90,166,51,7,"#22265142");
        Draw("M53 124 H127 L120 157 Q119 166 109 166 H71 Q61 166 60 157Z",pot);
        Draw("M56 130 H125 L123 138 H58Z","#280F2D26");
        Draw("M60 153 Q90 170 121 149 L120 157 Q119 166 109 166 H71 Q61 166 60 157Z","#160D2522");
        Draw("M60 136 H64 L66 148 Q65 152 63 147Z","#50FFFFFF");
        Draw("M52 119 H128 Q134 119 134 125 V129 Q134 133 128 133 H52 Q46 133 46 129 V125 Q46 119 52 119Z",pot);
        Dot(90,120,43,6,"#F6AF76");Dot(90,120,38,4,"#743F31");
        if(size>=64) {
            Dot(70,151,5,2.8,"#FBA69A");Dot(110,151,5,2.8,"#FBA69A");
            Draw("M84 149 Q90 156 96 149 Q91 162 84 149Z","#47282A");
            var eyes=new Canvas{Width=180,Height=180};
            root.Children.Add(eyes);
            c=eyes;
            foreach(int x in new[]{76,104}) {
                Dot(x,146,3.6,4.7,"#382C31");Dot(x-1,144,1.2,1.4,"#FFFFFF");
            }
            if(alive && SystemParameters.ClientAreaAnimation) {
                var blink=new ScaleTransform(1,1,90,146);
                eyes.RenderTransform=blink;
                var motion=new DoubleAnimationUsingKeyFrames{RepeatBehavior=RepeatBehavior.Forever};
                motion.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4))));
                motion.KeyFrames.Add(new LinearDoubleKeyFrame(.08,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.09))));
                motion.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.18))));
                blink.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
            }
        }
        c=new Canvas{Width=180,Height=180};
        root.Children.Add(c);
        if(alive && SystemParameters.ClientAreaAnimation) {
            var sway=new RotateTransform(0,90,120);
            c.RenderTransform=sway;
            var wind=new DoubleAnimation(-4,4,TimeSpan.FromSeconds(2.2)){AutoReverse=true,
                RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            Timeline.SetDesiredFrameRate(wind,24);
            sway.BeginAnimation(RotateTransform.AngleProperty,wind);
        }
        if(stage==0) {
            Draw("M87 119 C60 115 63 83 101 73 C119 91 117 123 87 119","#A46231");
            Draw("M71 103 Q68 83 101 73 C113 109 80 121 71 103","#E99D4A");
            Draw("M75 102 Q72 91 93 81 Q80 92 75 102","#FFE1A3");
            Draw("M90 31 C83 45 68 57 90 65 C111 57 97 45 90 31","#56B3C7");
            Dot(85,55,3,4,"White");
        } else if(stage<4) {
            Draw("M87 121 Q86 91 91 78 L95 79 Q90 99 93 121",dark);
            Leaf(90,99,-74,green);Leaf(90,86,38,light);
            if(stage>=2) {
                Draw("M90 84 L84 56 L88 55 L95 84",dark);
                Leaf(89,73,-67,dark);Leaf(87,61,36,green);
            }
            if(stage==3) {
                Leaf(86,59,-35,light);Leaf(92,107,67,green);
                Leaf(92,88,87,dark);Leaf(88,64,-95,green);
            }
        } else {
            Draw("M81 121 Q88 103 85 93 L53 68 L85 85 L92 40 L96 89 L132 66 L96 99 Q95 110 99 121Z","#8F5439");
            Dot(90,59,48,42,dark);Dot(51,68,27,27,dark);Dot(128,67,28,29,dark);
            Dot(63,46,30,26,green);Dot(114,47,30,29,green);Dot(88,34,28,26,green);
            Dot(80,61,31,28,green);Dot(121,63,25,20,green);
            Leaf(80,55,-58,light);Leaf(99,44,30,light);Leaf(54,77,-44,green);
            Leaf(75,80,16,dark);Leaf(119,84,40,light);Leaf(98,63,71,dark);
            foreach(var pt in new[]{new Point(52,52),new Point(84,32),new Point(122,46),new Point(101,76),new Point(62,81)}) {
                double x=pt.X,y=pt.Y;
                if(stage==5) {
                    for(int k=0;k<5;k++)Dot(x+6*Math.Sin(k*1.257),y+6*Math.Cos(k*1.257),5,5,tree==1?"#FFD9E0":"#FFFFF4");
                    Dot(x,y,4,4,"#FFB632");
                } else if(stage==6) {
                    if(tree==1) {
                        Draw("M-7 0 L0 -16 L8 1 L5 1 L0 -10 L-4 1Z","#743938",x,y);
                        Dot(x-6,y,7,7,"#CB3251");Dot(x+6,y+2,7,7,"#FC5060");
                    } else Dot(x,y,10,tree==2?13:10,tree==2?"#FFDD47":"#FF9631");
                    Dot(x-4,y-3,2,2,"#FFF3BC");
                }
            }
        }
        foreach(var pt in new[]{new Point(26,96),new Point(138,19),new Point(36,29),new Point(145,100)})
            Draw("M0 -7 L2 -2 6 0 2 2 0 7 -2 2 -6 0 -2 -2Z","#E8AE43",pt.X,pt.Y);
        return new Viewbox{Child=root,Height=size,Width=size};
    }
}
}
