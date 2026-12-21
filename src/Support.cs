using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Rest.UI;

namespace Rest {
sealed class SupportWindow : Window {
    public static void Open() {
        var current=Application.Current.Windows.OfType<SupportWindow>().FirstOrDefault();
        if(current==null) {
            new SupportWindow().Show();
            return;
        }
        if(current.WindowState==WindowState.Minimized)current.WindowState=WindowState.Normal;
        if(current.ShowActivated)current.Activate();
    }

    SupportWindow() {
        WindowStyle(this,"歇一会儿 · 支持作者",400);
        var header=Landscape(Col(T("请我喝杯咖啡",20,"White",true),
            T("自愿支持 5 元，不影响任何功能的使用",13,"#D4F6E9").Gap(t:4)),76);
        var footer=Pair(T("微信扫一扫 · 固定 5 元",13,Grey),B("关闭",Close,2));
        Content=Page(header.Gap(18,16,18,0),Card(PaymentCode(),8).Gap(18,12,18,12),
            footer.Gap(20,0,18,16));
        PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape)Close();};
    }

    FrameworkElement PaymentCode() {
        try {
            using(var stream=typeof(SupportWindow).Assembly.GetManifestResourceStream("Sponsor.WeChat")) {
                if(stream==null)throw new InvalidDataException();
                var source=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                source.Freeze();
                var image=new Image {Source=source,Stretch=Stretch.Uniform,
                    MaxHeight=Math.Max(260,MaxHeight-246)};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                AutomationProperties.SetName(image,"微信支付收款码，5 元");
                return image;
            }
        } catch(Exception ex) when(ex is IOException || ex is FileFormatException ||
            ex is NotSupportedException || ex is InvalidDataException) {
            return T("收款码加载失败，请重新下载完整程序。",13,Grey).Gap(8,24,8,24);
        }
    }
}
}
