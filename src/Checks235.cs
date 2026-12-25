// Hallow Hub v2.35 - checks for the new stores (itch.io, Amazon Games, Rockstar), the logo and background picker, bulk editing, Back up
// saves (Hallow Vault), Share my library and compact rows - run by --snap into games-235-checks.txt ("ok" / "FAIL" per line, the count at
// the end), and the 2.35 snapshots. Made-up store folders, receipts and uninstall entries in the test folder, a made-up Hallow Vault
// (a test pipe and a status file in a folder of its own), a stub for the clipboard and the file picker - never your launchers, Vault,
// clipboard or Pictures.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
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
        // ---- made-up stores: itch.io install folders with receipts, Amazon Games and Rockstar uninstall entries with their folders
        static void Gz(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var f = File.Create(path)) using (var z = new GZipStream(f, CompressionMode.Compress)) { var b = Encoding.UTF8.GetBytes(json); z.Write(b, 0, b.Length); }
        }
        static void Bytes(string path, int kb) { Directory.CreateDirectory(Path.GetDirectoryName(path)); if (!File.Exists(path)) File.WriteAllBytes(path, new byte[kb * 1024]); }
        static string Stores235(out List<Library.Entry> entries)
        {
            var root = Path.Combine(TestRoot, "stores235");
            var itch = Path.Combine(root, @"itch\apps");
            if (!Directory.Exists(itch))
            {
                var a = Path.Combine(itch, "starlit-courier");   // a game: its exe listed in the receipt; a bigger crash handler that is never picked
                Gz(Path.Combine(a, @".itch\receipt.json.gz"), "{\"game\":{\"id\":4401,\"title\":\"Starlit Courier\",\"classification\":\"game\",\"url\":\"https://example.itch.io/starlit-courier\"},\"files\":[\"StarlitCourier.exe\",\"data/level1.bin\",\"UnityCrashHandler64.exe\"]}");
                Bytes(Path.Combine(a, "StarlitCourier.exe"), 600); Bytes(Path.Combine(a, "UnityCrashHandler64.exe"), 1500); Bytes(Path.Combine(a, @"data\level1.bin"), 4);
                var b = Path.Combine(itch, "moss-garden");   // no file list: the exe in its bin folder, never the uninstaller at the top
                Gz(Path.Combine(b, @".itch\receipt.json.gz"), "{\"game\":{\"id\":5502,\"title\":\"Moss Garden\u2122\"}}");
                Bytes(Path.Combine(b, @"bin\MossGarden.exe"), 400); Bytes(Path.Combine(b, "unins000.exe"), 900);
                var c = Path.Combine(itch, "moss-garden-ost");   // a soundtrack - not a game
                Gz(Path.Combine(c, @".itch\receipt.json.gz"), "{\"game\":{\"id\":5503,\"title\":\"Moss Garden OST\",\"classification\":\"soundtrack\"}}"); Bytes(Path.Combine(c, "player.exe"), 10);
                var d = Path.Combine(itch, "broken"); Directory.CreateDirectory(Path.Combine(d, ".itch")); File.WriteAllBytes(Path.Combine(d, @".itch\receipt.json.gz"), new byte[] { 1, 2, 3, 4 }); Bytes(Path.Combine(d, "x.exe"), 10);
                var e = Path.Combine(itch, "no-receipt"); Bytes(Path.Combine(e, "y.exe"), 10);
                var f = Path.Combine(itch, "browser-game");   // a browser game: nothing to start
                Gz(Path.Combine(f, @".itch\receipt.json.gz"), "{\"game\":{\"id\":5504,\"title\":\"Paper Planes\"},\"files\":[\"index.html\"]}"); File.WriteAllText(Path.Combine(f, "index.html"), "<html></html>");
            }
            var amz = Path.Combine(root, @"Amazon Games\Library\Lantern Keep");
            if (!File.Exists(Path.Combine(amz, "fuel.json")))
            {
                Directory.CreateDirectory(amz);
                File.WriteAllText(Path.Combine(amz, "fuel.json"), "{\"SchemaVersion\":\"2\",\"Main\":{\"Command\":\"Bin/LanternKeep.exe\",\"Args\":[]}}");
                Bytes(Path.Combine(amz, @"Bin\LanternKeep.exe"), 300); Bytes(Path.Combine(amz, @"Bin\Big.dll"), 900);
            }
            var rs = Path.Combine(root, @"Rockstar\Harbor Heist");
            if (!File.Exists(Path.Combine(rs, "HarborHeist.exe"))) { Bytes(Path.Combine(rs, "HarborHeist.exe"), 500); Bytes(Path.Combine(rs, "PlayHarborHeist.exe"), 2000); }
            const string remover = "\"C:\\Program Files (x86)\\Amazon Games\\App\\Amazon Game Remover.exe\"";
            entries = new List<Library.Entry> {
                new Library.Entry { Name = "Lantern Keep", Publisher = "Contoso Games", Location = amz, Uninstall = remover + " -m Game -p amzn1.adg.product.1111-2222" },
                new Library.Entry { Name = "Lantern Keep", Publisher = "Contoso Games", Location = amz, Uninstall = remover + " -m Game -p amzn1.adg.product.1111-2222" },   // listed twice (two views of the registry)
                new Library.Entry { Name = "No Product", Location = amz, Uninstall = remover + " -m Game" },
                new Library.Entry { Name = "Gone Game", Location = Path.Combine(root, "Missing"), Uninstall = remover + " -m Game -p amzn1.adg.product.9999" },
                new Library.Entry { Name = "Harbor Heist", Publisher = "Rockstar Games", Location = rs, Uninstall = "\"C:\\Program Files\\Rockstar Games\\Launcher\\uninstall.exe\" -uninstall=hheist" },
                new Library.Entry { Name = "Rockstar Games Launcher", Publisher = "Rockstar Games", Location = Path.Combine(root, "Rockstar"), Uninstall = "\"C:\\Program Files\\Rockstar Games\\Launcher\\uninstall.exe\" -uninstall=launcher" },
                new Library.Entry { Name = "Not Rockstar", Publisher = "Someone Else", Location = rs, Uninstall = "x.exe -uninstall=other" },
                new Library.Entry { Name = "Some App", Publisher = "Contoso", Location = rs, Uninstall = "MsiExec.exe /X{1234}" } };
            return root;
        }
        const string TestRockstar = @"C:\Demo\Rockstar Games\Launcher\LauncherPatcher.exe";
        List<Game> NewStoreGames(out string root)
        {
            List<Library.Entry> entries; root = Stores235(out entries);
            var l = new List<Game>();
            l.AddRange(Library.ItchFrom(new[] { Path.Combine(root, @"itch\apps"), Path.Combine(root, "no-such-folder") }));
            l.AddRange(Library.AmazonFrom(entries)); l.AddRange(Library.RockstarFrom(entries, TestRockstar));
            return l;
        }

        // ---- a made-up Hallow Vault: its test pipe ("...Vault.<you>.test"), answering ok and remembering what it was asked
        class FakeVault : IDisposable
        {
            public readonly List<string> Got = new List<string>(); volatile bool stop; readonly Thread t; readonly string name = Family.PipeName("Vault");
            public FakeVault()
            {
                t = new Thread(Loop) { IsBackground = true, Name = "fake Vault (checks)" }; t.Start();
                for (int i = 0; i < 40 && !Family.Running("Vault"); i++) Thread.Sleep(50);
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
                            lock (Got) Got.Add(Encoding.UTF8.GetString(buf.ToArray()).Trim());
                            var ok = Encoding.UTF8.GetBytes("ok\n"); s.Write(ok, 0, ok.Length); s.Flush();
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
        // the made-up Vault's folder: installed (an empty exe in Programs) and its status.json
        static string runRoot;   // the run's own test folder (TestRoot follows HALLOW_FAMILY_TEST, which points at the Vault folder meanwhile)
        static string VaultDir(bool installed, string status)
        {
            var root = Path.Combine(runRoot ?? TestRoot, "vault235");
            var exe = Path.Combine(root, @"Programs\Hallow Vault\HallowVault.exe");
            if (installed) Bytes(exe, 1); else if (File.Exists(exe)) File.Delete(exe);
            var st = Path.Combine(root, @"HallowVault\status.json");
            if (status != null) { Directory.CreateDirectory(Path.GetDirectoryName(st)); File.WriteAllText(st, status); } else if (File.Exists(st)) File.Delete(st);
            return root;
        }
        static string VaultStatus(bool busy, string offName)
        {
            return "{\"app\":\"Vault\",\"running\":true,\"busy\":" + (busy ? "true" : "false") + ",\"games\":[" +
                "{\"name\":\"Hollow Pines (Steam)\",\"installDir\":\"" + Path.Combine(runRoot ?? TestRoot, "Games", "Hollow Pines").Replace("\\", "\\\\") + "\",\"lastBackup\":\"" + DateTime.Now.AddHours(-5).ToString("yyyy-MM-ddTHH:mm:ss") + "\",\"versions\":4,\"sizeBytes\":52428800}," +
                "{\"name\":\"Lethal Orbit\",\"off\":" + (offName == "Lethal Orbit" ? "true" : "false") + "}]}";
        }

        public string Checks235(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepGames = games.ToList(); var keepSel = sel; var keepFilter = S.Filter; var keepView = S.View; var keepCompact = S.Compact; var keepCols = S.Collections.ToList();
            var keepData = S.Games.ToDictionary(k => k.Key, k => new object[] { k.Value.Tags.ToList(), k.Value.Status, k.Value.Favorite, k.Value.Hidden, k.Value.Backdrop, k.Value.NoLogo, k.Value.CustomHero });
            var keepProcs = Tracker.Processes; var keepOpen = GameUpdates.Open; var keepEnv = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST");
            var keepClip = Collage.Clip; var keepPick = pickPicture;
            FakeVault fv = null; runRoot = TestRoot;
            try
            {
                Func<string, Game> G = n => games.First(x => x.Name == n);
                // ================================================================ 1. the new stores
                string root; var ng = NewStoreGames(out root);
                Func<string> filesState = () => string.Join("|", Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var before = filesState();
                ng = NewStoreGames(out root);
                var itch = ng.Where(x => x.Source == "itch").ToList();
                var sc = itch.FirstOrDefault(x => x.Name == "Starlit Courier"); var mg = itch.FirstOrDefault(x => x.Id == "itch:5502");
                ok(itch.Count == 2 && sc != null && mg != null, "itch.io: 2 games from their receipts (" + string.Join(", ", itch.Select(x => x.Name)) + ") - not the soundtrack, the broken receipt, the folder without one or the browser game");
                ok(sc != null && sc.Id == "itch:4401" && sc.Launch.EndsWith(@"starlit-courier\StarlitCourier.exe") && sc.IconExe == sc.Launch && sc.InstallDir.EndsWith("starlit-courier") && string.IsNullOrEmpty(sc.Args),
                    "itch.io: the exe the receipt lists, never the bigger crash handler (" + (sc == null ? "-" : Path.GetFileName(sc.Launch)) + ")");
                ok(mg != null && mg.Name == "Moss Garden" && mg.Launch.EndsWith(@"bin\MossGarden.exe"), "itch.io: no file list - the game's exe in its folder, not the uninstaller; (TM) dropped from the name (" + (mg == null ? "-" : mg.Name + ", " + Path.GetFileName(mg.Launch)) + ")");
                var am = ng.Where(x => x.Source == "amazon").ToList();
                ok(am.Count == 1 && am[0].Id == "amazon:amzn1.adg.product.1111-2222" && am[0].Name == "Lantern Keep" && am[0].Launch == "amazon-games://play/amzn1.adg.product.1111-2222" && am[0].IconExe != null && am[0].IconExe.EndsWith(@"Bin\LanternKeep.exe"),
                    "Amazon Games: from its uninstall entry (once, not twice), started with amazon-games://play/<id>, its exe from fuel.json (" + (am.Count == 0 ? "-" : am[0].Launch) + ")");
                var rk = ng.Where(x => x.Source == "rockstar").ToList();
                ok(rk.Count == 1 && rk[0].Id == "rockstar:hheist" && rk[0].Launch == TestRockstar && rk[0].Args == "-launchTitleInFolder \"" + Path.Combine(root, @"Rockstar\Harbor Heist") + "\"" && rk[0].IconExe.EndsWith("HarborHeist.exe"),
                    "Rockstar: its uninstall entry (not the launcher's own, not another publisher's), started through the launcher (" + (rk.Count == 0 ? "-" : rk[0].Args) + ")");
                List<Library.Entry> ents; Stores235(out ents);
                var rk2 = Library.RockstarFrom(ents, null);
                ok(rk2.Count == 1 && rk2[0].Launch.EndsWith("HarborHeist.exe") && string.IsNullOrEmpty(rk2[0].Args), "Rockstar without the launcher found: the game's own exe (it opens the launcher itself)");
                ok(filesState() == before, "the store folders and receipts are only read - all " + before.Split('|').Length + " files unchanged");
                ok(games.All(x => x.Source != "itch" && x.Source != "amazon" && x.Source != "rockstar") && Library.Scan(new List<Game>()).All(x => x.Source != "itch" && x.Source != "amazon" && x.Source != "rockstar"),
                    "a test run's library never reads your real itch / Amazon / Rockstar data (only the made-up library)");
                ok(new Game { Source = "itch" }.SourceName == "itch.io" && new Game { Source = "amazon" }.SourceName == "Amazon Games" && new Game { Source = "rockstar" }.SourceName == "Rockstar", "their store names: itch.io, Amazon Games, Rockstar");
                // in the library
                var withNew = keepGames.ToList(); withNew.AddRange(ng); Apply(withNew);
                S.Filter = "all"; RebuildChips();
                var chipNames = chips.Children.OfType<ToggleButton>().Select(c => AllText(c)).ToList();
                ok(chipNames.Contains("itch.io") && chipNames.Contains("Amazon Games") && chipNames.Contains("Rockstar"), "a filter for each new store (" + string.Join(", ", chipNames) + ")");
                S.Filter = "itch"; RebuildGrid(); ok(Visible().Count == 2 && Visible().All(x => x.Source == "itch"), "the itch.io filter: its 2 games");
                S.Filter = "all"; RebuildChips(); RebuildGrid();
                var lk = games.First(x => x.Source == "amazon"); Select(lk);
                ok(AllText(heroPills).Contains("Amazon Games"), "a game's page says its store (" + AllText(heroPills) + ")");
                ok(UninstallHow(lk).Contains("Amazon Games' own remover") && UninstallHow(games.First(x => x.Source == "rockstar")).Contains("Rockstar") && UninstallHow(games.First(x => x.Source == "itch")).Contains("itch app"), "Uninstall says what happens for each new store");
                var opened = new List<string>(); GameUpdates.Open = (t, a) => { opened.Add((t + " " + a).Trim()); return null; };
                StartUninstall(lk); StartUninstall(games.First(x => x.Source == "rockstar"));
                var itchG = games.First(x => x.Id == "itch:4401"); StartUninstall(itchG); var itchSaid = statusText.Text;
                ok(opened.Count == 3 && opened[2] == "itch://games/4401" && opened[0] == "C:\\Program Files (x86)\\Amazon Games\\App\\Amazon Game Remover.exe -m Game -p amzn1.adg.product.1111-2222" && opened[1].EndsWith("uninstall.exe -uninstall=hheist") && itchSaid.Contains("in the itch app") && games.Any(x => x.Id == "itch:4401"),
                    "Uninstall hands Amazon and Rockstar games to their own uninstaller (recorded here: " + string.Join(" ; ", opened) + "); itch.io: its page in the itch app, removes nothing itself");
                GameUpdates.Open = keepOpen;
                ok(GameUpdates.Plan(itchG).Target == null && GameUpdates.Plan(itchG).Says.Contains("itch app") && GameUpdates.Plan(lk).Says.Contains("Amazon Games"), "updates: left to their own apps, said in words (" + GameUpdates.Plan(itchG).Says + ")");
                // playtime by process (made-up processes running from their folders)
                var tr = new Tracker(); var started = new List<string>(); tr.Started = g => started.Add(g.Name); tr.Stopped = (g, s) => { }; tr.Counted = (g, m) => { };
                var procs = new List<Tracker.Proc> { new Tracker.Proc { Id = 950, Name = "StarlitCourier", Path = sc.Launch }, new Tracker.Proc { Id = 951, Name = "HarborHeist", Path = Path.Combine(root, @"Rockstar\Harbor Heist\HarborHeist.exe") },
                    new Tracker.Proc { Id = 952, Name = "LanternKeep", Path = Path.Combine(root, @"Amazon Games\Library\Lantern Keep\Bin\LanternKeep.exe") } };
                Tracker.Processes = () => procs; tr.Poll(ng);
                ok(started.Count == 3 && started.Contains("Starlit Courier") && started.Contains("Harbor Heist") && started.Contains("Lantern Keep"), "playtime counts while a game runs from its folder - itch.io, Amazon Games and Rockstar alike (" + string.Join(", ", started) + ")");
                Tracker.Processes = keepProcs;
                Apply(keepGames.ToList());

                // ================================================================ 2. logo over the banner, the background picker
                var ds = G("Delta Shift"); Select(ds);
                bool wn; var lg = LogoOf(ds, out wn);
                ok(lg == ds.Logo && !wn && (HallowLook.Light ? true : heroLogo.Visibility == Visibility.Visible && heroName.Visibility == Visibility.Collapsed), "Steam's logo.png is drawn over the banner instead of the name (" + Path.GetFileName(lg ?? "-") + ")");
                S.For(ds.Id).NoLogo = true; ShowHero();
                ok(heroLogo.Visibility == Visibility.Collapsed && heroName.Visibility == Visibility.Visible && heroName.Text == "Delta Shift", "logo turned off for this game: its name instead");
                S.For(ds.Id).NoLogo = false;
                var bds = Backdrops(ds);
                ok(bds.Select(x => x.Item1).SequenceEqual(new[] { "banner", "header", "cover" }) && bds[2].Item4, "the backgrounds it has: " + string.Join(", ", bds.Select(x => x.Item2 + (x.Item4 ? " (soft)" : ""))));
                SetBackdrop(ds, "header");
                ok(S.For(ds.Id).Backdrop == "header" && heroImg.Source == Img(ds.Header, 1600) && heroImg.Effect == null, "pick Header: the page's background is the header, sharp");
                SetBackdrop(ds, "cover");
                ok(heroImg.Source == Img(ds.Cover, 0) && heroImg.Effect != null, "pick Cover: the cover, softened (blurred) - it's small and tall");
                S.For(ds.Id).Backdrop = "nothing-like-this"; ShowHero();
                ok(heroImg.Source == Img(ds.Hero, 1600), "a choice whose picture is gone: the usual background");
                var mine = Path.Combine(TestRoot, "my-backdrop-235.png"); if (!File.Exists(mine)) MakePng(mine, 960, 320, "#7A4AA8");
                pickPicture = () => mine; Select(ds); PickBackdropFile(ds);
                var dd = S.For(ds.Id);
                ok(dd.Backdrop == "mine" && dd.CustomHero.StartsWith(Path.Combine(HubSettings.Dir, "art")) && File.Exists(dd.CustomHero) && heroImg.Source == Img(dd.CustomHero, 1600) && Backdrops(ds).Any(x => x.Item1 == "banner" && x.Item3 == ds.LauncherHero),
                    "A picture file...: copied into Hub's folder (in the test folder here), shown, and the store's banner is still offered");
                ShowLook(heroBorder); lookPop.IsOpen = false;
                var tiles = lookChoices.Children.OfType<StackPanel>().ToList();
                ok(tiles.Count == 5 && AllText(lookChoices).Contains("Usual") && AllText(lookChoices).Contains("Your picture") && lookLogo.IsChecked == true, "the picker: Usual + 4 pictures, the logo switch on (" + AllText(lookChoices) + ")");
                ResetLook(ds);
                ok(dd.Backdrop == "" && !dd.NoLogo && dd.CustomHero == "" && ds.Hero == ds.LauncherHero && heroImg.Source == Img(ds.LauncherHero, 1600), "Reset look: the store's banner and the logo again, your background picture dropped");
                string fam; var proot = MakePackages234(out fam);
                var xs = Library.XboxFrom(new[] { Path.Combine(proot, @"WindowsApps\Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test")) }, TestApps(fam));
                var withX = keepGames.ToList(); withX.AddRange(xs); Apply(withX);
                var nf = games.First(x => x.Id == "xbox:Contoso.Nightfall"); Select(nf);
                ok(LogoOf(nf, out wn) == null && heroLogo.Visibility == Visibility.Collapsed, "a Store game on the banner Hub draws for it: no second tile (the banner already shows it)");
                SetBackdrop(nf, "cover");
                var nlogo = LogoOf(nf, out wn);
                ok(nlogo != null && nlogo == nf.StoreLogo && wn && heroLogo.Visibility == Visibility.Visible && heroName.Visibility == Visibility.Visible && heroLogo.MaxHeight == 64, "...on another background: its package's own tile above its name (" + Path.GetFileName(nlogo ?? "-") + ")");
                S.For(nf.Id).Backdrop = "";
                Apply(keepGames.ToList());
                var oldJson = "{\"Games\":{\"steam:1\":{\"Minutes\":60,\"Tags\":[\"A\"],\"CustomHero\":\"\"}},\"View\":\"list\"}";
                HubSettings olds; using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(oldJson))) olds = (HubSettings)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(HubSettings), new System.Runtime.Serialization.Json.DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(ms);
                ok(olds.Games["steam:1"].Backdrop == "" && !olds.Games["steam:1"].NoLogo && !olds.Compact && olds.CollageFrom == "fav" && olds.CollageGrid == 4 && olds.CollageTime && olds.View == "list" && olds.Games["steam:1"].Tags[0] == "A",
                    "a 2.34 hub.json loads: usual background, logo on, rows as before, Share my library's defaults");
                var rt = new HubSettings(); rt.For("x").Backdrop = "header"; rt.For("x").NoLogo = true; rt.Compact = true; rt.CollageFrom = "year";
                var ser = new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(HubSettings), new System.Runtime.Serialization.Json.DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                HubSettings back; using (var ms = new MemoryStream()) { ser.WriteObject(ms, rt); ms.Position = 0; back = (HubSettings)ser.ReadObject(ms); }
                ok(back.For("x").Backdrop == "header" && back.For("x").NoLogo && back.Compact && back.CollageFrom == "year", "the background, the logo switch, compact rows and the collage choices are saved in hub.json");

                // ================================================================ 3. bulk editing
                S.Filter = "all"; S.View = "grid"; RebuildChips(); RebuildGrid(); ClearPicks(); lastBulk = null;
                var vis = Visible();
                ClickGame(vis[0], ModifierKeys.Control); ClickGame(vis[2], ModifierKeys.Control);
                ok(picked.Count == 2 && bulkBar.Visibility == Visibility.Visible && bulkCount.Text == "2 picked", "Ctrl+click picks games: the bar says " + bulkCount.Text);
                ok(cards[vis[0].Id].BorderBrush.ToString() == B("#F07820").ToString() && pickBadges[cards[vis[0].Id]].Visibility == Visibility.Visible && pickBadges[cards[vis[1].Id]].Visibility == Visibility.Collapsed,
                    "a picked cover: the accent outline and a tick; the others none");
                ClickGame(vis[2], ModifierKeys.Control); ok(picked.Count == 1 && !picked.Contains(vis[2].Id), "Ctrl+click again lets it go");
                ClickGame(vis[4], ModifierKeys.Shift);   // from the last one Ctrl+clicked (the 3rd) to the 5th, the 1st still picked
                ok(picked.Count == 4 && new[] { 0, 2, 3, 4 }.All(i => picked.Contains(vis[i].Id)), "Shift+click picks the run from the last one clicked (" + picked.Count + " picked)");
                ClickGame(vis[6], ModifierKeys.None);
                ok(picked.Count == 0 && bulkBar.Visibility == Visibility.Collapsed && sel == vis[6], "a plain click opens the game and lets the picked ones go");
                S.Filter = "steam"; RebuildChips(); RebuildGrid(); PickAll();
                ok(picked.Count == Visible().Count && Visible().All(x => picked.Contains(x.Id)) && picked.All(id => games.First(x => x.Id == id).Source == "steam"), "Ctrl+A picks every game the filter shows (" + picked.Count + " Steam games)");
                ClearPicks(); S.Filter = "all"; RebuildChips(); S.View = "list"; RebuildGrid();
                vis = Visible(); ClickGame(vis[1], ModifierKeys.Control); ClickGame(vis[3], ModifierKeys.Control);
                ok(picked.Count == 2 && pickBadges[cards[vis[1].Id]].Visibility == Visibility.Visible && cards[vis[1].Id].BorderBrush.ToString() == B("#F07820").ToString(), "the list view picks the same way (a tick on the row's picture)");
                var p2 = vis.Where(x => picked.Contains(x.Id)).ToList();
                Func<ContextMenu, string, MenuItem> item = (m, h) => m.Items.OfType<MenuItem>().First(x => ((string)x.Header).StartsWith(h));
                Action<MenuItem> click = mi => mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                click(item(AddMenu(), "With friends"));
                ok(p2.All(x => S.For(x.Id).Tags.Contains("With friends")) && lastBulk != null && bulkUndoBtn.Visibility == Visibility.Visible, "Add to collection: both are in With friends; Undo is offered");
                askName = t => "Cozy nights"; click(item(AddMenu(), "New collection"));
                ok(S.Collections.Contains("Cozy nights") && p2.All(x => S.For(x.Id).Tags.Contains("Cozy nights")) && chips.Children.OfType<ToggleButton>().Any(c => AllText(c) == "Cozy nights"), "New collection...: made, both in it, and its filter shows");
                UndoBulk();
                ok(!S.Collections.Contains("Cozy nights") && p2.All(x => !S.For(x.Id).Tags.Contains("Cozy nights")) && p2.All(x => S.For(x.Id).Tags.Contains("With friends")) && lastBulk == null, "Undo: the new collection goes again; the change before stays");
                var rm = RemoveMenu(); ok(rm.Items.OfType<MenuItem>().Select(x => (string)x.Header).SequenceEqual(new[] { "With friends" }), "Remove from collection lists only the collections they're in");
                click(item(rm, "With friends")); ok(p2.All(x => !S.For(x.Id).Tags.Contains("With friends")) && S.Collections.Contains("With friends"), "Remove from collection: out of it (the collection stays)");
                click(item(StatusMenu(), "Beaten")); ok(p2.All(x => S.For(x.Id).Status == "beaten"), "Set status: both Beaten");
                var favWas = p2.Select(x => S.For(x.Id).Favorite).ToList();
                click(item(FavMenu(), "Add to favorites")); ok(p2.All(x => S.For(x.Id).Favorite), "Favorite: both favorites");
                UndoBulk(); ok(p2.Select(x => S.For(x.Id).Favorite).SequenceEqual(favWas) && p2.All(x => S.For(x.Id).Status == "beaten"), "Undo puts back only the last change (favorites back, Beaten kept)");
                bulkHideBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(p2.All(x => S.For(x.Id).Hidden) && picked.Count == 0 && Visible().All(x => !p2.Contains(x)) && bulkBar.Visibility == Visibility.Visible && bulkCount.Text.StartsWith("Hid ") && bulkUndoBtn.Visibility == Visibility.Visible,
                    "Hide: gone from the library; the bar stays with \"" + bulkCount.Text + "\" and Undo");
                ok(MoreMenu().Items.OfType<MenuItem>().Any(x => ((string)x.Header).StartsWith("Undo: Hid ")), "More has Undo too (and Ctrl+Z)");
                UndoBulk(); ok(p2.All(x => !S.For(x.Id).Hidden) && Visible().Count(x => p2.Contains(x)) == 2, "Undo: both back in the library");
                S.Filter = "hidden"; foreach (var x in p2) S.For(x.Id).Hidden = true; RebuildChips(); RebuildGrid(); PickAll(); ShowBulkBar();
                ok((string)bulkHideBtn.Content == "Unhide", "all the picked games hidden: the button says Unhide");
                bulkHideBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); ok(p2.All(x => !S.For(x.Id).Hidden), "Unhide: back");
                ClearPicks(); lastBulk = null; S.Filter = "all"; S.View = keepView; RebuildChips(); RebuildGrid();
                ok(bulkBar.Visibility == Visibility.Collapsed, "nothing picked, nothing to undo: no bar");

                // ================================================================ 4. Back up saves (a made-up Hallow Vault in a folder of its own)
                var hp = G("Hollow Pines"); var lo = G("Lethal Orbit");
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", VaultDir(false, null));
                string vname; Select(hp);
                ok(SavesBlock(hp, out vname).Contains("isn't installed") && !savesBtn.IsEnabled && ((string)savesBtn.ToolTip).Contains("isn't installed"), "Vault not installed: Back up saves is greyed and says why (" + savesBtn.ToolTip + ")");
                var gm = GameMenu(hp); var smi = gm.Items.OfType<MenuItem>().First(x => ((string)x.Header).StartsWith("Back up saves"));
                ok(!smi.IsEnabled && (string)smi.Header == "Back up saves - Hallow Vault isn't installed" && ToolTipService.GetShowOnDisabled(smi), "...and in the More menu: \"" + smi.Header + "\"");
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", VaultDir(true, null));
                ok(SavesBlock(hp, out vname).Contains("isn't running"), "installed, not running: " + SavesBlock(hp, out vname));
                fv = new FakeVault();
                ok(Family.Running("Vault") && SavesBlock(hp, out vname).Contains("starting up"), "running, no status yet: " + SavesBlock(hp, out vname));
                VaultDir(true, VaultStatus(false, "Lethal Orbit"));
                ok(SavesBlock(G("Delta Shift"), out vname).Contains("doesn't know Delta Shift"), "a game Vault doesn't back up: " + SavesBlock(G("Delta Shift"), out vname));
                ok(SavesBlock(lo, out vname).Contains("are off"), "backups off for it in Vault: " + SavesBlock(lo, out vname));
                ok(SavesBlock(hp, out vname) == null && vname == "Hollow Pines (Steam)", "a game Vault knows (matched by its folder): ready, by Vault's own name for it");
                Select(hp); ok(savesBtn.IsEnabled && ((string)savesBtn.ToolTip).Contains("Hollow Pines (Steam)"), "the button is on: " + savesBtn.ToolTip);
                var sent = new List<string>(); sendFamily = (app, line, a, b) => sent.Add(app + ": " + line);
                BackUpSaves(hp); ok(sent.SequenceEqual(new[] { "Vault: backup Hollow Pines (Steam)" }), "Back up saves hands it to Vault with the Saves card's command: " + string.Join(", ", sent));
                sendFamily = null;
                var reply = Family.Send("Vault", "backup Hollow Pines (Steam)");
                ok(reply == "ok" && fv.Got.Contains("backup Hollow Pines (Steam)"), "over the test pipe, the made-up Vault gets \"backup Hollow Pines (Steam)\" and answers " + reply);
                VaultDir(true, VaultStatus(true, null));
                ok(SavesBlock(hp, out vname).Contains("busy"), "Vault busy: " + SavesBlock(hp, out vname));
                fv.Dispose(); fv = null;
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                ok(!Family.Installed("Vault") || Family.Exe("Vault").StartsWith(keepEnv), "back to the run's own test folder (no Vault there)");

                // ================================================================ 5. Share my library
                Collage.Copied.Clear();
                string ti, su; var favs = CollageItems("fav", 4, out ti, out su);
                var favNames = games.Where(x => S.For(x.Id).Favorite && !S.For(x.Id).Hidden).OrderByDescending(Total).Select(x => x.Name).ToList();
                ok(favs.Select(x => x.Name).SequenceEqual(favNames) && ti == "My favorite games" && favs.All(x => x.Line.EndsWith(" played") || x.Line == "Not played yet"), "favorites, most played first: " + string.Join(", ", favs.Select(x => x.Name + " (" + x.Line + ")")));
                var yr = CollageItems("year", 3, out ti, out su); var start = new DateTime(DateTime.Today.Year, 1, 1);
                ok(yr.Count <= 9 && yr.Count > 0 && yr.All(x => x.Line.EndsWith("this year")) && ti == "My most played of " + DateTime.Today.Year &&
                   yr.Select(x => S.For(games.First(g => g.Name == x.Name).Id).MinutesSince(start)).SequenceEqual(yr.Select(x => S.For(games.First(g => g.Name == x.Name).Id).MinutesSince(start)).OrderByDescending(m => m)),
                    "this year's most played (Hub's own day-by-day time), most first, at most 3 x 3: " + string.Join(", ", yr.Select(x => x.Name)));
                var col = CollageItems("col:With friends", 5, out ti, out su);
                ok(col.Count == games.Count(x => S.For(x.Id).Tags.Contains("With friends") && !S.For(x.Id).Hidden) && ti == "With friends", "a collection: its " + col.Count + " games");
                var pic = Collage.Render(favs, 4, true, "t", "s");
                int cols3 = 4, rows3 = (favs.Count + cols3 - 1) / cols3;
                ok(pic.PixelWidth == Collage.Pad * 2 + 4 * Collage.TileW + 3 * Collage.Gap && pic.PixelHeight > Collage.TileH * rows3, "the picture: 4 covers a row - " + pic.PixelWidth + " x " + pic.PixelHeight + " px");
                var nolines = Collage.Render(favs, 4, false, "t", "s"); ok(nolines.PixelHeight == pic.PixelHeight - 40 * rows3, "without the playtime: 40 px less a row");
                var cw = BuildCollage();
                ok(collageShot != null && collageSave.IsEnabled && collageCopy.IsEnabled && collageNote.Text.Contains("covers"), "the window draws the preview: " + collageNote.Text);
                var shotFile = Collage.Save(collageShot, collageWhat, new DateTime(2026, 12, 1, 21, 30, 0)); var shotFile2 = Collage.Save(collageShot, collageWhat, new DateTime(2026, 12, 1, 21, 30, 0));
                var realPics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                ok(shotFile.StartsWith(Path.Combine(TestRoot, "Pictures", "Hallow")) && (string.IsNullOrEmpty(realPics) || !shotFile.StartsWith(realPics, StringComparison.OrdinalIgnoreCase)) && Path.GetFileName(shotFile).StartsWith("Hallow Hub - ") && shotFile2 != shotFile && System.Text.RegularExpressions.Regex.IsMatch(shotFile2, @" \(\d+\)\.png$") && File.Exists(shotFile) && File.Exists(shotFile2),
                    "Save picture: a PNG in Pictures\\Hallow (the test folder's here), never over an earlier one (" + Path.GetFileName(shotFile2) + ")");
                BitmapFrame fr; using (var fs = File.OpenRead(shotFile)) fr = BitmapFrame.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                ok(fr.PixelWidth == collageShot.PixelWidth, "the saved PNG opens (" + fr.PixelWidth + " x " + fr.PixelHeight + ")");
                try { File.Delete(shotFile); File.Delete(shotFile2); } catch { }   // the two pictures this check made (in the test folder)
                ok(Collage.Copied.Count == 0, "nothing was copied to the clipboard on its own");
                collageCopy.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(Collage.Copied.Count == 1 && collageNote.Text.StartsWith("Copied"), "Copy (clicked): copied - a test run only records it, the real clipboard is never touched");
                foreach (ComboBoxItem it in collageFrom.Items) if ((string)it.Tag == "col:With friends") collageFrom.SelectedItem = it;
                collageGrid.SelectedIndex = 0; collageTime.IsChecked = false; collageTime.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(S.CollageFrom == "col:With friends" && S.CollageGrid == 3 && !S.CollageTime, "its choices are remembered");
                S.Collections.Add("Empty shelf"); BuildCollage(); foreach (ComboBoxItem it in collageFrom.Items) if ((string)it.Tag == "col:Empty shelf") collageFrom.SelectedItem = it;
                ok(collageShot == null && !collageSave.IsEnabled && !collageCopy.IsEnabled && collageNote.Text.StartsWith("Nothing in this collection"), "an empty collection: nothing to save, and it says so");
                S.Collections.Remove("Empty shelf"); S.CollageFrom = "fav"; S.CollageGrid = 4; S.CollageTime = true; collageWin = null;

                // ================================================================ 6. compact rows
                S.View = "list"; S.Compact = false; RebuildGrid(); FitWidth(1180);
                var h1 = cards.Values.First().Height; var s1 = sideRows.Values.First()[0].Height;
                SetCompact(true);
                var h2 = cards.Values.First().Height; var s2 = sideRows.Values.First()[0].Height;
                ok(h1 == 64 && h2 == 42 && s1 == 30 && s2 == 24, "Compact: list rows 64 -> 42 px, game list rows 30 -> 24 px");
                ok(densityBox.Visibility == Visibility.Visible && densityBox.SelectedIndex == 1 && sizeBox.Visibility == Visibility.Collapsed, "the list view's row size says Compact (cover size is for the grid)");
                S.View = "grid"; RebuildGrid(); ok(densityBox.Visibility == Visibility.Collapsed && sizeBox.Visibility == Visibility.Visible, "the grid: cover size again");
                SetCompact(false); S.View = keepView; RebuildGrid();

                ok(new Version(typeof(Program).Assembly.GetName().Version.ToString()) >= new Version(2, 35) && string.CompareOrdinal(Program.Version, "2.35") >= 0, "version 2.35 or later (" + typeof(Program).Assembly.GetName().Version + ")");   // v2.36: games-236-checks has the exact version
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                if (fv != null) fv.Dispose();
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                Tracker.Processes = keepProcs; GameUpdates.Open = keepOpen; Collage.Clip = keepClip; pickPicture = keepPick; sendFamily = null; askName = null; collageWin = null;
                foreach (var kv in keepData) { var d = S.For(kv.Key); var v = kv.Value; d.Tags = (List<string>)v[0]; d.Status = (string)v[1]; d.Favorite = (bool)v[2]; d.Hidden = (bool)v[3]; d.Backdrop = (string)v[4]; d.NoLogo = (bool)v[5]; d.CustomHero = (string)v[6]; }
                S.Collections = keepCols; S.Compact = keepCompact; S.View = keepView; picked.Clear(); lastBulk = null; bulkShown = false;
                Apply(keepGames.ToList());
                S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }

        // --snap: the 2.35 pictures, normal and narrow (dark or light by the test theme)
        void SnapAll235(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGames = games.ToList(); var keepSel = sel; var keepFilter = S.Filter; var keepView = S.View; var keepCompact = S.Compact; var keepEnv = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST");
            var keepData = S.Games.ToDictionary(k => k.Key, k => new object[] { k.Value.Tags.ToList(), k.Value.Status, k.Value.Favorite, k.Value.Hidden, k.Value.Backdrop, k.Value.NoLogo, k.Value.CustomHero });
            FakeVault fv = null; runRoot = TestRoot;
            Action<string, double, double> shot = (name, h, hn) => { statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus(); Snap.Save(this, Path.Combine(dir, name + "-" + tag + ".png"), 1180, h); Snap.Save(this, Path.Combine(dir, name + "-narrow-" + tag + ".png"), 960, hn); };
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                // the new stores: their games in the library, a page, the list
                string root; var ng = NewStoreGames(out root);
                var withNew = keepGames.ToList(); withNew.AddRange(ng); Apply(withNew);
                S.Filter = "all"; S.View = "grid"; RebuildChips(); RebuildGrid();
                Select(games.First(x => x.Source == "rockstar")); shot("stores-235", 1300, 1500);
                S.View = "list"; RebuildGrid(); Select(games.First(x => x.Source == "itch")); shot("stores-list-235", 1500, 1700);
                S.View = keepView; RebuildGrid();
                File.WriteAllText(Path.Combine(dir, "stores-235-" + tag + ".txt"), string.Join("\r\n", ng.Select(x => x.SourceName + " | " + x.Name + " | " + x.Launch + " " + x.Args + " | uninstall: " + UninstallHow(x) + " | updates: " + GameUpdates.Plan(x).Says)));
                Apply(keepGames.ToList());
                // the logo and the background picker
                var ds = G("Delta Shift"); Select(ds); shot("logo-235", 780, 640);
                ShowLook(heroBorder); lookPop.IsOpen = false; var lpc = lookPop.Child; lookPop.Child = null;
                var lw = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = lpc };
                Snap.Save(lw, Path.Combine(dir, "background-picker-235-" + tag + ".png"), 404, 0); lw.Content = null; lookPop.Child = lpc;
                SetBackdrop(ds, "header"); shot("background-header-235", 780, 640);
                S.For(ds.Id).NoLogo = true; SetBackdrop(ds, "cover"); shot("background-cover-nologo-235", 780, 640); S.For(ds.Id).NoLogo = false; ResetLook(ds);
                string fam; var proot = MakePackages234(out fam);
                var xs = Library.XboxFrom(new[] { Path.Combine(proot, @"WindowsApps\Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test")), Path.Combine(MakePackages(), @"XboxGames\Blocky Builders Launcher") }, TestApps(fam));
                var withX = keepGames.ToList(); withX.AddRange(xs); Apply(withX);
                var bbg = games.First(x => x.Id == "xbox:Contoso.BlockyBuilders"); Select(bbg); SetBackdrop(bbg, "cover"); shot("logo-store-235", 780, 640); S.For(bbg.Id).Backdrop = "";
                Apply(keepGames.ToList());
                // bulk editing: picked covers and the bar, the list, after Hide (Undo)
                S.Filter = "all"; S.View = "grid"; RebuildChips(); RebuildGrid(); Select(G("Delta Shift"));
                var vis = Visible(); ClearPicks(); lastBulk = null; foreach (var i in new[] { 1, 2, 4 }) ClickGame(vis[i], ModifierKeys.Control);
                gridScroll.ScrollToVerticalOffset(0); shot("bulk-235", 1500, 1500);
                S.View = "list"; RebuildGrid(); shot("bulk-list-235", 1300, 1300);
                var am = AddMenu();
                File.WriteAllText(Path.Combine(dir, "bulk-235-menus-" + tag + ".txt"), "ADD: " + string.Join(" | ", am.Items.OfType<MenuItem>().Select(x => (string)x.Header)) + "\r\nREMOVE: " + string.Join(" | ", RemoveMenu().Items.OfType<MenuItem>().Select(x => (string)x.Header)) +
                    "\r\nSTATUS: " + string.Join(" | ", StatusMenu().Items.OfType<MenuItem>().Select(x => (string)x.Header)) + "\r\nFAVORITE: " + string.Join(" | ", FavMenu().Items.OfType<MenuItem>().Select(x => (string)x.Header)));
                bulkHideBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); shot("bulk-undo-235", 1300, 1300);
                UndoBulk(); ClearPicks(); lastBulk = null; S.View = keepView; RebuildGrid();
                // Back up saves: Vault not installed (greyed), then a made-up Vault that knows the game
                var hp = G("Hollow Pines"); Select(hp); shot("saves-off-235", 780, 640);
                File.WriteAllText(Path.Combine(dir, "saves-235-" + tag + ".txt"), "not installed: " + savesBtn.ToolTip + " | menu: " + GameMenu(hp).Items.OfType<MenuItem>().Select(x => (string)x.Header).First(x => x.StartsWith("Back up saves")));
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", VaultDir(true, VaultStatus(false, null))); fv = new FakeVault();
                familySig = null; Select(hp); shot("saves-ready-235", 900, 760);
                File.AppendAllText(Path.Combine(dir, "saves-235-" + tag + ".txt"), "\r\nready: " + savesBtn.ToolTip + " | enabled " + savesBtn.IsEnabled + " | menu: " + GameMenu(hp).Items.OfType<MenuItem>().Select(x => (string)x.Header).First(x => x.StartsWith("Back up saves")));
                fv.Dispose(); fv = null; Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv); familySig = null; ShowHero();
                // Share my library
                var cw = BuildCollage(); Snap.Save(cw, Path.Combine(dir, "collage-235-" + tag + ".png"), 560, 0);
                if (collageShot != null) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(collageShot)); using (var f = File.Create(Path.Combine(dir, "collage-picture-235-" + tag + ".png"))) enc.Save(f); }
                foreach (ComboBoxItem it in collageFrom.Items) if ((string)it.Tag == "year") collageFrom.SelectedItem = it;
                collageGrid.SelectedIndex = 2; collageTime.IsChecked = false; S.CollageTime = false; DrawCollage();
                Snap.Save(cw, Path.Combine(dir, "collage-year-235-" + tag + ".png"), 560, 0);
                if (collageShot != null) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(collageShot)); using (var f = File.Create(Path.Combine(dir, "collage-picture-year-235-" + tag + ".png"))) enc.Save(f); }
                S.CollageFrom = "fav"; S.CollageGrid = 4; S.CollageTime = true; collageWin = null;
                // compact rows: the list and the game list, and the switch in Settings > Look
                S.View = "list"; S.Compact = true; RebuildGrid(); shot("compact-235", 2000, 2000);
                ToggleSidebar(); Snap.Save(this, Path.Combine(dir, "compact-235-narrow-list-" + tag + ".png"), 960, 2000); ToggleSidebar();
                S.Compact = false; RebuildGrid(); shot("comfortable-235", 2000, 2000);
                S.View = keepView; RebuildGrid();
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-235-measure.png"), 1180, 780); GoToSection("Look");
                Snap.Save(this, Path.Combine(dir, "settings-look-235-" + tag + ".png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-235-measure.png"), 960, 640); GoToSection("Look");
                Snap.Save(this, Path.Combine(dir, "settings-look-235-narrow-" + tag + ".png"), 960, 640);
                try { File.Delete(Path.Combine(dir, "settings-235-measure.png")); } catch { }
                gearBtn.IsChecked = false;
            }
            finally
            {
                if (fv != null) fv.Dispose();
                Environment.SetEnvironmentVariable("HALLOW_FAMILY_TEST", keepEnv);
                foreach (var kv in keepData) { var d = S.For(kv.Key); var v = kv.Value; d.Tags = (List<string>)v[0]; d.Status = (string)v[1]; d.Favorite = (bool)v[2]; d.Hidden = (bool)v[3]; d.Backdrop = (string)v[4]; d.NoLogo = (bool)v[5]; d.CustomHero = (string)v[6]; }
                picked.Clear(); lastBulk = null; bulkShown = false; S.Compact = keepCompact; S.View = keepView; collageWin = null; familySig = null;
                Apply(keepGames.ToList()); S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
