// Hallow Hub v2.39 - your Steam friends: who's online, what they're playing right now, and what they played in the last two weeks.
// Steam only gives this through its Web API with a key, so you make your own free key on Steam's page and paste it into Hub once.
// The key is kept encrypted for your Windows account (DPAPI, steam-key.bin in Hub's folder - never in hub.json, never in a log or
// a crash report) and only ever sent to api.steampowered.com over HTTPS.
// What's asked, and how often (all off the window's thread, through LiveNet's rules: HTTPS, 10 s timeout, backing off on 429 / 503):
//   - your friends list (ISteamUser/GetFriendList): when Friends starts, then every 30 minutes
//   - everyone's status and game (ISteamUser/GetPlayerSummaries, 100 friends per request): every minute, every 3 minutes while you play
//   - one friend's last two weeks (IPlayerService/GetRecentlyPlayedGames): at most one friend every few seconds, each friend at most
//     every 6 hours (sooner when you open them)
//   - pictures: the friend's own Steam avatar (64 px) from avatars.steamstatic.com, kept in Hub's folder by its name (it changes when
//     they change it)
// Tests swap LiveNet.Get and FriendsNet.GetBytes for canned answers - nothing goes online, no real key is ever used.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace HallowHub
{
    // ================================================================ your key, encrypted for your Windows account
    public static class SteamKey
    {
        public const string File = "steam-key.bin";
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("HallowHub.SteamWebApiKey.v1");
        static string cached; static bool loaded;
        static string FilePath { get { return Path.Combine(LiveNet.Dir, File); } }

        // a Steam Web API key is 32 hex characters (Steam shows it in capitals)
        public static string Clean(string typed)
        {
            var s = Regex.Replace(typed ?? "", @"\s", "").ToUpperInvariant();
            return Regex.IsMatch(s, "^[0-9A-F]{32}$") ? s : null;
        }
        public static bool Have { get { return Get() != null; } }
        public static string Get()
        {
            if (loaded) return cached;
            loaded = true; cached = null;
            try { if (System.IO.File.Exists(FilePath)) { var k = Encoding.UTF8.GetString(ProtectedData.Unprotect(System.IO.File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser)); cached = Clean(k); } }
            catch { cached = null; }   // made on another PC or by another Windows account: as if there were none
            return cached;
        }
        public static bool Save(string key)
        {
            var k = Clean(key); if (k == null) return false;
            cached = k; loaded = true;
            if (HubSettings.Frozen) return true;
            try
            {
                Directory.CreateDirectory(LiveNet.Dir); var tmp = FilePath + ".tmp";
                System.IO.File.WriteAllBytes(tmp, ProtectedData.Protect(Encoding.UTF8.GetBytes(k), Entropy, DataProtectionScope.CurrentUser));
                if (System.IO.File.Exists(FilePath)) System.IO.File.Replace(tmp, FilePath, null); else System.IO.File.Move(tmp, FilePath);
                return true;
            }
            catch { return false; }
        }
        public static void Remove()
        {
            cached = null; loaded = true;
            if (HubSettings.Frozen) return;
            try { if (System.IO.File.Exists(FilePath)) System.IO.File.Delete(FilePath); } catch { }
        }
        public static void ResetForTests() { cached = null; loaded = false; }
        public static void SetForTests(string key) { cached = key; loaded = true; }
        // what Hub shows of it: the last 4 characters
        public static string Masked(string key) { return string.IsNullOrEmpty(key) ? "" : "•••• " + key.Substring(Math.Max(0, key.Length - 4)); }
        // an address with key=... is never written down with the key in it
        public static string Redact(string url) { return url == null ? null : Regex.Replace(url, @"([?&]key=)[^&]*", "$1hidden", RegexOptions.IgnoreCase); }
    }

    // ================================================================ one friend, as Hub keeps them
    public class RecentGame { public string AppId = "", Name = ""; public int Min2W, MinTotal; }
    public class Friend
    {
        public string Id = "", Name = "", Avatar = "", ProfileUrl = "";
        public int State;                    // Steam's personastate: 0 offline, 1 online, 2 busy, 3 away, 4 snooze, 5 trade, 6 looking to play
        public bool Public = true;           // communityvisibilitystate 3; a private profile shows only its name and picture
        public string GameId = "", GameName = "", Lobby = "";
        public long LastOff;                 // unix seconds Steam last saw them sign off (0 = unknown)
        public string PlayingSince = "";     // ISO, only when Hub saw them start (else unknown)
        public long FriendSince;
        public List<RecentGame> Recent;      // null = not asked yet
        public bool RecentPrivate;           // their game details are private
        public string RecentAt = "";         // ISO, when Recent was asked
        [ScriptIgnore] public bool Playing { get { return !string.IsNullOrEmpty(GameId) || !string.IsNullOrEmpty(GameName); } }
        [ScriptIgnore] public bool Online { get { return State > 0 || Playing; } }
        [ScriptIgnore] public bool Away { get { return State == 3 || State == 4; } }
    }
    public class FriendsCache
    {
        public string SteamId = "", ListAt = "", StatusAt = "", Problem = "";
        public List<Friend> Friends = new List<Friend>();
        public Dictionary<string, string> GameNames = new Dictionary<string, string>();   // appid -> name, from what Steam told us
    }
    public class FriendStarted { public string Id, Name, GameId, GameName; public DateTime At; }

    // ================================================================ asking Steam
    public static class FriendsNet
    {
        public static Func<string, byte[]> GetBytes = RealBytes;
        static byte[] RealBytes(string url)
        {
            if (!url.StartsWith("https://avatars.steamstatic.com/", StringComparison.Ordinal)) return null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(url); req.Timeout = 10000; req.ReadWriteTimeout = 10000; req.AllowAutoRedirect = false; req.UserAgent = "HallowHub/" + Program.Version;
                using (var r = (HttpWebResponse)req.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream())
                {
                    if ((int)r.StatusCode != 200 || r.ContentLength > 512 * 1024) return null;
                    s.CopyTo(m); return m.Length > 512 * 1024 ? null : m.ToArray();
                }
            }
            catch { return null; }
        }
    }

    public static class Friends
    {
        public const string File = "friends.json";
        public const int ListMinutes = 30, StatusSeconds = 60, StatusSecondsGaming = 180, RecentHours = 6, RecentOpenMinutes = 30, MaxFriends = 2000;
        public const string Api = "https://api.steampowered.com/";
        static FriendsCache cache;
        static readonly object gate = new object();

        public static FriendsCache Data { get { lock (gate) { if (cache == null) cache = LiveNet.Load<FriendsCache>(File) ?? new FriendsCache(); return cache; } } }
        public static void ResetForTests() { lock (gate) cache = new FriendsCache(); lock (startedLock) started.Clear(); baselined = false; }
        public static void SaveNow() { var c = Data; lock (gate) LiveNet.Save(File, c); }
        public static void Forget() { lock (gate) cache = new FriendsCache(); SaveNow(); lock (startedLock) started.Clear(); baselined = false; }

        public static bool IsSteamId(string id) { return id != null && Regex.IsMatch(id, "^7656119[0-9]{10}$"); }

        public static string ListUrl(string key, string me) { return Api + "ISteamUser/GetFriendList/v1/?key=" + key + "&steamid=" + me + "&relationship=friend"; }
        public static string SummariesUrl(string key, IEnumerable<string> ids) { return Api + "ISteamUser/GetPlayerSummaries/v2/?key=" + key + "&steamids=" + string.Join(",", ids); }
        public static string RecentUrl(string key, string id) { return Api + "IPlayerService/GetRecentlyPlayedGames/v1/?key=" + key + "&steamid=" + id + "&count=10"; }
        public static string ApiKeyPage = "https://steamcommunity.com/dev/apikey";

        // ---- the answers
        // {"friendslist":{"friends":[{"steamid":"...","relationship":"friend","friend_since":1600000000}]}} -> id -> since
        public static Dictionary<string, long> ParseList(string json)
        {
            var d = LiveNet.Json(json); if (d == null) return null;
            object fl; if (!d.TryGetValue("friendslist", out fl)) return null;
            var r = new Dictionary<string, long>();
            foreach (var f in Family.List(fl as Dictionary<string, object>, "friends"))
            {
                var id = Family.Str(f, "steamid"); if (!IsSteamId(id) || r.ContainsKey(id)) continue;
                var since = Family.Num(f, "friend_since"); r[id] = since > 0 ? (long)since : 0;
                if (r.Count >= MaxFriends) break;
            }
            return r;
        }
        // {"response":{"players":[{steamid, personaname, avatarmedium, personastate, communityvisibilitystate, lastlogoff, gameid, gameextrainfo, lobbysteamid, profileurl}]}}
        public static List<Friend> ParseSummaries(string json)
        {
            var d = LiveNet.Json(json); if (d == null) return null;
            object resp; if (!d.TryGetValue("response", out resp)) return null;
            var r = new List<Friend>();
            foreach (var p in Family.List(resp as Dictionary<string, object>, "players"))
            {
                var id = Family.Str(p, "steamid"); if (!IsSteamId(id)) continue;
                var f = new Friend { Id = id, Name = Clip(Family.Str(p, "personaname") ?? "", 64), Avatar = AvatarOk(Family.Str(p, "avatarmedium")) ? Family.Str(p, "avatarmedium") : "",
                    ProfileUrl = Family.Str(p, "profileurl") ?? "" };
                var st = Family.Num(p, "personastate"); f.State = st >= 0 && st <= 6 ? (int)st : 0;
                f.Public = Family.Num(p, "communityvisibilitystate") == 3;
                var lo = Family.Num(p, "lastlogoff"); f.LastOff = lo > 0 ? (long)lo : 0;
                var gid = Family.Str(p, "gameid"); f.GameId = gid != null && LiveNet.IsAppId(gid) ? gid : "";
                f.GameName = Clip(Family.Str(p, "gameextrainfo") ?? "", 100);
                var lob = Family.Str(p, "lobbysteamid"); f.Lobby = lob != null && Regex.IsMatch(lob, "^[0-9]{10,20}$") ? lob : "";
                r.Add(f);
            }
            return r;
        }
        // {"response":{"total_count":2,"games":[{appid,name,playtime_2weeks,playtime_forever}]}}; {"response":{}} = their game details are private
        public static List<RecentGame> ParseRecent(string json, out bool hidden)
        {
            hidden = false;
            var d = LiveNet.Json(json); if (d == null) return null;
            object resp; if (!d.TryGetValue("response", out resp)) return null;
            var rd = resp as Dictionary<string, object>; if (rd == null) return null;
            if (!rd.ContainsKey("total_count") && !rd.ContainsKey("games")) { hidden = true; return new List<RecentGame>(); }
            var r = new List<RecentGame>();
            foreach (var g in Family.List(rd, "games"))
            {
                var a = Family.Str(g, "appid"); if (!LiveNet.IsAppId(a)) continue;
                var m2 = Family.Num(g, "playtime_2weeks"); var mt = Family.Num(g, "playtime_forever");
                r.Add(new RecentGame { AppId = a, Name = Clip(Family.Str(g, "name") ?? "", 100), Min2W = m2 > 0 ? (int)m2 : 0, MinTotal = mt > 0 ? (int)mt : 0 });
            }
            return r.OrderByDescending(x => x.Min2W).ToList();
        }
        static string Clip(string s, int n) { s = Regex.Replace(s ?? "", @"[\u0000-\u001F]", " ").Trim(); return s.Length > n ? s.Substring(0, n) : s; }
        // a Steam avatar address: https://avatars.steamstatic.com/<40 hex>_medium.jpg (only this host is ever fetched)
        public static bool AvatarOk(string url) { return url != null && Regex.IsMatch(url, "^https://avatars\\.steamstatic\\.com/[0-9a-f]{40}_medium\\.jpg$"); }

        // ---- asking (blocking; call off the window's thread). Each returns a short problem in words, or null when it went well
        static string Problem(HttpAnswer a, string what)
        {
            if (a == null) return "Steam asked Hub to slow down - it asks again in a few minutes.";
            if (a.Code == 200) return null;
            if (a.Code == 401 || a.Code == 403) return what == "list"
                ? "Steam didn't share your friends list. Either the key isn't right, or your friends list is private: in Steam, open your profile > Edit Profile > Privacy Settings and set Friends List to Public."
                : "Steam didn't accept the key. Check it on Steam's key page and paste it again.";
            if (a.Code == 0) return "Couldn't reach Steam - Hub tries again in a minute.";
            return "Steam answered " + a.Code + " - Hub tries again later.";
        }

        public static string RefreshList(string key, string me)
        {
            if (key == null) return "No Steam key yet.";
            if (!IsSteamId(me)) return "Hub doesn't know your Steam account - sign in to Steam on this PC, or type your profile link in Settings > Friends.";
            var a = LiveNet.Fetch(ListUrl(key, me));
            var p = Problem(a, "list");
            var ids = p == null ? ParseList(a.Body) : null;
            if (p == null && ids == null) p = "Steam's answer didn't make sense - Hub tries again later.";
            lock (gate)
            {
                var c = Data;
                if (c.SteamId != me) { c.Friends.Clear(); c.SteamId = me; lock (startedLock) started.Clear(); baselined = false; }
                c.Problem = p ?? "";
                if (ids == null) return p;
                var keep = c.Friends.ToDictionary(x => x.Id);
                c.Friends = ids.Select(kv => { Friend f; if (!keep.TryGetValue(kv.Key, out f)) f = new Friend { Id = kv.Key }; f.FriendSince = kv.Value; return f; }).ToList();
                c.ListAt = LiveNet.Now().ToString("o");
            }
            return null;
        }

        // everyone's status: 100 friends per request. Returns who started a game since the last look (empty the first time - that's the baseline)
        static bool baselined;
        public static string RefreshStatus(string key, out List<FriendStarted> startedNow)
        {
            startedNow = new List<FriendStarted>();
            if (key == null) return "No Steam key yet.";
            List<string> ids; lock (gate) ids = Data.Friends.Select(x => x.Id).ToList();
            if (ids.Count == 0) return null;
            var got = new List<Friend>(); string problem = null;
            foreach (var chunk in ids.Select((x, i) => new { x, i }).GroupBy(x => x.i / 100).Select(g => g.Select(y => y.x).ToList()))
            {
                var a = LiveNet.Fetch(SummariesUrl(key, chunk));
                problem = Problem(a, "status"); if (problem != null) break;
                var l = ParseSummaries(a.Body); if (l == null) { problem = "Steam's answer didn't make sense - Hub tries again later."; break; }
                got.AddRange(l);
            }
            var now = LiveNet.Now();
            lock (gate)
            {
                var c = Data; c.Problem = problem ?? "";
                if (problem != null && got.Count == 0) return problem;
                var by = got.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
                foreach (var f in c.Friends)
                {
                    Friend n; if (!by.TryGetValue(f.Id, out n)) continue;
                    bool was = f.Playing; string wasGame = f.GameId + "|" + f.GameName;
                    f.Name = n.Name; f.Avatar = n.Avatar; f.ProfileUrl = n.ProfileUrl; f.State = n.State; f.Public = n.Public; f.LastOff = n.LastOff;
                    f.GameId = n.GameId; f.GameName = n.GameName; f.Lobby = n.Lobby;
                    if (f.GameId.Length > 0 && f.GameName.Length > 0) c.GameNames[f.GameId] = f.GameName;
                    if (!f.Playing) f.PlayingSince = "";
                    else if (baselined && (!was || wasGame != f.GameId + "|" + f.GameName))
                    {
                        f.PlayingSince = now.ToString("o");
                        startedNow.Add(new FriendStarted { Id = f.Id, Name = f.Name, GameId = f.GameId, GameName = GameName(f.GameId, f.GameName), At = now });
                    }
                }
                c.StatusAt = now.ToString("o");
                baselined = true;
            }
            lock (startedLock) started.AddRange(startedNow);
            return problem;
        }

        // one friend's last two weeks
        public static string RefreshRecent(string key, string id)
        {
            if (key == null || !IsSteamId(id)) return "No Steam key yet.";
            var a = LiveNet.Fetch(RecentUrl(key, id));
            var p = Problem(a, "recent"); if (p != null) return p;
            bool hidden; var l = ParseRecent(a.Body, out hidden);
            if (l == null) return "Steam's answer didn't make sense - Hub tries again later.";
            lock (gate)
            {
                var f = Data.Friends.FirstOrDefault(x => x.Id == id); if (f == null) return null;
                f.Recent = l; f.RecentPrivate = hidden; f.RecentAt = LiveNet.Now().ToString("o");
                foreach (var g in l) if (g.Name.Length > 0) Data.GameNames[g.AppId] = g.Name;
            }
            return null;
        }
        // who to ask about next: playing / online first, never asked first, oldest first; none fresher than 6 hours
        public static string NextRecent()
        {
            var now = LiveNet.Now();
            lock (gate)
                return Data.Friends.Where(f => f.Public && !RecentFresh(f, now, RecentHours * 60))
                    .OrderByDescending(f => f.Playing).ThenByDescending(f => f.Online).ThenBy(f => f.Recent == null ? 0 : 1).ThenBy(f => When(f.RecentAt) ?? DateTime.MinValue)
                    .Select(f => f.Id).FirstOrDefault();
        }
        public static bool RecentFresh(Friend f, DateTime now, int minutes) { var t = When(f.RecentAt); return t != null && (now - t.Value).TotalMinutes < minutes; }

        // ---- reading
        public static DateTime? When(string iso) { DateTime t; return !string.IsNullOrEmpty(iso) && DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.RoundtripKind, out t) ? t : (DateTime?)null; }
        public static List<Friend> All() { lock (gate) return Data.Friends.ToList(); }
        public static Friend Of(string id) { lock (gate) return Data.Friends.FirstOrDefault(x => x.Id == id); }
        public static string GameName(string appid, string fallback)
        {
            if (!string.IsNullOrEmpty(fallback)) return fallback;
            string n; lock (gate) if (!string.IsNullOrEmpty(appid) && Data.GameNames.TryGetValue(appid, out n)) return n;
            return string.IsNullOrEmpty(appid) ? "a game" : "Steam app " + appid;
        }
        public static List<Friend> PlayingNow(string appid) { lock (gate) return Data.Friends.Where(f => f.GameId == appid && appid.Length > 0).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }
        // friends who played it in the last two weeks (most minutes first), with their minutes
        public static List<Tuple<Friend, RecentGame>> PlayedRecently(string appid)
        {
            lock (gate) return Data.Friends.Where(f => f.Recent != null).SelectMany(f => f.Recent.Where(g => g.AppId == appid && g.Min2W > 0).Take(1).Select(g => Tuple.Create(f, g)))
                .OrderByDescending(t => t.Item2.Min2W).ToList();
        }
        public static int PlayingCount() { lock (gate) return Data.Friends.Count(f => f.Playing); }
        public static int Asked() { lock (gate) return Data.Friends.Count(f => f.Recent != null); }

        // ---- the "started playing" notes Hub hasn't shown yet (held while you play)
        static readonly object startedLock = new object(); static readonly List<FriendStarted> started = new List<FriendStarted>();
        // the ones still worth telling: picked friends (or everyone), still playing that game, at most 30 minutes old
        public static List<FriendStarted> TakeStarted(Func<string, bool> wanted)
        {
            List<FriendStarted> l; lock (startedLock) { l = started.ToList(); started.Clear(); }
            var now = LiveNet.Now();
            return l.Where(s => wanted(s.Id) && (now - s.At).TotalMinutes <= 30)
                .Where(s => { var f = Of(s.Id); return f != null && f.GameId == s.GameId && GameName(f.GameId, f.GameName) == s.GameName; })
                .GroupBy(s => s.Id).Select(g => g.Last()).ToList();
        }
        public static int Waiting() { lock (startedLock) return started.Count; }

        // ---- the friend's picture, kept in Hub's folder (avatars\<hash>.jpg)
        public static string AvatarFile(Friend f)
        {
            if (f == null || !AvatarOk(f.Avatar)) return null;
            var name = f.Avatar.Substring(f.Avatar.LastIndexOf('/') + 1);
            return Path.Combine(LiveNet.Dir, "avatars", name);
        }
        public static bool FetchAvatar(Friend f)
        {
            var file = AvatarFile(f); if (file == null) return false;
            if (System.IO.File.Exists(file)) return true;
            if (!LiveNet.Allowed("avatars.steamstatic.com")) return false;
            byte[] b; try { b = FriendsNet.GetBytes(f.Avatar); } catch { b = null; }
            if (b == null || b.Length < 4 || !(b[0] == 0xFF && b[1] == 0xD8)) return false;   // a JPEG, or nothing
            if (HubSettings.Frozen) return false;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); System.IO.File.WriteAllBytes(file, b); return true; } catch { return false; }
        }
        // pictures of people who aren't friends any more go after a while (kept: the ones still in use)
        public static void TidyAvatars()
        {
            if (HubSettings.Frozen) return;
            try
            {
                var dir = Path.Combine(LiveNet.Dir, "avatars"); if (!Directory.Exists(dir)) return;
                var keep = new HashSet<string>(All().Select(AvatarFile).Where(x => x != null), StringComparer.OrdinalIgnoreCase);
                foreach (var f in Directory.GetFiles(dir, "*.jpg")) if (!keep.Contains(f) && (DateTime.Now - System.IO.File.GetLastWriteTime(f)).TotalDays > 7) System.IO.File.Delete(f);
            }
            catch { }
        }
    }
}
