// Hallow Hub v2.38 - live game info from public, keyless sources: how many people play a Steam game right now (and a 30-day trend
// from the samples Hub records itself while it's open), its Steam review score (overall and the last 30 days), whether the
// game's online service reports a problem (only services that publish a machine-readable status page), and which anti-cheat it
// ships (read from the names of the files in its folder - nothing is opened, started or changed).
// Every request is HTTPS with a 10-second timeout, off the window's thread, and sends only a Steam app id (or nothing at all);
// a 429 / 503 answer backs that site off (5 minutes, doubling up to 2 hours). Offline: the last known values stay, marked by age.
// Tests swap LiveNet.Get for canned answers - they never go online.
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
    public class HttpAnswer { public int Code; public string Body = ""; public string Location; }   // Code 0 = no answer (offline, timeout)

    public static class LiveNet
    {
        public static Func<string, HttpAnswer> Get = RealGet;
        public static Func<DateTime> Now = () => DateTime.Now;
        public static readonly List<string> Asked = new List<string>();   // every address asked this run (tests read it; capped)

        static HttpAnswer RealGet(string url)
        {
            var a = new HttpAnswer();
            if (!url.StartsWith("https://", StringComparison.Ordinal)) { a.Code = -1; return a; }   // HTTPS only
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 10000; req.ReadWriteTimeout = 10000; req.AllowAutoRedirect = false; req.UserAgent = "HallowHub/" + Program.Version;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var r = (HttpWebResponse)req.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                { a.Code = (int)r.StatusCode; a.Location = r.Headers["Location"]; a.Body = s.ReadToEnd(); }
            }
            catch (WebException we)
            {
                var r = we.Response as HttpWebResponse;
                if (r != null) { a.Code = (int)r.StatusCode; a.Location = r.Headers["Location"]; r.Close(); }
            }
            catch { }
            return a;
        }

        // ---- backing off a site that said "too many requests" (429) or "busy" (503)
        static readonly Dictionary<string, DateTime> until = new Dictionary<string, DateTime>();
        static readonly Dictionary<string, int> strikes = new Dictionary<string, int>();
        public static string Host(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host.ToLowerInvariant() : ""; }
        public static bool Allowed(string host) { lock (until) { DateTime t; return !until.TryGetValue(host, out t) || Now() >= t; } }
        public static DateTime? BackedOffUntil(string host) { lock (until) { DateTime t; return until.TryGetValue(host, out t) && Now() < t ? t : (DateTime?)null; } }
        public static void ResetForTests() { lock (until) { until.Clear(); strikes.Clear(); } lock (Asked) Asked.Clear(); }

        // one GET with the rules above; null = not asked (backed off) - the caller keeps what it had
        public static HttpAnswer Fetch(string url)
        {
            var host = Host(url);
            if (!Allowed(host)) return null;
            lock (Asked) { if (Asked.Count > 500) Asked.RemoveAt(0); Asked.Add(SteamKey.Redact(url)); }   // v2.39: never the Steam key
            HttpAnswer a; try { a = Get(url) ?? new HttpAnswer(); } catch { a = new HttpAnswer(); }
            lock (until)
            {
                if (a.Code == 429 || a.Code == 503)
                {
                    int n; strikes.TryGetValue(host, out n); n = Math.Min(n + 1, 6); strikes[host] = n;
                    until[host] = Now().AddMinutes(Math.Min(120, 5 * Math.Pow(2, n - 1)));
                }
                else if (a.Code == 200) strikes.Remove(host);
            }
            return a;
        }

        public static Dictionary<string, object> Json(string body)
        {
            try { return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(body ?? ""); } catch { return null; }
        }
        public static bool IsAppId(string id) { return id != null && Regex.IsMatch(id, "^[0-9]{1,10}$"); }

        // a small JSON file in Hub's folder (the test folder in tests); snapshots never write
        public static string Dir { get { var t = Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST"); return string.IsNullOrEmpty(t) ? HubSettings.Dir : Path.Combine(t, "HallowHub"); } }
        public static T Load<T>(string file) where T : class
        {
            try { var f = Path.Combine(Dir, file); if (File.Exists(f)) return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.Deserialize<T>(File.ReadAllText(f, Encoding.UTF8)); } catch { }
            return null;
        }
        public static void Save(string file, object o)
        {
            if (HubSettings.Frozen) return;
            try
            {
                Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, file); var tmp = f + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.Serialize(o), new UTF8Encoding(false));
                if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
            }
            catch { }
        }

        public static string Count(long n) { return n.ToString("N0", System.Globalization.CultureInfo.CurrentCulture); }
        // 950, 12.4k, 1.2M - for a small badge
        public static string Short(long n)
        {
            var ci = System.Globalization.CultureInfo.CurrentCulture;
            if (n < 1000) return n.ToString(ci);
            if (n < 100000) return (n / 1000.0).ToString("0.#", ci) + "k";
            if (n < 1000000) return (n / 1000).ToString(ci) + "k";
            return (n / 1000000.0).ToString(n < 10000000 ? "0.#" : "0", ci) + "M";
        }
    }

    // ================================================================ players right now, and the trend Hub records itself
    public static class PlayerCounts
    {
        public const int KeepDays = 30, MaxGames = 400, FreshMinutes = 10;
        public const string File = "players.json";
        public class Entry
        {
            public long Now; public string At = "";                       // the last count and when (ISO)
            public List<string> Days = new List<string>();                 // "yyyy-MM-dd=peak/sum/samples" for the last 30 days (Hub's own samples)
            public List<string> Recent = new List<string>();               // v2.38.1: "unix seconds=count", the last 26 hours (Players2381.cs)
        }
        static Dictionary<string, Entry> cache;
        static void Ensure() { if (cache == null) cache = LiveNet.Load<Dictionary<string, Entry>>(File) ?? new Dictionary<string, Entry>(); }
        public static void ResetForTests() { cache = new Dictionary<string, Entry>(); }
        public static void Reload() { cache = null; }
        public static void SaveNow() { Ensure(); lock (cache) LiveNet.Save(File, cache); }
        public static int Games { get { Ensure(); lock (cache) return cache.Count; } }

        public static string Url(string appid) { return "https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid=" + appid; }
        // {"response":{"player_count":560519,"result":1}} -> 560519; anything else (no such app: result 42, an error page) -> null
        public static long? Parse(string json)
        {
            var d = LiveNet.Json(json); if (d == null) return null;
            object r; if (!d.TryGetValue("response", out r)) return null;
            var rd = r as Dictionary<string, object>; if (rd == null) return null;
            if (Family.Num(rd, "result") != 1 || !rd.ContainsKey("player_count")) return null;
            var n = Family.Num(rd, "player_count"); return n >= 0 ? (long)n : (long?)null;
        }

        public static Entry Of(string appid) { Ensure(); lock (cache) { Entry e; return appid != null && cache.TryGetValue(appid, out e) ? e : null; } }
        public static DateTime? When(Entry e) { DateTime t; return e != null && DateTime.TryParse(e.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out t) ? t : (DateTime?)null; }
        public static bool Fresh(string appid) { var w = When(Of(appid)); return w != null && (LiveNet.Now() - w.Value).TotalMinutes < FreshMinutes; }

        public static void Record(string appid, long count, DateTime when)
        {
            Ensure();
            lock (cache)
            {
                Entry e; if (!cache.TryGetValue(appid, out e)) { e = new Entry(); cache[appid] = e; }
                e.Now = count; e.At = when.ToString("o"); PhonePlayers.Note(e, count, when);   // v2.38.1: the last 26 hours for the phone
                var key = when.ToString("yyyy-MM-dd"); bool found = false;
                for (int i = 0; i < e.Days.Count; i++)
                {
                    long peak, sum; int n; if (!Day(e.Days[i], key, out peak, out sum, out n)) continue;
                    e.Days[i] = key + "=" + Math.Max(peak, count) + "/" + (sum + count) + "/" + (n + 1); found = true; break;
                }
                if (!found) e.Days.Add(key + "=" + count + "/" + count + "/1");
                var cut = when.Date.AddDays(-(KeepDays - 1)).ToString("yyyy-MM-dd");
                e.Days.RemoveAll(x => string.CompareOrdinal(x.Split('=')[0], cut) < 0);
                e.Days.Sort(StringComparer.Ordinal);
                // capped: the games asked about longest ago go first
                if (cache.Count > MaxGames)
                    foreach (var old in cache.OrderBy(kv => kv.Value.At, StringComparer.Ordinal).Take(cache.Count - MaxGames).Select(kv => kv.Key).ToList()) cache.Remove(old);
            }
        }
        static bool Day(string s, string key, out long peak, out long sum, out int n)
        {
            peak = sum = 0; n = 0;
            var p = (s ?? "").Split('='); if (p.Length != 2 || (key != null && p[0] != key)) return false;
            var q = p[1].Split('/'); return q.Length == 3 && long.TryParse(q[0], out peak) && long.TryParse(q[1], out sum) && int.TryParse(q[2], out n);
        }
        // the highest count Hub saw today (null: none today)
        public static long? TodayPeak(string appid)
        {
            var e = Of(appid); if (e == null) return null; var key = LiveNet.Now().ToString("yyyy-MM-dd");
            foreach (var s in e.Days) { long p, sum; int n; if (Day(s, key, out p, out sum, out n)) return p; }
            return null;
        }
        // one point a day for the last 30 days: the day's average of Hub's samples (-1 = no sample that day)
        public static double[] Trend(string appid)
        {
            var r = Enumerable.Repeat(-1.0, KeepDays).ToArray(); var e = Of(appid); if (e == null) return r;
            var today = LiveNet.Now().Date;
            foreach (var s in e.Days)
            {
                long p, sum; int n; if (!Day(s, null, out p, out sum, out n) || n <= 0) continue;
                DateTime d; if (!DateTime.TryParseExact(s.Split('=')[0], "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out d)) continue;
                int i = KeepDays - 1 - (int)(today - d.Date).TotalDays; if (i >= 0 && i < KeepDays) r[i] = sum / (double)n;
            }
            return r;
        }
        public static int DaysWithSamples(string appid) { return Trend(appid).Count(x => x >= 0); }

        // ask Steam once (blocks - call off the window's thread). null = no answer; the cached value stays
        public static long? Fetch(string appid)
        {
            if (!LiveNet.IsAppId(appid)) return null;
            var a = LiveNet.Fetch(Url(appid)); if (a == null || a.Code != 200) return null;
            var n = Parse(a.Body); if (n == null) return null;
            Record(appid, n.Value, LiveNet.Now()); return n;
        }
    }

    // ================================================================ Steam review scores, kept a day
    public class ReviewScore
    {
        public string Desc = ""; public long Pos, Total;          // overall
        public string RecentDesc = ""; public long RecentPos, RecentTotal;   // the last 30 days (0 = not enough to say)
        public string At = "", From = "";                         // when, and "appreviews" or "histogram"
        public bool None;                                         // Steam has no reviews for it (or no such app)
        public int Pct { get { return Total > 0 ? (int)Math.Round(100.0 * Pos / Total) : 0; } }
        public int RecentPct { get { return RecentTotal > 0 ? (int)Math.Round(100.0 * RecentPos / RecentTotal) : 0; } }
    }
    public static class SteamReviews
    {
        public const string File = "reviews.json";
        static Dictionary<string, ReviewScore> cache;
        static void Ensure() { if (cache == null) cache = LiveNet.Load<Dictionary<string, ReviewScore>>(File) ?? new Dictionary<string, ReviewScore>(); }
        public static bool SummaryBroken;   // the review summary address stopped answering with JSON this run: only the review history is asked
        public static void ResetForTests() { cache = new Dictionary<string, ReviewScore>(); SummaryBroken = false; }
        public static string SummaryUrl(string appid) { return "https://store.steampowered.com/appreviews/" + appid + "?json=1&language=all&purchase_type=all&num_per_page=0"; }
        public static string HistoryUrl(string appid) { return "https://store.steampowered.com/appreviewhistogram/" + appid + "?l=english&review_score_preference=0"; }

        // Steam's own words for a share of positive reviews and how many there are
        public static string Words(long pos, long total)
        {
            if (total <= 0) return "No user reviews";
            if (total < 10) return total + (total == 1 ? " user review" : " user reviews");
            double p = 100.0 * pos / total;
            if (p >= 80) return total >= 500 && p >= 95 ? "Overwhelmingly Positive" : total >= 50 ? "Very Positive" : "Positive";
            if (p >= 70) return "Mostly Positive";
            if (p >= 40) return "Mixed";
            if (p >= 20) return "Mostly Negative";
            return total >= 500 ? "Overwhelmingly Negative" : total >= 50 ? "Very Negative" : "Negative";
        }

        public static ReviewScore Of(string appid) { Ensure(); lock (cache) { ReviewScore r; return appid != null && cache.TryGetValue(appid, out r) ? r : null; } }
        public static bool Fresh(string appid) { var r = Of(appid); DateTime t; return r != null && DateTime.TryParse(r.At, null, System.Globalization.DateTimeStyles.RoundtripKind, out t) && (LiveNet.Now() - t).TotalHours < 24; }

        // {"success":1,"query_summary":{"review_score_desc":"Very Positive","total_positive":..,"total_reviews":..}}
        public static bool ParseSummary(string json, ReviewScore into)
        {
            var d = LiveNet.Json(json); if (d == null || Family.Num(d, "success") != 1) return false;
            object q; if (!d.TryGetValue("query_summary", out q)) return false;
            var qs = q as Dictionary<string, object>; if (qs == null || !qs.ContainsKey("total_reviews")) return false;
            into.Pos = (long)Family.Num(qs, "total_positive"); into.Total = (long)Family.Num(qs, "total_reviews");
            into.Desc = Family.Str(qs, "review_score_desc") ?? Words(into.Pos, into.Total);
            if (into.Total <= 0) into.Desc = Words(0, 0);
            return true;
        }
        // the review history: monthly "rollups" since release (overall) and "recent" days (the last 30) - up / down votes
        public static bool ParseHistory(string json, ReviewScore into, bool overallToo)
        {
            var d = LiveNet.Json(json); if (d == null || Family.Num(d, "success") != 1) return false;
            object r; if (!d.TryGetValue("results", out r)) return false;
            var rd = r as Dictionary<string, object>; if (rd == null || !rd.ContainsKey("rollups")) return false;
            Func<string, long[]> sum = k => { long u = 0, dn = 0; foreach (var x in Family.List(rd, k)) { u += (long)Family.Num(x, "recommendations_up"); dn += (long)Family.Num(x, "recommendations_down"); } return new[] { u, dn }; };
            if (overallToo) { var all = sum("rollups"); into.Pos = all[0]; into.Total = all[0] + all[1]; into.Desc = Words(into.Pos, into.Total); }
            var rec = sum("recent"); into.RecentPos = rec[0]; into.RecentTotal = rec[0] + rec[1];
            into.RecentDesc = into.RecentTotal >= 10 ? Words(into.RecentPos, into.RecentTotal) : "";   // Steam shows a recent score from 10 reviews
            if (into.RecentTotal < 10) { into.RecentPos = 0; into.RecentTotal = 0; }
            return true;
        }

        // ask Steam (blocks): the review summary for the overall score, the review history for the last 30 days (and the overall
        // score too when the summary doesn't answer with JSON). null = no answer - the cached score stays.
        public static ReviewScore Fetch(string appid)
        {
            if (!LiveNet.IsAppId(appid)) return null;
            var s = new ReviewScore(); bool overall = false;
            if (!SummaryBroken)
            {
                var a = LiveNet.Fetch(SummaryUrl(appid));
                if (a == null) return null;   // backed off
                if (a.Code == 200 && ParseSummary(a.Body, s)) { overall = true; s.From = "appreviews"; }
                else if (a.Code == 302 || a.Code == 301 || (a.Code == 200 && !a.Body.TrimStart().StartsWith("{"))) SummaryBroken = true;   // sent elsewhere: not asked again this run
            }
            var h = LiveNet.Fetch(HistoryUrl(appid));
            bool hist = h != null && h.Code == 200 && ParseHistory(h.Body, s, !overall);
            if (!overall && !hist) return null;
            if (!overall) s.From = "histogram";
            s.None = s.Total <= 0; s.At = LiveNet.Now().ToString("o");
            Ensure(); lock (cache) { cache[appid] = s; if (cache.Count > 1000) cache.Remove(cache.OrderBy(kv => kv.Value.At, StringComparer.Ordinal).First().Key); LiveNet.Save(File, cache); }
            return s;
        }
    }

    // ================================================================ server status - only services that publish a public, machine-readable status
    public class ServiceState
    {
        public string Service, Name, State = "unknown", Text = "", Page;   // State: ok, minor, major, maintenance, unknown
        public DateTime At;
        public bool Bad { get { return State == "minor" || State == "major" || State == "maintenance"; } }
    }
    public static class ServerStatus
    {
        public const int CacheMinutes = 5;
        public static Func<bool> DiscordInstalled = () =>
        {
            if (TestLibrary.On) return File.Exists(Path.Combine(TestLibrary.Root, "discord-installed.txt"));   // tests decide
            try { return Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord")); } catch { return false; }
        };
        // Riot's own status files (the ones status.riotgames.com reads) need a region: League (na1, euw1...) and VALORANT (na, eu...)
        public static readonly string[][] RiotRegions = {
            new[] { "", "Pick your region", "", "" }, new[] { "na", "North America", "na1", "na" }, new[] { "euw", "Europe West", "euw1", "eu" },
            new[] { "eune", "Europe Nordic & East", "eun1", "eu" }, new[] { "tr", "Turkey", "tr1", "eu" }, new[] { "br", "Brazil", "br1", "br" },
            new[] { "lan", "Latin America North", "la1", "latam" }, new[] { "las", "Latin America South", "la2", "latam" }, new[] { "oce", "Oceania", "oc1", "ap" },
            new[] { "jp", "Japan", "jp1", "ap" }, new[] { "kr", "Korea", "kr", "kr" }, new[] { "sea", "Southeast Asia", "sg2", "ap" } };

        // which service a game's online play depends on (from its store / launcher); null = none Hub can read, with why
        public static string ServiceFor(Game g, string riotRegion, out string why)
        {
            why = null; if (g == null) return null;
            var region = RiotRegions.FirstOrDefault(r => r[0] == (riotRegion ?? ""));
            switch (g.Source)
            {
                case "epic": return "epic";
                case "xbox": return "xbox";
                case "riot":
                    var prod = g.Id.StartsWith("riot:") ? g.Id.Substring(5).ToLowerInvariant() : "";
                    if (prod != "league_of_legends" && prod != "valorant") { why = "Riot publishes a status for League of Legends and VALORANT only."; return null; }
                    if (region == null || region[0] == "") { why = "Pick your Riot region in Settings > Live game info to see Riot's server status."; return null; }
                    return prod == "valorant" ? "riot-val:" + region[3] : "riot-lol:" + region[2];
                case "steam": why = "Steam has no official status page, so Hub doesn't show one (unofficial sites aren't used)."; return null;
                default: why = g.SourceName + " doesn't publish a status page Hub can read."; return null;
            }
        }
        public static string Url(string service)
        {
            if (service == "epic") return "https://status.epicgames.com/api/v2/status.json";
            if (service == "discord") return "https://discordstatus.com/api/v2/status.json";
            if (service == "xbox") return "https://xnotify.xboxlive.com/servicestatusv6/US/en-US";
            if (service != null && service.StartsWith("riot-lol:")) return "https://lol.secure.dyn.riotcdn.net/channels/public/x/status/" + service.Substring(9) + ".json";
            if (service != null && service.StartsWith("riot-val:")) return "https://valorant.secure.dyn.riotcdn.net/channels/public/x/status/" + service.Substring(9) + ".json";
            return null;
        }
        public static string NameOf(string service)
        {
            if (service == "epic") return "Epic Games"; if (service == "discord") return "Discord"; if (service == "xbox") return "Xbox";
            if (service != null && service.StartsWith("riot-lol:")) return "League of Legends";
            if (service != null && service.StartsWith("riot-val:")) return "VALORANT";
            return service ?? "";
        }
        public static string PageOf(string service)
        {
            if (service == "epic") return "https://status.epicgames.com"; if (service == "discord") return "https://discordstatus.com"; if (service == "xbox") return "https://support.xbox.com/xbox-live-status";
            if (service != null && service.StartsWith("riot-")) return "https://status.riotgames.com";
            return null;
        }

        // Statuspage: {"status":{"indicator":"none|minor|major|critical|maintenance","description":"All Systems Operational"}}
        public static ServiceState ParseStatuspage(string json)
        {
            var d = LiveNet.Json(json); if (d == null) return null;
            object s; if (!d.TryGetValue("status", out s)) return null;
            var sd = s as Dictionary<string, object>; if (sd == null) return null;
            var ind = (Family.Str(sd, "indicator") ?? "").ToLowerInvariant(); var desc = Family.Str(sd, "description") ?? "";
            var st = new ServiceState { Text = desc };
            st.State = ind == "none" ? "ok" : ind == "minor" ? "minor" : ind == "major" || ind == "critical" ? "major" : ind == "maintenance" ? "maintenance" : "unknown";
            if (st.State == "unknown") return null;
            return st;
        }
        // Riot: {"maintenances":[{"maintenance_status":"in_progress","titles":[{"locale":"en_US","content":"..."}]}],"incidents":[{"incident_severity":"warning",...}]}
        public static ServiceState ParseRiot(string json)
        {
            var d = LiveNet.Json(json); if (d == null || !d.ContainsKey("incidents") || !d.ContainsKey("maintenances")) return null;
            Func<Dictionary<string, object>, string> title = x =>
            {
                var t = Family.List(x, "titles"); var en = t.FirstOrDefault(y => Family.Str(y, "locale") == "en_US") ?? t.FirstOrDefault();
                return en == null ? "" : Family.Str(en, "content") ?? "";
            };
            var inc = Family.List(d, "incidents"); var mt = Family.List(d, "maintenances").Where(m => (Family.Str(m, "maintenance_status") ?? "") != "complete").ToList();
            var st = new ServiceState();
            var worst = inc.Select(i => (Family.Str(i, "incident_severity") ?? "").ToLowerInvariant()).ToList();
            if (worst.Contains("critical")) st.State = "major";
            else if (worst.Count > 0) st.State = "minor";
            else if (mt.Count > 0) st.State = "maintenance";
            else st.State = "ok";
            var titles = inc.Select(title).Concat(mt.Select(m => title(m))).Where(x => x.Length > 0).Distinct().Take(2).ToList();
            st.Text = st.State == "ok" ? "No known issues" : (st.State == "maintenance" ? "Maintenance" : (inc.Count == 1 ? "1 known issue" : inc.Count + " known issues")) + (titles.Count > 0 ? ": " + string.Join("; ", titles) : "");
            return st;
        }
        // Xbox: <ServiceStatus><Status><Overall><State>None</State>... (None = no known problems)
        public static ServiceState ParseXbox(string xml)
        {
            var m = Regex.Match(xml ?? "", "<Overall>\\s*<State>([^<]*)</State>");
            if (!m.Success) return null;
            var s = m.Groups[1].Value.Trim();
            return s.Equals("None", StringComparison.OrdinalIgnoreCase) ? new ServiceState { State = "ok", Text = "All services up and running" } : new ServiceState { State = "minor", Text = "Some Xbox services are limited (" + s + ")" };
        }

        static readonly Dictionary<string, ServiceState> cache = new Dictionary<string, ServiceState>();
        public static void ResetForTests() { lock (cache) cache.Clear(); }
        public static ServiceState Cached(string service) { lock (cache) { ServiceState s; return service != null && cache.TryGetValue(service, out s) ? s : null; } }
        public static bool Fresh(string service) { var s = Cached(service); return s != null && (LiveNet.Now() - s.At).TotalMinutes < CacheMinutes; }
        // ask (blocks); kept 5 minutes. A service that didn't answer: "unknown" (Hub couldn't check), never "fine"
        public static ServiceState Check(string service)
        {
            if (Fresh(service)) return Cached(service);
            var url = Url(service); if (url == null) return null;
            var a = LiveNet.Fetch(url);
            ServiceState st = null;
            if (a != null && a.Code == 200) st = service == "xbox" ? ParseXbox(a.Body) : service.StartsWith("riot-") ? ParseRiot(a.Body) : ParseStatuspage(a.Body);
            if (st == null) { var old = Cached(service); st = new ServiceState { State = "unknown", Text = a == null ? "Hub is waiting before asking again" : "Couldn't check right now" }; if (old != null && old.State != "unknown" && (LiveNet.Now() - old.At).TotalMinutes < 60) return old; }
            st.Service = service; st.Name = NameOf(service); st.Page = PageOf(service); st.At = LiveNet.Now();
            lock (cache) cache[service] = st;
            return st;
        }
    }

    // ================================================================ anti-cheat a game uses - READ ONLY: the names in its folder, its own Steam install script, and Steam's store details Hub already has
    public static class AntiCheat
    {
        public class Found { public string Name, Evidence; public bool Kernel; }
        // name, kernel-level, and the file / folder names (lower case; * = anything) that give it away
        static readonly object[][] Rules = {
            new object[] { "Easy Anti-Cheat", true, new[] { "easyanticheat", "easyanticheat_*", "easyanticheat*.exe", "easyanticheat*.sys", "easyanticheat*.dll", "start_protected_game.exe", "easyanticheat_eos*" } },
            new object[] { "BattlEye", true, new[] { "battleye", "beservice*.exe", "beclient*.dll", "bedaisy.sys" } },
            new object[] { "ACE (Anti-Cheat Expert)", true, new[] { "anticheatexpert", "ace-base*.sys", "ace-*.sys", "sguard*.exe", "acebase*", "ace-service*.exe", "ace-setup*.exe" } },
            new object[] { "nProtect GameGuard", true, new[] { "gameguard", "gamemon*.des", "gameguard.des", "npgamemon*", "npggnt*" } },
            new object[] { "Denuvo Anti-Cheat", true, new[] { "denuvo anti-cheat", "denuvo-anti-cheat*", "denuvoanticheat*" } },
            new object[] { "Ricochet", true, new[] { "randgrid.sys" } },
            new object[] { "EA Javelin", true, new[] { "eaanticheat", "eaanticheat.*", "eaanticheat*.exe" } },
            new object[] { "XIGNCODE3", true, new[] { "xigncode", "xigncode3", "x3.xem" } },
            new object[] { "EQU8", true, new[] { "equ8", "equ8_*" } },
            new object[] { "mhyprot", true, new[] { "mhyprot*.sys" } },
            new object[] { "Elytra", false, new[] { "elytra-setup.exe", "elytra*.exe" } },   // v2.48: Embark's (THE FINALS) - a service, no driver
            new object[] { "PunkBuster", false, new[] { "pnkbstra.exe", "pnkbstrb.exe", "pbsvc*.exe" } },
        };
        // v2.48: 7 levels, not 3 - Unreal games keep it in Game\Binaries\Win64 (Delta Force: five folders down). Past the third level the
        // folders that only hold art, sound and caches are skipped, and nearer folders always go first, so it stays quick.
        public const int MaxDepth = 7, EveryFolder = 3, MaxEntries = 12000;
        static readonly HashSet<string> Skip = new HashSet<string> { "content", "paks", "movies", "cache", "caches", "logs", "saved", "locales", "localization", "shaders", "shadercache", "sounds", "music", "textures" };
        // what a game's Steam install script calls them (THE FINALS: "Install Denuvo Anti-Cheat" runs a plain AntiCheatInstaller.exe)
        static readonly string[][] Scripted = {
            new[] { "Easy Anti-Cheat", "easyanticheat|easy anti-cheat" }, new[] { "BattlEye", "battleye" }, new[] { "ACE (Anti-Cheat Expert)", "anticheatexpert|anti-cheat expert" }, new[] { "nProtect GameGuard", "gameguard|nprotect" },
            new[] { "Denuvo Anti-Cheat", "denuvoanticheat|denuvo anti-cheat" }, new[] { "EA Javelin", "eaanticheat|ea anticheat" }, new[] { "XIGNCODE3", "xigncode" }, new[] { "EQU8", "equ8" }, new[] { "Elytra", "elytra" }, new[] { "PunkBuster", "punkbuster|pnkbstr" } };
        static bool IsKernel(string name) { var r = Rules.FirstOrDefault(x => (string)x[0] == name); return r != null && (bool)r[1]; }

        static bool Like(string name, string pattern)
        {
            if (!pattern.Contains("*")) return name == pattern;
            return Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$");
        }
        // walks the folder's names (links not followed), and reads the game's own Steam install script; nothing is started or changed
        public static List<Found> Detect(string dir)
        {
            var found = new List<Found>();
            if (string.IsNullOrEmpty(dir)) return found;
            var queue = new Queue<Tuple<string, int>>(); int seen = 0;
            try { if (!Directory.Exists(dir)) return found; } catch { return found; }
            queue.Enqueue(Tuple.Create(dir, 0));
            while (queue.Count > 0 && seen < MaxEntries)
            {
                var cur = queue.Dequeue();
                IEnumerable<string> entries; try { entries = Directory.EnumerateFileSystemEntries(cur.Item1); } catch { continue; }
                try
                {
                    foreach (var e in entries)
                    {
                        if (++seen > MaxEntries) break;
                        var name = Path.GetFileName(e).ToLowerInvariant(); bool isDir = false;
                        try { var at = File.GetAttributes(e); isDir = (at & FileAttributes.Directory) != 0; if ((at & FileAttributes.ReparsePoint) != 0) isDir = false; } catch { }
                        if (!isDir && cur.Item2 == 0 && name.EndsWith(".vdf")) FromScript(e, found);
                        foreach (var r in Rules)
                        {
                            var n = (string)r[0]; if (found.Any(f => f.Name == n)) continue;
                            if (((string[])r[2]).Any(p => Like(name, p))) found.Add(new Found { Name = n, Kernel = (bool)r[1], Evidence = e.Substring(dir.TrimEnd('\\').Length).TrimStart('\\') });
                        }
                        if (isDir && cur.Item2 + 1 < MaxDepth && (cur.Item2 + 1 < EveryFolder || !Skip.Contains(name))) queue.Enqueue(Tuple.Create(e, cur.Item2 + 1));
                    }
                }
                catch { }
            }
            return found;
        }
        static void FromScript(string file, List<Found> found)
        {
            try
            {
                if (new FileInfo(file).Length > 256 * 1024) return;
                var t = File.ReadAllText(file); if (t.IndexOf("InstallScript", StringComparison.OrdinalIgnoreCase) < 0) return;
                foreach (var s in Scripted) if (!found.Any(f => f.Name == s[0]) && Regex.IsMatch(t, s[1], RegexOptions.IgnoreCase)) found.Add(new Found { Name = s[0], Kernel = IsKernel(s[0]), Evidence = "the game's Steam install script (" + Path.GetFileName(file) + ")" });
            }
            catch { }
        }
        // Riot's games need Vanguard (it lives in Program Files, not the game's folder) - known from the game, not guessed from files
        public static List<Found> For(Game g)
        {
            var l = new List<Found>(); if (g == null) return l;
            foreach (var c in new[] { g }.Concat(g.Alts))
            {
                if (c.Id == "riot:valorant" || c.Id == "riot:league_of_legends") { if (!l.Any(f => f.Name == "Riot Vanguard")) l.Add(new Found { Name = "Riot Vanguard", Kernel = true, Evidence = "Riot requires it for this game" }); continue; }
                // v2.48: built into the game or Steam, so there is no file to find
                if ((c.Id == "steam:2357570" || c.Id == "bnet:Overwatch") && !l.Any(f => f.Name == "Blizzard's own")) l.Add(new Found { Name = "Blizzard's own", Evidence = "built into Overwatch, not a separate file" });
                if ((c.Id ?? "").StartsWith("steam:") && !l.Any(f => f.Name == "VAC (Valve Anti-Cheat)") && SteamMeta.HasVac(c.Id.Substring(6))) l.Add(new Found { Name = "VAC (Valve Anti-Cheat)", Evidence = "Steam's store page says \"Valve Anti-Cheat enabled\"; it's part of Steam, not a file in the game's folder" });
                foreach (var f in Detect(c.InstallDir)) if (!l.Any(x => x.Name == f.Name)) l.Add(f);
            }
            return l;
        }
        // process names that belong to an anti-cheat (never touched - not even a priority change)
        public static bool IsAntiCheatExe(string name)
        {
            var n = (name ?? "").ToLowerInvariant(); if (!n.EndsWith(".exe")) n += ".exe";
            return Rules.Any(r => ((string[])r[2]).Any(p => p.EndsWith(".exe") && Like(n, p))) || n.StartsWith("easyanticheat") || n.StartsWith("beservice") || n.StartsWith("eaanticheat") || n.StartsWith("start_protected_game") || n.StartsWith("vgc") || n.StartsWith("sguard");
        }
        public static string Line(List<Found> l)
        {
            if (l == null || l.Count == 0) return "None found";
            return string.Join(", ", l.Select(f => f.Name + (f.Kernel ? " (kernel-level)" : "")));
        }
    }
}
