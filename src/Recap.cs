// Hallow Hub v2.36 - your month and your year in games, on the Stats page: the hours, the top 5 games, the longest session, the
// day you played most, the games you started, the games you beat (by play status), the achievements you unlocked (Steam's own
// files, as on a game's page) - all from what Hub saw on this PC. "Share picture..." draws it as a picture like Share my library:
// saved to Pictures\Hallow, copied only when you click Copy. And a small "Your November in games" note on the Library in the first
// week of a month (January: your year), until you close it. Nothing is posted or uploaded anywhere.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public class RecapData
    {
        public string Mode, Key, Title, Mine, Range, What;   // Title "Your November in games", Mine "My November in games", What (file name) "November 2026"
        public DateTime From, To;                             // from inclusive, to exclusive
        public double Minutes; public int DaysPlayed;
        public List<Tuple<Game, double>> Top = new List<Tuple<Game, double>>();
        public Game LongGame; public DateTime LongAt; public double LongMin;
        public DateTime BestDay; public double BestMin;
        public List<Game> Started = new List<Game>(), Beaten = new List<Game>();
        public int Achievements, AchGames;
    }

    public partial class HubWindow
    {
        string recapMode = "month";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ---- the period: this month, last month, this year, last year
        static RecapData RecapPeriod(string mode, DateTime now)
        {
            var r = new RecapData { Mode = mode }; var first = new DateTime(now.Year, now.Month, 1);
            if (mode == "year" || mode == "lastyear")
            {
                int y = mode == "year" ? now.Year : now.Year - 1;
                r.From = new DateTime(y, 1, 1); r.To = r.From.AddYears(1); r.Key = y.ToString(Inv);
                r.Title = "Your " + y + " in games"; r.Mine = "My " + y + " in games"; r.What = y + " in games";
            }
            else
            {
                r.From = mode == "last" ? first.AddMonths(-1) : first; r.To = r.From.AddMonths(1); r.Key = r.From.ToString("yyyy-MM", Inv);
                var mn = r.From.ToString("MMMM"); bool other = r.From.Year != now.Year;
                r.Title = "Your " + mn + (other ? " " + r.From.Year : "") + " in games"; r.Mine = "My " + mn + (other ? " " + r.From.Year : "") + " in games"; r.What = mn + " " + r.From.Year + " in games";
            }
            var end = (r.To <= now.Date.AddDays(1) ? r.To : now.Date.AddDays(1)).AddDays(-1);
            r.Range = r.From.ToString("d MMM") + " - " + end.ToString("d MMM yyyy") + (r.To > now.Date.AddDays(1) ? " (so far)" : "");
            return r;
        }
        // a game's day-by-day minutes (Hub's own history, the last 400 days)
        static Dictionary<DateTime, double> DaysOf(GameData d)
        {
            var r = new Dictionary<DateTime, double>();
            foreach (var e in d.Days)
            {
                var p = e.Split('='); DateTime day; double v;
                if (p.Length == 2 && DateTime.TryParseExact(p[0], "yyyy-MM-dd", Inv, DateTimeStyles.None, out day) && double.TryParse(p[1], NumberStyles.Float, Inv, out v)) r[day] = (r.ContainsKey(day) ? r[day] : 0) + v;
            }
            return r;
        }
        RecapData Recap(string mode)
        {
            var now = snapNow ?? DateTime.Now; var r = RecapPeriod(mode, now);
            var perDay = new Dictionary<DateTime, double>();
            var byGame = new List<Tuple<Game, double>>();
            foreach (var g in games)
            {
                var d = S.For(g.Id); var days = DaysOf(d);
                double inRange = 0;
                foreach (var kv in days) if (kv.Key >= r.From && kv.Key < r.To) { inRange += kv.Value; perDay[kv.Key] = (perDay.ContainsKey(kv.Key) ? perDay[kv.Key] : 0) + kv.Value; }
                if (inRange >= 1 && !d.Hidden) byGame.Add(Tuple.Create(g, inRange));
                // started in this period: its first day here, nothing before it (Hub's history, or the launcher's own playtime)
                if (inRange >= 1 && !d.Hidden)
                {
                    bool before = days.Keys.Any(k => k < r.From && days[k] >= 1);
                    double since = d.MinutesSince(r.From);
                    if (!before && d.Minutes - since < 1 && g.SteamMinutes <= since + 1) r.Started.Add(g);
                }
                // the longest session that began in this period
                foreach (var e in d.SessionLog)
                {
                    var p = e.Split('|'); DateTime t; double m;
                    if (p.Length == 2 && DateTime.TryParse(p[0], null, DateTimeStyles.RoundtripKind, out t) && double.TryParse(p[1], NumberStyles.Float, Inv, out m))
                    { var lt = t.Kind == DateTimeKind.Utc ? t.ToLocalTime() : t; if (lt >= r.From && lt < r.To && m > r.LongMin) { r.LongMin = m; r.LongGame = g; r.LongAt = lt; } }
                }
                // beaten / completed in this period (when its status changed)
                DateTime at;
                if (Finished(d.Status) && DateTime.TryParse(d.StatusAt, null, DateTimeStyles.RoundtripKind, out at)) { var la = at.Kind == DateTimeKind.Utc ? at.ToLocalTime() : at; if (la >= r.From && la < r.To) r.Beaten.Add(g); }
                // achievements unlocked in this period
                var a = AchKnown(g);
                if (a != null) { int n = a.All.Count(x => x.Unlocked && x.When != null && x.When.Value.ToLocalTime() >= r.From && x.When.Value.ToLocalTime() < r.To); if (n > 0) { r.Achievements += n; r.AchGames++; } }
            }
            r.Minutes = perDay.Values.Sum(); r.DaysPlayed = perDay.Count(x => x.Value >= 1);
            if (perDay.Count > 0) { var best = perDay.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First(); r.BestDay = best.Key; r.BestMin = best.Value; }
            r.Top = byGame.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1.Name).Take(5).ToList();
            r.Started = r.Started.OrderBy(x => x.Name).ToList(); r.Beaten = r.Beaten.OrderBy(x => x.Name).ToList();
            return r;
        }
        static string Names(List<Game> l, int max) { return l.Count == 0 ? "" : string.Join(", ", l.Take(max).Select(x => x.Name)) + (l.Count > max ? " + " + (l.Count - max) + " more" : ""); }

        // ---- on the Stats page
        FrameworkElement RecapCard()
        {
            var now = snapNow ?? DateTime.Now; var r = Recap(recapMode);
            var card = new Border { Background = B("#1E2227"), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 14, 18, 16), Margin = new Thickness(0, 0, 0, 18) };
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            var modes = new List<Tuple<string, string>> { Tuple.Create("month", "This month"), Tuple.Create("last", new DateTime(now.Year, now.Month, 1).AddMonths(-1).ToString("MMMM")), Tuple.Create("year", "This year") };
            if (now.Month == 1 || recapMode == "lastyear") modes.Add(Tuple.Create("lastyear", (now.Year - 1).ToString(Inv)));
            foreach (var m in modes)
            {
                var key = m.Item1;
                var p = new SwitchToggle { Content = new TextBlock { Text = m.Item2 }, Style = (Style)FindResource("Pill"), Margin = new Thickness(4, 0, 0, 0), IsChecked = recapMode == key, Padding = new Thickness(10, 3, 10, 4), FontSize = 11.5 };
                p.Click += (s, e) => { recapMode = key; FillStats(); };
                right.Children.Add(p);
            }
            DockPanel.SetDock(right, Dock.Right); head.Children.Add(right);
            var tl = new StackPanel();
            tl.Children.Add(Label11("RECAP"));
            tl.Children.Add(new TextBlock { Text = r.Title, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            tl.Children.Add(new TextBlock { Text = r.Range, FontSize = 11.5, Foreground = (Brush)FindResource("Muted") });
            head.Children.Add(tl);
            sp.Children.Add(head);
            if (r.Minutes < 1)
            {
                sp.Children.Add(MutedText("Nothing that Hub saw " + (recapMode == "month" || recapMode == "year" ? "yet" : "then") + " - it counts while Hub is running.", 12));
                card.Child = sp; return card;
            }
            var g2 = new Grid(); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); g2.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel { Margin = new Thickness(0, 4, 24, 0) };
            left.Children.Add(new TextBlock { Text = HubSettings.Duration(r.Minutes), FontSize = 26, FontWeight = FontWeights.SemiBold });
            left.Children.Add(new TextBlock { Text = "played on " + r.DaysPlayed + (r.DaysPlayed == 1 ? " day" : " days"), FontSize = 12, Foreground = (Brush)FindResource("Muted") });
            g2.Children.Add(left);
            var top = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
            double mx = r.Top.Count > 0 ? r.Top[0].Item2 : 1; int rank = 0;
            foreach (var x in r.Top)
            {
                rank++;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = "Show " + x.Item1.Name };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
                row.Children.Add(new TextBlock { Text = rank.ToString(), Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
                var nm = new TextBlock { Text = x.Item1.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(nm, 1); row.Children.Add(nm);
                var bar = Bar(x.Item2 / mx, 8); bar.Margin = new Thickness(8, 0, 8, 0); bar.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(bar, 2); row.Children.Add(bar);
                var t = new TextBlock { Text = HubSettings.Duration(x.Item2), Foreground = (Brush)FindResource("Muted"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(t, 3); row.Children.Add(t);
                var gg = x.Item1; row.MouseLeftButtonUp += (o, e) => { statsBtn.IsChecked = false; Open(gg); };
                top.Children.Add(row);
            }
            Grid.SetColumn(top, 1); g2.Children.Add(top);
            sp.Children.Add(g2);
            // the facts, three a row
            var facts = new UniformGrid { Columns = 3, Margin = new Thickness(-5, 10, -5, 0) };
            foreach (var f in RecapFacts(r))
            {
                var fs = new StackPanel();
                fs.Children.Add(new TextBlock { Text = f[0], FontSize = 11, Foreground = (Brush)FindResource("Muted") });
                fs.Children.Add(new TextBlock { Text = f[1], FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                fs.Children.Add(new TextBlock { Text = f[2], FontSize = 11, Foreground = (Brush)FindResource("Muted"), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = f[2].Length > 0 ? f[2] : null });
                facts.Children.Add(new Border { Child = fs, Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(5, 0, 5, 10) });
            }
            sp.Children.Add(facts);
            var share = GhostText("Share picture...", "A picture of " + r.Title.Substring(5).Replace(" in games", "") + " to share - saved to Pictures\\Hallow, copied only when you click Copy");
            share.HorizontalAlignment = HorizontalAlignment.Left; share.Margin = new Thickness(-10, 0, 0, 0);
            var rr = r; share.Click += (s, e) => OpenRecapShare(rr);
            sp.Children.Add(share);
            card.Child = sp;
            return card;
        }
        // label, value, detail
        static List<string[]> RecapFacts(RecapData r)
        {
            return new List<string[]> {
                new[] { "Longest session", r.LongGame == null ? "-" : HubSettings.Duration(r.LongMin), r.LongGame == null ? "Hub keeps your last 40 sessions a game" : r.LongGame.Name + ", " + r.LongAt.ToString("d MMM") },
                new[] { "Most played day", r.BestMin < 1 ? "-" : r.BestDay.ToString("ddd d MMM"), r.BestMin < 1 ? "" : HubSettings.Duration(r.BestMin) },
                new[] { "Days played", r.DaysPlayed.ToString(), "with Hub running" },
                new[] { "New games started", r.Started.Count.ToString(), r.Started.Count == 0 ? "None this time" : Names(r.Started, 3) },
                new[] { "Games beaten", r.Beaten.Count.ToString(), r.Beaten.Count == 0 ? "Set a game's status to Beaten" : Names(r.Beaten, 3) },
                new[] { "Achievements unlocked", r.Achievements.ToString(), r.Achievements == 0 ? "Steam games on this PC" : "in " + r.AchGames + (r.AchGames == 1 ? " game" : " games") } };
        }

        // ---- the picture to share (always dark, like Share my library)
        static BitmapSource RecapPicture(RecapData r)
        {
            const int Pad = 32, TW = 150, TH = 225, Gap = 14, Cols = 5;
            int w = Pad * 2 + Cols * TW + (Cols - 1) * Gap;
            double headH = 84, bigH = 78, lineH = 42, factH = 60;
            int h = (int)(headH + bigH + (r.Top.Count > 0 ? TH + lineH + 18 : 0) + 2 * factH + 44 + Pad);
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            Color accent; try { accent = (Color)ColorConverter.ConvertFromString(HallowLook.Accent); } catch { accent = Color.FromRgb(0xF0, 0x78, 0x20); }
            var muted = new SolidColorBrush(Color.FromRgb(0xB9, 0xB1, 0xC8));
            Func<string, Typeface, double, Brush, double, FormattedText> T = (s, tf, size, br, max) =>
                new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, br, 1.0) { MaxTextWidth = Math.Max(10, max), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x1C, 0x16, 0x26), Color.FromRgb(0x0C, 0x0D, 0x0F), 90), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new SolidColorBrush(accent), null, new Rect(Pad, 30, 4, 34));
                dc.DrawText(T(r.Mine, bold, 24, Brushes.White, w - Pad * 2 - 16), new Point(Pad + 16, 26));
                dc.DrawText(T(r.Range, face, 13, muted, w - Pad * 2 - 16), new Point(Pad + 16, 56));
                double y = headH;
                dc.DrawText(T(HubSettings.Duration(r.Minutes), bold, 40, Brushes.White, w - Pad * 2), new Point(Pad, y));
                var big = T(HubSettings.Duration(r.Minutes), bold, 40, Brushes.White, w - Pad * 2);
                dc.DrawText(T("played on " + r.DaysPlayed + (r.DaysPlayed == 1 ? " day" : " days"), face, 15, muted, 400), new Point(Pad + big.Width + 14, y + 22));
                y += bigH;
                for (int i = 0; i < r.Top.Count; i++)
                {
                    var g = r.Top[i].Item1; var rect = new Rect(Pad + i * (TW + Gap), y, TW, TH);
                    var img = LoadPic(g.Cover ?? g.Header, TW * 2);
                    if (img != null) dc.DrawRoundedRectangle(new ImageBrush(img) { Stretch = Stretch.UniformToFill }, null, rect, 8, 8);
                    else
                    {
                        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x3A, 0x30, 0x4A), Color.FromRgb(0x1E, 0x19, 0x28), 60), null, rect, 8, 8);
                        var nt = new FormattedText(g.Name ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold, 17, Brushes.White, 1.0) { MaxTextWidth = TW - 20, MaxLineCount = 4, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
                        dc.DrawText(nt, new Point(rect.X + 10, rect.Y + (TH - nt.Height) / 2));
                    }
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(215, 0x0C, 0x0D, 0x0F)), null, new Rect(rect.X + 8, rect.Y + 8, 24, 24), 12, 12);
                    var num = T((i + 1).ToString(), bold, 13, i == 0 ? new SolidColorBrush(accent) : Brushes.White, 20);
                    dc.DrawText(num, new Point(rect.X + 20 - num.Width / 2, rect.Y + 11));
                    dc.DrawText(T(g.Name, face, 13, Brushes.White, TW), new Point(rect.X + 2, rect.Bottom + 6));
                    dc.DrawText(T(HubSettings.Duration(r.Top[i].Item2), face, 12, muted, TW), new Point(rect.X + 2, rect.Bottom + 23));
                }
                if (r.Top.Count > 0) y += TH + lineH + 18;
                var facts = RecapFacts(r); double fw = (w - Pad * 2 - 2 * Gap) / 3.0;
                for (int i = 0; i < facts.Count; i++)
                {
                    int c = i % 3, row = i / 3; var fr = new Rect(Pad + c * (fw + Gap), y + row * factH, fw, factH - 10);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(255, 0x26, 0x20, 0x30)), null, fr, 8, 8);
                    dc.DrawText(T(facts[i][0], face, 11.5, muted, fw - 24), new Point(fr.X + 12, fr.Y + 7));
                    var v = T(facts[i][1], bold, 16, Brushes.White, fw - 24); dc.DrawText(v, new Point(fr.X + 12, fr.Y + 23));
                    if (facts[i][2].Length > 0 && v.Width < fw - 60) dc.DrawText(T(facts[i][2], face, 11.5, muted, fw - 36 - v.Width), new Point(fr.X + 12 + v.Width + 10, fr.Y + 27));
                }
                var hh = T("HALLOW HUB", bold, 12, new SolidColorBrush(accent), 200);
                dc.DrawText(hh, new Point(w - Pad - hh.Width, h - Pad - 8));
            }
            var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv); bmp.Freeze();
            return bmp;
        }
        static BitmapSource LoadPic(string f, int width)
        {
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.DecodePixelWidth = width; bi.EndInit(); bi.Freeze(); return bi; } catch { return null; }
        }

        Window recapWin; BitmapSource recapShot; TextBlock recapNote; Button recapCopy, recapSave; RecapData recapFor;
        void OpenRecapShare(RecapData r) { var w = BuildRecapShare(r); w.Owner = this; w.ShowDialog(); recapWin = null; }
        Window BuildRecapShare(RecapData r)
        {
            recapFor = r; recapShot = RecapPicture(r);
            var w = recapWin = new Window { Title = "Share " + r.Mine.Substring(3), Width = 620, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                Background = (Brush)FindResource("Bg"), Foreground = (Brush)FindResource("Text"), FontFamily = new FontFamily("Segoe UI"), FontSize = 12.5 };
            HallowLook.Dress(w);
            var sp = new StackPanel { Margin = new Thickness(24, 18, 24, 20) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var hi = Icons.Make("images", 16, B("#F07820")); hi.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(hi);
            head.Children.Add(new TextBlock { Text = r.Title, FontSize = 17, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(head);
            sp.Children.Add(new TextBlock { Text = "A picture of your recap. Saved to Pictures\\Hallow - copied only when you click Copy. Nothing is posted anywhere.", Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            sp.Children.Add(new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 10),
                Child = new Image { Source = recapShot, Stretch = Stretch.Uniform, MaxHeight = 460, HorizontalAlignment = HorizontalAlignment.Center } });
            recapNote = new TextBlock { Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12), Text = recapShot.PixelWidth + " × " + recapShot.PixelHeight + " px." };
            sp.Children.Add(recapNote);
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var close = new Button { Content = "Close", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            recapCopy = new Button { Content = "Copy", Style = (Style)FindResource("Btn"), Margin = new Thickness(0, 0, 8, 0), ToolTip = "Copy the picture, to paste into a chat or a post" };
            recapSave = new Button { Content = "Save picture", Style = (Style)FindResource("Accent"), MinWidth = 120, ToolTip = "Save it as a PNG in Pictures\\Hallow" };
            recapCopy.Click += (s, e) => { var err = Collage.Clip(recapShot); recapNote.Text = err == null ? "Copied - paste it into a chat or a post." : "Couldn't copy it: " + err; };
            recapSave.Click += (s, e) => SaveRecap(DateTime.Now);
            foot.Children.Add(close); foot.Children.Add(recapCopy); foot.Children.Add(recapSave); sp.Children.Add(foot);
            w.Content = sp;
            return w;
        }
        string SaveRecap(DateTime now)
        {
            if (recapShot == null) return null;
            try { var f = Collage.Save(recapShot, recapFor.What, now); recapNote.Text = "Saved to Pictures\\Hallow\\" + Path.GetFileName(f); Status("Saved " + Path.GetFileName(f) + " in Pictures\\Hallow."); return f; }
            catch (Exception ex) { recapNote.Text = "Couldn't save it: " + ex.Message; return null; }
        }

        // ---- the note on the Library in the first week of a month: last month (January: last year), until you close it
        Border recapNoteBar; TextBlock recapNoteText; string recapNoteMode;
        FrameworkElement BuildRecapNote()
        {
            var dp = new DockPanel();
            var close = new Button { Content = "x", Tag = "icon", Width = 28, Height = 28, Padding = new Thickness(0), Style = (Style)FindResource("Ghost"), ToolTip = "Close - it doesn't come back for this one", VerticalAlignment = VerticalAlignment.Center };
            close.Click += (s, e) => { var r = RecapNoteData(); if (r != null) { S.RecapNoteSeen = r.Key; S.Save(); } ShowRecapNote(); };
            DockPanel.SetDock(close, Dock.Right); dp.Children.Add(close);
            var see = new Button { Content = "See your recap", Style = (Style)FindResource("Ghost"), Margin = new Thickness(8, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
            see.Click += (s, e) => { var r = RecapNoteData(); if (r == null) return; S.RecapNoteSeen = r.Key; S.Save(); recapMode = r.Mode; ShowRecapNote(); statsBtn.IsChecked = true; };
            DockPanel.SetDock(see, Dock.Right); dp.Children.Add(see);
            var ic = Icons.Make("calendar-days", 13, B("#F07820")); ic.Margin = new Thickness(2, 0, 12, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            recapNoteText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            dp.Children.Add(recapNoteText);
            recapNoteBar = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 7, 8, 7), Margin = new Thickness(PadX, 22, PadX, 0), Child = dp, Visibility = Visibility.Collapsed };
            return recapNoteBar;
        }
        // the recap the note is about, or null when there's no note to show
        RecapData RecapNoteData()
        {
            var now = snapNow ?? DateTime.Now; if (now.Day > 7) return null;
            var r = Recap(now.Month == 1 ? "lastyear" : "last");
            return r.Minutes >= 1 && S.RecapNoteSeen != r.Key ? r : null;
        }
        void ShowRecapNote()
        {
            if (recapNoteBar == null) return;
            bool home = S.Filter == "all" && (search == null || search.Text.Trim().Length == 0);
            var r = home ? RecapNoteData() : null;
            recapNoteBar.Visibility = r != null ? Visibility.Visible : Visibility.Collapsed;
            if (r == null) return;
            recapNoteMode = r.Mode;
            recapNoteText.Inlines.Clear();
            recapNoteText.Inlines.Add(new System.Windows.Documents.Run(r.Title) { FontWeight = FontWeights.SemiBold });
            recapNoteText.Inlines.Add(new System.Windows.Documents.Run("  ·  " + HubSettings.Duration(r.Minutes) + (r.Top.Count > 0 ? ", mostly " + r.Top[0].Item1.Name : "") + (r.Beaten.Count > 0 ? ", " + r.Beaten.Count + " beaten" : "")) { Foreground = (Brush)FindResource("Muted") });
        }
    }
}
