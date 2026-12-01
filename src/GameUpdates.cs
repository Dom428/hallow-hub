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
                    // v2.33: steam://open/downloads is the documented link for the Downloads page (the newer steam://nav/ form isn't on every
                    // Steam build); a game that is out of date with nothing to download opens its own page in Steam instead, where Update is
                    p.Detects = true;
                    if (c.UpdKind == "nothing" && c.Id.StartsWith("steam:"))
                    {
                        p.Target = "steam://nav/games/details/" + c.Id.Substring(6); p.Where = "the game's page in Steam";
                        p.Says = "Opens the game's page in Steam - press Update there";
                    }
                    else
                    {
                        p.Target = "steam://open/downloads"; p.Where = "Steam's Downloads";
                        p.Says = c.UpdKind == "stopped" || c.UpdKind == "paused" ? "Opens Steam's Downloads - press Resume there" : "Opens Steam's Downloads - Steam updates it";
                    }
                    p.Tip = "Steam decides when it downloads - Hub can't start, force or patch an update (Steam has no link for that).\nHub opens " + p.Where + ", where the update waits: " +
                        "press its Update / Resume button there to start it now,\nor Steam starts it by itself when its download schedule allows (Steam > Settings > Downloads). Hub never starts the game.";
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
                case "itch":   // v2.35
                    p.Says = "The itch app updates its games - open it to get the update";
                    p.Tip = "The itch app shows Update on a game when its creator uploads a new version. Hub can't see it from here.";
                    break;
                case "amazon":
                    p.Says = "The Amazon Games app updates its games by itself";
                    p.Tip = "Amazon Games updates a game when you start it from the app (or in its library). Hub can't see its updates.";
                    break;
                case "rockstar":
                    p.Says = "The Rockstar Games Launcher updates its games before they start";
                    p.Tip = "Hub can't hand a Rockstar update over without starting the game, so it leaves it to the launcher.";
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
            Func<long, string> one = One;
            var a = one(done); var t = one(total);
            if (a.EndsWith(" GB") && t.EndsWith(" GB")) a = a.Substring(0, a.Length - 3);
            return a + " of " + t;
        }
        public static string One(long b) { return b >= (1L << 30) ? (b / (double)(1L << 30)).ToString("0.0") + " GB" : (b / (double)(1L << 20)).ToString("0") + " MB"; }
        // v2.33: a percentage that never says 100% before it's done or 0% once something came in (51%, not 50% for 50.6%)
        public static int Pct(double p) { if (p <= 0) return 0; if (p >= 1) return 100; return Math.Max(1, Math.Min(99, (int)Math.Round(p * 100))); }
        // what the update is doing: running, paused, stopped, waiting, nothing (v2.33; older data without a kind reads from the flags)
        public static string Kind(Game c)
        {
            if (c == null) return null;
            if (c.Updating) return "running";
            if (c.UpdatePaused) return "paused";
            if (!c.NeedsUpdate) return null;
            return c.UpdKind ?? (c.BytesTotal > 0 && c.BytesDone > 0 ? "stopped" : "waiting");
        }
        // the state in words, for the game page (v2.33: honest about what Steam is - and isn't - doing)
        public static string State(Game c)
        {
            if (c == null) return null;
            var pct = c.Progress >= 0 ? " " + Pct(c.Progress) + "%" : "";
            var by = Bytes(c.BytesDone, c.BytesTotal);
            switch (Kind(c))
            {
                case "running": return "Updating" + pct + (by != null ? "  ·  " + by : "");
                case "paused": return "Update paused" + (c.Progress > 0 ? " at" + pct : "") + (by != null && c.Progress > 0 ? "  ·  " + by : "");
                case "stopped": return "Update stopped" + (c.Progress >= 0 ? " at" + pct : "") + (by != null ? "  ·  " + by : "");
                case "nothing": return c.Source == "steam" ? "Needs update - nothing to download; open it in Steam" : "Update waiting";
                case "waiting":
                    var left = c.BytesTotal > 0 ? One(c.BytesTotal - c.BytesDone) : null;
                    return c.Source == "steam" ? "Update waiting - Steam hasn't started it" + (left != null ? "  ·  " + left + " to download" : "") : "Update waiting";
            }
            return null;
        }
        // the short badge on the card
        public static string Badge(Game c, bool queued)
        {
            var k = Kind(c);
            if (k == "running") return c.Progress >= 0 ? "UPDATING " + Pct(c.Progress) + "%" : "UPDATING";
            if (queued) return "AFTER GAME";
            return k == "paused" ? "UPDATE · PAUSED" : k == "stopped" ? "UPDATE · STOPPED" : k == "nothing" && c.Source == "steam" ? "UPDATE · IN STEAM" : "UPDATE";
        }

        // ---- v2.33: why a Steam update may be waiting - Steam's own settings (read only) and the game's manifest, in plain words,
        // each with the exact Steam setting to change. Hub never changes any of them.
        public static int NoProgressMinutes = 5;
        public static Func<SteamDownloads> SteamSettings = SteamDownloads.ReadCached;   // tests swap this for made-up settings
        public static Func<string, long> FreeSpace = RealFreeSpace;                      // drive ("D:") -> free bytes, -1 = unknown
        static long RealFreeSpace(string drive)
        {
            if (TestLibrary.On || string.IsNullOrEmpty(drive)) return -1;
            try { var d = new DriveInfo(drive.TrimEnd('\\') + "\\"); return d.IsReady ? d.AvailableFreeSpace : -1; } catch { return -1; }
        }
        static string Hour(int h) { return ((h % 24 + 24) % 24).ToString("00") + ":00"; }
        public static List<string> Reasons(Game c, SteamDownloads d, string runningGame, DateTime now)
        {
            var r = new List<string>(); if (c == null || c.Source != "steam") return r;
            var k = Kind(c); if (k == null) return r;
            if (c.UpdateResult != 0 && k != "running")
                r.Add("Steam's last try ended with error " + c.UpdateResult + " - Steam's Downloads shows what went wrong.");
            if (k == "stopped")
                r.Add("Steam started this update, then stopped - it hasn't written any progress for a while. Press Resume in Steam's Downloads to carry on.");
            if (k == "paused")
                r.Add("It's paused in Steam's Downloads - press Resume there.");
            if (k == "nothing")
                r.Add("Steam marks it out of date but has nothing queued to download. Open it in Steam and press Update (or start it from Steam once) - it may be waiting on a beta branch or a Steam restart.");
            if ((k == "waiting" || k == "nothing") && c.AutoUpdate == 1)
                r.Add("This game is set to update only when you launch it. To change it: in Steam, right-click the game > Properties > Updates > Automatic updates.");
            if (k == "waiting" && c.ScheduledAt != null && c.ScheduledAt.Value > now)
                r.Add("Steam has scheduled it for " + c.ScheduledAt.Value.ToString(c.ScheduledAt.Value.Date == now.Date ? "HH:mm" : "ddd HH:mm") + ".");
            if (d != null)
            {
                if ((k == "waiting" || k == "stopped") && d.WindowOn)
                    r.Add("Steam only auto-updates between " + Hour(d.WindowStart) + " and " + Hour(d.WindowEnd) + (d.InWindow(now) ? "" : " - it's outside that now") +
                        ". To change it: Steam > Settings > Downloads > Schedule auto-updates. Pressing Update in Steam starts it at any time.");
                if (k != "nothing" && d.DuringGameplay == false && runningGame != null)   // only says so while a game runs
                    r.Add(runningGame + " is running and Steam holds downloads while a game runs. To change it: Steam > Settings > Downloads > Allow downloads during gameplay.");
                if (k == "running" && d.Throttled)
                    r.Add("Steam has a download speed limit on. To change it: Steam > Settings > Downloads > Limit download speed.");
            }
            if ((k == "stopped" || k == "waiting" || k == "paused") && c.BytesTotal > 0)
            {
                long need = c.BytesTotal - c.BytesDone, free = FreeSpace(c.Drive);
                if (free >= 0 && need > 0 && free < need)
                    r.Add("Only " + One(free) + " free on " + c.Drive + " - Steam needs about " + One(need) + " more. Free some space, then press Resume.");
            }
            return r;
        }
        // "No progress in 12 minutes since you pressed Update" - pressed = when Hub opened Steam, moved = the last time the bytes changed
        public static string NoProgress(DateTime pressed, DateTime moved, DateTime now)
        {
            var since = moved > pressed ? moved : pressed; var mins = (int)(now - since).TotalMinutes;
            if (mins < NoProgressMinutes) return null;
            var t = mins >= 120 ? (mins / 60) + " hours" : mins + " minutes";
            return moved > pressed ? "No progress for " + t + " - Steam stopped downloading it." : "No progress in " + t + " since you pressed Update - Steam hasn't started it.";
        }
    }

    // v2.33: Steam's own download settings, read only from Steam's config (config\config.vdf, and the account's localconfig.vdf).
    // Keys are looked up anywhere in those files (Steam has moved them between versions); a key that isn't there stays "unknown".
    public class SteamDownloads
    {
        public bool WindowOn; public int WindowStart, WindowEnd;   // "Schedule auto-updates": only between these hours
        public bool? DuringGameplay;                               // "Allow downloads during gameplay" (null = not found)
        public bool Throttled;                                     // "Limit download speed" set
        public bool InWindow(DateTime now)
        {
            if (!WindowOn) return true; int h = now.Hour;
            return WindowStart <= WindowEnd ? h >= WindowStart && h < WindowEnd : h >= WindowStart || h < WindowEnd;
        }
        public static SteamDownloads Parse(params string[] vdfs)
        {
            var d = new SteamDownloads(); var all = new List<Dictionary<string, object>>();
            foreach (var t in vdfs) if (!string.IsNullOrEmpty(t)) try { all.Add(Vdf.Parse(t)); } catch { }
            Func<string, string> find = key => all.Select(x => Find(x, key)).FirstOrDefault(v => v != null);
            int i;
            d.WindowOn = find("AutoUpdateWindowEnabled") == "1";
            if (int.TryParse(find("AutoUpdateWindowStart") ?? "", out i)) d.WindowStart = i;
            if (int.TryParse(find("AutoUpdateWindowEnd") ?? "", out i)) d.WindowEnd = i;
            if (d.WindowOn && d.WindowStart == d.WindowEnd) d.WindowOn = false;   // a zero-length window isn't a limit Steam applies
            var g = find("AllowDownloadsDuringGameplay"); if (g != null) d.DuringGameplay = g == "1";
            long k; d.Throttled = long.TryParse(find("DownloadThrottleKbps") ?? "", out k) && k > 0;
            return d;
        }
        static string Find(Dictionary<string, object> d, string key)
        {
            object o; if (d.TryGetValue(key, out o) && o is string) return (string)o;
            foreach (var v in d.Values) { var sub = v as Dictionary<string, object>; if (sub == null) continue; var f = Find(sub, key); if (f != null) return f; }
            return null;
        }
        static SteamDownloads cached; static DateTime cachedAt;
        public static SteamDownloads ReadCached()
        {
            if (TestLibrary.On || Snap.On) return null;   // tests and --snap never read Steam
            if (cached != null && (DateTime.Now - cachedAt).TotalSeconds < 60) return cached;
            try
            {
                var steam = Library.SteamPath(); if (steam == null) return null;
                var texts = new List<string>();
                var cfg = Path.Combine(steam, @"config\config.vdf"); if (File.Exists(cfg)) texts.Add(ReadShared(cfg));
                var ud = Path.Combine(steam, "userdata");
                if (Directory.Exists(ud))
                {
                    var lc = Directory.GetDirectories(ud).Select(x => Path.Combine(x, @"config\localconfig.vdf")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                    if (lc != null) texts.Add(ReadShared(lc));
                }
                cached = Parse(texts.ToArray()); cachedAt = DateTime.Now; return cached;
            }
            catch { return null; }
        }
        static string ReadShared(string f) { using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(fs, System.Text.Encoding.UTF8)) return r.ReadToEnd(); }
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
            var head = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };   // v2.33: the longer states wrap on a narrow window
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
                var btn = new Button { Content = Icons.WithText("download", run != null ? "Update after " + run : "Update", 12, (Brush)FindResource("Text")), Style = (Style)FindResource("Btn"), Padding = new Thickness(14, 7, 16, 7), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0),
                    ToolTip = plan.Tip, IsEnabled = plan.Target != null };
                btn.Click += (s, e) => RequestUpdate(new[] { g }, false);
                DockPanel.SetDock(btn, Dock.Left); dp.Children.Add(btn);
                head.Text = (GameUpdates.State(c) ?? "Update waiting") + copyNote;
                sub.Text = plan.Says + (run != null ? " - after you close " + run : "") + ".";
                sub.ToolTip = plan.Tip;
            }
            dp.Children.Add(text);
            AddWhy(text, c);   // v2.33: why Steam may be holding it, and "no progress since you pressed Update"
            updBox.Child = dp; updBox.Visibility = Visibility.Visible;
        }
        // v2.33: the reasons under the state - Steam's own settings and the manifest, each with the setting to change - and the honest line
        DateTime? snapNow;   // checks: a made-up "now"
        DateTime NowT() { return snapNow ?? DateTime.Now; }
        readonly Dictionary<string, DateTime> lastMoved = new Dictionary<string, DateTime>();   // game copy -> when its bytes last changed
        public string NoProgressNote(Game c)
        {
            DateTime when; if (c == null || !handedOff.TryGetValue(c.Id, out when) || c.Source != "steam") return null;
            DateTime moved; if (!lastMoved.TryGetValue(c.Id, out moved)) moved = DateTime.MinValue;
            return GameUpdates.NoProgress(when, moved, NowT());
        }
        public List<string> WhyLines(Game c)
        {
            var lines = new List<string>();
            var np = NoProgressNote(c); if (np != null) lines.Add(np);
            lines.AddRange(GameUpdates.Reasons(c, GameUpdates.SteamSettings(), RunningGameName(), NowT()));
            if (c != null && c.Source == "steam") lines.Add("Steam decides when it downloads - Hub only opens Steam, it never starts or patches an update itself.");
            return lines;
        }
        void AddWhy(StackPanel text, Game c)
        {
            var lines = WhyLines(c); if (lines.Count == 0) return;
            var np = NoProgressNote(c);
            foreach (var l in lines)
                text.Children.Add(new TextBlock { Text = l, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, l == lines[0] ? 6 : 2, 0, 0), LineHeight = 16,
                    Foreground = l == np ? (Brush)FindResource("Text") : (Brush)FindResource("Muted"), FontWeight = l == np ? FontWeights.SemiBold : FontWeights.Normal });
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
            string text = GameUpdates.Badge(c, q);   // v2.33: UPDATE, UPDATE · STOPPED, UPDATE · IN STEAM, UPDATING 42% ...
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (!c.Updating) { var ic = Icons.Make(q ? "hourglass-half" : "download", 9, B("#241A04")); ic.Margin = new Thickness(0, 0, 5, 0); ic.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(ic); }
            sp.Children.Add(new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = B("#241A04"), VerticalAlignment = VerticalAlignment.Center });
            var plan = GameUpdates.Plan(c);
            var up = new Border { CornerRadius = new CornerRadius(9), Background = B(c.Updating ? "#5AB4F0" : "#F0BE5A"), Padding = new Thickness(8, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 0), Child = sp,
                ToolTip = c.Updating ? c.SourceName + " is updating it" + (GameUpdates.Bytes(c.BytesDone, c.BytesTotal) != null ? " - " + GameUpdates.Bytes(c.BytesDone, c.BytesTotal) : "") :
                    q ? "Updates after you close " + (updateAfterGame ?? "your game") : (GameUpdates.State(c) ?? "Update waiting") + ".\nUpdate: " + plan.Says + ".\nClick to update (Play also downloads it first)." + (c.Source == "steam" ? " Steam decides when it downloads." : "") };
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
                    var was = Tuple.Create(c.Updating, c.NeedsUpdate, c.UpdKind, c.BytesDone);
                    DateTime wrote = File.GetLastWriteTime(acf);
                    Library.SteamState(c, t, wrote, DateTime.Now);   // v2.33: a manifest Steam stopped writing reads as a stopped update
                    if (c.BytesDone != was.Item4) lastMoved[c.Id] = DateTime.Now;
                    if (Tuple.Create(c.Updating, c.NeedsUpdate, c.UpdKind, c.BytesDone).Equals(was)) continue;
                    if (!c.Updating && !c.NeedsUpdate && (was.Item1 || was.Item2)) { handedOff.Remove(c.Id); Status(Main(c).Name + " is up to date."); RebuildChips(); RebuildGrid(); }
                    else RefreshCard(Main(c));
                    if (sel == Main(c)) ShowHero(); UpdateStatus();
                }
                catch { }
            }
            var sc = UpdateCopy(sel); if (sc != null && handedOff.ContainsKey(sc.Id)) ShowUpdateBox(sel);   // v2.33: "no progress for N minutes" appears by itself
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
