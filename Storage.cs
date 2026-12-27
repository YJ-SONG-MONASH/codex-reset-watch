using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace CodexResetWatch {
    internal static class Files {
        public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexResetWatch");
        static readonly string StateFile=Path.Combine(Folder,"state.json");
        static readonly string Startup=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Codex 重置提醒.lnk");
        public static readonly string Exe=Assembly.GetExecutingAssembly().Location;
        public static bool Auto { get { return File.Exists(Startup); } }
        public static void SetAuto(bool on) {
            if (on==Auto) return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(Startup);
            if (on) {
                link.TargetPath=Exe; link.Arguments="--background";
                link.WorkingDirectory=Path.GetDirectoryName(Exe);
                link.IconLocation=Exe+",0";
                link.Description="登录后在系统托盘检查 Codex 额度重置预告与发卡消息";
                link.Save();
            } else if (String.Equals((string)link.TargetPath,Exe,StringComparison.OrdinalIgnoreCase)) {
                File.Delete(Startup);
            } else throw new IOException("启动项指向了其他程序");
        }
        public static LocalState Load() {
            foreach(string file in new[]{StateFile,StateFile+".bak"}) {
                if (!File.Exists(file)) continue;
                try {
                    var s=new JavaScriptSerializer().Deserialize<LocalState>(File.ReadAllText(file,Encoding.UTF8));
                    if(s!=null && s.Seen!=null && s.Inbox!=null) return s;
                } catch(Exception) { Log("state read failed"); }
            }
            return new LocalState();
        }
        public static bool Save(LocalState s) {
            try {
                Directory.CreateDirectory(Folder);
                var data=new JavaScriptSerializer().Serialize(s);
                File.WriteAllText(StateFile+".tmp",data,new UTF8Encoding(false));
                if(File.Exists(StateFile)) File.Replace(StateFile+".tmp",StateFile,StateFile+".bak");
                else File.Move(StateFile+".tmp",StateFile);
                return true;
            } catch(Exception e) {Log("save failed "+e.GetType().Name);return false;}
        }
        public static void Log(string line) {
            try {
                Directory.CreateDirectory(Folder);
                string path=Path.Combine(Folder,"watch.log");
                var info=new FileInfo(path);
                if (info.Exists && info.Length>220000) File.WriteAllText(path,"",Encoding.UTF8);
                File.AppendAllText(path, DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+" "+line+Environment.NewLine,Encoding.UTF8);
            } catch(Exception) { }
        }
        public static void Open(string url) {
            try { Process.Start(new ProcessStartInfo(Feed.SafeUrl(url)){UseShellExecute=true}); }
            catch(Exception e) {Log("browser "+e.GetType().Name);}
        }
    }
}
