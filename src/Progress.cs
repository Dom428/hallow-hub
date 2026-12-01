// Hallow Hub v2.34 - a game's progress on its page: Steam achievements (read from Steam's own files on this PC), how long to beat it
// next to your playtime, and your sessions day by day (the last 30 or 90 days). Plus "Close to 100%" in the library filters, the
// achievement % on a cover, and "Your week in games" on the Stats page. Nothing here changes a game, Steam or the Store.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        Grid progGrid; Border achCard, hltbCard, playCard, achListCard; bool achListOpen, hltbEditing; string achListShow = "all", progFor; int playDays = 30;
        readonly HashSet<string> hltbBusy = new HashSet<string>(); readonly Dictionary<string, DateTime> hltbTried = new Dictionary<string, DateTime>();

        // ---- achievements of a game (its Steam copy), or null when it has none on Steam
        static string SteamAppId(Game g)
        {
            if (g == null) return null;
            var c = new[] { g }.Concat(g.Alts).FirstOrDefault(x => x.Source == "steam" && x.Id.StartsWith("steam:"));
            return c == null ? null : c.Id.Substring(6);
        }
        AchievementSet AchOf(Game g) { var id = SteamAppId(g); return id == null ? null : SteamAchievements.For(id); }
        // known and worth a number: the list and what you unlocked are both on this PC
        AchievementSet AchKnown(Game g) { var a = AchOf(g); return a != null && a.Total > 0 && a.Problem == null ? a : null; }
        // v2.34: the "Close to 100%" filter - 75% or more, not all yet
        bool NearDone(Game g) { var a = AchKnown(g); return a != null && a.Pct >= 75 && a.Unlocked < a.Total; }

        FrameworkElement BuildProgress()
        {
            progGrid = new Grid { Margin = new Thickness(PadX, 22, PadX, 0) };
            progGrid.ColumnDefinitions.Add(new ColumnDefinition()); progGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 4; i++) progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Func<Border> card = () => new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 14, 18, 16) };
            achCard = card(); hltbCard = card(); playCard = card(); achListCard = card();
            foreach (var c in new[] { achCard, hltbCard, playCard, achListCard }) progGrid.Children.Add(c);
            progGrid.SizeChanged += (s, e) => { if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1) LayoutProgress(); };
            return progGrid;
        }
        // two columns (achievements | how long to beat, then the sessions and the full list across), one on a narrow page
        void LayoutProgress()
        {
            if (progGrid == null) return;
            bool wide = progGrid.ActualWidth <= 0 || progGrid.ActualWidth >= 700;
            var top = new[] { achCard, hltbCard }.Where(c => c.Visibility == Visibility.Visible).ToList();
            int row = 0;
            for (int i = 0; i < top.Count; i++)
            {
                var c = top[i];
                if (wide) { Grid.SetRow(c, 0); Grid.SetColumn(c, i); Grid.SetColumnSpan(c, top.Count == 1 ? 2 : 1); c.Margin = new Thickness(i == 1 ? 6 : 0, 0, i == 0 && top.Count == 2 ? 6 : 0, 12); }
                else { Grid.SetRow(c, i); Grid.SetColumn(c, 0); Grid.SetColumnSpan(c, 2); c.Margin = new Thickness(0, 0, 0, 12); }
            }
            row = wide ? (top.Count > 0 ? 1 : 0) : top.Count;
            if (row > 2) row = 2;
            Grid.SetRow(achListCard, Math.Min(3, row)); Grid.SetColumn(achListCard, 0); Grid.SetColumnSpan(achListCard, 2); achListCard.Margin = new Thickness(0, 0, 0, 12);
            Grid.SetRow(playCard, Math.Min(3, row + 1)); Grid.SetColumn(playCard, 0); Grid.SetColumnSpan(playCard, 2); playCard.Margin = new Thickness(0, 0, 0, 0);
        }
        void ShowProgress(Game g)
        {
            if (progGrid == null) return;
            if (g == null) { progGrid.Visibility = Visibility.Collapsed; return; }
            progGrid.Visibility = Visibility.Visible;
            if (progFor != g.Id) { progFor = g.Id; hltbEditing = false; achListOpen = false; achListShow = "all"; }
            FillAchievements(g); if (!hltbEditing) FillHltb(g); FillPlaytime(g);   // the times you're typing stay while the page refreshes
            LayoutProgress();
        }

        // ================================================================ achievements
        TextBlock Label11(string t) { return new TextBlock { Text = t, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Muted") }; }
        TextBlock MutedText(string t, double size) { return new TextBlock { Text = t, FontSize = size, Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap }; }
        Button GhostText(string text, string tip) { return new Button { Content = text, Style = (Style)FindResource("Ghost"), ToolTip = tip, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(-10, 0, 6, 0) }; }
        // a slim progress bar (the accent fill)
        FrameworkElement Bar(double frac, double height)
        {
            var track = new Grid { Height = height };
            track.Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = (Brush)FindResource("PanelHi") });
            var fill = new Border { CornerRadius = new CornerRadius(height / 2), Background = BF("#F07820"), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            track.Children.Add(fill);
            track.SizeChanged += (s, e) => fill.Width = frac <= 0 ? 0 : Math.Max(height, e.NewSize.Width * Math.Min(1, frac));
            return track;
        }
        // an achievement's picture: Steam's cached icon (grey when locked, if Steam has one), else a quiet trophy
        FrameworkElement AchIcon(Achievement a, double size)
        {
            var src = Img(a.Unlocked ? a.Icon : (a.IconGray ?? a.Icon), (int)(size * 2));
            if (src != null)
            {
                var im = new Image { Source = src, Width = size, Height = size, Stretch = Stretch.UniformToFill };
                return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = im, Clip = new RectangleGeometry(new Rect(0, 0, size, size), 6, 6) };
            }
            var ic = Icons.Make(a.Unlocked ? "trophy" : "lock", size * 0.42, (Brush)FindResource("Muted"));
            ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(6), Background = (Brush)FindResource("PanelHi"), Child = ic };
        }
        FrameworkElement AchRow(Achievement a, double icon, bool full)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, full ? 10 : 8), Background = Brushes.Transparent };
            var ic = AchIcon(a, icon); ic.Margin = new Thickness(0, 0, 12, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            var when = new TextBlock { Text = a.Unlocked ? (a.When == null ? "Unlocked" : (full ? a.When.Value.ToString("d MMM yyyy") : HubSettings.Ago(a.When))) : "", FontSize = 11, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 2, 0, 0) };
            DockPanel.SetDock(when, Dock.Right); dp.Children.Add(when);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = a.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(a.Desc)) t.Children.Add(new TextBlock { Text = a.Desc, FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), TextWrapping = full ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
            dp.Children.Add(t);
            if (!a.Unlocked) dp.Opacity = 0.5;   // locked ones dimmed
            dp.ToolTip = a.Name + (string.IsNullOrEmpty(a.Desc) ? "" : "\n" + a.Desc) + "\n" + (a.Unlocked ? "Unlocked" + (a.When != null ? " " + a.When.Value.ToString("d MMM yyyy, HH:mm") : "") : "Locked");
            return dp;
        }
        void FillAchievements(Game g)
        {
            var id = SteamAppId(g); var set = id == null ? null : SteamAchievements.For(id);
            bool show = set != null && (set.Total > 0 || set.Problem != null);
            achCard.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            achListCard.Visibility = show && achListOpen && set.Total > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var count = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(count, Dock.Right); head.Children.Add(count); head.Children.Add(Label11("ACHIEVEMENTS"));
            sp.Children.Add(head);
            if (set.Total == 0)
            {
                sp.Children.Add(MutedText(set.Problem, 12));
                var open = GhostText("Open in Steam", "Opens the game's page in Steam - its achievements are there"); open.Margin = new Thickness(-10, 8, 0, 0); open.HorizontalAlignment = HorizontalAlignment.Left;
                open.Click += (s, e) => GameUpdates.Open("steam://nav/games/details/" + id, "");
                sp.Children.Add(open);
                achCard.Child = sp; return;
            }
            bool knowMine = set.Problem == null;
            count.Text = knowMine ? Math.Floor(set.Pct) + "%" : set.Total + " in all";
            var big = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            big.Children.Add(new TextBlock { Text = knowMine ? set.Unlocked.ToString() : "?", FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom });
            big.Children.Add(new TextBlock { Text = " of " + set.Total, FontSize = 15, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2, 0, 0, 4) });
            if (knowMine && set.Unlocked == set.Total) big.Children.Add(new TextBlock { Text = "  All done", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = B("#6ED28C"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 0, 4) });
            sp.Children.Add(big);
            sp.Children.Add(Bar(knowMine ? set.Unlocked / (double)set.Total : 0, 6));
            if (!knowMine) { var p = MutedText(set.Problem, 11.5); p.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(p); }
            var recent = set.Recent(3);
            if (recent.Count > 0)
            {
                var rl = Label11("RECENT"); rl.Margin = new Thickness(0, 14, 0, 8); sp.Children.Add(rl);
                foreach (var a in recent) sp.Children.Add(AchRow(a, 30, false));
            }
            else if (knowMine) { var nt = MutedText("None unlocked yet.", 11.5); nt.Margin = new Thickness(0, 12, 0, 0); sp.Children.Add(nt); }
            var all = GhostText(achListOpen ? "Hide the list" : "All " + set.Total + " achievements", "Every achievement - locked ones dimmed, hidden ones stay hidden");
            all.Margin = new Thickness(-10, 6, 0, 0); all.HorizontalAlignment = HorizontalAlignment.Left;
            all.Click += (s, e) => { achListOpen = !achListOpen; ShowProgress(sel); };
            sp.Children.Add(all);
            achCard.Child = sp;
            if (achListOpen) FillAchList(set);
        }
        void FillAchList(AchievementSet set)
        {
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var pills = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var o in new[] { Tuple.Create("all", "All"), Tuple.Create("done", "Unlocked"), Tuple.Create("locked", "Locked") })
            {
                var key = o.Item1;
                var p = new ToggleButton { Content = new TextBlock { Text = o.Item2 }, Style = (Style)FindResource("Pill"), Margin = new Thickness(4, 0, 0, 0), IsChecked = achListShow == key, Padding = new Thickness(10, 3, 10, 4), FontSize = 11.5 };
                p.Click += (s, e) => { achListShow = key; FillAchList(set); };
                pills.Children.Add(p);
            }
            DockPanel.SetDock(pills, Dock.Right); head.Children.Add(pills);
            var hl = Label11("ALL ACHIEVEMENTS"); hl.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(hl);
            sp.Children.Add(head);
            var rows = set.All.Where(a => !(a.Hidden && !a.Unlocked))   // hidden ones stay hidden until you unlock them
                .Where(a => achListShow == "all" || (achListShow == "done") == a.Unlocked)
                .OrderByDescending(a => a.Unlocked).ThenByDescending(a => a.When ?? DateTime.MinValue).ToList();
            var cols = new UniformGrid { Columns = progGrid.ActualWidth > 0 && progGrid.ActualWidth < 700 ? 1 : 2 };
            foreach (var a in rows) { var r = AchRow(a, 40, true); ((FrameworkElement)r).Margin = new Thickness(0, 0, 18, 12); cols.Children.Add(r); }
            sp.Children.Add(cols);
            if (rows.Count == 0) sp.Children.Add(MutedText(achListShow == "done" ? "None unlocked yet." : "Nothing left to unlock that Steam shows.", 12));
            int hid = set.HiddenLocked;
            if (hid > 0 && achListShow != "done") { var h = MutedText("+ " + hid + " hidden achievement" + (hid == 1 ? "" : "s") + " - Steam shows " + (hid == 1 ? "it" : "them") + " once you unlock " + (hid == 1 ? "it" : "them") + ".", 11.5); h.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(h); }
            achListCard.Child = sp;
        }

        // ================================================================ how long to beat
        HltbTimes MyTimes(Game g) { var d = S.For(g.Id); var t = new HltbTimes { Main = d.HltbMain, Extra = d.HltbExtra, All = d.HltbAll, From = "you" }; return t.Any ? t : null; }
        HltbTimes TimesOf(Game g)
        {
            var mine = MyTimes(g); if (mine != null) return mine;
            if (!S.HltbLookup || !string.IsNullOrEmpty(S.HltbProblem)) return null;   // lookups off, or not working now: no site times at all
            bool known; return Hltb.Cached(g.OriginalName ?? g.Name, out known);
        }
        // turned on in Settings: look the selected game up (one at a time, rate-limited) - never in tests or snapshots
        void MaybeLookUp(Game g)
        {
            if (!S.HltbLookup || Snap.On || g == null || MyTimes(g) != null || g.Source == "rom") return;
            var name = g.OriginalName ?? g.Name; bool known; Hltb.Cached(name, out known); if (known || hltbBusy.Contains(name)) return;
            DateTime tried; if (hltbTried.TryGetValue(name, out tried) && (DateTime.Now - tried).TotalMinutes < 30) return;   // not again and again
            hltbBusy.Add(name); hltbTried[name] = DateTime.Now;
            new Thread(() =>
            {
                string problem = null; HltbTimes t = null;
                try { t = Hltb.Lookup(name, out problem); } catch { problem = "HowLongToBeat lookup failed."; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    hltbBusy.Remove(name);
                    bool k2; Hltb.Cached(name, out k2);
                    if (problem != null && !problem.Contains("today")) { S.HltbProblem = problem; S.Save(); }
                    else if (k2 && S.HltbProblem != "") { S.HltbProblem = ""; S.Save(); }
                    ShowHltbState();
                    if (sel == g && !hltbEditing) FillHltb(g);
                }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        void FillHltb(Game g)
        {
            hltbCard.Visibility = g.Source == "rom" ? Visibility.Collapsed : Visibility.Visible;
            if (g.Source == "rom") return;
            var sp = new StackPanel();
            var t = TimesOf(g); var played = Total(g);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var from = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center, Text = t == null ? "" : t.From == "you" ? "your times" : "from howlongtobeat.com" };
            DockPanel.SetDock(from, Dock.Right); head.Children.Add(from); head.Children.Add(Label11("HOW LONG TO BEAT"));
            sp.Children.Add(head);
            if (hltbEditing) { sp.Children.Add(HltbEditor(g)); hltbCard.Child = sp; return; }
            if (t != null)
            {
                var cols = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 12) };
                foreach (var c in new[] { Tuple.Create("Main story", t.Main), Tuple.Create("Main + extras", t.Extra), Tuple.Create("Completionist", t.All) })
                {
                    var cs = new StackPanel();
                    cs.Children.Add(new TextBlock { Text = Hltb.Hours(c.Item2), FontSize = 18, FontWeight = FontWeights.SemiBold });
                    cs.Children.Add(new TextBlock { Text = c.Item1, FontSize = 11, Foreground = (Brush)FindResource("Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
                    cols.Children.Add(cs);
                }
                sp.Children.Add(cols);
                // your playtime on one line from 0 to the longest time, with a tick at each of the three
                double end = Math.Max(Math.Max(t.All, t.Extra), Math.Max(t.Main, played)); if (end <= 0) end = 1;
                var track = new Grid { Height = 14, Margin = new Thickness(0, 0, 0, 6) };
                var bar = Bar(Math.Min(1, played / end), 6); bar.VerticalAlignment = VerticalAlignment.Center; track.Children.Add(bar);
                foreach (var tick in new[] { t.Main, t.Extra, t.All }.Where(x => x > 0))
                {
                    var tk = new Border { Width = 2, Height = 14, CornerRadius = new CornerRadius(1), Background = (Brush)FindResource("Muted"), HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8 };
                    var frac = tick / end; track.SizeChanged += (s, e) => tk.Margin = new Thickness(Math.Max(0, e.NewSize.Width * frac - 1), 0, 0, 0);
                    track.Children.Add(tk);
                }
                sp.Children.Add(track);
                var where = new TextBlock { Text = Hltb.Where(played, t) + (played >= 1 ? "  ·  " + HubSettings.Duration(played) + " played" : ""), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
                sp.Children.Add(where);
            }
            else
            {
                string say = S.HltbLookup && hltbBusy.Contains(g.OriginalName ?? g.Name) ? "Looking it up on howlongtobeat.com..." :
                    S.HltbLookup && S.HltbProblem != "" ? "The HowLongToBeat lookup isn't working right now (see Settings). You can enter the times yourself." :
                    S.HltbLookup ? "HowLongToBeat has no times for this one. You can enter them yourself." :
                    "No times yet. Enter them yourself, or turn on HowLongToBeat lookups in Settings.";
                sp.Children.Add(MutedText(say, 12));
            }
            var acts = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var ed = GhostText(MyTimes(g) != null ? "Edit times" : "Enter times", "Type the main story, main + extras and completionist times - yours always win");
            ed.Click += (s, e) => { hltbEditing = true; FillHltb(g); };
            acts.Children.Add(ed);
            var look = GhostText("Look up on HowLongToBeat", "Opens howlongtobeat.com in your browser, searching for " + (g.OriginalName ?? g.Name));
            look.Click += (s, e) => OpenUrl(Hltb.SearchUrl(g.OriginalName ?? g.Name)); look.Margin = new Thickness(0, 0, 0, 0);
            acts.Children.Add(look);
            sp.Children.Add(acts);
            hltbCard.Child = sp;
            MaybeLookUp(g);
        }
        // three boxes (hours: 12, 12.5, 12h 30m, 1:30), Save and Cancel; all empty = back to the site's times (or none)
        FrameworkElement HltbEditor(Game g)
        {
            var d = S.For(g.Id); var sp = new StackPanel();
            var grid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) };
            var boxes = new List<TextBox>();
            foreach (var c in new[] { Tuple.Create("Main story", d.HltbMain), Tuple.Create("Main + extras", d.HltbExtra), Tuple.Create("Completionist", d.HltbAll) })
            {
                var cs = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
                cs.Children.Add(new TextBlock { Text = c.Item1, FontSize = 11, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 0, 0, 4), TextTrimming = TextTrimming.CharacterEllipsis });
                var tb = new TextBox { Style = (Style)FindResource("Field"), Text = c.Item2 > 0 ? (c.Item2 / 60.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "", ToolTip = "Hours - 12, 12.5, 12h 30m or 12:30" };
                boxes.Add(tb); cs.Children.Add(tb); grid.Children.Add(cs);
            }
            sp.Children.Add(grid);
            var msg = MutedText("Hours, like 12 or 12.5. Leave all three empty to clear them.", 11.5); sp.Children.Add(msg);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var save = new Button { Content = "Save", Style = (Style)FindResource("Btn"), Padding = new Thickness(16, 5, 16, 5) };
            save.Click += (s, e) =>
            {
                var v = boxes.Select(b => Hltb.ParseHours(b.Text)).ToList();
                if (v.Any(x => x < 0)) { msg.Text = "That isn't a time Hub understands - try 12, 12.5 or 12h 30m."; msg.Foreground = B("#F0BE5A"); return; }
                d.HltbMain = v[0]; d.HltbExtra = v[1]; d.HltbAll = v[2]; S.Save(); hltbEditing = false; FillHltb(g);
                Status(v.All(x => x == 0) ? "Your times for " + g.Name + " are cleared." : "Saved your how-long-to-beat times for " + g.Name + ".");
            };
            var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("Ghost"), Margin = new Thickness(6, 0, 0, 0) };
            cancel.Click += (s, e) => { hltbEditing = false; FillHltb(g); };
            row.Children.Add(save); row.Children.Add(cancel); sp.Children.Add(row);
            return sp;
        }

        // ================================================================ sessions, day by day
        void FillPlaytime(Game g)
        {
            var d = S.For(g.Id); var today = (snapNow ?? DateTime.Now).Date;
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var pills = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var n in new[] { 30, 90 })
            {
                var days = n;
                var p = new ToggleButton { Content = new TextBlock { Text = n + " days" }, Style = (Style)FindResource("Pill"), Margin = new Thickness(4, 0, 0, 0), IsChecked = playDays == n, Padding = new Thickness(10, 3, 10, 4), FontSize = 11.5 };
                p.Click += (s, e) => { playDays = days; FillPlaytime(g); };
                pills.Children.Add(p);
            }
            DockPanel.SetDock(pills, Dock.Right); head.Children.Add(pills);
            var hl = Label11("PLAYTIME BY DAY"); hl.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(hl);
            sp.Children.Add(head);
            var per = new List<double>(); var dates = new List<DateTime>();
            for (int i = playDays - 1; i >= 0; i--) { var day = today.AddDays(-i); dates.Add(day); per.Add(d.MinutesOn(day)); }
            double sum = per.Sum(); int on = per.Count(x => x >= 1);
            string sumText;
            if (sum < 1) sumText = "Nothing in the last " + playDays + " days that Hub saw - it fills in as you play with Hub running.";
            else
            {
                int bi = per.IndexOf(per.Max());
                sumText = HubSettings.Duration(sum) + " in the last " + playDays + " days  ·  played on " + on + " day" + (on == 1 ? "" : "s") + "  ·  most on " + dates[bi].ToString("ddd d MMM") + " (" + HubSettings.Duration(per[bi]) + ")";
            }
            var st = MutedText(sumText, 11.5); st.Margin = new Thickness(0, 0, 0, 12); sp.Children.Add(st);
            if (sum >= 1) sp.Children.Add(DayBars(per, dates)); else st.Margin = new Thickness(0);   // nothing yet: only the line, no empty chart
            playCard.Child = sp;
        }
        // thin bars, one a day (today on the right); the dates under the first, the middle and the last
        FrameworkElement DayBars(List<double> per, List<DateTime> dates)
        {
            int n = per.Count; double max = Math.Max(per.Count > 0 ? per.Max() : 0, 30);
            var outer = new StackPanel();
            var chart = new Grid { Height = 74 };
            for (int i = 0; i < n; i++) chart.ColumnDefinitions.Add(new ColumnDefinition());
            var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fill.GradientStops.Add(new GradientStop(C("#FF9A45"), 0)); fill.GradientStops.Add(new GradientStop(C("#F05A8C"), 1));
            double gap = n > 45 ? 1 : 2;
            for (int i = 0; i < n; i++)
            {
                var h = per[i] < 1 ? 3 : Math.Max(6, per[i] / max * 70);
                var b = new Border { Height = h, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(n > 45 ? 1.5 : 3), Margin = new Thickness(gap, 0, gap, 0),
                    Background = per[i] < 1 ? (Brush)FindResource("PanelHi") : fill, ToolTip = dates[i].ToString("dddd d MMM") + ": " + (per[i] < 1 ? "not played" : HubSettings.Duration(per[i])) };
                Grid.SetColumn(b, i); chart.Children.Add(b);
            }
            outer.Children.Add(chart);
            var axis = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            Func<string, HorizontalAlignment, TextBlock> lab = (t, ha) => new TextBlock { Text = t, FontSize = 10.5, Foreground = (Brush)FindResource("Muted"), HorizontalAlignment = ha };
            if (n > 0)
            {
                axis.Children.Add(lab(dates[0].ToString("d MMM"), HorizontalAlignment.Left));
                axis.Children.Add(lab(dates[n / 2].ToString("d MMM"), HorizontalAlignment.Center));
                axis.Children.Add(lab("Today", HorizontalAlignment.Right));
            }
            outer.Children.Add(axis);
            return outer;
        }

        // ================================================================ Stats: your week in games (the last 7 days against the 7 before)
        FrameworkElement WeekCard()
        {
            var today = (snapNow ?? DateTime.Now).Date; var from = today.AddDays(-6); var prevFrom = today.AddDays(-13);
            Func<GameData, DateTime, DateTime, double> span = (gd, a, b) => { double t = 0; for (var x = a; x < b; x = x.AddDays(1)) t += gd.MinutesOn(x); return t; };
            var vis = games.Where(g => !S.For(g.Id).Hidden).ToList();
            var mine = vis.Select(g => Tuple.Create(g, span(S.For(g.Id), from, today.AddDays(1)))).Where(x => x.Item2 >= 1).OrderByDescending(x => x.Item2).ToList();
            double week = S.Games.Values.Sum(gd => span(gd, from, today.AddDays(1))), last = S.Games.Values.Sum(gd => span(gd, prevFrom, from));
            int daysOn = Enumerable.Range(0, 7).Count(i => S.Games.Values.Sum(gd => gd.MinutesOn(from.AddDays(i))) >= 1);
            var card = new Border { Background = B("#2A2333"), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 14, 18, 16), Margin = new Thickness(0, 0, 0, 18) };
            var g2 = new Grid(); g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) }); g2.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel { Margin = new Thickness(0, 0, 24, 0) };
            left.Children.Add(Label11("YOUR WEEK IN GAMES"));
            left.Children.Add(new TextBlock { Text = week < 1 ? "0 min" : HubSettings.Duration(week), FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) });
            var diff = week - last;
            string vs = last < 1 && week < 1 ? "Nothing last week either" : last < 1 ? "Nothing the week before" : Math.Abs(diff) < 1 ? "The same as the week before" :
                HubSettings.Duration(Math.Abs(diff)) + (diff > 0 ? " more" : " less") + " than the week before";
            left.Children.Add(new TextBlock { Text = vs, FontSize = 12, Foreground = diff > 0 && last >= 1 ? B("#6ED28C") : (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap });
            left.Children.Add(new TextBlock { Text = "Played on " + daysOn + " of the last 7 days", FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 4, 0, 0) });
            g2.Children.Add(left);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (mine.Count == 0) right.Children.Add(MutedText("No games this week that Hub saw. It counts while Hub is running.", 12));
            double mx = mine.Count > 0 ? mine[0].Item2 : 1;
            foreach (var x in mine.Take(3))
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 9), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = "Show " + x.Item1.Name };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
                row.Children.Add(new TextBlock { Text = x.Item1.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                var bar = Bar(x.Item2 / mx, 8); bar.Margin = new Thickness(8, 0, 8, 0); bar.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(bar, 1); row.Children.Add(bar);
                var t = new TextBlock { Text = HubSettings.Duration(x.Item2), Foreground = (Brush)FindResource("Muted"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(t, 2); row.Children.Add(t);
                var gg = x.Item1; row.MouseLeftButtonUp += (o, e) => { statsBtn.IsChecked = false; Select(gg); };
                right.Children.Add(row);
            }
            if (mine.Count > 3) right.Children.Add(MutedText("+ " + (mine.Count - 3) + " more", 11));
            Grid.SetColumn(right, 1); g2.Children.Add(right);
            card.Child = g2;
            return card;
        }
    }
}
