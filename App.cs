using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using Microsoft.Win32;

namespace CodexResetWatch {
    internal sealed class Watch : IDisposable {
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly Forms.ToolStripMenuItem auto=new Forms.ToolStripMenuItem("登录时自动启动");
        readonly Forms.ToolStripMenuItem inbox=new Forms.ToolStripMenuItem("最近提醒");
        readonly Forms.ToolStripMenuItem refresh=new Forms.ToolStripMenuItem("立即检查");
        readonly Forms.ToolStripMenuItem info=new Forms.ToolStripMenuItem();
        readonly PanelView details=new PanelView(false),toast=new PanelView(true);
        readonly DispatcherTimer poll=new DispatcherTimer(),hide=new DispatcherTimer();
        readonly Queue<Item> pending=new Queue<Item>();
        readonly Dictionary<Band,Drawing.Icon> icons=new Dictionary<Band,Drawing.Icon>();
        Band shown;
        readonly LocalState state;
        bool busy,closed,locked;
        long nextCheck, lastAttempt;
        int failures;
        string error;
        public Watch() {
            state=Files.Load();
            foreach(var b in Band.All) {
                using(var f=typeof(Watch).Assembly.GetManifestResourceStream(b.Key+".ico"))
                using(var loaded=new Drawing.Icon(f,Forms.SystemInformation.SmallIconSize))
                    icons.Add(b,(Drawing.Icon)loaded.Clone());
            }
            tray.Icon=icons[Band.Unknown];tray.Text="Codex 重置提醒";
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e) {
                if(e.Button==Forms.MouseButtons.Left) ShowDetails();
            };
            menu.ShowImageMargin=true;
            menu.Font=new Drawing.Font("Microsoft YaHei UI",9.5f);
            info.Enabled=false;
            menu.Items.Add(info);
            menu.Items.Add("查看重置动态",null,delegate { ShowDetails(); });
            menu.Items.Add(inbox);
            menu.Items.Add(refresh);
            refresh.Click+=delegate { Check(); };
            menu.Items.Add("打开观测站",null,delegate {Files.Open(Feed.Home);});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("测试提醒",null,delegate {
                if(toast.View.IsVisible) return;
                ShowAlert(null,true);
            });
            menu.Items.Add(auto);
            auto.Click+=delegate {
                try { Files.SetAuto(!Files.Auto); auto.Checked=Files.Auto; }
                catch(Exception e){
                    Files.Log("autostart "+e.GetType().Name);
                    tray.ShowBalloonTip(8000,"Codex 重置提醒","自动启动设置未能修改。",Forms.ToolTipIcon.Warning);
                }
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出",null,delegate {Application.Current.Shutdown();});
            menu.Opening+=delegate {
                auto.Checked=Files.Auto;
                info.Text=busy ? "检查中…" : "下次检查 "+Feed.Local(nextCheck,"HH:mm")+(error==null?"":" · "+error);
                refresh.Enabled=!busy;
                inbox.DropDownItems.Clear();
                inbox.Enabled=state.Inbox.Count>0;
                foreach(var ev in state.Inbox) {
                    var it=ev;
                    var entry=new Forms.ToolStripMenuItem(Feed.Local(it.At,"MM/dd HH:mm")+"   "+it.Heading);
                    entry.ToolTipText=it.DateLabel+"  "+it.Text;
                    entry.Click+=delegate {Files.Open(it.Source);};
                    inbox.DropDownItems.Add(entry);
                }
            };
            tray.ContextMenuStrip=menu;tray.Visible=true;
            details.Reload=delegate { Check(); };
            details.Dismiss=delegate { if(!toast.View.IsVisible && pending.Count>0) poll.Dispatcher.BeginInvoke(new Action(NextAlert)); };
            toast.Dismiss=delegate { hide.Stop(); NextAlert(); };
            hide.Interval=TimeSpan.FromSeconds(18);
            hide.Tick+=delegate {if(!toast.View.IsMouseOver)toast.Close();};
            poll.Interval=TimeSpan.FromSeconds(15);
            poll.Tick+=delegate {
                if(Feed.Now>=nextCheck || Feed.Now<lastAttempt-60) Check();
                else if(details.View.IsVisible || shown!=Band.From(CurrentChance())) UpdateView();
            };
            poll.Start();
            SystemEvents.PowerModeChanged+=OnPower;
            SystemEvents.SessionSwitch+=OnSession;
            UpdateView();
            Files.Log("started; tray; interval=600s; startup="+Files.Auto);
            poll.Dispatcher.BeginInvoke(new Action(Check));
        }
        void OnSession(object sender, SessionSwitchEventArgs e) {
            if(closed) return;
            poll.Dispatcher.BeginInvoke(new Action(delegate {
                if(closed) return;
                if(e.Reason==SessionSwitchReason.SessionLock) locked=true;
                if(e.Reason==SessionSwitchReason.SessionUnlock) {
                    locked=false;
                    NextAlert();
                    if(Feed.Now>=nextCheck) Check();
                }
            }));
        }
        void OnPower(object sender, PowerModeChangedEventArgs e) {
            if(e.Mode!=PowerModes.Resume || closed) return;
            poll.Dispatcher.BeginInvoke(new Action(delegate {if(!closed && Feed.Now>=nextCheck) Check();}));
        }
        double? CurrentChance() {
            return state.Fresh(Feed.Now) && error==null?state.Chance:null;
        }
        void UpdateView() {
            details.Render(state,null,busy,error,false);
            double? p=CurrentChance();
            var band=Band.From(p);
            if(shown!=band) {
                tray.Icon=icons[band];shown=band;
                Files.Log("tray palette="+band.Key+" probability24h="+Band.Format(p));
            }
            string suffix=busy?"检查中":error??(state.Notice!=null?state.Notice.Heading+" "+state.Notice.DateLabel:"暂无预告");
            string level=band==Band.Unknown ? "估计待更新" : "24h "+Band.Format(p)+" · "+band.Label;
            string text="Codex · "+level+Environment.NewLine+(state.Unread>0?state.Unread+" 条未读 · ":"")+suffix;
            tray.Text=text.Length>63?text.Substring(0,62)+"…":text;
        }
        public void ShowDetails() {
            if(closed) return;
            if(toast.View.IsVisible) {hide.Stop();toast.View.Hide();}
            if(state.Unread>0) {state.Unread=0; Files.Save(state);}
            UpdateView(); details.Present(true);
        }
        void ShowAlert(Item x,bool test) {
            if(details.View.IsVisible) details.View.Hide();
            toast.Render(state,x,false,error,test);
            toast.Present(false);
            hide.Stop();hide.Start();
            Files.Log("desktop alert displayed: "+(test?"test":x.Kind)+" visible="+toast.View.IsVisible);
        }
        void NextAlert() {
            if(closed || locked || toast.View.IsVisible || pending.Count==0) return;
            ShowAlert(pending.Dequeue(),false);
        }
        async void Check() {
            if(busy||closed) return;
            busy=true;
            lastAttempt=Feed.Now;
            UpdateView();
            try {
                Snapshot data=await Task.Run(()=>Feed.Parse(Feed.Download()));
                if(closed) return;
                var events=Feed.Update(state,data,Feed.Now);
                error=Files.Save(state)?null:"保存失败";
                failures=0;
                nextCheck=Feed.Now+Feed.Period;
                Files.Log("sync ok; source="+data.checkedAt+"; new="+events.Count+"; next="+Feed.Local(nextCheck,"HH:mm:ss"));
                foreach(var it in events) pending.Enqueue(it);
                NextAlert();
            } catch(Exception ex) {
                if(closed) return;
                error=ex is WebException?"网络异常":ex is InvalidDataException?"来源异常":"检查失败";
                failures++;
                int delay=failures==1?90:failures==2?240:600;
                nextCheck=Feed.Now+delay;
                Files.Log("check failure: "+ex.GetType().Name+" "+(ex is WebException?((WebException)ex).Status.ToString():ex.Message)+"; retry="+delay);
            } finally {busy=false; if(!closed) UpdateView();}
        }
        public void Dispose() {
            closed=true; poll.Stop();hide.Stop();
            SystemEvents.PowerModeChanged-=OnPower;
            SystemEvents.SessionSwitch-=OnSession;
            tray.Visible=false;tray.Dispose();menu.Dispose();
            foreach(var item in icons.Values) item.Dispose();
            Files.Log("stopped");
        }
    }
    internal static class Program {
        const string Instance=@"Local\CodexResetWatch_Gussuri_v1";
        [STAThread] public static int Main(string[] args) {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            bool owner;
            using(var mutex=new Mutex(true,Instance,out owner)) {
                if (!owner) {
                    if(!args.Contains("--background")) {
                        EventWaitHandle signal;
                        if(EventWaitHandle.TryOpenExisting(Instance+"_show",out signal)) {
                            using(signal) signal.Set();
                        }
                    }
                    return 0;
                }
                try {
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+"_show"))
                    using(var watch=new Watch()) {
                        var worker=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                            app.Dispatcher.BeginInvoke(new Action(watch.ShowDetails));
                        },null,Timeout.Infinite,false);
                        try {return app.Run();}
                        finally { worker.Unregister(null); }
                    }
                } catch(Exception ex) {Files.Log("fatal "+ex.ToString());return 1;}
                finally {mutex.ReleaseMutex();}
            }
        }
    }
}
