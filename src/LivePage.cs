// Hallow Hub v2.38 - live game info on a game's page and on the covers: players right now (and today's peak and a 30-day trend from
// Hub's own samples), the Steam review score, the game's server status, and its anti-cheat. Plus "Popular right now" in the sort and an
// Anti-cheat filter. Every lookup runs off the window's thread; each one has its own switch in Settings (Live game info).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace HallowHub
{
    public partial class HubWindow
    {
        Grid liveGrid; Border playersCard, reviewsCard, serversCard, acCard;   // v2.39: and friendsCard (FriendsPage.cs)
        readonly HashSet<string> liveBusy = new HashSet<string>();
        readonly Dictionary<string, List<AntiCheat.Found>> acCache = new Dictionary<string, List<AntiCheat.Found>>();
        bool liveNetForTests, liveSync;   // tests: ask the (stubbed) network from a snapshot run, and wait for each answer
        Func<bool> gamingOverride;         // tests: "a game is running" without asking Windows
        bool Gaming() { return gamingOverride != null ? gamingOverride() : GameOn(); }
        bool LiveCanAsk { get { return !Snap.On || liveNetForTests; } }

        static readonly string[] StateDots = { "ok", "#6ED28C", "minor", "#F0BE5A", "major", "#F05A5A", "maintenance", "#5AB4F0" };
        Brush StateBrush(string state) { int i = Array.IndexOf(StateDots, state); return i >= 0 && i % 2 == 0 ? BI(StateDots[i + 1]) : (Brush)FindResource("Muted"); }

        // ---- the page: players | reviews, then servers | anti-cheat (one column on a narrow page)
        FrameworkElement BuildLive()
        {
            GameSettingsWindow.AntiCheatOf = x => AcOf(x, true);
            liveGrid = new Grid { Margin = new Thickness(PadX, 22, PadX, -22) };   // the next card row brings its own 22 px
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition()); liveGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 5; i++) liveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Func<Border> card = () => new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 14, 18, 16) };
            playersCard = card(); reviewsCard = card(); serversCard = card(); acCard = card(); friendsCard = card();
            foreach (var c in new[] { playersCard, reviewsCard, serversCard, acCard, friendsCard }) liveGrid.Children.Add(c);
            liveGrid.SizeChanged += (s, e) => { if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1) LayoutLive(); };
            return liveGrid;
        }
        void LayoutLive()
        {
            if (liveGrid == null) return;
            bool wide = liveGrid.ActualWidth <= 0 || liveGrid.ActualWidth >= 700;
            var shown = new[] { playersCard, reviewsCard, serversCard, acCard, friendsCard }.Where(c => c.Visibility == Visibility.Visible).ToList();
            for (int i = 0; i < shown.Count; i++)
            {
                var c = shown[i];
                if (wide)
                {
                    int row = i / 2, colN = i % 2; bool alone = colN == 0 && i == shown.Count - 1;
                    Grid.SetRow(c, row); Grid.SetColumn(c, colN); Grid.SetColumnSpan(c, alone ? 2 : 1);
                    c.Margin = new Thickness(colN == 1 ? 6 : 0, 0, colN == 0 && !alone ? 6 : 0, 12);
                }
                else { Grid.SetRow(c, i); Grid.SetColumn(c, 0); Grid.SetColumnSpan(c, 2); c.Margin = new Thickness(0, 0, 0, 12); }
            }
        }

        void ShowLive(Game g)
        {
            if (liveGrid == null) return;
            if (g == null) { liveGrid.Visibility = Visibility.Collapsed; return; }
            var id = SteamAppId(g);
            FillPlayers(g, id); FillReviews(g, id); FillServers(g); FillAntiCheat(g); FillFriendsCard(g, id);
            liveGrid.Visibility = new[] { playersCard, reviewsCard, serversCard, acCard, friendsCard }.Any(c => c.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
            LayoutLive();
            if (!LiveCanAsk) return;
            if (S.PlayersOn && id != null && !PlayerCounts.Fresh(id)) Ask("players:" + id, () => PlayerCounts.Fetch(id) != null, () => RefreshCard(Main(g)));
            if (S.ReviewsOn && id != null && !SteamReviews.Fresh(id)) Ask("reviews:" + id, () => SteamReviews.Fetch(id) != null, null);
            if (S.ServersOn) foreach (var sv in ServicesOf(g)) if (!ServerStatus.Fresh(sv)) { var svc = sv; Ask("server:" + svc, () => ServerStatus.Check(svc) != null, null); }
        }
        // one lookup at a time per thing; the page refreshes when it's back (if that game is still open)
        // (an answer that didn't come isn't asked for again for 3 minutes - the page refreshing never loops)
        readonly Dictionary<string, DateTime> liveTried = new Dictionary<string, DateTime>();
        void Ask(string key, Func<bool> work, Action after)
        {
            lock (liveBusy)
            {
                DateTime t; if (liveBusy.Contains(key) || (liveTried.TryGetValue(key, out t) && (LiveNet.Now() - t).TotalMinutes < 3)) return;
                liveBusy.Add(key); liveTried[key] = LiveNet.Now();
            }
            Action done = () => { lock (liveBusy) liveBusy.Remove(key); if (after != null) after(); if (sel == null) return; if (key.StartsWith("players:")) ShowHero(); else ShowLive(sel); };
            if (liveSync) { try { work(); } catch { } done(); return; }
            new Thread(() => { try { work(); } catch { } Dispatcher.BeginInvoke(done); }) { IsBackground = true }.Start();
        }
        bool LiveBusy(string key) { lock (liveBusy) return liveBusy.Contains(key); }

        // ---------------------------------------------------------------- players
        void FillPlayers(Game g, string id)
        {
            playersCard.Visibility = S.PlayersOn ? Visibility.Visible : Visibility.Collapsed;
            if (!S.PlayersOn) return;
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var when = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(when, Dock.Right); head.Children.Add(when); head.Children.Add(Label11("PLAYERS"));
            sp.Children.Add(head);
            playersCard.Child = sp;
            if (id == null) { sp.Children.Add(MutedText("Player counts are only available for Steam games.", 12)); return; }
            var e = PlayerCounts.Of(id); var at = PlayerCounts.When(e);
            if (e == null || at == null)
            {
                sp.Children.Add(MutedText(LiveBusy("players:" + id) ? "Asking Steam..." : LiveNet.BackedOffUntil("api.steampowered.com") != null ? "Steam asked Hub to slow down - it asks again in a few minutes." : "Not known yet - Hub asks Steam when you open a game.", 12));
                return;
            }
            when.Text = HubSettings.Ago(at).ToLowerInvariant().Replace("just now", "just now");
            var big = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            big.Children.Add(new TextBlock { Text = LiveNet.Count(e.Now), FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom });
            big.Children.Add(new TextBlock { Text = "  playing now", FontSize = 14, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2, 0, 0, 4) });
            sp.Children.Add(big);
            var peak = PlayerCounts.TodayPeak(id);
            if (peak != null) sp.Children.Add(MutedText("Today's peak " + LiveNet.Count(peak.Value) + " (the highest Hub has seen today)", 11.5));
            if ((LiveNet.Now() - at.Value).TotalHours >= 1) { var old = MutedText("Couldn't reach Steam lately - this is the last count Hub got.", 11.5); old.Foreground = B("#F0BE5A"); old.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(old); }
            var trend = PlayerCounts.Trend(id); int days = trend.Count(x => x >= 0);
            var tl = Label11("LAST 30 DAYS"); tl.Margin = new Thickness(0, 14, 0, 6); sp.Children.Add(tl);
            sp.Children.Add(Sparkline(trend, 40));
            sp.Children.Add(MutedText(days < 2 ? "The trend fills in from Hub's own checks while it's open (one a day so far)." : "The daily average of Hub's own checks while it's open - " + days + " of 30 days so far.", 11));
        }
        // a slim line, one point a day; days without a sample are skipped
        FrameworkElement Sparkline(double[] pts, double h)
        {
            var host = new Grid { Height = h, Margin = new Thickness(0, 0, 0, 6), Background = Brushes.Transparent };
            var line = new Polyline { Stroke = BF("#F07820"), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            var area = new Polygon { Fill = new SolidColorBrush(Color.FromArgb(40, 0xF0, 0x78, 0x20)) };
            var baseLine = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Fill = (Brush)FindResource("PanelHi") };
            host.Children.Add(baseLine); host.Children.Add(area); host.Children.Add(line);
            Action draw = () =>
            {
                double w = host.ActualWidth > 0 ? host.ActualWidth : 300; var known = pts.Where(x => x >= 0).ToList();
                line.Points.Clear(); area.Points.Clear(); if (known.Count == 0) return;
                double max = known.Max(), min = known.Min(); if (max - min < 1) { max += 1; min = Math.Max(0, min - 1); }
                int nPts = pts.Length;
                for (int i = 0; i < nPts; i++)
                {
                    if (pts[i] < 0) continue;
                    var p = new Point(nPts == 1 ? w / 2 : i * (w - 4) / (nPts - 1) + 2, h - 3 - (pts[i] - min) / (max - min) * (h - 8));
                    line.Points.Add(p);
                }
                if (line.Points.Count == 1) line.Points.Add(new Point(line.Points[0].X + 0.1, line.Points[0].Y));
                area.Points.Add(new Point(line.Points[0].X, h)); foreach (var p in line.Points) area.Points.Add(p); area.Points.Add(new Point(line.Points[line.Points.Count - 1].X, h));
            };
            host.SizeChanged += (s, e) => draw(); draw();
            return host;
        }
        // the badge on a cover / the count in a list row: only a recent count (the last day)
        long? PlayersNow(Game g)
        {
            if (!S.PlayersOn) return null; var id = SteamAppId(g); if (id == null) return null;
            var e = PlayerCounts.Of(id); var at = PlayerCounts.When(e);
            return e != null && at != null && (LiveNet.Now() - at.Value).TotalHours < 24 ? e.Now : (long?)null;
        }
        FrameworkElement PlayersBadge(Game g)
        {
            if (!S.CardPlayers) return null; var n = PlayersNow(g); if (n == null) return null;
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Icons.Make("people-group", 10, BD("#D5D8DE")); ic.Margin = new Thickness(0, 0, 5, 0); ic.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(ic);
            sp.Children.Add(new TextBlock { Text = LiveNet.Short(n.Value), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = BD("#ECEEF1") });
            return new Border { Child = sp, CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(200, 0x0F, 0x11, 0x14)), ToolTip = LiveNet.Count(n.Value) + " playing now on Steam", Tag = "players" };
        }

        // ---------------------------------------------------------------- reviews
        void FillReviews(Game g, string id)
        {
            reviewsCard.Visibility = S.ReviewsOn && id != null ? Visibility.Visible : Visibility.Collapsed;
            if (reviewsCard.Visibility != Visibility.Visible) return;
            var sp = new StackPanel();
            sp.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { Label11("STEAM REVIEWS") } });
            reviewsCard.Child = sp;
            var r = SteamReviews.Of(id);
            if (r == null) { sp.Children.Add(MutedText(LiveBusy("reviews:" + id) ? "Asking Steam..." : "Not known yet - Hub asks Steam's store once a day.", 12)); return; }
            if (r.None) { sp.Children.Add(MutedText("No user reviews on Steam yet.", 12.5)); return; }
            var top = new WrapPanel { Margin = new Thickness(0, 0, 0, 2) };
            top.Children.Add(new TextBlock { Text = r.Desc, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = ReviewBrush(r.Pct, r.Total), VerticalAlignment = VerticalAlignment.Bottom });
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock { Text = r.Pct + "% of " + LiveNet.Count(r.Total) + " reviews are positive", FontSize = 12, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 2, 0, 8), TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(Bar(r.Pct / 100.0, 6));
            var rl = Label11("LAST 30 DAYS"); rl.Margin = new Thickness(0, 14, 0, 4); sp.Children.Add(rl);
            if (r.RecentTotal > 0)
            {
                var rec = new WrapPanel();
                rec.Children.Add(new TextBlock { Text = r.RecentDesc, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = ReviewBrush(r.RecentPct, r.RecentTotal) });
                rec.Children.Add(new TextBlock { Text = "  ·  " + r.RecentPct + "% of " + LiveNet.Count(r.RecentTotal), FontSize = 12, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Bottom });
                sp.Children.Add(rec);
            }
            else sp.Children.Add(MutedText("Too few reviews in the last 30 days for a recent score.", 11.5));
            DateTime at; var ago = DateTime.TryParse(r.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out at) ? HubSettings.Ago(at).ToLowerInvariant() : "";
            var foot = MutedText("From Steam's store, all languages - checked " + ago + ", once a day.", 11); foot.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(foot);
        }
        Brush ReviewBrush(int pct, long total) { return total < 10 ? (Brush)FindResource("Text") : pct >= 70 ? BI("#5AB4F0") : pct >= 40 ? BI("#F0BE5A") : BI("#F05A5A"); }

        // ---------------------------------------------------------------- servers
        // the services a game depends on: its store's (when it has a public status) and Discord when you have it
        List<string> ServicesOf(Game g)
        {
            var l = new List<string>(); string why;
            foreach (var c in new[] { PlayCopy(g) }.Concat(new[] { g }).Concat(g.Alts)) { var s = ServerStatus.ServiceFor(c, S.RiotRegion, out why); if (s != null && !l.Contains(s)) l.Add(s); }
            if (ServerStatus.DiscordInstalled()) l.Add("discord");
            return l;
        }
        void FillServers(Game g)
        {
            serversCard.Visibility = S.ServersOn ? Visibility.Visible : Visibility.Collapsed;
            if (!S.ServersOn) return;
            var sp = new StackPanel();
            sp.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { Label11("SERVERS") } });
            serversCard.Child = sp;
            string why; var main = ServerStatus.ServiceFor(PlayCopy(g), S.RiotRegion, out why);
            foreach (var sv in ServicesOf(g))
            {
                var st = ServerStatus.Cached(sv);
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var dot = new Ellipse { Width = 8, Height = 8, Fill = StateBrush(st == null ? "unknown" : st.State), Margin = new Thickness(0, 5, 10, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(dot, Dock.Left); row.Children.Add(dot);
                var page = ServerStatus.PageOf(sv);
                if (page != null)
                {
                    var open = new Button { Content = "Status page", Style = (Style)FindResource("Ghost"), Padding = new Thickness(8, 2, 8, 3), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Top, ToolTip = page };
                    open.Click += (s, e) => OpenUrl(page); DockPanel.SetDock(open, Dock.Right); row.Children.Add(open);
                }
                var t = new StackPanel();
                t.Children.Add(new TextBlock { Text = ServerStatus.NameOf(sv) + (sv == "discord" ? " (voice and chat)" : ""), FontSize = 12.5, FontWeight = FontWeights.SemiBold });
                t.Children.Add(new TextBlock { Text = st == null ? (LiveBusy("server:" + sv) ? "Checking..." : "Checked when you open a game or press Play") : st.Text + "  ·  " + HubSettings.Ago(st.At).ToLowerInvariant(),
                    FontSize = 11.5, Foreground = st != null && st.Bad ? StateBrush(st.State) : (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap });
                row.Children.Add(t);
                sp.Children.Add(row);
            }
            if (main == null && why != null) { var w = MutedText(why, 11.5); w.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(w); }
        }
        // before Play: a quick look (cached 5 minutes) - a problem shows in the bottom bar, the game still starts
        void CheckServersBeforePlay(Game g)
        {
            if (!S.ServersOn || g == null || !LiveCanAsk) return;
            string why; var sv = ServerStatus.ServiceFor(PlayCopy(g), S.RiotRegion, out why); if (sv == null) return;
            ServiceState st = null;
            Ask("server:" + sv, () => { st = ServerStatus.Check(sv); return st != null; }, () => { if (st != null && st.Bad) Status("Heads up: " + st.Name + " reports " + st.Text.ToLowerInvariant() + "."); });
        }

        // ---------------------------------------------------------------- anti-cheat (read from the folder's names, in the background)
        List<AntiCheat.Found> AcOf(Game g, bool wait)
        {
            if (g == null) return null; List<AntiCheat.Found> l;
            lock (acCache) if (acCache.TryGetValue(g.Id, out l)) return l;
            if (!wait) return null;
            if (g.NotInstalled) return new List<AntiCheat.Found>();   // v2.48: not remembered - it may be installed later
            l = AntiCheat.For(g); lock (acCache) acCache[g.Id] = l; return l;
        }
        bool KernelAc(Game g) { var l = AcOf(g, true); return l != null && l.Any(f => f.Kernel); }
        bool acScanning;
        // after a scan: every game's folder, one at a time, off the window's thread (snapshots: at once)
        void ScanAntiCheat()
        {
            if (!S.AntiCheatOn || acScanning) return;
            var todo = games.Where(x => !x.NotInstalled && AcOf(x, false) == null).ToList(); if (todo.Count == 0) return;
            if (Snap.On) { foreach (var g in todo) AcOf(g, true); return; }
            acScanning = true;
            new Thread(() =>
            {
                foreach (var g in todo) { try { var l = AntiCheat.For(g); lock (acCache) acCache[g.Id] = l; } catch { } }
                Dispatcher.BeginInvoke(new Action(() => { acScanning = false; if (sel != null) ShowLive(sel); if (S.FAntiCheat != "") RebuildGrid(); }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        void FillAntiCheat(Game g)
        {
            acCard.Visibility = S.AntiCheatOn && g.Source != "rom" ? Visibility.Visible : Visibility.Collapsed;
            if (acCard.Visibility != Visibility.Visible) return;
            var sp = new StackPanel();
            sp.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { Label11("ANTI-CHEAT") } });
            acCard.Child = sp;
            if (g.NotInstalled) { sp.Children.Add(MutedText("Not installed - Hub reads it from the game's folder once it's installed.", 12)); return; }   // v2.40
            var l = AcOf(g, Snap.On);
            if (l == null) { sp.Children.Add(MutedText("Looking in the game's folder...", 12)); ScanAntiCheat(); return; }
            if (l.Count == 0) sp.Children.Add(new TextBlock { Text = "None found", FontSize = 13, FontWeight = FontWeights.SemiBold });
            foreach (var f in l)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
                var ic = Icons.Make("shield-halved", 12, f.Kernel ? BI("#F0BE5A") : (Brush)FindResource("Muted")); ic.Margin = new Thickness(0, 0, 8, 0); ic.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(ic);
                row.Children.Add(new TextBlock { Text = f.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Found: " + f.Evidence });
                if (f.Kernel) row.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = (Brush)FindResource("PanelHi"), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = "kernel-level", FontSize = 11, Foreground = BI("#F0BE5A") }, ToolTip = "It runs a driver inside Windows itself (ring 0) while you play." });
                sp.Children.Add(row);
            }
            var note = MutedText(l.Any(f => f.Kernel) ? "Kernel-level anti-cheat runs a driver inside Windows while you play. Hub only reads the names of the game's files and its Steam install script - it never starts, stops or changes anti-cheat, and leaves the game's CPU priority alone." :
                (l.Count == 0 ? "Not in the game's files, its Steam install script or its Steam store page. A game can still have its own built in." : "From the game's files, its Steam install script and its Steam store page.") + " Nothing is started or changed.", 11);
            note.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(note);
        }
        // the Anti-cheat filter: any / kernel-level / none found (games not looked at yet don't match)
        bool PassesAc(Game g)
        {
            if (string.IsNullOrEmpty(S.FAntiCheat)) return true;
            var l = AcOf(g, false); if (l == null) return false;
            if (S.FAntiCheat == "any") return l.Count > 0;
            if (S.FAntiCheat == "kernel") return l.Any(f => f.Kernel);
            if (S.FAntiCheat == "none") return l.Count == 0;
            return true;
        }

        // ---------------------------------------------------------------- the sampler: every 15 minutes (30 while you play), the games in view
        DispatcherTimer liveTimer; DateTime liveLast = DateTime.MinValue; bool liveRunning;
        public const int LiveBatch = 30;
        void StartLive()
        {
            liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            liveTimer.Tick += (s, e) => { try { LiveTick(); } catch { } try { FlushSaleNote(); FlushReopenOffer(); TellFriends(); } catch { } };
            liveTimer.Start();
            Dispatcher.BeginInvoke(new Action(ScanAntiCheat), DispatcherPriority.ApplicationIdle);
        }
        // which games to ask about now: Steam games in view (not hidden), the open one first; with the window hidden only games you
        // played in the last 30 days or favorites. Never more than 30, never one asked in the last 10 minutes.
        public List<string> LiveCandidates(bool windowShown)
        {
            var l = new List<Game>(); if (sel != null) l.Add(sel);
            l.AddRange(PhoneGameList());   // v2.38.1: the phone widget's games, so their last 24 hours fill in
            if (windowShown) l.AddRange(Visible());
            else l.AddRange(games.Where(x => S.For(x.Id).Favorite || (LastOf(x) != null && (DateTime.UtcNow - LastOf(x).Value).TotalDays <= 30)));
            return l.Where(x => !S.For(x.Id).Hidden).Select(SteamAppId).Where(id => id != null && !PlayerCounts.Fresh(id)).Distinct().Take(LiveBatch).ToList();
        }
        void LiveTick()
        {
            WritePhonePlayers();   // v2.38.1: phone-players.json for Hallow Remote (only written when it changed)
            if (!S.PlayersOn || liveRunning || !LiveCanAsk) return;
            if ((DateTime.Now - liveLast).TotalMinutes < (Gaming() ? 30 : 15)) return;
            if (LiveNet.BackedOffUntil("api.steampowered.com") != null) return;
            var ids = LiveCandidates(IsVisible && WindowState != WindowState.Minimized); liveLast = DateTime.Now;
            if (ids.Count == 0) return;
            liveRunning = true;
            new Thread(() =>
            {
                foreach (var id in ids)
                {
                    if (LiveNet.BackedOffUntil("api.steampowered.com") != null) break;   // Steam said slow down: stop this round
                    try { PlayerCounts.Fetch(id); } catch { }
                    Thread.Sleep(1500);
                }
                PlayerCounts.SaveNow();
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    liveRunning = false;
                    WritePhonePlayers();   // v2.38.1
                    foreach (var g in games.Where(x => ids.Contains(SteamAppId(x) ?? ""))) RefreshCard(g);
                    if (sel != null) ShowLive(sel);
                }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
    }
}
