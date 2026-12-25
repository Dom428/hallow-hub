// Hallow Hub v2.36 - checks for Captures (Steam screenshots and Hallow Clips clips on a game's page), Up next, the monthly recap and
// Year in review, healthy play reminders, Library cleanup on Storage and Big Picture's new cards - run by --snap into
// games-236-checks.txt ("ok" / "FAIL" per line, the count at the end), and the 2.36 snapshots. Made-up Steam screenshots folders, a
// made-up Hallow Clips (a status file and a test pipe in a folder of its own), made-up playtime, sessions and statuses, made-up game
// folders for the cleanup - never your Steam userdata, Clips, Pictures, clipboard or games.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public partial class HubWindow
    {
        // the Library note is made of runs (a bold title and the rest), so TextBlock.Text reads "" - join the runs
        string NoteText236() { return string.Concat(recapNoteText.Inlines.OfType<System.Windows.Documents.Run>().Select(x => x.Text)); }
        static T Clone236<T>(T o)
        {
            var ser = new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var ms = new MemoryStream()) { ser.WriteObject(ms, o); ms.Position = 0; return (T)ser.ReadObject(ms); }
        }
        static void MakeJpg(string path, int w, int h, string colour)
        {
            if (File.Exists(path)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var c = (Color)ColorConverter.ConvertFromString(colour);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(c, Color.FromRgb((byte)(c.R / 3), (byte)(c.G / 3), (byte)(c.B / 3)), 70), null, new Rect(0, 0, w, h));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), null, new Point(w * 0.7, h * 0.3), h * 0.12, h * 0.12);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), null, new Rect(0, h * 0.72, w, h * 0.28));
            }
            var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 80 }; enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) enc.Save(f);
        }
        // ---- a made-up Steam folder with screenshots: account 3 (the signed-in one in tests) and account 4
        static string Shots236()
        {
            var root = Path.Combine(TestRoot, "steam236");
            var cols = new[] { "#2E7D5B", "#4A5AC8", "#B0503A", "#7A4AA8", "#2A8CA0", "#A08A2A" };
            Func<int, string, string> dir = (acc, app) => Path.Combine(root, "userdata", acc.ToString(), "760", "remote", app, "screenshots");
            var ds = dir(3, "2507950");
            for (int i = 0; i < 3; i++)
            {
                var f = Path.Combine(ds, "20261" + (101 + i) + "201500_1.jpg"); MakeJpg(f, 1280, 720, cols[i]);
                File.SetLastWriteTime(f, new DateTime(2026, 11, 1 + i * 5, 20, 15, 0));
                if (i < 2) MakeJpg(Path.Combine(ds, "thumbnails", Path.GetFileName(f)), 200, 113, cols[i]);
            }
            if (!File.Exists(Path.Combine(ds, "notes.txt"))) File.WriteAllText(Path.Combine(ds, "notes.txt"), "not a picture");
            MakeJpg(Path.Combine(dir(4, "2507950"), "20260101120000_1.jpg"), 640, 360, "#808080");   // another account's
            var lo = dir(3, "1966720");
            for (int i = 0; i < 10; i++) { var f = Path.Combine(lo, "2026100" + i + "_shot.jpg"); MakeJpg(f, 640, 360, cols[i % cols.Length]); File.SetLastWriteTime(f, new DateTime(2026, 10, 1 + i, 21, 0, 0)); }
            return root;
        }
        // ---- a made-up Hallow Clips: installed (an empty exe), its status.json (3 clips: 2 of Delta Shift - one only by its folder) and thumbnails
        static string Clips236(string runRoot236)
        {
            var root = Path.Combine(runRoot236, "clips236");
            var exe = Path.Combine(root, @"Programs\Hallow Clips\HallowClips.exe"); if (!File.Exists(exe)) { Directory.CreateDirectory(Path.GetDirectoryName(exe)); File.WriteAllBytes(exe, new byte[1]); }
            var lib = Path.Combine(root, "Clips"); var dsDir = Path.Combine(lib, "Delta Shift"); var loDir = Path.Combine(lib, "Lethal Orbit");
            Directory.CreateDirectory(dsDir); Directory.CreateDirectory(loDir);
            Action<string> clip = p => { if (!File.Exists(p)) File.WriteAllBytes(p, new byte[2048]); };
            var c1 = Path.Combine(dsDir, "Delta Shift 2026-11-28 21-40-02.mp4"); var c2 = Path.Combine(dsDir, "Delta Shift 2026-11-20 19-02-11.mp4"); var c3 = Path.Combine(loDir, "Lethal Orbit 2026-11-25 22-10-00.mp4");
            var old = Path.Combine(dsDir, "Delta Shift 2026-09-02 18-00-00.mp4");
            foreach (var c in new[] { c1, c2, c3, old }) clip(c);
            var thumbs = Path.Combine(root, @"HallowClips\thumbs");
            MakeJpg(Path.Combine(thumbs, Path.GetFileNameWithoutExtension(c1) + ".jpg"), 256, 144, "#C8503A");
            MakeJpg(Path.Combine(thumbs, Path.GetFileNameWithoutExtension(old) + ".jpg"), 256, 144, "#3A8CC8");   // the older one's: found by its name
            Func<string, string> js = s => s.Replace("\\", "\\\\");
            var st = "{\"app\":\"Clips\",\"running\":true,\"folder\":\"" + js(lib) + "\",\"clips\":[" +
                "{\"file\":\"" + js(c1) + "\",\"game\":\"Delta Shift\",\"time\":\"2026-11-28T21:40:02\",\"durationSec\":30,\"title\":\"Triple\",\"thumb\":\"" + js(Path.Combine(thumbs, Path.GetFileNameWithoutExtension(c1) + ".jpg")) + "\",\"favorite\":true}," +
                "{\"file\":\"" + js(c2) + "\",\"game\":\"Delta Shift Beta\",\"installDir\":\"" + js(Path.Combine(runRoot236, "Games", "Delta Shift")) + "\",\"time\":\"2026-11-20T19:02:11\",\"durationSec\":45.5}," +
                "{\"file\":\"" + js(c3) + "\",\"game\":\"Lethal Orbit\",\"time\":\"2026-11-25T22:10:00\",\"durationSec\":20}]}";
            Directory.CreateDirectory(Path.Combine(root, "HallowClips")); File.WriteAllText(Path.Combine(root, @"HallowClips\status.json"), st);
            return root;
        }
        // its test pipe: answers "find <name>" with an older clip of that game (and one already in its status)
        class FakeClips : IDisposable
        {
            public readonly List<string> Got = new List<string>(); volatile bool stop; readonly Thread t; readonly string name = Family.PipeName("Clips"); readonly string answer;
            public FakeClips(string answer)
            {
                this.answer = answer;
                t = new Thread(Loop) { IsBackground = true, Name = "fake Clips (checks)" }; t.Start();
                for (int i = 0; i < 40 && !Family.Running("Clips"); i++) Thread.Sleep(50);
            }
            void Loop()
            {
                while (!stop)
                {
                    try
                    {
                        using (var s = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte))
                        {
                            s.WaitForConnection(); if (stop) return;
                            var buf = new List<byte>(); int b;
                            while ((b = s.ReadByte()) >= 0 && b != '\n' && buf.Count < 4096) buf.Add((byte)b);
                            var line = Encoding.UTF8.GetString(buf.ToArray()).Trim(); lock (Got) Got.Add(line);
                            var reply = Encoding.UTF8.GetBytes((line.StartsWith("find ") ? "ok " + answer : "ok") + "\n"); s.Write(reply, 0, reply.Length); s.Flush();
                            try { s.WaitForPipeDrain(); } catch { }
                        }
                    }
                    catch { Thread.Sleep(50); }
                }
            }
            public void Dispose()
            {
                stop = true;
                try { using (var c = new NamedPipeClientStream(".", name, PipeDirection.InOut)) c.Connect(500); } catch { }
                t.Join(2000);
            }
        }
        static string FindAnswer(string clipsRoot)
        {
            var lib = Path.Combine(clipsRoot, "Clips"); Func<string, string> js = s => s.Replace("\\", "\\\\");
            return "{\"query\":\"Delta Shift\",\"clips\":[{\"file\":\"" + js(Path.Combine(lib, @"Delta Shift\Delta Shift 2026-09-02 18-00-00.mp4")) + "\",\"game\":\"Delta Shift\",\"time\":\"2026-09-02T18:00:00\",\"sizeBytes\":2048}," +
                "{\"file\":\"" + js(Path.Combine(lib, @"Delta Shift\Delta Shift 2026-11-28 21-40-02.mp4")) + "\",\"game\":\"Delta Shift\",\"time\":\"2026-11-28T21:40:02\"}," +
                "{\"file\":\"" + js(Path.Combine(lib, @"Lethal Orbit\Lethal Orbit 2026-11-25 22-10-00.mp4")) + "\",\"game\":\"Lethal Orbit\",\"time\":\"2026-11-25T22:10:00\"}]}";
        }

        // ---- made-up games for the cleanup: folders in the test folder (one without any .exe, one whose .exe is gone, a big old one...)
        List<Game> Cleanup236(out string root)
        {
            var cr = Path.Combine(TestRoot, "cleanup236"); root = cr;
            Func<string, string> d = n => { var p = Path.Combine(cr, n); Directory.CreateDirectory(p); return p; };
            var rr = d("Rusty Rails"); if (!File.Exists(Path.Combine(rr, "data.pak"))) File.WriteAllBytes(Path.Combine(rr, "data.pak"), new byte[64]);
            var nd = d("Neon Drift"); if (!File.Exists(Path.Combine(nd, "uninstall.exe"))) File.WriteAllBytes(Path.Combine(nd, "uninstall.exe"), new byte[64]);
            var og = d("Old Giant"); if (!File.Exists(Path.Combine(og, @"bin\OldGiant.exe"))) { Directory.CreateDirectory(Path.Combine(og, "bin")); File.WriteAllBytes(Path.Combine(og, @"bin\OldGiant.exe"), new byte[64]); }
            var fo = d("Fresh One"); if (!File.Exists(Path.Combine(fo, "FreshOne.exe"))) File.WriteAllBytes(Path.Combine(fo, "FreshOne.exe"), new byte[64]);
            var rs = d("Rain Season"); if (!File.Exists(Path.Combine(rs, "RainSeason.exe"))) File.WriteAllBytes(Path.Combine(rs, "RainSeason.exe"), new byte[64]);
            return new List<Game> {
                new Game { Id = "steam:3200001", Name = "Rusty Rails", Source = "steam", InstallDir = rr, Launch = "", SizeBytes = 14L << 30, Drive = "D:" },
                new Game { Id = "custom:neon-drift", Name = "Neon Drift", Source = "custom", InstallDir = nd, Launch = Path.Combine(nd, "NeonDrift.exe"), SizeBytes = 3L << 30, Drive = "D:" },
                new Game { Id = "steam:3200003", Name = "Old Giant", Source = "steam", InstallDir = og, Launch = "", SizeBytes = 48L << 30, Drive = "D:" },
                new Game { Id = "steam:3200004", Name = "Fresh One", Source = "steam", InstallDir = fo, Launch = "", SizeBytes = 20L << 30, Drive = "C:" },
                new Game { Id = "steam:3200005", Name = "Rain Season", Source = "steam", InstallDir = rs, Launch = "", SizeBytes = 8L << 30, Drive = "C:" } };
        }
        void CleanupPlaytime236()
        {
            S.For("steam:3200003").LastPlayed = DateTime.Now.AddDays(-250).ToString("o"); S.For("steam:3200003").Minutes = 900;
            S.For("steam:3200004").LastPlayed = DateTime.Now.AddDays(-2).ToString("o"); S.For("steam:3200004").Minutes = 300;
            S.For("steam:3200005").LastPlayed = DateTime.Now.AddDays(-90).ToString("o"); S.For("steam:3200005").Minutes = 120;
            S.For("steam:3200001").LastPlayed = DateTime.Now.AddDays(-20).ToString("o"); S.For("steam:3200001").Minutes = 60;
            S.For("custom:neon-drift").LastPlayed = DateTime.Now.AddDays(-5).ToString("o"); S.For("custom:neon-drift").Minutes = 30;
        }

        // ---- made-up playtime for the recap: November 2026 (and a bit of October and December)
        void RecapData236()
        {
            Func<string, GameData> D = id => { var g = S.For(id); g.Days = new List<string>(); g.SessionLog = new List<string>(); g.Minutes = 0; g.Status = ""; g.StatusAt = ""; return g; };
            foreach (var g in games) D(g.Id);
            Action<GameData, string, double> day = (gd, k, m) => { gd.Days.Add(k + "=" + m.ToString(Inv)); gd.Minutes += m; };
            var ds = S.For("steam:2507950"); day(ds, "2026-10-15", 50); day(ds, "2026-11-02", 120); day(ds, "2026-11-10", 200); day(ds, "2026-11-28", 60);
            ds.SessionLog.Add(new DateTime(2026, 11, 10, 18, 0, 0).ToString("o") + "|200"); ds.SessionLog.Add(new DateTime(2026, 11, 2, 20, 0, 0).ToString("o") + "|120"); ds.SessionLog.Add(new DateTime(2026, 10, 15, 20, 0, 0).ToString("o") + "|300");
            var hp = S.For("steam:3100020"); day(hp, "2026-11-10", 90); hp.SessionLog.Add(new DateTime(2026, 11, 10, 21, 0, 0).ToString("o") + "|90");
            var ch = S.For("steam:3100040"); day(ch, "2026-11-20", 45);   // Clockwork Harbor: never played before - started in November
            var pk = S.For("steam:3100030"); day(pk, "2026-12-01", 30);
            var sr = S.For("steam:3100010"); day(sr, "2026-11-05", 70); day(sr, "2026-11-06", 40);
            var mm = S.For("epic:MoonlitMarket"); day(mm, "2026-09-20", 20); day(mm, "2026-11-12", 25);   // played before November: not "started"
            var fb = S.For("battlenet:Frostbite"); day(fb, "2026-08-10", 30); day(fb, "2026-11-14", 15);
            var tc = S.For("steam:3100050"); day(tc, "2026-11-15", 10);
            S.For("steam:1966720").Status = "beaten"; S.For("steam:1966720").StatusAt = new DateTime(2026, 11, 25, 22, 0, 0).ToString("o");
            S.For("battlenet:Frostbite").Status = "completed"; S.For("battlenet:Frostbite").StatusAt = new DateTime(2026, 10, 1, 12, 0, 0).ToString("o");
        }

        public string Checks236(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepGames = games.ToList(); var keepSel = sel; var keepFilter = S.Filter; var keepView = S.View;
            var keepData = Clone236(S.Games); var keepUp = S.UpNext.ToList(); var keepCols = S.Collections.ToList();
            var keepBreak = S.BreakMinutes; var keepLate = S.LateNudge; var keepTold = S.LateTold; var keepSeen = S.RecapNoteSeen;
            var keepRoot = SteamAchievements.Root; var keepAcc = SteamAchievements.Account; var keepSR = Captures.SteamRoot; var keepSA = Captures.Account;
            var keepOpen = GameUpdates.Open; var keepEnv = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST"); var keepClip = Collage.Clip;
            var root236 = TestRoot; FakeClips fc = null;
            try
            {
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Func<ItemsControl, string, MenuItem> item = (m, h) => m.Items.OfType<MenuItem>().FirstOrDefault(x => ((string)x.Header).StartsWith(h));
                Action<MenuItem> click = mi => mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                ShowLibrary(); S.Filter = "all"; S.View = "grid"; RebuildChips(); RebuildGrid();
                var ds = G("Delta Shift"); var lo = G("Lethal Orbit"); var hp = G("Hollow Pines");

                // ================================================================ 1. Captures
                var sroot = Shots236();
                Func<string> shotState = () => string.Join("|", Directory.GetFiles(sroot, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var shotsBefore = shotState();
                ok(Captures.SteamRoot() == Path.Combine(TestLibrary.Root, "steam") && Library.SteamPath() == null, "a test run's screenshots come from <test folder>\\steam only - never your Steam userdata");
                Captures.SteamRoot = () => sroot; Captures.Account = () => 3;
                var shots = Captures.SteamShots("2507950");
                ok(shots.Count == 3 && shots.All(x => x.Kind == "shot") && shots[0].When > shots[1].When && shots[1].When > shots[2].When, "Delta Shift's 3 Steam screenshots, newest first - not notes.txt, not the thumbnails folder, not account 4's (" + shots.Count + ")");
                ok(shots.Count(x => x.Thumb != null) == 2 && shots.Where(x => x.Thumb != null).All(x => x.Thumb.Contains(@"\thumbnails\")), "Steam's own thumbnails used where it made them (2 of 3); the picture itself otherwise");
                Captures.Account = () => null;
                ok(Captures.ShotDirs("2507950").Count == 2 && Captures.SteamShots("2507950").Count == 4, "account not known: every account's screenshots folder (2 folders, 4 pictures)");
                Captures.Account = () => 3;
                ok(Captures.SteamShots("4242").Count == 0 && Captures.ShotDirs("4242").Count == 0, "a game without screenshots: none, no folder");
                var opened = new List<string>(); openCapture = (p, f) => opened.Add((f ? "folder " : "open ") + p);
                Select(ds);
                ok(capCard.Visibility == Visibility.Visible && AllText(capCard).Contains("CAPTURES") && AllText(capCard).Contains("3 screenshots"), "the Captures card on Delta Shift's page: " + AllText(capCard).Substring(0, Math.Min(60, AllText(capCard).Length)));
                var tiles = Descend<Border>(capCard).Where(b => b.Width == 168).ToList();
                ok(tiles.Count == 3, "3 thumbnails in the grid (" + tiles.Count + ")");
                tiles[0].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                ok(opened.Count == 1 && opened[0] == "open " + shots[0].File, "a click opens the newest picture in your default viewer (recorded here: " + Path.GetFileName(opened[0].Substring(5)) + ")");
                var sf = Descend<Button>(capCard).FirstOrDefault(b => (b.Content as string) == "Screenshots folder");
                ok(sf != null, "Screenshots folder is offered");
                if (sf != null) { sf.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); ok(opened.Last() == "folder " + Captures.ShotDirs("2507950")[0], "Screenshots folder opens Steam's folder for the game"); }
                Select(lo);
                ok(Descend<Border>(capCard).Count(b => b.Width == 168) == 8 && Descend<Button>(capCard).Any(b => (b.Content as string) == "Show all 10"), "10 screenshots: the newest 8, and Show all 10");
                click2(Descend<Button>(capCard).First(b => (b.Content as string) == "Show all 10"));
                ok(Descend<Border>(capCard).Count(b => b.Width == 168) == 10 && Descend<Button>(capCard).Any(b => (b.Content as string) == "Fewer"), "Show all: all 10, and Fewer");
                Select(hp);
                ok(capCard.Visibility == Visibility.Visible && AllText(capCard).Contains("No screenshots of Hollow Pines yet"), "a Steam game with none yet says how to take one");
                Select(G("Quiet Signal"));
                ok(capCard.Visibility == Visibility.Collapsed, "a game that isn't on Steam, with Hallow Clips not installed: no card");
                // ---- Hallow Clips (a made-up one in a folder of its own)
                var croot = Clips236(root236);
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", croot);
                string cdir; var cl = ClipsOf(ds, out cdir);
                ok(cl.Count == 2 && cl[0].File.EndsWith("21-40-02.mp4") && cl[1].File.EndsWith("19-02-11.mp4") && cl.All(x => x.Kind == "clip"), "Clips not running: its status gives Delta Shift's 2 clips - one by name, one by its install folder - not Lethal Orbit's (" + cl.Count + ")");
                ok(cdir == Path.Combine(croot, "Clips", "Delta Shift"), "Clips folder: the game's own folder in Clips' folder");
                ok(cl[0].Thumb != null && cl[0].Seconds == 30 && cl[1].Seconds == 45.5, "its thumbnail and length from Clips");
                fc = new FakeClips(FindAnswer(croot)); clipFindNow = true; lock (clipFinds) clipFinds.Clear();
                ClipsOf(ds, out cdir); cl = ClipsOf(ds, out cdir);
                ok(fc.Got.Contains("find Delta Shift") && cl.Count == 3 && cl[2].File.EndsWith("2026-09-02 18-00-00.mp4") && cl[2].Thumb != null && cl[2].Thumb.EndsWith("Delta Shift 2026-09-02 18-00-00.jpg"),
                    "Clips running: \"find Delta Shift\" over its pipe adds the older clip (no repeats, not other games'), with its thumbnail by name (" + cl.Count + ")");
                Select(ds);
                ok(AllText(capCard).Contains("All 6") && AllText(capCard).Contains("Screenshots 3") && AllText(capCard).Contains("Clips 3") && Descend<Border>(capCard).Count(b => b.Width == 168) == 6, "screenshots and clips together, newest first, with All / Screenshots / Clips");
                capShow = "clip"; ShowCaptures(sel);
                var ctiles = Descend<Border>(capCard).Where(b => b.Width == 168).ToList();
                ok(ctiles.Count == 3, "Clips only: 3");
                ctiles[0].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                ok(opened.Last() == "open " + cl[0].File, "a clip opens in your default player");
                var cf = Descend<Button>(capCard).FirstOrDefault(b => (b.Content as string) == "Clips folder"); if (cf != null) cf.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(cf != null && opened.Last() == "folder " + cdir, "Clips folder opens it");
                capShow = "all"; clipFindNow = false; fc.Dispose(); fc = null; lock (clipFinds) clipFinds.Clear();
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                ok(shotState() == shotsBefore, "the screenshots folders are only read - all files unchanged");
                Captures.SteamRoot = keepSR; Captures.Account = keepSA; openCapture = null;

                // ================================================================ 2. Up next
                S.UpNext.Clear(); ClearPicks(); lastBulk = null; S.Filter = "all"; RebuildChips(); RebuildGrid();
                foreach (var g in games) S.For(g.Id).Status = "";   // earlier snapshots left some Beaten - a beaten game never joins Up next by a bulk change
                ok(upNextShelf.Visibility == Visibility.Collapsed, "nothing on Up next: no shelf");
                var add = item(Menu(hp), "Add to Up next"); ok(add != null, "\"Add to Up next\" in a game's menu (and the page's More menu: " + (item(GameMenu(hp), "Add to Up next") != null) + ")");
                click(add); ok(S.UpNext.SequenceEqual(new[] { hp.Id }) && item(Menu(hp), "Remove from Up next") != null, "added - the menu says Remove from Up next now");
                ok(upNextShelf.Visibility == Visibility.Visible && upNextRow.Children.Count == 1, "the Up next shelf shows on the Library home");
                var vis = Visible(); var pick = new[] { vis[0], vis[2], vis[4] }.Where(x => x != hp).Take(3).ToList();
                foreach (var p in pick) ClickGame(p, ModifierKeys.Control);
                click(item(UpNextMenu(), "Add to Up next"));
                ok(S.UpNext.Count == 1 + pick.Count && S.UpNext.Skip(1).SequenceEqual(pick.Select(x => x.Id)) && lastBulk != null, "the bulk bar's Up next: the picked games at the end, in the library's order (" + string.Join(", ", UpNextGames().Select(x => x.Name)) + ")" + (S.UpNext.Count == 1 + pick.Count ? "" : " picked: " + string.Join(", ", pick.Select(x => x.Id)) + " queue: " + string.Join(", ", S.UpNext)));
                ok(bulkNextBtn.Visibility == Visibility.Visible || picked.Count == 0, "Up next is on the bulk bar");
                UndoBulk(); ok(S.UpNext.SequenceEqual(new[] { hp.Id }), "Undo takes them off again"); ClearPicks();
                foreach (var p in pick) ClickGame(p, ModifierKeys.Control);
                click(item(UpNextMenu(), "Add to the front"));
                ok(S.UpNext.Take(pick.Count).SequenceEqual(pick.Select(x => x.Id)) && S.UpNext.Last() == hp.Id, "Add to the front of Up next: before Hollow Pines");
                ClearPicks(); lastBulk = null; RebuildGrid();
                var order0 = UpNextGames().Select(x => x.Name).ToList();
                MoveUpNext(hp.Id, 0); ok(UpNextGames()[0] == hp && upNextRow.Children.Count == order0.Count, "drag to the front (the move a drop makes): Hollow Pines is #1");
                ok(Descend<TextBlock>(upNextRow.Children[0]).Any(t => t.Text == "1") && ((Border)upNextRow.Children[0]).Tag == hp, "the shelf shows it first, numbered 1");
                MoveUpNext(hp.Id, 99); ok(UpNextGames().Last() == hp, "dropped past the end: last");
                var tm = UpNextTileMenu(hp, UpNextGames().Count - 1); click(item(tm, "Move to the front")); ok(UpNextGames()[0] == hp, "right-click > Move to the front");
                tm = UpNextTileMenu(hp, 0); click(item(tm, "Move later")); ok(UpNextGames()[1] == hp, "right-click > Move later");
                ok(!item(UpNextTileMenu(UpNextGames()[0], 0), "Move earlier").IsEnabled, "the first one can't move earlier");
                var h0 = UpNextGames()[0]; S.For(h0.Id).Hidden = true; RebuildGrid();
                ok(!UpNextGames().Contains(h0) && S.UpNext.Contains(h0.Id) && upNextRow.Children.Count == S.UpNext.Count - 1, "a hidden game isn't on the shelf but keeps its place");
                S.For(h0.Id).Hidden = false; RebuildGrid();
                S.Filter = "steam"; RebuildChips(); RebuildGrid(); ok(upNextShelf.Visibility == Visibility.Collapsed, "a filter on: the shelf steps aside (like Continue playing)");
                S.Filter = "all"; RebuildChips(); RebuildGrid();
                // beating a game offers the next one
                var first = UpNextGames()[0]; var second = UpNextGames()[1];
                Select(first); statusBox.SelectedItem = statusBox.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == "beaten");
                ok(S.For(first.Id).Status == "beaten" && !S.UpNext.Contains(first.Id) && !string.IsNullOrEmpty(S.For(first.Id).StatusAt), "Beaten: off Up next, and when is remembered");
                ok(upNextOffer.Visibility == Visibility.Visible && RunsOf(upNextOfferText).Contains("Up next: " + second.Name), "its page offers the next one: \"" + RunsOf(upNextOfferText) + "\"" + (upNextOffer.Visibility == Visibility.Visible ? "" : " [hidden; for " + offerFor + ", next " + offerNext + ", sel " + (sel == null ? "-" : sel.Id) + ", queue " + string.Join(",", S.UpNext) + "]"));
                ok(statusText.Text.StartsWith("Nice - " + first.Name), "and says so: " + statusText.Text);
                upNextOfferOpen.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(sel == second && upNextOffer.Visibility == Visibility.Collapsed, "Open: the next game's page");
                var st2 = S.For(second.Id).Status ?? ""; ClickGame(second, ModifierKeys.Control); click(item(StatusMenu(), "Completed"));
                ok(!S.UpNext.Contains(second.Id) && S.For(second.Id).Status == "completed", "bulk Completed takes it off Up next too");
                UndoBulk(); ok(S.UpNext.Contains(second.Id) && (S.For(second.Id).Status ?? "") == st2, "Undo: back on Up next, status as before");
                ClearPicks(); lastBulk = null;
                // saved and loaded
                var oldJson = "{\"Games\":{\"steam:1\":{\"Minutes\":60,\"Status\":\"beaten\"}},\"BreakMinutes\":90,\"View\":\"list\"}";
                HubSettings olds; using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(oldJson))) olds = (HubSettings)new DataContractJsonSerializer(typeof(HubSettings), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(ms);
                ok(olds.UpNext != null && olds.UpNext.Count == 0 && olds.LateNudge == "" && olds.LateTold == "" && olds.RecapNoteSeen == "" && olds.BreakMinutes == 90 && olds.Games["steam:1"].StatusAt == "" && olds.Games["steam:1"].Status == "beaten" && olds.View == "list",
                    "a 2.35 hub.json loads: Up next empty, late nudge off, the break reminder as it was (90), statuses kept");
                var rt = new HubSettings(); rt.UpNext = new List<string> { "a", "b" }; rt.LateNudge = "23:30"; rt.For("x").StatusAt = "2026-11-25T22:00:00";
                var back = Clone236(rt);
                ok(back.UpNext.SequenceEqual(new[] { "a", "b" }) && back.LateNudge == "23:30" && back.For("x").StatusAt == "2026-11-25T22:00:00", "Up next (in order), the nudge time and status dates are saved in hub.json");
                var fresh = new HubSettings(); ok(fresh.BreakMinutes == 0 && fresh.LateNudge == "" && fresh.UpNext.Count == 0, "a new hub.json: healthy play reminders off, Up next empty");

                // ================================================================ 3. Recap
                S.Games = Clone236(keepData); RecapData236(); snapNow = new DateTime(2026, 12, 3, 20, 0, 0);
                var ach = Path.Combine(root236, "steam-recap236"); MakeLibraryStats(ach, new DateTime(2026, 11, 20, 12, 0, 0));
                SteamAchievements.Root = () => ach; SteamAchievements.Account = () => 3; SteamAchievements.Forget();
                var nov = Recap("last");
                ok(nov.Title == "Your November in games" && nov.Key == "2026-11" && nov.From == new DateTime(2026, 11, 1) && nov.To == new DateTime(2026, 12, 1), "last month: " + nov.Title + " (" + nov.Range + ")");
                double novMin = 120 + 200 + 60 + 90 + 45 + 70 + 40 + 25 + 15 + 10;
                ok(Math.Abs(nov.Minutes - novMin) < 0.01 && nov.DaysPlayed == 9, "hours: " + HubSettings.Duration(nov.Minutes) + " on " + nov.DaysPlayed + " days (10 Nov had two games; October and December left out)");
                ok(nov.Top.Count == 5 && nov.Top[0].Item1 == ds && nov.Top[0].Item2 == 380 && nov.Top[1].Item1.Name == "Starfall Rangers" && nov.Top[2].Item1 == hp, "top 5: " + string.Join(", ", nov.Top.Select(x => x.Item1.Name + " " + HubSettings.Duration(x.Item2))));
                ok(nov.LongGame == ds && nov.LongMin == 200 && nov.LongAt.Day == 10, "longest session: Delta Shift, 200 min on 10 Nov (October's longer one doesn't count)");
                ok(nov.BestDay == new DateTime(2026, 11, 10) && nov.BestMin == 290, "most played day: " + nov.BestDay.ToString("ddd d MMM") + ", " + HubSettings.Duration(nov.BestMin) + " (two games that day)");
                ok(nov.Started.Count == 1 && nov.Started[0].Name == "Clockwork Harbor", "new games started: " + Names(nov.Started, 5) + " - not Delta Shift (played in October) or games Steam says you played before");
                ok(nov.Beaten.Count == 1 && nov.Beaten[0] == lo, "games beaten: " + Names(nov.Beaten, 5) + " (Frostbite was completed in October)");
                int expAch = 0, expGames = 0;
                foreach (var g in games) { var a = AchKnown(g); if (a == null) continue; int n = a.All.Count(x => x.Unlocked && x.When >= new DateTime(2026, 11, 1) && x.When < new DateTime(2026, 12, 1)); if (n > 0) { expAch += n; expGames++; } }
                ok(nov.Achievements == expAch && expAch > 0 && nov.AchGames == expGames, "achievements unlocked in November (Steam's files, as on a game's page): " + nov.Achievements + " in " + nov.AchGames + " games");
                var dec = Recap("month");
                ok(dec.Title == "Your December in games" && dec.Minutes == 30 && dec.Range.EndsWith("(so far)") && dec.Top.Count == 1, "this month so far: " + HubSettings.Duration(dec.Minutes) + ", " + dec.Range);
                var yr = Recap("year");
                ok(yr.Title == "Your 2026 in games" && Math.Abs(yr.Minutes - (novMin + 50 + 30 + 20 + 30)) < 0.01 && yr.Beaten.Count == 2 && yr.LongMin == 300, "this year: " + HubSettings.Duration(yr.Minutes) + ", 2 beaten, longest 300 min (October's)");
                ok(RecapPeriod("lastyear", new DateTime(2027, 1, 4)).Title == "Your 2026 in games" && RecapPeriod("last", new DateTime(2027, 1, 4)).Title == "Your December 2026 in games", "January: last year's review, and last month says its year");
                // on the Stats page
                recapMode = "last"; statsMode = "days"; FillStats();
                var rc = statsBody.Children.OfType<Border>().FirstOrDefault(b => AllText(b).Contains("RECAP"));
                ok(rc != null && AllText(rc).Contains("Your November in games") && AllText(rc).Contains("Longest session") && AllText(rc).Contains("Clockwork Harbor") && AllText(rc).Contains("Lethal Orbit"), "Stats: the recap card with the top 5 and the facts");
                ok(rc != null && Descend<ToggleButton>(rc).Select(x => AllText(x)).SequenceEqual(new[] { "This month", "November", "This year" }), "This month / November / This year");
                // the share picture
                Collage.Copied.Clear();
                var bmp = RecapPicture(nov);
                ok(bmp.PixelWidth == 32 * 2 + 5 * 150 + 4 * 14 && bmp.PixelHeight > 500, "the picture: " + bmp.PixelWidth + " x " + bmp.PixelHeight + " px, the top 5 covers and the facts");
                var rw = BuildRecapShare(nov);
                ok(Collage.Copied.Count == 0, "opening Share: nothing copied on its own");
                var saved = SaveRecap(new DateTime(2026, 12, 3, 20, 30, 0));
                ok(saved != null && saved.StartsWith(Path.Combine(root236, "Pictures", "Hallow")) && Path.GetFileName(saved) == "Hallow Hub - November 2026 in games - 2026-12-03 2030.png" && File.Exists(saved), "Save picture: Pictures\\Hallow (the test folder's): " + Path.GetFileName(saved ?? "-"));
                try { if (saved != null) File.Delete(saved); } catch { }
                recapCopy.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(Collage.Copied.Count == 1 && recapNote.Text.StartsWith("Copied"), "Copy (clicked): copied - recorded here, the real clipboard is never touched");
                recapWin = null;
                // the note on the Library
                S.RecapNoteSeen = ""; S.Filter = "all"; RebuildGrid();
                ok(recapNoteBar.Visibility == Visibility.Visible && NoteText236().StartsWith("Your November in games") && NoteText236().Contains("mostly Delta Shift"), "3 Dec: \"" + NoteText236() + "\" on the Library");
                S.Filter = "steam"; RebuildGrid(); ok(recapNoteBar.Visibility == Visibility.Collapsed, "not with a filter on"); S.Filter = "all"; RebuildGrid();
                var closeNote = Descend<Button>(recapNoteBar).First(b => (b.Content as string) == "x"); closeNote.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(recapNoteBar.Visibility == Visibility.Collapsed && S.RecapNoteSeen == "2026-11", "closed: gone, and it doesn't come back for November");
                S.RecapNoteSeen = ""; snapNow = new DateTime(2026, 12, 9, 20, 0, 0); RebuildGrid(); ok(recapNoteBar.Visibility == Visibility.Collapsed, "after the first week: no note");
                snapNow = new DateTime(2027, 1, 2, 10, 0, 0); var jan = RecapNoteData(); ok(jan != null && jan.Mode == "lastyear" && jan.Key == "2026", "2 January: \"" + (jan == null ? "-" : jan.Title) + "\"");
                snapNow = new DateTime(2026, 12, 3, 20, 0, 0); RebuildGrid();
                var see = Descend<Button>(recapNoteBar).First(b => (b.Content as string) == "See your recap"); see.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(statsPanel.Visibility == Visibility.Visible && recapMode == "last" && S.RecapNoteSeen == "2026-11", "See your recap: Stats, on November");
                statsBtn.IsChecked = false; ShowLibrary();
                SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Forget(); snapNow = null; recapMode = "month";

                // ================================================================ 4. Healthy play
                S.LateNudge = "23:00"; S.LateTold = ""; var playing = new List<string> { "Delta Shift" };
                ok(LateNudgeDue(new DateTime(2026, 12, 1, 22, 59, 0), playing) == null, "22:59 with a 23:00 nudge: nothing yet");
                var msg = LateNudgeDue(new DateTime(2026, 12, 1, 23, 30, 0), playing);
                ok(msg != null && msg.Contains("past 23:00") && msg.Contains("Delta Shift"), "23:30: \"" + msg + "\"");
                ok(LateNudgeDue(new DateTime(2026, 12, 2, 1, 0, 0), playing) != null && NightOf(new DateTime(2026, 12, 2, 1, 0, 0)) == "2026-12-01", "01:00 still counts as the night of the 1st");
                S.LateTold = NightOf(new DateTime(2026, 12, 1, 23, 30, 0));
                ok(LateNudgeDue(new DateTime(2026, 12, 2, 0, 40, 0), playing) == null && LateNudgeDue(new DateTime(2026, 12, 2, 23, 5, 0), playing) != null, "once a night: not again that night, again the next");
                ok(LateNudgeDue(new DateTime(2026, 12, 2, 23, 30, 0), new List<string>()) == null, "no game running: no nudge");
                S.LateNudge = "00:30"; S.LateTold = "";
                ok(LateNudgeDue(new DateTime(2026, 12, 1, 23, 59, 0), playing) == null && LateNudgeDue(new DateTime(2026, 12, 2, 0, 15, 0), playing) == null && LateNudgeDue(new DateTime(2026, 12, 2, 0, 45, 0), playing) != null && LateNudgeDue(new DateTime(2026, 12, 2, 7, 0, 0), playing) == null,
                    "a 00:30 nudge: not at 23:59 or 00:15, yes at 00:45, not in the morning");
                S.LateNudge = ""; ok(LateNudgeDue(new DateTime(2026, 12, 1, 23, 30, 0), playing) == null, "off: never");
                // the break reminder, every N minutes, through the same quiet path (a test run only records it)
                notified.Clear(); S.BreakMinutes = 30;
                var run = new Tracker.Running { Game = ds, Since = DateTime.Now.AddMinutes(-65), LastCount = DateTime.Now };
                tracker.Now["test:236"] = run; breaksTold.Clear();
                CheckReminders(); var n1 = notified.Count; CheckReminders(); var n2 = notified.Count;
                run.Since = DateTime.Now.AddMinutes(-95); breaksTold[ds.Id + "|" + run.Since.Ticks] = 2; CheckReminders(); var n3 = notified.Count;
                tracker.Now.Remove("test:236"); breaksTold.Clear();
                ok(n1 == 1 && notified[0].StartsWith("Time for a break?") && n2 == 1 && n3 == 2, "every 30 min: one reminder at 65 min, not again a moment later, the next at 95 min (" + (notified.Count > 0 ? notified[0].Split('|')[0].Trim() : "-") + ")");
                ok(notified.All(x => !x.Contains("late")), "the nudge stays off while it's off");
                S.BreakMinutes = 0; notified.Clear();
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                var stext = AllText(settingsPanel);
                ok(stext.Contains("Break reminder") && stext.Contains("Late-night nudge") && stext.Contains("never takes focus"), "Settings > While you play: Break reminder (every N minutes) and Late-night nudge, and how they show");
                var combos = Descend<ComboBox>(settingsPanel).ToList();
                var brk = combos.FirstOrDefault(c => c.Items.OfType<ComboBoxItem>().Any(i => (i.Content as string) == "Every 30 min"));
                var lat = combos.FirstOrDefault(c => c.Items.OfType<ComboBoxItem>().Any(i => (i.Content as string) == "After 23:00"));
                ok(brk != null && lat != null && ((ComboBoxItem)brk.SelectedItem).Content as string == "Off" && ((ComboBoxItem)lat.SelectedItem).Content as string == "Off", "both off by default (Every 30 min ... Every 3h; After 21:00 ... After 01:00)");
                lat.SelectedItem = lat.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == "23:30"); ok(S.LateNudge == "23:30", "picking After 23:30 saves it");
                S.LateNudge = "";

                // ================================================================ 5. Library cleanup
                string croot2; var extra = Cleanup236(out croot2);
                Func<string> cState = () => string.Join("|", Directory.GetFiles(croot2, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var cBefore = cState();
                ok(CleanupList().All(t => t.Kind != "broken"), "the made-up library's games (their folders aren't on this PC) are never called broken");
                var withC = keepGames.ToList(); withC.AddRange(extra); Apply(withC); CleanupPlaytime236();
                var tipsC = CleanupList();
                Func<string, string> kind = n => { var t = tipsC.FirstOrDefault(x => x.Copy.Name == n); return t == null ? "-" : t.Kind; };
                ok(kind("Rusty Rails") == "broken" && tipsC.First(x => x.Copy.Name == "Rusty Rails").Why.StartsWith("no game files to start"), "broken: Rusty Rails - its folder has no .exe (" + tipsC.First(x => x.Copy.Name == "Rusty Rails").Why + ")");
                ok(kind("Neon Drift") == "broken" && tipsC.First(x => x.Copy.Name == "Neon Drift").Why.StartsWith("NeonDrift.exe is missing"), "broken: Neon Drift - its .exe is gone (any size, played lately or not)");
                ok(kind("Old Giant") == "old" && tipsC.First(x => x.Copy.Name == "Old Giant").Why.Contains("8 months ago"), "big, not played for 6+ months: Old Giant (48 GB, " + tipsC.First(x => x.Copy.Name == "Old Giant").Why + ")");
                ok(kind("Rain Season") == "stale" && kind("Fresh One") == "-", "not played lately (90 days): Rain Season; played 2 days ago: Fresh One isn't suggested");
                ok(tipsC.Any(x => x.Kind == "copy" && x.Copy.Id == "epic:StarfallRangers"), "two copies: the Epic copy of Starfall Rangers you don't play (as before)");
                ok(CleanupTips().Count == tipsC.Count && CleanupTips()[0].Item1.Name == tipsC[0].Copy.Name, "Big Picture's Storage gets the same list (broken installs first)");
                storagePanel.Visibility = Visibility.Visible; FillStorage();
                var stx = AllText(storageBody);
                ok(stx.Contains("TWO COPIES OF THE SAME GAME") && stx.Contains("BROKEN INSTALLS") && stx.Contains("BIG, NOT PLAYED FOR 6+ MONTHS") && stx.Contains("NOT PLAYED LATELY") && stx.Contains("Hub never deletes game files itself"), "Storage: Library cleanup in four groups, and what Remove does");
                var reps = Descend<Button>(storageBody).Where(b => (b.Content as string) == "Repair").ToList();
                var openedU = new List<string>(); GameUpdates.Open = (t, a) => { openedU.Add((t + " " + a).Trim()); return null; };
                if (reps.Count > 0) reps[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(reps.Count == 1 && openedU.SequenceEqual(new[] { "steam://validate/3200001" }), "Repair (Steam only): Steam's Verify files for Rusty Rails (recorded: " + string.Join(", ", openedU) + ")");
                GameUpdates.Open = keepOpen;
                var removes = Descend<Button>(storageBody).Where(b => (b.Content as string) == "Remove").ToList();
                ok(removes.Count > 0 && removes.All(b => ((string)b.ToolTip).StartsWith("Uninstall through ") || (string)b.ToolTip == "Remove from Hub" || (string)b.ToolTip == "Open its folder"), "each row's Remove is the usual Uninstall through its launcher (asks first)");
                storagePanel.Visibility = Visibility.Collapsed;
                ok(cState() == cBefore, "the game folders are only looked at - all files unchanged, nothing deleted");
                Apply(keepGames.ToList());

                // ================================================================ 6. Big Picture's cards
                S.Games = Clone236(keepData); S.UpNext = new List<string> { hp.Id, lo.Id, G("Tidecaller").Id };
                S.Filter = "all"; RebuildChips(); RebuildGrid(); Select(ds);
                big = null; OpenBigPicture(); big.Width = 1920; big.Height = 1080; bigSnapStep(4);
                ok(bigCards != null && bigCards.Children.Count == 3 && AllText(bigCards).Contains("ACHIEVEMENTS") && AllText(bigCards).Contains("UP NEXT") && AllText(bigCards).Contains("THIS WEEK"), "Big Picture: achievements, Up next and this week next to the game");
                var ak = AchKnown(ds);
                ok(ak == null || AllText(bigCards).Replace("  ", " ").Contains(ak.Unlocked + " of " + ak.Total), "the achievements card: " + (ak == null ? "none" : ak.Unlocked + " of " + ak.Total));
                ok(AllText(bigCards).Contains("Hollow Pines") && AllText(bigCards).Contains("Tidecaller"), "the Up next card lists the queue");
                ok(!BigCardsFocused && BigCardsKey("left") == false, "the covers have the focus to start with (Left moves the covers)");
                BigCardsKey("up"); ok(bigCardIdx == 1 && bigFocus[1].BorderBrush.ToString() == B("#F07820").ToString(), "Up: the first Up next game has the focus (accent outline)");
                BigCardsKey("right"); ok(bigCardIdx == 2, "Right: the next one");
                BigCardsKey("a"); ok(sel == lo && !BigCardsFocused, "A: jumps to Lethal Orbit in the cover row, focus back on the covers");
                BigCardsKey("up"); BigCardsKey("left"); BigCardsKey("left"); ok(bigCardIdx == 0, "Left to the achievements card");
                BigCardsKey("back"); ok(!BigCardsFocused, "B / Down: back to the covers");
                big = null; bigCards = null; bigJump = null;

                ok(new Version(typeof(Program).Assembly.GetName().Version.ToString()) >= new Version(2, 36) && string.CompareOrdinal(Program.Version, "2.36") >= 0, "version 2.36 or later (" + typeof(Program).Assembly.GetName().Version + ")");   // v2.37: family-237-checks has the exact version
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                if (fc != null) fc.Dispose();
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Forget(); Captures.SteamRoot = keepSR; Captures.Account = keepSA;
                GameUpdates.Open = keepOpen; Collage.Clip = keepClip; openCapture = null; clipFindNow = false; snapNow = null; recapMode = "month"; recapWin = null;
                S.Games = keepData; S.UpNext = keepUp; S.Collections = keepCols; S.BreakMinutes = keepBreak; S.LateNudge = keepLate; S.LateTold = keepTold; S.RecapNoteSeen = keepSeen;
                big = null; bigCards = null; bigJump = null; bigCardIdx = -1; offerFor = null; offerNext = null; capShow = "all"; capAll = false;
                picked.Clear(); lastBulk = null; bulkShown = false; S.View = keepView; Apply(keepGames.ToList());
                if (storagePanel != null) storagePanel.Visibility = Visibility.Collapsed;
                S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        static void click2(Button b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
        static string RunsOf(TextBlock t) { return string.Concat(t.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)); }
        // every element of a type under an element (what the checks look for in the cards)
        static List<T> Descend<T>(DependencyObject root) where T : DependencyObject
        {
            var r = new List<T>(); var todo = new Stack<DependencyObject>(); todo.Push(root);
            while (todo.Count > 0)
            {
                var o = todo.Pop(); if (o is T && o != root) r.Add((T)o);
                foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) todo.Push(c);
            }
            r.Reverse(); return r;
        }

        // --snap: the 2.36 pictures, normal and narrow (dark or light by the test theme); Big Picture at 1920 x 1080
        void SnapAll236(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGames = games.ToList(); var keepSel = sel; var keepFilter = S.Filter; var keepView = S.View;
            var keepData = Clone236(S.Games); var keepUp = S.UpNext.ToList(); var keepSeen = S.RecapNoteSeen;
            var keepSR = Captures.SteamRoot; var keepSA = Captures.Account; var keepEnv = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST");
            var keepRoot = SteamAchievements.Root; var keepAcc = SteamAchievements.Account;
            var root236 = TestRoot; FakeClips fc = null;
            Action<string, double, double> shot = (name, h, hn) => { statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus(); Snap.Save(this, Path.Combine(dir, name + "-" + tag + ".png"), 1180, h); Snap.Save(this, Path.Combine(dir, name + "-narrow-" + tag + ".png"), 960, hn); };
            try
            {
                ShowLibrary(); S.Filter = "all"; S.View = "grid"; RebuildChips(); RebuildGrid();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                var ds = G("Delta Shift");
                // Captures: Delta Shift's screenshots and clips (a made-up Clips in its own folder)
                var sroot = Shots236(); Captures.SteamRoot = () => sroot; Captures.Account = () => 3;
                var croot = Clips236(root236); Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", croot);
                fc = new FakeClips(FindAnswer(croot)); clipFindNow = true; lock (clipFinds) clipFinds.Clear();
                familySig = null; Select(ds); ShowCaptures(ds); shot("captures-236", 1900, 2100);
                capShow = "clip"; ShowCaptures(ds); Snap.Save(this, Path.Combine(dir, "captures-clips-236-" + tag + ".png"), 1180, 1900); capShow = "all";
                fc.Dispose(); fc = null; clipFindNow = false; lock (clipFinds) clipFinds.Clear(); Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv); familySig = null;
                Select(G("Lethal Orbit")); shot("captures-many-236", 1900, 2100);
                Select(G("Hollow Pines")); Snap.Save(this, Path.Combine(dir, "captures-none-236-" + tag + ".png"), 1180, 1700);
                // Up next: the shelf on the Library home, the bulk bar with Up next, the offer after beating a game
                S.UpNext = new List<string> { G("Hollow Pines").Id, G("Clockwork Harbor").Id, G("Tidecaller").Id, G("Moonlit Market").Id, G("Quiet Signal").Id };
                S.RecapNoteSeen = DateTime.Today.AddMonths(-1).ToString("yyyy-MM"); RebuildGrid(); Select(ds);
                shot("upnext-shelf-236", 2700, 3000);
                var vis = Visible(); ClearPicks(); lastBulk = null; foreach (var i in new[] { 1, 3 }) ClickGame(vis[i], ModifierKeys.Control);
                gridScroll.ScrollToVerticalOffset(0); shot("bulk-upnext-236", 900, 760);
                File.WriteAllText(Path.Combine(dir, "upnext-236-menus-" + tag + ".txt"), "BULK UP NEXT: " + string.Join(" | ", UpNextMenu().Items.OfType<MenuItem>().Select(x => (string)x.Header)) +
                    "\r\nGAME MENU: " + string.Join(" | ", Menu(ds).Items.OfType<MenuItem>().Select(x => (string)x.Header)) + "\r\nTILE MENU: " + string.Join(" | ", UpNextTileMenu(G("Hollow Pines"), 0).Items.OfType<MenuItem>().Select(x => (string)x.Header)));
                ClearPicks(); lastBulk = null;
                var hp = G("Hollow Pines"); Select(hp); statusBox.SelectedItem = statusBox.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == "beaten");
                shot("upnext-offer-236", 900, 860);
                offerFor = null; offerNext = null;
                // the recap on Stats (November, this year), the share picture, the note on the Library
                S.Games = Clone236(keepData); RecapData236(); snapNow = new DateTime(2026, 12, 3, 20, 0, 0); S.RecapNoteSeen = "";
                var ach = Path.Combine(root236, "steam-recap236"); MakeLibraryStats(ach, new DateTime(2026, 11, 20, 12, 0, 0));
                SteamAchievements.Root = () => ach; SteamAchievements.Account = () => 3; SteamAchievements.Forget();
                S.UpNext = new List<string>(); RebuildGrid(); Select(ds);
                shot("recap-note-236", 2300, 2500);
                recapMode = "last"; statsMode = "days"; FillStats(); statsPanel.Visibility = Visibility.Visible; var keepMax = statsScroll.MaxHeight; statsScroll.MaxHeight = 5000;
                shot("recap-236", 1500, 1600);
                recapMode = "year"; FillStats(); shot("recap-year-236", 1500, 1600);
                statsScroll.MaxHeight = keepMax; statsPanel.Visibility = Visibility.Collapsed;
                var rw = BuildRecapShare(Recap("last")); Snap.Save(rw, Path.Combine(dir, "recap-share-236-" + tag + ".png"), 620, 0);
                { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(recapShot)); using (var f = File.Create(Path.Combine(dir, "recap-picture-236-" + tag + ".png"))) enc.Save(f); }
                { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(RecapPicture(Recap("year")))); using (var f = File.Create(Path.Combine(dir, "recap-picture-year-236-" + tag + ".png"))) enc.Save(f); }
                recapWin = null; recapMode = "month";
                // Big Picture at 1920 x 1080: the cards, then Up moved into them
                S.UpNext = new List<string> { G("Hollow Pines").Id, G("Lethal Orbit").Id, G("Tidecaller").Id, G("Clockwork Harbor").Id, G("Moonlit Market").Id };
                snapNow = null; S.Games = Clone236(keepData); SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Forget();
                RebuildGrid(); Select(ds);
                big = null; OpenBigPicture(); big.Width = 1920; big.Height = 1080; bigSnapStep(4);
                Snap.Save(big, Path.Combine(dir, "big-cards-236-" + tag + ".png"), 1920, 1080);
                BigCardsKey("up"); Snap.Save(big, Path.Combine(dir, "big-cards-focus-236-" + tag + ".png"), 1920, 1080);
                big.Width = 1600; big.Height = 900; BigCardsKey("back"); bigSnapStep(4); Snap.Save(big, Path.Combine(dir, "big-cards-1600-236-" + tag + ".png"), 1600, 900);
                big = null; bigCards = null; bigJump = null; bigCardIdx = -1;
                // the cleanup on Storage
                string croot2; var extra = Cleanup236(out croot2); var withC = keepGames.ToList(); withC.AddRange(extra); Apply(withC); CleanupPlaytime236();
                storageBtn.IsChecked = true; FillStorage(); shot("storage-cleanup-236", 1500, 1500); storageBtn.IsChecked = false;
                Apply(keepGames.ToList());
                // Settings > While you play
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-236-measure.png"), 1180, 780); GoToSection("While you play");
                Snap.Save(this, Path.Combine(dir, "settings-play-236-" + tag + ".png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-236-measure.png"), 960, 640); GoToSection("While you play");
                Snap.Save(this, Path.Combine(dir, "settings-play-236-narrow-" + tag + ".png"), 960, 640);
                try { File.Delete(Path.Combine(dir, "settings-236-measure.png")); } catch { }
                gearBtn.IsChecked = false;
            }
            finally
            {
                if (fc != null) fc.Dispose();
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                Captures.SteamRoot = keepSR; Captures.Account = keepSA; SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Forget();
                clipFindNow = false; snapNow = null; recapMode = "month"; recapWin = null; offerFor = null; offerNext = null; familySig = null;
                S.Games = keepData; S.UpNext = keepUp; S.RecapNoteSeen = keepSeen;
                big = null; bigCards = null; bigJump = null; bigCardIdx = -1; picked.Clear(); lastBulk = null; bulkShown = false; S.View = keepView;
                Apply(keepGames.ToList()); S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
