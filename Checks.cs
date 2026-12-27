using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;
using System.Web.Script.Serialization;

namespace CodexResetWatch {
    internal static class Checks {
        static int n;
        static void Check(bool ok,string name) {
            if(!ok) throw new Exception("FAILED "+name);
            Console.WriteLine("ok "+(++n)+"   "+name);
        }
        static string iso(long time) {return DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime.ToString("o");}
        static LocalState RoundTrip(LocalState s) {
            var js=new JavaScriptSerializer();
            return js.Deserialize<LocalState>(js.Serialize(s));
        }
        static Snapshot Blank(long time) {
            return new Snapshot {schemaVersion="public-v1",checkedAt=iso(time),viewModel=new Model {
                probability24h=.999,activeWindow=new WindowInfo {kind="regular",active=true},
                recentHistory=new Record[0]
            }};
        }
        [STAThread]
        public static int Main(string[] args) {
            try {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                long t=Feed.Now;
                var panel=new PanelView(false);
                var toast=new PanelView(true);
                var state=new LocalState();
                var sample=Blank(t);
                if(args.Contains("--live")) {
                    var body=Feed.Download();
                    var snap=Feed.Parse(body);
                    var events=Feed.Update(state,snap,t);
                    Check(state.HasBaseline,"live response public-v1");
                    Check(Feed.Update(RoundTrip(state),snap,t+60).Count==0,"live repeat");
                    Console.WriteLine("checkedAt="+snap.checkedAt+" kind="+snap.viewModel.activeWindow.kind+" notifications="+events.Count);
                    panel.Render(state,null,false,null,false);
                    panel.Export(@"bin\LivePanel.png");
                    if(events.Count>0) {
                        toast.Render(state,events.Last(),false,null,false);
                        toast.Export(@"bin\LiveToast.png");
                    }
                    return 0;
                }
                Check(Feed.Update(state,sample,t).Count==0,"no alerts on high probability or scheduled resets");
                sample.latestTiboActivity=new Activity{classification="teaser",text="Reset?",createdAt=iso(t)};
                Check(Feed.Update(state,sample,t).Count==0,"no teaser");
                sample.viewModel.activeWindow=new WindowInfo{active=true,kind="official",noticeKind="forced",
                    source="https://x.com/thsottiaux/status/200",openedAt=iso(t),expectedEndAt=iso(t+36000)};
                var events1=Feed.Update(state,sample,t);
                Check(events1.Count==1 && events1[0].Kind=="planned","official forecast");
                // Older builds stored the 24-hour probability without the three new fields.
                // Keep the upgrade test independent of any installed copy of the app.
                var json=new JavaScriptSerializer();
                var legacy=json.Deserialize<LocalState>(json.Serialize(new {
                    state.HasBaseline, state.Checked, state.Seen, state.Notice, state.Chance
                }));
                Check(legacy.Chance12==null && legacy.Chance48==null && legacy.Chance72==null &&
                    Feed.Update(legacy,sample,t+10).Count==0,"upgrade preserves notice history");
                var preview=RoundTrip(state);
                preview.Chance12=.31;preview.Chance=.62;preview.Chance48=.84;preview.Chance72=.96;
                preview.Done=new Item {Kind="done",At=t-26*3600,Source=Feed.Home};
                panel.Render(preview,null,false,null,false);
                panel.Export(@"bin\PreviewPanel.png");
                state=RoundTrip(state);
                Check(Feed.Update(state,sample,t+600).Count==0,"relaunch remembers alert");
                sample.viewModel.activeWindow.source+="?ref=a";
                sample.viewModel.activeWindow.summary="different summary";
                Check(Feed.Update(state,sample,t+620).Count==0,"same post with new text and query");
                sample.viewModel.activeWindow.expectedEndAt=iso(t+14400);
                Check(Feed.Update(state,sample,t+900).Count==1,"notify revised deadline once");
                sample.viewModel.activeWindow.noticeKind="banked";
                sample.viewModel.activeWindow.source="https://x.com/thsottiaux/status/300";
                var grant=Feed.Update(state,sample,t+1000);
                Check(grant.Count==1 && grant.First().Kind=="planned-card","banked grant preannouncement");
                panel.Render(state,null,false,null,false);
                panel.Export(@"bin\PlannedCard.png");
                sample=Blank(t);
                sample.viewModel.recentHistory=new[]{
                    new Record{recordKind="banked_distribution",resetAt=iso(t-5),key="grant",scope="符合条件的订阅用户",source="https://x.com/thsottiaux/status/300"},
                    new Record{recordKind="confirmed_global",resetAt=iso(t-1),key="done"},
                    new Record{recordKind="regular_completed",resetAt=iso(t),key="regular"}
                };
                sample.viewModel.latestWindow=new Record{recordKind="banked_distribution",closedAt=iso(t-5),source="https://x.com/thsottiaux/status/300"};
                var delivered=Feed.Update(state,sample,t+1000);
                Check(delivered.Count==1 && delivered[0].Kind=="card" && state.Done.At==t-1,"grant separate from advance notice, no history duplicate");
                Check(state.Card.Scope=="符合条件的订阅用户","scope retained on compact mirror");
                var cardPreview=RoundTrip(state);
                cardPreview.Chance=.81;
                toast.Render(cardPreview,delivered.First(),false,null,false);
                toast.Export(@"bin\CardToast.png");
                Check(Feed.Update(RoundTrip(state),sample,t+1500).Count==0,"grant repeat across sessions");
                var older=Blank(t);
                older.viewModel.recentHistory=new[]{new Record{recordKind="banked_distribution",key="old",resetAt=iso(t-2*86400)}};
                Check(Feed.Update(new LocalState(),older,t).Count==0,"initial stale grant suppressed");
                Check(Feed.Update(new LocalState(),sample,t).Count==1,"initial recent grant included");
                var newly=Blank(t);
                newly.latestTiboActivity=new Activity{classification="official_notice",sourceUrl="https://x.com/thsottiaux/status/400",createdAt=iso(t-100),text="即将发放重置卡"};
                Check(Feed.Update(new LocalState(),newly,t).Single().Kind=="planned-card","latest activity fallback");
                Check(Feed.SafeUrl("file:///example") == Feed.Home && Feed.SafeUrl("https://x.com.example.org/p") == Feed.Home,"source allowlist");
                bool blocked=false;
                try{Feed.Update(state,Blank(t-30),t+2000);}catch(InvalidDataException){blocked=true;}
                Check(blocked,"out-of-order update rejected");
                blocked=false;
                try{Feed.Parse("{\"schemaVersion\":\"public-v2\"}");}catch(InvalidDataException){blocked=true;}
                Check(blocked,"unsupported schema rejected");
                var normal=new LocalState();
                Feed.Update(normal,Blank(t),t);
                panel.Render(normal,null,false,null,false);
                panel.Export(@"bin\Idle.png");
                panel.Render(state,null,false,"网络异常",false);
                panel.Export(@"bin\Offline.png");
                Check(state.Inbox.Count==4,"persisted alert history");
                Check(!toast.View.IsVisible && !panel.View.IsVisible,"silent render");
                Check(Band.From(0)==Band.Low && Band.From(.39999)==Band.Low && Band.From(.4)==Band.Medium,"low and 40% transition");
                Check(Band.From(.6999)==Band.Medium && Band.From(.70)==Band.High && Band.From(1)==Band.High,"70% transition and 100%");
                Check(Band.From(null)==Band.Unknown && Band.From(double.NaN)==Band.Unknown && Band.From(-1)==Band.Unknown && Band.From(2)==Band.Unknown,"neutral missing/invalid values");
                Check(Band.Format(.3999)!="40%" && Band.Format(.6999)!="70%" && Band.Format(.999)!="100%","no grade crossover by rounding");
                foreach(var b in Band.All) {
                    using(var f=typeof(Checks).Assembly.GetManifestResourceStream(b.Key+".ico"))
                    using(var icon=new System.Drawing.Icon(f,new System.Drawing.Size(24,24)))
                    using(var tray=(System.Drawing.Icon)icon.Clone()) {
                        Check(tray.Width==24 && tray.Height==24,"embedded tray "+b.Key);
                    }
                }
                var levels=new LocalState();
                foreach(double fraction in new double[]{0,.32,.40,.62,.70,.88,1}) {
                    var fixture=Blank(t);
                    fixture.viewModel.probability12h=Math.Max(0,fraction-.24);
                    fixture.viewModel.probability24h=fraction;
                    fixture.viewModel.probability48h=Math.Min(1,fraction+.22);
                    fixture.viewModel.probability72h=Math.Min(1,fraction+.39);
                    var changes=Feed.Update(levels,fixture,t);
                    levels=RoundTrip(levels);
                    Check(changes.Count==0 && levels.Chance==fraction && levels.Chance12==fixture.viewModel.probability12h && levels.Chance48==fixture.viewModel.probability48h && levels.Chance72==fixture.viewModel.probability72h,"quiet changes across four estimates "+fraction);
                    var visual=new PanelView(false);
                    visual.Render(levels,null,false,null,false);
                    visual.Export(@"bin\Example"+Math.Round(fraction*100)+".png");
                }
                Check(!levels.Fresh(t+5401) && levels.Fresh(t+500),"stale data hidden");
                return 0;
            } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
        }
    }
}
