// Hallow Hub v2.38.1 - checks for the phone's player counts (Players2381.cs), run by --snap into games-2381-checks.txt ("ok" / "FAIL" per
// line, the count at the end). Made-up counts on a fixed clock only - nothing goes online (no sampler round runs). Also writes
// phone-players-sample.json: the file exactly as Hub writes it, from the test library, for Hallow Hub for Android's parser tests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public partial class HubWindow
    {
        public string Checks2381(string dir)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepNow = LiveNet.Now; var keepFrozen = HubSettings.Frozen; bool kP = S.PlayersOn;
            var keepFav = games.ToDictionary(x => x.Id, x => S.For(x.Id).Favorite); var keepHid = games.ToDictionary(x => x.Id, x => S.For(x.Id).Hidden);
            var js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
            Func<string, Game> G = n => games.First(x => x.Name == n);
            try
            {
                var clock = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Local); LiveNet.Now = () => clock;
                long t0 = PhonePlayers.UnixMs(clock) / 1000;
                PlayerCounts.ResetForTests(); PhonePlayers.ResetForTests();

                // ---------------------------------------------------------------- 1. the last 26 hours in players.json
                for (int i = 0; i < 120; i++) PlayerCounts.Record("2507950", 10000 + i, clock.AddMinutes(-15 * (119 - i)));   // 30 hours, every 15 minutes
                var sm = PhonePlayers.Samples(PlayerCounts.Of("2507950"));
                ok(sm.Count == 105 && sm[0].Key == t0 - 26 * 3600 && sm.Last().Key == t0 && sm.Last().Value == 10119, "Recent keeps the last 26 hours of Hub's samples, oldest first (" + sm.Count + " of 120)");
                ok(PlayerCounts.Of("2507950").Days.Count == 2 && PlayerCounts.Of("2507950").Now == 10119, "the daily lines and the count now are kept as before");
                PlayerCounts.Record("3100010", 100, clock.AddMinutes(-3)); PlayerCounts.Record("3100010", 200, clock.AddMinutes(-1));
                sm = PhonePlayers.Samples(PlayerCounts.Of("3100010"));
                ok(sm.Count == 1 && sm[0].Value == 200, "two samples within 5 minutes: the newer one stays");
                for (int i = 0; i < 200; i++) PlayerCounts.Record("3100030", i, clock.AddMinutes(-6 * (199 - i)));
                sm = PhonePlayers.Samples(PlayerCounts.Of("3100030"));
                ok(sm.Count == PhonePlayers.MaxSamples && sm.Last().Value == 199, "at most " + PhonePlayers.MaxSamples + " samples a game (the newest)");
                var e0 = new PlayerCounts.Entry(); e0.Recent = new List<string> { "abc", "5=x", "-1=4", "" };
                ok(PhonePlayers.Samples(e0).Count == 0 && PhonePlayers.Samples(null).Count == 0, "unreadable lines are skipped");
                var old = js.Deserialize<PlayerCounts.Entry>("{\"Now\":5,\"At\":\"2026-12-05T11:00:00\",\"Days\":[]}");
                ok(old.Recent != null && old.Recent.Count == 0, "a players.json from 2.38 (no Recent) reads as before");

                // ---------------------------------------------------------------- 2. what goes to the phone
                Func<string, string, string, bool, PhonePlayers.Game> gm = (id, appid, name, fav) => new PhonePlayers.Game { Id = id, AppId = appid, Name = name, Favorite = fav, Minutes = 7740 };
                PlayerCounts.Record("3100020", 500, clock.AddDays(-1).AddHours(-5)); PlayerCounts.Record("3100020", 700, clock.AddDays(-1).AddHours(-8)); PlayerCounts.Record("3100020", 900, clock);
                var list = new List<PhonePlayers.Game> { gm("steam:2507950", "2507950", "Delta Shift", true), gm("steam:3100020", "3100020", "Hollow Pines", false),
                    gm("steam:3100040", "3100040", "Clockwork Harbor\u0007 " + new string('x', 80), false), gm("bad", "abc", "Not a Steam id", false), gm("steam:3100010", "3100010", "Starfall Rangers", true),
                    gm("steam:5", "5", "Five", false), gm("steam:6", "6", "Six", false), gm("steam:7", "7", "Seven", false) };
                var b = PhonePlayers.Build(list, true, clock);
                var gl = ((List<object>)b["games"]).Cast<Dictionary<string, object>>().ToList();
                ok((int)b["contract"] == 1 && (bool)b["on"] && (long)b["generated"] == PhonePlayers.UnixMs(clock), "contract 1, on, generated = now in ms");
                ok(gl.Count == PhonePlayers.MaxGames && !gl.Any(x => (string)x["appid"] == "abc") && (string)gl[0]["appid"] == "2507950", "6 games at most, in the order given, only real app ids");
                var d0 = gl[0]; var pts = (List<object>)d0["points"]; var p0 = (object[])pts[0]; var pl = (object[])pts.Last();
                ok((long)d0["now"] == 10119 && (long)d0["at"] == t0 * 1000 && pts.Count == 97 && (long)p0[0] == (t0 - 86400) * 1000 && (long)pl[0] == t0 * 1000 && (long)pl[1] == 10119,
                    "a game: the count now, when (ms), and its samples of the 24 hours before that (" + pts.Count + " points, [ms, count])");
                ok(d0["yesterday"] is long && (long)d0["yesterday"] == 10023, "yesterday: the sample nearest to 24 hours before (" + d0["yesterday"] + ")");
                ok(gl[1]["yesterday"] is long && (long)gl[1]["yesterday"] == 600 && (long)gl[1]["now"] == 900, "no sample near 24 hours before: yesterday's average of Hub's samples (" + gl[1]["yesterday"] + ")");
                var g3 = gl[2];
                ok(g3["now"] == null && (long)g3["at"] == 0 && g3["yesterday"] == null && ((List<object>)g3["points"]).Count == 0, "a game Hub has no count for: now null, no points");
                ok(((string)g3["name"]).Length == PhonePlayers.NameMax && !((string)g3["name"]).Any(char.IsControl), "names: no control characters, " + PhonePlayers.NameMax + " characters at most");
                ok(gl[3]["yesterday"] == null && (long)gl[3]["now"] == 200, "a count from minutes ago with nothing from yesterday: yesterday null");
                PlayerCounts.Record("3100060", 42, clock.AddHours(-30));
                var oldEntry = PlayerCounts.Of("3100060"); oldEntry.Recent = new List<string>();   // as 2.38 left it
                var bOld = (Dictionary<string, object>)((List<object>)PhonePlayers.Build(new List<PhonePlayers.Game> { gm("steam:3100060", "3100060", "Ember Road", false) }, true, clock)["games"])[0];
                ok(((List<object>)bOld["points"]).Count == 1 && (long)bOld["now"] == 42 && (long)bOld["at"] == PhonePlayers.UnixMs(clock.AddHours(-30)), "a count from 2.38 (no samples kept): one point, its time - the phone says how old");
                var off = PhonePlayers.Build(list, false, clock);
                ok(!(bool)off["on"] && ((List<object>)off["games"]).Count == 0, "player counts off in Settings: on false, no games");
                var text = js.Serialize(b);
                ok(!text.Contains(":\\\\") && !text.Contains("Users") && text.Length < 64 * 1024, "only ids, names, minutes and counts - no paths (" + text.Length + " bytes)");

                // ---------------------------------------------------------------- 3. the phone's games
                foreach (var x in games) { S.For(x.Id).Favorite = false; S.For(x.Id).Hidden = false; }
                S.For(G("Lethal Orbit").Id).Favorite = true; S.For(G("Clockwork Harbor").Id).Favorite = true; S.For(G("Moonlit Market").Id).Favorite = true;
                S.For(G("Delta Shift").Id).Hidden = true;
                var pg = PhoneGames(); var names = pg.Select(x => x.Name).ToList();
                var top = games.Where(x => !S.For(x.Id).Hidden && SteamAppId(x) != null && Total(x) > 0).OrderByDescending(x => Total(x)).Take(3).Select(x => x.Name).ToList();
                ok(names.Take(2).SequenceEqual(new[] { "Lethal Orbit", "Clockwork Harbor" }) && pg[0].Favorite && pg[1].Favorite && !pg.Skip(2).Any(x => x.Favorite),
                    "favourites first, most played first (Steam ones - Moonlit Market is on Epic): " + string.Join(", ", names));
                ok(top.All(names.Contains) && names.Count == 2 + top.Count(n => n != "Lethal Orbit") && !names.Contains("Delta Shift"), "then the 3 most-played Steam games, never a hidden one (" + string.Join(", ", top) + ")");
                ok(pg.All(x => LiveNet.IsAppId(x.AppId) && x.Id.StartsWith("steam:")) && pg.First(x => x.Name == "Lethal Orbit").Minutes == (long)Total(G("Lethal Orbit")), "each with its Steam app id and playtime in minutes");
                foreach (var x in games) S.For(x.Id).Favorite = true;
                ok(PhoneGames().Count == PhonePlayers.MaxGames, "never more than " + PhonePlayers.MaxGames);
                foreach (var x in games) S.For(x.Id).Favorite = false;
                S.For(G("Clockwork Harbor").Id).Favorite = true;
                PlayerCounts.ResetForTests();
                var cand = LiveCandidates(true);
                ok(PhoneGames().All(x => cand.Contains(x.AppId)) && cand.Count <= LiveBatch, "the 15-minute round always includes the phone's games (" + string.Join(",", cand) + ")");
                var candHidden = LiveCandidates(false);
                ok(PhoneGames().All(x => candHidden.Contains(x.AppId)), "...also with Hub in the tray");

                // ---------------------------------------------------------------- 4. the file
                PhonePlayers.ResetForTests();
                ok(!PhonePlayers.Write(b), "snapshots never write it");
                HubSettings.Frozen = false;
                b = PhonePlayers.Build(list, true, clock);   // from the counts as they are now
                bool w1 = PhonePlayers.Write(b); var f = PhonePlayers.Path;
                ok(w1 && File.Exists(f) && f.StartsWith(TestLibrary.Root) && Path.GetFileName(f) == "phone-players.json", "written to phone-players.json in Hub's (test) folder");
                var back = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
                ok(back != null && Convert.ToInt32(back["contract"]) == 1 && ((System.Collections.ArrayList)back["games"]).Count == 6, "it reads back: contract 1, 6 games");
                var b2 = PhonePlayers.Build(list, true, clock.AddMinutes(1));
                ok(!PhonePlayers.Write(b2), "nothing changed but the time: not written again");
                PlayerCounts.Record("2507950", 20000, clock.AddMinutes(1));
                ok(PhonePlayers.Write(PhonePlayers.Build(list, true, clock.AddMinutes(1))) && File.ReadAllText(f).Contains("20000"), "a new count: written");
                ok(!File.Exists(f + ".tmp"), "no temp file left");
                File.Delete(f); HubSettings.Frozen = keepFrozen;

                // ---------------------------------------------------------------- 5. the sample for Hallow Hub for Android's tests
                foreach (var x in games) { S.For(x.Id).Favorite = keepFav[x.Id]; S.For(x.Id).Hidden = keepHid[x.Id]; }
                S.For(G("Clockwork Harbor").Id).Favorite = true;   // a favourite Hub has no count for yet
                PlayerCounts.ResetForTests();
                var curves = new Dictionary<string, long> { { "3100010", 48000 }, { "2507950", 12400 }, { "1966720", 950 } };
                foreach (var kv in curves)
                    for (int i = 0; i <= 96; i++)
                    {
                        var at = clock.AddMinutes(-15 * (96 - i)); double h = at.Hour + at.Minute / 60.0;
                        PlayerCounts.Record(kv.Key, (long)(kv.Value * (0.72 + 0.28 * Math.Sin((h - 9) / 24.0 * 2 * Math.PI)) + (kv.Key == "1966720" ? -i * 2 : i * 7)), at);
                    }
                var sample = PhonePlayers.Build(PhoneGames(), true, clock);
                File.WriteAllText(Path.Combine(dir, "phone-players-sample.json"), js.Serialize(sample));
                var sg = ((List<object>)sample["games"]).Cast<Dictionary<string, object>>().ToList();
                ok(sg.Count >= 4 && sg.Any(x => x["now"] == null) && sg.Count(x => ((List<object>)x["points"]).Count == 97) == 3, "phone-players-sample.json: " + string.Join(", ", sg.Select(x => x["name"] + " " + (x["now"] ?? "-"))));
            }
            catch (Exception ex) { ok(false, "exception: " + ex); }
            finally
            {
                LiveNet.Now = keepNow; HubSettings.Frozen = keepFrozen; S.PlayersOn = kP;
                foreach (var x in games) { S.For(x.Id).Favorite = keepFav[x.Id]; S.For(x.Id).Hidden = keepHid[x.Id]; }
                PlayerCounts.ResetForTests(); PhonePlayers.ResetForTests();
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
    }
}
