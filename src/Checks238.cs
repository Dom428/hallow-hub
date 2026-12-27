// Hallow Hub v2.38 - checks for player counts, review scores, server status, anti-cheat badges, launch options and the wishlist price
// watch, run by --snap into games-238-checks.txt ("ok" / "FAIL" per line, the count at the end), and the 2.38 snapshots. Every network
// answer here is canned (LiveNet.Get is a stub - nothing goes online); processes, closing and reopening apps and CPU priority are
// stand-ins (no real app is closed, opened or changed); anti-cheat folders are made-up ones in the test folder, only listed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        // canned answers, shaped like the real ones (checked against the live sites when 2.38 was written)
        const string PlayersJson = "{\"response\":{\"player_count\":%N%,\"result\":1}}";
        const string SummaryJson = "{\"success\":1,\"query_summary\":{\"num_reviews\":0,\"review_score\":8,\"review_score_desc\":\"Very Positive\",\"total_positive\":44353,\"total_negative\":3857,\"total_reviews\":48210},\"reviews\":[],\"cursor\":\"*\"}";
        static string HistoryJson(int[][] months, int[][] recent)
        {
            Func<int[][], string> arr = a => "[" + string.Join(",", a.Select((x, i) => "{\"date\":" + (1700000000 + i * 86400) + ",\"recommendations_up\":" + x[0] + ",\"recommendations_down\":" + x[1] + "}")) + "]";
            return "{\"success\":1,\"results\":{\"start_date\":1600000000,\"end_date\":1800000000,\"weeks\":[],\"rollups\":" + arr(months) + ",\"rollup_type\":\"month\",\"recent\":" + arr(recent) + "}}";
        }
        const string EpicOk = "{\"page\":{\"id\":\"x\",\"name\":\"Epic Games Public\",\"url\":\"https://status.epicgames.com\"},\"status\":{\"indicator\":\"none\",\"description\":\"All Systems Operational\"}}";
        const string EpicMinor = "{\"page\":{\"id\":\"x\",\"name\":\"Epic Games Public\"},\"status\":{\"indicator\":\"minor\",\"description\":\"Minor Service Outage\"}}";
        const string EpicMajor = "{\"page\":{\"id\":\"x\"},\"status\":{\"indicator\":\"major\",\"description\":\"Partial System Outage\"}}";
        const string RiotNone = "{\"id\": \"EUW1\", \"name\": \"EU West\", \"maintenances\": [], \"incidents\": []}";
        const string RiotMaint = "{\"id\": \"EUW1\", \"maintenances\": [{\"id\": 1, \"maintenance_status\": \"in_progress\", \"titles\": [{\"locale\": \"de_DE\", \"content\": \"Kontotransfer nicht verf\u00fcgbar\"}, {\"locale\": \"en_US\", \"content\": \"Account Transfers Unavailable\"}]}, {\"id\": 2, \"maintenance_status\": \"complete\", \"titles\": [{\"locale\": \"en_US\", \"content\": \"Old work\"}]}], \"incidents\": []}";
        const string RiotIncident = "{\"id\": \"EU\", \"maintenances\": [], \"incidents\": [{\"id\": 3, \"incident_severity\": \"warning\", \"titles\": [{\"locale\": \"en_US\", \"content\": \"Ranked queue delays\"}]}]}";
        const string RiotCritical = "{\"id\": \"EU\", \"maintenances\": [], \"incidents\": [{\"id\": 4, \"incident_severity\": \"critical\", \"titles\": [{\"locale\": \"en_US\", \"content\": \"Login issues\"}]}]}";
        const string XboxOk = "<?xml version=\"1.0\" encoding=\"utf-8\"?><ServiceStatus><Status><Overall><State>None</State><Id>1</Id></Overall></Status></ServiceStatus>";
        const string XboxBad = "<?xml version=\"1.0\"?><ServiceStatus><Status><Overall><State>Impacted</State><Id>3</Id></Overall></Status></ServiceStatus>";

        // made-up game folders with anti-cheat files in them (empty files, in the test folder)
        static string MakeAcFolders()
        {
            var root = Path.Combine(TestRoot, "anticheat-238");
            Action<string, string> f = (game, rel) => { var p = Path.Combine(root, game, rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); if (!File.Exists(p)) File.WriteAllBytes(p, new byte[0]); };
            Action<string, string> dirOnly = (game, rel) => Directory.CreateDirectory(Path.Combine(root, game, rel));
            f("eac", @"EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe"); f("eac", "start_protected_game.exe"); f("eac", "Game.exe");
            f("battleye", @"BattlEye\BEService_x64.exe"); f("battleye", "Game_BE.exe");
            dirOnly("ace", @"Win64\AntiCheatExpert"); f("gameguard", @"GameGuard\GameMon.des");
            f("ricochet", "randgrid.sys"); f("ricochet", "cod.exe");
            f("javelin", @"__Installer\EAAntiCheat\EAAntiCheat.Installer.exe"); f("denuvo", "denuvo-anti-cheat-update-service.exe");
            dirOnly("xigncode", "XIGNCODE"); dirOnly("equ8", "equ8"); f("mhyprot", "mhyprot3.sys");
            f("punkbuster", @"pb\PnkBstrA.exe"); f("clean", "Game.exe"); f("clean", @"Sound\ricochet_hit.wav"); f("clean", @"Data\anticheat_notes.txt");
            f("deep", @"a\b\c\d\e\f\g\EasyAntiCheat\x.dll"); dirOnly("unreal", @"Game\DeltaShift\Binaries\Win64\AntiCheatExpert"); f("unreal", @"Game\DeltaShift\Content\Paks\a.pak");   // v2.48: Delta Force's layout
            f("art", @"a\b\Content\c\EasyAntiCheat\x.dll");
            Directory.CreateDirectory(Path.Combine(root, "script")); File.WriteAllText(Path.Combine(root, "script", "steam_install.vdf"), "\"InstallScript\"\n{\n\t\"Run Process\"\n\t{\n\t\t\"Install Denuvo Anti-Cheat\" { \"Process 1\" \"Installers/AntiCheatInstaller.exe\" }\n\t\t\"Install Elytra Anti-Cheat\" { \"Process 1\" \"Installers/Elytra-Setup.exe\" }\n\t}\n}\n");
            Directory.CreateDirectory(Path.Combine(root, "plainscript")); File.WriteAllText(Path.Combine(root, "plainscript", "installscript.vdf"), "\"InstallScript\"\n{\n\t\"Run Process\" { \"DirectX\" { \"Process 1\" \"_CommonRedist/DXSETUP.exe\" } }\n}\n"); f("third", @"a\b\EasyAntiCheat\x.dll");
            return root;
        }

        public string Checks238(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            // everything this changes is put back at the end
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepProcs = Tracker.Processes; var keepCloser = CloseApps.Closer; var keepReopener = CloseApps.Reopener; var keepIsRun = CloseApps.IsRunning;
            var keepPrio = SetPriority; var keepShown = HallowDialog.Shown; var keepOff = HallowDialog.Offscreen; var keepDiscord = ServerStatus.DiscordInstalled; var keepSleep = Wishlist.Sleep;
            bool kP = S.PlayersOn, kC = S.CardPlayers, kR = S.ReviewsOn, kS = S.ServersOn, kA = S.AntiCheatOn, kSale = S.SaleAlerts, kDiscOn = S.DiscordOnStart, kRecap = S.DiscordRecap;
            string kRiot = S.RiotRegion, kFac = S.FAntiCheat, kSort = S.Sort, kFilter = S.Filter, kView = S.View, kCountry = S.StoreCountry, kProfile = S.SteamProfile; int kBreak = S.BreakMinutes;
            var keepSel = sel; var keepFrozen = HubSettings.Frozen;
            var calls = new List<string>(); var clock = DateTime.Now; Func<string, HttpAnswer> answer = null;
            try
            {
                LiveNet.ResetForTests(); PlayerCounts.ResetForTests(); SteamReviews.ResetForTests(); ServerStatus.ResetForTests();
                LiveNet.Now = () => clock;
                LiveNet.Get = url => { calls.Add(url); return answer == null ? new HttpAnswer() : answer(url); };
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Game ds = G("Delta Shift"), sf = G("Starfall Rangers"), lo = G("Lethal Orbit"), mm = G("Moonlit Market"), hp = G("Hollow Pines"), fb = G("Frostbite Outpost"), qs = G("Quiet Signal");
                S.PlayersOn = S.CardPlayers = S.ReviewsOn = S.ServersOn = S.AntiCheatOn = true; S.Filter = "all"; S.FAntiCheat = ""; S.Sort = "recent"; RebuildChips(); RebuildGrid();

                // ---------------------------------------------------------------- 1. the network rules
                var real = keepGet("http://example.invalid/players");
                ok(real.Code == -1, "a plain http:// address is refused before anything is sent (HTTPS only)");
                var urls = new[] { PlayerCounts.Url("2507950"), SteamReviews.SummaryUrl("2507950"), SteamReviews.HistoryUrl("2507950"), ServerStatus.Url("epic"), ServerStatus.Url("discord"), ServerStatus.Url("xbox"),
                    ServerStatus.Url("riot-lol:euw1"), ServerStatus.Url("riot-val:eu"), Wishlist.PricesUrl(new[] { "1966720", "2507950" }, "de") };
                ok(urls.All(u => u.StartsWith("https://")), "every address Hub asks is HTTPS (" + urls.Length + " kinds)");
                ok(urls.All(u => u.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && u.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0), "no user or PC name in any of them - only app ids (and the store country for prices)");
                ok(PlayerCounts.Url("2507950") == "https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid=2507950", "players: Steam's public GetNumberOfCurrentPlayers, keyless, the app id only");
                ok(ServerStatus.Url("epic") == "https://status.epicgames.com/api/v2/status.json" && ServerStatus.Url("discord") == "https://discordstatus.com/api/v2/status.json" && ServerStatus.Url("riot-lol:euw1") == "https://lol.secure.dyn.riotcdn.net/channels/public/x/status/euw1.json" && ServerStatus.Url("steam") == null,
                    "status pages: Epic Games and Discord (Statuspage), Riot's own status files, Xbox's; none for Steam");
                answer = u => new HttpAnswer { Code = 429 };
                ok(PlayerCounts.Fetch("2507950") == null && calls.Count == 1, "429 Too Many Requests: no count");
                ok(PlayerCounts.Fetch("2507950") == null && calls.Count == 1 && LiveNet.BackedOffUntil("api.steampowered.com") != null, "...and Steam isn't asked again while Hub backs off (" + calls.Count + " request)");
                clock = clock.AddMinutes(6); PlayerCounts.Fetch("2507950");
                var until2 = LiveNet.BackedOffUntil("api.steampowered.com");
                ok(calls.Count == 2 && until2 != null && Math.Round((until2.Value - clock).TotalMinutes) == 10, "after 5 minutes it asks once more; a second 429 waits 10 minutes (doubling)");
                ok(LiveNet.Allowed("store.steampowered.com"), "backing off one site doesn't stop the others");
                LiveNet.ResetForTests(); calls.Clear();

                // ---------------------------------------------------------------- 2. player counts
                ok(PlayerCounts.Parse("{\"response\":{\"player_count\":560519,\"result\":1}}") == 560519, "the answer: {\"response\":{\"player_count\":560519,\"result\":1}} -> 560,519");
                ok(PlayerCounts.Parse("{\"response\":{\"result\":42}}") == null && PlayerCounts.Parse("<html>") == null && PlayerCounts.Parse("") == null && PlayerCounts.Parse("{\"response\":{\"player_count\":5,\"result\":2}}") == null,
                    "no such app (result 42), an error page, nothing, a failed result: no count (never a made-up 0)");
                answer = u => u.Contains("appid=2507950") ? new HttpAnswer { Code = 200, Body = PlayersJson.Replace("%N%", "12431") } : new HttpAnswer();
                var got = PlayerCounts.Fetch("2507950");
                ok(got == 12431 && calls.Count == 1 && calls[0] == PlayerCounts.Url("2507950") && PlayerCounts.Of("2507950").Now == 12431, "a count from Steam is kept with its time");
                ok(PlayerCounts.Fetch("abc") == null && PlayerCounts.Fetch("1;drop") == null && calls.Count == 1, "only real app ids are ever asked about");
                ok(PlayerCounts.Fetch("3100010") == null && PlayerCounts.Of("3100010") == null, "offline (no answer): no count, nothing invented");
                ok(PlayerCounts.Fetch("2507950") == 12431 && PlayerCounts.Fresh("2507950"), "fresh for 10 minutes");
                answer = u => new HttpAnswer(); PlayerCounts.Fetch("2507950");
                ok(PlayerCounts.Of("2507950").Now == 12431, "offline later: the last count stays");
                // today's peak and the 30-day trend from Hub's own samples
                PlayerCounts.ResetForTests(); var today = clock.Date.AddHours(12);
                for (int day = 40; day >= 1; day--) for (int k = 0; k < 4; k++) PlayerCounts.Record("2507950", 9000 + day * 10 + k * 100, today.AddDays(-day).AddHours(k));
                PlayerCounts.Record("2507950", 11000, today.AddHours(-3)); PlayerCounts.Record("2507950", 14002, today.AddHours(-1)); PlayerCounts.Record("2507950", 12431, today);
                var e = PlayerCounts.Of("2507950"); var tr = PlayerCounts.Trend("2507950");
                ok(PlayerCounts.TodayPeak("2507950") == 14002 && e.Now == 12431, "today's peak: the highest Hub saw today (14,002), now 12,431");
                ok(e.Days.Count == 30 && tr.Length == 30 && tr.Count(x => x >= 0) == 30, "kept: 30 days, one summary line a day (" + e.Days.Count + "), older days dropped");
                ok(Math.Abs(tr[29] - (11000 + 14002 + 12431) / 3.0) < 0.01 && Math.Abs(tr[28] - (9010 * 4 + 600) / 4.0) < 0.01, "the trend: each day's average of Hub's own checks");
                PlayerCounts.ResetForTests(); for (int i = 0; i < PlayerCounts.MaxGames + 50; i++) PlayerCounts.Record((100000 + i).ToString(), i, clock.AddMinutes(-1000 + i));
                ok(PlayerCounts.Games == PlayerCounts.MaxGames && PlayerCounts.Of("100000") == null && PlayerCounts.Of((100000 + PlayerCounts.MaxGames + 49).ToString()) != null, "capped at " + PlayerCounts.MaxGames + " games - the ones asked about longest ago go first");
                // saved and read back (in the test folder)
                HubSettings.Frozen = false; PlayerCounts.SaveNow(); HubSettings.Frozen = keepFrozen;
                var pf = Path.Combine(LiveNet.Dir, PlayerCounts.File); long size = File.Exists(pf) ? new FileInfo(pf).Length : -1;
                PlayerCounts.Reload();
                ok(size > 0 && size < 200 * 1024 && PlayerCounts.Games == PlayerCounts.MaxGames && pf.StartsWith(TestLibrary.Root), "saved to players.json in the test folder and read back (" + (size / 1024) + " KB for " + PlayerCounts.MaxGames + " games)");
                try { File.Delete(pf); } catch { }
                PlayerCounts.ResetForTests();
                var ci = System.Globalization.CultureInfo.CurrentCulture;
                ok(LiveNet.Short(950) == "950" && LiveNet.Short(12431) == (12.4).ToString("0.#", ci) + "k" && LiveNet.Short(560519) == "560k" && LiveNet.Short(1250000) == (1.3).ToString("0.#", ci) + "M", "the badge's short form: 950, 12.4k, 560k, 1.3M");

                // on the covers, the sort, the page
                PlayerCounts.Record("2507950", 12431, clock.AddMinutes(-2)); PlayerCounts.Record("2507950", 14002, clock.AddMinutes(-60)); PlayerCounts.Record("2507950", 12431, clock.AddMinutes(-2));
                PlayerCounts.Record("3100010", 88000, clock.AddMinutes(-3)); PlayerCounts.Record("1966720", 950, clock.AddMinutes(-4)); PlayerCounts.Record("3100020", 300, clock.AddHours(-30));
                S.View = "grid"; RebuildGrid();
                ok(AllText(cards[ds.Id]).Contains(LiveNet.Short(12431)) && AllText(cards[sf.Id]).Contains("88k") && AllText(cards[lo.Id]).Contains("950"), "covers: a small players badge (12.4k, 88k, 950)");
                ok(!AllText(cards[hp.Id]).Contains("300") && !AllText(cards[mm.Id]).Contains("playing"), "no badge from a count over a day old, none for a game not on Steam");
                S.CardPlayers = false; RebuildGrid(); bool hiddenBadge = !AllText(cards[ds.Id]).Contains(LiveNet.Short(12431));
                S.CardPlayers = true; S.PlayersOn = false; RebuildGrid(); bool offBadge = !AllText(cards[ds.Id]).Contains(LiveNet.Short(12431));
                S.PlayersOn = true; RebuildGrid();
                ok(hiddenBadge && offBadge, "the badge goes with \"Player count on covers\" off, and with player counts off");
                S.View = "list"; RebuildGrid(); var listText = AllText(cards[ds.Id]); S.View = "grid"; RebuildGrid();
                ok(listText.Contains(LiveNet.Short(12431) + " playing"), "the list view: a players column");
                S.Sort = "popular"; var pop = Visible().Select(x => x.Name).ToList();
                ok(pop.IndexOf("Starfall Rangers") < pop.IndexOf("Delta Shift") && pop.IndexOf("Delta Shift") < pop.IndexOf("Lethal Orbit") && pop.IndexOf("Lethal Orbit") < pop.IndexOf("Hollow Pines") && pop.IndexOf("Lethal Orbit") < pop.IndexOf("Moonlit Market"),
                    "Popular right now: most players first, games without a recent count after (" + string.Join(", ", pop.Take(4)) + ")");
                ok(sortBox.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == "popular" && (string)i.Content == "Popular right now"), "the sort list has Popular right now");
                S.Sort = "recent"; RebuildGrid();
                int before = calls.Count;
                Select(ds);
                var pt = AllText(playersCard);
                ok(playersCard.Visibility == Visibility.Visible && pt.Contains(LiveNet.Count(12431)) && pt.Contains("playing now") && pt.Contains("Today's peak " + LiveNet.Count(14002)) && pt.Contains("LAST 30 DAYS"), "page: " + pt);
                ok(AllText(heroFacts).Contains("PLAYING NOW") && AllText(heroFacts).Contains(LiveNet.Count(12431)), "next to Play: PLAYING NOW " + LiveNet.Count(12431));
                ok(calls.Count == before, "a snapshot run never asks the network by itself (" + (calls.Count - before) + " requests)");
                Select(mm);
                ok(AllText(playersCard).Contains("Player counts are only available for Steam games.") && reviewsCard.Visibility == Visibility.Collapsed && !AllText(heroFacts).Contains("PLAYING NOW"), "a game not on Steam: \"Player counts are only available for Steam games.\" - no count from anywhere else, no review card");
                PlayerCounts.Record("3100020", 300, clock.AddHours(-2)); Select(hp);
                ok(AllText(playersCard).Contains("Couldn't reach Steam lately"), "a count over an hour old says it's the last one Hub got");
                // the lookups when a page opens (the stub stands in for Steam; answers waited for)
                liveNetForTests = true; liveSync = true; liveTried.Clear(); calls.Clear();
                answer = u => u.Contains("GetNumberOfCurrentPlayers") ? new HttpAnswer { Code = 200, Body = PlayersJson.Replace("%N%", "4321") } : u.Contains("/appreviews/") ? new HttpAnswer { Code = 200, Body = SummaryJson } :
                    u.Contains("appreviewhistogram") ? new HttpAnswer { Code = 200, Body = HistoryJson(new[] { new[] { 100, 20 } }, new[] { new[] { 30, 3 }, new[] { 20, 2 } }) } : new HttpAnswer();
                Select(G("Pixel Kart Rally"));
                ok(calls.Count(c => c.Contains("GetNumberOfCurrentPlayers")) == 1 && calls.Count(c => c.Contains("/appreviews/3100030")) == 1 && calls.Count(c => c.Contains("appreviewhistogram/3100030")) == 1 && AllText(playersCard).Contains(LiveNet.Count(4321)),
                    "opening a Steam game: its count and its reviews are asked once (" + calls.Count + " requests)");
                int n1 = calls.Count; ShowHero(); ShowHero(); Select(ds); Select(G("Pixel Kart Rally"));
                ok(calls.Count(c => c.Contains("3100030")) == 3, "opening it again: answered from what Hub has (fresh), no more requests");
                answer = u => new HttpAnswer(); liveTried.Clear(); PlayerCounts.ResetForTests(); calls.Clear(); Select(G("Tidecaller")); Select(G("Tidecaller")); ShowHero();
                ok(calls.Count(c => c.Contains("GetNumberOfCurrentPlayers")) == 1, "offline: one try, then 3 minutes before trying again - the page never loops on a failure");
                S.PlayersOn = false; S.ReviewsOn = false; liveTried.Clear(); calls.Clear(); Select(G("Ember Road"));
                ok(calls.Count(c => c.Contains("steampowered")) == 0 && playersCard.Visibility == Visibility.Collapsed && reviewsCard.Visibility == Visibility.Collapsed, "player counts and reviews off: nothing asked, no cards");
                S.PlayersOn = true; S.ReviewsOn = true; liveNetForTests = false; liveSync = false;
                // the 15-minute round: which games
                PlayerCounts.ResetForTests(); PlayerCounts.Record("1966720", 950, clock.AddMinutes(-2));
                var hid = G("Ember Road"); S.For(hid.Id).Hidden = true; Select(ds);
                var cand = LiveCandidates(true);
                ok(cand.Count > 0 && cand[0] == "2507950" && !cand.Contains("1966720") && !cand.Contains("3100060") && cand.All(LiveNet.IsAppId) && cand.Count <= LiveBatch,
                    "a round: the open game first, Steam games in view, not hidden ones, not ones asked in the last 10 minutes, at most " + LiveBatch + " (" + string.Join(",", cand) + ")");
                var keepFav = games.ToDictionary(x => x.Id, x => S.For(x.Id).Favorite);
                foreach (var x in games) S.For(x.Id).Favorite = false; S.For(G("Clockwork Harbor").Id).Favorite = true;
                var candHidden = LiveCandidates(false);
                ok(candHidden.Contains("3100040") && candHidden.Contains("2507950") && !candHidden.Contains("3100050"), "Hub in the tray: only favorites and games played in the last 30 days (" + string.Join(",", candHidden) + ")");
                foreach (var kv in keepFav) S.For(kv.Key).Favorite = kv.Value; S.For(hid.Id).Hidden = false;

                // ---------------------------------------------------------------- 3. review scores
                var words = new[] { SteamReviews.Words(960, 1000), SteamReviews.Words(44353, 48210), SteamReviews.Words(27, 30), SteamReviews.Words(75, 100), SteamReviews.Words(50, 100),
                    SteamReviews.Words(30, 100), SteamReviews.Words(3, 30), SteamReviews.Words(10, 100), SteamReviews.Words(100, 1000), SteamReviews.Words(4, 5), SteamReviews.Words(0, 0) };
                ok(string.Join("|", words) == "Overwhelmingly Positive|Very Positive|Positive|Mostly Positive|Mixed|Mostly Negative|Negative|Very Negative|Overwhelmingly Negative|5 user reviews|No user reviews", "Steam's words: " + string.Join(", ", words));
                var rs = new ReviewScore();
                ok(SteamReviews.ParseSummary(SummaryJson, rs) && rs.Desc == "Very Positive" && rs.Pct == 92 && rs.Total == 48210, "the review summary: Very Positive, 92% of 48,210");
                ok(!SteamReviews.ParseSummary("<html>", new ReviewScore()) && !SteamReviews.ParseSummary("{\"success\":2}", new ReviewScore()), "not JSON, or not a success: not understood");
                SteamReviews.ResetForTests(); calls.Clear();
                answer = u => u.Contains("/appreviews/") ? new HttpAnswer { Code = 200, Body = SummaryJson } : u.Contains("appreviewhistogram") ? new HttpAnswer { Code = 200, Body = HistoryJson(new[] { new[] { 900, 100 } }, Enumerable.Range(0, 30).Select(i => new[] { 40, 10 }).ToArray()) } : new HttpAnswer();
                var r1 = SteamReviews.Fetch("2507950");
                ok(r1 != null && r1.Desc == "Very Positive" && r1.Total == 48210 && r1.From == "appreviews" && r1.RecentTotal == 1500 && r1.RecentPct == 80 && r1.RecentDesc == "Very Positive" && calls.Count == 2,
                    "overall from the summary; the last 30 days from the review history (80% of 1,500 - Very Positive)");
                calls.Clear(); SteamReviews.ResetForTests();
                answer = u => u.Contains("/appreviews/") ? new HttpAnswer { Code = 302, Location = "https://store.steampowered.com/" } : u.Contains("appreviewhistogram") ? new HttpAnswer { Code = 200, Body = HistoryJson(new[] { new[] { 1000, 100 }, new[] { 200, 32 } }, new[] { new[] { 4, 1 } }) } : new HttpAnswer();
                var r2 = SteamReviews.Fetch("3100010");
                ok(r2 != null && r2.From == "histogram" && r2.Pos == 1200 && r2.Total == 1332 && r2.Desc == "Very Positive" && r2.RecentTotal == 0 && SteamReviews.SummaryBroken, "the summary sends Hub elsewhere (302): the overall score is summed from the review history instead (1,200 of 1,332); 5 recent reviews are too few for a recent score");
                calls.Clear(); SteamReviews.Fetch("1966720");
                ok(calls.Count == 1 && calls[0].Contains("appreviewhistogram"), "...and the summary isn't asked again this run");
                SteamReviews.ResetForTests(); answer = u => new HttpAnswer();
                ok(SteamReviews.Fetch("2507950") == null && SteamReviews.Of("2507950") == null, "offline: no score (nothing invented)");
                answer = u => u.Contains("/appreviews/") ? new HttpAnswer { Code = 200, Body = SummaryJson } : u.Contains("appreviewhistogram") ? new HttpAnswer { Code = 200, Body = HistoryJson(new[] { new[] { 900, 100 } }, Enumerable.Range(0, 30).Select(i => new[] { 40, 10 }).ToArray()) } : new HttpAnswer();
                SteamReviews.Fetch("2507950"); clock = clock.AddHours(23);
                ok(SteamReviews.Fresh("2507950"), "kept a day"); clock = clock.AddHours(2);
                ok(!SteamReviews.Fresh("2507950"), "...and asked again after that"); clock = clock.AddHours(-25);
                answer = u => u.Contains("/appreviews/") ? new HttpAnswer { Code = 200, Body = "{\"success\":1,\"query_summary\":{\"review_score_desc\":\"No user reviews\",\"total_positive\":0,\"total_reviews\":0}}" } : new HttpAnswer { Code = 200, Body = HistoryJson(new int[0][], new int[0][]) };
                var r3 = SteamReviews.Fetch("3100040");
                ok(r3 != null && r3.None, "a game with no reviews: says so");
                Select(ds); var rt = AllText(reviewsCard);
                ok(reviewsCard.Visibility == Visibility.Visible && rt.Contains("Very Positive") && rt.Contains("92% of " + LiveNet.Count(48210)) && rt.Contains("LAST 30 DAYS") && rt.Contains("80% of " + LiveNet.Count(1500)), "page: " + rt);
                Select(G("Clockwork Harbor")); ok(AllText(reviewsCard).Contains("No user reviews on Steam yet."), "page, no reviews: \"No user reviews on Steam yet.\"");

                // ---------------------------------------------------------------- 4. server status
                Func<string, string> st = j => { var s = ServerStatus.ParseStatuspage(j); return s == null ? "null" : s.State + ":" + s.Text; };
                ok(st(EpicOk) == "ok:All Systems Operational" && st(EpicMinor) == "minor:Minor Service Outage" && st(EpicMajor) == "major:Partial System Outage" && st(EpicMajor.Replace("major", "critical")) == "major:Partial System Outage" &&
                    st(EpicOk.Replace("none", "maintenance")) == "maintenance:All Systems Operational" && st("<html>") == "null" && st(EpicOk.Replace("none", "purple")) == "null", "Statuspage: none / minor / major / critical / maintenance; anything else isn't guessed");
                Func<string, string> rr = j => { var s = ServerStatus.ParseRiot(j); return s == null ? "null" : s.State + ":" + s.Text; };
                ok(rr(RiotNone) == "ok:No known issues" && rr(RiotMaint) == "maintenance:Maintenance: Account Transfers Unavailable" && rr(RiotIncident) == "minor:1 known issue: Ranked queue delays" && rr(RiotCritical) == "major:1 known issue: Login issues" && rr("{}") == "null",
                    "Riot: no issues / maintenance (in English; finished ones ignored) / a warning / a critical incident");
                ok(ServerStatus.ParseXbox(XboxOk).State == "ok" && ServerStatus.ParseXbox(XboxBad).State == "minor" && ServerStatus.ParseXbox("<x/>") == null, "Xbox: None = up and running, anything else = limited");
                string why; var riotLol = new Game { Id = "riot:league_of_legends", Name = "League of Legends", Source = "riot" }; var riotVal = new Game { Id = "riot:valorant", Name = "VALORANT", Source = "riot" }; var riotLor = new Game { Id = "riot:bacon", Name = "Legends of Runeterra", Source = "riot" };
                ok(ServerStatus.ServiceFor(mm, "", out why) == "epic" && ServerStatus.ServiceFor(new Game { Id = "xbox:x", Source = "xbox", Name = "x" }, "", out why) == "xbox" &&
                    ServerStatus.ServiceFor(riotLol, "euw", out why) == "riot-lol:euw1" && ServerStatus.ServiceFor(riotVal, "euw", out why) == "riot-val:eu" && ServerStatus.ServiceFor(riotVal, "na", out why) == "riot-val:na", "games to services: Epic Games, Xbox, League (euw1) and VALORANT (eu / na)");
                ok(ServerStatus.ServiceFor(riotLol, "", out why) == null && why.Contains("Pick your Riot region"), "Riot without a region: says to pick one");
                ok(ServerStatus.ServiceFor(riotLor, "euw", out why) == null && ServerStatus.ServiceFor(ds, "", out why) == null && why.Contains("Steam has no official status page") && ServerStatus.ServiceFor(fb, "", out why) == null && why.Contains("Battle.net"),
                    "Steam: none (\"" + ServerStatus.ServiceFor(ds, "", out why) + why + "\"); Battle.net: none - no unofficial sites");
                ServerStatus.ResetForTests(); calls.Clear(); answer = u => u.Contains("epicgames") ? new HttpAnswer { Code = 200, Body = EpicMinor } : new HttpAnswer();
                var s1 = ServerStatus.Check("epic"); ServerStatus.Check("epic"); clock = clock.AddMinutes(4); ServerStatus.Check("epic");
                ok(s1 != null && s1.State == "minor" && s1.Name == "Epic Games" && calls.Count == 1, "checked once and kept for 5 minutes (" + calls.Count + " request)");
                clock = clock.AddMinutes(2); ServerStatus.Check("epic");
                ok(calls.Count == 2, "...then asked again");
                ServerStatus.ResetForTests(); answer = u => new HttpAnswer();
                var s2 = ServerStatus.Check("discord");
                ok(s2.State == "unknown" && s2.Text == "Couldn't check right now" && !s2.Bad, "no answer: \"Couldn't check right now\" - never shown as fine");
                ServerStatus.ResetForTests(); answer = u => u.Contains("epicgames") ? new HttpAnswer { Code = 200, Body = EpicOk } : u.Contains("discordstatus") ? new HttpAnswer { Code = 200, Body = EpicOk.Replace("Epic Games Public", "Discord") } : new HttpAnswer();
                ServerStatus.Check("epic"); ServerStatus.Check("discord");
                ServerStatus.DiscordInstalled = () => false; Select(mm); var svt = AllText(serversCard);
                ok(svt.Contains("Epic Games") && svt.Contains("All Systems Operational") && !svt.Contains("Discord") && svt.Contains("Status page"), "page (Epic game): " + svt);
                ServerStatus.DiscordInstalled = () => true; Select(mm);
                ok(AllText(serversCard).Contains("Discord (voice and chat)"), "with Discord on this PC, its status too");
                Select(ds); var svs = AllText(serversCard);
                ok(svs.Contains("Steam has no official status page") && !svs.Contains("Steam:") && svs.Contains("Discord"), "page (Steam game): no Steam line, says why; Discord still shown");
                ServerStatus.DiscordInstalled = () => false; S.ServersOn = false; Select(mm);
                ok(serversCard.Visibility == Visibility.Collapsed, "Server status off: no card");
                S.ServersOn = true;
                ServerStatus.ResetForTests(); calls.Clear(); answer = u => u.Contains("epicgames") ? new HttpAnswer { Code = 200, Body = EpicMajor } : new HttpAnswer();
                liveNetForTests = true; liveSync = true; liveTried.Clear(); statusUntil = DateTime.MinValue;
                CheckServersBeforePlay(mm);
                ok(calls.Count == 1 && statusText.Text.Contains("Heads up: Epic Games reports partial system outage"), "before Play: a quick look - \"" + statusText.Text + "\" (the game still starts)");
                calls.Clear(); CheckServersBeforePlay(ds);
                ok(calls.Count == 0, "before Play of a Steam game: nothing asked");
                liveNetForTests = false; liveSync = false;

                // ---------------------------------------------------------------- 5. anti-cheat (read only)
                var acRoot = MakeAcFolders();
                Func<string> filesState = () => string.Join("|", Directory.GetFileSystemEntries(acRoot, "*", SearchOption.AllDirectories).OrderBy(x => x).Select(x => x + "@" + (File.Exists(x) ? File.GetLastWriteTimeUtc(x).Ticks + "/" + new FileInfo(x).Length : "dir")));
                var stateBefore = filesState();
                Func<string, string> det = name => AntiCheat.Line(AntiCheat.Detect(Path.Combine(acRoot, name)));
                var expect = new[] { new[] { "eac", "Easy Anti-Cheat (kernel-level)" }, new[] { "battleye", "BattlEye (kernel-level)" }, new[] { "ace", "ACE (Anti-Cheat Expert) (kernel-level)" }, new[] { "gameguard", "nProtect GameGuard (kernel-level)" },
                    new[] { "ricochet", "Ricochet (kernel-level)" }, new[] { "javelin", "EA Javelin (kernel-level)" }, new[] { "denuvo", "Denuvo Anti-Cheat (kernel-level)" }, new[] { "xigncode", "XIGNCODE3 (kernel-level)" },
                    new[] { "equ8", "EQU8 (kernel-level)" }, new[] { "mhyprot", "mhyprot (kernel-level)" }, new[] { "punkbuster", "PunkBuster" }, new[] { "clean", "None found" } };
                foreach (var x in expect) { var got1 = det(x[0]); ok(got1 == x[1], "anti-cheat in a made-up \"" + x[0] + "\" folder: " + got1); }
                ok(det("third") == "Easy Anti-Cheat (kernel-level)" && det("deep") == "None found", "three folders deep is looked at, eight isn't (a big game's folder stays quick)");
                // v2.48: Delta Force keeps ACE five folders down; THE FINALS only names its two in Steam's install script; VAC and Blizzard's have no file
                ok(det("unreal") == "ACE (Anti-Cheat Expert) (kernel-level)" && det("art") == "None found", "an Unreal game's Binaries\\Win64 is looked at; art folders further down are skipped");
                ok(det("script") == "Denuvo Anti-Cheat (kernel-level), Elytra" && det("plainscript") == "None found", "Steam install script: " + det("script") + "; one that only installs DirectX: none");
                ok(AntiCheat.Line(AntiCheat.For(new Game { Id = "steam:2357570" })) == "Blizzard's own" && AntiCheat.Line(AntiCheat.For(new Game { Id = "bnet:Overwatch" })) == "Blizzard's own", "Overwatch: Blizzard's own, on Steam and Battle.net");
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST")))
                {
                    Directory.CreateDirectory(SteamMeta.Dir); string v1 = Path.Combine(SteamMeta.Dir, "999000001.json"), v2 = Path.Combine(SteamMeta.Dir, "999000002.json");
                    File.WriteAllText(v1, "{\"999000001\":{\"data\":{\"categories\":[{\"id\":1,\"description\":\"Multi-player\"},{\"id\":8,\"description\":\"Valve Anti-Cheat enabled\"}],\"genres\":[]}}}");
                    File.WriteAllText(v2, "{\"999000002\":{\"data\":{\"categories\":[{\"id\":28,\"description\":\"x\"}],\"genres\":[{\"id\":8,\"description\":\"y\"}]}}}");
                    ok(AntiCheat.Line(AntiCheat.For(new Game { Id = "steam:999000001" })) == "VAC (Valve Anti-Cheat)" && AntiCheat.For(new Game { Id = "steam:999000002" }).Count == 0 && AntiCheat.For(new Game { Id = "steam:999000003" }).Count == 0, "VAC from Steam's store details; another number 8 or no details: none");
                    File.Delete(v1); File.Delete(v2);
                }
                else ok(false, "HALLOW_FAMILY_TEST is set");
                ok(det("nope") == "None found" && AntiCheat.Detect(null).Count == 0, "a missing folder: nothing found, no error");
                ok(AntiCheat.For(riotVal).Any(f => f.Name == "Riot Vanguard" && f.Kernel) && AntiCheat.For(riotLor).Count == 0, "VALORANT / League: Riot Vanguard (Riot requires it; it lives outside the game's folder)");
                ok(filesState() == stateBefore, "only the names were read - every file and folder unchanged");
                var src = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "src", "Live.cs");
                if (File.Exists(src))
                {
                    var code = File.ReadAllText(src); var acCode = code.Substring(code.IndexOf("public static class AntiCheat"));
                    var bad = new[] { "Process.", "File.Write", "File.Delete", "File.Move", "File.Copy", "File.Open", "File.Create", "Directory.Delete", "Directory.Move", "Registry", "ServiceController", "DeviceIoControl", "CreateFile" }.Where(w => acCode.Contains(w)).ToList();
                    ok(bad.Count == 0, "the anti-cheat code has no way to start, stop, open, change or query anything - only directory listings and reading the install script (" + (bad.Count == 0 ? "none of Process / File writes / services / drivers" : string.Join(", ", bad)) + ")");
                }
                else ok(false, "src\\Live.cs next to the exe (run --snap from the repo)");
                ok(AntiCheat.IsAntiCheatExe("EasyAntiCheat_EOS.exe") && AntiCheat.IsAntiCheatExe("BEService_x64") && AntiCheat.IsAntiCheatExe("start_protected_game.exe") && AntiCheat.IsAntiCheatExe("vgc.exe") && !AntiCheat.IsAntiCheatExe("DeltaShift.exe"), "anti-cheat process names are known (never given a priority)");
                lock (acCache)
                {
                    acCache.Clear(); foreach (var x in games) acCache[x.Id] = new List<AntiCheat.Found>();
                    acCache[ds.Id] = AntiCheat.Detect(Path.Combine(acRoot, "eac")); acCache[sf.Id] = AntiCheat.Detect(Path.Combine(acRoot, "battleye")); acCache[lo.Id] = AntiCheat.Detect(Path.Combine(acRoot, "punkbuster"));
                }
                S.FAntiCheat = "kernel"; var fk = Visible().Select(x => x.Name).ToList(); S.FAntiCheat = "any"; var fa = Visible().Select(x => x.Name).ToList(); S.FAntiCheat = "none"; var fn = Visible().Select(x => x.Name).ToList();
                ok(fk.Count == 2 && fk.Contains("Delta Shift") && fk.Contains("Starfall Rangers") && fa.Count == 3 && fa.Contains("Lethal Orbit") && !fn.Contains("Delta Shift") && fn.Contains("Moonlit Market") && FilterCount() == 1,
                    "the Anti-cheat filter: kernel-level (" + string.Join(", ", fk) + "), any (+ Lethal Orbit's PunkBuster), none found");
                S.FAntiCheat = ""; RebuildGrid(); FillFilters(); var ftxt = AllText(filterBody);
                ok(ftxt.Contains("ANTI-CHEAT") && ftxt.Contains("Kernel-level") && ftxt.Contains("None found"), "the filters pop-up has Anti-cheat");
                Select(ds); var act = AllText(acCard);
                ok(acCard.Visibility == Visibility.Visible && act.Contains("Easy Anti-Cheat") && act.Contains("kernel-level") && act.Contains("never starts, stops or changes anti-cheat"), "page: " + act);
                Select(mm); ok(AllText(acCard).Contains("None found") && AllText(acCard).Contains("can still have its own built in"), "page, none: says a game can still have its own");
                S.AntiCheatOn = false; Select(ds); ok(acCard.Visibility == Visibility.Collapsed, "Anti-cheat badges off: no card"); S.AntiCheatOn = true;

                // ---------------------------------------------------------------- 6. launch options
                var lroot = Path.Combine(TestRoot, "launch-238"); Directory.CreateDirectory(lroot); var exePath = Path.Combine(lroot, "game.exe"); if (!File.Exists(exePath)) File.WriteAllBytes(exePath, new byte[0]);
                var exeGame = new Game { Id = "custom:launch-238", Name = "Launch test game", Source = "custom", InstallDir = lroot, Launch = exePath };
                var ld = new GameData { LaunchArgs = "-windowed -fps 144", Admin = true };
                var p1 = LaunchInfo(ds, new GameData { LaunchArgs = "-novid -high" }); var p2 = LaunchInfo(exeGame, ld); var p3 = LaunchInfo(mm, new GameData { LaunchArgs = "-novid" });
                ok(p1.FileName == "steam://run/2507950//-novid%20-high/", "Steam with options: " + p1.FileName + " (Steam adds them to the game's own)");
                ok(p2.FileName == exePath && p2.Arguments == "-windowed -fps 144" && p2.Verb == "runas" && p2.WorkingDirectory == lroot, "a game's .exe: its options and run as administrator (" + p2.Arguments + ", " + p2.Verb + ")");
                ok(!(p3.Arguments ?? "").Contains("-novid") && p3.Verb != "runas", "Epic Games: options can't be handed through it, so none are passed (Game settings says so)");
                var gwS = new GameSettingsWindow(ds, new GameData(), S, false); var gwE = new GameSettingsWindow(mm, new GameData(), S, false);
                ok(AllText((DependencyObject)gwS.Content).Contains("Steam may ask you to allow them") && AllText((DependencyObject)gwE.Content).Contains("doesn't take launch options from other apps"), "Game settings is honest about where options go");
                var dprio = AllText((DependencyObject)gwS.Content); var gwK = new GameSettingsWindow(lo, new GameData(), S, false); var lprio = AllText((DependencyObject)gwK.Content);
                ok(dprio.Contains("CPU priority while it runs") && dprio.Contains("Not for this game: it uses Easy Anti-Cheat") && !lprio.Contains("Not for this game") && lprio.Contains("never its launcher, anti-cheat or anything else"),
                    "Game settings: CPU priority - off for a kernel-level anti-cheat game (Delta Shift), offered otherwise (Lethal Orbit's PunkBuster isn't kernel-level)");
                // the priority on the game's own processes only (made-up processes; the stand-in records what would be set)
                var setP = new List<string>(); SetPriority = (pid, cls) => { setP.Add(pid + ":" + cls); return pid == 77 ? "denied" : null; };
                var gdir = lo.InstallDir.TrimEnd('\\');
                Tracker.Processes = () => new List<Tracker.Proc> {
                    new Tracker.Proc { Id = 11, Name = "LethalOrbit", Path = gdir + "\\LethalOrbit.exe" }, new Tracker.Proc { Id = 12, Name = "EasyAntiCheat_EOS", Path = gdir + "\\EasyAntiCheat\\EasyAntiCheat_EOS.exe" },
                    new Tracker.Proc { Id = 13, Name = "UnityCrashHandler64", Path = gdir + "\\UnityCrashHandler64.exe" }, new Tracker.Proc { Id = 14, Name = "chrome", Path = @"C:\Program Files\Google\Chrome\Application\chrome.exe" },
                    new Tracker.Proc { Id = 15, Name = "steam", Path = @"C:\Program Files (x86)\Steam\steam.exe" }, new Tracker.Proc { Id = 16, Name = "LethalOrbit", Path = gdir + "Two\\LethalOrbit.exe" } };
                var lod = S.For(lo.Id); var keepLoPrio = lod.Priority; lod.Priority = "high";
                var said = PriorityOnStart(lo, lod);
                ok(setP.Count == 1 && setP[0] == "11:High" && said.Contains("CPU priority High"), "High priority: only the game's own process (11) - not its anti-cheat, crash helper, Steam, Chrome or a look-alike folder (" + string.Join(", ", setP) + ")");
                ok(ApplyPriority(lo, ProcessPriorityClass.High) == null && setP.Count == 1, "asked again: each process only once");
                var dsd = S.For(ds.Id); var keepDsPrio = dsd.Priority; dsd.Priority = "high"; setP.Clear();
                var saidK = PriorityOnStart(ds, dsd);
                ok(setP.Count == 0 && saidK.Count == 1 && saidK[0].Contains("left alone") && saidK[0].Contains("Easy Anti-Cheat"), "kernel-level anti-cheat: the priority is left alone, and Hub says why (" + saidK[0] + ")");
                ShowChecklist(ds, dsd); var clk = checklist.Text; ShowChecklist(lo, lod); var cll = checklist.Text;
                ok(clk.Contains("CPU priority left alone (kernel-level anti-cheat)") && cll.Contains("CPU priority High"), "\"When this game starts\" lists it");
                Tracker.Processes = () => new List<Tracker.Proc> { new Tracker.Proc { Id = 77, Name = "LethalOrbit", Path = gdir + "\\LethalOrbit.exe" } };
                prioDone.Clear(); var saidD = PriorityOnStart(lo, lod);
                ok(saidD.Count == 1 && saidD[0].Contains("runs as administrator"), "a game running as administrator: says it couldn't");
                lod.Priority = keepLoPrio; dsd.Priority = keepDsPrio; prioDone.Clear(); SetPriority = keepPrio; Tracker.Processes = keepProcs;
                // asking before closing apps, and before opening them again (stand-ins: nothing real is closed or opened)
                HallowDialog.Offscreen = true; var dialogs = new List<string>(); string press = null;
                HallowDialog.Shown = dlg => { dialogs.Add(dlg.Title + " | " + dlg.Text + " | " + string.Join("/", dlg.Labels)); if (press != null) dlg.Press(press); if (dlg.Waiting) dlg.Cancel(); };
                var closed = new List<string>(); var reopened = new List<string>(); var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "discord" };
                CloseApps.IsRunning = en => running.Contains(Path.GetFileNameWithoutExtension(en ?? ""));
                CloseApps.Closer = (en, gd) => { var r = new CloseApps.Result(); foreach (var x in en.Where(x => running.Contains(Path.GetFileNameWithoutExtension(x)))) { closed.Add(Path.GetFileNameWithoutExtension(x)); r.Closed.Add(Path.GetFileNameWithoutExtension(x)); r.Reopen.Add(x); } return r; };
                CloseApps.Reopener = l => { reopened.AddRange(l.Select(Path.GetFileNameWithoutExtension)); return l.Select(Path.GetFileNameWithoutExtension).ToList(); };
                S.DiscordOnStart = false; S.DiscordRecap = false; S.BreakMinutes = 0;
                var fg = new Game { Id = "custom:close-238", Name = "Close test game", Source = "custom", InstallDir = lroot, Launch = "" };
                var fd = S.For(fg.Id); fd.CloseFirst = new List<string> { @"C:\Apps\chrome.exe", "discord.exe", "notepad.exe" }; fd.Preset = ""; fd.GameSession = false; fd.OpenWith = new List<string>(); fd.PowerPlan = "none";
                press = "Leave them open"; AskToClose(fg); OnStarted(fg); var m1 = statusText.Text;
                ok(dialogs.Count == 1 && dialogs[0].StartsWith("Close chrome and discord first?") && dialogs[0].Contains("Nothing is force-closed") && dialogs[0].Contains("can still ask you to save") && dialogs[0].EndsWith("Close them/Leave them open") && !dialogs[0].Contains("notepad"),
                    "Play asks first, only about the apps open now: " + dialogs[0]);
                ok(closed.Count == 0 && m1.Contains("left chrome, discord open, as you said"), "\"Leave them open\": nothing closed (" + m1 + ")");
                OnStopped(fg, DateTime.Now.AddMinutes(-3)); ok(reopened.Count == 0, "...and nothing to open again");
                dialogs.Clear(); press = "Close them"; AskToClose(fg); OnStarted(fg);
                ok(closed.SequenceEqual(new[] { "chrome", "discord" }) && statusText.Text.Contains("closed chrome, discord"), "\"Close them\": closed like clicking X (" + statusText.Text + ")");
                running.Clear(); OnStopped(fg, DateTime.Now.AddMinutes(-3));
                ok(reopened.SequenceEqual(new[] { "chrome", "discord" }) && dialogs.Count == 1, "the game closed: opened again (your choice: Open them again)");
                running.UnionWith(new[] { "chrome", "discord" }); closed.Clear(); reopened.Clear(); dialogs.Clear();
                OnStarted(fg);
                ok(closed.Count == 0 && dialogs.Count == 0 && statusText.Text.Contains("didn't close chrome, discord (the game didn't start from Hub, and Hub asks first)"), "a game started outside Hub: nothing closed, nothing asked during the game - and Hub says so");
                OnStopped(fg, DateTime.Now);
                fd.CloseNoAsk = true; AskToClose(fg); OnStarted(fg);
                ok(dialogs.Count == 0 && closed.Count == 2, "\"Ask me before closing them\" off: closed without a question");
                fd.ReopenAsk = true; running.Clear(); press = "Not now"; OnStopped(fg, DateTime.Now.AddMinutes(-2));
                ok(dialogs.Count == 1 && dialogs[0].StartsWith("Open chrome, discord again?") && reopened.Count == 0, "\"Ask me\" when the game closes: asked, \"Not now\" opens nothing");
                running.UnionWith(new[] { "chrome", "discord" }); dialogs.Clear(); closed.Clear(); OnStarted(fg); running.Clear();
                gamingOverride = () => true; press = "Open again"; OnStopped(fg, DateTime.Now.AddMinutes(-2));
                ok(dialogs.Count == 0 && reopened.Count == 0 && reopenOffer != null, "another game still running: the question waits");
                gamingOverride = () => false; FlushReopenOffer();
                ok(dialogs.Count == 1 && reopened.SequenceEqual(new[] { "chrome", "discord" }) && reopenOffer == null, "...and comes once it's closed: \"Open again\" opens them");
                fd.NoReopen = true; fd.ReopenAsk = false; running.UnionWith(new[] { "chrome" }); dialogs.Clear(); reopened.Clear(); OnStarted(fg); running.Clear(); OnStopped(fg, DateTime.Now);
                ok(reopened.Count == 0 && dialogs.Count == 0, "\"Leave them closed\": nothing opened, nothing asked");
                fd.CloseNoAsk = false; running.Clear(); dialogs.Clear(); AskToClose(fg);
                ok(dialogs.Count == 0, "nothing open to close: no question");
                ShowChecklist(fg, fd); ok(checklist.Text.Contains("asks first"), "\"When this game starts\": \"" + checklist.Text.Replace("\n", " / ") + "\"");
                S.Games.Remove(fg.Id); gamingOverride = null; HallowDialog.Shown = keepShown; HallowDialog.Offscreen = keepOff;
                var oldGd = (GameData)new DataContractJsonSerializer(typeof(GameData)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes("{\"Minutes\":5,\"CloseFirst\":[\"chrome.exe\"],\"NoReopen\":false}")));
                ok(oldGd.Priority == "" && !oldGd.CloseNoAsk && !oldGd.ReopenAsk && oldGd.CloseFirst.Count == 1, "an older game entry: priority left alone, Hub asks before closing, reopens like before");

                // ---------------------------------------------------------------- 7. the wishlist price watch
                ok(Wishlist.Country("DE") == "de" && Wishlist.Country("") .Length == 2 && Wishlist.Country("xyz").Length == 2, "the store country: yours (de), else Windows' region (" + Wishlist.Country("") + ")");
                ok(Wishlist.PricesUrl(new[] { "1", "2" }, "de") == "https://store.steampowered.com/api/appdetails?filters=price_overview&cc=de&appids=1,2", "prices: Steam's public appdetails, price_overview only, in your store country");
                LiveNet.ResetForTests(); calls.Clear(); var sleeps = new List<int>(); Wishlist.Sleep = ms => sleeps.Add(ms);
                var ids = Enumerable.Range(0, 120).Select(i => (500000 + i).ToString()).ToList();
                var old = new WishCache { Items = ids.Select(i => new WishItem { AppId = i, Final = 1999, Initial = 1999, Currency = "EUR", Price = "19,99€" }).ToList(), Names = ids.ToDictionary(i => i, i => "Game " + i) };
                int priceCalls = 0;
                answer = u =>
                {
                    if (u.Contains("GetWishlist")) return new HttpAnswer { Code = 200, Body = "{\"response\":{\"items\":[" + string.Join(",", ids.Select(i => "{\"appid\":" + i + "}")) + "]}}" };
                    if (u.Contains("price_overview")) { priceCalls++; if (priceCalls == 2) return new HttpAnswer { Code = 429 };
                        var chunk = u.Substring(u.IndexOf("appids=") + 7).Split(',');
                        return new HttpAnswer { Code = 200, Body = "{" + string.Join(",", chunk.Select(a => "\"" + a + "\":{\"success\":true,\"data\":{\"price_overview\":{\"currency\":\"EUR\",\"initial\":1999,\"final\":" + (a == "500001" ? "999" : "1999") + ",\"discount_percent\":" + (a == "500001" ? "50" : "0") + ",\"final_formatted\":\"x\"}}}")) + "}" }; }
                    return new HttpAnswer();
                };
                string werr; var wc = Wishlist.Check("76561197960265729", old, "de", out werr);
                var priceUrls = calls.Where(c => c.Contains("price_overview")).ToList();
                ok(wc != null && wc.Items.Count == 120 && priceUrls.Count == 2 && priceUrls.All(c => c.Contains("&cc=de&")) && wc.Items.First(w => w.AppId == "500001").Discount == 50, "120 wishlist games: prices 50 at a time in your country; the first answer's sale is seen");
                ok(wc.Items.Where(w => string.CompareOrdinal(w.AppId, "500050") >= 0).All(w => w.Final == 1999 && w.Currency == "EUR") && LiveNet.BackedOffUntil("store.steampowered.com") != null && priceCalls == 2,
                    "Steam said 429 on the second batch: Hub stops asking (the third batch isn't sent) and those games keep their last known price");
                ok(sleeps.Count >= 1 && sleeps.All(x => x == 1500), "batches 1.5 seconds apart");
                LiveNet.ResetForTests();
                var sale = new List<WishItem> { new WishItem { AppId = "500001", Name = "Comet Kart", Discount = 50, Final = 999, Price = "9,99€" } };
                saleNotes.Clear(); gamingOverride = () => true; TellSales(sale);
                ok(saleNotes.Count == 0 && saleNote != null, "a sale while you play: the note waits (never during a game)");
                FlushSaleNote(); ok(saleNotes.Count == 0, "...still waiting while the game runs");
                gamingOverride = () => false; FlushSaleNote();
                ok(saleNotes.Count == 1 && saleNotes[0] == "On sale from your wishlist | Comet Kart -50%" && saleNote == null, "...shown quietly once the game closes: " + saleNotes[0]);
                gamingOverride = null;
                S.SaleAlerts = true; UpdateWishButton(); var nOn = Wishlist.Load().Items.Count(Alerting);
                ok((string)wishBtn.Content == (nOn > 0 ? "SALES \u00B7 " + nOn : "SALES"), "the Sales tab shows how many are on sale: \"" + wishBtn.Content + "\"");
                S.SaleAlerts = kSale; UpdateWishButton();

                // ---------------------------------------------------------------- 8. settings
                var fresh = new HubSettings();
                ok(fresh.PlayersOn && fresh.CardPlayers && fresh.ReviewsOn && fresh.ServersOn && fresh.AntiCheatOn && fresh.RiotRegion == "" && fresh.FAntiCheat == "" && fresh.StoreCountry == "", "new settings: all live info on, no Riot region, no filter");
                var olds = (HubSettings)new DataContractJsonSerializer(typeof(HubSettings), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes("{\"Sort\":\"rating\",\"SaleAlerts\":true}")));
                ok(olds.PlayersOn && olds.CardPlayers && olds.ReviewsOn && olds.ServersOn && olds.AntiCheatOn && olds.Sort == "rating" && olds.SaleAlerts && olds.FAntiCheat == "", "an older settings file: everything new on, the rest kept");
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                var stx = AllText(settingsPanel);
                ok(new[] { "Live game info", "Player counts", "Player count on covers", "Steam review scores", "Server status", "Riot region", "Anti-cheat badges", "only a Steam app id" }.All(stx.Contains), "Settings > Live game info: a switch for each lookup, the Riot region, what's sent");
                ok(setSections.Any(x => x.Item1 == "Live game info"), "...and it's in the list of sections");

                // ---------------------------------------------------------------- 9. nothing personal in anything asked during these checks
                ok(calls.All(c => c.StartsWith("https://")) && calls.Where(c => !c.Contains("GetWishlist")).All(c => !c.Contains("steamid")) && calls.All(c => c.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0), "every request in these checks: HTTPS, no Steam id (but the wishlist you set up), no user name");
            }
            catch (Exception ex) { fail++; lines.Add("FAIL exception: " + ex); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; Tracker.Processes = keepProcs; CloseApps.Closer = keepCloser; CloseApps.Reopener = keepReopener; CloseApps.IsRunning = keepIsRun;
                SetPriority = keepPrio; HallowDialog.Shown = keepShown; HallowDialog.Offscreen = keepOff; ServerStatus.DiscordInstalled = keepDiscord; Wishlist.Sleep = keepSleep; HubSettings.Frozen = keepFrozen;
                S.PlayersOn = kP; S.CardPlayers = kC; S.ReviewsOn = kR; S.ServersOn = kS; S.AntiCheatOn = kA; S.SaleAlerts = kSale; S.DiscordOnStart = kDiscOn; S.DiscordRecap = kRecap; S.BreakMinutes = kBreak;
                S.RiotRegion = kRiot; S.FAntiCheat = kFac; S.Sort = kSort; S.Filter = kFilter; S.View = kView; S.StoreCountry = kCountry; S.SteamProfile = kProfile;
                liveNetForTests = false; liveSync = false; gamingOverride = null; liveTried.Clear(); reopenOffer = null; saleNote = null;
                LiveNet.ResetForTests(); PlayerCounts.ResetForTests(); SteamReviews.ResetForTests(); ServerStatus.ResetForTests();
                RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }

        // ---- the 2.38 pictures: a game's page with players, reviews, servers and anti-cheat; a game not on Steam; covers with badges;
        // Popular right now; Game settings; the filters; Settings; the "close first?" question; the Sales tab
        void SnapAll238(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepDiscord = ServerStatus.DiscordInstalled; var keepSel = sel; var keepSort = S.Sort; var keepView = S.View; var keepSale = S.SaleAlerts;
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                LiveNet.Get = u => new HttpAnswer(); var now = DateTime.Now; LiveNet.Now = () => now;
                PlayerCounts.ResetForTests(); SteamReviews.ResetForTests(); ServerStatus.ResetForTests();
                var rnd = new Random(38);
                foreach (var kv in new[] { Tuple.Create("2507950", 12431), Tuple.Create("3100010", 88000), Tuple.Create("1966720", 950), Tuple.Create("3100020", 2140), Tuple.Create("3100030", 310), Tuple.Create("3100050", 5600), Tuple.Create("3100060", 41) })
                {
                    for (int day = 29; day >= 1; day--) for (int k = 0; k < 3; k++) PlayerCounts.Record(kv.Item1, (long)(kv.Item2 * (0.75 + 0.25 * Math.Sin(day / 4.0) + rnd.NextDouble() * 0.12)), now.Date.AddDays(-day).AddHours(14 + k * 3));
                    PlayerCounts.Record(kv.Item1, (long)(kv.Item2 * 1.13), now.AddHours(-2)); PlayerCounts.Record(kv.Item1, kv.Item2, now.AddMinutes(-2));
                }
                SteamReviews.ResetForTests(); var rs = new ReviewScore(); SteamReviews.ParseSummary(SummaryJson, rs); SteamReviews.ParseHistory(HistoryJson(new[] { new[] { 1, 1 } }, Enumerable.Range(0, 30).Select(i => new[] { 40, 9 }).ToArray()), rs, false);
                LiveNet.Get = u => u.Contains("/appreviews/") ? new HttpAnswer { Code = 200, Body = SummaryJson } : u.Contains("appreviewhistogram") ? new HttpAnswer { Code = 200, Body = HistoryJson(new[] { new[] { 1, 1 } }, Enumerable.Range(0, 30).Select(i => new[] { 40, 9 }).ToArray()) } :
                    u.Contains("epicgames") ? new HttpAnswer { Code = 200, Body = EpicMinor } : u.Contains("discordstatus") ? new HttpAnswer { Code = 200, Body = EpicOk } : new HttpAnswer();
                SteamReviews.Fetch("2507950"); ServerStatus.Check("epic"); ServerStatus.Check("discord");
                LiveNet.Get = u => new HttpAnswer();
                ServerStatus.DiscordInstalled = () => true;
                var acRoot = MakeAcFolders();
                Func<string, Game> G = n => games.First(x => x.Name == n);
                lock (acCache) { acCache.Clear(); foreach (var x in games) acCache[x.Id] = new List<AntiCheat.Found>(); acCache[G("Delta Shift").Id] = AntiCheat.Detect(Path.Combine(acRoot, "eac")); acCache[G("Starfall Rangers").Id] = AntiCheat.Detect(Path.Combine(acRoot, "battleye")); acCache[G("Lethal Orbit").Id] = AntiCheat.Detect(Path.Combine(acRoot, "punkbuster")); }
                Action<string, double, double> shot = (name, h, hn) => { Snap.Save(this, Path.Combine(dir, name + "-" + tag + ".png"), 1180, h); Snap.Save(this, Path.Combine(dir, name + "-narrow-" + tag + ".png"), 960, hn); };
                S.Filter = "all"; S.Sort = "recent"; S.View = "grid"; RebuildChips(); RebuildGrid();
                Select(G("Delta Shift")); shot("live-238", 1500, 1900);
                Select(G("Moonlit Market")); shot("live-epic-238", 1500, 1900);
                Select(G("Starfall Rangers")); shot("covers-238", 2900, 3400);
                S.Sort = "popular"; RebuildChips(); RebuildGrid(); shot("popular-238", 2900, 3400);
                S.View = "list"; RebuildGrid(); shot("popular-list-238", 2700, 3100); S.View = "grid"; S.Sort = keepSort; RebuildChips(); RebuildGrid();
                var dsd = S.For(G("Delta Shift").Id); var lod = S.For(G("Lethal Orbit").Id); var keepPr = lod.Priority; lod.Priority = "above";
                var keepCf = lod.CloseFirst; lod.CloseFirst = new List<string> { @"C:\Apps\chrome.exe", "discord.exe" };
                Snap.Save(new GameSettingsWindow(G("Lethal Orbit"), lod, S, false), Path.Combine(dir, "gamesettings-238-" + tag + ".png"), 480, 0);
                Snap.Save(new GameSettingsWindow(G("Delta Shift"), dsd, S, false), Path.Combine(dir, "gamesettings-kernel-238-" + tag + ".png"), 480, 0);
                lod.Priority = keepPr; lod.CloseFirst = keepCf;
                FillFilters(); var fpc = filterPop.Child; filterPop.Child = null;
                var fw = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = fpc };
                Snap.Save(fw, Path.Combine(dir, "filters-238-" + tag + ".png"), 400, 0); fw.Content = null; filterPop.Child = fpc;
                var card = HallowDialog.Preview(this, "Close Chrome and Discord first?", "When Lethal Orbit starts, Hub asks them to close like clicking X - if there's unsaved work, each one can still ask you to save. Nothing is force-closed. Hub opens them again when the game closes.", false, "Close them", "Leave them open");
                var dw = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = card };
                Snap.Save(dw, Path.Combine(dir, "dialog-close-238-" + tag + ".png"), 560, 0); dw.Content = null;
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-238-measure.png"), 1180, 780); GoToSection("Live game info");
                Snap.Save(this, Path.Combine(dir, "settings-live-238-" + tag + ".png"), 1180, 780);
                Snap.Save(this, Path.Combine(dir, "settings-238-measure.png"), 960, 640); GoToSection("Live game info");
                Snap.Save(this, Path.Combine(dir, "settings-live-238-narrow-" + tag + ".png"), 960, 640);
                try { File.Delete(Path.Combine(dir, "settings-238-measure.png")); } catch { }
                gearBtn.IsChecked = false;
                S.SaleAlerts = true; UpdateWishButton(); OpenWishlist(); Snap.Save(this, Path.Combine(dir, "sales-238-" + tag + ".png"), 1180, 900); wishPanel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "snap238.err.txt"), ex.ToString()); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; ServerStatus.DiscordInstalled = keepDiscord; S.Sort = keepSort; S.View = keepView; S.SaleAlerts = keepSale; UpdateWishButton();
                PlayerCounts.ResetForTests(); SteamReviews.ResetForTests(); ServerStatus.ResetForTests(); LiveNet.ResetForTests();
                RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
