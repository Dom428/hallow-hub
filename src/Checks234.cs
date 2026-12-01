// Hallow Hub v2.34 - checks for Steam achievements, how long to beat, playtime by day, your week in games and Store / Xbox games,
// run by --snap into games-234-checks.txt ("ok" / "FAIL" per line, the count at the end), and the 2.34 snapshots. Made-up Steam stats
// files (tiny binary KeyValues written here, in the test folder), made-up packages and processes, made-up playtime, and a stub instead
// of howlongtobeat.com - never Steam's real files, the Store, WindowsApps or the internet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        static readonly string[] AchWords = { "First Light", "Star Charter", "Long Haul", "Quiet Orbit", "Night Shift", "Comet Tail", "Deep Field", "Red Giant", "Dust Lanes", "Cold Start",
            "Solar Wind", "Slingshot", "Moon Walker", "Signal Found", "Last Ember", "Blue Shift", "Event Horizon", "Ring Runner", "Afterglow", "Clean Sweep" };
        static Dictionary<string, object> KV(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static int Unix(DateTime t) { return (int)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }

        // a made-up game's stats files: total achievements (32 a block), which bits are unlocked (and how many days ago), which are hidden;
        // icons for the first few in librarycache\<appid>, one in steam\games; userFile=false leaves out your stats (only the list is known)
        static void MakeStats(string root, string appid, int total, int[] unlocked, int[] hidden, bool userFile, DateTime now)
        {
            var stats = new Dictionary<string, object>(); var cacheB = new Dictionary<string, object>();
            for (int blk = 0; blk * 32 < total; blk++)
            {
                var bits = new Dictionary<string, object>(); long data = 0; var times = new Dictionary<string, object>();
                for (int b = 0; b < 32 && blk * 32 + b < total; b++)
                {
                    int n = blk * 32 + b; string icon = "ach" + appid + "_" + n + ".jpg", gray = "ach" + appid + "_" + n + "_gray.jpg";
                    bits[b.ToString()] = KV("name", "ACH_" + n, "display", KV("name", KV("english", AchWords[n % AchWords.Length] + (n >= AchWords.Length ? " II" : ""), "german", "Erfolg " + n, "token", "#ACH_" + n),
                        "desc", KV("english", "Made-up goal number " + (n + 1) + " for the checks.", "token", "#ACH_DESC_" + n), "hidden", Array.IndexOf(hidden, n) >= 0 ? "1" : "0", "icon", icon, "icon_gray", gray), "bit", b);
                    int u = Array.IndexOf(unlocked, n);
                    if (u >= 0) { data |= 1L << b; times[b.ToString()] = Unix(now.AddDays(-(unlocked.Length - u) * 2).AddHours(-3)); }
                }
                stats[(blk + 1).ToString()] = KV("type", "4", "id", (blk + 1).ToString(), "bits", bits);
                cacheB[(blk + 1).ToString()] = KV("data", unchecked((int)(uint)data), "AchievementTimes", times);
            }
            stats["9"] = KV("type", "1", "name", "kills", "default", "0");   // a plain stat (not achievements) - skipped
            var dir = Path.Combine(root, @"appcache\stats"); Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "UserGameStatsSchema_" + appid + ".bin"), SteamAchievements.Write(KV(appid, KV("gamename", "Made-up " + appid, "version", "3", "stats", stats))));
            var mine = Path.Combine(dir, "UserGameStats_3_" + appid + ".bin");   // account 3 = the made-up signed-in Steam account
            if (userFile) File.WriteAllBytes(mine, SteamAchievements.Write(KV("cache", KV("crc", 12345, "PendingChanges", 0).Concat(cacheB).ToDictionary(k => k.Key, k => k.Value))));
            else if (File.Exists(mine)) File.Delete(mine);
            var lc = Path.Combine(root, @"appcache\librarycache", appid);
            string[] cols = { "#F07820", "#5AB4F0", "#6ED28C", "#A98BE0", "#F0BE5A", "#F05A8C" };
            for (int n = 0; n < Math.Min(total, 6); n++)
            {
                var f = Path.Combine(lc, "ach" + appid + "_" + n + ".jpg"); if (!File.Exists(f)) MakePng(f, 64, 64, cols[n % cols.Length]);
                var g = Path.Combine(lc, "ach" + appid + "_" + n + "_gray.jpg"); if (!File.Exists(g)) MakePng(g, 64, 64, "#77707F");
            }
            var sg = Path.Combine(root, @"steam\games", "ach" + appid + "_6.jpg"); if (total > 6 && !File.Exists(sg)) MakePng(sg, 64, 64, "#5AD2E0");
        }
        // the made-up library's achievements: Starfall Rangers 12 of 40 (2 hidden still locked), Delta Shift 10 of 12 (close to 100%),
        // Lethal Orbit's list without your stats, Hollow Pines nothing on this PC
        static void MakeLibraryStats(string root, DateTime now)
        {
            MakeStats(root, "3100010", 40, new[] { 0, 1, 2, 3, 5, 8, 13, 21, 31, 33, 34, 38 }, new[] { 30, 39, 38 }, true, now);
            MakeStats(root, "2507950", 12, Enumerable.Range(0, 10).ToArray(), new int[0], true, now);
            MakeStats(root, "1966720", 24, new int[0], new int[0], false, now);
        }
        // made-up Store packages beyond 2.33's: a WindowsApps game whose name is an ms-resource reference, and leftover files
        string MakePackages234(out string family)
        {
            MakePackages(); var root = Path.Combine(TestRoot, "packages234"); family = "Contoso.Nightfall_" + Library.PublisherId("CN=Contoso Test");
            var n = Path.Combine(root, @"WindowsApps\Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test"));
            if (!File.Exists(Path.Combine(n, "MicrosoftGame.config")))
            {
                Directory.CreateDirectory(n);
                File.WriteAllText(Path.Combine(n, "MicrosoftGame.config"), "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Game configVersion=\"1\">\n  <Identity Name=\"Contoso.Nightfall\" Publisher=\"CN=Contoso Test\" Version=\"2.0.1.0\"/>\n" +
                    "  <ShellVisuals DefaultDisplayName=\"ms-resource:GameDisplayName\" PublisherDisplayName=\"Contoso\" Square150x150Logo=\"Logo.png\" BackgroundColor=\"#1E2A4A\"/>\n</Game>\n");
                MakePng(Path.Combine(n, "Logo.scale-200.png"), 300, 300, "#3A5AA8");
                File.WriteAllBytes(Path.Combine(n, "Nightfall.exe"), new byte[3 << 20]);   // 3 MB of nothing: the install size
            }
            var left = Path.Combine(root, @"XboxGames\Old Leftover\Content");
            if (!File.Exists(Path.Combine(left, "MicrosoftGame.config")))
            {
                Directory.CreateDirectory(left);
                File.WriteAllText(Path.Combine(left, "MicrosoftGame.config"), "<Game><Identity Name=\"Contoso.Gone\" Publisher=\"CN=Contoso Test\"/><ShellVisuals DefaultDisplayName=\"Gone Game\"/></Game>");
            }
            return root;
        }
        static List<Tuple<string, string>> TestApps(string family)
        {
            return new List<Tuple<string, string>> { Tuple.Create("Contoso.BlockyBuilders_" + Library.PublisherId("CN=Contoso Test") + "!Game", "Blocky Builders"),
                Tuple.Create(family + "!Game", "Nightfall Express"), Tuple.Create("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Calculator") };
        }

        public string Checks234(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepRoot = SteamAchievements.Root; var keepAcc = SteamAchievements.Account; var keepHttp = Hltb.Http; var keepNow = Hltb.Now; var keepSleep = Hltb.Sleep;
            var keepProcs = Tracker.Processes; var keepOpen = GameUpdates.Open; var keepGames = games.ToList(); var keepSel = sel; var keepFilter = S.Filter;
            bool keepLook = S.HltbLookup, keepCover = S.CoverTrophies; string keepProblem = S.HltbProblem;
            var touched = new Dictionary<string, double[]>();
            Func<Game, GameData> D = g => { var d = S.For(g.Id); if (!touched.ContainsKey(g.Id)) touched[g.Id] = new[] { d.HltbMain, d.HltbExtra, d.HltbAll }; return d; };
            try
            {
                var now = DateTime.Now;
                // ---- binary KeyValues
                var kv = KV("a", KV("s", "text \u00E9", "i", -5, "l", 1L << 40, "n", KV("deep", "x")));
                var back = SteamAchievements.Parse(SteamAchievements.Write(kv));
                var ba = back["a"] as Dictionary<string, object>;
                ok(ba != null && (string)ba["s"] == "text \u00E9" && (int)ba["i"] == -5 && (long)ba["l"] == 1L << 40 && (string)((Dictionary<string, object>)ba["n"])["DEEP"] == "x", "binary KeyValues: strings (UTF-8), ints, 64-bit ints and nested blocks read back; names ignore case");
                var bytes = SteamAchievements.Write(kv); bool threw = false;
                try { SteamAchievements.Parse(bytes.Take(bytes.Length - 9).ToArray()); } catch (FormatException) { threw = true; }
                ok(threw, "a file cut short is refused (FormatException), never half-read");

                // ---- reading made-up Steam stats files (a Steam folder inside the test folder)
                var sroot = Path.Combine(TestRoot, "steam-checks"); MakeLibraryStats(sroot, now);
                MakeStats(sroot, "4444", 5, new[] { 0 }, new int[0], true, now);
                File.WriteAllBytes(Path.Combine(sroot, @"appcache\stats\UserGameStats_4_3100010.bin"), SteamAchievements.Write(KV("cache", KV("1", KV("data", -1), "2", KV("data", 255)))));   // another account's: all unlocked
                File.WriteAllBytes(Path.Combine(sroot, @"appcache\stats\UserGameStatsSchema_5555.bin"), new byte[] { 0, 0x35, 0x35, 0 });   // broken
                Func<string> filesState = () => string.Join("|", Directory.GetFiles(sroot, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var before = filesState();
                SteamAchievements.Root = () => sroot; SteamAchievements.Account = () => 3; SteamAchievements.Forget();
                var sr = SteamAchievements.For("3100010");
                ok(sr != null && sr.Problem == null && sr.Total == 40 && sr.Unlocked == 12 && Math.Floor(sr.Pct) == 30, "40 achievements in two blocks of bits, 12 unlocked (30%) - the plain stat block is skipped (" + (sr == null ? "-" : sr.Unlocked + " of " + sr.Total) + ")");
                ok(sr.All[31].Unlocked && !sr.All[30].Unlocked && sr.All[33].Unlocked && sr.All[0].Name == "First Light" && sr.All[0].Desc.StartsWith("Made-up goal number 1"),
                    "bit 31 counts (not a sign), the second block's bits line up, names and descriptions in English");
                ok(sr.HiddenLocked == 2 && sr.All[38].Hidden && sr.All[38].Unlocked, "hidden: 2 still locked (they stay hidden), 1 unlocked (shown)");
                var rec = sr.Recent(3);
                ok(rec.Count == 3 && rec[0].Key == "ACH_38" && rec[1].Key == "ACH_34" && rec[0].When > rec[1].When && rec[0].When.Value.Date == now.AddDays(-2).AddHours(-3).Date, "recent unlocks, newest first: " + string.Join(", ", rec.Select(a => a.Name)));
                ok(sr.All[0].Icon != null && sr.All[0].Icon.StartsWith(Path.Combine(sroot, @"appcache\librarycache\3100010")) && sr.All[6].Icon != null && sr.All[6].Icon.Contains(@"steam\games") && sr.All[20].Icon == null && sr.All[2].IconGray.EndsWith("_gray.jpg"),
                    "icons from Steam's library cache, then steam\\games; none cached = none (a neutral picture is drawn)");
                ok(SteamAchievements.For("1966720").Problem == SteamAchievements.OpenOnce && SteamAchievements.For("1966720").Total == 24, "the list without your stats file: 24 known, \"" + SteamAchievements.OpenOnce + "\"");
                ok(SteamAchievements.For("3100020").Problem == SteamAchievements.NoSchema && SteamAchievements.For("3100020").Total == 0, "no files at all: says to open them in Steam once (no guess)");
                ok(SteamAchievements.For("5555").Problem != null && SteamAchievements.For("5555").Problem.Contains("couldn't be read"), "a broken file: says it couldn't be read");
                SteamAchievements.Account = () => 4; SteamAchievements.Forget();
                ok(SteamAchievements.For("3100010").Unlocked == 40, "another account's file is only used for that account (account 4 sees its own 40 of 40)");
                SteamAchievements.Account = () => 3; SteamAchievements.Language = "german"; SteamAchievements.Forget();
                ok(SteamAchievements.For("3100010").All[0].Name == "Erfolg 0", "Steam's language is used when the file has it");
                SteamAchievements.Language = "english"; SteamAchievements.Forget();
                ok(filesState() == before, "Steam's files are only read - all " + before.Split('|').Length + " unchanged");
                SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Forget();
                ok(SteamAchievements.Root() == Path.Combine(TestLibrary.Root, "steam") && Library.SteamPath() == null, "a test run only ever looks in <test folder>\\steam, never at the real Steam");
                ok(SteamAchievements.Account() == 3, "the account: the signed-in Steam account (made-up account 3 in tests)");

                // ---- on the page, the cover, the filter (the made-up library)
                SteamAchievements.Root = () => sroot; SteamAchievements.Forget(); S.CoverTrophies = true;
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Game sf = G("Starfall Rangers"), ds = G("Delta Shift"), lo = G("Lethal Orbit"), hp = G("Hollow Pines");
                S.Filter = "all"; RebuildChips(); RebuildGrid(); Select(sf);
                var at = AllText(achCard);
                ok(achCard.Visibility == Visibility.Visible && at.Contains("ACHIEVEMENTS") && at.Contains("12") && at.Contains("of 40") && at.Contains("30%") && at.Contains("RECENT") && at.Contains("All 40 achievements"), "page: " + at);
                achListOpen = true; ShowProgress(sf);
                var lt = AllText(achListCard);
                var listRows = ((UniformGrid)((StackPanel)achListCard.Child).Children[1]).Children.OfType<DockPanel>().ToList();
                ok(listRows.Count == 38 && listRows.Count(r => r.Opacity < 1) == 26 && lt.Contains("+ 2 hidden achievements") && !lt.Contains("Made-up goal number 31.") && !lt.Contains("Made-up goal number 40."),
                    "the full list: 38 shown (12 unlocked first, 26 locked dimmed), the 2 hidden locked ones only counted");
                achListShow = "done"; FillAchList(sr = SteamAchievements.For("3100010"));
                ok(((UniformGrid)((StackPanel)achListCard.Child).Children[1]).Children.Count == 12, "Unlocked: the 12");
                achListShow = "all"; achListOpen = false; ShowProgress(sf);
                Select(lo); var lt2 = AllText(achCard);
                ok(lt2.Contains("?") && lt2.Contains("of 24") && lt2.Contains("24 in all") && lt2.Contains(SteamAchievements.OpenOnce), "only the list known: \"? of 24\" and what to do");
                Select(hp); ok(AllText(achCard).Contains("Steam hasn't kept this game's achievements") && AllText(achCard).Contains("Open in Steam"), "nothing on this PC: says so, with Open in Steam");
                Select(G("Moonlit Market")); ok(achCard.Visibility == Visibility.Collapsed, "a game not on Steam: no achievements card");
                ok(AllText(cards[sf.Id]).Contains("30%") && AllText(cards[ds.Id]).Contains("83%") && !AllText(cards[lo.Id]).Contains("%"), "covers: the achievement % next to the playtime (Starfall 30%, Delta Shift 83%; none when not known)");
                S.CoverTrophies = false; RebuildGrid();
                ok(!AllText(cards[sf.Id]).Contains("30%"), "Achievement % on covers off: not shown");
                S.CoverTrophies = true; RebuildChips();
                var chipNames = chips.Children.OfType<ToggleButton>().Select(c => AllText(c)).ToList();
                ok(chipNames.Contains("Close to 100%"), "the Close to 100% filter is offered (" + string.Join(", ", chipNames) + ")");
                S.Filter = "near"; RebuildGrid();
                ok(Visible().Count == 1 && Visible()[0] == ds, "Close to 100%: only Delta Shift (10 of 12) - not Starfall (30%), not a game whose stats aren't known");
                S.Filter = "all"; RebuildChips(); RebuildGrid();

                // ---- how long to beat: parsing, the request, the cache, the limits, failures (a stub instead of the site)
                ok(Hltb.ParseHours("12") == 720 && Hltb.ParseHours("12.5") == 750 && Hltb.ParseHours("12,5") == 750 && Hltb.ParseHours("12h 30m") == 750 && Hltb.ParseHours("1:30") == 90 && Hltb.ParseHours("90m") == 90 && Hltb.ParseHours("") == 0 && Hltb.ParseHours("soon") == -1,
                    "times you type: 12, 12.5, 12,5, 12h 30m, 1:30, 90m; empty = none; words refused");
                ok(Hltb.SearchPathIn("x=1;fetch(\"/api/seek/\".concat(\"ab12\").concat(\"cd34\"),{method:\"POST\"})") == "/api/seek/ab12cd34" && Hltb.SearchPathIn("fetch(\"/api/find/\" + \"zz9\", o)") == "/api/find/zz9" && Hltb.SearchPathIn("nothing here") == null,
                    "the search address is read from the site's script (both ways it has been written); not there = not guessed");
                var q = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Hltb.Query("Starfall  Rangers"));
                var terms = ((System.Collections.ArrayList)q["searchTerms"]).Cast<string>().ToList();
                ok(terms.SequenceEqual(new[] { "Starfall", "Rangers" }) && !Hltb.Query("Starfall Rangers").Contains("steam") && !Hltb.Query("Starfall Rangers").Contains(Environment.UserName), "the search sends the game's name (as words) and nothing about you");
                HltbTimes ht;
                ok(Hltb.ParseSearch("{\"data\":[{\"game_name\":\"Starfall Rangers II\",\"comp_main\":1},{\"game_name\":\"Starfall Rangers\",\"comp_main\":45000,\"comp_plus\":72000,\"comp_100\":126000}]}", "Starfall Rangers", out ht) && ht != null && ht.Main == 750 && ht.Extra == 1200 && ht.All == 2100,
                    "the answer: the same name wins; seconds -> 12.5 h / 20 h / 35 h");
                ok(Hltb.ParseSearch("{\"data\":[]}", "x", out ht) && ht == null && !Hltb.ParseSearch("<html>", "x", out ht) && !Hltb.ParseSearch("{\"games\":[]}", "x", out ht), "no match = understood, nothing; another shape = not understood");
                var calls = new List<string>(); var clock = new DateTime(2026, 12, 1, 20, 0, 0); string js = "a;fetch(\"/api/seek/\".concat(\"k1\").concat(\"k2\"),{})"; string answer = null;
                Hltb.Now = () => clock; Hltb.Sleep = ms => clock = clock.AddMilliseconds(ms); Hltb.ResetForTests();
                Hltb.Http = (url, post) =>
                {
                    calls.Add(clock.ToString("HH:mm:ss") + " " + (post == null ? "GET " : "POST ") + url + (post == null ? "" : " " + post));
                    if (post != null) return answer ?? "{\"data\":[{\"game_name\":\"" + new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(post)["searchTerms"].ToString() + "\",\"comp_main\":36000}]}";
                    return url.EndsWith("/") ? "<script src=\"/_next/static/chunks/pages/_app-abc123.js\"></script>" : url.Contains("_app-") ? js : null;
                };
                answer = "{\"data\":[{\"game_name\":\"Starfall Rangers\",\"comp_main\":45000,\"comp_plus\":72000,\"comp_100\":126000}]}";
                string problem; var got = Hltb.Lookup("Starfall Rangers", out problem);
                ok(got != null && got.Main == 750 && problem == null && calls.Count == 3 && calls[2].Contains("POST https://howlongtobeat.com/api/seek/k1k2") && calls[2].Contains("\"searchTerms\":[\"Starfall\",\"Rangers\"]"),
                    "a lookup: the page, its script, then one search with the name (" + calls.Count + " requests)");
                Hltb.Lookup("Starfall Rangers", out problem);
                ok(calls.Count == 3, "asked again: from the cache, no request");
                answer = "{\"data\":[]}"; Hltb.Lookup("Moonlit Market", out problem);
                var posts = calls.Where(c => c.Contains("POST")).ToList();
                ok(posts.Count == 2 && (DateTime.Parse("2026-12-01 " + posts[1].Substring(0, 8)) - DateTime.Parse("2026-12-01 " + posts[0].Substring(0, 8))).TotalSeconds >= 10 && calls.Count(c => c.Contains("GET")) == 2,
                    "the next game waits its turn: at least 10 seconds between searches (" + posts[0].Substring(0, 8) + ", " + posts[1].Substring(0, 8) + "); the search address is reused");
                bool kn; Hltb.Cached("Moonlit Market", out kn);
                ok(kn && Hltb.Cached("Moonlit Market", out kn) == null, "no match is remembered too (not asked again for 30 days)");
                clock = clock.AddDays(31);
                ok(Hltb.Cached("Starfall Rangers", out kn) == null && !kn, "after 30 days the cache is stale - asked again next time");
                Hltb.ResetForTests(); int n0 = calls.Count; answer = "{\"data\":[]}";
                for (int i = 0; i < 61; i++) { clock = clock.AddSeconds(11); Hltb.Lookup("Game " + i, out problem); }
                ok(problem != null && problem.Contains("60 games today") && calls.Count(c => c.Contains("POST")) - posts.Count == 60, "at most 60 lookups a day: " + problem);
                Hltb.ResetForTests(); typeof(Hltb).GetField("searchPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
                js = "the site changed"; clock = clock.AddDays(2);
                got = Hltb.Lookup("Tidecaller", out problem);
                ok(got == null && problem != null && problem.Contains("couldn't be found"), "the site's script changed: nothing shown, and why: " + problem);
                js = "fetch(\"/api/seek/\".concat(\"k9\"),{})"; answer = "<html>blocked</html>"; clock = clock.AddSeconds(30);
                got = Hltb.Lookup("Tidecaller", out problem);
                ok(got == null && problem != null && problem.Contains("doesn't understand"), "an answer of another shape: nothing shown, and why: " + problem);
                Hltb.Http = keepHttp;
                ok(Hltb.Http("https://howlongtobeat.com/", null) == null, "in a test run the real lookup never goes online (returns nothing)");
                ok(Hltb.Where(300, new HltbTimes { Main = 600, Extra = 900, All = 1500 }) == "You're about 50% through the main story" && Hltb.Where(700, new HltbTimes { Main = 600, Extra = 1000 }) == "Past the main story - about 70% of main + extras" &&
                   Hltb.Where(1600, new HltbTimes { Main = 600, Extra = 900, All = 1500 }) == "You've played longer than a completionist run" && Hltb.Where(0, new HltbTimes { Main = 600 }).StartsWith("Not started yet"), "where you are, in words");
                // on the page
                ok(!new HubSettings().HltbLookup && new HubSettings().CoverTrophies, "lookups are off by default; the cover % is on");
                var old = "{\"Games\":{\"steam:1\":{\"Minutes\":120,\"Days\":[\"2026-11-30=60\"],\"SessionLog\":[\"2026-11-30T20:00:00|60\"]}},\"Filter\":\"all\"}";
                HubSettings olds; using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(old))) olds = (HubSettings)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(HubSettings), new System.Runtime.Serialization.Json.DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(ms);
                ok(olds.Games["steam:1"].Minutes == 120 && olds.Games["steam:1"].MinutesOn(new DateTime(2026, 11, 30)) == 60 && !olds.HltbLookup && olds.CoverTrophies && olds.HltbProblem == "" && olds.Games["steam:1"].HltbMain == 0,
                    "a 2.33 hub.json loads: playtime and days kept, lookups off, cover % on, no times");
                S.HltbLookup = false; S.HltbProblem = ""; Select(sf);
                ok(AllText(hltbCard).Contains("No times yet. Enter them yourself, or turn on HowLongToBeat lookups in Settings.") && AllText(hltbCard).Contains("Look up on HowLongToBeat"), "lookups off, no times: says how to get them");
                var d = D(sf); d.HltbMain = 1500; d.HltbExtra = 2400; d.HltbAll = 4200; ShowProgress(sf);
                var hb = AllText(hltbCard);
                ok(hb.Contains("your times") && hb.Contains("25 h") && hb.Contains("40 h") && hb.Contains("70 h") && hb.Contains(Hltb.Where(Total(sf), MyTimes(sf))) && hb.Contains("Edit times"), "your own times: " + hb);
                hltbEditing = true; FillHltb(sf);
                var boxes = Find<TextBox>(hltbCard).ToList(); var saveB = Find<Button>(hltbCard).First(b => (b.Content as string) == "Save");
                ok(boxes.Count == 3 && boxes[0].Text == "25", "Edit times: three boxes, in hours");
                boxes[0].Text = "12h 30m"; boxes[1].Text = "abc"; saveB.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(hltbEditing && d.HltbMain == 1500 && AllText(hltbCard).Contains("isn't a time Hub understands"), "a time Hub can't read: nothing saved, says so");
                boxes[1].Text = "20"; boxes[2].Text = ""; saveB.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ok(!hltbEditing && d.HltbMain == 750 && d.HltbExtra == 1200 && d.HltbAll == 0, "saved: 12.5 h and 20 h, completionist cleared");
                d.HltbMain = 0; d.HltbExtra = 0; S.HltbLookup = true; Hltb.ResetForTests();
                Hltb.Now = () => DateTime.Now;
                typeof(Hltb).GetField("cache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);   // the cache file, as the app would load it
                Hltb.Http = (url, post) => post != null ? answer : url.EndsWith("/") ? "<script src=\"/_next/static/chunks/pages/_app-x.js\"></script>" : "fetch(\"/api/seek/\".concat(\"k\"),{})";
                answer = "{\"data\":[{\"game_name\":\"Starfall Rangers\",\"comp_main\":45000,\"comp_plus\":72000,\"comp_100\":126000}]}";
                Hltb.Lookup("Starfall Rangers", out problem); ShowProgress(sf);
                ok(AllText(hltbCard).Contains("from howlongtobeat.com") && AllText(hltbCard).Contains("12.5 h"), "lookups on: the site's times, saying where they're from");
                S.HltbProblem = "HowLongToBeat's search couldn't be found - the site has changed or didn't answer."; ShowProgress(sf); ShowHltbState();
                ok(!AllText(hltbCard).Contains("12.5 h") && AllText(hltbCard).Contains("isn't working right now") && hltbState.Visibility == Visibility.Visible && hltbState.Text.StartsWith("Not working right now"),
                    "the lookup broke: no site times on the page, and Settings says so (" + hltbState.Text + ")");
                S.HltbProblem = ""; S.HltbLookup = false; ShowHltbState(); Hltb.Http = keepHttp; Hltb.Now = keepNow; Hltb.Sleep = keepSleep; Hltb.ResetForTests();
                ok(hltbState.Visibility == Visibility.Collapsed, "working again (or off): the note goes");

                // ---- playtime by day, your week (Hub's own day-by-day history: no new data file was needed)
                Select(ds); playDays = 30; FillPlaytime(ds);
                var bars = Find<Grid>(playCard).First(gr => gr.ColumnDefinitions.Count >= 30);
                var dsd = S.For(ds.Id); double m30 = Enumerable.Range(0, 30).Sum(i => dsd.MinutesOn(DateTime.Today.AddDays(-i)));
                ok(bars.ColumnDefinitions.Count == 30 && bars.Children.Count == 30 && AllText(playCard).Contains(HubSettings.Duration(m30) + " in the last 30 days") && AllText(playCard).Contains("Today"),
                    "30 days: a bar a day, today on the right - " + AllText(playCard));
                playDays = 90; FillPlaytime(ds);
                ok(Find<Grid>(playCard).Any(gr => gr.ColumnDefinitions.Count == 90), "90 days: 90 bars");
                playDays = 30; Select(G("Clockwork Harbor"));
                ok(AllText(playCard).Contains("Nothing in the last 30 days that Hub saw") && !Find<Grid>(playCard).Any(gr => gr.ColumnDefinitions.Count == 30), "never played in Hub: says it fills in as you play (no empty chart)");
                Func<GameData, DateTime, DateTime, double> span = (gd, a, b) => { double t = 0; for (var x = a; x < b; x = x.AddDays(1)) t += gd.MinutesOn(x); return t; };
                double wk = S.Games.Values.Sum(gd => span(gd, DateTime.Today.AddDays(-6), DateTime.Today.AddDays(1))), lw = S.Games.Values.Sum(gd => span(gd, DateTime.Today.AddDays(-13), DateTime.Today.AddDays(-6)));
                var wc = AllText(WeekCard());
                ok(wc.Contains("YOUR WEEK IN GAMES") && wc.Contains(HubSettings.Duration(wk)) && (lw < 1 || wc.Contains(HubSettings.Duration(Math.Abs(wk - lw)) + (wk > lw ? " more" : " less"))) && wc.Contains("of the last 7 days"),
                    "your week: " + wc);
                ok(wc.Contains(games.Where(g => !S.For(g.Id).Hidden).OrderByDescending(g => span(S.For(g.Id), DateTime.Today.AddDays(-6), DateTime.Today.AddDays(1))).First().Name), "your week: the top game first");
                FillStats(); ok(statsBody.Children.Count > 1 && AllText(statsBody.Children[1]).Contains("YOUR WEEK IN GAMES"), "the week card is on Stats, under the four totals");

                // ---- Store / Xbox games (made-up packages and processes)
                string family; var proot = MakePackages234(out family);
                Func<string> pkgState = () => string.Join("|", Directory.GetFiles(proot, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + "@" + File.GetLastWriteTimeUtc(f).Ticks + "@" + new FileInfo(f).Length));
                var pkgBefore = pkgState();
                ok(Library.StoreName("ms-resource:GameDisplayName", "Nightfall Express", "Contoso.Nightfall_2.0.1.0_x64__abc", "Contoso.Nightfall") == "Nightfall Express" &&
                   Library.StoreName(null, null, "Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test"), "Contoso.Nightfall") == "Nightfall" &&
                   Library.StoreName("Blocky Builders Launcher", "Blocky Builders", "x", "y") == "Blocky Builders Launcher" && Library.StoreName(null, "9NBLGGH4R315", null, "Contoso.BlockyBuilders") == "Blocky Builders",
                    "real names: the game's own, else Start's, never an ms-resource reference or a package id (else the id's words)");
                var xs = Library.XboxFrom(new[] { Path.Combine(MakePackages(), @"XboxGames\Blocky Builders Launcher"), Path.Combine(proot, @"WindowsApps\Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test")),
                    Path.Combine(proot, @"XboxGames\Old Leftover"), Path.Combine(proot, "Locked"), Path.Combine(proot, "Missing") }, TestApps(family));
                var nf = xs.FirstOrDefault(x => x.Id == "xbox:Contoso.Nightfall");
                ok(xs.Count == 2 && nf != null && nf.Name == "Nightfall Express" && nf.Launch == @"shell:AppsFolder\" + family + "!Game" && nf.PackageFamily == family && xs[0].Name == "Blocky Builders Launcher",
                    "packages: an XboxGames game and a WindowsApps one, launched by AUMID (" + (nf == null ? "-" : nf.Launch) + "); leftovers and unreadable folders skipped");
                ok(nf.StoreLogo != null && nf.StoreLogo.EndsWith("Logo.scale-200.png") && nf.IconExe != null && nf.IconExe.EndsWith("Nightfall.exe"), "its own tile and exe, read from the package folder");
                // playtime: the package's own process, wherever it runs from
                var tr = new Tracker(); var started = new List<string>(); var stopped = new List<string>(); var counted = 0.0;
                tr.Started = g => started.Add(g.Name); tr.Stopped = (g, since) => stopped.Add(g.Name); tr.Counted = (g, m) => counted += m;
                var procs = new List<Tracker.Proc> { new Tracker.Proc { Id = 900, Name = "Nightfall", Path = @"C:\Program Files\WindowsApps\Contoso.Nightfall_2.0.1.0_x64__x\bin\Nightfall.exe", Family = family },
                    new Tracker.Proc { Id = 901, Name = "Calculator", Path = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator\Calculator.exe", Family = "Microsoft.WindowsCalculator_8wekyb3d8bbwe" } };
                Tracker.Processes = () => procs;
                tr.Poll(xs);
                ok(started.SequenceEqual(new[] { "Nightfall Express" }) && tr.Now.ContainsKey(nf.Id), "a Store game's process (by its package, not its folder) counts as playing it; another app's doesn't");
                procs.Clear(); tr.Poll(xs); tr.Poll(xs);
                ok(stopped.SequenceEqual(new[] { "Nightfall Express" }), "it closes: the session ends (after two looks, as for every game)");
                procs.Add(new Tracker.Proc { Id = 902, Name = "Blocky", Path = Path.Combine(MakePackages(), @"XboxGames\Blocky Builders Launcher\Content\Blocky.exe") }); tr.Poll(xs);
                ok(started.Count == 2 && started[1] == "Blocky Builders Launcher", "a game in its own folder still counts by its folder");
                Tracker.Processes = keepProcs;
                // uninstall: Windows Settings' page for the package (only opened - here recorded)
                var opened = new List<string>(); GameUpdates.Open = (t, a) => { opened.Add(t); return null; };
                int customs = S.Custom.Count; StartUninstall(nf);
                ok(opened.SequenceEqual(new[] { "ms-settings:appsfeatures-app?" + family }) && S.Custom.Count == customs && UninstallHow(nf).Contains("Windows Settings"),
                    "Uninstall: opens the game's page in Windows Settings (" + opened.FirstOrDefault() + ") - 2.33 only dropped it from the list");
                ok(StoreUninstallLink(new Game { Source = "xbox" }) == "ms-settings:appsfeatures", "no package family known: Settings' app list");
                GameUpdates.Open = keepOpen;
                // in the library: its name, its size, its page
                var withX = keepGames.ToList(); withX.AddRange(xs); Apply(withX);
                var nf2 = games.First(x => x.Id == nf.Id);
                ok(nf2.SizeBytes == Library.DirSize(nf.InstallDir) && nf2.SizeBytes >= 3L << 20, "install size measured (" + Size(nf2.SizeBytes) + ")");
                Select(nf2);
                ok(AllText(heroPills).Contains("Xbox") && AllText(heroPills).Contains(Size(nf2.SizeBytes)) && achCard.Visibility == Visibility.Collapsed && hltbCard.Visibility == Visibility.Visible, "its page: Xbox, its size, how long to beat (no Steam achievements)");
                ok(pkgState() == pkgBefore, "packages are only read - their files are unchanged");
                Apply(keepGames.ToList());

                ok(new Version(typeof(Program).Assembly.GetName().Version.ToString()) >= new Version(2, 34) && string.CompareOrdinal(Program.Version, "2.34") >= 0, "version 2.34 or later (" + typeof(Program).Assembly.GetName().Version + ")");   // v2.35: games-235-checks has the exact version
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                SteamAchievements.Root = keepRoot; SteamAchievements.Account = keepAcc; SteamAchievements.Language = "english"; SteamAchievements.Forget();
                Hltb.Http = keepHttp; Hltb.Now = keepNow; Hltb.Sleep = keepSleep; Hltb.ResetForTests(); Tracker.Processes = keepProcs; GameUpdates.Open = keepOpen;
                S.HltbLookup = keepLook; S.CoverTrophies = keepCover; S.HltbProblem = keepProblem; hltbEditing = false; achListOpen = false; playDays = 30;
                foreach (var kv in touched) { var d = S.For(kv.Key); d.HltbMain = kv.Value[0]; d.HltbExtra = kv.Value[1]; d.HltbAll = kv.Value[2]; }
                if (games.Count != keepGames.Count) Apply(keepGames.ToList());
                S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }

        // --snap: the 2.34 pictures (dark or light by the test theme; normal and narrow) - made-up stats files in <test folder>\steam
        void SnapAll234(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepSel = sel; var keepFilter = S.Filter; var keepGames = games.ToList();
            bool keepLook = S.HltbLookup; string keepProblem = S.HltbProblem;
            var keepHttp = Hltb.Http; double[] keepT = null; Game sfT = null;
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                MakeLibraryStats(SteamAchievements.Root(), DateTime.Now); SteamAchievements.Forget();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                S.Filter = "all"; RebuildChips(); RebuildGrid();
                Action<string, double, double, double> shot = (name, h, hn, scrollTo) =>
                {
                    Snap.Save(this, Path.Combine(dir, name + "-" + tag + ".png"), 1180, h);
                    Snap.Save(this, Path.Combine(dir, name + "-narrow-" + tag + ".png"), 960, hn);
                };
                // achievements: the page, then the full list
                var sf = sfT = G("Starfall Rangers"); Select(sf);
                var d = S.For(sf.Id); keepT = new[] { d.HltbMain, d.HltbExtra, d.HltbAll }; d.HltbMain = 9000; d.HltbExtra = 15000; d.HltbAll = 24000;   // your times (in memory only)
                ShowProgress(sf);
                shot("achievements-234", 1400, 1600, 0);
                achListOpen = true; ShowProgress(sf); shot("achievements-list-234", 2500, 3300, 0); achListOpen = false; ShowProgress(sf);
                Select(G("Lethal Orbit")); shot("achievements-openonce-234", 1400, 1600, 0);
                // how long to beat: entering times, no times yet, and the lookup broken (Settings and the page)
                Select(sf); hltbEditing = true; FillHltb(sf); shot("hltb-edit-234", 1400, 1600, 0); hltbEditing = false;
                Select(G("Pixel Kart Rally")); shot("hltb-none-234", 1400, 1600, 0);
                S.HltbLookup = true; S.HltbProblem = "HowLongToBeat's search couldn't be found - the site has changed or didn't answer. Times you enter yourself still work."; ShowProgress(sel);
                shot("hltb-broken-234", 1400, 1600, 0);
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-234-measure.png"), 1180, 780); GoToSection("Game progress");
                Snap.Save(this, Path.Combine(dir, "settings-progress-234-" + tag + ".png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-234-measure.png"), 960, 640); GoToSection("Game progress");
                Snap.Save(this, Path.Combine(dir, "settings-progress-234-narrow-" + tag + ".png"), 960, 640);
                try { File.Delete(Path.Combine(dir, "settings-234-measure.png")); } catch { }
                gearBtn.IsChecked = false; S.HltbLookup = keepLook; S.HltbProblem = keepProblem; ShowHltbState();
                // playtime by day (30 and 90 days)
                Select(G("Delta Shift")); playDays = 30; ShowProgress(sel); shot("playtime-30-234", 1400, 1700, 0);
                playDays = 90; ShowProgress(sel); shot("playtime-90-234", 1400, 1700, 0); playDays = 30;
                // Close to 100% and the cover %
                S.Filter = "near"; RebuildChips(); RebuildGrid(); Select(G("Delta Shift"));
                Snap.Save(this, Path.Combine(dir, "near-234-" + tag + ".png"), 1180, 1900); Snap.Save(this, Path.Combine(dir, "near-234-narrow-" + tag + ".png"), 960, 2100);
                S.Filter = "all"; RebuildChips(); RebuildGrid();
                // the week card on Stats
                ShowLibrary(); statsBtn.IsChecked = true;
                Snap.Save(this, Path.Combine(dir, "week-234-" + tag + ".png"), 1180, 900); Snap.Save(this, Path.Combine(dir, "week-234-narrow-" + tag + ".png"), 960, 760);
                statsBtn.IsChecked = false;
                // a Store game's page (made-up packages)
                string family; var proot = MakePackages234(out family);
                var xs = Library.XboxFrom(new[] { Path.Combine(MakePackages(), @"XboxGames\Blocky Builders Launcher"), Path.Combine(proot, @"WindowsApps\Contoso.Nightfall_2.0.1.0_x64__" + Library.PublisherId("CN=Contoso Test")) }, TestApps(family));
                var withX = keepGames.ToList(); withX.AddRange(xs); Apply(withX);
                Select(games.First(x => x.Id == "xbox:Contoso.Nightfall")); shot("xbox-234", 1400, 1600, 0);
                var gm = GameMenu(sel); File.WriteAllText(Path.Combine(dir, "xbox-234-menu.txt"), string.Join("\r\n", gm.Items.OfType<MenuItem>().Select(m => (string)m.Header)) + "\r\n\r\nUninstall says: " + UninstallHow(sel));
            }
            finally
            {
                hltbEditing = false; achListOpen = false; playDays = 30; S.HltbLookup = keepLook; S.HltbProblem = keepProblem; Hltb.Http = keepHttp;
                if (keepT != null && sfT != null) { var d = S.For(sfT.Id); d.HltbMain = keepT[0]; d.HltbExtra = keepT[1]; d.HltbAll = keepT[2]; }
                Apply(keepGames.ToList()); S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
