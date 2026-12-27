using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace CodexResetWatch {
    internal sealed class PanelView {
        public readonly Window View;
        readonly bool compact;
        readonly TextBlock heading,label,when,hint,status,foot;
        readonly Button origin,reset,card,refresh;
        Item focus;
        LocalState state;
        public Action Reload, Dismiss;
        T Find<T>(string name) where T:class {return (T)View.FindName(name);}
        static Brush Ink(string color) {return (Brush)new BrushConverter().ConvertFromString(color);}
        static string DateText(Item x) {return Feed.Local(x.At, "MM/dd  HH:mm");}
        static string About(Item item) {
            return item==null ? "打开观测站" : (item.Text+" "+item.Scope).Trim();
        }
        public PanelView(bool compact) {
            this.compact=compact;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml")) {
                View=(Window)XamlReader.Load(stream);
            }
            heading=Find<TextBlock>("Heading"); label=Find<TextBlock>("EventLabel");
            when=Find<TextBlock>("When"); hint=Find<TextBlock>("Hint");
            status=Find<TextBlock>("Status"); foot=Find<TextBlock>("Footnote");
            origin=Find<Button>("Origin"); reset=Find<Button>("LastReset"); card=Find<Button>("LastCard");
            refresh=Find<Button>("ReloadBtn");
            if(compact) {
                refresh.Visibility=Find<StackPanel>("Details").Visibility=Visibility.Collapsed;
                Find<DockPanel>("SummaryLine").Visibility=Visibility.Visible;
            }
            Find<DockPanel>("EstimateTitle").ToolTip=Band.Legend;
            refresh.Click+=delegate {if(Reload!=null) Reload();};
            Find<Button>("CloseBtn").Click+=delegate {Close();};
            Find<Button>("Homepage").Click+=delegate {Open(null);};
            origin.Click+=delegate {Open(focus);};
            reset.Click+=delegate {Open(state.Done);};
            card.Click+=delegate {Open(state.Card);};
            View.PreviewKeyDown+=delegate(object s,KeyEventArgs e) {if(e.Key==Key.Escape)Close();};
            View.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e) {e.Cancel=true; View.Dispatcher.BeginInvoke(new Action(Close));};
            if(!compact) View.Deactivated+=delegate {if(View.IsVisible) Close();};
            View.SizeChanged+=delegate {
                if(View.IsVisible) View.Top=Math.Max(SystemParameters.WorkArea.Top,SystemParameters.WorkArea.Bottom-View.ActualHeight-5);
            };
        }
        void Open(Item x) {Close();Files.Open(x==null ? Feed.Home : x.Source);}
        public void Close() { View.Hide(); if(Dismiss!=null) Dismiss(); }
        static Geometry Arc(double? chance) {
            if(!Band.Valid(chance) || chance<=0) return Geometry.Empty;
            const double r=43.5;
            if(chance>=1) return new EllipseGeometry(new Point(47,47),r,r);
            double a=chance.Value*Math.PI*2;
            var end=new Point(47+r*Math.Sin(a),47-r*Math.Cos(a));
            var shape=new StreamGeometry();
            using(var g=shape.Open()) {
                g.BeginFigure(new Point(47,47-r),false,false);
                g.ArcTo(end,new Size(r,r),0,chance>.5,SweepDirection.Clockwise,true,false);
            }
            shape.Freeze();
            return shape;
        }
        static string Explain(int h,double? p) {
            return "未来 "+h+" 小时内 · "+Band.From(p).Label+
                (Band.Valid(p)?"  "+(p.Value*100).ToString("0.##")+"%":"");
        }
        void DetailBar(int h,double? p) {
            var band=Band.From(p);
            var bar=Find<Border>("Fill"+h);
            bar.Background=Ink(band.Accent);
            bar.RenderTransform=new ScaleTransform(Band.Valid(p)?p.Value:0,1);
            var number=Find<TextBlock>("Score"+h);
            number.Text=Band.Format(p);
            number.Foreground=Ink(band.Ink);
            number.ToolTip=((Border)bar.Parent).ToolTip=Explain(h,p);
            System.Windows.Automation.AutomationProperties.SetName(number,Explain(h,p));
        }
        void Probability(LocalState s,bool valid) {
            var p=valid?s.Chance:null;
            var band=Band.From(p);
            var accent=Ink(band.Accent);var ink=Ink(band.Ink);
            Find<Border>("MiniBg").Background=Find<Border>("LevelBg").Background=Ink(band.Light);
            Find<Ellipse>("LevelDot").Fill=accent;
            Find<TextBlock>("MiniLabel").Foreground=Find<TextBlock>("LevelLabel").Foreground=ink;
            Find<TextBlock>("LevelLabel").Text=band==Band.Unknown?band.Label:"24h · "+band.Label;
            Find<TextBlock>("MiniLabel").Text=band==Band.Unknown?"估计待更新":band.Label+"  "+Band.Format(p);
            Find<Border>("MiniBg").ToolTip=Band.Legend;
            var meter=Find<System.Windows.Shapes.Path>("Meter");
            meter.Data=Arc(p);meter.Stroke=accent;
            var score=Find<TextBlock>("Score");
            score.Text=Band.Format(p);score.Foreground=ink;
            score.FontSize=score.Text.Length>3?21:25;
            Find<Grid>("Gauge").ToolTip=Explain(24,p);
            System.Windows.Automation.AutomationProperties.SetName(score,Explain(24,p));
            DetailBar(12,valid?s.Chance12:null);
            DetailBar(48,valid?s.Chance48:null);
            DetailBar(72,valid?s.Chance72:null);
        }
        public void Render(LocalState s,Item alert,bool busy,string error,bool test) {
            state=s;
            long now=Feed.Now;
            bool delayed=s.HasBaseline && !s.Fresh(now);
            bool failed=!String.IsNullOrEmpty(error);
            focus=alert??s.Notice??(s.Card!=null && now-s.Card.At<86400 ? s.Card : null);
            bool bank=!test && focus!=null && (focus.Kind=="card"||focus.Kind=="planned-card");
            bool idle=focus==null && !test;
            Probability(s,s.Fresh(now) && !failed);
            heading.Text=test?"Codex · 测试提醒":"Codex 重置提醒";
            var dark=bank?"#116E73":idle?"#515E77":"#4943AF";
            var pale=bank?"#F0FCFA":idle?"#F6F8FC":"#F4F5FF";
            var strong=bank?"#D5F3ED":idle?"#EBF0FA":"#E3E6FF";
            var hero=Find<Border>("Hero");
            hero.Background=new LinearGradientBrush(((SolidColorBrush)Ink(pale)).Color,((SolidColorBrush)Ink(strong)).Color,12);
            var symbol=Find<System.Windows.Shapes.Path>("NoticeSymbol");
            symbol.Stroke=origin.Foreground=label.Foreground=Ink(dark);
            symbol.Data=Geometry.Parse(bank?
                "M 1,3 H 16 V 14 H 1 Z M 1,6 H 16 M 4,10.5 H 8":idle?
                "M 8,2 A 6.5,6.5 0 1 0 14.5,8.5 M 8,5.3 A 3.2,3.2 0 1 0 11.2,8.5 M 8,8.5 L 14.5,2":
                "M 1.5,6 H 5 L 12,2.2 V 12.2 L 5,9.6 H 1.5 Z M 4,10 L 5.5,14.6 H 7.7 L 6.2,10 M 14.7,5 Q 16.5,7 14.7,9");
            var tone=dark.Substring(1);
            Find<System.Windows.Shapes.Path>("Wave").Stroke=Ink("#20"+tone);
            Find<Ellipse>("OrbHalo").Fill=Ink("#1A"+tone);
            Find<Ellipse>("Orb").Fill=Ink("#AC"+tone);
            Find<Canvas>("Ripples").Visibility=idle||test?Visibility.Collapsed:Visibility.Visible;
            when.Visibility=idle?Visibility.Collapsed:Visibility.Visible;
            hint.Visibility=idle && !failed && !delayed?Visibility.Collapsed:Visibility.Visible;
            hint.ToolTip=null;
            origin.Content=focus==null || focus.Source==Feed.Home ? "查看来源  ↗":"查看原帖  ↗";
            origin.ToolTip=About(focus);
            if (focus!=null) {
                label.Text=(alert==null&&focus.Kind=="card")?"最近发卡记录":focus.Heading;
                when.Text=focus.DateLabel;
                hint.Text=focus.Detail(now);
                hint.ToolTip=About(focus);
            } else {
                bool known=s.HasBaseline && !failed && !delayed;
                label.Text=known?"暂无重置或发卡预告":busy?"正在检查":"等待更新";
                hint.Text="暂时无法获取最新估计，稍后自动检查";
            }
            foot.Text="未来 24 小时重置概率估计";
            if(test) {
                label.Text="测试消息";
                when.Text="提醒功能正常";
                hint.Text="这是一条本地测试，没有产生新重置。";
                origin.Visibility=Visibility.Hidden;
            } else {
                origin.Visibility=Visibility.Visible;
            }
            reset.Content=s.Done==null?"暂无记录":DateText(s.Done)+"   ↗";
            card.Content=s.Card==null?"近期未见发放":DateText(s.Card)+"   ↗";
            card.ToolTip=About(s.Card);reset.ToolTip=About(s.Done);
            refresh.IsEnabled=!busy;
            string at=Feed.Local(s.Received,"HH:mm");
            status.Text=busy?"正在检查…":failed?error+" · 稍后重试": delayed ?
                "来源更新较慢 · "+Feed.Local(s.Checked,"MM/dd HH:mm") : "已检查 "+at+"  ·  每 10 分钟";
            status.ToolTip="本机检查  "+Feed.Local(s.Received,"MM/dd HH:mm")+
                Environment.NewLine+"来源检查  "+Feed.Local(s.Checked,"MM/dd HH:mm")+
                Environment.NewLine+"Codex Reset Observatory · 本机时间";
            Find<Ellipse>("Connection").Fill=Ink(failed||delayed?"#B36B13":busy?"#5869CC":"#0F8964");
        }
        public void Present(bool activate) {
            View.UpdateLayout();
            View.Measure(new Size(View.Width,Double.PositiveInfinity));
            var area=SystemParameters.WorkArea;
            View.Left=area.Right-View.Width-5;
            View.Top=Math.Max(area.Top,area.Bottom-View.DesiredSize.Height-5);
            View.Show();
            View.UpdateLayout();
            View.Top=Math.Max(area.Top,area.Bottom-View.ActualHeight-5);
            if(activate) View.Activate();
        }
        public void Export(string path) {
            var content=(FrameworkElement)View.Content;
            content.UpdateLayout();
            content.InvalidateMeasure();
            content.Measure(new Size(View.Width,Double.PositiveInfinity));
            var bounds=new Size(View.Width,content.DesiredSize.Height);
            content.Arrange(new Rect(bounds)); content.UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)(bounds.Width*2),(int)Math.Ceiling(bounds.Height*2),192,192,PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(path)) png.Save(f);
        }
    }
}
