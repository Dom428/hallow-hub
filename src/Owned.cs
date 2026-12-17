// v2.40: your whole Steam library - the games you own but haven't installed, from Steam's Web API with your own key (the same one
// Friends uses, kept by SteamKey). What Hub asks, and how often:
//   - IPlayerService/GetOwnedGames (your games, with names and Steam's playtime): when the key is saved, then every 12 hours, or Refresh
//   - pictures for a game that isn't installed: Steam's own library art on this PC first (appcache\librarycache\<appid>, Steam keeps it
//     for many owned games), else the cover, banner and logo from Steam's public image server (shared.steamstatic.com - only
//     store_item_assets/steam/apps/<digits>/<one of four names>), one picture per step, kept in Hub's folder; a missing one is
//     remembered for a week (a .none file) so it isn't asked again and again
// Installing is Steam's: Install opens steam://install/<appid> and Steam asks where. Once it's installed Hub finds it like any other.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public class OwnedGame { public string AppId = "", Name = ""; public double Minutes, TwoWeeks; public long Last; }
    public class OwnedCache { public string SteamId = "", At = "", Problem = ""; public List<OwnedGame> Games = new List<OwnedGame>(); }

    public static class OwnedNet
    {
        public static Func<string, byte[]> GetBytes = RealBytes;
        public const int MaxBytes = 3 * 1024 * 1024;
        static byte[] RealBytes(string url)
        {
            if (!Owned.ArtUrlOk(url)) return null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(url); req.Timeout = 10000; req.ReadWriteTimeout = 15000; req.AllowAutoRedirect = false; req.UserAgent = "HallowHub/" + Program.Version;
                using (var r = (HttpWebResponse)req.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream())
                {
                    if ((int)r.StatusCode != 200 || r.ContentLength > MaxBytes) return null;
                    var buf = new byte[65536]; int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) { m.Write(buf, 0, n); if (m.Length > MaxBytes) return null; }
                    return m.ToArray();
                }
            }
            catch (WebException wx) { var hr = wx.Response as HttpWebResponse; if (hr != null && (int)hr.StatusCode == 404) return new byte[0]; return null; }   // empty: Steam has no such picture
            catch { return null; }
        }
    }

    public static class Owned
    {
        public const string File = "owned.json";
        public const int RefreshHours = 12, MaxGames = 20000, NoneDays = 7;
        public const string ArtHost = "shared.steamstatic.com";
        static readonly object gate = new object();
        static OwnedCache cache;
        public static OwnedCache Data { get { lock (gate) { if (cache == null) cache = LiveNet.Load<OwnedCache>(File) ?? new OwnedCache(); return cache; } } }
        public static void ResetForTests() { lock (gate) cache = new OwnedCache(); }
        public static void SaveNow() { var c = Data; lock (gate) LiveNet.Save(File, c); }
        public static void Forget() { lock (gate) cache = new OwnedCache(); if (!HubSettings.Frozen) try { var f = Path.Combine(LiveNet.Dir, File); if (System.IO.File.Exists(f)) System.IO.File.Delete(f); } catch { } }

        public static string Url(string key, string me)
        {
            return "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=" + key + "&steamid=" + me + "&include_appinfo=1&include_played_free_games=1&format=json";
        }
        static string CleanText(string s, int max)
        {
            s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Replace("®", "").Replace("™", "").Trim();
            return s.Length > max ? s.Substring(0, max).Trim() : s;
        }
        // Steam's answer: {"response":{"game_count":N,"games":[{"appid":..,"name":..,"playtime_forever":..,"playtime_2weeks":..,"rtime_last_played":..}]}}
        // {"response":{}} - no games list: your game details are private (or the account has none). null: not an answer at all
        public static List<OwnedGame> Parse(string json, out bool hidden)
        {
            hidden = false;
            try
            {
                var root = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(json ?? "");
                object r; if (root == null || !root.TryGetValue("response", out r)) return null;
                var resp = r as Dictionary<string, object>; if (resp == null) return null;
                object gs; if (!resp.TryGetValue("games", out gs)) { hidden = true; return new List<OwnedGame>(); }
                var list = new List<OwnedGame>(); var seen = new HashSet<string>();
                var arr = gs as System.Collections.ArrayList; if (arr == null) return null;
                foreach (var o in arr)
                {
                    var d = o as Dictionary<string, object>; if (d == null) continue;
                    object raw; d.TryGetValue("appid", out raw);
                    if (!(raw is int || raw is long || raw is decimal || raw is double)) continue;   // a number, nothing else
                    var n = Family.Num(d, "appid"); if (n < 1 || n > 4294967295d || n != Math.Floor(n)) continue;
                    var id = ((long)n).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!LiveNet.IsAppId(id) || !seen.Add(id)) continue;
                    var name = CleanText(Family.Str(d, "name"), 120); if (name.Length == 0) continue;
                    list.Add(new OwnedGame { AppId = id, Name = name, Minutes = Math.Max(0, Family.Num(d, "playtime_forever")), TwoWeeks = Math.Max(0, Family.Num(d, "playtime_2weeks")), Last = (long)Math.Max(0, Family.Num(d, "rtime_last_played")) });
                    if (list.Count >= MaxGames) break;
                }
                return list;
            }
            catch { return null; }
        }
        static string Problem(HttpAnswer a)
        {
            if (a == null) return "Steam asked Hub to slow down - it asks again later.";
            if (a.Code == 200) return null;
            if (a.Code == 401 || a.Code == 403) return "Steam didn't accept the key. Check it on Steam's key page and paste it again.";
            if (a.Code == 0) return "Couldn't reach Steam - Hub tries again later.";
            return "Steam answered " + a.Code + " - Hub tries again later.";
        }
        public const string HiddenProblem = "Steam didn't share your games. In Steam, open your profile > Edit Profile > Privacy Settings and set Game details to Public (Hub tries again in 12 hours, or press Refresh).";
        // your games now: null when it worked, else what went wrong (the last good list is kept)
        public static string Refresh(string key, string me)
        {
            if (key == null) return "No Steam key yet.";
            if (!Friends.IsSteamId(me)) return "Hub doesn't know your Steam account - sign in to Steam on this PC, or type your profile link in Settings > Sales.";
            var a = LiveNet.Fetch(Url(key, me));
            var p = Problem(a); bool hidden = false;
            var list = p == null ? Parse(a.Body, out hidden) : null;
            if (p == null && list == null) p = "Steam's answer didn't make sense - Hub tries again later.";
            if (p == null && hidden) p = HiddenProblem;
            lock (gate)
            {
                var c = Data;
                if (c.SteamId != me) { c.Games.Clear(); c.SteamId = me; }
                c.Problem = p ?? ""; c.At = LiveNet.Now().ToString("o");
                if (p == null) c.Games = list;
            }
            return p;
        }
        public static DateTime? At()
        {
            DateTime t; return DateTime.TryParse(Data.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out t) ? t : (DateTime?)null;
        }
        public static bool Due(DateTime now) { var a = At(); return a == null || (now - a.Value).TotalHours >= RefreshHours || a.Value > now.AddMinutes(5); }
        public static List<OwnedGame> Of(string me) { lock (gate) { var c = Data; return c.SteamId == me ? c.Games.ToList() : new List<OwnedGame>(); } }

        // ---- pictures
        static readonly string[] ArtNames = { "library_600x900.jpg", "library_hero.jpg", "logo.png", "header.jpg" };
        public static string ArtUrl(string appid, string name) { return "https://" + ArtHost + "/store_item_assets/steam/apps/" + appid + "/" + name; }
        public static bool ArtUrlOk(string url)
        {
            return url != null && Regex.IsMatch(url, "^https://shared\\.steamstatic\\.com/store_item_assets/steam/apps/[0-9]{1,10}/(library_600x900\\.jpg|library_hero\\.jpg|logo\\.png|header\\.jpg)$");
        }
        public static string ArtDir(string appid) { return LiveNet.IsAppId(appid) ? Path.Combine(LiveNet.Dir, "owned-art", appid) : null; }
        // Steam's own pictures on this PC (it keeps library art for many games you own), then the ones Hub fetched
        public static void FillArt(Game g, string appid)
        {
            Func<string, string> pick = n => null;
            try
            {
                var steam = Library.SteamPath(); var cache = steam == null ? null : Path.Combine(steam, @"appcache\librarycache", appid);
                if (cache != null && Directory.Exists(cache))
                {
                    var files = Directory.GetFiles(cache, "*", SearchOption.AllDirectories);
                    pick = n => files.FirstOrDefault(f => string.Equals(Path.GetFileName(f), n, StringComparison.OrdinalIgnoreCase));
                }
            }
            catch { }
            var dir = ArtDir(appid);
            Func<string, string> got = n => { var f = dir == null ? null : Path.Combine(dir, n); return f != null && System.IO.File.Exists(f) ? f : null; };
            g.Cover = pick("library_600x900.jpg") ?? pick("library_capsule.jpg") ?? got("library_600x900.jpg");
            g.Hero = pick("library_hero.jpg") ?? got("library_hero.jpg");
            g.Logo = pick("logo.png") ?? got("logo.png");
            g.Header = pick("library_header.jpg") ?? pick("header.jpg") ?? got("header.jpg");
        }
        static bool Missing(string dir, string name)
        {
            var none = Path.Combine(dir, name + ".none");
            try { return System.IO.File.Exists(none) && (DateTime.Now - System.IO.File.GetLastWriteTime(none)).TotalDays < NoneDays; } catch { return false; }
        }
        // the next picture worth asking for: a cover first (the grid), then - for the game you opened - its banner and logo
        public static Tuple<string, string> NextArt(Game g, bool page)
        {
            var appid = g.Id.StartsWith("steam:") ? g.Id.Substring(6) : null; var dir = ArtDir(appid); if (dir == null) return null;
            var want = new List<string>();
            if (g.Cover == null) { want.Add("library_600x900.jpg"); if (g.Header == null) want.Add("header.jpg"); }
            if (page) { if (g.Hero == null) want.Add("library_hero.jpg"); if (g.Logo == null) want.Add("logo.png"); if (g.Header == null && !want.Contains("header.jpg")) want.Add("header.jpg"); }
            foreach (var n in want) if (!System.IO.File.Exists(Path.Combine(dir, n)) && !Missing(dir, n)) return Tuple.Create(appid, n);
            return null;
        }
        // one picture: true when Hub has it now (a JPEG or PNG, under 3 MB); a picture Steam doesn't have is remembered for a week
        public static bool FetchArt(string appid, string name)
        {
            var dir = ArtDir(appid); if (dir == null || !ArtNames.Contains(name)) return false;
            if (!LiveNet.Allowed(ArtHost)) return false;
            byte[] b; try { b = OwnedNet.GetBytes(ArtUrl(appid, name)); } catch { b = null; }
            if (b == null) return false;
            if (HubSettings.Frozen) return false;
            try
            {
                Directory.CreateDirectory(dir);
                bool jpeg = b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8, png = b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
                if (b.Length == 0 || !(name.EndsWith(".png") ? png : jpeg)) { System.IO.File.WriteAllText(Path.Combine(dir, name + ".none"), ""); return false; }
                var tmp = Path.Combine(dir, name + ".tmp"); System.IO.File.WriteAllBytes(tmp, b);
                if (System.IO.File.Exists(Path.Combine(dir, name))) System.IO.File.Delete(Path.Combine(dir, name));
                System.IO.File.Move(tmp, Path.Combine(dir, name)); return true;
            }
            catch { return false; }
        }
        // pictures of games you've installed since (Steam's own art is used then) or don't own any more go after a while
        public static void TidyArt(HashSet<string> keepAppIds)
        {
            if (HubSettings.Frozen) return;
            try
            {
                var root = Path.Combine(LiveNet.Dir, "owned-art"); if (!Directory.Exists(root)) return;
                foreach (var d in Directory.GetDirectories(root))
                    if (!keepAppIds.Contains(Path.GetFileName(d)) && (DateTime.Now - Directory.GetLastWriteTime(d)).TotalDays > 7) Directory.Delete(d, true);
            }
            catch { }
        }
    }
}
