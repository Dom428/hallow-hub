// Hallow Hub v2.39 - the Friends tab (who's playing what, who's online, and each friend's last two weeks), the Friends card on a game's
// page, the "Friends playing" sort, Settings > Friends (your Steam key - typed by you, kept encrypted) and the optional note when a
// friend starts a game (held while you play). The data and every request are in Friends.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace HallowHub
{
    public partial class HubWindow
    {
        Button friendsBtn, friendsRefresh; Grid friendsSearchBox; Border friendsPanel, friendsCard; StackPanel friendsBody; TextBox friendsSearch; string friendOpen;
        DispatcherTimer friendsTimer; bool friendsWorking; DateTime friendsListAt = DateTime.MinValue, friendsStatusAt = DateTime.MinValue, friendsRecentAt = DateTime.MinValue;
        readonly HashSet<string> recentAsking = new HashSet<string>();
        public readonly List<string> friendNotes = new List<string>();   // tests: the notes that would have shown
        bool friendsSync;                                                // tests: do the work at once, on this thread
        Func<string> mySteamIdForTests;

        // ---------------------------------------------------------------- your Steam account (the one signed in on this PC, else Settings)
        string MySteamId()
        {
            if (mySteamIdForTests != null) return mySteamIdForTests();
            try { var a = SteamAccounts.Current(SteamAccounts.List()); if (a != null && Friends.IsSteamId(a.SteamId64)) return a.SteamId64; } catch { }
            var p = (S.SteamProfile ?? "").Trim();
            var m = System.Text.RegularExpressions.Regex.Match(p, @"(?:^|/profiles/)(7656119\d{10})(?:/|$)");
            if (m.Success) return m.Groups[1].Value;
            if (p.Length == 0 || Snap.On) return null;
            string err; return Wishlist.SteamId(p, out err);   // a /id/<name> link: looked up on your public profile (off the window's thread)
        }

        // ---------------------------------------------------------------- the tab
        Button BuildFriendsButton()
        {
            friendsBtn = new Button { Content = "FRIENDS", Style = (Style)FindResource("Rail"), ToolTip = "Your Steam friends: who's playing what" };
            friendsBtn.Click += (s, e) => OpenFriends();
            UpdateFriendsButton();
            return friendsBtn;
        }
        void UpdateFriendsButton()
        {
            if (friendsBtn == null) return;
            friendsBtn.Visibility = S.FriendsOn ? Visibility.Visible : Visibility.Collapsed;
            int n = S.FriendsOn && SteamKey.Have ? Friends.PlayingCount() : 0;
            friendsBtn.Content = n > 0 ? "FRIENDS · " + n : "FRIENDS";
            friendsBtn.ToolTip = n > 0 ? n + (n == 1 ? " friend is" : " friends are") + " playing right now" : "Your Steam friends: who's playing what";
        }
        void OpenFriends()
        {
            statsBtn.IsChecked = false; storageBtn.IsChecked = false; gearBtn.IsChecked = false; if (familyBtn != null) familyBtn.IsChecked = false;
            newsPanel.Visibility = Visibility.Collapsed; aboutPanel.Visibility = Visibility.Collapsed; wishPanel.Visibility = Visibility.Collapsed;
            friendsPanel.Visibility = Visibility.Visible; FillFriends();
            if (SteamKey.Have && (DateTime.Now - friendsStatusAt).TotalSeconds > 20) FriendsWork(true);
        }

        Border BuildFriendsPage()
        {
            var b = new Border { Width = 820, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
            var dp = new DockPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var refresh = friendsRefresh = new Button { Content = "Refresh", Style = (Style)FindResource("Btn"), Margin = new Thickness(8, 0, 0, 0), ToolTip = "Ask Steam now" };
            refresh.Click += (s, e) => { friendsStatusAt = DateTime.MinValue; FriendsWork(true); };
            DockPanel.SetDock(refresh, Dock.Right); head.Children.Add(refresh);
            var sb = friendsSearchBox = new Grid { Width = 220, Height = 32, Margin = new Thickness(12, 0, 0, 0) };
            friendsSearch = new TextBox { Style = (Style)FindResource("Search") };
            var hint = new TextBlock { Text = "Find a friend", Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(35, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, FontSize = 12.5 };
            var si = Icons.Make("magnifying-glass", 13, (Brush)FindResource("Muted")); si.HorizontalAlignment = HorizontalAlignment.Left; si.Margin = new Thickness(13, 0, 0, 0); si.IsHitTestVisible = false;
            friendsSearch.TextChanged += (s, e) => { hint.Visibility = friendsSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; FillFriends(); };
            sb.Children.Add(friendsSearch); sb.Children.Add(si); sb.Children.Add(hint);
            DockPanel.SetDock(sb, Dock.Right); head.Children.Add(sb);
            head.Children.Add(new TextBlock { Text = "Friends", FontWeight = FontWeights.Bold, FontSize = 20, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(head, Dock.Top); dp.Children.Add(head);
            friendsBody = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            dp.Children.Add(new ScrollViewer { Content = friendsBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            b.Child = dp; return b;
        }

        // ---------------------------------------------------------------- the page
        void FillFriends()
        {
            if (friendsBody == null) return;
            friendsBody.Children.Clear();
            friendsRefresh.Visibility = friendsSearchBox.Visibility = SteamKey.Have ? Visibility.Visible : Visibility.Collapsed;   // nothing to refresh or find before the key
            if (!SteamKey.Have) { friendsBody.Children.Add(FriendsSetup(true)); return; }
            var c = Friends.Data; var all = Friends.All();
            var q = friendsSearch == null ? "" : friendsSearch.Text.Trim();
            var shown = q.Length == 0 ? all : all.Where(f => f.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || Friends.GameName(f.GameId, f.GameName).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 && f.Playing).ToList();
            var playing = shown.Where(f => f.Playing).OrderBy(f => Friends.GameName(f.GameId, f.GameName), StringComparer.CurrentCultureIgnoreCase).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var online = shown.Where(f => !f.Playing && f.Online && !f.Away).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var away = shown.Where(f => !f.Playing && f.Away).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var offline = shown.Where(f => !f.Online).OrderByDescending(f => f.LastOff).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            // one line: how many, and when Steam was last asked
            var at = Friends.When(c.StatusAt);
            var line = all.Count == 0 ? (friendsWorking ? "Asking Steam for your friends..." : "") :
                all.Count(f => f.Playing) + " playing · " + all.Count(f => f.Online) + " online · " + all.Count + " friends" + (at == null ? "" : " · updated " + HubSettings.Ago(at.Value.ToUniversalTime()).ToLowerInvariant());
            if (line.Length > 0) { var t = MutedText(line, 12); t.Margin = new Thickness(2, 0, 0, 12); friendsBody.Children.Add(t); }
            var problem = c.Problem;
            if (!string.IsNullOrEmpty(problem)) friendsBody.Children.Add(Notice(problem, all.Count == 0));
            if (all.Count == 0)
            {
                if (string.IsNullOrEmpty(problem) && !friendsWorking) friendsBody.Children.Add(MutedText("No friends yet - or Steam hasn't answered. Press Refresh to ask again.", 12.5));
                return;
            }
            Action<string, List<Friend>> group = (title, l) =>
            {
                if (l.Count == 0) return;
                var lb = Label11(title + "  " + l.Count); lb.Margin = new Thickness(2, 10, 0, 8); friendsBody.Children.Add(lb);
                var card = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(4) };
                var sp = new StackPanel(); foreach (var f in l) sp.Children.Add(FriendRow(f)); card.Child = sp; friendsBody.Children.Add(card);
            };
            group("PLAYING", playing); group("ONLINE", online); group("AWAY", away);
            if (offline.Count > 0)
            {
                bool open = S.FriendsOfflineOpen || q.Length > 0;
                var tg = new Button { Style = (Style)FindResource("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(2, 2, 8, 2), Margin = new Thickness(0, 10, 0, 6), Cursor = Cursors.Hand };
                var th = new StackPanel { Orientation = Orientation.Horizontal };
                var ch = Icons.Make(open ? "chevron-down" : "chevron-right", 10, (Brush)FindResource("Muted")); ch.Margin = new Thickness(0, 0, 8, 0); th.Children.Add(ch);
                th.Children.Add(Label11("OFFLINE  " + offline.Count)); tg.Content = th;
                tg.Click += (s, e) => { S.FriendsOfflineOpen = !S.FriendsOfflineOpen; S.Save(); FillFriends(); };
                friendsBody.Children.Add(tg);
                if (open)
                {
                    var card = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(4) };
                    var sp = new StackPanel(); foreach (var f in offline.Take(300)) sp.Children.Add(FriendRow(f)); card.Child = sp; friendsBody.Children.Add(card);
                }
            }
            if (shown.Count == 0) friendsBody.Children.Add(MutedText("No friend called \"" + q + "\".", 12.5));
            var foot = MutedText("From Steam, with your own key - Hub asks every minute while it's open (less often while you play). A friend with a private profile shows only their name and picture.", 11);
            foot.Margin = new Thickness(2, 16, 0, 8); friendsBody.Children.Add(foot);
        }
        FrameworkElement Notice(string text, bool strong)
        {
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = strong ? B("#F0BE5A") : (Brush)FindResource("Muted") };
            return new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 12), Child = t };
        }

        static readonly string[] AvatarHues = { "#7A5AF0", "#F07820", "#3FA7D6", "#6ED28C", "#E0607E", "#C9A227", "#4BB3A6", "#A06CD5" };
        FrameworkElement Avatar(Friend f, double size)
        {
            var g = new Grid { Width = size, Height = size };
            var file = Friends.AvatarFile(f);
            if (file != null && File.Exists(file))
            {
                try
                {
                    var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = (int)(size * 2); bi.UriSource = new Uri(file); bi.EndInit(); bi.Freeze();
                    g.Children.Add(new Ellipse { Fill = new ImageBrush(bi) { Stretch = Stretch.UniformToFill } });
                }
                catch { file = null; }
            }
            if (file == null || !File.Exists(file))
            {
                int h = 0; foreach (var ch in f.Id) h = (h * 31 + ch) & 0x7FFFFFFF;
                g.Children.Add(new Ellipse { Fill = BI(AvatarHues[h % AvatarHues.Length]) });
                var nm = (f.Name ?? "").Trim();
                g.Children.Add(new TextBlock { Text = nm.Length > 0 ? char.ToUpper(nm[0]).ToString() : "?", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = size * 0.42, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            }
            // the status dot
            var dot = new Ellipse { Width = size * 0.3, Height = size * 0.3, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Stroke = (Brush)FindResource("Panel"), StrokeThickness = 2,
                Fill = f.Playing ? BI("#6ED28C") : f.Away ? BI("#F0BE5A") : f.Online ? BI("#5AB4F0") : (Brush)FindResource("Muted") };
            g.Children.Add(dot);
            return g;
        }
        static string StateWord(Friend f)
        {
            if (!f.Public && !f.Online) return "Private profile";
            switch (f.State) { case 2: return "Busy"; case 3: return "Away"; case 4: return "Snooze"; case 5: return "Looking to trade"; case 6: return "Looking to play"; }
            return f.Online ? "Online" : "Offline";
        }
        string StatusLine(Friend f)
        {
            if (f.Playing)
            {
                var since = Friends.When(f.PlayingSince);
                var mins = since == null ? -1 : (int)(LiveNet.Now() - since.Value).TotalMinutes;
                return "Playing " + Friends.GameName(f.GameId, f.GameName) + (mins >= 1 ? " · for " + HubSettings.Duration(mins) : "");
            }
            if (f.Online) return StateWord(f);
            if (!f.Public) return "Private profile";
            return f.LastOff > 0 ? "Last online " + HubSettings.Ago(DateTimeOffset.FromUnixTimeSeconds(f.LastOff).UtcDateTime).ToLowerInvariant() : "Offline";
        }
        Game LibraryGame(string appid) { return string.IsNullOrEmpty(appid) ? null : games.FirstOrDefault(g => SteamAppId(g) == appid); }
        void OpenLibraryGame(Game g) { if (g == null) return; ShowLibrary(); Select(g); }

        Button SmallIcon(string label, string tip, Action act)
        {
            var b = new Button { Content = label, Tag = "icon", Width = 30, Height = 28, Padding = new Thickness(0), Style = (Style)FindResource("Ghost"), ToolTip = tip, Margin = new Thickness(2, 0, 0, 0) };
            b.Click += (s, e) => { e.Handled = true; act(); };
            return b;
        }

        FrameworkElement FriendRow(Friend f)
        {
            var outer = new StackPanel();
            var row = new Border { Padding = new Thickness(10, 7, 8, 7), CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            bool open = friendOpen == f.Id;
            if (open) row.Background = (Brush)FindResource("PanelHi");
            row.MouseEnter += (s, e) => row.Background = (Brush)FindResource("PanelHi");
            row.MouseLeave += (s, e) => { if (friendOpen != f.Id) row.Background = Brushes.Transparent; };
            var id = f.Id;
            row.MouseLeftButtonUp += (s, e) => { friendOpen = friendOpen == id ? null : id; FillFriends(); if (friendOpen == id) AskRecent(id, true); };
            var dp = new DockPanel();
            // right: Join (when Steam says there's a lobby), Message, Profile, the star
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (f.Playing && f.Lobby.Length > 0 && f.GameId.Length > 0)
            {
                var join = new Button { Content = "Join", Style = (Style)FindResource("Btn"), Padding = new Thickness(12, 3, 12, 4), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Join " + f.Name + "'s game in Steam" };
                var gid = f.GameId; var lob = f.Lobby; join.Click += (s, e) => { e.Handled = true; OpenUrl("steam://joinlobby/" + gid + "/" + lob + "/" + id); };
                right.Children.Add(join);
            }
            right.Children.Add(SmallIcon("Message", "Message " + f.Name + " in Steam", () => OpenUrl("steam://friends/message/" + id)));
            right.Children.Add(SmallIcon("Profile", "Open " + f.Name + "'s Steam profile", () => OpenUrl("steam://url/SteamIDPage/" + id)));
            bool starred = S.StarredFriends.Contains(id);
            var star = new Button { Content = starred ? "Starred" : "Star", Tag = "icon", Width = 30, Height = 28, Padding = new Thickness(0), Style = (Style)FindResource("Ghost"), Margin = new Thickness(2, 0, 0, 0),
                ToolTip = starred ? "Starred - first in lists, and in \"Starred friends\" notes. Click to unstar" : "Star " + f.Name + " (first in lists, and for \"Starred friends\" notes)" };
            star.Content = starred ? "Favorite on" : "Favorite"; star.Foreground = starred ? BI("#F0BE5A") : (Brush)FindResource("Muted");
            star.Click += (s, e) => { e.Handled = true; if (S.StarredFriends.Contains(id)) S.StarredFriends.Remove(id); else S.StarredFriends.Add(id); S.Save(); FillFriends(); };
            right.Children.Add(star);
            DockPanel.SetDock(right, Dock.Right); dp.Children.Add(right);
            var av = Avatar(f, 36); ((FrameworkElement)av).Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(av, Dock.Left); dp.Children.Add(av);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = f.Name.Length > 0 ? f.Name : "Steam friend", FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var st = new TextBlock { Text = StatusLine(f), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0),
                Foreground = f.Playing ? B("#6ED28C") : f.Away ? B("#F0BE5A") : f.Online ? B("#5AB4F0") : (Brush)FindResource("Muted") };
            var lg = f.Playing ? LibraryGame(f.GameId) : null;
            if (lg != null) { st.Cursor = Cursors.Hand; st.ToolTip = "Open " + lg.Name + " in Hub"; st.TextDecorations = TextDecorations.Underline; st.MouseLeftButtonUp += (s, e) => { e.Handled = true; OpenLibraryGame(lg); }; }
            text.Children.Add(st);
            dp.Children.Add(text);
            row.Child = dp; outer.Children.Add(row);
            if (open) outer.Children.Add(FriendDetail(f));
            return outer;
        }

        // a friend opened: their last two weeks
        FrameworkElement FriendDetail(Friend f)
        {
            var sp = new StackPanel { Margin = new Thickness(58, 4, 12, 12) };
            var lb = Label11("LAST 2 WEEKS"); lb.Margin = new Thickness(0, 2, 0, 8); sp.Children.Add(lb);
            bool asking; lock (recentAsking) asking = recentAsking.Contains(f.Id);
            if (!f.Public) { sp.Children.Add(MutedText("Their Steam profile is private, so Steam doesn't share what they play.", 12)); return sp; }
            if (f.Recent == null) { sp.Children.Add(MutedText(asking ? "Asking Steam..." : "Not known yet.", 12)); return sp; }
            if (f.RecentPrivate) { sp.Children.Add(MutedText("Their game details are private on Steam.", 12)); return sp; }
            if (f.Recent.Count == 0) { sp.Children.Add(MutedText("Nothing in the last two weeks.", 12)); return sp; }
            foreach (var r in f.Recent.Take(10))
            {
                var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var lg = LibraryGame(r.AppId); var appid = r.AppId;
                var btn = new Button { Content = lg != null ? "Open" : "Store page", Style = (Style)FindResource("Btn"), Padding = new Thickness(10, 2, 10, 3), Margin = new Thickness(10, 0, 0, 0), ToolTip = lg != null ? "Open it in Hub - it's in your library" : "Open it in the Steam store" };
                btn.Click += (s, e) => { if (lg != null) OpenLibraryGame(lg); else OpenUrl("steam://store/" + appid); };
                DockPanel.SetDock(btn, Dock.Right); dp.Children.Add(btn);
                var hrs = new TextBlock { Text = Hours(r.Min2W) + " in 2 weeks" + (r.MinTotal > 0 ? " · " + Hours(r.MinTotal) + " total" : ""), Foreground = (Brush)FindResource("Muted"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
                DockPanel.SetDock(hrs, Dock.Right); dp.Children.Add(hrs);
                var nm = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                nm.Children.Add(new TextBlock { Text = Friends.GameName(r.AppId, r.Name), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
                if (lg != null) nm.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = (Brush)FindResource("PanelHi"), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(8, 0, 0, 0), Child = new TextBlock { Text = "In your library", FontSize = 10.5, Foreground = (Brush)FindResource("Muted") } });
                dp.Children.Add(nm);
                sp.Children.Add(dp);
            }
            var at = Friends.When(f.RecentAt);
            if (at != null) { var t = MutedText("From Steam, " + HubSettings.Ago(at.Value.ToUniversalTime()).ToLowerInvariant() + ".", 11); t.Margin = new Thickness(0, 4, 0, 0); sp.Children.Add(t); }
            return sp;
        }
        static string Hours(int minutes)
        {
            if (minutes < 60) return minutes + " min";
            var h = minutes / 60.0; return (h < 10 ? h.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture) : Math.Round(h).ToString("0", System.Globalization.CultureInfo.CurrentCulture)) + " h";
        }

        // ---------------------------------------------------------------- setting up: your own key (Friends page and Settings)
        FrameworkElement FriendsSetup(bool page)
        {
            var sp = new StackPanel();
            if (page)
            {
                sp.Children.Add(new TextBlock { Text = "See what your Steam friends are playing", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
                sp.Children.Add(MutedText("Steam shares your friends' status only with a Steam Web API key. It's free and takes a minute - you make it on Steam's own page, under your account.", 12.5));
            }
            var steps = new StackPanel { Margin = new Thickness(0, page ? 14 : 4, 0, 0) };
            Action<string, string> step = (n, t) =>
            {
                var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var num = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = (Brush)FindResource("PanelHi"), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock { Text = n, FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                DockPanel.SetDock(num, Dock.Left); dp.Children.Add(num);
                dp.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center });
                steps.Children.Add(dp);
            };
            step("1", "Open Steam's key page and sign in there if it asks.");
            step("2", "For \"Domain Name\" type anything, like hallow.local, tick the agreement and press Register.");
            step("3", "Copy the key it shows and paste it below.");
            sp.Children.Add(steps);
            var open = new Button { Content = "Open Steam's key page", Style = (Style)FindResource("Btn"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(32, 0, 0, 12) };
            open.Click += (s, e) => OpenUrl(Friends.ApiKeyPage);
            sp.Children.Add(open);
            var row = new DockPanel { Margin = new Thickness(32, 0, 0, 6) };
            var box = new PasswordBox { Height = 32, Padding = new Thickness(10, 6, 10, 6), MaxLength = 64, ToolTip = "Your Steam Web API key - 32 letters and numbers", VerticalContentAlignment = VerticalAlignment.Center,
                Background = (Brush)FindResource("PanelHi"), Foreground = (Brush)FindResource("Text"), BorderThickness = new Thickness(0) };
            var save = new Button { Content = "Save key", Style = (Style)FindResource("Accent"), Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(14, 5, 14, 6) };
            var msg = MutedText("", 12); msg.Margin = new Thickness(32, 2, 0, 0);
            Action go = () =>
            {
                var k = SteamKey.Clean(box.Password);
                if (k == null) { msg.Text = "That doesn't look like a Steam key - it's 32 letters and numbers."; msg.Foreground = B("#F0BE5A"); return; }
                box.Clear();
                if (!SteamKey.Save(k)) { msg.Text = "Hub couldn't save the key - try again."; msg.Foreground = B("#F0BE5A"); return; }
                if (!S.FriendsOn && !S.OwnedOn) { S.FriendsOn = true; S.Save(); }
                Friends.Forget(); friendsListAt = friendsStatusAt = DateTime.MinValue;
                UpdateFriendsButton(); Status("Steam key saved - asking Steam...");
                OwnedWork(true);   // v2.40
                if (friendsPanel != null && friendsPanel.Visibility == Visibility.Visible) FillFriends();
                FriendsWork(true); RebuildFriendsSettings();
            };
            save.Click += (s, e) => go();
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) go(); };
            var keyHint = new TextBlock { Text = "Paste your key here", Foreground = (Brush)FindResource("Muted"), FontSize = 12.5, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            box.PasswordChanged += (s, e) => keyHint.Visibility = box.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var boxGrid = new Grid(); boxGrid.Children.Add(box); boxGrid.Children.Add(keyHint);
            DockPanel.SetDock(save, Dock.Right); row.Children.Add(save); row.Children.Add(boxGrid);
            sp.Children.Add(row); sp.Children.Add(msg);
            var note = MutedText("Hub keeps the key encrypted on this PC, for your Windows account only, and sends it only to Steam. Your friends list has to be public on Steam (Edit Profile > Privacy Settings > Friends List).", 11);
            note.Margin = new Thickness(32, 8, 0, 0); sp.Children.Add(note);
            if (!page) return sp;
            return new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 22, 18), Child = sp };
        }

        // ---------------------------------------------------------------- Settings > Friends
        StackPanel friendsSetBox;
        void AddFriendsSettings(StackPanel rows)
        {
            friendsSetBox = new StackPanel(); rows.Children.Add(friendsSetBox);
            RebuildFriendsSettings();
        }
        void RebuildFriendsSettings()
        {
            if (friendsSetBox == null) return;
            var rows = friendsSetBox; rows.Children.Clear();
            var on = SetSwitch("Steam friends", "A Friends tab with who's playing what, and your friends on each game's page. Uses your own Steam key.", S.FriendsOn);
            on.Click += (s, e) =>
            {
                S.FriendsOn = on.IsChecked == true; S.Save(); UpdateFriendsButton(); RebuildFriendsSettings();
                if (!S.FriendsOn && friendsPanel != null) friendsPanel.Visibility = Visibility.Collapsed;
                if (S.FriendsOn && SteamKey.Have) FriendsWork(true);
                if (sel != null) ShowLive(sel);
            };
            rows.Children.Add(on);
            if (S.FriendsOn)   // v2.41
            {
                var pop = SetSwitch("Popular with your friends", "A row in the library with the games your friends played most in the last 2 weeks.", S.FriendsPopular);
                pop.Click += (s, e) => { S.FriendsPopular = pop.IsChecked == true; S.Save(); RebuildGrid(); };
                rows.Children.Add(pop);
            }
            // v2.40: your whole Steam library
            var mineOn = SetSwitch("Games you haven't installed", "Every game you own on Steam in the library - under Not installed, and in a search - with Install (Steam downloads it). Uses your own Steam key.", S.OwnedOn);
            mineOn.Click += (s, e) =>
            {
                S.OwnedOn = mineOn.IsChecked == true; S.Save(); RebuildFriendsSettings();
                if (!S.OwnedOn && sel != null && sel.NotInstalled) sel = null;
                RebuildOwned(); RebuildChips(); RebuildGrid(); if (sel == null) { sel = Sorted(games.Where(x => !S.For(x.Id).Hidden)).FirstOrDefault(); ShowHero(); }
                if (S.OwnedOn && SteamKey.Have) OwnedWork(Owned.Of(MySteamId()).Count == 0);
            };
            rows.Children.Add(mineOn);
            if (!S.FriendsOn && !S.OwnedOn) return;
            var key = SteamKey.Get();
            if (key == null)
            {
                var b = new Border { Padding = new Thickness(12, 6, 12, 10), Child = FriendsSetup(false) }; rows.Children.Add(b);
            }
            else
            {
                var right = new StackPanel { Orientation = Orientation.Horizontal };
                var change = new Button { Content = "Change", Style = (Style)FindResource("Btn"), Padding = new Thickness(10, 4, 10, 4) };
                change.Click += (s, e) => { SteamKey.Remove(); Friends.Forget(); UpdateFriendsButton(); RebuildFriendsSettings(); if (sel != null) ShowLive(sel); };
                var remove = new Button { Content = "Remove", Style = (Style)FindResource("Btn"), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Delete the key from this PC (and what Hub kept about your friends)" };
                remove.Click += (s, e) => { SteamKey.Remove(); Friends.Forget(); Owned.Forget(); FriendGames.Forget(); S.FriendsOn = false; S.OwnedOn = false; S.Save(); if (sel != null && sel.NotInstalled) sel = null; RebuildOwned(); RebuildChips(); RebuildGrid(); if (sel == null) { sel = Sorted(games.Where(x => !S.For(x.Id).Hidden)).FirstOrDefault(); ShowHero(); } UpdateFriendsButton(); if (friendsPanel != null) friendsPanel.Visibility = Visibility.Collapsed; RebuildFriendsSettings(); if (sel != null) ShowLive(sel); Status("Steam key removed from this PC."); };
                right.Children.Add(change); right.Children.Add(remove);
                var n = Friends.All().Count; var p = S.FriendsOn ? Friends.Data.Problem : ""; var op = S.OwnedOn ? Owned.Data.Problem : "";
                var bits = new List<string>();
                if (S.FriendsOn) bits.Add(!string.IsNullOrEmpty(p) ? p : n > 0 ? n + (n == 1 ? " friend." : " friends.") : "Asking Steam for your friends...");
                if (S.OwnedOn) { var mine = Owned.Of(MySteamId()).Count; bits.Add(!string.IsNullOrEmpty(op) ? op : Owned.At() == null ? "Asking Steam for your games..." : mine + (mine == 1 ? " game" : " games") + " on Steam, " + owned.Count + " not installed."); }
                SettingRow(rows, "Steam key", "Saved, encrypted for your Windows account (" + SteamKey.Masked(key) + "). " + string.Join(" ", bits), right);
            }
            if (S.OwnedOn && key != null)
            {
                var inSearch = SetSwitch("Search finds them too", "A search on All shows the games you haven't installed after yours - to check whether you own something.", S.OwnedInSearch);
                inSearch.Click += (s, e) => { S.OwnedInSearch = inSearch.IsChecked == true; S.Save(); RebuildGrid(); };
                rows.Children.Add(inSearch);
                var refresh = new Button { Content = "Refresh", Style = (Style)FindResource("Btn"), Padding = new Thickness(10, 4, 10, 4) };
                refresh.Click += (s, e) => OwnedWork(true);
                var at = Owned.At();
                SettingRow(rows, "Your games", (at == null ? "Not asked yet." : "Asked Steam " + LowerFirst(HubSettings.Ago(at.Value)) + " - again every 12 hours.") + " Once a game is installed it shows with your others.", refresh);
            }
            if (!S.FriendsOn) { AddSteamAccountLine(rows); return; }
            var alerts = new ComboBox { Style = (Style)FindResource("Combo"), Width = 180 };
            foreach (var o in new[] { Tuple.Create("off", "Off"), Tuple.Create("starred", "Starred friends"), Tuple.Create("all", "All friends") })
            { var it = new ComboBoxItem { Content = o.Item2, Tag = o.Item1 }; alerts.Items.Add(it); if (S.FriendAlerts == o.Item1) alerts.SelectedItem = it; }
            if (alerts.SelectedItem == null) alerts.SelectedIndex = 0;
            alerts.SelectionChanged += (s, e) => { var it = alerts.SelectedItem as ComboBoxItem; if (it != null) { S.FriendAlerts = (string)it.Tag; S.Save(); } };
            SettingRow(rows, "Tell me when a friend starts a game", "A quiet note from Hub's icon. Held while you play, and dropped if they've already stopped. Star friends on the Friends tab.", alerts);
            AddSteamAccountLine(rows);
        }
        static string LowerFirst(string t) { return string.IsNullOrEmpty(t) ? "" : char.ToLowerInvariant(t[0]) + t.Substring(1); }
        void AddSteamAccountLine(StackPanel rows)
        {
            var acct = SteamAccounts.Available ? SteamAccounts.Current(SteamAccounts.List()) : null;
            var who = MutedText(acct != null ? "Your Steam account: " + acct.Persona + " (signed in to Steam on this PC)." : "Hub uses the Steam account signed in on this PC - or the profile you typed in Settings > Sales.", 11);
            who.Margin = new Thickness(12, 2, 12, 10); rows.Children.Add(who);
        }

        // ---------------------------------------------------------------- the game page's Friends card
        void FillFriendsCard(Game g, string id)
        {
            if (friendsCard == null) return;
            bool show = S.FriendsOn && SteamKey.Have && id != null;
            friendsCard.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            var sp = new StackPanel();
            sp.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { Label11("FRIENDS") } });
            friendsCard.Child = sp;
            if (Friends.All().Count == 0) { sp.Children.Add(MutedText(!string.IsNullOrEmpty(Friends.Data.Problem) ? Friends.Data.Problem : "Asking Steam for your friends...", 12)); return; }
            var now = Friends.PlayingNow(id); var rec = Friends.PlayedRecently(id).Where(t => !now.Any(f => f.Id == t.Item1.Id)).ToList();
            if (compareFor != id) { compareWith = null; compareFor = null; }   // v2.41: Compare belongs to one game
            Action<Friend, string, Brush> person = (f, line, col) =>
            {
                var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = "Open " + f.Name + " on the Friends tab" };
                var fid = f.Id; dp.MouseLeftButtonUp += (s, e) => { friendOpen = fid; OpenFriends(); AskRecent(fid, true); };
                if (CanCompare(g, f)) { var cb = CompareButton(g, id, f); DockPanel.SetDock(cb, Dock.Right); dp.Children.Add(cb); }   // v2.41
                var av = Avatar(f, 28); ((FrameworkElement)av).Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(av, Dock.Left); dp.Children.Add(av);
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                t.Children.Add(new TextBlock { Text = f.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                t.Children.Add(new TextBlock { Text = line, FontSize = 11.5, Foreground = col, TextTrimming = TextTrimming.CharacterEllipsis });
                dp.Children.Add(t); sp.Children.Add(dp);
            };
            if (now.Count > 0)
            {
                var big = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
                big.Children.Add(new TextBlock { Text = now.Count.ToString(), FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom });
                big.Children.Add(new TextBlock { Text = now.Count == 1 ? "  friend playing now" : "  friends playing now", FontSize = 14, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2, 0, 0, 4) });
                sp.Children.Add(big);
                foreach (var f in now.OrderByDescending(x => S.StarredFriends.Contains(x.Id)).Take(5)) person(f, f.Lobby.Length > 0 ? "Playing - you can join from the Friends tab" : "Playing now", B("#6ED28C"));
            }
            if (rec.Count > 0)
            {
                var rl = Label11("PLAYED IN THE LAST 2 WEEKS"); rl.Margin = new Thickness(0, now.Count > 0 ? 8 : 0, 0, 8); sp.Children.Add(rl);
                foreach (var t in rec.Take(5)) person(t.Item1, Hours(t.Item2.Min2W) + " in 2 weeks" + (t.Item2.MinTotal > 0 ? " · " + Hours(t.Item2.MinTotal) + " total" : ""), (Brush)FindResource("Muted"));
                if (rec.Count > 5) sp.Children.Add(MutedText("+ " + (rec.Count - 5) + " more", 11));
            }
            var shown = new HashSet<string>(now.Take(5).Select(f => f.Id).Concat(rec.Take(5).Select(t => t.Item1.Id)));
            AddOwners(sp, g, id, shown, now.Count > 0 || rec.Count > 0);   // v2.41: who else owns it
            if (compareWith != null && compareFor == id) { var cmp = ComparePanel(g, id); if (cmp != null) sp.Children.Add(cmp); }
            if (now.Count == 0 && rec.Count == 0)
                sp.Children.Add(MutedText(Friends.Asked() < Friends.All().Count(f => f.Public) ? "None of your friends are playing it now. Hub is still learning what everyone played lately (" + Friends.Asked() + " of " + Friends.All().Count(f => f.Public) + " friends so far)." : "None of your friends played it in the last two weeks.", 12));
        }
        // the sort: friends playing it now first, then friends who played it lately
        int FriendsScore(Game g)
        {
            if (!S.FriendsOn || !SteamKey.Have) return 0;
            var id = SteamAppId(g); if (id == null) return 0;
            return Friends.PlayingNow(id).Count * 1000 + Friends.PlayedRecently(id).Count;
        }

        // ---------------------------------------------------------------- the background work
        void StartFriends()
        {
            if (Snap.On || friendsTimer != null) return;
            friendsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            friendsTimer.Tick += (s, e) => { FriendsWork(false); OwnedWork(false); };   // v2.40: your games too
            friendsTimer.Start();
            Dispatcher.BeginInvoke(new Action(() => { FriendsWork(false); OwnedWork(false); }), DispatcherPriority.ApplicationIdle);
        }
        // one step of work at a time: the list (every 30 min), everyone's status (every minute, 3 while you play), then one friend's
        // last two weeks (one every 8 seconds, each friend at most every 6 hours), then missing pictures
        void FriendsWork(bool now)
        {
            if (friendsWorking || !S.FriendsOn) return;
            var key = SteamKey.Get(); if (key == null) return;
            if (!LiveCanAsk && !friendsSync) return;
            bool gaming = Gaming();
            var t = DateTime.Now;
            bool doList = Friends.All().Count == 0 && (t - friendsListAt).TotalSeconds > 60 || (t - friendsListAt).TotalMinutes >= Friends.ListMinutes;
            bool doStatus = now || (t - friendsStatusAt).TotalSeconds >= (gaming ? Friends.StatusSecondsGaming : Friends.StatusSeconds);
            bool doRecent = !gaming && (t - friendsRecentAt).TotalSeconds >= 8;
            bool doLib = !gaming && (t - friendsLibAt).TotalSeconds >= FriendGames.StepSeconds;   // v2.41: one friend's games, and a picture for Popular
            if (!doList && !doStatus && !doRecent && !doLib) return;
            if (doLib) friendsLibAt = t;
            var popArt = doLib ? NextPopularArt() : null; bool libChanged = false;
            friendsWorking = true;
            if (doList) friendsListAt = t; if (doStatus || doList) friendsStatusAt = t; if (doRecent) friendsRecentAt = t;
            List<FriendStarted> started = null; string problem = null;
            Action work = () =>
            {
                if (doList) { var me = MySteamId(); problem = Friends.RefreshList(key, me); }
                if ((doStatus || doList) && problem == null) problem = Friends.RefreshStatus(key, out started);
                if (doLib && !doList) { var me2 = MySteamId(); var nf = FriendGames.Next(Friends.All(), me2, LiveNet.Now()); if (nf != null && FriendGames.Refresh(key, me2, nf) == null) { libChanged = true; FriendGames.SaveNow(); } }
                if (popArt != null && Owned.FetchArt(popArt.Item1, popArt.Item2)) libChanged = true;
                if (doRecent && !doList) { var next = Friends.NextRecent(); if (next != null) Friends.RefreshRecent(key, next); }
                foreach (var f in Friends.All().Where(x => x.Online).Concat(Friends.All().Where(x => !x.Online)).Take(400))
                { var file = Friends.AvatarFile(f); if (file != null && !File.Exists(file)) { Friends.FetchAvatar(f); break; } }   // one picture per step
                Friends.SaveNow();
            };
            Action done = () =>
            {
                friendsWorking = false;
                UpdateFriendsButton();
                TellFriends();
                if (friendsPanel != null && friendsPanel.Visibility == Visibility.Visible) FillFriends();
                if (sel != null && friendsCard != null && friendsCard.Visibility == Visibility.Visible) FillFriendsCard(sel, SteamAppId(sel));
                if (S.Sort == "friends" && (doStatus || doList)) RebuildGrid();
                else if (doRecent || libChanged) FillPopular(S.Filter == "all" && search != null && search.Text.Trim().Length == 0);   // v2.41
                if (libChanged && wishPanel != null && wishPanel.Visibility == Visibility.Visible) FillWishlist();
            };
            if (friendsSync) { try { work(); } catch { } done(); return; }
            new Thread(() => { try { work(); } catch { } Dispatcher.BeginInvoke(done); }) { IsBackground = true }.Start();
        }
        // a friend opened: their last two weeks now, unless Hub asked in the last 30 minutes
        void AskRecent(string id, bool refill)
        {
            var key = SteamKey.Get(); var f = Friends.Of(id);
            if (key == null || f == null || !f.Public || Friends.RecentFresh(f, LiveNet.Now(), Friends.RecentOpenMinutes)) return;
            if (!LiveCanAsk && !friendsSync) return;
            lock (recentAsking) { if (recentAsking.Contains(id)) return; recentAsking.Add(id); }
            if (refill) FillFriends();
            Action work = () => { Friends.RefreshRecent(key, id); Friends.FetchAvatar(f); Friends.SaveNow(); };
            Action done = () => { lock (recentAsking) recentAsking.Remove(id); if (friendsPanel != null && friendsPanel.Visibility == Visibility.Visible) FillFriends(); };
            if (friendsSync) { try { work(); } catch { } done(); return; }
            new Thread(() => { try { work(); } catch { } Dispatcher.BeginInvoke(done); }) { IsBackground = true }.Start();
        }

        // ---------------------------------------------------------------- "Alex is playing Overwatch 2" - quiet, never during your game
        void TellFriends()
        {
            if (S.FriendAlerts != "starred" && S.FriendAlerts != "all") { Friends.TakeStarted(x => false); return; }
            if (Gaming()) return;   // held: shown after your game if they're still playing (and it's under 30 minutes old)
            var starred = new HashSet<string>(S.StarredFriends);
            var l = Friends.TakeStarted(x => S.FriendAlerts == "all" || starred.Contains(x));
            if (l.Count == 0) return;
            string title, text;
            if (l.Count == 1) { title = l[0].Name + " is playing"; text = l[0].GameName; }
            else { title = l.Count + " friends started playing"; text = string.Join(", ", l.Take(3).Select(x => x.Name + ": " + x.GameName)) + (l.Count > 3 ? " and " + (l.Count - 3) + " more" : ""); }
            if (Snap.On || friendsSync) { friendNotes.Add(title + " | " + text); return; }
            if (tray != null && tray.Visible) tray.ShowBalloonTip(6000, title, text, WF.ToolTipIcon.None);
        }
    }
}
