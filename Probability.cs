using System;

namespace CodexResetWatch {
    // Display bands for this widget. They never decide whether an alert should be sent.
    internal sealed class Band {
        public readonly string Key,Label, Accent, Ink, Light, Tray;
        Band(string key,string label,string accent,string ink,string light,string tray) {
            Key=key; Label=label; Accent=accent; Ink=ink; Light=light; Tray=tray;
        }
        public static readonly Band High = new Band("High","高概率","#079C79","#046A55","#DDF7EE","#008665");
        public static readonly Band Medium = new Band("Medium","中概率","#EC9A19","#965100","#FFF1D8","#D48309");
        public static readonly Band Low = new Band("Low","低概率","#4787EB","#265DAF","#E7F0FF","#3979DA");
        public static readonly Band Unknown = new Band("Unknown","暂无估计","#94A0B4","#55647A","#EBF0F6","#768397");
        public static readonly Band[] All={High,Medium,Low,Unknown};
        public const string Legend="未来各时段的累计重置概率，来自观测站估算。\n绿色  ≥ 70%　高概率\n琥珀色  40% 至不足 70%　中概率\n蓝色  < 40%　低概率\n灰色  数据缺失或过时\n分档只用于显示，概率变化不会触发提醒。";
        public static bool Valid(double? p) {
            return p.HasValue && p.Value>=0 && p.Value<=1;
        }
        public static Band From(double? p) {
            if(!Valid(p)) return Unknown;
            return p>=0.70?High:p>=0.40?Medium:Low;
        }
        public static string Format(double? p) {
            if(!Valid(p)) return "—";
            double rounded=Math.Round(p.Value*100,MidpointRounding.AwayFromZero);
            if(rounded==0 && p>0) return "<1%";
            if((rounded==40 && p<.40) || (rounded==70 && p<.70) || (rounded==100 && p<1)) {
                var precise=Math.Round(p.Value*100,1,MidpointRounding.AwayFromZero);
                return precise==rounded ? "<"+rounded+"%" : precise.ToString("0.0")+"%";
            }
            return rounded+"%";
        }
    }
}
