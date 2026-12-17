// v2.41: friends and games together, with the same Steam key as 2.39's Friends.
//   - which games each friend owns: IPlayerService/GetOwnedGames for one friend at a time (ids and hours only - include_appinfo=0),
//     one friend every 10 seconds in the background, each friend at most once a day, never while you play; friends whose game
//     details are private are remembered as private (and asked again a day later). Kept in friend-games.json as "appid:minutes,..."
//   - achievements next to a friend's: ISteamUserStats/GetPlayerAchievements for that friend and that game, only when you press
//     Compare, kept in memory for 30 minutes. Your own come from Steam's files on this PC (2.34), so nothing about you is asked.
//   - Popular with your friends: what they played in the last 2 weeks, from what 2.39 already asks (nothing new is asked)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public class FriendLib { public string At = "", Games = ""; public bool Private; }
    public class FriendLibCache { public string SteamId = ""; public Dictionary<string, FriendLib> Of = new Dictionary<string, FriendLib>(); }
    public class FriendAch { public string FriendId = "", AppId = "", Problem; public HashSet<string> Got = new HashSet<string>(); public DateTime At; }
    public class PopularGame { public string AppId = "", Name = ""; public int Friends, Minutes; public List<string> Who = new List<string>(); }

    public static class FriendGames
    {
        public const string File = "friend-games.json";
        public const int RefreshHours = 24, StepSeconds = 10, CompareMinutes = 30, MaxGames = 20000;
        static readonly object gate = new object();
        static FriendLibCache cache;
        static Dictionary<string, List<Tuple<string, int>>> index;   // appid -> (friend, minutes), rebuilt after a change
        public static FriendLibCache Data { get { lock (gate) { if (cache == null) cache = LiveNet.Load<FriendLibCache>(File) ?? new FriendLibCache(); return cache; } } }
        public static void ResetForTests() { lock (gate) { cache = new FriendLibCache(); index = null; } lock (achs) achs.Clear(); }
        public static void SaveNow() { var c = Data; lock (gate) LiveNet.Save(File, c); }
        public static void Forget()
        {
            lock (gate) { cache = new FriendLibCache(); index = null; } lock (achs) achs.Clear();
            if (!HubSettings.Frozen) try { var f = System.IO.Path.Combine(LiveNet.Dir, File); if (System.IO.File.Exists(f)) System.IO.File.Delete(f); } catch { }
        }

        public static string Url(string key, string id) { return Friends.Api + "IPlayerService/GetOwnedGames/v1/?key=" + key + "&steamid=" + id + "&include_appinfo=0&include_played_free_games=1&format=json"; }
        public static string AchUrl(string key, string id, string appid) { return Friends.Api + "ISteamUserStats/GetPlayerAchievements/v1/?key=" + key + "&steamid=" + id + "&appid=" + appid; }

        // {"response":{"game_count":N,"games":[{"appid":..,"playtime_forever":..}]}}; {"response":{}} = private. null = not an answer
        public static Dictionary<string, int> Parse(string json, out bool hidden)
        {
            hidden = false;
            try
            {
                var root = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(json ?? "");
                object r; if (root == null || !root.TryGetValue("response", out r)) return null;
                var resp = r as Dictionary<string, object>; if (resp == null) return null;
                object gs; if (!resp.TryGetValue("games", out gs)) { hidden = true; return new Dictionary<string, int>(); }
                var arr = gs as System.Collections.ArrayList; if (arr == null) return null;
                var d = new Dictionary<string, int>();
                foreach (var o in arr)
                {
                    var g = o as Dictionary<string, object>; if (g == null) continue;
                    object raw; g.TryGetValue("appid", out raw); if (!(raw is int || raw is long || raw is decimal || raw is double)) continue;
                    var n = Family.Num(g, "appid"); if (n < 1 || n > 4294967295d || n != Math.Floor(n)) continue;
                    var id = ((long)n).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!d.ContainsKey(id)) d[id] = (int)Math.Max(0, Math.Min(int.MaxValue, Family.Num(g, "playtime_forever")));
                    if (d.Count >= MaxGames) break;
                }
                return d;
            }
            catch { return null; }
        }
        public static string Pack(Dictionary<string, int> d) { return string.Join(",", d.Select(kv => kv.Key + ":" + kv.Value)); }
        public static Dictionary<string, int> Unpack(string s)
        {
            var d = new Dictionary<string, int>();
            foreach (var part in (s ?? "").Split(','))
            {
                var i = part.IndexOf(':'); if (i <= 0) continue;
                var id = part.Substring(0, i); int m; if (!LiveNet.IsAppId(id) || !int.TryParse(part.Substring(i + 1), out m)) continue;
                d[id] = m;
            }
            return d;
        }

        // one friend's games now: null when it worked (or they're private - that's an answer too), else what went wrong
        public static string Refresh(string key, string me, string id)
        {
            if (key == null || !Friends.IsSteamId(id)) return "No key or no friend.";
            var a = LiveNet.Fetch(Url(key, id));
            if (a == null) return "Steam asked Hub to slow down.";
            if (a.Code == 0) return "Couldn't reach Steam.";
            bool hidden = false; Dictionary<string, int> d = null;
            if (a.Code == 401 || a.Code == 403) hidden = true;
            else if (a.Code != 200) return "Steam answered " + a.Code + ".";
            else { d = Parse(a.Body, out hidden); if (d == null) return "Steam's answer didn't make sense."; }
            lock (gate)
            {
                var c = Data;
                if (c.SteamId != me) { c.Of.Clear(); c.SteamId = me; }
                c.Of[id] = new FriendLib { At = LiveNet.Now().ToString("o"), Private = hidden, Games = hidden ? "" : Pack(d) };
                index = null;
            }
            return null;
        }
        // the next friend worth asking: never asked first, then the oldest past a day; only friends with public profiles
        public static string Next(IEnumerable<Friend> friends, string me, DateTime now)
        {
            lock (gate)
            {
                var c = Data; bool same = c.SteamId == me;
                string best = null; DateTime bestAt = DateTime.MaxValue;
                foreach (var f in friends.Where(x => x.Public))
                {
                    FriendLib l; DateTime at = DateTime.MinValue;
                    if (same && c.Of.TryGetValue(f.Id, out l)) { var t = Friends.When(l.At); if (t != null && (now - t.Value).TotalHours < RefreshHours && t.Value <= now.AddMinutes(5)) continue; at = t ?? DateTime.MinValue; }
                    if (at < bestAt) { best = f.Id; bestAt = at; }
                }
                return best;
            }
        }
        // friends who own a game, most hours first: (friend id, minutes)
        public static List<Tuple<string, int>> Owners(string appid, string me)
        {
            lock (gate)
            {
                if (Data.SteamId != me || appid == null) return new List<Tuple<string, int>>();
                if (index == null)
                {
                    index = new Dictionary<string, List<Tuple<string, int>>>();
                    foreach (var kv in Data.Of)
                        foreach (var g in Unpack(kv.Value.Games))
                        { List<Tuple<string, int>> l; if (!index.TryGetValue(g.Key, out l)) index[g.Key] = l = new List<Tuple<string, int>>(); l.Add(Tuple.Create(kv.Key, g.Value)); }
                }
                List<Tuple<string, int>> r; return index.TryGetValue(appid, out r) ? r.OrderByDescending(x => x.Item2).ToList() : new List<Tuple<string, int>>();
            }
        }
        public static int Known(string me) { lock (gate) return Data.SteamId == me ? Data.Of.Count(kv => !kv.Value.Private) : 0; }
        public static int PrivateCount(string me) { lock (gate) return Data.SteamId == me ? Data.Of.Count(kv => kv.Value.Private) : 0; }
        public static bool Asked(string me, string id) { lock (gate) return Data.SteamId == me && Data.Of.ContainsKey(id); }

        // ---- Compare: a friend's achievements in one game
        static readonly Dictionary<string, FriendAch> achs = new Dictionary<string, FriendAch>();
        public static FriendAch CachedAch(string id, string appid, DateTime now)
        {
            lock (achs) { FriendAch a; return achs.TryGetValue(id + "|" + appid, out a) && (now - a.At).TotalMinutes < CompareMinutes && a.At <= now.AddMinutes(1) ? a : null; }
        }
        // {"playerstats":{"steamID":..,"gameName":..,"achievements":[{"apiname":"X","achieved":1,"unlocktime":..}],"success":true}}
        // or {"playerstats":{"error":"Profile is not public","success":false}}
        public static HashSet<string> ParseAch(string json, out string problem)
        {
            problem = null;
            try
            {
                var root = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(json ?? "");
                object ps; if (root == null || !root.TryGetValue("playerstats", out ps)) { problem = "Steam's answer didn't make sense."; return null; }
                var d = ps as Dictionary<string, object>; if (d == null) { problem = "Steam's answer didn't make sense."; return null; }
                var err = Family.Str(d, "error");
                if (!string.IsNullOrEmpty(err) || !Family.Bool(d, "success")) { problem = AchProblem(err); return null; }
                var got = new HashSet<string>();
                foreach (var x in Family.List(d, "achievements"))
                    if (Family.Num(x, "achieved") >= 1) { var n = Family.Str(x, "apiname"); if (!string.IsNullOrEmpty(n) && n.Length <= 200) got.Add(n); }
                return got;
            }
            catch { problem = "Steam's answer didn't make sense."; return null; }
        }
        static string AchProblem(string err)
        {
            err = err ?? "";
            if (err.IndexOf("not public", StringComparison.OrdinalIgnoreCase) >= 0) return "Their game details are private, so Steam doesn't share their achievements.";
            if (err.IndexOf("no stats", StringComparison.OrdinalIgnoreCase) >= 0) return "Steam has no achievements for them in this game.";
            return "Steam didn't share their achievements.";
        }
        public static FriendAch FetchAch(string key, string id, string appid)
        {
            var r = new FriendAch { FriendId = id, AppId = appid, At = LiveNet.Now() };
            if (key == null || !Friends.IsSteamId(id) || !LiveNet.IsAppId(appid)) { r.Problem = "No key."; return r; }
            var a = LiveNet.Fetch(AchUrl(key, id, appid));
            if (a == null) r.Problem = "Steam asked Hub to slow down - try again in a few minutes.";
            else if (a.Code == 0) r.Problem = "Couldn't reach Steam.";
            else
            {
                string p; var got = ParseAch(a.Body, out p);
                if (got != null) r.Got = got;
                else r.Problem = p ?? (a.Code == 401 || a.Code == 403 ? AchProblem("not public") : "Steam answered " + a.Code + ".");
            }
            if (a != null && a.Code != 0) lock (achs) achs[id + "|" + appid] = r;   // offline isn't remembered
            return r;
        }

        // ---- Popular with your friends: the last 2 weeks of everyone Hub has asked
        public static List<PopularGame> Popular(IEnumerable<Friend> friends, int minFriends, int max)
        {
            var d = new Dictionary<string, PopularGame>();
            foreach (var f in friends)
            {
                if (f.Recent == null) continue;
                foreach (var r in f.Recent)
                {
                    if (!LiveNet.IsAppId(r.AppId) || r.Min2W <= 0) continue;
                    PopularGame p; if (!d.TryGetValue(r.AppId, out p)) d[r.AppId] = p = new PopularGame { AppId = r.AppId, Name = r.Name };
                    if (string.IsNullOrEmpty(p.Name)) p.Name = r.Name;
                    if (p.Who.Contains(f.Id)) continue;
                    p.Friends++; p.Minutes += r.Min2W; p.Who.Add(f.Id);
                }
            }
            return d.Values.Where(p => p.Friends >= minFriends && !string.IsNullOrEmpty(p.Name))
                .OrderByDescending(p => p.Friends).ThenByDescending(p => p.Minutes).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Take(max).ToList();
        }
    }
}
