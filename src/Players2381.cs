// Hallow Hub v2.38.1 - player counts for Hallow Hub for Android's home-screen widget (through Hallow Remote 1.31.2, api/phone/players).
// The smallest addition that does it:
//  - players.json keeps, next to the 30 daily lines, the last 26 hours of Hub's own samples per game ("Recent": "unix seconds=count";
//    two samples within 5 minutes keep the newer; 160 at most) - the 15-minute sampler (LivePage.cs) already makes them;
//  - the sampler always includes the phone's games (below), so their 24 hours fill in even when they're not in view;
//  - phone-players.json in Hub's folder: the phone's games and, for each, the count now, when, the count about this time yesterday and the
//    last 24 hours of samples. Remote reads it (Hub needn't be running), checks it field by field and passes it on.
// The phone's games: your favourites (most played first), then your 3 most-played games - Steam games only, never hidden ones, 6 at most.
// Only app ids, game names, playtime minutes and counts are in it. Nothing is written while player counts are off but "on": false.
//   {"contract":1,"generated":<ms>,"on":true,"games":[{"id":"steam:730","appid":"730","name":"...","favorite":true,"minutes":7740,
//    "now":12431,"at":<ms>,"yesterday":11800,"points":[[<ms>,<count>],...]}]}    ("now" / "yesterday" null and "points" [] when unknown)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public static class PhonePlayers
    {
        public const int Contract = 1, MaxGames = 6, MostPlayed = 3, KeepHours = 26, MaxSamples = 160, NameMax = 60;
        public const string File = "phone-players.json";

        public static long UnixMs(DateTime t) { return new DateTimeOffset(t.Kind == DateTimeKind.Utc ? t : DateTime.SpecifyKind(t, DateTimeKind.Local)).ToUnixTimeMilliseconds(); }

        // "1764950400=12431" -> (1764950400, 12431)
        static bool Sample(string s, out long t, out long n)
        {
            t = n = 0; var p = (s ?? "").Split('=');
            return p.Length == 2 && long.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out t) && long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }
        public static List<KeyValuePair<long, long>> Samples(PlayerCounts.Entry e)
        {
            var l = new List<KeyValuePair<long, long>>(); if (e == null || e.Recent == null) return l;
            foreach (var s in e.Recent) { long t, n; if (Sample(s, out t, out n)) l.Add(new KeyValuePair<long, long>(t, n)); }
            return l.OrderBy(x => x.Key).ToList();
        }

        // called by PlayerCounts.Record (inside its lock): one more sample, the last 26 hours kept
        public static void Note(PlayerCounts.Entry e, long count, DateTime when)
        {
            long t = UnixMs(when) / 1000;
            var l = Samples(e); l.RemoveAll(x => Math.Abs(x.Key - t) < 300); l.Add(new KeyValuePair<long, long>(t, count));
            long newest = l.Max(x => x.Key);
            l = l.Where(x => x.Key >= newest - KeepHours * 3600L).OrderBy(x => x.Key).ToList();
            if (l.Count > MaxSamples) l = l.Skip(l.Count - MaxSamples).ToList();
            e.Recent = l.Select(x => x.Key.ToString(CultureInfo.InvariantCulture) + "=" + x.Value.ToString(CultureInfo.InvariantCulture)).ToList();
        }

        // about this time yesterday: the sample nearest to 24 hours before [at] (within 90 minutes), else yesterday's average from the daily
        // lines, else null
        public static long? Yesterday(PlayerCounts.Entry e, DateTime at)
        {
            long target = UnixMs(at) / 1000 - 86400;
            var near = Samples(e).Where(x => Math.Abs(x.Key - target) <= 5400).OrderBy(x => Math.Abs(x.Key - target)).ToList();
            if (near.Count > 0) return near[0].Value;
            var key = at.Date.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (e != null && e.Days != null)
                foreach (var d in e.Days)
                {
                    var p = (d ?? "").Split('='); if (p.Length != 2 || p[0] != key) continue;
                    var q = p[1].Split('/'); long sum; int n;
                    if (q.Length == 3 && long.TryParse(q[1], out sum) && int.TryParse(q[2], out n) && n > 0) return (long)Math.Round(sum / (double)n);
                }
            return null;
        }

        public class Game { public string Id, AppId, Name; public bool Favorite; public long Minutes; }

        public static string Cut(string s, int max) { s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim(); return s.Length > max ? s.Substring(0, max).Trim() : s; }

        // what goes to the phone, from the counts Hub has (nothing is asked here)
        public static Dictionary<string, object> Build(List<Game> games, bool on, DateTime now)
        {
            var list = new List<object>();
            if (on)
                foreach (var g in games.Where(x => x != null && LiveNet.IsAppId(x.AppId)).Take(MaxGames))
                {
                    var e = PlayerCounts.Of(g.AppId); var at = PlayerCounts.When(e);
                    var d = new Dictionary<string, object> { { "id", Cut(g.Id, 80) }, { "appid", g.AppId }, { "name", Cut(g.Name, NameMax) }, { "favorite", g.Favorite }, { "minutes", Math.Max(0, g.Minutes) } };
                    var pts = new List<object>();
                    if (e != null && at != null)
                    {
                        long atMs = UnixMs(at.Value), from = atMs / 1000 - 86400;
                        foreach (var s in Samples(e)) if (s.Key >= from && s.Key * 1000 <= atMs + 999) pts.Add(new object[] { s.Key * 1000, s.Value });
                        if (pts.Count == 0) pts.Add(new object[] { atMs, e.Now });   // counts from before 2.38.1: at least the last one
                        d["now"] = e.Now; d["at"] = atMs; d["yesterday"] = Yesterday(e, at.Value);
                    }
                    else { d["now"] = null; d["at"] = 0L; d["yesterday"] = null; }
                    d["points"] = pts;
                    list.Add(d);
                }
            return new Dictionary<string, object> { { "contract", Contract }, { "generated", UnixMs(now) }, { "on", on }, { "games", list } };
        }

        public static string Path { get { return System.IO.Path.Combine(LiveNet.Dir, File); } }
        static string lastKey;
        public static void ResetForTests() { lastKey = null; }
        // written only when something in it changed (not just "generated"); never by snapshots
        public static bool Write(Dictionary<string, object> o)
        {
            if (HubSettings.Frozen) return false;
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                var k = new Dictionary<string, object>(o); k.Remove("generated"); var key = js.Serialize(k);
                if (key == lastKey && System.IO.File.Exists(Path)) return false;
                Directory.CreateDirectory(LiveNet.Dir); var f = Path; var tmp = f + ".tmp";
                System.IO.File.WriteAllText(tmp, js.Serialize(o), new UTF8Encoding(false));
                if (System.IO.File.Exists(f)) System.IO.File.Replace(tmp, f, null); else System.IO.File.Move(tmp, f);
                lastKey = key; return true;
            }
            catch { return false; }
        }
    }

    public partial class HubWindow
    {
        // the phone's games: favourites (most played first), then the 3 most-played games - Steam games, not hidden, 6 at most
        List<Game> PhoneGameList()
        {
            var steam = games.Where(x => !S.For(x.Id).Hidden && SteamAppId(x) != null).ToList();
            var favs = steam.Where(x => S.For(x.Id).Favorite).OrderByDescending(x => Total(x));
            var most = steam.Where(x => Total(x) > 0).OrderByDescending(x => Total(x)).Take(PhonePlayers.MostPlayed);
            return favs.Concat(most).GroupBy(x => SteamAppId(x)).Select(gr => gr.First()).Take(PhonePlayers.MaxGames).ToList();
        }
        public List<PhonePlayers.Game> PhoneGames()
        {
            return PhoneGameList().Select(x => new PhonePlayers.Game { Id = x.Id, AppId = SteamAppId(x), Name = x.Name, Favorite = S.For(x.Id).Favorite, Minutes = (long)Total(x) }).ToList();
        }
        // after each sampler round and once a minute (only written when it changed); never in snapshots
        void WritePhonePlayers() { if (Snap.On) return; try { PhonePlayers.Write(PhonePlayers.Build(PhoneGames(), S.PlayersOn, LiveNet.Now())); } catch { } }
    }
}
