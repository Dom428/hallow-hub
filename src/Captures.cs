// Hallow Hub v2.36 - Captures on a game's page: its Steam screenshots (Steam\userdata\<account>\760\remote\<appid>\screenshots,
// with Steam's own thumbnails) and its Hallow Clips clips (Clips' status.json, plus Clips' "find" over its pipe for older ones -
// matched by the game name or install folder Clips gives). Thumbnails in a grid; a click opens the picture or clip in your default
// viewer; Screenshots folder / Clips folder open the folders. Everything is only read - nothing is moved, changed or uploaded.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.IO.Path;

namespace HallowHub
{
    public class CaptureItem { public string File, Thumb, Kind, Title; public DateTime When; public double Seconds; }

    public static class Captures
    {
        // Steam's folder and account - the same ones the achievements use (a test run: <test folder>\steam and a made-up account)
        public static Func<string> SteamRoot = () => SteamAchievements.Root();
        public static Func<uint?> Account = () => SteamAchievements.Account();
        static readonly string[] Pics = { ".jpg", ".jpeg", ".png" };

        // the screenshots folders of a game: the signed-in account's, or every account's when Hub doesn't know which
        public static List<string> ShotDirs(string appid)
        {
            var r = new List<string>();
            try
            {
                var root = SteamRoot(); if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(appid)) return r;
                var ud = Path.Combine(root, "userdata"); if (!Directory.Exists(ud)) return r;
                var acc = Account();
                var users = acc != null ? new[] { Path.Combine(ud, acc.Value.ToString()) } : Directory.GetDirectories(ud);
                foreach (var u in users)
                {
                    var d = Path.Combine(u, "760", "remote", appid, "screenshots");
                    if (Directory.Exists(d)) r.Add(d);
                }
            }
            catch { }
            return r;
        }
        // the pictures in them (not the thumbnails folder), newest first; Steam's own thumbnail when it has one
        public static List<CaptureItem> SteamShots(string appid)
        {
            var r = new List<CaptureItem>();
            foreach (var d in ShotDirs(appid))
            {
                try
                {
                    foreach (var f in new DirectoryInfo(d).GetFiles())
                    {
                        if (!Pics.Contains(f.Extension.ToLowerInvariant())) continue;
                        var th = Path.Combine(d, "thumbnails", f.Name);
                        r.Add(new CaptureItem { File = f.FullName, Thumb = File.Exists(th) ? th : null, Kind = "shot", When = f.LastWriteTime });
                    }
                }
                catch { }
            }
            return r.OrderByDescending(x => x.When).ToList();
        }
        // Clips keeps a clip in a folder named after its game, made safe for Windows ("Warcraft III: Reforged" -> "Warcraft III_ Reforged")
        public static string Safe(string s) { var r = new string((s ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.', ' '); return r; }
    }

    public partial class HubWindow
    {
        Border capCard; string capShow = "all", capFor; bool capAll;
        public Action<string, bool> openCapture;   // tests: (path, is a folder) is recorded instead of opened
        readonly Dictionary<string, Tuple<DateTime, List<Dictionary<string, object>>>> clipFinds = new Dictionary<string, Tuple<DateTime, List<Dictionary<string, object>>>>();
        readonly HashSet<string> clipFinding = new HashSet<string>();
        public bool clipFindNow;   // tests: ask Clips on this thread (the made-up Clips answers at once)

        FrameworkElement BuildCaptures()
        {
            capCard = new Border { Background = (Brush)FindResource("Panel"), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(PadX, 12, PadX, 0), Visibility = Visibility.Collapsed };
            return capCard;
        }

        // ---- what there is for a game
        List<CaptureItem> ShotsOf(Game g) { var id = SteamAppId(g); return id == null ? new List<CaptureItem>() : Captures.SteamShots(id); }
        string ShotFolder(Game g) { var id = SteamAppId(g); return id == null ? null : Captures.ShotDirs(id).FirstOrDefault(); }
        List<CaptureItem> ClipsOf(Game g, out string folder)
        {
            folder = null; var r = new List<CaptureItem>();
            if (g == null || !Family.Installed("Clips")) return r;
            var st = Family.Status("Clips");
            var names = NamesOf(g); var dirs = new[] { g }.Concat(g.Alts).Select(c => NormDir(c.InstallDir)).Where(d => d.Length > 0).ToList();
            Func<Dictionary<string, object>, bool> mine = c =>
            {
                if (names.Any(n => string.Equals(n, Family.Str(c, "game"), StringComparison.OrdinalIgnoreCase))) return true;
                var d = NormDir(Family.Str(c, "installDir")); return d.Length > 0 && dirs.Any(y => string.Equals(y, d, StringComparison.OrdinalIgnoreCase));
            };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var thumbs = Path.Combine(Family.DataDir("Clips"), "thumbs");
            Action<Dictionary<string, object>> add = c =>
            {
                var f = Family.Str(c, "file"); if (string.IsNullOrEmpty(f) || !seen.Add(f) || !mine(c)) return;
                var th = Family.Str(c, "thumb"); if (string.IsNullOrEmpty(th)) { var guess = Path.Combine(thumbs, Path.GetFileNameWithoutExtension(f) + ".jpg"); if (File.Exists(guess)) th = guess; }
                var when = Family.Time(c, "time");
                r.Add(new CaptureItem { File = f, Thumb = th, Kind = "clip", When = when ?? DateTime.MinValue, Seconds = Family.Num(c, "durationSec"), Title = Family.Str(c, "title") });
            };
            foreach (var c in Family.List(st, "clips")) add(c);
            Tuple<DateTime, List<Dictionary<string, object>>> found;
            lock (clipFinds) clipFinds.TryGetValue(g.Id, out found);
            if (found != null) foreach (var c in found.Item2) add(c);
            if (found == null || (DateTime.Now - found.Item1).TotalSeconds > 60) FindClips(g);
            var root = Family.Str(st, "folder");
            if (!string.IsNullOrEmpty(root))
            {
                var own = names.Select(n => Path.Combine(root, Captures.Safe(n))).FirstOrDefault(Directory.Exists);
                folder = own ?? (Directory.Exists(root) ? root : null);
            }
            if (folder == null && r.Count > 0) { var d0 = Path.GetDirectoryName(r[0].File); if (Directory.Exists(d0)) folder = d0; }
            return r.OrderByDescending(x => x.When).ToList();
        }
        // older clips than the 30 in Clips' status: "find <game>" over its pipe, off the window's thread, at most once a minute a game
        void FindClips(Game g)
        {
            if (g == null || clipFinding.Contains(g.Id) || !Family.Running("Clips")) return;
            var name = g.OriginalName ?? g.Name; var id = g.Id;
            Action ask = () =>
            {
                var list = new List<Dictionary<string, object>>();
                try
                {
                    var reply = Family.Send("Clips", "find " + name);
                    if (reply != null && reply.StartsWith("ok "))
                    {
                        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3));
                        list = Family.List(d, "clips");
                    }
                }
                catch { }
                lock (clipFinds) clipFinds[id] = Tuple.Create(DateTime.Now, list);
            };
            if (clipFindNow) { ask(); return; }
            clipFinding.Add(id);
            new Thread(() =>
            {
                ask();
                Dispatcher.BeginInvoke(new Action(() => { clipFinding.Remove(id); if (sel != null && sel.Id == id) ShowCaptures(sel); }));
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }

        // ---- the card
        void ShowCaptures(Game g)
        {
            if (capCard == null) return;
            bool clipsApp = Family.Installed("Clips");
            if (g == null || (SteamAppId(g) == null && !clipsApp) || g.Source == "rom") { capCard.Visibility = Visibility.Collapsed; return; }
            if (capFor != g.Id) { capFor = g.Id; capShow = "all"; capAll = false; }
            string clipDir; var shots = ShotsOf(g); var clips = ClipsOf(g, out clipDir); var shotDir = ShotFolder(g);
            capCard.Visibility = Visibility.Visible;
            var sp = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            if (shots.Count > 0 && clips.Count > 0)
            {
                var pills = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var o in new[] { Tuple.Create("all", "All " + (shots.Count + clips.Count)), Tuple.Create("shot", "Screenshots " + shots.Count), Tuple.Create("clip", "Clips " + clips.Count) })
                {
                    var key = o.Item1;
                    var p = new SwitchToggle { Content = new TextBlock { Text = o.Item2 }, Style = (Style)FindResource("Pill"), Margin = new Thickness(4, 0, 0, 0), IsChecked = capShow == key, Padding = new Thickness(10, 3, 10, 4), FontSize = 11.5 };
                    p.Click += (s, e) => { capShow = key; capAll = false; ShowCaptures(sel); };
                    pills.Children.Add(p);
                }
                DockPanel.SetDock(pills, Dock.Right); head.Children.Add(pills);
            }
            else
            {
                var count = new TextBlock { FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center,
                    Text = shots.Count > 0 ? (shots.Count == 1 ? "1 screenshot" : shots.Count + " screenshots") : clips.Count > 0 ? (clips.Count == 1 ? "1 clip" : clips.Count + " clips") : "" };
                DockPanel.SetDock(count, Dock.Right); head.Children.Add(count);
            }
            var hl = Label11("CAPTURES"); hl.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(hl);
            sp.Children.Add(head);
            var items = (capShow == "shot" ? shots : capShow == "clip" ? clips : shots.Concat(clips).OrderByDescending(x => x.When).ToList());
            if (items.Count == 0)
            {
                var say = SteamAppId(g) != null && clipsApp ? "No screenshots or clips of " + g.Name + " yet. F12 takes a screenshot in a Steam game; Hallow Clips saves clips." :
                    SteamAppId(g) != null ? "No screenshots of " + g.Name + " yet. Press F12 in the game - Steam keeps them on this PC." :
                    "No clips of " + g.Name + " yet. Hallow Clips saves them while you play.";
                sp.Children.Add(MutedText(say, 12));
            }
            int show = capAll ? Math.Min(items.Count, 60) : Math.Min(items.Count, 8);
            var grid = new WrapPanel { Margin = new Thickness(-4, 0, -4, 0) };
            foreach (var it in items.Take(show)) grid.Children.Add(CaptureTile(it));
            if (show > 0) sp.Children.Add(grid);
            var foot = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var acts = new WrapPanel();
            if (items.Count > 8)
            {
                var more = GhostText(capAll ? "Fewer" : "Show all " + items.Count, capAll ? "Only the newest 8" : "Every one of them (up to 60 here - the folder has them all)");
                more.Click += (s, e) => { capAll = !capAll; ShowCaptures(sel); }; acts.Children.Add(more);
            }
            if (shotDir != null) { var b = GhostText("Screenshots folder", "Open Steam's screenshots folder for " + g.Name); b.Click += (s, e) => OpenCapture(shotDir, true); acts.Children.Add(b); }
            if (clipDir != null) { var b = GhostText("Clips folder", "Open the Hallow Clips folder" + (Path.GetFileName(clipDir) == Captures.Safe(g.Name) ? " for " + g.Name : "")); b.Click += (s, e) => OpenCapture(clipDir, true); acts.Children.Add(b); }
            if (acts.Children.Count > 0) acts.Children.OfType<Button>().First().Margin = new Thickness(-10, 0, 6, 0);
            foot.Children.Add(acts);
            sp.Children.Add(foot);
            var note = MutedText("From Steam and Hallow Clips on this PC - only read, nothing is uploaded.", 11); note.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(note);
            capCard.Child = sp;
        }
        FrameworkElement CaptureTile(CaptureItem it)
        {
            const double W = 168, H = 94;
            var t = new Border { Width = W, Height = H, Margin = new Thickness(4), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand, Background = (Brush)FindResource("PanelHi"), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent,
                ToolTip = (it.Kind == "clip" ? (string.IsNullOrEmpty(it.Title) ? "Clip" : it.Title) : "Screenshot") + "  ·  " + (it.When == DateTime.MinValue ? Path.GetFileName(it.File) : it.When.ToString("ddd d MMM yyyy, HH:mm")) +
                    (it.Seconds > 0 ? "  ·  " + (int)Math.Round(it.Seconds) + " s" : "") + "\nClick to open" + (it.Kind == "clip" ? " - right-click to show it in its folder" : " - right-click to show it in its folder") };
            var gi = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, W - 4, H - 4), 9, 9) };
            var src = Img(it.Thumb ?? (it.Kind == "shot" ? it.File : null), 340);
            if (src != null) gi.Children.Add(new Image { Source = src, Stretch = Stretch.UniformToFill });
            else if (it.Kind != "clip") { var fi = Icons.Make("image", 20, (Brush)FindResource("Muted")); fi.HorizontalAlignment = HorizontalAlignment.Center; fi.VerticalAlignment = VerticalAlignment.Center; gi.Children.Add(fi); }
            if (it.Kind == "clip")
            {
                var pl = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(Color.FromArgb(170, 0x0B, 0x0C, 0x0E)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Child = Icons.Make("play", 10, Brushes.White) };
                ((FrameworkElement)pl.Child).Margin = new Thickness(2, 0, 0, 0);
                gi.Children.Add(pl);
                if (it.Seconds > 0) gi.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(190, 0x0B, 0x0C, 0x0E)), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(0, 0, 5, 5),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = new TextBlock { Text = (int)Math.Round(it.Seconds) + "s", FontSize = 10, Foreground = Brushes.White } });
            }
            t.Child = gi;
            t.MouseEnter += (s, e) => t.BorderBrush = B("#F07820"); t.MouseLeave += (s, e) => t.BorderBrush = Brushes.Transparent;
            var f = it.File;
            t.MouseLeftButtonUp += (s, e) => OpenCapture(f, false);
            var m = new ContextMenu();
            m.Items.Add(MI("Open", it.Kind == "clip" ? "play" : "image", () => OpenCapture(f, false)));
            m.Items.Add(MI("Show in folder", "folder-open", () => OpenCapture(f, true)));
            t.ContextMenu = m;
            return t;
        }
        // opens a picture / clip in its default app, or shows a folder (for a file: its folder with it selected)
        void OpenCapture(string path, bool folder)
        {
            if (openCapture != null) { openCapture(path, folder); return; }
            try
            {
                if (folder && File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (folder && Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
                else if (File.Exists(path)) OpenUrl(path);
                else Status("That file isn't there any more.");
            }
            catch { }
        }
    }
}
