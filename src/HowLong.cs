// Hallow Hub v2.34 - how long to beat a game: main story, main + extras, completionist, next to your own playtime.
// Times you type in yourself always work and win. Looking them up on howlongtobeat.com is OFF unless you turn it on in Settings;
// then only the game's name is sent (no account, no ids, no playtime), one game at a time, at most one request every 10 seconds and
// 60 lookups a day, and every answer (found or not) is kept for 30 days in hltb-cache.json. The site has no public API: its search
// address is read from its own page script each time Hub needs it. When that fails (the site changed, or didn't answer) Hub shows no
// site times at all and says so in Settings - it never guesses.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public class HltbTimes
    {
        public double Main, Extra, All;   // minutes; 0 = unknown
        public string From, Name;         // "you" or "howlongtobeat.com"; the name the site matched
        public bool Any { get { return Main > 0 || Extra > 0 || All > 0; } }
    }

    public static class Hltb
    {
        public const string Site = "https://howlongtobeat.com";
        public const int Days = 30, GapSeconds = 10, PerDay = 60;
        // GET (post == null) or POST json -> the answer's text, or null. Tests swap this for a stub - they never go online.
        public static Func<string, string, string> Http = RealHttp;
        public static Func<DateTime> Now = () => DateTime.Now;

        public static string SearchUrl(string name) { return Site + "/?q=" + Uri.EscapeDataString((name ?? "").Trim()); }

        // ---- the cache: normalised name -> times (or "not found"), with when it was asked
        class Entry { public double Main, Extra, All; public string Name, At; public bool None; }
        static Dictionary<string, Entry> cache;
        static string CacheFile { get { return Path.Combine(HubSettings.Dir, "hltb-cache.json"); } }
        static void Load()
        {
            if (cache != null) return;
            cache = new Dictionary<string, Entry>();
            try { if (File.Exists(CacheFile)) cache = new JavaScriptSerializer().Deserialize<Dictionary<string, Entry>>(File.ReadAllText(CacheFile)) ?? new Dictionary<string, Entry>(); } catch { cache = new Dictionary<string, Entry>(); }
        }
        static void SaveCache()
        {
            if (HubSettings.Frozen) return;   // snapshots never write
            try { Directory.CreateDirectory(HubSettings.Dir); var tmp = CacheFile + ".tmp"; File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(cache)); if (File.Exists(CacheFile)) File.Replace(tmp, CacheFile, null); else File.Move(tmp, CacheFile); } catch { }
        }
        public static void ResetForTests() { cache = new Dictionary<string, Entry>(); lastAsk = DateTime.MinValue; asked.Clear(); }
        // what's known about a name (fresh: within 30 days): times, "none" (the site has no match), or nothing (null) - never asks
        public static HltbTimes Cached(string name, out bool known)
        {
            Load(); known = false; Entry e;
            lock (cache) if (!cache.TryGetValue(Library.Norm(name), out e)) return null;
            DateTime at; if (!DateTime.TryParse(e.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out at) || (Now() - at).TotalDays > Days) return null;
            known = true;
            return e.None ? null : new HltbTimes { Main = e.Main, Extra = e.Extra, All = e.All, Name = e.Name, From = "howlongtobeat.com" };
        }

        // ---- the rate limit: one request every 10 seconds, 60 lookups a day
        static DateTime lastAsk = DateTime.MinValue; static readonly List<DateTime> asked = new List<DateTime>();
        public static string Wait()
        {
            var now = Now(); asked.RemoveAll(t => (now - t).TotalHours >= 24);
            if (asked.Count >= PerDay) return "Hub has looked up " + PerDay + " games today - more tomorrow.";
            if ((now - lastAsk).TotalSeconds < GapSeconds) return "wait";
            return null;
        }

        // look one game up (call off the window's thread). problem = why it didn't work (null = it did, even when there's no match)
        static readonly object gate = new object();
        public static Action<int> Sleep = ms => System.Threading.Thread.Sleep(ms);
        public static HltbTimes Lookup(string name, out string problem)
        {
            lock (gate) return LookupOne(name, out problem);   // one at a time - a second game waits its turn
        }
        static HltbTimes LookupOne(string name, out string problem)
        {
            problem = null; Load();
            var n = (name ?? "").Trim(); if (n.Length == 0) return null;
            bool known; var hit = Cached(n, out known); if (known) return hit;
            string w; int waited = 0;
            while ((w = Wait()) == "wait" && waited < 60000) { Sleep(500); waited += 500; }   // at most one request every 10 seconds
            if (w != null) { problem = w == "wait" ? null : w; return null; }
            lastAsk = Now(); asked.Add(lastAsk);
            string api;
            try { api = FindSearch(); } catch { api = null; }
            if (api == null) { problem = "HowLongToBeat's search couldn't be found - the site has changed or didn't answer. Times you enter yourself still work."; return null; }
            string body;
            try { body = Http(Site + api, Query(n)); } catch { body = null; }
            if (body == null) { searchPath = null; problem = "HowLongToBeat didn't answer the search - the site has changed or is down. Times you enter yourself still work."; return null; }
            HltbTimes t; if (!ParseSearch(body, n, out t)) { searchPath = null; problem = "HowLongToBeat answered in a way Hub doesn't understand - the site has changed. Times you enter yourself still work."; return null; }
            lock (cache) cache[Library.Norm(n)] = t == null ? new Entry { None = true, At = Now().ToString("o") } : new Entry { Main = t.Main, Extra = t.Extra, All = t.All, Name = t.Name, At = Now().ToString("o") };
            SaveCache();
            return t;
        }

        // the search address, from the site's own page script ("/api/<word>/" plus a key that changes now and then); kept until it fails
        static string searchPath;
        public static string FindSearch()
        {
            if (searchPath != null) return searchPath;
            var home = Http(Site + "/", null); if (home == null) return null;
            foreach (Match m in Regex.Matches(home, "src=\"(/_next/static/chunks/pages/_app-[^\"]+\\.js)\""))
            {
                var js = Http(Site + m.Groups[1].Value, null); if (js == null) continue;
                var p = SearchPathIn(js); if (p != null) return searchPath = p;
            }
            return null;
        }
        public static string SearchPathIn(string js)
        {
            var m = Regex.Match(js ?? "", "fetch\\(\\s*\"(/api/[a-z]+/)\"((?:\\s*\\.concat\\(\\s*\"[A-Za-z0-9]+\"\\s*\\))+)");
            if (m.Success) return m.Groups[1].Value + string.Concat(Regex.Matches(m.Groups[2].Value, "\"([A-Za-z0-9]+)\"").Cast<Match>().Select(x => x.Groups[1].Value));
            m = Regex.Match(js ?? "", "fetch\\(\\s*\"(/api/[a-z]+/)\"\\s*\\+\\s*\"([A-Za-z0-9]+)\"");
            return m.Success ? m.Groups[1].Value + m.Groups[2].Value : null;
        }
        // the search the site's own page sends - the name split into words is the only thing in it that's about you
        public static string Query(string name)
        {
            var words = Regex.Split(name.Trim(), "\\s+").Where(x => x.Length > 0).ToList();
            var q = new Dictionary<string, object> {
                { "searchType", "games" }, { "searchTerms", words }, { "searchPage", 1 }, { "size", 20 },
                { "searchOptions", new Dictionary<string, object> {
                    { "games", new Dictionary<string, object> { { "userId", 0 }, { "platform", "" }, { "sortCategory", "popular" }, { "rangeCategory", "main" },
                        { "rangeTime", new Dictionary<string, object> { { "min", null }, { "max", null } } },
                        { "gameplay", new Dictionary<string, object> { { "perspective", "" }, { "flow", "" }, { "genre", "" }, { "difficulty", "" } } },
                        { "rangeYear", new Dictionary<string, object> { { "min", "" }, { "max", "" } } }, { "modifier", "" } } },
                    { "users", new Dictionary<string, object> { { "sortCategory", "postcount" } } }, { "lists", new Dictionary<string, object> { { "sortCategory", "follows" } } },
                    { "filter", "" }, { "sort", 0 }, { "randomizer", 0 } } },
                { "useCache", true } };
            return new JavaScriptSerializer().Serialize(q);
        }
        // the answer: {"data":[{"game_name":..,"comp_main":seconds,"comp_plus":..,"comp_100":..}]} -> the same name, else the closest
        // one (all its words in the name); false = not that shape at all
        public static bool ParseSearch(string json, string name, out HltbTimes t)
        {
            t = null;
            Dictionary<string, object> root;
            try { root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); } catch { return false; }
            object d; if (root == null || !root.TryGetValue("data", out d) || !(d is System.Collections.ArrayList)) return false;
            var want = Library.Norm(name); Dictionary<string, object> best = null;
            var rows = ((System.Collections.ArrayList)d).OfType<Dictionary<string, object>>().ToList();
            best = rows.FirstOrDefault(r => Library.Norm(S(r, "game_name")) == want) ?? rows.FirstOrDefault(r => Library.Norm(S(r, "game_alias")) == want)
                ?? rows.FirstOrDefault(r => { var n = Library.Norm(S(r, "game_name")); return n.Length > 2 && (want.StartsWith(n) || n.StartsWith(want)); });
            if (best == null) return true;   // understood, no match
            Func<string, double> min = k => { double v; return double.TryParse(S(best, k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v > 0 ? Math.Round(v / 60.0) : 0; };
            t = new HltbTimes { Main = min("comp_main"), Extra = min("comp_plus"), All = min("comp_100"), Name = S(best, "game_name"), From = "howlongtobeat.com" };
            if (!t.Any) t = null;
            return true;
        }
        static string S(Dictionary<string, object> r, string k) { object o; return r.TryGetValue(k, out o) && o != null ? Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture) : ""; }

        static string RealHttp(string url, string post)
        {
            if (Snap.On || TestLibrary.On) return null;   // tests and snapshots never go online
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";
                    wc.Headers[HttpRequestHeader.Referer] = Site + "/";
                    if (post == null) return wc.DownloadString(url);
                    wc.Headers[HttpRequestHeader.ContentType] = "application/json";
                    wc.Headers["Origin"] = Site;
                    return wc.UploadString(url, "POST", post);
                }
            }
            catch { return null; }
        }

        // ---- your playtime against the times: where you are, in words
        public static string Where(double played, HltbTimes t)
        {
            if (t == null || !t.Any) return null;
            if (played < 1) return "Not started yet" + (t.Main > 0 ? " - the main story takes about " + Hours(t.Main) : "");
            if (t.Main > 0 && played < t.Main) return "You're about " + Pct(played, t.Main) + "% through the main story";
            if (t.Extra > 0 && played < t.Extra) return "Past the main story - about " + Pct(played, t.Extra) + "% of main + extras";
            if (t.All > 0 && played < t.All) return "About " + Pct(played, t.All) + "% of the way to completionist";
            return "You've played longer than a " + (t.All > 0 ? "completionist" : t.Extra > 0 ? "main + extras" : "main story") + " run";
        }
        static int Pct(double a, double b) { return (int)Math.Max(1, Math.Min(99, Math.Round(a * 100 / b))); }
        public static string Hours(double minutes)
        {
            if (minutes <= 0) return "-";
            var h = minutes / 60.0;
            return h < 1 ? Math.Round(minutes) + " min" : (Math.Round(h * 2) / 2).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " h";
        }
        // "12", "12.5", "12h", "12h 30m", "90m", "1:30" -> minutes (0 = empty, -1 = not a time)
        public static double ParseHours(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant(); if (s.Length == 0) return 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture; double v;
            var hm = Regex.Match(s, "^(\\d+)\\s*:\\s*(\\d{1,2})$"); if (hm.Success) return int.Parse(hm.Groups[1].Value) * 60 + int.Parse(hm.Groups[2].Value);
            var m = Regex.Match(s, "^(?:(\\d+(?:[.,]\\d+)?)\\s*h(?:ours?|rs?)?)?\\s*(?:(\\d+)\\s*m(?:in(?:utes?|s)?)?)?$");
            if (m.Success && (m.Groups[1].Success || m.Groups[2].Success))
                return (m.Groups[1].Success ? double.Parse(m.Groups[1].Value.Replace(',', '.'), inv) * 60 : 0) + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0);
            if (double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, inv, out v) && v >= 0 && v < 100000) return Math.Round(v * 60);
            return -1;
        }
    }
}
