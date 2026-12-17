using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Imaging;

namespace Rest {
static class UI {
    public const string Ink="#162F30", Grey="#576F70", Green="#097963", Mint="#E1F5EE", Line="#DFE9E6", Paper="#F4F8F7";
    public static Brush Color(string value) => (Brush)new BrushConverter().ConvertFromString(value);
    public static void Theme() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme"))
            Application.Current.Resources = (ResourceDictionary)XamlReader.Load(stream);
    }
    public static void WindowStyle(Window w,string title,int width,int height=0) {
        w.Title=title;
        w.Background=Color(Paper);
        w.Foreground=Color(Ink);
        w.FontFamily=new FontFamily("Microsoft YaHei UI");
        w.FontSize=14;
        w.UseLayoutRounding=true;
        w.TextOptions();
        w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
        w.Width=Math.Min(width,SystemParameters.WorkArea.Width-12);
        w.MaxHeight=SystemParameters.WorkArea.Height-12;
        w.ResizeMode=ResizeMode.NoResize;
        if(height>0) w.Height=Math.Min(height,w.MaxHeight);
        else w.SizeToContent=SizeToContent.Height;
    }
    static void TextOptions(this Window w) => System.Windows.Media.TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
    public static TextBlock T(string s,double size=14,string color=Ink,bool bold=false) =>
        new TextBlock {Text=s, FontSize=size, Foreground=Color(color), FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    public static Button B(string s, Action click,int style=0) {
        var b = new Button {Content=s,Background=Color(style==1?Green:style==2?Mint:style==3?"Transparent":"White"),
            Foreground=Color(style==1?"White":style==0?Ink:Green),BorderBrush=Color(style==0?Line:"Transparent"),
            VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(o,e)=>click();
        return b;
    }
    public static TextBox Box(string s,int width=0,int max=80) {
        var b=new TextBox{Text=s,MaxLength=max};
        if(width>0) b.Width=width;
        return b;
    }
    public static CheckBox Check(string s, bool value) => new CheckBox {Content=s,IsChecked=value,VerticalAlignment=VerticalAlignment.Center};
    public static bool On(this CheckBox c) => c.IsChecked==true;
    public static E Gap<E>(this E e,double l=0,double t=0,double r=0,double b=0) where E:FrameworkElement {
        e.Margin=new Thickness(l,t,r,b);return e;
    }
    public static StackPanel Col(params UIElement[] items) {
        var p=new StackPanel();
        foreach(var i in items) if(i!=null)p.Children.Add(i);
        return p;
    }
    public static StackPanel Row(params UIElement[] items) {
        var p=Col(items); p.Orientation=Orientation.Horizontal;
        p.VerticalAlignment=VerticalAlignment.Center;
        return p;
    }
    public static DockPanel Pair(UIElement body,UIElement right,UIElement left=null) {
        var p=new DockPanel();
        if(right!=null) {DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);}
        if(left!=null) {DockPanel.SetDock(left,Dock.Left);p.Children.Add(left);}
        p.Children.Add(body);
        return p;
    }
    public static ScrollViewer Scroll(UIElement child) => new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public static DockPanel Page(UIElement top,UIElement center,UIElement bottom) {
        var p=new DockPanel{Background=Color(Paper)};
        DockPanel.SetDock(top,Dock.Top); p.Children.Add(top);
        DockPanel.SetDock(bottom,Dock.Bottom); p.Children.Add(bottom);
        p.Children.Add(Scroll(center));
        return p;
    }
    public static Border Card(UIElement child, int pad=16,string bg="White",int radius=12) =>
        new Border {Child=child, CornerRadius=new CornerRadius(radius),Background=Color(bg),Padding=new Thickness(pad),
            BorderThickness=new Thickness(1),BorderBrush=Color(bg=="White"?Line:bg)};
    public static Border Divider() => new Border{Height=1,Background=Color(Line)};
    public static CheckBox Toggle(string label,bool value) {
        var control=Check(label,value);
        control.Style=(Style)Application.Current.FindResource("Switch");
        control.ToolTip=label;
        System.Windows.Automation.AutomationProperties.SetName(control,label);
        return control;
    }
    public static Border Landscape(UIElement copy,int height,UIElement right=null,int? score=null) {
        // Draw the artwork in a fixed coordinate space and fit it to the header.
        var scene=new Canvas {Width=330,Height=104,ClipToBounds=true};
        void Shape(string data,string color,bool stroke=false) {
            var path=new Path {Data=Geometry.Parse(data)};
            if(stroke) {
                path.Stroke=Color(color);path.StrokeThickness=1.6;
                path.StrokeStartLineCap=path.StrokeEndLineCap=PenLineCap.Round;
            } else path.Fill=Color(color);
            scene.Children.Add(path);
        }
        var theme=HabitView.Theme(score);
        if(theme==0) {
            Shape("M206,9 A23,23 0 1 0 235,37 A25,25 0 0 1 206,9","#F8ECCC");
            Shape("M121,42 Q121,36 129,35 C132,18 155,19 159,33 Q173,31 176,42Z M244,48 Q249,40 255,42 C259,28 277,28 280,42 Q292,42 292,48Z","#80EDF6FF");
            Shape("M15,104 Q94,51 163,65 T330,51 V104Z","#82AFC5");
            Shape("M44,104 Q147,58 208,76 T330,65 V104Z","#537E9E");
            Shape("M117,104 Q206,72 290,84 L330,79 V104Z","#385475");
            Shape("M167,73 H195 M207,83 H230 M137,86 H161 M243,71 H259","#BBDBE9",true);
        } else if(theme==1) {
            Shape("M222,19 A39,39 0 1 0 222.01,19","#45FFE8B1");
            Shape("M222,29 A29,29 0 1 0 222.01,29","#FFF1B1");
            Shape("M28,104 L142,55 183,71 215,57 236,69 284,42 330,59 V104Z","#EEAA6B");
            Shape("M10,104 L113,70 Q218,57 330,68 V104Z","#C67553");
            Shape("M95,104 Q140,62 210,89 T330,73 V104Z","#864763");
            Shape("M194,69 H245 M203,74 H231 M212,79 H225","#FFDF93",true);
            Shape("M144,41 Q150,40 153,45 Q155,39 161,38 M165,25 Q169,25 171,28 Q173,24 177,24","#FFF2E0",true);
        } else if(theme==3) {
            Shape("M33,84 C76,26 165,43 192,0 L228,0 C190,65 116,10 33,84","#668DE0DD");
            Shape("M126,76 Q163,34 200,33 T294,0 H330 C258,53 196,23 126,76","#9947E9CD");
            Shape("M101,85 Q153,36 223,43 T330,7 V35 Q281,59 223,49 T101,85","#627F9DFB");
            Shape("M0,104 L109,72 141,83 187,52 214,73 264,38 330,84 V104Z","#6366A8");
            Shape("M225,65 L264,38 291,57 267,50 255,61 258,50Z M163,68 L187,52 200,62 188,58 182,64 182,59Z","#CDD6FF");
            Shape("M60,104 L138,82 186,94 235,70 265,81 308,55 330,69 V104Z","#393E7F");
            Shape("M135,104 Q221,80 250,90 T330,79 V104Z","#262950");
        } else {
        Shape("M207,14 A30,30 0 1 0 207.01,14","#22FFF3B8");
        Shape("M207,24 A20,20 0 1 0 207.01,24","#FFE4A1");
        Shape("M32,99 Q104,39 155,58 T248,49 Q292,21 330,34 V104 H32 Z","#71B8A0");
        Shape("M0,104 C91,98 113,45 188,67 S276,56 330,42 V104 Z","#409482");
        Shape("M69,104 Q111,75 166,82 C226,91 241,42 330,58 V104 Z","#227667");
        Shape("M111,104 C181,74 211,110 271,79 Q300,62 330,65 V104 Z","#14584F");
        Shape("M128,31 Q134,30 137,35 Q139,29 145,28 M157,20 Q161,20 163,23 Q165,19 169,19","#E6FFF1",true);
        if(theme==2) {
            Shape("M124,102 L139,76 132,76 142,55 152,76 146,76 160,102Z M246,104 L266,72 257,72 269,47 281,72 274,72 292,104Z","#164F43");
            Shape("M263,104 L286,68 278,68 294,31 310,68 302,68 324,104Z M303,104 L321,56 337,104Z","#0C413B");
        } else Shape("M311,104 Q302,62 282,37 M296,63 Q264,63 259,47 Q282,46 296,63 M302,78 Q303,51 320,40 Q323,65 302,78 M308,94 Q276,90 269,71 Q296,70 308,94","#0C4944");
        }
        if(theme==0 || theme==3) {
            foreach(var star in new[]{new Point(106,24),new Point(162,14),new Point(253,22),new Point(290,11),new Point(188,48),new Point(311,42)}) {
                var sparkle=new Path{Data=Geometry.Parse("M0,4 L3,3 4,0 5,3 8,4 5,5 4,8 3,5Z"),Fill=Color("#FFFAD7")};
                Canvas.SetLeft(sparkle,star.X);Canvas.SetTop(sparkle,star.Y);scene.Children.Add(sparkle);
            }
        }
        var grid=new Grid{Height=height,ClipToBounds=true};
        grid.Children.Add(new Viewbox {Child=scene,HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Bottom,Width=height*330.0/104,Height=height,IsHitTestVisible=false});
        var text=Pair(copy,right);
        text.VerticalAlignment=VerticalAlignment.Center;
        grid.Children.Add(text.Gap(height>=96?24:18,0,16));
        var banner=Card(grid,0,"#155D52",16);
        banner.BorderThickness=new Thickness(0);
        var start=new[]{"#293E60","#793B49","#0D5141","#232545","#0F4D46"}[theme];
        var end=new[]{"#456E96","#DB774A","#17826B","#54468D","#207C6B"}[theme];
        banner.Background=new LinearGradientBrush(((SolidColorBrush)Color(start)).Color,((SolidColorBrush)Color(end)).Color,0);
        grid.SizeChanged+=(o,e)=>grid.Clip=new RectangleGeometry(new Rect(grid.RenderSize),16,16);
        return banner;
    }
    public static void Display(this UIElement e,bool shown) => e.Visibility=shown ? Visibility.Visible:Visibility.Collapsed;
    public static Border Badge(int kind) {
        string[] paths = {
            "M3,3 L6,21 L18,21 L21,3 Z M5,10 Q9,8 12,10 T19,10",
            "M10,4 A3,3 0 1 1 9.99,4 M7,21 L7,16 L4,16 L5,12 Q5,10 8,10 L12,10 Q15,10 15,12 L16,16 L13,16 L13,21 M19,6 L22,9 L19,12 M16,9 L22,9",
            "M12,2 A2.5,2.5 0 1 1 11.99,2 M3,5 Q12,14 21,5 M12,10 L12,14 L6,22 M12,14 L18,22",
            "M1,12 Q12,-3 23,12 Q12,27 1,12 Z M12,8.5 A3.5,3.5 0 1 1 11.99,8.5",
            "M4,17 Q6,15 6,10 A6,6 0 0 1 18,10 Q18,15 20,17 Z M10,20 Q12,23 14,20 M12,4 L12,2",
            "M12,22 L12,14 Q1,14 2,5 Q12,5 12,14 Q12,2 22,2 Q22,12 12,14"
        };
        string[] fg={"#126FAD","#7962B2","#A95D1E","#0F877D",Green,Green};
        string[] bg={"#E6F4FF","#F0EDFF","#FFF0DE","#DFF7F4",Mint,Mint};
        var path=new Path{Data=Geometry.Parse(paths[kind]),Stroke=Color(fg[kind]),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var canvas = new Canvas{Width=24,Height=24};
        canvas.Children.Add(path);
        var result=Card(canvas,9,bg[kind],15);
        result.VerticalAlignment=VerticalAlignment.Center;
        return result;
    }
}
}
