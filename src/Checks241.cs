// Hallow Hub v2.41 - checks for friends and games together (who owns it, Compare, Popular with your friends, the wishlist line), run by
// --snap into games-241-checks.txt, and the 2.41 pictures. Every Steam answer is canned (LiveNet.Get, FriendsNet.GetBytes and
// OwnedNet.GetBytes are stubs - nothing goes online); the key, the friends (the 2.39 made-up people), their games and their achievements
// are made up here. Nothing real is read.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    public partial class HubWindow
    {
        const string Copperfall = "3300001";   // a made-up game nobody here has in their library
        // the made-up friends' Steam, for 2.41: who plays and owns what, and Ember's achievements
        Func<string, HttpAnswer> Steam241(List<string> calls, string ds, string sf, string lo, List<string> emberGot)
        {
            return u =>
            {
                calls.Add(u);
                if (u.Contains("GetFriendList")) return new HttpAnswer { Code = 200, Body = FriendList(12) };
                if (u.Contains("GetPlayerSummaries"))
                {
                    var ids = u.Substring(u.IndexOf("steamids=") + 9).Split(',');
                    return new HttpAnswer { Code = 200, Body = Players(ids.Select(id => { int i = (int)(long.Parse(id) - 76561197960270000L); return Player(i, i < 6 ? 1 : 0, i == 1 ? ds : null, i == 1 ? "Delta Shift" : null, null, 0, i == 11 ? 1 : 3); })) };
                }
                int f = -1; var sid = System.Text.RegularExpressions.Regex.Match(u, "steamid=([0-9]+)"); if (sid.Success) f = (int)(long.Parse(sid.Groups[1].Value) - 76561197960270000L);
                if (u.Contains("GetRecentlyPlayedGames"))
                {
                    var l = new List<object>();
                    if (f >= 0 && f <= 5) l.AddRange(new object[] { ds, "Delta Shift", 100 + f * 10, 2000 + f * 100 });
                    if (f >= 0 && f <= 2) l.AddRange(new object[] { Copperfall, "Copperfall", 300, 900 });
                    if (f == 3 || f == 4) l.AddRange(new object[] { lo, "Lethal Orbit", 50, 500 });
                    return new HttpAnswer { Code = 200, Body = Recent(l.ToArray()) };
                }
                if (u.Contains("GetOwnedGames") && u.Contains("include_appinfo=0"))
                {
                    if (f == 7) return new HttpAnswer { Code = 200, Body = "{\"response\":{}}" };
                    if (f == 8) return new HttpAnswer { Code = 403, Body = "" };
                    var l = new List<string>();
                    if (f % 2 == 0) l.Add("{\"appid\":" + ds + ",\"playtime_forever\":" + (600 + f * 60) + "}");
                    if (f < 4) l.Add("{\"appid\":" + sf + ",\"playtime_forever\":" + (f * 30) + "}");
                    if (f < 3) l.Add("{\"appid\":" + Copperfall + ",\"playtime_forever\":900}");
                    l.Add("{\"appid\":\"junk\",\"playtime_forever\":5}");
                    return new HttpAnswer { Code = 200, Body = "{\"response\":{\"game_count\":" + l.Count + ",\"games\":[" + string.Join(",", l) + "]}}" };
                }
                if (u.Contains("GetPlayerAchievements"))
                {
                    if (f == 2) return new HttpAnswer { Code = 403, Body = "{\"playerstats\":{\"error\":\"Profile is not public\",\"success\":false}}" };
                    if (f == 3) return new HttpAnswer { Code = 400, Body = "{\"playerstats\":{\"error\":\"Requested app has no stats\",\"success\":false}}" };
                    return new HttpAnswer { Code = 200, Body = "{\"playerstats\":{\"steamID\":\"" + FakeId(f) + "\",\"gameName\":\"Delta Shift\",\"achievements\":[" +
                        string.Join(",", emberGot.Select(k => "{\"apiname\":\"" + k + "\",\"achieved\":1,\"unlocktime\":1700000000}")) + ",{\"apiname\":\"NOT_UNLOCKED\",\"achieved\":0,\"unlocktime\":0}],\"success\":true}}" };
                }
                return new HttpAnswer();
            };
        }

        public string Checks241(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = FriendsNet.GetBytes; var keepOB = OwnedNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOn = S.FriendsOn, kPop = S.FriendsPopular; string kFilter = S.Filter;
            var calls = new List<string>(); var clock = DateTime.Now;
            try
            {
                LiveNet.ResetForTests(); Friends.ResetForTests(); FriendGames.ResetForTests(); SteamKey.SetForTests(FakeKey); storeOpened.Clear();
                LiveNet.Now = () => clock; FriendsNet.GetBytes = u => null; OwnedNet.GetBytes = u => { calls.Add(u); return ArtFor(u); };
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false; S.FriendsOn = true; S.FriendsPopular = true; S.Filter = "all";
                Func<string, Game> G = n => games.First(x => x.Name == n);
                var dsg = G("Delta Shift"); string ds = SteamAppId(dsg), sf = SteamAppId(G("Starfall Rangers")), lo = SteamAppId(G("Lethal Orbit"));
                var mine = AchKnown(dsg);
                var emberGot = mine.All.Where(a => a.Unlocked).Take(3).Select(a => a.Key).Concat(mine.All.Where(a => !a.Unlocked).Select(a => a.Key)).ToList();
                LiveNet.Get = Steam241(calls, ds, sf, lo, emberGot);
                List<FriendStarted> st; Friends.RefreshList(FakeKey, Me); Friends.RefreshStatus(FakeKey, out st);
                for (int i = 0; i < 12; i++) Friends.RefreshRecent(FakeKey, FakeId(i));

                // ---------------------------------------------------------------- 1. the questions
                var u1 = FriendGames.Url(FakeKey, FakeId(1));
                ok(u1.StartsWith("https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=" + FakeKey + "&steamid=" + FakeId(1)) && u1.Contains("include_appinfo=0"), "a friend's games: GetOwnedGames, ids and hours only (no names, smaller answers)");
                var u2 = FriendGames.AchUrl(FakeKey, FakeId(1), ds);
                ok(u2 == "https://api.steampowered.com/ISteamUserStats/GetPlayerAchievements/v1/?key=" + FakeKey + "&steamid=" + FakeId(1) + "&appid=" + ds, "a friend's achievements in one game: GetPlayerAchievements");
                ok(!SteamKey.Redact(u1).Contains(FakeKey) && !SteamKey.Redact(u2).Contains(FakeKey), "both written down as key=hidden");

                // ---------------------------------------------------------------- 2. reading the answers
                bool hidden; var pd = FriendGames.Parse("{\"response\":{\"games\":[{\"appid\":10,\"playtime_forever\":61},{\"appid\":10,\"playtime_forever\":1},{\"appid\":\"x\"},{\"appid\":-4},{\"appid\":20}]}}", out hidden);
                ok(pd != null && pd.Count == 2 && pd["10"] == 61 && pd["20"] == 0 && !hidden, "a friend's games: each app once, only real app ids");
                ok(FriendGames.Parse("{\"response\":{}}", out hidden).Count == 0 && hidden && FriendGames.Parse("nope", out hidden) == null, "an empty answer is private game details; anything else isn't an answer");
                var packed = FriendGames.Pack(pd); var back = FriendGames.Unpack(packed + ",bad,:3,30:x,40:7");
                ok(packed == "10:61,20:0" && back.Count == 3 && back["40"] == 7, "kept small: \"appid:minutes,...\" (" + packed + "), anything odd in the file is skipped");
                string ap; var got = FriendGames.ParseAch("{\"playerstats\":{\"achievements\":[{\"apiname\":\"A\",\"achieved\":1},{\"apiname\":\"B\",\"achieved\":0}],\"success\":true}}", out ap);
                ok(got != null && got.Count == 1 && got.Contains("A") && ap == null, "their achievements: only the ones they have");
                FriendGames.ParseAch("{\"playerstats\":{\"error\":\"Profile is not public\",\"success\":false}}", out ap);
                ok(ap != null && ap.Contains("private"), "a private profile: said so (" + ap + ")");
                FriendGames.ParseAch("{\"playerstats\":{\"error\":\"Requested app has no stats\",\"success\":false}}", out ap);
                ok(ap != null && ap.Contains("no achievements"), "a game without stats for them: said so");

                // ---------------------------------------------------------------- 3. learning who owns what
                var pub = Friends.All().Where(f => f.Public).ToList();
                ok(pub.Count == 11 && !pub.Any(f => f.Id == FakeId(11)), "11 friends with public profiles (Rook is private and never asked)");
                var first = FriendGames.Next(Friends.All(), Me, clock);
                ok(first != null && first != FakeId(11), "the next friend to ask: one never asked");
                int before = calls.Count;
                foreach (var f in pub) FriendGames.Refresh(FakeKey, Me, f.Id);
                ok(calls.Count - before == 11 && calls.Skip(before).All(c => c.Contains("GetOwnedGames")), "one request per friend");
                ok(FriendGames.Next(Friends.All(), Me, clock) == null && FriendGames.Next(Friends.All(), Me, clock.AddHours(23)) == null && FriendGames.Next(Friends.All(), Me, clock.AddHours(25)) != null, "each friend at most once a day");
                ok(FriendGames.Known(Me) == 9 && FriendGames.PrivateCount(Me) == 2, "9 shared their games; 2 keep them private (an empty answer, and a 403)");
                var own = FriendGames.Owners(ds, Me);
                ok(own.Count == 5 && own.All(o => (int.Parse(o.Item1.Substring(12)) - 70000) % 2 == 0) && own[0].Item2 >= own.Last().Item2, "Delta Shift: the 5 friends who own it, most hours first");
                ok(FriendGames.Owners(ds, "76561197960265999").Count == 0, "another Steam account sees none of it");
                LiveNet.Get = u => { calls.Add(u); return new HttpAnswer { Code = 0 }; };
                ok(FriendGames.Refresh(FakeKey, Me, FakeId(0)) != null && FriendGames.Owners(ds, Me).Count == 5, "offline: what Hub knew is kept");
                LiveNet.Get = Steam241(calls, ds, sf, lo, emberGot);

                // ---------------------------------------------------------------- 4. the game page: who owns it, Compare
                Select(dsg); var t = Texts(friendsCard);
                ok(t.Any(x => x.StartsWith("ALSO OWN IT")), "Delta Shift's Friends card: Also own it");
                var shownAbove = Friends.PlayingNow(ds).Take(5).Select(f => f.Name).Concat(Friends.PlayedRecently(ds).Take(5).Select(x => x.Item1.Name)).ToList();
                var ownLabel = t.FindIndex(x => x.StartsWith("ALSO OWN IT"));
                ok(ownLabel >= 0 && t.Skip(ownLabel + 1).Where(x => FakeNames.Contains(x)).All(n => !shownAbove.Contains(n)), "...only friends not already listed as playing it");
                var compares = FindLogical<Button>(friendsCard).Where(b => (b.Content as string) == "Compare").ToList();
                ok(compares.Count >= 3, "a Compare button next to friends with public profiles (" + compares.Count + ")");
                before = calls.Count; StartCompare(dsg, ds, FakeId(1)); t = Texts(friendsCard);
                ok(calls.Count == before + 1 && calls.Last().Contains("GetPlayerAchievements") && calls.Last().Contains("steamid=" + FakeId(1)), "Compare with Ember: one request for her achievements in this game");
                ok(t.Contains("ACHIEVEMENTS WITH EMBER") && t.Contains("You") && t.Contains("Ember"), "the comparison opens in the card");
                ok(t.Contains(mine.Unlocked.ToString()) && t.Contains("5") && t.Contains("3 you both have"), "you " + mine.Unlocked + ", Ember 5 of " + mine.Total + ", 3 you both have");
                ok(t.Any(x => x.StartsWith("ONLY YOU")) && t.Any(x => x.StartsWith("ONLY EMBER")), "Only you, and Only Ember - worth asking how");
                var lockedHidden = mine.All.Where(a => !a.Unlocked && a.Hidden).ToList();
                ok(lockedHidden.Count == 0 || (t.Contains("A hidden achievement") && !lockedHidden.Any(a => t.Contains(a.Name))), "a hidden achievement you haven't unlocked keeps its name hidden");
                ok(!t.Contains("NOT_UNLOCKED"), "theirs that they don't have isn't counted");
                before = calls.Count; FillFriendsCard(dsg, ds); StartCompare(dsg, ds, FakeId(1)); ok(calls.Count == before, "opened again within 30 minutes: no new request");
                StartCompare(dsg, ds, FakeId(2)); t = Texts(friendsCard);
                ok(t.Any(x => x.Contains("private")), "Compare with Juniper (private game details): says why there's nothing");
                StartCompare(dsg, ds, FakeId(3)); t = Texts(friendsCard); ok(t.Any(x => x.Contains("no achievements")), "Compare with Moss (no stats): says so");
                Select(G("Lethal Orbit")); ok(compareWith == null && !Texts(friendsCard).Any(x => x.StartsWith("ACHIEVEMENTS WITH")), "another game: the comparison closes");
                var noAch = games.FirstOrDefault(x => SteamAppId(x) != null && AchKnown(x) == null);
                if (noAch != null) { Select(noAch); ok(!FindLogical<Button>(friendsCard).Any(b => (b.Content as string) == "Compare"), "a game whose achievements aren't on this PC: no Compare"); }

                // ---------------------------------------------------------------- 5. Popular with your friends
                var pop = FriendGames.Popular(Friends.All(), 2, 4);
                ok(pop.Count == 3 && pop[0].AppId == ds && pop[0].Friends == 6 && pop[1].Name == "Copperfall" && pop[1].Friends == 3 && pop[2].Name == "Lethal Orbit",
                    "most friends first: " + string.Join(", ", pop.Select(p => p.Name + " (" + p.Friends + ")")));
                ok(pop[0].Minutes == Enumerable.Range(0, 6).Sum(i => 100 + i * 10), "their hours in the last 2 weeks add up");
                ok(FriendGames.Popular(Friends.All(), 4, 4).Count == 1, "a game needs at least 2 friends (here: 4 leaves only Delta Shift)");
                S.Filter = "all"; search.Text = ""; RebuildGrid();
                ok(popRow.Visibility == Visibility.Visible && popRow.Children.Count == 3, "the library shows Popular with your friends");
                var tiles = popRow.Children.OfType<Border>().ToList();
                ok(Texts(tiles[1]).Contains("Not in your library") && !Texts(tiles[0]).Contains("Not in your library") && Texts(tiles[0]).Contains("6 friends"), "a game you don't own says so; each says how many friends");
                OpenPopular(Copperfall); ok(storeOpened.Count == 1 && storeOpened[0] == "steam://store/" + Copperfall, "a game you don't own opens its Steam store page");
                OpenPopular(ds); ok(sel == dsg, "a game you have opens its page");
                search.Text = "delta"; ok(popRow.Visibility == Visibility.Collapsed, "hidden while you search"); search.Text = "";
                S.FriendsPopular = false; RebuildGrid(); ok(popRow.Visibility == Visibility.Collapsed, "Popular with your friends, off: hidden"); S.FriendsPopular = true;
                S.FriendsOn = false; RebuildGrid(); ok(popRow.Visibility == Visibility.Collapsed, "Steam friends off: hidden"); S.FriendsOn = true; RebuildGrid();
                ok(NextPopularArt() != null && NextPopularArt().Item1 == Copperfall, "a picture is fetched only for the game Hub has no art for (Copperfall)");

                // ---------------------------------------------------------------- 6. the wishlist
                var wt = WishTitle(new WishItem { AppId = Copperfall, Name = "Copperfall" }, "Copperfall", false);
                ok(Texts(wt).Any(x => x.StartsWith("3 friends own it - ")), "the wishlist: 3 friends own it - with their names");
                var w1 = WishTitle(new WishItem { AppId = "3399999" }, "Nobody's Game", false);
                ok(w1 is TextBlock, "nobody owns it: just the name, as before");
                S.FriendsOn = false; ok(WishTitle(new WishItem { AppId = Copperfall }, "Copperfall", false) is TextBlock, "Steam friends off: just the name"); S.FriendsOn = true;

                // ---------------------------------------------------------------- 7. the background step
                FriendGames.ResetForTests(); friendsListAt = friendsStatusAt = friendsRecentAt = DateTime.Now; friendsLibAt = DateTime.MinValue;
                before = calls.Count; FriendsWork(false);
                ok(calls.Skip(before).Count(c => c.Contains("GetOwnedGames")) == 1, "one friend's games per step");
                friendsListAt = friendsStatusAt = friendsRecentAt = DateTime.Now; friendsLibAt = DateTime.Now.AddSeconds(-5); before = calls.Count; FriendsWork(false); ok(calls.Count == before, "...10 seconds apart");
                gamingOverride = () => true; friendsListAt = friendsStatusAt = friendsRecentAt = DateTime.Now; friendsLibAt = DateTime.MinValue; before = calls.Count; FriendsWork(false);
                ok(!calls.Skip(before).Any(c => c.Contains("GetOwnedGames") || c.Contains("steamstatic")), "never while you play"); gamingOverride = () => false;

                // ---------------------------------------------------------------- 8. settings
                RebuildFriendsSettings(); var stt = Texts(friendsSetBox);
                ok(stt.Contains("Popular with your friends"), "Settings > Steam: Popular with your friends");
                S.FriendsOn = false; RebuildFriendsSettings(); ok(!Texts(friendsSetBox).Contains("Popular with your friends"), "...only shown with Steam friends on"); S.FriendsOn = true;
                ok(calls.All(c => c.StartsWith("https://")), "every request HTTPS");
            }
            catch (Exception ex) { ok(false, "crashed: " + ex); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; FriendsNet.GetBytes = keepBytes; OwnedNet.GetBytes = keepOB; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null; SteamKey.ResetForTests(); Friends.ResetForTests(); FriendGames.ResetForTests();
                S.FriendsOn = kOn; S.FriendsPopular = kPop; S.Filter = kFilter; search.Text = ""; compareWith = null; compareFor = null;
                RebuildGrid(); RebuildFriendsSettings(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        static List<T> FindLogical<T>(DependencyObject root) where T : DependencyObject
        {
            var r = new List<T>(); if (root == null) return r;
            foreach (var c in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) { if (c is T) r.Add((T)c); r.AddRange(FindLogical<T>(c)); }
            return r;
        }

        void SnapAll241(string dir)
        {
            var tag = HallowLook.Light ? "light" : "dark";
            var keepGet = LiveNet.Get; var keepNow = LiveNet.Now; var keepBytes = FriendsNet.GetBytes; var keepOB = OwnedNet.GetBytes; var keepFrozen = HubSettings.Frozen; var keepSel = sel;
            bool kOn = S.FriendsOn;
            try
            {
                ShowLibrary(); statusUntil = DateTime.MinValue; statusNote = null; UpdateStatus();
                LiveNet.ResetForTests(); Friends.ResetForTests(); FriendGames.ResetForTests(); var now = DateTime.Now; LiveNet.Now = () => now;
                friendsSync = true; mySteamIdForTests = () => Me; gamingOverride = () => false; SteamKey.SetForTests(FakeKey); S.FriendsOn = true; S.FriendsPopular = true; S.Filter = "all";
                Func<string, Game> G = n => games.First(x => x.Name == n);
                var dsg = G("Delta Shift"); string ds = SteamAppId(dsg), sf = SteamAppId(G("Starfall Rangers")), lo = SteamAppId(G("Lethal Orbit"));
                var mine = AchKnown(dsg);
                var emberGot = mine.All.Where(a => a.Unlocked).Take(3).Select(a => a.Key).Concat(mine.All.Where(a => !a.Unlocked).Select(a => a.Key)).ToList();
                var calls = new List<string>(); LiveNet.Get = Steam241(calls, ds, sf, lo, emberGot);
                var hues = new[] { "#7A5AF0", "#F07820", "#3FA7D6", "#6ED28C", "#E0607E", "#C9A227", "#4BB3A6", "#A06CD5" };
                FriendsNet.GetBytes = u => { int i = Convert.ToInt32(u.Substring(u.LastIndexOf('/') + 1, 2), 16); return MakeJpeg(hues[i % hues.Length]); };
                OwnedNet.GetBytes = ArtFor; HubSettings.Frozen = false;
                List<FriendStarted> st; Friends.RefreshList(FakeKey, Me); Friends.RefreshStatus(FakeKey, out st);
                for (int i = 0; i < 12; i++) { Friends.RefreshRecent(FakeKey, FakeId(i)); FriendGames.Refresh(FakeKey, Me, FakeId(i)); }
                foreach (var f in Friends.All()) Friends.FetchAvatar(f);
                var pa = NextPopularArt(); if (pa != null) Owned.FetchArt(pa.Item1, pa.Item2);
                RebuildGrid(); Select(dsg); StartCompare(dsg, ds, FakeId(1));
                Snap.Save(this, Path.Combine(dir, "game-compare-241-" + tag + ".png"), 1180, 2100);
                Snap.Save(this, Path.Combine(dir, "game-compare-241-narrow-" + tag + ".png"), 960, 2400);
                compareWith = null; compareFor = null; Select(G("Starfall Rangers")); Snap.Save(this, Path.Combine(dir, "library-popular-241-" + tag + ".png"), 1180, 2600);
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "snap241.err.txt"), ex.ToString()); }
            finally
            {
                LiveNet.Get = keepGet; LiveNet.Now = keepNow; FriendsNet.GetBytes = keepBytes; OwnedNet.GetBytes = keepOB; HubSettings.Frozen = keepFrozen;
                friendsSync = false; mySteamIdForTests = null; gamingOverride = null; SteamKey.ResetForTests(); Friends.ResetForTests(); FriendGames.ResetForTests();
                S.FriendsOn = kOn; compareWith = null; compareFor = null;
                RebuildGrid(); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
        }
    }
}
