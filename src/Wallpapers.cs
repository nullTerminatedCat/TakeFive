using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Rest.UI;

namespace Rest {
static class Wallpapers {
    static readonly Assembly Source=typeof(Wallpapers).Assembly;
    public static readonly string[] Names=Source.GetManifestResourceNames()
        .Where(n=>n.StartsWith("Wallpaper.",StringComparison.Ordinal)).OrderBy(n=>n).ToArray();
    static int next=Names.Length==0?0:new Random().Next(Names.Length);
    public static ImageSource Next(string choice) {
        if(choice=="original" || Names.Length==0)return null;
        if(!Names.Contains(choice)) {
            choice=Names[next];
            next=(next+1)%Names.Length;
        }
        return Load(choice);
    }
    public static BitmapImage Load(string name,int width=0) {
        try {
            using(var data=Source.GetManifestResourceStream(name)) {
                if(data==null)return null;
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=data;
                if(width>0)image.DecodePixelWidth=width;
                image.EndInit();
                image.Freeze();
                return image;
            }
        } catch(Exception e) when(e is IOException || e is FileFormatException ||
            e is NotSupportedException || e is OutOfMemoryException) { return null; }
    }
    public static Border Picker(Plan draft) {
        var options=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        var choices=new[]{"rotate"}.Concat(Names).Concat(new[]{"original"}).ToArray();
        var selected=choices.Contains(draft.Wallpaper)?draft.Wallpaper:"rotate";
        foreach(var name in choices) {
            string title=name=="rotate"?"轮换":name=="original"?"原插画":"壁纸 "+(Array.IndexOf(Names,name)+1);
            var option=new RadioButton{Style=(Style)Application.Current.FindResource("Choice"),
                Content=title,GroupName="RestWallpaper",ToolTip=title,IsChecked=name==selected,
                Height=48,Padding=new Thickness(4)};
            System.Windows.Automation.AutomationProperties.SetName(option,title);
            if(Names.Contains(name)) {
                var image=Load(name,155);
                if(image!=null)option.Content=new Border{CornerRadius=new CornerRadius(6),Width=65,Height=36,
                    Background=new ImageBrush(image){Stretch=Stretch.UniformToFill}};
            }
            option.Checked+=(o,e)=>draft.Wallpaper=name;
            options.Children.Add(option.Gap(2,0,2));
        }
        return Card(Col(Pair(T("休息壁纸",15,Ink,true),T($"内置 {Names.Length} 张   ·   每次休息换一张或指定一张",12,Grey)),
            options.Gap(t:7)),11);
    }
}
}
