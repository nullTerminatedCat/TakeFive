using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Rest.UI;

namespace Rest {
sealed class QuickOpen : Window {
    readonly PathHistory history;
    readonly TextBox input=Box("",0,32767);
    readonly TextBlock caption=T("",13,Grey,true),feedback=T("",13,Grey);
    readonly Button clear,open;
    readonly StackPanel rows=Col();
    readonly ScrollViewer scroll;
    readonly Action<PathEntry> launch;
    PathEntry[] results;
    int selection=-1;
    bool busy,closed,confirming;
    public QuickOpen(PathHistory history,bool registered,Action<PathEntry> launch=null) {
        this.history=history;this.launch=launch??(item=>item.Launch());
        UI.WindowStyle(this,"歇一会儿 · 快速打开",664,536);
        ShowInTaskbar=false;
        var heading=Pair(Col(T("快速打开",23,Ink,true),T("文件夹新开窗口，文件使用默认应用。",13,Grey).Gap(t:4)),
            Card(T(registered?"Ctrl  +  Alt  +  O":"快捷键被占用 · 可从托盘打开",13,Green,true),10,Mint,10));
        input.FontSize=15;input.Height=44;
        input.Padding=new Thickness(13,8,13,8);
        input.MaxLines=1;
        System.Windows.Automation.AutomationProperties.SetName(input,"输入路径或搜索最近使用");
        var prompt=T("粘贴完整路径，或搜索最近使用的名称和路径",14,"#738888").Gap(14,0,8);
        prompt.IsHitTestVisible=false;
        var field=new Grid();
        field.Children.Add(input);field.Children.Add(prompt);
        open=B("打开  ↵",()=>Submit(),1);open.Height=44;open.Width=96;
        clear=B("清空记录",()=>Remove(null),3);clear.Padding=new Thickness(9,4,9,4);
        scroll=Scroll(rows);
        var header=Col(heading,Pair(field,open.Gap(10)).Gap(t:17),Pair(caption,clear).Gap(t:13,b:7));
        var footer=Col(Divider(),feedback.Gap(t:11));
        var page=new DockPanel();
        DockPanel.SetDock(header,Dock.Top);page.Children.Add(header);
        DockPanel.SetDock(footer,Dock.Bottom);page.Children.Add(footer.Gap(t:10));
        page.Children.Add(scroll);
        Content=Card(page.Gap(22,18,22,16),0,Paper,0);
        input.TextChanged+=(o,e)=>{prompt.Display(input.Text.Length==0);Refresh();};
        PreviewKeyDown+=Keys;
        Closed+=(o,e)=>closed=true;
        Loaded+=(o,e)=>{if(ShowActivated)input.Focus();};
        Refresh();
    }
    public void Summon() {
        if(!IsVisible)Show();
        WindowState=WindowState.Normal;
        Activate();input.Focus();input.SelectAll();
    }
    void Info(string text,bool error=false) {
        feedback.Text=text;feedback.ToolTip=text;
        feedback.Foreground=Color(error?"#AC4435":Grey);
    }
    void Keys(object sender,KeyEventArgs e) {
        if(e.Key==Key.Escape){e.Handled=true;Close();return;}
        if(busy || e.Key==Key.ImeProcessed || !input.IsKeyboardFocusWithin)return;
        if(e.Key==Key.Enter){e.Handled=true;Submit();return;}
        if(e.Key!=Key.Down && e.Key!=Key.Up)return;
        e.Handled=true;
        if(results.Length==0)return;
        int index=selection<0?(e.Key==Key.Up?results.Length-1:0):
            (selection+(e.Key==Key.Up?-1:1)+results.Length)%results.Length;
        Select(index);
    }
    void Select(int index) {
        void Highlight(int i,bool on) {
            if(i<0)return;
            var row=(Border)rows.Children[i];
            row.Background=Color(on?Mint:"White");
            row.BorderBrush=Color(on?"#7CBDAB":Line);
            if(on)row.BringIntoView();
        }
        Highlight(selection,false);selection=index;Highlight(selection,true);
    }
    void Refresh() {
        confirming=false;clear.Content="清空记录";
        results=history.Search(input.Text);
        selection=-1;
        rows.Children.Clear();
        string query=input.Text.Trim();
        bool path=PathEntry.IsPath(query);
        caption.Text=(query.Length==0?"最近使用":"匹配记录")+"  ·  "+results.Length;
        clear.IsEnabled=history.Count>0;
        foreach(var entry in results) {
            var label=Col(T(entry.Name,14,Ink,true),T(entry.FullName,12,Grey).Gap(t:3));
            label.ToolTip=entry.FullName;
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(entry.Folder?
                "M2 7 V4 H9 L12 7 H22 V20 H2 Z M2 9 H22":"M5 2 H14 L20 8 V22 H5 Z M14 2 V8 H20 M9 12 H16 M9 16 H14"),
                Width=24,Height=24,Stroke=Color(entry.Folder?"#AC6C18":"#246EAB"),
                StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round};
            var badge=Card(icon,6,entry.Folder?"#FFF3D9":"#E7F2FF",10);
            var remove=B("×",()=>Remove(entry),3);
            remove.Padding=new Thickness(10,4,10,4);remove.FontSize=17;
            remove.ToolTip="从最近使用中移除，不删除文件";
            var target=Pair(label, T(entry.Folder?"文件夹":"文件",12,Grey).Gap(10,0,10),badge.Gap(r:11));
            target.Background=Brushes.Transparent;
            target.Cursor=Cursors.Hand;
            target.MouseLeftButtonUp+=(o,e)=>Submit(entry);
            var row=Card(Pair(target,remove),9);
            row.MouseEnter+=(o,e)=>row.BorderBrush=Color("#63B39F");
            row.MouseLeave+=(o,e)=>row.BorderBrush=Color(selection>=0 && results[selection]==entry?"#7CBDAB":Line);
            rows.Children.Add(row.Gap(b:6));
        }
        if(results.Length==0) {
            var empty=Col(T(query.Length==0?"还没有打开记录":"没有匹配的历史记录",16,Ink,true),
                T(path?"按回车直接打开输入的路径。":@"试试 F:\work 或 %USERPROFILE%\Documents",13,Grey).Gap(t:9));
            empty.HorizontalAlignment=HorizontalAlignment.Center;
            rows.Children.Add(Card(empty,38).Gap(t:6));
        } else if(!path)Select(0);
        scroll.ScrollToTop();
        if(history.ReadFailed)Info("最近使用记录读取失败，仍可输入完整路径。",true);
        else Info("↑ ↓  选择记录      Enter  打开      Esc  关闭     ·     仅在本机保留最近 30 项");
    }
    void Remove(PathEntry entry) {
        if(busy)return;
        if(entry==null && !confirming) {
            confirming=true;clear.Content="确认清空";
            Info("再次点击确认清空全部打开记录，磁盘上的文件不受影响。");return;
        }
        try {history.Remove(entry);Refresh();}
        catch(Exception e) when(e is IOException || e is UnauthorizedAccessException) {
            Refresh();Info("无法更新记录文件，请检查目录权限。",true);
        }
        input.Focus();
    }
    async void Submit(PathEntry choice=null) {
        if(busy || closed)return;
        if(choice==null && selection>=0)choice=results[selection];
        string text=choice?.FullName??input.Text.Trim();
        if(text.Length==0){Info("请输入文件或文件夹路径。",true);input.Focus();return;}
        busy=true;open.IsEnabled=input.IsEnabled=rows.IsEnabled=clear.IsEnabled=false;
        Info("正在检查路径，按 Esc 可取消…");
        bool launched=false;
        try {
            var target=await Task.Run(()=>PathEntry.Resolve(text));
            if(closed)return;
            launch(target);launched=true;
            history.Remember(target);
            Close();
        } catch(Exception e) when(e is IOException || e is UnauthorizedAccessException ||
            e is NotSupportedException || e is ArgumentException || e is Win32Exception ||
            e is System.Security.SecurityException || e is InvalidOperationException) {
            if(closed)return;
            busy=false;open.IsEnabled=input.IsEnabled=rows.IsEnabled=true;
            clear.IsEnabled=history.Count>0;
            Info(launched?"已打开，但无法保存最近使用记录。":
                e is Win32Exception?"无法打开，请检查文件的默认应用或访问权限。":
                e is UnauthorizedAccessException?"没有访问此路径的权限。":
                e is ArgumentException?"请输入完整路径，例如 F:\\work\\报告.pdf。":
                "找不到该路径或目录不可访问，请检查后重试。",true);
            input.Focus();
        }
    }
}
}
