// Hallow Hub v2.40 - checks for your whole Steam library (games you own but haven't installed), run by --snap into games-240-checks.txt
// ("ok" / "FAIL" per line, the count at the end), and the 2.40 pictures. Every Steam answer is canned (LiveNet.Get and OwnedNet.GetBytes
// are stubs - nothing goes online), the key is a made-up one, the games are made-up names with made-up app ids, and every picture is drawn
// here. Nothing real is read, and Install only writes down what it would have opened.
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
        static readonly string[][] MadeUpOwned =
        {   // appid, name, minutes, 2 weeks, last played (days ago, 0 = never)
            new[] { "3200001", "Glasswing", "1260", "0", "40" },
            new[] { "3200002", "Tidebreak Tactics", "95", "0", "200" },
            new[] { "3200003", "Copper Lanterns", "0", "0", "0" },
            new[] { "3200004", "Northbound Rails", "4310", "75", "3" },
            new[] { "3200005", "Velvet Static", "12", "0", "600" },
            new[] { "3200006", "Saltmarsh", "0", "0", "0" },
        };
        static string OwnedAnswer(DateTime now, bool withInstalled, IEnumerable<string> installed)
        {
            var l = new List<string>();
            foreach (var g in MadeUpOwned)
            {
                long last = g[4] == "0" ? 0 : (long)(now.AddDays(-int.Parse(g[4])).ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                l.Add("{\"appid\":" + g[0] + ",\"name\":\"" + g[1] + "\",\"playtime_forever\":" + g[2] + ",\"playtime_2weeks\":" + g[3] + ",\"rtime_last_played\":" + last + ",\"img_icon_url\":\"abc\"}");
            }
            if (withInstalled) foreach (var id in installed) l.Add("{\"appid\":" + id + ",\"name\":\"Installed one\",\"playtime_forever\":10}");
            l.Add("{\"appid\":228980,\"name\":\"Steamworks Common Redistributables\",\"playtime_forever\":0}");   // not a game
            l.Add("{\"appid\":3200001,\"name\":\"Glasswing (again)\",\"playtime_forever\":1}");                    // the same app twice: the first counts
            l.Add("{\"appid\":\"abc\",\"name\":\"Not an app id\"}");
            l.Add("{\"appid\":3200099,\"name\":\"   \"}");                                                         // no name
            return "{\"response\":{\"game_count\":" + l.Count + ",\"games\":[" + string.Join(",", l) + "]}}";
        }
        // a cover, banner or logo: a soft gradient with a moon and hills (drawn here, nobody's art)
        static byte[] MakeArt(string hex, int w, int h, bool png)
        {
            var dv = new DrawingVisual(); var c = (Color)ColorConverter.ConvertFromString(hex);
            using (var dc = dv.RenderOpen())
            {
                if (!png)
                {
                    var bg = new LinearGradientBrush(c, Color.FromRgb((byte)(c.R / 5), (byte)(c.G / 5), (byte)(c.B / 5)), 90);
                    dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), null, new Point(w * 0.68, h * 0.3), w * 0.13, w * 0.13);
                    var hill = new StreamGeometry();
                    using (var g = hill.Open()) { g.BeginFigure(new Point(0, h * 0.75), true, true); g.QuadraticBezierTo(new Point(w * 0.35, h * 0.55), new Point(w, h * 0.7), true, false); g.LineTo(new Point(w, h), true, false); g.LineTo(new Point(0, h), true, false); }
                    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(200, 0x10, 0x0C, 0x16)), null, hill);
                }
                else dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)), null, new Rect(w * 0.1, h * 0.3, w * 0.8, h * 0.4), h * 0.2, h * 0.2);
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            BitmapEncoder enc = png ? (BitmapEncoder)new PngBitmapEncoder() : new JpegBitmapEncoder { QualityLevel = 88 }; enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var m = new MemoryStream()) { enc.Save(m); return m.ToArray(); }
        }
        static readonly string[] ArtHues = { "#7A5AF0", "#F07820", "#3FA7D6", "#6ED28C", "#E0607E", "#C9A227" };
        static byte[] ArtFor(string url)
        {
            var m = System.Text.RegularExpressions.Regex.Match(url ?? "", "/apps/([0-9]+)/(.+)$"); if (!m.Success) return null;
            int i = (int)(long.Parse(m.Groups[1].Value) % ArtHues.Length); var n = m.Groups[2].Value;
            if (m.Groups[1].Value == "3200006" && n == "library_600x900.jpg") return new byte[0];   // Steam has no cover for this one
            return n == "library_600x900.jpg" ? MakeArt(ArtHues[i], 300, 450, false) : n == "library_hero.jpg" ? MakeArt(ArtHues[i], 960, 310, false) : n == "header.jpg" ? MakeArt(ArtHues[i], 460, 215, false) : MakeArt(ArtHues[i], 320, 120, true);
        }

        public string Checks240(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = OwnedNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOwned = S.OwnedOn, kSearch = S.OwnedInSearch, kFr = S.FriendsOn; string kFilter = S.Filter, kSort = S.Sort;
            var calls = new List<string>(); var clock = DateTime.Now; Func<string, HttpAnswer> answer = null;
            try
            {
                LiveNet.ResetForTests(); Owned.ResetForTests(); SteamKey.ResetForTests(); installAsked.Clear();
                LiveNet.Now = () => clock;
                LiveNet.Get = url => { calls.Add(url); return answer == null ? new HttpAnswer() : answer(url); };
                OwnedNet.GetBytes = url => { calls.Add(url); return null; };
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false;
                Func<string, Game> G = n => games.First(x => x.Name == n);
                var installed = games.Where(x => x.Source == "steam").Select(AppIdOf).ToList();
                string ds = SteamAppId(G("Delta Shift"));

                // ---------------------------------------------------------------- 1. the question
                var ourl = Owned.Url(FakeKey, Me);
                ok(ourl.StartsWith("https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=" + FakeKey + "&steamid=" + Me) && ourl.Contains("&include_appinfo=1") && ourl.Contains("&include_played_free_games=1"),
                    "your games: Steam's GetOwnedGames over HTTPS, with names and free games you've played");
                ok(SteamKey.Redact(ourl).Contains("key=hidden&") && !SteamKey.Redact(ourl).Contains(FakeKey), "the key is written down as key=hidden");

                // ---------------------------------------------------------------- 2. reading Steam's answer
                bool hidden; var parsed = Owned.Parse(OwnedAnswer(clock, true, installed), out hidden);
                ok(parsed != null && !hidden && parsed.Count == MadeUpOwned.Length + installed.Count + 1, "the answer: every game once (" + (parsed == null ? "null" : parsed.Count.ToString()) + ") - a second Glasswing, an app id that isn't a number and a game without a name are skipped");
                var gw = parsed == null ? null : parsed.FirstOrDefault(x => x.AppId == "3200001");
                ok(gw != null && gw.Name == "Glasswing" && gw.Minutes == 1260 && gw.Last > 0, "a game: its name, Steam's playtime (minutes) and when you last played it");
                var odd = Owned.Parse("{\"response\":{\"games\":[{\"appid\":3200010,\"name\":\"Bright\\u2122 Fields\\u00AE\\u0007\"}]}}", out hidden);
                ok(odd != null && odd.Count == 1 && odd[0].Name == "Bright Fields", "(TM), (R) and control characters come out of a name: " + (odd == null ? "null" : odd[0].Name));
                var priv = Owned.Parse("{\"response\":{}}", out hidden);
                ok(priv != null && priv.Count == 0 && hidden, "an empty answer means your game details are private");
                ok(Owned.Parse("<html>busy</html>", out hidden) == null && Owned.Parse("{\"response\":{\"games\":\"no\"}}", out hidden) == null && Owned.Parse(null, out hidden) == null, "anything else isn't an answer");

                // ---------------------------------------------------------------- 3. asking
                answer = u => u.Contains("GetOwnedGames") ? new HttpAnswer { Code = 200, Body = OwnedAnswer(clock, true, installed) } : new HttpAnswer();
                ok(Owned.Due(clock), "never asked: due");
                var p = Owned.Refresh(FakeKey, Me);
                ok(p == null && Owned.Of(Me).Count == MadeUpOwned.Length + installed.Count + 1 && Owned.Data.SteamId == Me, "asked: your games kept for your account (" + Owned.Of(Me).Count + ")");
                ok(!Owned.Due(clock) && !Owned.Due(clock.AddHours(11)) && Owned.Due(clock.AddHours(12.5)), "asked again after 12 hours");
                ok(Owned.Of("76561197960265999").Count == 0, "another Steam account sees none of them");
                answer = u => new HttpAnswer { Code = 401, Body = "" }; p = Owned.Refresh(FakeKey, Me);
                ok(p != null && p.Contains("didn't accept the key") && Owned.Of(Me).Count > 0, "a key Steam refuses: said so, the last list kept");
                answer = u => new HttpAnswer { Code = 200, Body = "{\"response\":{}}" }; p = Owned.Refresh(FakeKey, Me);
                ok(p == Owned.HiddenProblem && p.Contains("Game details to Public") && Owned.Of(Me).Count > 0, "private game details: how to share them, the last list kept");
                answer = u => new HttpAnswer { Code = 0 }; p = Owned.Refresh(FakeKey, Me);
                ok(p != null && p.StartsWith("Couldn't reach Steam"), "offline: tries again later");
                ok(Owned.Refresh(null, Me) == "No Steam key yet." && Owned.Refresh(FakeKey, "not-an-id").Contains("doesn't know your Steam account"), "no key or no account: nothing is asked");
                int before = calls.Count; answer = u => u.Contains("GetOwnedGames") ? new HttpAnswer { Code = 200, Body = OwnedAnswer(clock, true, installed) } : new HttpAnswer();
                Owned.Refresh(FakeKey, Me);
                ok(calls.Count == before + 1 && calls.Last().Contains("GetOwnedGames"), "one request for the whole library");

                // ---------------------------------------------------------------- 4. in the library
                S.OwnedOn = true; S.OwnedInSearch = true; SteamKey.SetForTests(FakeKey); S.Filter = "all"; S.Sort = "recent";
                RebuildOwned(); RebuildChips(); RebuildGrid();
                ok(owned.Count == MadeUpOwned.Length && owned.All(x => x.NotInstalled && x.InstallDir == "" && x.Source == "steam"), "Not installed: " + owned.Count + " games (" + string.Join(", ", owned.Select(x => x.Name)) + ")");
                ok(!owned.Any(x => x.Id == "steam:" + ds) && !owned.Any(x => x.Id == "steam:228980"), "games you have installed, and Steam's redistributables, aren't in it");
                ok(!games.Any(x => x.NotInstalled) && games.Count(x => x.Source == "steam") == installed.Count, "the installed list is untouched (play tracking, storage, updates and stats never see the others)");
                var chipTexts = chips.Children.OfType<ToggleButton>().Select(c => c.Content is TextBlock ? ((TextBlock)c.Content).Text : "").ToList();
                ok(chipTexts.Contains("Not installed"), "the library has a Not installed chip");
                ok(!Visible().Any(x => x.NotInstalled), "All shows your installed games only");
                S.Filter = "notinst"; var vis = Visible();
                ok(vis.Count == owned.Count && vis.All(x => x.NotInstalled), "Not installed shows just those");
                ok(vis.First().Name == "Northbound Rails", "...most recently played first, as the library sorts (" + string.Join(", ", vis.Take(3).Select(x => x.Name)) + ")");
                S.Sort = "played"; ok(Visible().First().Name == "Northbound Rails" && Visible()[1].Name == "Glasswing", "sorted by playtime too: Steam's hours count"); S.Sort = "recent";
                var nb = owned.First(x => x.Name == "Northbound Rails");
                ok(Math.Abs(Total(nb) - 4310) < 0.01 && Math.Abs(Recent(nb) - 75) < 0.01 && LastOf(nb) != null && Math.Abs((LastOf(nb).Value - clock.AddDays(-3)).TotalMinutes) < 2, "a game you haven't installed keeps Steam's playtime and last played");
                S.Filter = "all"; search.Text = "glass"; vis = Visible();
                ok(vis.Count == 1 && vis[0].Name == "Glasswing", "a search finds games you haven't installed: " + string.Join(", ", vis.Select(x => x.Name)));
                search.Text = "a"; vis = Visible(); int firstOwned = vis.FindIndex(x => x.NotInstalled), lastMine = vis.FindLastIndex(x => !x.NotInstalled);
                ok(firstOwned > lastMine && lastMine >= 0, "...after your installed games");
                S.OwnedInSearch = false; ok(!Visible().Any(x => x.NotInstalled), "Search finds them too, off: only yours"); S.OwnedInSearch = true;
                search.Text = "";
                S.For("steam:3200005").Hidden = true; S.Filter = "notinst";
                ok(!Visible().Any(x => x.Name == "Velvet Static"), "a hidden one stays hidden"); S.For("steam:3200005").Hidden = false;

                // ---------------------------------------------------------------- 5. cards, the page, Install
                RebuildGrid();
                var card = cards["steam:3200001"]; var inner = card.Child as Grid;
                ok(inner != null && inner.Children[0].Opacity < 0.5 && inner.Children.OfType<Border>().Any(b => (b.ToolTip as string ?? "").StartsWith("Not installed")) && (card.ToolTip as string ?? "").EndsWith("- not installed"),
                    "its card: the cover greyed, a download mark");
                S.View = "list"; RebuildGrid(); ok(cards["steam:3200001"].Opacity < 0.7, "in the list view: the row greyed"); S.View = "grid"; RebuildGrid();
                var gwg = owned.First(x => x.Name == "Glasswing");
                Select(gwg);
                var pillTexts = Texts(heroPills);
                ok((playBtn.Content as string) == "Install" && pillTexts.Contains("Not installed"), "its page: Install in place of Play, and Not installed next to Steam");
                ok(savesBtn == null || savesBtn.Visibility == Visibility.Collapsed, "...no Back up saves (there's nothing on the PC)");
                var head = ((FrameworkElement)startChevron.Parent).Parent as FrameworkElement;
                ok(head != null && head.Visibility == Visibility.Collapsed && startCard.Visibility == Visibility.Collapsed, "...and no When this game starts");
                Play(gwg);
                ok(installAsked.Count == 1 && installAsked[0] == "steam://install/3200001", "Install hands it to Steam (steam://install/<appid> - Steam asks which drive)");
                ok(tracker.Now.Count == 0 && starting != gwg.Id, "...it isn't started or tracked as a game being played");
                var menu = Menu(gwg).Items.OfType<MenuItem>().Select(m => m.Header as string).ToList();
                ok(menu.FirstOrDefault() == "Install..." && menu.Contains("Steam store page") && !menu.Any(m => m != null && (m.StartsWith("Uninstall") || m == "Open folder" || m == "Play")), "its menu: Install, the store page - no Play, Open folder or Uninstall (" + string.Join(", ", menu.Where(m => m != null)) + ")");
                Select(G("Delta Shift"));
                ok((playBtn.Content as string) == "Play" && head.Visibility == Visibility.Visible && !Texts(heroPills).Contains("Not installed"), "an installed game's page is as before");

                // ---------------------------------------------------------------- 6. installed since / turned off / no key
                var keepGames = games;
                var fake = new Game { Id = "steam:3200002", Name = "Tidebreak Tactics", Source = "steam", InstallDir = @"C:\Games\Tidebreak", Launch = "steam://rungameid/3200002" };
                games = games.Concat(new[] { fake }).ToList(); RebuildOwned();
                ok(!owned.Any(x => x.Id == "steam:3200002") && owned.Count == MadeUpOwned.Length - 1, "installed since: it leaves Not installed (found like any other game)");
                games = keepGames; RebuildOwned();
                S.OwnedOn = false; RebuildOwned(); RebuildChips();
                ok(owned.Count == 0 && !chips.Children.OfType<ToggleButton>().Any(c => c.Content is TextBlock && ((TextBlock)c.Content).Text == "Not installed") && S.Filter == "all", "turned off: no chip, and the library is back to All");
                S.OwnedOn = true; SteamKey.SetForTests(null); RebuildOwned();
                ok(owned.Count == 0, "no key: nothing shows");
                before = calls.Count; OwnedWork(true); ok(calls.Count == before, "...and nothing is asked");
                SteamKey.SetForTests(FakeKey); RebuildOwned();

                // ---------------------------------------------------------------- 7. pictures
                ok(Owned.ArtUrlOk(Owned.ArtUrl("3200001", "library_600x900.jpg")) && Owned.ArtUrl("3200001", "header.jpg") == "https://shared.steamstatic.com/store_item_assets/steam/apps/3200001/header.jpg",
                    "pictures from Steam's image server: shared.steamstatic.com/store_item_assets/steam/apps/<appid>/...");
                ok(!Owned.ArtUrlOk("http://shared.steamstatic.com/store_item_assets/steam/apps/1/header.jpg") && !Owned.ArtUrlOk("https://evil.example/store_item_assets/steam/apps/1/header.jpg") &&
                    !Owned.ArtUrlOk("https://shared.steamstatic.com/store_item_assets/steam/apps/1/../../x.jpg") && !Owned.ArtUrlOk("https://shared.steamstatic.com/store_item_assets/steam/apps/1/other.exe"),
                    "...and nothing else: not plain http, another host, another path or another file");
                var cv = Owned.NextArt(gwg, false);
                ok(cv != null && cv.Item1 == "3200001" && cv.Item2 == "library_600x900.jpg", "the grid wants a cover first");
                HubSettings.Frozen = false;
                OwnedNet.GetBytes = u => { calls.Add(u); return ArtFor(u); };
                ok(Owned.FetchArt("3200001", "library_600x900.jpg") && File.Exists(Path.Combine(Owned.ArtDir("3200001"), "library_600x900.jpg")), "a cover is kept in Hub's folder");
                Owned.FillArt(gwg, "3200001"); ok(gwg.Cover != null && gwg.Cover.EndsWith(@"3200001\library_600x900.jpg"), "...and used");
                ok(!Owned.FetchArt("3200006", "library_600x900.jpg") && File.Exists(Path.Combine(Owned.ArtDir("3200006"), "library_600x900.jpg.none")), "a cover Steam doesn't have: remembered for a week");
                var salt = owned.First(x => x.Name == "Saltmarsh"); var nx = Owned.NextArt(salt, false);
                ok(nx != null && nx.Item2 == "header.jpg", "...so the banner is asked for instead (" + (nx == null ? "nothing" : nx.Item2) + ")");
                OwnedNet.GetBytes = u => { calls.Add(u); return System.Text.Encoding.ASCII.GetBytes("<html>not a picture</html>"); };
                ok(!Owned.FetchArt("3200002", "header.jpg") && !File.Exists(Path.Combine(Owned.ArtDir("3200002"), "header.jpg")), "something that isn't a picture is never kept");
                ok(!Owned.FetchArt("3200002", "../evil.jpg") && !Owned.FetchArt("../x", "header.jpg"), "only Steam's four picture names, only number folders");
                OwnedNet.GetBytes = u => { calls.Add(u); return ArtFor(u); };
                var pg = Owned.NextArt(gwg, true); ok(pg != null && pg.Item2 == "library_hero.jpg", "the page of a game you opened: its banner, then its logo");
                // the background step: a few pictures at a time, never while you play
                Owned.TidyArt(new HashSet<string>(owned.Select(AppIdOf)));
                gamingOverride = () => true; before = calls.Count; OwnedWork(false); ok(calls.Count == before, "while you play: no pictures fetched");
                gamingOverride = () => false; before = calls.Count; S.Filter = "notinst"; Select(gwg); OwnedWork(false);
                ok(calls.Count > before && calls.Count - before <= 6 && calls.Skip(before).All(Owned.ArtUrlOk), "one step: at most 6 pictures, all from Steam's image server (" + (calls.Count - before) + ")");
                for (int i = 0; i < 6; i++) OwnedWork(false);
                ok(owned.Count(x => x.Cover != null) == MadeUpOwned.Length - 1 && salt.Cover == null && salt.Header != null, "a few steps later every game has its cover (Saltmarsh: its banner)");
                var gwNow = OwnedById(gwg.Id); ok(gwNow != null && gwNow.Hero != null && gwNow.Logo != null, "...and the opened game its banner and logo");
                // a full refresh through the background step
                Owned.ResetForTests(); before = calls.Count; OwnedWork(true);
                ok(calls.Count == before + 1 && calls.Last().Contains("GetOwnedGames") && owned.Count == MadeUpOwned.Length, "Refresh: one request, the list rebuilt");

                // ---------------------------------------------------------------- 8. settings
                S.Games.Remove("steam:3200003"); var probe = S.For("steam:3200003");   // looked at, not changed
                S.For("steam:3200004").Favorite = true;
                S.DropEmpty();
                ok(!S.Games.ContainsKey("steam:3200003") && S.Games.ContainsKey("steam:3200004"), "Hub's settings file keeps only the ones you changed (a favourite), not an entry for every game you own");
                S.For("steam:3200004").Favorite = false;
                RebuildFriendsSettings(); var st = Texts(friendsSetBox);
                ok(st.Contains("Games you haven't installed") && st.Contains("Search finds them too") && st.Contains("Your games") && st.Any(t => t.Contains(owned.Count + " not installed")), "Settings > Steam: the switch, search, and how many (" + string.Join(" | ", st.Where(t => t.Contains("not installed") || t.Contains("Asked"))) + ")");
                S.FriendsOn = false; S.OwnedOn = false; RebuildFriendsSettings(); st = Texts(friendsSetBox);
                ok(st.Contains("Steam friends") && st.Contains("Games you haven't installed") && !st.Contains("Your games") && !st.Any(t => t.StartsWith("Saved, encrypted")), "both off: just the two switches");
                S.OwnedOn = true; SteamKey.SetForTests(null); RebuildFriendsSettings(); st = Texts(friendsSetBox);
                ok(st.Any(t => t.Contains("Steam's key page")) || st.Any(t => t.Contains("Open Steam")), "on without a key: how to get one");
                SteamKey.SetForTests(FakeKey);
                ok(calls.All(u => u.StartsWith("https://")) && !calls.Any(u => u.Contains("steam://")), "every request HTTPS; Install never goes through the network");
            }
            catch (Exception ex) { ok(false, "crashed: " + ex); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; OwnedNet.GetBytes = keepBytes; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null; SteamKey.ResetForTests(); Owned.ResetForTests();
                S.OwnedOn = kOwned; S.OwnedInSearch = kSearch; S.FriendsOn = kFr; S.Filter = kFilter; S.Sort = kSort; search.Text = ""; S.View = "grid";
                RebuildOwned(); RebuildChips(); RebuildGrid(); RebuildFriendsSettings(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }

        void SnapAll240(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = OwnedNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOwned = S.OwnedOn, kFr = S.FriendsOn; string kFilter = S.Filter;
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                LiveNet.ResetForTests(); Owned.ResetForTests(); var now = DateTime.Now; LiveNet.Now = () => now;
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false; SteamKey.SetForTests(FakeKey); S.OwnedOn = true; S.FriendsOn = true;
                var installed = games.Where(x => x.Source == "steam").Select(AppIdOf).ToList();
                LiveNet.Get = u => u.Contains("GetOwnedGames") ? new HttpAnswer { Code = 200, Body = OwnedAnswer(now, true, installed) } : new HttpAnswer();
                OwnedNet.GetBytes = ArtFor; HubSettings.Frozen = false;
                OwnedWork(true);
                S.Filter = "notinst"; RebuildChips(); RebuildGrid();
                var gw = owned.First(x => x.Name == "Glasswing"); Select(gw);
                for (int i = 0; i < 12; i++) OwnedWork(false);
                S.Filter = "notinst"; RebuildChips(); RebuildGrid(); Select(OwnedById(gw.Id));
                Snap.Save(this, Path.Combine(dir, "owned-240-" + tag + ".png"), 1180, 1500);
                Snap.Save(this, Path.Combine(dir, "owned-240-narrow-" + tag + ".png"), 960, 1500);
                S.Filter = "all"; RebuildChips(); search.Text = "a"; RebuildGrid(); Select(games.First(x => x.Name == "Delta Shift"));
                Snap.Save(this, Path.Combine(dir, "owned-search-240-" + tag + ".png"), 1180, 1500);
                search.Text = "";
                var outer = (Grid)Content; outer.Children.Remove(settingsPanel); settingsPanel = BuildSettings(); outer.Children.Add(settingsPanel);
                gearBtn.IsChecked = true; Snap.Save(this, Path.Combine(dir, "settings-240-measure.png"), 1180, 780); GoToSection("Steam");
                Snap.Save(this, Path.Combine(dir, "settings-steam-240-" + tag + ".png"), 1180, 860);
                try { File.Delete(Path.Combine(dir, "settings-240-measure.png")); } catch { }
                gearBtn.IsChecked = false;
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "snap240.err.txt"), ex.ToString()); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; OwnedNet.GetBytes = keepBytes; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null; SteamKey.ResetForTests(); Owned.ResetForTests();
                S.OwnedOn = kOwned; S.FriendsOn = kFr; S.Filter = kFilter; search.Text = "";
                RebuildOwned(); RebuildChips(); RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
