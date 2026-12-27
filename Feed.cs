using System;
using System.IO;
using System.Net;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace CodexResetWatch {
    public class WindowInfo {
        public bool active;
        public string kind, noticeKind, source, openedAt, expectedAt, expectedEndAt, summary;
        public bool isOverduePending;
    }
    public class Record {
        public string key, recordKind, title, date, signalAt, resetAt, closedAt, scope, source, summary;
    }
    public class Activity {
        public string classification, text, createdAt, sourceUrl, expectedStartAt, expectedEndAt;
    }
    public class Model {
        public WindowInfo activeWindow;
        public Record[] recentHistory;
        public Record latestWindow;
        public double? probability12h, probability24h, probability48h, probability72h;
    }
    public class Health { public bool stale; public string overall; }
    public class Snapshot {
        public string schemaVersion, checkedAt;
        public Health dataHealth;
        public Model viewModel;
        public Activity latestTiboActivity;
    }
    public class Item {
        public string Id, Kind, Source, Scope, Text;
        public long At, Start, End;
        public bool Overdue;
        public string Heading {
            get {
                if (Kind == "card") return "重置卡发放消息";
                if (Kind == "planned-card") return "重置卡发放预告";
                if (Kind == "done") return "上次额度重置";
                return "额度重置预告";
            }
        }
        public string DateLabel {
            get {
                if (Kind == "card" || Kind == "done") return Feed.Local(At,"M 月 d 日  HH:mm");
                if (End > 0) return Feed.Local(End,"M 月 d 日  HH:mm") + " 前";
                if (Start > 0) return Feed.Local(Start,"M 月 d 日  HH:mm") + " 左右";
                return "时间待公布";
            }
        }
        public string Detail(long now) {
            if (Kind == "card" || Kind == "done")
                return (String.IsNullOrWhiteSpace(Scope) ? "适用范围未说明" : Scope) + (Kind=="card" ? " · 请核对账户" : "");
            long until = End > 0 ? End : Start;
            if (Overdue || (until > 0 && until <= now)) return "预告时间已过，等待来源确认";
            if (until <= 0) return "请查看原帖确认适用范围";
            int mins=(int)Math.Ceiling((until-now)/60d);
            var span=TimeSpan.FromMinutes(mins);
            return (End>0 ? "距预告截止约 " : "距预计时间约 ") +
                (span.Days>0 ? span.Days+" 天 " : "") + (span.Hours>0 ? span.Hours+" 小时 " : "") + span.Minutes+" 分";
        }
    }
    public class LocalState {
        public long Checked, Received;
        public Item Notice, Card, Done;
        public double? Chance, Chance12, Chance48, Chance72;
        public bool Fresh(long now) {
            return HasBaseline && !SourceSlow && Checked>0 && now-Checked<=5400 && Checked-now<=600;
        }
        public bool SourceSlow;
        public List<string> Seen = new List<string>();
        public List<Item> Inbox = new List<Item>();
        public bool HasBaseline;
        public int Unread;
    }
    public static class Feed {
        public const string Home="https://codex.gussuriworks.com/zh";
        public const string Endpoint="https://codex.gussuriworks.com/api/current?locale=zh";
        public const int Period=600;
        public static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }
        public static long Stamp(string iso) {
            DateTimeOffset d;
            if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out d)) return 0;
            return d.ToUnixTimeSeconds();
        }
        public static string Local(long at, string fmt) {
            return at<=0 || at>253402300799L ? "—" : DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString(fmt, CultureInfo.InvariantCulture);
        }
        public static string SafeUrl(string url) {
            Uri u;
            if (Uri.TryCreate(url,UriKind.Absolute,out u) && u.Scheme=="https" && u.IsDefaultPort && String.IsNullOrEmpty(u.UserInfo) &&
                (u.Host=="x.com" || u.Host=="www.x.com" || u.Host=="twitter.com" || u.Host=="codex.gussuriworks.com" ||
                 u.Host=="status.openai.com" || u.Host=="openai.com" || u.Host=="help.openai.com"))
                return u.GetLeftPart(UriPartial.Path);
            return Home;
        }
        static string PostId(string url) {
            string s=SafeUrl(url);
            var m=System.Text.RegularExpressions.Regex.Match(s, @"/status/(\d+)");
            return m.Success ? m.Groups[1].Value : null;
        }
        static string Short(string text) {
            if(String.IsNullOrWhiteSpace(text)) return "";
            var s=System.Text.RegularExpressions.Regex.Replace(text,@"\s+"," ").Trim();
            return s.Length>350 ? s.Substring(0,350)+"…" : s;
        }
        public static Snapshot Parse(string json) {
            var s=new JavaScriptSerializer().Deserialize<Snapshot>(json);
            if (s==null || s.schemaVersion!="public-v1" || s.viewModel==null ||
                s.viewModel.activeWindow==null || s.viewModel.recentHistory==null || Stamp(s.checkedAt)<=0)
                throw new InvalidDataException("数据格式有变化");
            return s;
        }
        public static string Download() {
            var r=(HttpWebRequest)WebRequest.Create(Endpoint);
            r.UserAgent="CodexResetWatch/1.0 (Windows desktop)";
            r.Accept="application/json";
            r.AutomaticDecompression=DecompressionMethods.GZip | DecompressionMethods.Deflate;
            r.AllowAutoRedirect=false;
            r.Timeout=24000; r.ReadWriteTimeout=20000;
            r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)r.GetResponse()) {
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>1024*1024) throw new InvalidDataException("响应异常");
                using (var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                    char[] b=new char[1024*1024+1];
                    int n=reader.ReadBlock(b,0,b.Length);
                    if(n==b.Length) throw new InvalidDataException("响应过大");
                    return new string(b,0,n);
                }
            }
        }
        static Item HistoryItem(Record r, long now) {
            if(r==null || (r.recordKind!="confirmed_global" && r.recordKind!="banked_distribution")) return null;
            long t=Stamp(r.resetAt);
            if(t==0) t=Stamp(r.closedAt);
            if(t==0) t=Stamp(r.date);
            if(t==0 || t>now) return null;
            var type=r.recordKind=="banked_distribution" ? "card" : "done";
            return new Item {Kind=type, At=t, Id=type+":"+(PostId(r.source)??r.key??t.ToString()),
                Source=SafeUrl(r.source), Scope=Short(r.scope), Text=Short(r.summary??r.title)};
        }
        static Item Upcoming(Snapshot snap, List<Item> history, long now) {
            var w=snap.viewModel.activeWindow;
            var a=snap.latestTiboActivity;
            bool official=w.active && w.kind=="official";
            bool recent=a!=null && a.classification=="official_notice" && Stamp(a.createdAt)>now-48*3600 && Stamp(a.createdAt)<=now+300;
            bool same=recent && (!official || (PostId(w.source)!=null && PostId(w.source)==PostId(a.sourceUrl)) ||
                      (String.IsNullOrEmpty(w.source) && Math.Abs(Stamp(w.openedAt)-Stamp(a.createdAt))<120));
            if(!official && !recent) return null;
            string source=official ? w.source : a.sourceUrl;
            if(String.IsNullOrEmpty(source) && same) source=a.sourceUrl;
            long t=official ? Stamp(w.openedAt) : Stamp(a.createdAt);
            if (t==0 && same) t=Stamp(a.createdAt);
            long start=official ? Stamp(w.expectedAt) : Stamp(a.expectedStartAt);
            long end=official ? Stamp(w.expectedEndAt) : Stamp(a.expectedEndAt);
            if(same && end==0) end=Stamp(a.expectedEndAt);
            if(same && start==0) start=Stamp(a.expectedStartAt);
            var pid=PostId(source);
            if(!official && (history.Any(x=>x.At>=t && (x.At>t+300 || (pid!=null && PostId(x.Source)==pid))) ||
                 (end>0 && end<now))) return null;
            bool bank=official && w.noticeKind=="banked";
            if ((!official || String.IsNullOrEmpty(w.noticeKind)) && same)
                bank=System.Text.RegularExpressions.Regex.IsMatch(a.text??"", @"banked reset|reset credit|重置卡|储备重置|预存重置",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string id=pid ?? (t>0?t.ToString():(end>0?end.ToString():start.ToString()));
            return new Item {Kind=bank?"planned-card":"planned", At=t, Start=start, End=end, Source=SafeUrl(source),
                Text=Short(same?a.text:w.summary), Overdue=official && w.isOverduePending, Id="notice:"+id};
        }
        static bool Mark(LocalState state, string key) {
            if(state.Seen.Contains(key)) return false;
            state.Seen.Add(key);
            if(state.Seen.Count>256) state.Seen.RemoveAt(0);
            return true;
        }
        public static List<Item> Update(LocalState state,Snapshot snap,long now) {
            long checkedAt=Stamp(snap.checkedAt);
            if(checkedAt<state.Checked || checkedAt>now+600) throw new InvalidDataException("来源时间异常");
            var vm=snap.viewModel;
            var past=vm.recentHistory.Concat(new[]{vm.latestWindow}).Select(x=>HistoryItem(x,now))
                .Where(x=>x!=null).OrderBy(x=>x.At).ToList();
            Item next=Upcoming(snap,past,now);
            var notifications=new List<Item>();
            // Baseline existing history silently. A recent grant is still useful on first launch.
            foreach(var x in past) {
                if(x.Kind=="done") {
                    if(state.Done==null || state.Done.At<x.At || (state.Done.At==x.At && String.IsNullOrEmpty(state.Done.Scope))) state.Done=x;
                    continue;
                }
                if (state.Card==null || state.Card.At<x.At || (state.Card.At==x.At && String.IsNullOrEmpty(state.Card.Scope))) state.Card=x;
                bool fresh=Mark(state,x.Id);
                // The compact latestWindow may mirror a history entry with no stable key.
                bool newTime=Mark(state,"issued:"+x.At);
                if(fresh && newTime && x.At >= (state.HasBaseline ? Math.Max(now-7*86400,state.Checked-2*86400) : now-86400))
                    notifications.Add(x);
            }
            if(next!=null) {
                bool first=Mark(state,next.Id);
                string revision=next.Id+"|"+next.Kind+"|"+(next.End>0?next.End:next.Start).ToString();
                bool changed=Mark(state,revision);
                if((first || changed) && (next.End==0 || next.End>=now || next.Overdue) &&
                    (next.At==0 || next.At>=now-7*86400 || next.End>=now)) notifications.Add(next);
            }
            state.Notice=next;
            state.Chance=vm.probability24h;
            state.Chance12=vm.probability12h;
            state.Chance48=vm.probability48h;
            state.Chance72=vm.probability72h;
            state.Received=now; state.Checked=checkedAt; state.HasBaseline=true;
            state.SourceSlow=snap.dataHealth!=null && (snap.dataHealth.stale || snap.dataHealth.overall=="degraded");
            foreach (var it in notifications) {
                state.Inbox.Insert(0,it);
                if(state.Inbox.Count>16) state.Inbox.RemoveAt(state.Inbox.Count-1);
                state.Unread=Math.Min(16,state.Unread+1);
            }
            return notifications;
        }
    }
}
