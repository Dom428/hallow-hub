// Hallow Hub v2.32 - update games from Hub. Hub never patches a game itself: Update hands it to the game's own launcher in the
// way that launcher supports, and says plainly what will happen. No store has a link that starts an update for another app, so
// Hub opens the place where the launcher does it (Steam's Downloads, your Epic library, Battle.net, the EA app, Ubisoft Connect,
// the game in GOG Galaxy, the Microsoft Store's Downloads). Never while a game is running (it offers "after you close <game>"),
// never a game's files or its anti-cheat, and never a link that starts the game. Tests and --snap only record what would open.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace HallowHub
{
    // what Update does for one copy of a game
    public class UpdatePlan
    {
        public string Store;      // steam, epic, ...
        public string Target;     // the launcher's link or exe; null = Hub can't hand it over (Says tells you why)
        public string Args = "";
        public string Says;       // the one line on screen: "Opens Steam's Downloads - Steam updates it"
        public string Tip;        // the longer, honest version for the tooltip
        public string Where;      // "Steam's Downloads", "your Epic library" (for "Opened ...")
        public bool Detects;      // Hub can see that this store has an update waiting (Steam only)
        public string Key { get { return Target + "|" + Args; } }   // Update all opens each launcher once
    }

    public static class GameUpdates
    {
        // links Hub must never use for an update: they start the game (or validate its files)
        static readonly string[] Forbidden = { "rungameid", "steam://run", "steam://launch", "steam://validate", "action=launch", "launch-product", "--exec", "uplay://launch", "link2ea://launchgame", "shell:appsfolder" };
        public static bool Safe(UpdatePlan p, Game c)
        {
            if (p == null || p.Target == null) return false;
            var all = (p.Target + " " + p.Args).ToLowerInvariant();
            if (Forbidden.Any(f => all.Contains(f))) return false;
            // an .exe may only be the launcher itself - never one from the game's own folder
            if (p.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && c != null && !string.IsNullOrEmpty(c.InstallDir) &&
                p.Target.StartsWith(c.InstallDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        public static Func<string> UbisoftClient = ReadUbisoftClient;   // tests swap this for a made-up path
        static string ReadUbisoftClient()
        {
            if (TestLibrary.On) return null;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher"))
                {
                    var dir = k == null ? null : k.GetValue("InstallDir") as string; if (string.IsNullOrEmpty(dir)) return null;
                    foreach (var exe in new[] { "UbisoftConnect.exe", "upc.exe" }) { var f = Path.Combine(dir.Replace('/', '\\'), exe); if (File.Exists(f)) return f; }
                }
            }
            catch { }
            return null;
        }
        // Battle.net.exe, when Hub starts this game through it (--exec="launch <code>") - never the game's own exe
        static string BattleNetExe(Game c)
        {
            var l = c.Launch ?? "";
            if ((c.Args ?? "").StartsWith("--exec", StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileName(l), "Battle.net.exe", StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }

        public static UpdatePlan Plan(Game c)
        {
            var p = new UpdatePlan { Store = c == null ? "" : c.Source };
            if (c == null) { p.Says = "Nothing to update."; return p; }
            switch (c.Source)
            {
                case "steam":
                    p.Target = "steam://open/downloads"; p.Where = "Steam's Downloads"; p.Detects = true;
                    p.Says = "Opens Steam's Downloads - Steam updates it";
                    p.Tip = "Steam has no link that starts an update for another app. Hub opens Steam's Downloads, where the update waits:\n" +
                        "Steam starts it by itself (or when its download schedule allows - Steam > Settings > Downloads),\nor click its download button there to start it now. Hub never starts the game.";
                    break;
                case "epic":
                    p.Target = "com.epicgames.launcher://library"; p.Where = "your Epic library";
                    p.Says = "Opens your Epic library - Epic updates it";
                    p.Tip = "Epic Games has no link that starts an update. Hub opens your library: with auto-update on, Epic updates it by itself;\notherwise click Update on the game there. Hub can't see Epic updates waiting, so it doesn't badge them.";
                    break;
                case "battlenet":
                    p.Target = BattleNetExe(c); p.Where = "Battle.net";
                    p.Says = p.Target != null ? "Opens Battle.net - it updates the game there" : "Open Battle.net to update it - Hub couldn't find Battle.net for this game";
                    p.Tip = "Battle.net updates its games by itself; if it hasn't, click Update on the game's page. Hub opens Battle.net without starting the game.";
                    break;
                case "ea":
                    p.Target = "origin2://library/open"; p.Where = "the EA app's library";
                    p.Says = "Opens the EA app's library - it updates the game there";
                    p.Tip = "The EA app updates its games by itself (or click Update on the game). Hub opens its library without starting the game.";
                    break;
                case "ubisoft":
                    p.Target = UbisoftClient(); p.Where = "Ubisoft Connect";
                    p.Says = p.Target != null ? "Opens Ubisoft Connect - it updates the game there" : "Open Ubisoft Connect to update it - Hub couldn't find it";
                    p.Tip = "Ubisoft Connect updates its games by itself (or click Update on the game). Hub opens it without starting the game.";
                    break;
                case "gog":
                    p.Target = "goggalaxy://openGameView/" + Uri.EscapeDataString(c.Id.StartsWith("gog:") ? c.Id.Substring(4) : c.Id); p.Where = "GOG Galaxy";
                    p.Says = "Opens the game in GOG Galaxy - Galaxy updates it";
                    p.Tip = "GOG Galaxy shows Update on the game's page when one is waiting. Games installed without Galaxy update from gog.com instead.";
                    break;
                case "xbox":
                    p.Target = "ms-windows-store://downloadsandupdates"; p.Where = "the Microsoft Store's Downloads";
                    p.Says = "Opens the Microsoft Store's Downloads - Get updates there";
                    p.Tip = "Xbox app games update through the Microsoft Store (or the Xbox app). Hub opens the Store's Downloads page.";
                    break;
                case "riot":
                    p.Says = "The Riot Client updates its games by itself before they start";
                    p.Tip = "Hub can't hand a Riot update over without starting the game, so it leaves it to the Riot Client.";
                    break;
                default:
                    p.Says = "Hub doesn't know where this game's updates come from";
                    p.Tip = "Games you added yourself (and ROMs) update however their own installer does.";
                    break;
            }
            if (p.Target != null && !Safe(p, c)) { p.Target = null; p.Says = "Hub can't hand this update over safely"; }
            return p;
        }

        // the hand-off. Tests and --snap only record it - nothing ever opens there.
        public static readonly List<string> Opened = new List<string>();
        public static Func<string, string, string> Open = RealOpen;   // target, args -> null when it opened, or what went wrong
        static string RealOpen(string target, string args)
        {
            if (Snap.On || TestLibrary.On) { Opened.Add((target + " " + args).Trim()); return null; }
            try { Process.Start(new ProcessStartInfo(target, args ?? "") { UseShellExecute = true }); return null; }
            catch (System.ComponentModel.Win32Exception) { return "that launcher isn't installed (or doesn't answer its link)"; }
            catch (Exception ex) { return ex.Message; }
        }

        // "1.3 of 3.0 GB", "360 MB of 1.2 GB"
        public static string Bytes(long done, long total)
        {
            if (total <= 0) return null;
            Func<long, string> one = b => b >= (1L << 30) ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : (b / (double)(1L << 20)).ToString("0") + " MB";
            var a = one(done); var t = one(total);
            if (a.EndsWith(" GB") && t.EndsWith(" GB")) a = a.Substring(0, a.Length - 3);
            return a + " of " + t;
        }
        // the state in words, for the game page
        public static string State(Game c)
        {
            if (c == null) return null;
            var pct = c.Progress >= 0 ? " " + (int)(c.Progress * 100) + "%" : "";
            var by = Bytes(c.BytesDone, c.BytesTotal);
            if (c.Updating) return "Updating" + pct + (by != null ? "  ·  " + by : "");
            if (c.UpdatePaused) return "Update paused" + (c.Progress > 0 ? " at" + pct : "") + (by != null && c.Progress > 0 ? "  ·  " + by : "");
            if (c.NeedsUpdate) return "Update waiting";
            return null;
        }
    }

    public partial class HubWindow
    {
        Border updBox, updAllBar;
        readonly List<string> updateAfter = new List<string>(); string updateAfterGame;   // queued until the running game closes (not saved)
        readonly Dictionary<string, DateTime> handedOff = new Dictionary<string, DateTime>();   // game copy -> when Hub opened its launcher
        string snapRunning;   // --snap: pretend this game is running
        Func<string, string, bool> askUpdate;   // --snap / checks: answer instead of a message box

        string RunningGameName()
        {
            if (Snap.On) return snapRunning;
            var r = tracker.Now.Values.FirstOrDefault(); return r == null ? null : Main(r.Game).Name;
        }
        bool AskUpdate(string text, string title)
        {
            if (askUpdate != null) return askUpdate(text, title);
            if (Snap.On) return false;
            return MessageBox.Show(this, text, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        }
        // the copy of a game that has the update (a merged game can have it on one store only)
        static Game UpdateCopy(Game g)
        {
            if (g == null) return null;
            return new[] { g }.Concat(g.Alts).FirstOrDefault(c => c.Updating) ?? new[] { g }.Concat(g.Alts).FirstOrDefault(c => c.NeedsUpdate);
        }
        static bool HasUpdate(Game g) { var c = UpdateCopy(g); return c != null && c.NeedsUpdate && !c.Updating; }
        bool Queued(Game g) { return g != null && new[] { g }.Concat(g.Alts).Any(c => updateAfter.Contains(c.Id)); }

        // Update / Update all / Check for updates in <store>
        void RequestUpdate(IList<Game> list, bool check)
        {
            var copies = list.Select(g => check ? PlayCopy(g) : UpdateCopy(g)).Where(c => c != null && !c.Updating && (check || c.NeedsUpdate)).ToList();
            if (copies.Count == 0) { Status("Nothing to update right now."); return; }
            var run = RunningGameName();
            if (run != null)
            {
                var what = copies.Count == 1 ? Main(copies[0]).Name : copies.Count + " games";
                if (!AskUpdate(run + " is running - Hub doesn't update games while you play.\n\nHand " + what + " to " + LauncherNames(copies) + " after you close " + run + "?\n\nNothing opens until then, and Hub never starts a game for it.",
                    "Update after you close " + run)) { Status("Not updated - " + run + " is running."); return; }
                foreach (var c in copies) if (!updateAfter.Contains(c.Id)) updateAfter.Add(c.Id);
                updateAfterGame = run;
                Status(what + (copies.Count == 1 ? " updates" : " update") + " after you close " + run + ".");
                RefreshUpdates(); return;
            }
            HandOff(copies);
        }
        string LauncherNames(IEnumerable<Game> copies) { return string.Join(" and ", copies.Select(c => c.SourceName).Distinct()); }
        void HandOff(List<Game> copies)
        {
            var said = new List<string>();
            foreach (var grp in copies.GroupBy(c => GameUpdates.Plan(c).Key))
            {
                var first = grp.First(); var plan = GameUpdates.Plan(first); var n = grp.Count();
                var who = n == 1 ? Main(first).Name : n + " games";
                if (plan.Target == null) { said.Add(Main(first).Name + ": " + plan.Says + "."); continue; }
                var err = GameUpdates.Open(plan.Target, plan.Args);
                if (err != null) { said.Add("Couldn't open " + plan.Where + " - " + err + "."); continue; }
                foreach (var c in grp) handedOff[c.Id] = DateTime.Now;
                said.Add("Opened " + plan.Where + " - " + (first.Source == "steam" ? "Steam" : first.SourceName) + " updates " + who + " there.");
            }
            foreach (var c in copies) updateAfter.Remove(c.Id);
            if (updateAfter.Count == 0) updateAfterGame = null;
            Status(string.Join("  ", said)); RefreshUpdates();
        }
        // a game closed: hand over what waited for it (only when nothing else is running)
        void UpdatesAfterGame()
        {
            if (updateAfter.Count == 0 || RunningGameName() != null) return;
            var copies = AllCopies().Where(c => updateAfter.Contains(c.Id) && !c.Updating).ToList();
            updateAfter.Clear(); updateAfterGame = null;
            if (copies.Count > 0) HandOff(copies); else RefreshUpdates();
        }
        void CancelQueued(Game g)
        {
            foreach (var c in new[] { g }.Concat(g.Alts)) updateAfter.Remove(c.Id);
            if (updateAfter.Count == 0) updateAfterGame = null;
            Status("Not updating " + g.Name + " after your game."); RefreshUpdates();
        }
        void RefreshUpdates()
        {
            if (sel != null) ShowUpdateBox(sel);
            foreach (var g in games.Where(x => HasUpdate(x) || x.Updating || Queued(x)).ToList()) RefreshCard(g);
            ShowUpdateAll(); UpdateStatus();
        }

        // ---- the game page: Update, what it does, and the progress while the launcher works
        Border BuildUpdateBox()
        {
            updBox = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(PadX, 12, PadX, 0), Visibility = Visibility.Collapsed };
            return updBox;
        }
        void ShowUpdateBox(Game g)
        {
            if (updBox == null) return;
            var c = UpdateCopy(g);
            if (g == null || c == null) { updBox.Visibility = Visibility.Collapsed; updBox.Child = null; return; }
            var plan = GameUpdates.Plan(c);
            var dp = new DockPanel();
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var head = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            var sub = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap };
            text.Children.Add(head); text.Children.Add(sub);
            var copyNote = g.Alts.Count > 0 ? " (" + c.SourceName + " copy)" : "";
            if (c.Updating)
            {
                var track = new Border { Width = 150, Height = 6, CornerRadius = new CornerRadius(3), Background = (Brush)FindResource("PanelHi"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
                track.Child = new Border { Width = 150 * Math.Max(0, Math.Min(1, c.Progress >= 0 ? c.Progress : 0)), Height = 6, CornerRadius = new CornerRadius(3), Background = BI("#5AB4F0"), HorizontalAlignment = HorizontalAlignment.Left };
                DockPanel.SetDock(track, Dock.Left); dp.Children.Add(track);
                head.Text = GameUpdates.State(c) + copyNote;
                sub.Text = c.SourceName + " is updating it - this refreshes by itself, and the badge goes when it's done.";
                if (plan.Target != null)
                {
                    var open = new Button { Content = Icons.WithText("download", "Downloads", 11, (Brush)FindResource("Muted")), Style = (Style)FindResource("Ghost"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), ToolTip = "Open " + plan.Where };
                    open.Click += (s, e) => { var err = GameUpdates.Open(plan.Target, plan.Args); Status(err == null ? "Opened " + plan.Where + "." : "Couldn't open " + plan.Where + " - " + err + "."); };
                    DockPanel.SetDock(open, Dock.Right); dp.Children.Add(open);
                }
            }
            else if (Queued(g))
            {
                var cancel = new Button { Content = "Cancel", Style = (Style)FindResource("Ghost"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), ToolTip = "Don't update it after your game" };
                cancel.Click += (s, e) => CancelQueued(g);
                DockPanel.SetDock(cancel, Dock.Right); dp.Children.Add(cancel);
                var ic = Icons.Make("hourglass-half", 14, BI("#F0BE5A")); ic.Margin = new Thickness(2, 0, 14, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
                head.Text = "Updates after you close " + (updateAfterGame ?? "your game") + copyNote;
                sub.Text = "Then Hub hands it to " + c.SourceName + " (" + plan.Says.Substring(0, 1).ToLowerInvariant() + plan.Says.Substring(1) + ") - never while you play.";
            }
            else
            {
                var run = RunningGameName();
                var btn = new Button { Content = Icons.WithText("download", run != null ? "Update after " + run : "Update", 12, (Brush)FindResource("Text")), Style = (Style)FindResource("Btn"), Padding = new Thickness(14, 7, 16, 7), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0),
                    ToolTip = plan.Tip, IsEnabled = plan.Target != null };
                btn.Click += (s, e) => RequestUpdate(new[] { g }, false);
                DockPanel.SetDock(btn, Dock.Left); dp.Children.Add(btn);
                head.Text = (GameUpdates.State(c) ?? "Update waiting") + copyNote;
                sub.Text = plan.Says + (run != null ? " - after you close " + run : "") + ".";
                sub.ToolTip = plan.Tip;
            }
            dp.Children.Add(text);
            updBox.Child = dp; updBox.Visibility = Visibility.Visible;
        }

        // ---- the Needs update filter: Update all
        Border BuildUpdateAll()
        {
            updAllBar = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(PadX, 4, PadX, 6), Visibility = Visibility.Collapsed };
            return updAllBar;
        }
        void ShowUpdateAll()
        {
            if (updAllBar == null) return;
            if (S.Filter != "upd") { updAllBar.Visibility = Visibility.Collapsed; updAllBar.Child = null; return; }
            var vis = Visible();
            var waiting = vis.Where(g => HasUpdate(g) && !Queued(g)).ToList(); int busy = vis.Count(g => UpdateCopy(g) != null && UpdateCopy(g).Updating); int queued = vis.Count(Queued);
            var dp = new DockPanel();
            var run = RunningGameName();
            var btn = new Button { Content = Icons.WithText("download", (run != null ? "Update all after " + run : "Update all") + (waiting.Count > 0 ? " (" + waiting.Count + ")" : ""), 12, (Brush)FindResource("Text")), Style = (Style)FindResource("Btn"),
                Padding = new Thickness(14, 7, 16, 7), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), IsEnabled = waiting.Count > 0,
                ToolTip = string.Join("\n\n", waiting.Select(g => GameUpdates.Plan(UpdateCopy(g))).GroupBy(p => p.Store).Select(p => p.First().Tip).Distinct()) };
            if (waiting.Count == 0) btn.ToolTip = null;
            btn.Click += (s, e) => RequestUpdate(waiting, false);
            DockPanel.SetDock(btn, Dock.Left); dp.Children.Add(btn);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var bits = new List<string>();
            if (waiting.Count > 0) bits.Add(waiting.Count + (waiting.Count == 1 ? " update waiting" : " updates waiting"));
            if (busy > 0) bits.Add(busy + " updating");
            if (queued > 0) bits.Add(queued + " after you close " + (updateAfterGame ?? "your game"));
            text.Children.Add(new TextBlock { Text = bits.Count > 0 ? string.Join("  ·  ", bits) : "Everything here is up to date", FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var says = waiting.Select(g => GameUpdates.Plan(UpdateCopy(g))).Select(p => p.Says).Distinct().ToList();
            text.Children.Add(new TextBlock { Text = says.Count == 1 ? says[0].Replace("updates it", "updates them") + " - each launcher opens once." : says.Count > 1 ? "Each game's own launcher opens once - Hub never patches games itself." : "Steam is the only store Hub can see updates for.",
                FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            dp.Children.Add(text);
            updAllBar.Child = dp; updAllBar.Visibility = Visibility.Visible;
        }

        // ---- the card's UPDATE badge is a button too
        FrameworkElement UpdateBadge(Game g)
        {
            var c = UpdateCopy(g); if (c == null) return null;
            bool q = Queued(g);
            string text = c.Updating ? (c.Progress >= 0 ? "UPDATING " + (int)(c.Progress * 100) + "%" : "UPDATING") : q ? "AFTER GAME" : c.UpdatePaused ? "UPDATE · PAUSED" : "UPDATE";
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (!c.Updating) { var ic = Icons.Make(q ? "hourglass-half" : "download", 9, B("#241A04")); ic.Margin = new Thickness(0, 0, 5, 0); ic.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(ic); }
            sp.Children.Add(new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = B("#241A04"), VerticalAlignment = VerticalAlignment.Center });
            var plan = GameUpdates.Plan(c);
            var up = new Border { CornerRadius = new CornerRadius(9), Background = B(c.Updating ? "#5AB4F0" : "#F0BE5A"), Padding = new Thickness(8, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0), Child = sp,
                ToolTip = c.Updating ? c.SourceName + " is updating it" + (GameUpdates.Bytes(c.BytesDone, c.BytesTotal) != null ? " - " + GameUpdates.Bytes(c.BytesDone, c.BytesTotal) : "") :
                    q ? "Updates after you close " + (updateAfterGame ?? "your game") : "Update: " + plan.Says + ".\nClick to update (Play also downloads it first)." };
            if (!c.Updating && !q && plan.Target != null)
            {
                up.Cursor = Cursors.Hand;
                up.MouseLeftButtonUp += (s, e) => { e.Handled = true; Select(g); RequestUpdate(new[] { g }, false); };
                up.MouseLeftButtonDown += (s, e) => e.Handled = true;   // not a double-click Play
            }
            return up;
        }

        // ---- the menus: Update (when one is waiting) or Check for updates in <store>
        void AddUpdateItems(ContextMenu m, Game g)
        {
            var c = UpdateCopy(g); int at = Math.Min(1, m.Items.Count);
            if (c != null && c.NeedsUpdate && !c.Updating && !Queued(g))
            {
                var p = GameUpdates.Plan(c); if (p.Target == null) return;
                var mi = new MenuItem { Header = "Update - " + p.Says.Replace(" - ", ", "), Icon = Icons.Make("download", 13, B("#ECE8F4")), ToolTip = p.Tip };
                mi.Click += (s, e) => RequestUpdate(new[] { g }, false); m.Items.Insert(at, mi); return;
            }
            if (c != null) return;
            var pc = PlayCopy(g); var pl = GameUpdates.Plan(pc);
            if (pl.Target == null || pl.Detects) return;   // Steam shows Update by itself when one is waiting
            var ci = new MenuItem { Header = "Check for updates in " + pc.SourceName, Icon = Icons.Make("arrows-rotate", 13, B("#ECE8F4")), ToolTip = pl.Says + ".\n" + pl.Tip };
            ci.Click += (s, e) => RequestUpdate(new[] { g }, true); m.Items.Insert(at, ci);
        }

        // ---- progress: re-read the appmanifest of a Steam game that is updating (or was just handed over), every few seconds
        void PollUpdates()
        {
            if (TestLibrary.On || Snap.On) return;
            foreach (var c in AllCopies().Where(x => x.Source == "steam" && (x.Updating || handedOff.ContainsKey(x.Id))).ToList())
            {
                DateTime when; if (handedOff.TryGetValue(c.Id, out when) && !c.Updating && (DateTime.Now - when).TotalHours > 6) { handedOff.Remove(c.Id); continue; }
                try
                {
                    if (string.IsNullOrEmpty(c.InstallDir)) continue;
                    var apps = Path.GetDirectoryName(Path.GetDirectoryName(c.InstallDir.TrimEnd('\\')));   // <library>\steamapps
                    var acf = Path.Combine(apps, "appmanifest_" + c.Id.Substring(6) + ".acf"); if (!File.Exists(acf)) continue;
                    string t; using (var fs = new FileStream(acf, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs, System.Text.Encoding.UTF8)) t = r.ReadToEnd();
                    var was = Tuple.Create(c.Updating, c.NeedsUpdate, c.UpdatePaused, c.BytesDone);
                    Library.SteamState(c, t);
                    if (Tuple.Create(c.Updating, c.NeedsUpdate, c.UpdatePaused, c.BytesDone).Equals(was)) continue;
                    if (!c.Updating && !c.NeedsUpdate && (was.Item1 || was.Item2)) { handedOff.Remove(c.Id); Status(Main(c).Name + " is up to date."); RebuildChips(); RebuildGrid(); }
                    else RefreshCard(Main(c));
                    if (sel == Main(c)) ShowHero(); UpdateStatus();
                }
                catch { }
            }
        }
        // after a rescan: a game that had an update and now has none says so once
        void NoteUpdatesDone(Dictionary<string, bool> before)
        {
            foreach (var c in AllCopies())
            {
                bool had; if (!before.TryGetValue(c.Id, out had) || !had || c.Updating || c.NeedsUpdate) continue;
                handedOff.Remove(c.Id); updateAfter.Remove(c.Id);
                Status(Main(c).Name + " is up to date.");
            }
            if (updateAfter.Count == 0) updateAfterGame = null;
        }
    }
}
