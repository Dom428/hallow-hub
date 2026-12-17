// Hallow Hub v2.33 - checks for honest Steam update states, Store / Xbox game art and the new Settings page, run by --snap into
// games-233-checks.txt ("ok" / "FAIL" per line, the count at the end), and the 2.33 snapshots. Made-up appmanifest text, made-up
// Steam settings, made-up packages drawn into the test folder, the made-up library - never Steam, the Store or WindowsApps. The
// launcher is a stub that records what would open.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HallowHub
{
    public partial class HubWindow
    {
        // the four Steam games from the brief, as made-up manifests (names changed; the numbers are the cases that matter)
        static string Acf(string id, int flags, long done, long todo, string extra)
        {
            return "\"AppState\"\n{\n\t\"appid\"\t\t\"" + id + "\"\n\t\"StateFlags\"\t\t\"" + flags + "\"\n\t\"BytesToDownload\"\t\t\"" + todo + "\"\n\t\"BytesDownloaded\"\t\t\"" + done + "\"\n" + (extra ?? "") + "}\n";
        }
        static string TestRoot { get { return TestLibrary.Root ?? Path.Combine(Path.GetTempPath(), "HallowHubSnap"); } }
        // a made-up tile picture: a rounded square in one colour with a lighter block (tests only)
        static void MakePng(string path, int w, int h, string colour)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var c = (Color)ColorConverter.ConvertFromString(colour);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                double s = Math.Min(w, h);
                dc.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect((w - s * 0.8) / 2, (h - s * 0.8) / 2, s * 0.8, s * 0.8), s * 0.12, s * 0.12);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)), null, new Rect(w / 2.0 - s * 0.18, h / 2.0 - s * 0.18, s * 0.36, s * 0.36));
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)(c.R / 2), (byte)(c.G / 2), (byte)(c.B / 2))), null, new Rect(w / 2.0 - s * 0.18, h / 2.0, s * 0.36, s * 0.18));
            }
            var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) enc.Save(f);
        }
        // made-up packages: A = an Xbox app game folder (MicrosoftGame.config), B = a Store package (AppxManifest.xml), C = nothing readable
        string MakePackages()
        {
            var root = Path.Combine(TestRoot, "packages");
            var a = Path.Combine(root, @"XboxGames\Blocky Builders Launcher\Content");
            if (!File.Exists(Path.Combine(a, "MicrosoftGame.config")))
            {
                Directory.CreateDirectory(a);
                File.WriteAllText(Path.Combine(a, "MicrosoftGame.config"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n  <Identity Name=\"Contoso.BlockyBuilders\" Publisher=\"CN=Contoso Test\" Version=\"1.0.0.0\"/>\n" +
                    "  <ShellVisuals DefaultDisplayName=\"Blocky Builders Launcher\" PublisherDisplayName=\"Contoso\" StoreLogo=\"Images\\StoreLogo.png\" Square150x150Logo=\"Images\\Logo.png\" Square44x44Logo=\"Images\\SmallLogo.png\" SplashScreenImage=\"Images\\SplashScreen.png\" BackgroundColor=\"#2F6B3A\" ForegroundText=\"light\"/>\n</Game>\n");
                MakePng(Path.Combine(a, @"Images\StoreLogo.png"), 50, 50, "#6FBF4A");
                MakePng(Path.Combine(a, @"Images\Logo.scale-100.png"), 150, 150, "#6FBF4A");
                MakePng(Path.Combine(a, @"Images\Logo.scale-200.png"), 300, 300, "#6FBF4A");
                MakePng(Path.Combine(a, @"Images\Logo.contrast-black_scale-400.png"), 600, 600, "#000000");   // high contrast: never picked
                MakePng(Path.Combine(a, @"Images\SmallLogo.png"), 44, 44, "#6FBF4A");
                MakePng(Path.Combine(a, @"Images\SplashScreen.png"), 620, 300, "#6FBF4A");
            }
            var b = Path.Combine(root, @"WindowsApps\Contoso.Starboard_1.2.0.0_x64__8wekyb3d8bbwe");
            if (!File.Exists(Path.Combine(b, "AppxManifest.xml")))
            {
                Directory.CreateDirectory(b);
                File.WriteAllText(Path.Combine(b, "AppxManifest.xml"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Package xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\" xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\">\n" +
                    "  <Identity Name=\"Contoso.Starboard\" Publisher=\"CN=Contoso Test\" Version=\"1.2.0.0\"/>\n  <Properties><DisplayName>Starboard</DisplayName><Logo>Assets\\StoreLogo.png</Logo></Properties>\n" +
                    "  <Applications><Application Id=\"App\"><uap:VisualElements DisplayName=\"Starboard\" BackgroundColor=\"transparent\" Square150x150Logo=\"Assets\\Square150x150Logo.png\" Square44x44Logo=\"Assets\\Square44x44Logo.png\">\n" +
                    "    <uap:DefaultTile Wide310x150Logo=\"Assets\\Wide310x150Logo.png\" Square310x310Logo=\"Assets\\LargeTile.png\"/>\n    <uap:SplashScreen Image=\"Assets\\SplashScreen.png\"/>\n  </uap:VisualElements></Application></Applications>\n</Package>\n");
                MakePng(Path.Combine(b, @"Assets\StoreLogo.scale-100.png"), 50, 50, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\Square150x150Logo.scale-200.png"), 300, 300, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\Square44x44Logo.targetsize-256_altform-unplated.png"), 256, 256, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\LargeTile.scale-200.png"), 620, 620, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\Wide310x150Logo.scale-200.png"), 620, 300, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\SplashScreen.scale-100.png"), 620, 300, "#5A8CF0");
                MakePng(Path.Combine(b, @"Assets\SplashScreen.scale-200.png"), 1240, 600, "#5A8CF0");
            }
            Directory.CreateDirectory(Path.Combine(root, "Locked"));   // C: a folder with nothing Hub may read
            return root;
        }
        Game TestStoreGame(string root)
        {
            var g = new Game { Id = "xbox:Contoso.BlockyBuilders", Name = "Blocky Builders Launcher", Source = "xbox", InstallDir = Path.Combine(root, @"XboxGames\Blocky Builders Launcher"), Launch = @"shell:AppsFolder\Contoso.BlockyBuilders_test!App", Drive = "C:", SizeBytes = 1L << 30 };
            StoreArt.Find(g, "Contoso.BlockyBuilders", Path.Combine(g.InstallDir, "Content"), g.InstallDir);
            return g;
        }
        static SteamDownloads TestSteamSettings()
        {
            return SteamDownloads.Parse("\"InstallConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"AutoUpdateWindowEnabled\"\t\t\"1\"\n\t\t\t\t\"AutoUpdateWindowStart\"\t\t\"1\"\n\t\t\t\t\"AutoUpdateWindowEnd\"\t\t\"5\"\n\t\t\t\t\"DownloadThrottleKbps\"\t\t\"8000\"\n\t\t\t}\n\t\t}\n\t}\n}\n",
                "\"UserLocalConfigStore\"\n{\n\t\"Downloads\"\n\t{\n\t\t\"AllowDownloadsDuringGameplay\"\t\t\"0\"\n\t}\n}\n");
        }
        // put three games of the made-up library into the brief's states (restored by the caller)
        void StatesForSnap(DateTime now)
        {
            Func<string, Game> G = n => games.First(x => x.Name == n);
            Library.SteamState(G("Lethal Orbit"), Acf("1966720", 1026, 33776980544, 66749288448, null), now.AddHours(-3), now);                // stopped halfway
            Library.SteamState(G("Pixel Kart Rally"), Acf("3100030", 6, 0, 1851027633, null), now.AddDays(-2), now);                            // never started
            Library.SteamState(G("Clockwork Harbor"), Acf("3100040", 6, 0, 0, "\t\"AutoUpdateBehavior\"\t\t\"1\"\n"), now.AddDays(-5), now);    // nothing to download
            G("Lethal Orbit").Drive = "D:";
        }

        public string Checks233(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var realOpen = GameUpdates.Open; var opened = new List<string>();
            var keepSettings = GameUpdates.SteamSettings; var keepFree = GameUpdates.FreeSpace; var keepPkg = StoreArt.PackageFolders; var keepSel = sel; var keepFilter = S.Filter;
            var keepFlags = AllCopies().ToDictionary(c => c, c => new object[] { c.NeedsUpdate, c.Updating, c.UpdatePaused, c.Progress, c.UpdKind, c.BytesDone, c.BytesTotal, c.AutoUpdate, c.Drive });
            var keepGames = games.ToList(); var keepHidden = S.ShowHidden;
            try
            {
                GameUpdates.Open = (t, ar) => { opened.Add((t + " " + ar).Trim()); return null; };
                var now = new DateTime(2026, 11, 30, 14, 0, 0);
                Func<string, DateTime, Game> acf = (body, wrote) => { var g = new Game { Id = "steam:1", Source = "steam", Drive = "D:" }; Library.SteamState(g, body, wrote, now); return g; };
                // ---- StateFlags in full
                ok(Library.FlagNames(1026) == "UpdateRequired, UpdateStarted" && Library.FlagNames(6) == "UpdateRequired, FullyInstalled" && Library.FlagNames(1048576 | 256) == "UpdateRunning, Downloading",
                    "flags in words: 1026 = " + Library.FlagNames(1026) + "; 6 = " + Library.FlagNames(6));
                var mr = acf(Acf("1", 6, 0, 1851027633, null), now.AddDays(-2));
                ok(GameUpdates.Kind(mr) == "waiting" && mr.NeedsUpdate && !mr.Updating && GameUpdates.State(mr) == "Update waiting - Steam hasn't started it  ·  1.7 GB to download",
                    "StateFlags 6, 0 of 1.8 GB (never started): \"" + GameUpdates.State(mr) + "\" - 2.32 said Updating 0%");
                var hg = acf(Acf("1", 6, 0, 0, null), now.AddDays(-2));
                ok(GameUpdates.Kind(hg) == "nothing" && hg.NeedsUpdate && GameUpdates.State(hg) == "Needs update - nothing to download; open it in Steam", "StateFlags 6, 0 of 0: \"" + GameUpdates.State(hg) + "\"");
                var dbd = acf(Acf("1", 1026, 33776980544, 66749288448, null), now.AddHours(-3));
                ok(GameUpdates.Kind(dbd) == "stopped" && dbd.NeedsUpdate && !dbd.Updating && GameUpdates.State(dbd) == "Update stopped at 51%  ·  31.5 of 62.2 GB",
                    "StateFlags 1026 (UpdateRequired + UpdateStarted, not FullyInstalled), half done, manifest untouched for 3 h: \"" + GameUpdates.State(dbd) + "\" - 2.32 said Updating 50% for ever");
                var dbd2 = acf(Acf("1", 1026, 33776980544, 66749288448, null), now.AddMinutes(-1));
                ok(GameUpdates.Kind(dbd2) == "running" && dbd2.Updating && GameUpdates.State(dbd2).StartsWith("Updating 51%"), "the same, written a minute ago - Steam is still downloading: \"" + GameUpdates.State(dbd2) + "\"");
                var run = acf(Acf("1", 1026 | 256, 100, 400, null), now.AddDays(-1));
                var dl = acf(Acf("1", 2 | 1048576, 100, 400, null), DateTime.MinValue);
                ok(run.Updating && dl.Updating && GameUpdates.State(run).StartsWith("Updating 25%"),"UpdateRunning (256) or Downloading (1048576) set - updating, however old the manifest");
                var pa = acf(Acf("1", 1542, 40, 100, null), now);
                ok(GameUpdates.Kind(pa) == "paused" && pa.UpdatePaused && pa.NeedsUpdate && !pa.Updating, "UpdatePaused (512) - paused, even while Steam writes the manifest");
                var st0 = acf(Acf("1", 1030, 0, 5000, null), now.AddHours(-1));
                ok(GameUpdates.Kind(st0) == "stopped", "UpdateStarted with nothing downloaded an hour later - stopped, not waiting");
                var none = acf(Acf("1", 4, 20, 500, null), now.AddDays(-1)); var none2 = acf(Acf("1", 4, 500, 500, null), now);
                ok(GameUpdates.Kind(none) == null && GameUpdates.Kind(none2) == null && !none.NeedsUpdate && !none.Updating, "FullyInstalled (4) alone - no update, even with old bytes left in the manifest");
                var extra = acf(Acf("1", 6, 0, 1000, "\t\"AutoUpdateBehavior\"\t\t\"1\"\n\t\"UpdateResult\"\t\t\"9\"\n\t\"ScheduledAutoUpdate\"\t\t\"" + (long)(now.AddHours(13).ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds + "\"\n"), now.AddDays(-1));
                ok(extra.AutoUpdate == 1 && extra.UpdateResult == 9 && extra.ScheduledAt != null && Math.Abs((extra.ScheduledAt.Value - now.AddHours(13)).TotalMinutes) < 1, "AutoUpdateBehavior, UpdateResult and ScheduledAutoUpdate are read");
                ok(GameUpdates.Pct(0.506) == 51 && GameUpdates.Pct(0.9995) == 99 && GameUpdates.Pct(0.001) == 1 && GameUpdates.Pct(1) == 100 && GameUpdates.Pct(0) == 0, "percent: rounded, never 100% before done or 0% once started");
                ok(GameUpdates.Badge(dbd, false) == "UPDATE · STOPPED" && GameUpdates.Badge(hg, false) == "UPDATE · IN STEAM" && GameUpdates.Badge(mr, false) == "UPDATE" && GameUpdates.Badge(dbd2, false) == "UPDATING 51%" && GameUpdates.Badge(pa, false) == "UPDATE · PAUSED",
                    "card badges: " + string.Join(" | ", new[] { mr, dbd, hg, pa, dbd2 }.Select(x => GameUpdates.Badge(x, false))));
                // ---- where Update goes (still only a hand-off to Steam)
                hg.Id = "steam:4242"; var ph = GameUpdates.Plan(hg); var pd = GameUpdates.Plan(dbd); var pm = GameUpdates.Plan(mr);
                ok(ph.Target == "steam://nav/games/details/4242" && ph.Says == "Opens the game's page in Steam - press Update there" && GameUpdates.Safe(ph, hg), "nothing to download: opens the game's page in Steam (Update is there) - " + ph.Target);
                ok(pd.Target == "steam://open/downloads" && pd.Says == "Opens Steam's Downloads - press Resume there" && pm.Target == "steam://open/downloads" && pm.Says == "Opens Steam's Downloads - Steam updates it",
                    "stopped: \"" + pd.Says + "\"; waiting: \"" + pm.Says + "\" (steam://open/downloads, the documented Downloads link)");
                ok(pm.Tip.Contains("Steam decides when it downloads") && pm.Tip.Contains("can't start, force or patch"), "the tooltip is honest that Steam controls when it downloads");
                // ---- why it may wait: Steam's own settings (made-up config text), with the exact setting
                var sd = TestSteamSettings();
                ok(sd.WindowOn && sd.WindowStart == 1 && sd.WindowEnd == 5 && sd.DuringGameplay == false && sd.Throttled, "Steam settings read from config text: auto-update window 1-5, no downloads during gameplay, speed limit on");
                ok(!sd.InWindow(now) && sd.InWindow(now.Date.AddHours(3)) && new SteamDownloads { WindowOn = true, WindowStart = 22, WindowEnd = 6 }.InWindow(now.Date.AddHours(23)), "the window, also across midnight");
                var empty = SteamDownloads.Parse("\"InstallConfigStore\" { }");
                ok(!empty.WindowOn && empty.DuringGameplay == null && !empty.Throttled, "settings Steam hasn't written stay unknown (no reason invented)");
                GameUpdates.FreeSpace = d => d == "D:" ? 12L << 30 : -1;
                var rm = GameUpdates.Reasons(mr, sd, null, now); var rd = GameUpdates.Reasons(dbd, sd, "Delta Shift", now); var rh = GameUpdates.Reasons(extra, sd, null, now); var rn = GameUpdates.Reasons(hg, sd, null, now);
                ok(rm.Any(r => r.StartsWith("Steam only auto-updates between 01:00 and 05:00 - it's outside that now") && r.Contains("Steam > Settings > Downloads > Schedule auto-updates")), "waiting: the schedule window, and the setting to change (" + rm.FirstOrDefault() + ")");
                ok(rd.Any(r => r.StartsWith("Delta Shift is running and Steam holds downloads while a game runs") && r.Contains("Allow downloads during gameplay")) && GameUpdates.Reasons(dbd2, sd, null, now).Any(r => r.Contains("Limit download speed")) &&
                    !rm.Any(r => r.Contains("during gameplay")) && !rd.Any(r => r.Contains("Limit download speed")),
                    "stopped while a game runs: Allow downloads during gameplay; downloading: the speed limit (each only when it can be the reason)");
                ok(rd.Any(r => r.StartsWith("Only 12.0 GB free on D: - Steam needs about " + GameUpdates.One(66749288448 - 33776980544) + " more")) && rd.Any(r => r.StartsWith("Steam started this update, then stopped")), "stopped: not enough free space said plainly (" + rd.First(r => r.StartsWith("Only")) + ")");
                ok(rh.Any(r => r.Contains("update only when you launch it") && r.Contains("Properties > Updates")) && rh.Any(r => r.StartsWith("Steam's last try ended with error 9")) && rh.Any(r => r.StartsWith("Steam has scheduled it for")),
                    "per game: update only when launched, Steam's last error, Steam's own schedule");
                ok(rn.Any(r => r.StartsWith("Steam marks it out of date but has nothing queued")) && !rn.Any(r => r.Contains("Schedule auto-updates")), "nothing to download: says to open it in Steam (no schedule reason - Steam has nothing to schedule)");
                ok(GameUpdates.Reasons(new Game { Source = "epic", NeedsUpdate = true }, sd, null, now).Count == 0, "other stores: no Steam reasons");
                // ---- no progress after Update was pressed
                ok(GameUpdates.NoProgress(now.AddMinutes(-12), DateTime.MinValue, now) == "No progress in 12 minutes since you pressed Update - Steam hasn't started it." && GameUpdates.NoProgress(now.AddMinutes(-3), DateTime.MinValue, now) == null &&
                    GameUpdates.NoProgress(now.AddHours(-1), now.AddMinutes(-20), now) == "No progress for 20 minutes - Steam stopped downloading it." && GameUpdates.NoProgress(now.AddHours(-3), DateTime.MinValue, now).Contains("3 hours"),
                    "no progress: " + GameUpdates.NoProgress(now.AddMinutes(-12), DateTime.MinValue, now));

                // ---- in Hub (the made-up library)
                GameUpdates.SteamSettings = TestSteamSettings; snapNow = now;
                StatesForSnap(now); RebuildChips(); RebuildGrid();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Game lo = G("Lethal Orbit"), pk = G("Pixel Kart Rally"), ch = G("Clockwork Harbor");
                Select(lo); var t1 = AllText(updBox);
                ok(t1.Contains("Update stopped at 51%") && t1.Contains("press Resume there") && t1.Contains("Only 12.0 GB free on D:") && t1.Contains("Steam decides when it downloads - Hub only opens Steam"), "page, stopped: " + t1);
                Select(pk); var t2 = AllText(updBox);
                ok(t2.Contains("Update waiting - Steam hasn't started it") && t2.Contains("Schedule auto-updates"), "page, waiting: " + t2);
                Select(ch); var t3 = AllText(updBox);
                ok(t3.Contains("Needs update - nothing to download; open it in Steam") && t3.Contains("Opens the game's page in Steam") && t3.Contains("Properties > Updates"), "page, nothing to download: " + t3);
                ok(AllText(cards[lo.Id]).Contains("UPDATE · STOPPED") && AllText(cards[ch.Id]).Contains("UPDATE · IN STEAM") && AllText(cards[pk.Id]).Contains("UPDATE"), "card badges in the library");
                opened.Clear(); handedOff.Clear(); lastMoved.Clear();
                RequestUpdate(new[] { lo, pk, ch }, false);
                ok(opened.Count == 2 && opened.Contains("steam://open/downloads") && opened.Contains("steam://nav/games/details/3100040") && !opened.Any(o => o.Contains("rungameid") || o.Contains("validate")),
                    "Update on all three: Steam's Downloads once, the out-of-date game's page once, nothing that starts a game (" + string.Join(", ", opened) + ")");
                handedOff[pk.Id] = now.AddMinutes(-12); Select(pk);
                ok(AllText(updBox).Contains("No progress in 12 minutes since you pressed Update"), "12 minutes after Update with no bytes in: the page says so");
                handedOff[pk.Id] = now.AddMinutes(-2); Select(pk);
                ok(!AllText(updBox).Contains("No progress"), "2 minutes after: not yet");
                handedOff.Clear();
                GameUpdates.Open = realOpen; int n0 = GameUpdates.Opened.Count; GameUpdates.Open("steam://nav/games/details/3100040", "");
                ok(GameUpdates.Opened.Count == n0 + 1, "in --snap the game's Steam page is only recorded, never opened");
                GameUpdates.Open = (t, ar) => { opened.Add((t + " " + ar).Trim()); return null; };

                // ---- Store / Xbox art (made-up packages in the test folder)
                var root = MakePackages();
                Func<string> pkgState = () => string.Join("|", Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var pkgBefore = pkgState();
                var ra = StoreArt.Read(Path.Combine(root, @"XboxGames\Blocky Builders Launcher\Content"));
                ok(ra != null && Path.GetFileName(ra[0]) == "Logo.scale-200.png" && Path.GetFileName(ra[1]) == "SplashScreen.png" && ra[2] == "#2F6B3A",
                    "MicrosoftGame.config: the largest square tile (" + (ra == null ? "-" : Path.GetFileName(ra[0])) + ", not the high-contrast one), the splash, the tile colour");
                var rb = StoreArt.Read(Path.Combine(root, @"WindowsApps\Contoso.Starboard_1.2.0.0_x64__8wekyb3d8bbwe"));
                ok(rb != null && Path.GetFileName(rb[0]) == "LargeTile.scale-200.png" && Path.GetFileName(rb[1]) == "SplashScreen.scale-200.png" && rb[2] == null,
                    "AppxManifest.xml: the largest of every size (" + (rb == null ? "-" : Path.GetFileName(rb[0]) + ", " + Path.GetFileName(rb[1])) + "); a transparent tile has no colour");
                ok(StoreArt.Read(Path.Combine(root, "Locked")) == null && StoreArt.Read(Path.Combine(root, "Missing")) == null && StoreArt.Variants(root, @"..\..\x.png").Count == 0,
                    "a folder with nothing readable, a missing one, and a path out of the package: no picture, no error");
                StoreArt.PackageFolders = id => id == "Contoso.Starboard" ? new List<string> { Path.Combine(root, @"WindowsApps\Contoso.Starboard_1.2.0.0_x64__8wekyb3d8bbwe") } : new List<string>();
                var sb = new Game { Id = "xbox:Contoso.Starboard", Name = "Starboard", Source = "xbox" };
                StoreArt.Find(sb, "Contoso.Starboard", Path.Combine(root, "Locked"));
                ok(sb.StoreLogo != null && sb.StoreLogo.EndsWith("LargeTile.scale-200.png"), "the game's own folder unreadable: falls back to the package's installed location");
                var nothing = new Game { Id = "xbox:Contoso.Nothing", Name = "Quiet Harbour Deluxe", Source = "xbox" };
                StoreArt.Find(nothing, "Contoso.Nothing", Path.Combine(root, "Locked"));
                var nc = StoreArt.Cover(nothing);
                Func<string, Size> px = f => { var d = BitmapDecoder.Create(new Uri(f), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); return new Size(d.Frames[0].PixelWidth, d.Frames[0].PixelHeight); };
                ok(nothing.StoreLogo == null && nc != null && File.Exists(nc) && px(nc) == new Size(600, 900) && nc.StartsWith(StoreArt.Folder), "nothing readable at all: a drawn cover with the name (600 x 900, in Hub's own folder)");
                var xg = TestStoreGame(root);
                var cv = StoreArt.Cover(xg); var bn = StoreArt.Banner(xg);
                ok(cv != null && bn != null && px(cv) == new Size(600, 900) && px(bn) == new Size(920, 430) && StoreArt.Cover(xg) == cv, "cover and banner drawn from the package's art, once (the same file next time)");
                File.Copy(cv, Path.Combine(dir, "store-cover-file.png"), true); File.Copy(bn, Path.Combine(dir, "store-banner-file.png"), true); File.Copy(nc, Path.Combine(dir, "store-cover-noart-file.png"), true);
                var withX = keepGames.ToList(); withX.Add(xg); Apply(withX);
                var x1 = games.First(x => x.Id == xg.Id);
                ok(x1.Cover == cv && x1.Header == bn && x1.Hero == StoreArt.Hero(xg), "in the library: the Store game has its cover, banner and page banner");
                var mine = Path.Combine(TestRoot, "my-cover.png"); MakePng(mine, 600, 900, "#F05A8C");
                S.For(xg.Id).CustomCover = mine; xg.Cover = null; xg.Header = null; xg.Hero = null; Apply(withX);
                ok(games.First(x => x.Id == xg.Id).Cover == mine, "Cover picture... works for Store games (your picture wins)");
                S.For(xg.Id).CustomCover = ""; xg.Cover = null; xg.Header = null; xg.Hero = null; Apply(withX);
                ok(games.First(x => x.Id == xg.Id).Cover == cv, "Reset look: back to the package's art");
                var pkgAfter = pkgState();
                ok(pkgAfter == pkgBefore && pkgBefore.Split('|').Length == 15, "packages are only read - their 15 files are unchanged");
                Apply(keepGames.ToList());

                // ---- Settings: every setting still there, one look
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                settingsPanel.Visibility = Visibility.Visible;
                Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 960, 2600);
                var st = AllText(setBody);
                var want = new[] { "Keep running in the tray when I close the window", "Start with Windows", "One Hallow icon", "Restart family apps after updates", "Family checkup once a week", "Use the Hallow accent", "Look",
                    "Moving banner", "Weekly recap on Mondays", "Post to Discord when I start a game", "Post my weekly recap to Discord too", "Break reminder", "Sale alerts for my Steam wishlist", "Show hidden games",
                    "Library backup", "Emulators and ROMs", "Hallow Hub " + Program.Version, "Playtime counts for any game", "Arrows move, Enter plays", "Tray icon", "Connections", "what powers it", "Font Awesome" };
                var missing = want.Where(w => !st.Contains(w)).ToList();
                ok(missing.Count == 0, "every setting is still there (" + (missing.Count == 0 ? want.Length + " items" : "missing: " + string.Join(", ", missing)) + ")");
                var boxes = Find<CheckBox>(setBody).ToList();
                ok(boxes.Count == 22 && boxes.All(c => c.Style == FindResource("SwitchRow")), "22 switches (2.40: games you haven't installed; 2.39: Steam friends; 2.34: two in Game progress; 2.35: Compact rows in Look; 2.38: five in Live game info), all the same full-width row (label left, switch right)");
                var btns = Find<Button>(setBody).Select(x => x.Content as string).ToList();
                ok(new[] { "Check for updates", "Emulators...", "Back up library...", "Import library...", "Wishlist" }.All(btns.Contains) && lookBox != null && lookBox.Items.Count == 3 && startupBox != null && linkInfo != null,
                    "buttons kept: " + string.Join(", ", btns.Where(x => x != null)));
                ok(string.Join("|", setSections.Select(s => s.Item1)) == "General|Look|Library|Game progress|Live game info|While you play|Sales|Steam|Hallow apps|Shortcuts|About", "sections: " + string.Join(", ", setSections.Select(s => s.Item1)));
                // nothing sticks out: every row and its control inside its card, at the smallest window
                var cardsIn = setBody.Children.OfType<Border>().ToList(); var outside = new List<string>();
                foreach (var card in cardsIn)
                    foreach (var fe in Find<FrameworkElement>(card).Where(f => f is Button || f is ComboBox || f is CheckBox || f is TextBox))
                    {
                        if (fe.ActualWidth <= 0) continue;
                        var p = fe.TransformToAncestor(card).Transform(new Point(0, 0));
                        if (p.X < 0 || p.X + fe.ActualWidth > card.ActualWidth + 0.5) outside.Add((fe is ContentControl && ((ContentControl)fe).Content is string ? (string)((ContentControl)fe).Content : fe.GetType().Name) + " " + Math.Round(p.X + fe.ActualWidth) + "/" + Math.Round(card.ActualWidth));
                    }
                ok(outside.Count == 0 && cardsIn.Count == 11, "960 px window: every control inside its card (" + (outside.Count == 0 ? cardsIn.Count + " cards" : string.Join(", ", outside)) + ")");
                ok(setNavBox.Visibility == Visibility.Visible && setNav.Children.Count == 11, "960 px: the section list shows on the left");
                Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 780, 1400);
                ok(setNavBox.Visibility == Visibility.Collapsed, "a page narrower than 820 px: the section list folds away");
                Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 1180, 780);
                GoToSection("Sales"); Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 1180, 780);
                ok(setScroll.VerticalOffset > 0 && ((TextBlock)((DockPanel)setSections[6].Item3.Child).Children[1]).FontWeight == FontWeights.SemiBold, "the list on the left scrolls to a section and marks it (Sales at " + Math.Round(setScroll.VerticalOffset) + " px)");
                var hidden = boxes.First(c => AllText(c).StartsWith("Show hidden games")); bool was = S.ShowHidden;
                hidden.IsChecked = !was; hidden.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(S.ShowHidden == !was, "a switch row still changes its setting (Show hidden games)");
                hidden.IsChecked = was; hidden.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                settingsPanel.Visibility = Visibility.Collapsed;
                try { File.Delete(Path.Combine(dir, "settings-233-measure.png")); } catch { }   // only a layout pass - the real pictures are taken by SnapAll233
                ok(typeof(Program).Assembly.GetName().Version.ToString() == string.Join(".", (Program.Version + ".0.0.0").Split('.').Take(4)), "version " + Program.Version + " (" + typeof(Program).Assembly.GetName().Version + ")");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                GameUpdates.Open = realOpen; GameUpdates.SteamSettings = keepSettings; GameUpdates.FreeSpace = keepFree; StoreArt.PackageFolders = keepPkg; snapNow = null; handedOff.Clear(); lastMoved.Clear();
                if (games.Count != keepGames.Count) Apply(keepGames.ToList());
                foreach (var kv in keepFlags) { var c = kv.Key; var v = kv.Value; c.NeedsUpdate = (bool)v[0]; c.Updating = (bool)v[1]; c.UpdatePaused = (bool)v[2]; c.Progress = (double)v[3]; c.UpdKind = (string)v[4]; c.BytesDone = (long)v[5]; c.BytesTotal = (long)v[6]; c.AutoUpdate = (int)v[7]; c.Drive = (string)v[8]; }
                S.ShowHidden = keepHidden; S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        static IEnumerable<T> Find<T>(DependencyObject o) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                var ch = VisualTreeHelper.GetChild(o, i); var t = ch as T; if (t != null) yield return t;
                foreach (var d in Find<T>(ch)) yield return d;
            }
        }

        // --snap: the 2.33 pictures - Settings (top, all of it, a section, narrow), the update states on the page and the cards, a Store cover
        void SnapAll233(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepSel = sel; var keepFilter = S.Filter; var keepView = S.View;
            var keepFlags = AllCopies().ToDictionary(c => c, c => new object[] { c.NeedsUpdate, c.Updating, c.UpdatePaused, c.Progress, c.UpdKind, c.BytesDone, c.BytesTotal, c.AutoUpdate, c.Drive });
            var keepGames = games.ToList(); var keepSettings = GameUpdates.SteamSettings; var keepFree = GameUpdates.FreeSpace;
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();   // the checks' last note isn't part of the pictures
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true;
                Snap.Save(this, Path.Combine(dir, "settings-233-" + tag + ".png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-233-all-" + tag + ".png"), 1180, 2500);
                Snap.Save(this, Path.Combine(dir, "settings-233-narrow-" + tag + ".png"), 960, 640);
                Snap.Save(this, Path.Combine(dir, "settings-233-narrow-all-" + tag + ".png"), 960, 2700);
                Snap.Save(this, Path.Combine(dir, "settings-233-tiny-" + tag + ".png"), 780, 900);   // below Hub's smallest window: the list folds
                Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 1180, 780); GoToSection("Sales"); Snap.Save(this, Path.Combine(dir, "settings-233-measure.png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-233-sales-" + tag + ".png"), 1180, 780);
                try { File.Delete(Path.Combine(dir, "settings-233-measure.png")); } catch { }
                gearBtn.IsChecked = false;
                // update states (made-up manifests and Steam settings)
                var now = DateTime.Now; GameUpdates.SteamSettings = TestSteamSettings; GameUpdates.FreeSpace = d => d == "D:" ? 12L << 30 : -1;
                StatesForSnap(now); S.Filter = "all"; RebuildChips(); RebuildGrid(); UpdateStatus();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Select(G("Lethal Orbit")); Snap.Save(this, Path.Combine(dir, "update-233-stopped-" + tag + ".png"), 1180, 900); Snap.Save(this, Path.Combine(dir, "update-233-stopped-narrow-" + tag + ".png"), 960, 760);
                handedOff[G("Pixel Kart Rally").Id] = now.AddMinutes(-12); Select(G("Pixel Kart Rally"));   // pressed Update 12 minutes ago, nothing came in
                Snap.Save(this, Path.Combine(dir, "update-233-waiting-" + tag + ".png"), 1180, 900); Snap.Save(this, Path.Combine(dir, "update-233-waiting-narrow-" + tag + ".png"), 960, 760); handedOff.Clear();
                Select(G("Clockwork Harbor")); Snap.Save(this, Path.Combine(dir, "update-233-nothing-" + tag + ".png"), 1180, 900); Snap.Save(this, Path.Combine(dir, "update-233-nothing-narrow-" + tag + ".png"), 960, 760);
                S.Filter = "upd"; RebuildChips(); RebuildGrid(); Select(G("Lethal Orbit"));
                Snap.Save(this, Path.Combine(dir, "update-233-cards-" + tag + ".png"), 1180, 1100); Snap.Save(this, Path.Combine(dir, "update-233-cards-narrow-" + tag + ".png"), 960, 1100);
                S.View = "list"; RebuildGrid(); Snap.Save(this, Path.Combine(dir, "update-233-list-" + tag + ".png"), 1180, 900); S.View = keepView; S.Filter = "all"; RebuildChips(); RebuildGrid();
                // a Store game's cover (made-up package)
                var xg = TestStoreGame(MakePackages());
                var none = new Game { Id = "xbox:Contoso.Nothing", Name = "Quiet Harbour Deluxe", Source = "xbox", InstallDir = Path.Combine(TestRoot, @"packages\Locked"), Drive = "C:" };
                var withX = keepGames.ToList(); withX.Add(xg); withX.Add(none); Apply(withX);
                Select(games.First(x => x.Id == xg.Id));
                Snap.Save(this, Path.Combine(dir, "store-cover-" + tag + ".png"), 1180, 900); Snap.Save(this, Path.Combine(dir, "store-cover-narrow-" + tag + ".png"), 960, 760);
                S.View = "list"; RebuildGrid(); Snap.Save(this, Path.Combine(dir, "store-list-" + tag + ".png"), 1180, 900); S.View = keepView; RebuildGrid();
            }
            finally
            {
                GameUpdates.SteamSettings = keepSettings; GameUpdates.FreeSpace = keepFree; handedOff.Clear();
                Apply(keepGames.ToList());
                foreach (var kv in keepFlags) { var c = kv.Key; var v = kv.Value; c.NeedsUpdate = (bool)v[0]; c.Updating = (bool)v[1]; c.UpdatePaused = (bool)v[2]; c.Progress = (double)v[3]; c.UpdKind = (string)v[4]; c.BytesDone = (long)v[5]; c.BytesTotal = (long)v[6]; c.AutoUpdate = (int)v[7]; c.Drive = (string)v[8]; }
                S.Filter = keepFilter; S.View = keepView; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
