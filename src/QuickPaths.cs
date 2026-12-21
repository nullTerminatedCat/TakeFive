using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Rest {
sealed class PathHotkey : IDisposable {
    const int Id=0x45A, WM_HOTKEY=0x312;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr handle,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr handle,int id);
    readonly HwndSource source;
    readonly Action show;
    public readonly bool Active;
    public PathHotkey(Action show) {
        this.show=show;
        source=new HwndSource(new HwndSourceParameters("TakeFive.QuickOpen"){
            ParentWindow=new IntPtr(-3),WindowStyle=0,Width=0,Height=0});
        source.AddHook(Message);
        // MOD_NOREPEAT | MOD_CONTROL | MOD_ALT, VK_O
        Active=RegisterHotKey(source.Handle,Id,0x4003,0x4F);
    }
    IntPtr Message(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==WM_HOTKEY && w.ToInt32()==Id) {
            handled=true;source.Dispatcher.BeginInvoke(show);
        }
        return IntPtr.Zero;
    }
    public void Dispose() {
        if(source.IsDisposed)return;
        if(Active)UnregisterHotKey(source.Handle,Id);
        source.Dispose();
    }
}

sealed class PathEntry {
    public readonly string FullName;
    public readonly bool Folder;
    public PathEntry(string path,bool folder) { FullName=path;Folder=folder; }
    public string Name => Path.GetFileName(FullName)==""?FullName:Path.GetFileName(FullName);
    public static string Clean(string input) {
        string text=input.Trim();
        if(text.Length>=2 && text[0]=='"' && text[text.Length-1]=='"')text=text.Substring(1,text.Length-2);
        return text.Replace('/','\\');
    }
    public static bool IsPath(string text) => text.Contains(":") || text.StartsWith(@"\") ||
        text.StartsWith("~") || text.StartsWith("%") || text.StartsWith("\"");
    public static string Normalize(string input) {
        string path=Clean(input);
        if(path.StartsWith("%"))path=Environment.ExpandEnvironmentVariables(path);
        if(path=="~" || path.StartsWith(@"~\"))path=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+path.Substring(1);
        if(path.Length==2 && path[1]==':')path+=@"\";
        bool drive=path.Length>=3 && char.IsLetter(path[0]) && path[1]==':' && path[2]=='\\';
        bool share=path.StartsWith(@"\\") && !path.StartsWith(@"\\.\") && !path.StartsWith(@"\\?\");
        if((!drive && !share) || path.IndexOfAny(new[]{'"','*','?','\r','\n','\0'})>=0 ||
            path.IndexOf(':',drive?2:0)>=0)
            throw new ArgumentException("请输入完整的文件或文件夹路径。");
        string full=Path.GetFullPath(path);
        return full.Length<=3?full:full.TrimEnd('\\');
    }
    public static PathEntry Resolve(string input) {
        string full=Normalize(input);
        var attrs=File.GetAttributes(full);
        return new PathEntry(full,(attrs&FileAttributes.Directory)!=0);
    }
    public ProcessStartInfo LaunchInfo() {
        // Files use the registered Windows association. Never send input to a command shell.
        if(!Folder)return new ProcessStartInfo(FullName){UseShellExecute=true};
        string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        string target=FullName.EndsWith(@"\")?FullName:"\""+FullName+"\"";
        return new ProcessStartInfo(explorer,"/n,"+target){UseShellExecute=false};
    }
    public void Launch() {
        using(var process=Process.Start(LaunchInfo())) {}
    }
}

sealed class PathHistory {
    const int Limit=30;
    readonly string file;
    readonly List<PathEntry> entries=new List<PathEntry>();
    public int Count=>entries.Count;
    public bool ReadFailed {get;private set;}
    public PathHistory(string file) {
        this.file=file;
        try {
            if(!File.Exists(file))return;
            foreach(var row in File.ReadLines(file)) {
                if(row.Length<3 || row[1]!='\t' || (row[0]!='D' && row[0]!='F'))continue;
                try {
                    var path=PathEntry.Normalize(row.Substring(2));
                    if(!entries.Any(x=>Same(path,x.FullName)))entries.Add(new PathEntry(path,row[0]=='D'));
                } catch(Exception e) when(e is ArgumentException || e is NotSupportedException || e is PathTooLongException) {}
                if(entries.Count==Limit)break;
            }
        } catch(Exception e) when(e is IOException || e is UnauthorizedAccessException) {ReadFailed=true;}
    }
    static bool Same(string a,string b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    public PathEntry[] Search(string input) {
        var query=PathEntry.Clean(input);
        return entries.Where(x=>x.FullName.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
    }
    public void Remember(PathEntry entry) {
        entries.RemoveAll(x=>Same(entry.FullName,x.FullName));
        entries.Insert(0,entry);
        if(entries.Count>Limit)entries.RemoveAt(Limit);
        Save();
    }
    public void Remove(PathEntry entry) {
        if(entry==null)entries.Clear();
        else entries.RemoveAll(x=>Same(entry.FullName,x.FullName));
        Save();
    }
    void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp=file+".tmp";
        try {
            File.WriteAllLines(temp,entries.Select(e=>(e.Folder?"D\t":"F\t")+e.FullName));
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
            ReadFailed=false;
        } catch {
            if(File.Exists(temp))File.Delete(temp);
            throw;
        }
    }
}
}
