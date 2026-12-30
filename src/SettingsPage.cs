// Hallow Hub v2.33 - the Settings page, calmer: grouped sections, each with a header and one short line, a list of the sections on the
// left (it folds away on a narrow window), and every switch as one full-width row - its label and a short description on the left,
// the switch on the right. Every setting and what it does is unchanged from 2.32; only the layout is new.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        ScrollViewer setScroll; StackPanel setNav, setBody; Border setNavBox;
        readonly List<Tuple<string, FrameworkElement, Border>> setSections = new List<Tuple<string, FrameworkElement, Border>>();   // name, header, nav item

        // a switch row: the label and its short description on the left, the switch on the right (the whole row toggles it)
        CheckBox SetSwitch(string title, string desc, bool on)
        {
            var t = new StackPanel();
            t.Children.Add(new TextBlock { Text = title, FontSize = 13, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(desc)) t.Children.Add(new TextBlock { Text = desc, FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), LineHeight = 16 });
            return new SwitchBox { Content = t, IsChecked = on, Style = (Style)FindResource("SwitchRow") };
        }
        CheckBox Sw(Panel rows, string title, string desc, bool on, Action<bool> set)
        {
            var c = SetSwitch(title, desc, on);
            c.Click += (s, e) => { set(c.IsChecked == true); S.Save(); };
            rows.Children.Add(c); return c;
        }
        // a row with its control on the right (a list or a button), lined up with the switch rows
        DockPanel SettingRow(Panel rows, string title, string desc, FrameworkElement right)
        {
            var dp = new DockPanel { Margin = new Thickness(12, 10, 12, 10) };
            if (right != null) { right.VerticalAlignment = VerticalAlignment.Center; right.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(right, Dock.Right); dp.Children.Add(right); }
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontSize = 13, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(desc)) t.Children.Add(new TextBlock { Text = desc, FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), LineHeight = 16 });
            dp.Children.Add(t); rows.Children.Add(dp); return dp;
        }
        // a section: its header and short line, then a card (Panel, no border) holding its rows
        StackPanel Section(string name, string desc)
        {
            var head = new StackPanel { Margin = new Thickness(2, setSections.Count == 0 ? 0 : 28, 0, 10) };
            head.Children.Add(new TextBlock { Text = name, FontSize = 16, FontWeight = FontWeights.SemiBold });
            head.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            var rows = new StackPanel();
            var card = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(4), Child = rows };
            setBody.Children.Add(head); setBody.Children.Add(card);
            // its place in the list on the left
            var bar = new Border { Width = 3, CornerRadius = new CornerRadius(1.5), Background = Brushes.Transparent, Margin = new Thickness(0, 2, 10, 2) };
            var label = new TextBlock { Text = name, FontSize = 12.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var dp = new DockPanel(); DockPanel.SetDock(bar, Dock.Left); dp.Children.Add(bar); dp.Children.Add(label);
            var item = new Border { Child = dp, Padding = new Thickness(6, 7, 10, 7), CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 2), Tag = name };
            item.MouseEnter += (s, e) => item.Background = (Brush)FindResource("PanelHi");
            item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
            item.MouseLeftButtonUp += (s, e) => GoToSection(name);
            setNav.Children.Add(item);
            setSections.Add(Tuple.Create(name, (FrameworkElement)head, item));
            return rows;
        }
        // the list on the left: scroll to a section / light the one in view
        public void GoToSection(string name)
        {
            var sec = setSections.FirstOrDefault(x => x.Item1 == name); if (sec == null || setScroll == null) return;
            try { var y = sec.Item2.TransformToAncestor(setBody).Transform(new Point(0, 0)).Y; setScroll.ScrollToVerticalOffset(Math.Max(0, y - 4)); } catch { }
            MarkSection(name);
        }
        void MarkSection(string name)
        {
            foreach (var s in setSections)
            {
                bool on = s.Item1 == name; var dp = (DockPanel)s.Item3.Child;
                ((Border)dp.Children[0]).Background = on ? B("#F07820") : Brushes.Transparent;
                ((TextBlock)dp.Children[1]).Foreground = on ? (Brush)FindResource("Text") : (Brush)FindResource("Muted");
                ((TextBlock)dp.Children[1]).FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
        void SectionInView()
        {
            if (setScroll == null || setSections.Count == 0) return;
            var cur = setSections[0].Item1;
            foreach (var s in setSections)
            {
                try { if (s.Item2.TransformToAncestor(setBody).Transform(new Point(0, 0)).Y <= setScroll.VerticalOffset + 40) cur = s.Item1; } catch { }
            }
            if (setScroll.VerticalOffset >= setScroll.ScrollableHeight - 1 && setScroll.ScrollableHeight > 0) cur = setSections.Last().Item1;   // the end: the last one
            MarkSection(cur);
        }
        // v2.34: when the HowLongToBeat lookup stopped working, Settings says so (and the game pages show no site times)
        TextBlock hltbState;
        void ShowHltbState()
        {
            if (hltbState == null) return;
            bool bad = S.HltbLookup && !string.IsNullOrEmpty(S.HltbProblem);
            hltbState.Text = bad ? "Not working right now: " + S.HltbProblem + " Hub tries again later; turning the switch off and on tries at once." : "";
            hltbState.Visibility = bad ? Visibility.Visible : Visibility.Collapsed;
        }
        ComboBox SetCombo() { return new ComboBox { Style = (Style)FindResource("Combo"), Width = 160 }; }
        Button SetButton(string text, string tip) { return new Button { Content = text, Style = (Style)FindResource("Btn"), ToolTip = tip }; }

        Border BuildSettings()
        {
            setSections.Clear();
            var b = new Border { Width = 1000, Visibility = Visibility.Collapsed };
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); outer.RowDefinitions.Add(new RowDefinition());
            // the title, and the close button
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            var close = new Button { Content = "x", Tag = "icon", Style = (Style)FindResource("Ghost"), Width = 34, Height = 32, Padding = new Thickness(0), ToolTip = "Close settings (Esc)", VerticalAlignment = VerticalAlignment.Top };
            close.Click += (s, e) => gearBtn.IsChecked = false;
            DockPanel.SetDock(close, Dock.Right); top.Children.Add(close);
            var tt = new StackPanel();
            tt.Children.Add(new TextBlock { Text = "Settings", FontSize = 24, FontWeight = FontWeights.SemiBold });
            tt.Children.Add(new TextBlock { Text = "Changes save as you make them.", FontSize = 12, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 3, 0, 0) });
            top.Children.Add(tt); outer.Children.Add(top);
            // the sections list on the left, the sections on the right (they scroll; the list stays)
            var body = new Grid(); Grid.SetRow(body, 1);
            var navCol = new ColumnDefinition { Width = new GridLength(190) }; body.ColumnDefinitions.Add(navCol); body.ColumnDefinitions.Add(new ColumnDefinition());
            setNav = new StackPanel();
            setNavBox = new Border { Child = setNav, Margin = new Thickness(0, 0, 24, 0), VerticalAlignment = VerticalAlignment.Top };
            body.Children.Add(setNavBox);
            setBody = new StackPanel { Margin = new Thickness(0, 0, 14, 24) };
            setScroll = new ScrollViewer { Content = new Border { Child = setBody, MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            setScroll.ScrollChanged += (s, e) => SectionInView();
            Grid.SetColumn(setScroll, 1); body.Children.Add(setScroll);
            outer.Children.Add(body);
            // a narrow window: the list folds away and the sections take the width
            outer.SizeChanged += (s, e) => { bool narrow = outer.ActualWidth < 820; navCol.Width = new GridLength(narrow ? 0 : 190); setNavBox.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible; };

            // ---- General
            var gen = Section("General", "How Hub starts, and where it lives when its window is closed.");
            Sw(gen, "Keep running in the tray when I close the window", "So playtime keeps counting.", S.TrayOnClose, v => S.TrayOnClose = v);
            startupBox = Sw(gen, "Start with Windows", "Hub starts quietly in the tray.", StartsWithWindows(), v => SetStartWithWindows(v));
            Sw(gen, "One Hallow icon", "The other Hallow apps use this tray icon - their menus are in Hub's menu.", S.OneIcon, v => { S.OneIcon = v; Status(v ? "One Hallow icon is on - the other Hallow apps hide their own tray icons in a few seconds." : "One Hallow icon is off - every Hallow app shows its own tray icon again in a few seconds."); });
            var upd = SetButton("Check for updates", "Look for a newer Hallow Hub now");
            upd.Click += (s, e) => CheckForUpdate(true);
            SettingRow(gen, "Hallow Hub " + Program.Version, "Updates come from GitHub releases - each download's SHA-256 is checked.", upd);

            // ---- Look
            var look = Section("Look", "Light or dark, the accent colour, and the moving art.");
            lookBox = SetCombo();
            foreach (var o in new[] { new[] { "hallow", "Follow Hallow" }, new[] { "light", "Light" }, new[] { "dark", "Dark" } }) lookBox.Items.Add(new ComboBoxItem { Content = o[1], Tag = o[0] });
            lookBox.SelectedItem = lookBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == HallowLook.NormalLook(S.Look)) ?? lookBox.Items[0];
            lookBox.SelectionChanged += (s, e) =>
            {
                var it = lookBox.SelectedItem as ComboBoxItem; if (it == null || (string)it.Tag == HallowLook.NormalLook(S.Look)) return;
                S.Look = (string)it.Tag; HallowLook.LookOverride = S.Look; S.Save(); Dispatcher.BeginInvoke(new Action(() => ApplyAccent(false)));
            };
            SettingRow(look, "Look", "Follow Hallow: " + (HallowLook.FamilyMode == "system" ? "same as Windows" : HallowLook.FamilyMode) + " (set in Hallow Toolkit).", lookBox);
            Sw(look, "Use the Hallow accent", "The colour picked in Hallow Toolkit, instead of Hub's orange.", S.UseHallowAccent, v => { S.UseHallowAccent = v; HallowLook.UseShared = v; S.Save(); Dispatcher.BeginInvoke(new Action(() => ApplyAccent(false))); });
            Sw(look, "Moving banner", "The art behind a game drifts slowly.", !S.StillBanner, v => { S.StillBanner = !v; if (v) StartBannerMotion(); else StopBannerMotion(); });
            compactBox = Sw(look, "Compact rows", "Smaller rows with less space between, in the list view and the game list on the left.", S.Compact, v => SetCompact(v));   // v2.35

            // ---- Library
            var libr = Section("Library", "Which games show, where they come from, and keeping them safe.");
            Sw(libr, "Show hidden games", "Games you hid show in the library again, dimmed.", S.ShowHidden, v => { S.ShowHidden = v; RebuildGrid(); });
            var emuBtn = SetButton("Emulators...", "Your emulators and ROM folders - every ROM becomes a game");
            emuBtn.Click += (s, e) => OpenEmulators();   // v2.9
            SettingRow(libr, "Emulators and ROMs", "Your emulators and ROM folders - every ROM becomes a game.", emuBtn);
            var bk = SetButton("Back up library...", "Collections, notes, pins, hidden games, names and pictures, settings and playtime history in one zip - for another PC or a fresh Windows");
            bk.Click += (s, e) => ExportLibrary();
            var im = SetButton("Import library...", "Bring a library backup in - added to what's here, games matched by store and name");
            im.Click += (s, e) => ImportLibrary();
            im.Margin = new Thickness(8, 0, 0, 0);
            var bkRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; bkRow.Children.Add(bk); bkRow.Children.Add(im);
            SettingRow(libr, "Library backup", "Collections, notes, pins, names and pictures, settings and playtime in one zip - for another PC or a fresh Windows.", bkRow);
            setBody.Children.Add(new TextBlock { Text = "Playtime counts for any game running from its install folder, however you start it (Steam, Battle.net, a shortcut).",
                Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0), FontSize = 11.5 });

            // ---- v2.34: Game progress - achievements (Steam's own files) and how long games take (HowLongToBeat, only if you turn it on)
            var prog = Section("Game progress", "Achievements, how long games take, and your playtime by day on each game's page.");
            Sw(prog, "Achievement % on covers", "Under the mouse, next to the playtime - read from Steam's own files on this PC.", S.CoverTrophies, v => { S.CoverTrophies = v; RebuildGrid(); });
            Sw(prog, "Look up how long games take", "Looks up times on howlongtobeat.com - sends game names only. Off: only the times you enter yourself.", S.HltbLookup,
                v => { S.HltbLookup = v; if (v) { S.HltbProblem = ""; hltbTried.Clear(); ShowHltbState(); } ShowProgress(sel); });
            hltbState = new TextBlock { FontSize = 11.5, Foreground = B("#F0BE5A"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 2, 12, 10), LineHeight = 16 };
            prog.Children.Add(hltbState); ShowHltbState();

            // ---- v2.38: Live game info - each lookup has its own switch; only a Steam app id is ever sent
            var live = Section("Live game info", "Players right now, review scores, server status and anti-cheat on each game's page.");
            Sw(live, "Player counts", "How many people play your Steam games right now, from Steam - every 15 minutes while Hub is open, for the games in view. Hub keeps its own 30-day trend from these checks.", S.PlayersOn, v => { S.PlayersOn = v; RebuildGrid(); ShowHero(); });
            Sw(live, "Player count on covers", "A small badge on a Steam game's cover, and a column in the list.", S.CardPlayers, v => { S.CardPlayers = v; RebuildGrid(); });
            Sw(live, "Steam review scores", "Overall and the last 30 days, from Steam's store - once a day for each game you open.", S.ReviewsOn, v => { S.ReviewsOn = v; ShowLive(sel); });
            Sw(live, "Server status", "When you open a game or press Play: Epic Games, Xbox, Riot and Discord publish their status. Steam has no official status page, so Hub shows none for it.", S.ServersOn, v => { S.ServersOn = v; ShowLive(sel); });
            var riotBox = SetCombo();
            foreach (var r in ServerStatus.RiotRegions) riotBox.Items.Add(new ComboBoxItem { Content = r[1], Tag = r[0] });
            riotBox.SelectedItem = riotBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == (S.RiotRegion ?? "")) ?? riotBox.Items[0];
            riotBox.SelectionChanged += (s, e) => { var it = riotBox.SelectedItem as ComboBoxItem; if (it != null) { S.RiotRegion = (string)it.Tag; S.Save(); ShowLive(sel); } };
            SettingRow(live, "Riot region", "Which of Riot's status pages to read for League of Legends and VALORANT.", riotBox);
            Sw(live, "Anti-cheat badges", "Which anti-cheat a game ships, from its files, its Steam install script and its Steam store page - nothing is started or changed. Kernel-level ones are marked.", S.AntiCheatOn, v => { S.AntiCheatOn = v; if (v) ScanAntiCheat(); ShowLive(sel); });
            setBody.Children.Add(new TextBlock { Text = "Every lookup goes over HTTPS with only a Steam app id (nothing about you), and waits longer when a site asks Hub to slow down. Offline, the last known numbers stay, with their age.",
                Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0), FontSize = 11.5 });

            // ---- While you play
            var play = Section("While you play", "Healthy play reminders, your weekly recap and Discord.");
            // v2.36: healthy play - both off unless you pick them; they show quietly (Hallow Overlay in the game, else a Windows
            // notification that never takes focus - Windows holds it while a full-screen game runs)
            var brBox = SetCombo();
            foreach (var m in new[] { 0, 30, 45, 60, 90, 120, 180 }) brBox.Items.Add(new ComboBoxItem { Content = m == 0 ? "Off" : "Every " + HubSettings.Duration(m).Replace("h 00m", "h"), Tag = m });
            if (S.BreakMinutes > 0 && brBox.Items.Cast<ComboBoxItem>().All(i => (int)i.Tag != S.BreakMinutes)) brBox.Items.Add(new ComboBoxItem { Content = "Every " + HubSettings.Duration(S.BreakMinutes), Tag = S.BreakMinutes });
            brBox.SelectedItem = brBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == S.BreakMinutes) ?? brBox.Items[0];
            brBox.SelectionChanged += (s, e) => { var it = brBox.SelectedItem as ComboBoxItem; if (it != null) { S.BreakMinutes = (int)it.Tag; S.Save(); } };
            SettingRow(play, "Break reminder", "A gentle reminder to take a break every so often while a game runs - on Hallow Overlay in the game, or a quiet Windows notification that never takes focus.", brBox);
            var lateBox = SetCombo();
            foreach (var t in new[] { "", "21:00", "22:00", "22:30", "23:00", "23:30", "00:00", "00:30", "01:00" }) lateBox.Items.Add(new ComboBoxItem { Content = t == "" ? "Off" : "After " + t, Tag = t });
            lateBox.SelectedItem = lateBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == S.LateNudge) ?? lateBox.Items[0];
            lateBox.SelectionChanged += (s, e) => { var it = lateBox.SelectedItem as ComboBoxItem; if (it != null) { S.LateNudge = (string)it.Tag; S.Save(); } };
            SettingRow(play, "Late-night nudge", "Once a night, if you're still playing after this time - the same quiet way. Nothing closes or stops.", lateBox);
            Sw(play, "Weekly recap on Mondays", "A pop-up with last week's playtime.", S.WeeklyRecap, v => S.WeeklyRecap = v);
            var dc = Discord.Connected;
            var d1 = Sw(play, "Post to Discord when I start a game", dc ? "Posted to the Discord channel you connected in Hallow Toolkit." : "Connect Discord in Hallow Toolkit first.", S.DiscordOnStart && dc, v => S.DiscordOnStart = v); d1.IsEnabled = dc;
            var d2 = Sw(play, "Post my weekly recap to Discord too", dc ? "The same recap, in your Discord channel." : "Connect Discord in Hallow Toolkit first.", S.DiscordRecap && dc, v => S.DiscordRecap = v); d2.IsEnabled = dc;

            // ---- Sales
            AddSaleSettings(Section("Sales", "Alerts when games on your Steam wishlist go on sale."));   // v2.7
            AddFriendsSettings(Section("Steam", "Your friends and every game you own - with your own Steam key."));   // v2.39; v2.40: your whole Steam library

            // ---- Hallow apps
            var fam = Section("Hallow apps", "How Hub looks after the other Hallow apps.");
            AddRestartSettings(fam);   // v2.19
            Sw(fam, "Family checkup once a week", "Quietly - one note only when something needs a look, and never during a game.", S.CheckupWeekly, v => S.CheckupWeekly = v);   // v2.21

            // ---- Shortcuts
            var keys = Section("Shortcuts", "Keyboard, controller and the tray icon.");
            SettingRow(keys, "Keyboard", "Arrows move, Enter plays, Ctrl+F search, Ctrl+R surprise me (Ctrl+Shift+R from your backlog), F5 refresh, F11 Big Picture, Esc back. Ctrl+click / Shift+click pick games, Ctrl+A picks every game shown, Ctrl+Z undoes the last bulk change.", null);
            SettingRow(keys, "Controller", "D-pad or stick, A play, X surprise me, Y favorite, LB/RB filters, B back, Start stats, View Big Picture.", null);
            SettingRow(keys, "Tray icon", "Click for the quick launcher, double-click to open Hub.", null);

            // ---- About (v2.29.1: the one place that names the parts and services under Hallow Hub)
            var about = Section("About", "What Hub is connected to, and what powers it.");
            linkInfo = new TextBlock { Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, FontSize = 11.5, LineHeight = 18 };
            var li = new StackPanel { Margin = new Thickness(12, 10, 12, 10) };
            li.Children.Add(new TextBlock { Text = "Connections", FontSize = 13, Margin = new Thickness(0, 0, 0, 2) }); li.Children.Add(linkInfo);
            about.Children.Add(li);
            var parts = new StackPanel { Margin = new Thickness(12, 4, 12, 12) };
            parts.Children.Add(new TextBlock { Text = "Hallow Hub " + Program.Version + " - what powers it", FontSize = 13, Margin = new Thickness(0, 0, 0, 2) });
            foreach (var part in new[] { "Icons: Font Awesome Free (CC BY 4.0)", "Game news, details and wishlist prices: the Steam Web API", "Updates: GitHub releases (each download's SHA-256 is checked)",
                "Game links: PCGamingWiki and HowLongToBeat (they open in your browser)",
                "Hallow apps page: Hallow VPN uses your NordVPN account (fast tunnel = NordLynx over WireGuard, compatible tunnel = IKEv2, Home mode = a Tailscale exit node), Hallow Guard uses Microsoft Defender, Hallow Home uses Home Assistant, Hallow Updates uses winget (App Installer)" })
                parts.Children.Add(new TextBlock { Text = "•  " + part, Foreground = (Brush)FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), FontSize = 11.5, LineHeight = 17 });
            about.Children.Add(parts);

            MarkSection(setSections[0].Item1);
            b.Child = outer;
            var page = AsPage(b, false);   // v2.28: a page under the tabs; v2.33: the sections scroll inside it, the list on the left stays
            var box = page.Child as FrameworkElement; if (box != null) box.VerticalAlignment = VerticalAlignment.Stretch;
            return page;
        }
    }
}
