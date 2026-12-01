// Hallow Hub v2.34 - Steam achievements, read only from the files Steam itself keeps on this PC (no Web API key, no account, nothing
// online): Steam\appcache\stats\UserGameStatsSchema_<appid>.bin (names, descriptions, icons, hidden) and
// UserGameStats_<accountid>_<appid>.bin (which ones you unlocked, and when) - both in Valve's binary KeyValues format. The account is
// the one Steam is signed in with (or will sign in next), the same one the Steam account menu shows. Icons come from Steam's own
// caches when they're there. Steam only writes these files once a game's achievements were shown in Steam, so when they're
// missing Hub says so instead of guessing. Rarity isn't kept offline, so it isn't shown.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HallowHub
{
    public class Achievement
    {
        public string Key, Name, Desc, Icon, IconGray;   // Key = the game's own name for it; Icon = a file in Steam's cache, or null
        public int Block, Bit; public bool Hidden, Unlocked; public DateTime? When;
    }
    public class AchievementSet
    {
        public string AppId, Problem;   // Problem = what to do when the files aren't there or can't be read (null = read fine)
        public List<Achievement> All = new List<Achievement>();
        public int Total { get { return All.Count; } }
        public int Unlocked { get { return All.Count(a => a.Unlocked); } }
        public double Pct { get { return Total == 0 ? 0 : Unlocked * 100.0 / Total; } }
        public int HiddenLocked { get { return All.Count(a => a.Hidden && !a.Unlocked); } }
        public List<Achievement> Recent(int n) { return All.Where(a => a.Unlocked).OrderByDescending(a => a.When ?? DateTime.MinValue).Take(n).ToList(); }
    }

    public static class SteamAchievements
    {
        public const string OpenOnce = "Open the game's achievements in Steam once - Steam keeps them on this PC after that.";
        public const string NoSchema = "Steam hasn't kept this game's achievements on this PC. If it has some, open the game's achievements in Steam once.";
        // Steam's folder: a test run (--snap, HALLOW_FAMILY_TEST) only ever sees <test folder>\steam, never the real Steam
        public static Func<string> Root = () => TestLibrary.On ? Path.Combine(TestLibrary.Root, "steam") : Library.SteamPath();
        // the Steam account (32-bit account id): signed in now, else the one Steam signs in next, else the one used last
        public static Func<uint?> Account = CurrentAccount;
        public static string Language = "english";
        const ulong Base = 76561197960265728UL;

        static uint? CurrentAccount()
        {
            try
            {
                var list = SteamAccounts.List(); var a = SteamAccounts.Current(list) ?? list.FirstOrDefault();
                ulong id; if (a == null || !ulong.TryParse(a.SteamId64, out id) || id <= Base) return null;
                return (uint)(id - Base);
            }
            catch { return null; }
        }

        // ---- reading, with a cache that's only kept while Steam hasn't rewritten the files
        static readonly Dictionary<string, Tuple<string, AchievementSet>> cache = new Dictionary<string, Tuple<string, AchievementSet>>();
        static readonly Dictionary<string, DateTime> looked = new Dictionary<string, DateTime>();   // the files are checked again after 20 s at most
        public static void Forget() { lock (cache) { cache.Clear(); looked.Clear(); } lock (iconIndex) iconIndex.Clear(); }
        public static AchievementSet For(string appid)
        {
            if (string.IsNullOrEmpty(appid)) return null;
            lock (cache) { DateTime at; Tuple<string, AchievementSet> c; if (looked.TryGetValue(appid, out at) && (DateTime.UtcNow - at).TotalSeconds < 20 && cache.TryGetValue(appid, out c)) return c.Item2; }
            var root = Root(); if (root == null) return null;
            var acc = Account();
            var stats = Path.Combine(root, @"appcache\stats");
            var schema = Path.Combine(stats, "UserGameStatsSchema_" + appid + ".bin");
            var user = acc == null ? null : Path.Combine(stats, "UserGameStats_" + acc.Value + "_" + appid + ".bin");
            string stamp;
            try { stamp = Stamp(schema) + "|" + (user == null ? "-" : Stamp(user)); } catch { stamp = "?"; }
            lock (cache) { Tuple<string, AchievementSet> c; if (cache.TryGetValue(appid, out c) && c.Item1 == stamp) { looked[appid] = DateTime.UtcNow; return c.Item2; } }
            var set = Read(appid, schema, user, root);
            lock (cache) { cache[appid] = Tuple.Create(stamp, set); looked[appid] = DateTime.UtcNow; }
            return set;
        }
        static string Stamp(string f) { return File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks + ":" + new FileInfo(f).Length : "-"; }

        public static AchievementSet Read(string appid, string schemaFile, string userFile, string root)
        {
            var set = new AchievementSet { AppId = appid };
            if (!File.Exists(schemaFile)) { set.Problem = NoSchema; return set; }
            Dictionary<string, object> schema, user = null;
            try { schema = Parse(File.ReadAllBytes(schemaFile)); }
            catch { set.Problem = "Steam's achievement file for this game couldn't be read. " + OpenOnce; return set; }
            if (userFile != null && File.Exists(userFile)) { try { user = Parse(File.ReadAllBytes(userFile)); } catch { user = null; } }
            set.All = FromKv(schema, user);
            foreach (var a in set.All) { a.Icon = IconFile(root, appid, a.Icon); a.IconGray = IconFile(root, appid, a.IconGray); }
            if (set.All.Count > 0 && (userFile == null || !File.Exists(userFile))) set.Problem = OpenOnce;   // the list is known, what you unlocked isn't
            return set;
        }

        // schema + your stats (parsed) -> the achievements, in the game's own order. Each achievement is one bit of a stat block:
        // schema <appid>/stats/<block>/bits/<n>/{name, display/{name, desc, hidden, icon, icon_gray}, bit};
        // stats cache/<block>/{data = the unlocked bits, AchievementTimes/<bit> = unix time}
        public static List<Achievement> FromKv(Dictionary<string, object> schema, Dictionary<string, object> user)
        {
            var list = new List<Achievement>();
            var top = schema.Values.OfType<Dictionary<string, object>>().FirstOrDefault(); if (top == null) return list;
            var stats = Get(top, "stats") as Dictionary<string, object>; if (stats == null) return list;
            var cacheBlock = user == null ? null : (Get(user, "cache") as Dictionary<string, object> ?? user);
            foreach (var kv in stats.OrderBy(k => Num(k.Key)))
            {
                var blk = kv.Value as Dictionary<string, object>; if (blk == null) continue;
                var bits = Get(blk, "bits") as Dictionary<string, object>; if (bits == null) continue;   // a plain stat, not achievements
                int block = (int)Num(Str(Get(blk, "id")) ?? kv.Key);
                var mine = cacheBlock == null ? null : (Get(cacheBlock, block.ToString()) ?? Get(cacheBlock, kv.Key)) as Dictionary<string, object>;
                var dv = mine == null ? null : Get(mine, "data");
                long data = dv is int ? (long)(uint)(int)dv : Num(Str(dv));   // a 32-bit block of bits (bit 31 isn't a sign)
                var times = mine == null ? null : Get(mine, "AchievementTimes") as Dictionary<string, object>;
                foreach (var bk in bits.OrderBy(k => Num(k.Key)))
                {
                    var b = bk.Value as Dictionary<string, object>; if (b == null) continue;
                    int bit = (int)Num(Str(Get(b, "bit")) ?? bk.Key);
                    var disp = Get(b, "display") as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var a = new Achievement { Key = Str(Get(b, "name")) ?? (block + "_" + bit), Block = block, Bit = bit,
                        Name = Text(Get(disp, "name")), Desc = Text(Get(disp, "desc")), Hidden = Num(Str(Get(disp, "hidden"))) != 0,
                        Icon = Str(Get(disp, "icon")), IconGray = Str(Get(disp, "icon_gray")) };
                    if (string.IsNullOrEmpty(a.Name)) a.Name = a.Key;
                    a.Unlocked = bit >= 0 && bit < 64 && ((data >> bit) & 1) != 0;
                    long t = times == null ? 0 : Num(Str(Get(times, bit.ToString())));
                    if (a.Unlocked && t > 0) a.When = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t).ToLocalTime();
                    list.Add(a);
                }
            }
            return list;
        }
        // a display text: a string, or one per language ({english: ..., german: ...})
        static string Text(object o)
        {
            if (o is string) return (string)o;
            var d = o as Dictionary<string, object>; if (d == null) return null;
            return Str(Get(d, Language)) ?? Str(Get(d, "english")) ?? d.Values.OfType<string>().FirstOrDefault(v => !v.StartsWith("#"));
        }
        static object Get(Dictionary<string, object> d, string k) { object o; return d != null && k != null && d.TryGetValue(k, out o) ? o : null; }
        static string Str(object o) { return o == null ? null : o is string ? (string)o : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture); }
        static long Num(string s) { long v; if (long.TryParse(s, out v)) return v; ulong u; return ulong.TryParse(s, out u) ? (long)u : 0; }

        // ---- icons: "<hash>.jpg" in Steam's library cache (the game's folder first), or Steam's older steam\games folder; null = none here
        static readonly Dictionary<string, Dictionary<string, string>> iconIndex = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        static string IconFile(string root, string appid, string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || name.Contains("..")) return null;
            foreach (var dir in new[] { Path.Combine(root, @"appcache\librarycache", appid), Path.Combine(root, @"steam\games") })
            {
                Dictionary<string, string> idx;
                lock (iconIndex)
                    if (!iconIndex.TryGetValue(dir, out idx))
                    {
                        idx = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        try { if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) idx[Path.GetFileName(f)] = f; } catch { }
                        iconIndex[dir] = idx;
                    }
                string hit; if (idx.TryGetValue(name, out hit)) return hit;
            }
            return null;
        }

        // ---- Valve's binary KeyValues: a type byte, a 0-terminated UTF-8 name, then the value; 8 (or 11) ends a block
        public static Dictionary<string, object> Parse(byte[] b) { int i = 0; return Block(b, ref i, 0); }
        static Dictionary<string, object> Block(byte[] b, ref int i, int depth)
        {
            if (depth > 32) throw new FormatException("too deep");
            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (i < b.Length)
            {
                byte t = b[i++];
                if (t == 8 || t == 11) return d;
                var key = CStr(b, ref i);
                switch (t)
                {
                    case 0: d[key] = Block(b, ref i, depth + 1); break;
                    case 1: d[key] = CStr(b, ref i); break;
                    case 2: case 4: case 6: Need(b, i, 4); d[key] = BitConverter.ToInt32(b, i); i += 4; break;
                    case 3: Need(b, i, 4); d[key] = BitConverter.ToSingle(b, i); i += 4; break;
                    case 5: { var st = i; while (i + 1 < b.Length && (b[i] != 0 || b[i + 1] != 0)) i += 2; Need(b, i, 2); d[key] = Encoding.Unicode.GetString(b, st, i - st); i += 2; break; }
                    case 7: Need(b, i, 8); d[key] = BitConverter.ToUInt64(b, i); i += 8; break;
                    case 10: Need(b, i, 8); d[key] = BitConverter.ToInt64(b, i); i += 8; break;
                    default: throw new FormatException("type " + t);
                }
            }
            if (depth > 0) throw new FormatException("cut short");
            return d;
        }
        static void Need(byte[] b, int i, int n) { if (i + n > b.Length) throw new FormatException("cut short"); }
        static string CStr(byte[] b, ref int i)
        {
            int st = i; while (i < b.Length && b[i] != 0) i++;
            if (i >= b.Length) throw new FormatException("cut short");
            var s = Encoding.UTF8.GetString(b, st, i - st); i++; return s;
        }
        // the writer (tests make their own tiny made-up files with it): strings, ints (int / long / uint), nested blocks
        public static byte[] Write(Dictionary<string, object> d)
        {
            var ms = new MemoryStream(); WriteBlock(ms, d); ms.WriteByte(8); return ms.ToArray();
        }
        static void WriteBlock(MemoryStream ms, Dictionary<string, object> d)
        {
            foreach (var kv in d)
            {
                var k = Encoding.UTF8.GetBytes(kv.Key);
                Action name = () => { ms.Write(k, 0, k.Length); ms.WriteByte(0); };
                var sub = kv.Value as Dictionary<string, object>;
                if (sub != null) { ms.WriteByte(0); name(); WriteBlock(ms, sub); ms.WriteByte(8); }
                else if (kv.Value is int) { ms.WriteByte(2); name(); ms.Write(BitConverter.GetBytes((int)kv.Value), 0, 4); }
                else if (kv.Value is uint) { ms.WriteByte(2); name(); ms.Write(BitConverter.GetBytes((uint)kv.Value), 0, 4); }
                else if (kv.Value is long) { ms.WriteByte(10); name(); ms.Write(BitConverter.GetBytes((long)kv.Value), 0, 8); }
                else { ms.WriteByte(1); name(); var v = Encoding.UTF8.GetBytes(Convert.ToString(kv.Value)); ms.Write(v, 0, v.Length); ms.WriteByte(0); }
            }
        }
    }
}
