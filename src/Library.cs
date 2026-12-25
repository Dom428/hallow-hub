// Hallow Hub - finds installed games: Steam, Battle.net, Epic Games, plus games you add yourself (v2.35: itch.io, Amazon Games, Rockstar).
// Only reads launcher files and the registry; artwork comes from Steam's own on-disk cache (nothing is downloaded).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace HallowHub
{
    public static partial class Library
    {
        // Steam tools that aren't games
        static readonly Regex NotAGame = new Regex(@"Redistributable|Steamworks|Proton|SteamVR|Steam Linux Runtime|Wallpaper Engine|Soundtrack|Dedicated Server|\bSDK\b", RegexOptions.IgnoreCase);
        static readonly HashSet<string> NotAGameIds = new HashSet<string> { "228980", "431960", "1070560", "1391110", "1628350", "250820" };

        public static List<Game> Scan(List<Game> custom) { return Scan(custom, null); }
        public static List<Game> Scan(List<Game> custom, List<Emulator> emulators)
        {
            var list = new List<Game>();
            if (TestLibrary.On)   // v2.28: tests and --snap - the made-up library only, never your launchers
            {
                list.AddRange(TestLibrary.Games());
                foreach (var c in custom) if (c != null && !string.IsNullOrEmpty(c.Launch)) { c.IconExe = c.Launch; c.Alts = new List<Game>(); c.Parent = null; list.Add(c); }
                try { list.AddRange(Roms.Scan(emulators)); } catch { }
                return Merge(list.GroupBy(g => g.Id).Select(x => x.First()).ToList());
            }
            try { list.AddRange(Steam()); } catch { }
            try { list.AddRange(BattleNet()); } catch { }
            try { list.AddRange(Epic()); } catch { }
            try { list.AddRange(EA()); } catch { }
            try { list.AddRange(Ubisoft()); } catch { }
            try { list.AddRange(Gog()); } catch { }
            try { list.AddRange(Riot()); } catch { }
            try { list.AddRange(Xbox()); } catch { }
            try { list.AddRange(ItchFrom(ItchRoots())); } catch { }   // v2.35: itch.io, Amazon Games, Rockstar
            try { list.AddRange(AmazonFrom(Uninstall())); } catch { }
            try { list.AddRange(RockstarFrom(Uninstall(), RockstarLauncher())); } catch { }
            foreach (var c in custom) if (c != null && !string.IsNullOrEmpty(c.Launch)) { c.IconExe = c.Launch; c.Alts = new List<Game>(); c.Parent = null; list.Add(c); }
            foreach (var g in list.Where(x => x.Source != "steam"))
            {
                try { var f = g.IconExe ?? (File.Exists(g.Launch) ? g.Launch : null); if (f != null) { g.UpdatedAt = File.GetLastWriteTime(f); g.Drive = Path.GetPathRoot(f).TrimEnd('\\'); } } catch { }
            }
            try { SteamPlaytime(list); } catch { }
            try { list.AddRange(Roms.Scan(emulators)); } catch { }   // v2.9: after the merge would be wrong - ROMs never merge with store games, so they skip it below
            return Merge(list.GroupBy(g => g.Id).Select(x => x.First()).ToList());
        }

        // ---- Steam: libraryfolders.vdf -> steamapps\appmanifest_*.acf
        public static string SteamPath()
        {
            if (TestLibrary.On) return null;   // v2.28: tests never read Steam (accounts, libraries)
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                var p = k == null ? null : k.GetValue("SteamPath") as string;
                return string.IsNullOrEmpty(p) ? null : p.Replace('/', '\\');
            }
        }
        // every Steam library folder (C:\Program Files (x86)\Steam, G:\SteamLibrary, ...)
        public static List<string> SteamLibraries()
        {
            var steam = SteamPath(); var libs = new List<string>(); if (steam == null || !Directory.Exists(steam)) return libs;
            libs.Add(steam);
            var vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            try
            {
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf, Encoding.UTF8), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            catch { }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        }
        public static string EpicManifests { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); } }
        // the icon Steam made for a game (used for desktop shortcuts)
        public static string SteamIcon(string appid)
        {
            foreach (var root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + appid, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + appid })
                using (var k = Registry.LocalMachine.OpenSubKey(root))
                {
                    var ic = k == null ? null : k.GetValue("DisplayIcon") as string;
                    if (!string.IsNullOrEmpty(ic) && File.Exists(ic.Trim('"'))) return ic.Trim('"');
                }
            return null;
        }
        static IEnumerable<Game> Steam()
        {
            var seen = new HashSet<string>();
            var steam = SteamPath();
            foreach (var lib in SteamLibraries())
            {
                var apps = Path.Combine(lib, "steamapps"); if (!Directory.Exists(apps)) continue;
                foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string t; try { t = File.ReadAllText(acf, Encoding.UTF8); } catch { continue; }
                    var id = Field(t, "appid"); var name = Field(t, "name"); var dir = Field(t, "installdir");
                    if (id == null || name == null || dir == null || !seen.Add(id)) continue;
                    if (NotAGameIds.Contains(id) || NotAGame.IsMatch(name)) continue;
                    var g = new Game { Id = "steam:" + id, Name = Clean(name), Source = "steam", InstallDir = Path.Combine(apps, "common", dir), Launch = "steam://rungameid/" + id };
                    long size; long.TryParse(Field(t, "SizeOnDisk") ?? "0", out size); g.SizeBytes = size;
                    try { g.UpdatedAt = File.GetLastWriteTime(acf); } catch { }
                    SteamState(g, t, g.UpdatedAt, DateTime.Now);   // v2.33: when Steam last wrote the manifest tells a running download from a stopped one
                    g.Drive = Path.GetPathRoot(lib).TrimEnd('\\');
                    var cache = Path.Combine(steam, @"appcache\librarycache", id);
                    if (Directory.Exists(cache))
                    {
                        var files = Directory.GetFiles(cache, "*", SearchOption.AllDirectories);
                        Func<string, string> pick = n => files.FirstOrDefault(f => string.Equals(Path.GetFileName(f), n, StringComparison.OrdinalIgnoreCase));
                        g.Cover = pick("library_600x900.jpg") ?? pick("library_capsule.jpg");
                        g.Hero = pick("library_hero.jpg"); g.Logo = pick("logo.png"); g.Header = pick("library_header.jpg") ?? pick("header.jpg");
                    }
                    yield return g;
                }
            }
        }
        // ---- v2.33: Steam's StateFlags in full (Steam's own EAppState bits). 2.32 read 1024 (UpdateStarted) as "updating now", and any
        // bytes left as a download in progress - so an update that was never started (0 of 1.8 GB) or one that stopped halfway showed
        // "Updating" for ever. Now only the running bits, or a manifest Steam is still writing, count as updating.
        public const int UpdateRequired = 2, FullyInstalled = 4, FilesMissing = 32, AppRunning = 64, FilesCorrupt = 128, UpdateRunning = 256, UpdatePausedFlag = 512, UpdateStarted = 1024,
            Uninstalling = 2048, Reconfiguring = 65536, Validating = 131072, AddingFiles = 262144, Preallocating = 524288, Downloading = 1048576, Staging = 2097152, Committing = 4194304, UpdateStopping = 8388608;
        const int Busy = UpdateRunning | Reconfiguring | AddingFiles | Preallocating | Downloading | Staging | Committing;
        public static int StallMinutes = 10;   // a started download whose manifest Steam hasn't touched for this long has stopped
        // the flags in words (checks, the tooltip): "UpdateRequired, UpdateStarted"
        public static string FlagNames(int f)
        {
            var names = new[] { Tuple.Create(UpdateRequired, "UpdateRequired"), Tuple.Create(FullyInstalled, "FullyInstalled"), Tuple.Create(FilesMissing, "FilesMissing"), Tuple.Create(AppRunning, "AppRunning"),
                Tuple.Create(FilesCorrupt, "FilesCorrupt"), Tuple.Create(UpdateRunning, "UpdateRunning"), Tuple.Create(UpdatePausedFlag, "UpdatePaused"), Tuple.Create(UpdateStarted, "UpdateStarted"),
                Tuple.Create(Uninstalling, "Uninstalling"), Tuple.Create(Reconfiguring, "Reconfiguring"), Tuple.Create(Validating, "Validating"), Tuple.Create(AddingFiles, "AddingFiles"),
                Tuple.Create(Preallocating, "Preallocating"), Tuple.Create(Downloading, "Downloading"), Tuple.Create(Staging, "Staging"), Tuple.Create(Committing, "Committing"), Tuple.Create(UpdateStopping, "UpdateStopping") };
            var on = names.Where(n => (f & n.Item1) != 0).Select(n => n.Item2).ToList();
            return on.Count == 0 ? "none" : string.Join(", ", on);
        }
        public static void SteamState(Game g, string acf) { SteamState(g, acf, DateTime.MinValue, DateTime.Now); }
        // written = when Steam last wrote this appmanifest (MinValue = unknown: a started, half-done download then counts as stopped)
        public static void SteamState(Game g, string acf, DateTime written, DateTime now)
        {
            int flags; if (!int.TryParse(Field(acf, "StateFlags") ?? "4", out flags)) flags = 4;
            int au; int.TryParse(Field(acf, "AutoUpdateBehavior") ?? "0", out au);
            int res; int.TryParse(Field(acf, "UpdateResult") ?? "0", out res);
            long sched; long.TryParse(Field(acf, "ScheduledAutoUpdate") ?? "0", out sched);
            long todo, done; long.TryParse(Field(acf, "BytesToDownload") ?? "0", out todo); long.TryParse(Field(acf, "BytesDownloaded") ?? "0", out done);
            g.SteamFlags = flags; g.AutoUpdate = au; g.UpdateResult = res; g.ManifestAt = written;
            g.ScheduledAt = sched > 0 ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(sched).ToLocalTime() : (DateTime?)null;
            g.Progress = -1; g.BytesTotal = 0; g.BytesDone = 0;
            if (todo > 0) { done = Math.Max(0, Math.Min(done, todo)); g.Progress = done / (double)todo; g.BytesTotal = todo; g.BytesDone = done; }
            bool required = (flags & UpdateRequired) != 0, started = (flags & UpdateStarted) != 0, paused = (flags & UpdatePausedFlag) != 0, busy = (flags & Busy) != 0;
            bool partial = todo > 0 && done < todo;
            bool fresh = written != DateTime.MinValue && (now - written).TotalMinutes < StallMinutes;   // Steam writes the manifest as the download goes
            string kind = null;
            if (paused) kind = "paused";
            else if (busy) kind = "running";
            else if ((started || required) && partial && (started || done > 0)) kind = fresh ? "running" : "stopped";   // begun: still being written, or stopped
            else if (required || started) kind = partial ? "waiting" : todo > 0 && fresh ? "running" : "nothing";   // all bytes in and just written: Steam is installing them
            g.UpdKind = kind;
            g.UpdatePaused = kind == "paused";
            g.Updating = kind == "running";
            g.NeedsUpdate = kind != null && kind != "running";
        }
        static string Field(string acf, string key) { var m = Regex.Match(acf, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; }
        public static bool NotAGameFor(string id, string name) { return NotAGameIds.Contains(id ?? "") || NotAGame.IsMatch(name ?? ""); }   // v2.40
        static string Clean(string n) { return n.Replace("\u00AE", "").Replace("\u2122", "").Trim(); }   // drop (R) and TM

        // ---- v1.1: your Steam playtime and last-played (Steam keeps them in userdata\<account>\config\localconfig.vdf)
        static void SteamPlaytime(List<Game> games)
        {
            var steam = SteamPath(); if (steam == null) return;
            var ud = Path.Combine(steam, "userdata"); if (!Directory.Exists(ud)) return;
            string file = null;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
            {
                var active = k == null ? null : k.GetValue("ActiveUser");
                if (active is int && (int)active != 0) { var f = Path.Combine(ud, ((uint)(int)active).ToString(), @"config\localconfig.vdf"); if (File.Exists(f)) file = f; }
            }
            if (file == null)   // Steam closed: the account that used this PC last
                file = Directory.GetDirectories(ud).Select(d => Path.Combine(d, @"config\localconfig.vdf")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
            if (file == null) return;
            var root = Vdf.Parse(File.ReadAllText(file, Encoding.UTF8));
            var apps = Vdf.Path(root, "UserLocalConfigStore", "Software", "Valve", "Steam", "apps") as Dictionary<string, object>;
            if (apps == null) return;
            foreach (var g in games.Where(x => x.Source == "steam"))
            {
                object o; if (!apps.TryGetValue(g.Id.Substring(6), out o)) continue;
                var a = o as Dictionary<string, object>; if (a == null) continue;
                double v; long l;
                if (double.TryParse(Vdf.Str(a, "Playtime"), out v)) g.SteamMinutes = v;
                if (double.TryParse(Vdf.Str(a, "Playtime2wks"), out v)) g.Steam2Weeks = v;
                if (long.TryParse(Vdf.Str(a, "LastPlayed"), out l) && l > 0) g.LauncherLast = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(l);
            }
        }

        // ---- v1.1: the same game in two stores becomes one card. The main copy is the one played or updated most recently.
        public static string Norm(string name) { return Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]", ""); }
        static List<Game> Merge(List<Game> list)
        {
            var result = new List<Game>();
            foreach (var rom in list.Where(g => g.Source == "rom")) result.Add(rom);
            foreach (var grp in list.Where(g => g.Source != "rom").GroupBy(g => Norm(g.Name)))
            {
                var all = grp.ToList();
                if (all.Count == 1) { result.Add(all[0]); continue; }
                // v2.1: the copy you actually play: the launcher's last-played first, then playtime; the install date only breaks ties
                // (a launcher that patches in the background makes an unused copy look new)
                var main = all.OrderByDescending(g => g.LauncherLast ?? DateTime.MinValue).ThenByDescending(g => g.SteamMinutes).ThenByDescending(g => g.UpdatedAt).First();
                foreach (var g in all) if (g != main) { g.Parent = main; main.Alts.Add(g); }
                result.Add(main);
            }
            return result;
        }

        // ---- Battle.net: Blizzard games in the uninstall list, launched through Battle.net
        static readonly Dictionary<string, string> BnetCodes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Overwatch", "Pro" }, { "Diablo IV", "Fen" }, { "Diablo III", "D3" }, { "Diablo II: Resurrected", "OSI" }, { "World of Warcraft", "WoW" },
            { "Hearthstone", "WTCG" }, { "StarCraft II", "S2" }, { "StarCraft", "S1" }, { "Heroes of the Storm", "Hero" }, { "Warcraft III: Reforged", "W3" }, { "Diablo Immortal", "ANBS" } };
        static IEnumerable<Game> BattleNet()
        {
            string bnet = null; var games = new List<Game>();
            foreach (var e in Uninstall())
            {
                if (!string.Equals(e.Publisher, "Blizzard Entertainment", StringComparison.OrdinalIgnoreCase)) continue;
                if (e.Name == "Battle.net") { var exe = Path.Combine(e.Location ?? "", "Battle.net.exe"); if (File.Exists(exe)) bnet = exe; continue; }
                if (string.IsNullOrEmpty(e.Location) || !Directory.Exists(e.Location)) continue;
                var icon = e.Icon != null && File.Exists(e.Icon.Split(',')[0].Trim('"')) ? e.Icon.Split(',')[0].Trim('"') : null;
                games.Add(new Game { Id = "bnet:" + e.Name, Name = Clean(e.Name), Source = "battlenet", InstallDir = e.Location.TrimEnd('\\'), Launch = icon ?? "", IconExe = icon, Uninstall = e.Uninstall });
            }
            var played = BnetLastPlayed();
            foreach (var g in games)
            {
                string code, key; DateTime when;
                if (bnet != null && BnetCodes.TryGetValue(g.Name, out code)) { g.Launch = bnet; g.Args = "--exec=\"launch " + code + "\""; }
                if (BnetCodes.TryGetValue(g.Name, out code) && BnetConfigKeys.TryGetValue(code, out key) && played.TryGetValue(key, out when)) g.LauncherLast = when;
                if (!string.IsNullOrEmpty(g.Launch)) yield return g;
            }
        }
        // v2.1: Battle.net keeps when you last played each game in %APPDATA%\Battle.net\Battle.net.config (Games.<key>.LastPlayed, unix seconds)
        static readonly Dictionary<string, string> BnetConfigKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Pro", "prometheus" }, { "Fen", "fenris" }, { "D3", "diablo3" }, { "OSI", "osi" }, { "WoW", "wow" }, { "WTCG", "hs_beta" },
            { "S2", "s2" }, { "S1", "s1" }, { "Hero", "heroes" }, { "W3", "w3" }, { "ANBS", "anbs" } };
        static Dictionary<string, DateTime> BnetLastPlayed()
        {
            var r = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Battle.net\Battle.net.config");
                if (!File.Exists(f)) return r;
                var cfg = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
                object o; if (!cfg.TryGetValue("Games", out o)) return r;
                var gs = o as Dictionary<string, object>; if (gs == null) return r;
                foreach (var kv in gs)
                {
                    var a = kv.Value as Dictionary<string, object>; object lp; long l;
                    if (a != null && a.TryGetValue("LastPlayed", out lp) && lp != null && long.TryParse(lp.ToString(), out l) && l > 0)
                        r[kv.Key] = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(l);
                }
            }
            catch { }
            return r;
        }
        public class Entry { public string Name, Publisher, Location, Icon, Uninstall; }   // v2.35: public - the checks hand made-up entries to AmazonFrom / RockstarFrom
        static IEnumerable<Entry> Uninstall()
        {
            var roots = new[] { Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") };
            foreach (var r in roots)
                using (var k = r.Item1.OpenSubKey(r.Item2))
                {
                    if (k == null) continue;
                    foreach (var n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                        {
                            if (s == null) continue;
                            var name = s.GetValue("DisplayName") as string; if (string.IsNullOrEmpty(name)) continue;
                            yield return new Entry { Name = name, Publisher = s.GetValue("Publisher") as string, Location = s.GetValue("InstallLocation") as string, Icon = s.GetValue("DisplayIcon") as string, Uninstall = s.GetValue("UninstallString") as string };
                        }
                }
        }

        // ---- Epic Games: one JSON manifest per installed game
        static IEnumerable<Game> Epic()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(dir)) yield break;
            var js = new JavaScriptSerializer();
            foreach (var f in Directory.GetFiles(dir, "*.item"))
            {
                Dictionary<string, object> m; try { m = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); } catch { continue; }
                Func<string, string> s = k => { object v; return m.TryGetValue(k, out v) ? v as string : null; };
                var name = s("DisplayName"); var app = s("AppName"); var loc = s("InstallLocation"); var exe = s("LaunchExecutable");
                if (name == null || app == null || loc == null || !Directory.Exists(loc)) continue;
                object cats; if (m.TryGetValue("AppCategories", out cats) && cats is System.Collections.ArrayList && !((System.Collections.ArrayList)cats).Contains("games")) continue;
                var full = exe == null ? null : Path.Combine(loc, exe);
                yield return new Game { Id = "epic:" + app, Name = Clean(name), Source = "epic", InstallDir = loc.TrimEnd('\\'),
                    Launch = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(app) + "?action=launch&silent=true", IconExe = full != null && File.Exists(full) ? full : null };
            }
        }

        // v1.4: size of a folder (skips links so nothing is counted twice; unreadable folders count as 0)
        public static long DirSize(string dir)
        {
            long total = 0; var stack = new Stack<string>(); stack.Push(dir);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                try
                {
                    var di = new DirectoryInfo(d);
                    foreach (var f in di.EnumerateFiles()) { try { total += f.Length; } catch { } }
                    foreach (var sub in di.EnumerateDirectories()) if ((sub.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push(sub.FullName);
                }
                catch { }
            }
            return total;
        }

        // ---- v1.5: EA app - EA games have an __Installer folder in their install location
        static IEnumerable<Game> EA()
        {
            foreach (var e in Uninstall())
            {
                if (e.Publisher == null || e.Publisher.IndexOf("Electronic Arts", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (string.IsNullOrEmpty(e.Location) || !Directory.Exists(Path.Combine(e.Location, "__Installer"))) continue;
                var exe = e.Icon == null ? null : e.Icon.Split(',')[0].Trim('"');
                if (exe == null || !File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                yield return new Game { Id = "ea:" + Norm(e.Name), Name = Clean(e.Name), Source = "ea", InstallDir = e.Location.TrimEnd('\\'), Launch = exe, IconExe = exe, Uninstall = e.Uninstall };
            }
        }
        // ---- Ubisoft Connect: HKLM\...\Ubisoft\Launcher\Installs\<id>, started with uplay://launch/<id>/0
        static IEnumerable<Game> Ubisoft()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs"))
            {
                if (k == null) yield break;
                var names = Uninstall().Where(e => e.Name != null).ToList();
                foreach (var id in k.GetSubKeyNames())
                    using (var s = k.OpenSubKey(id))
                    {
                        var dir = s == null ? null : s.GetValue("InstallDir") as string;
                        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                        var name = Path.GetFileName(dir.TrimEnd('/', '\\'));
                        using (var u = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install " + id))
                        { var dn = u == null ? null : u.GetValue("DisplayName") as string; if (!string.IsNullOrEmpty(dn)) name = dn; }
                        var exe = Directory.GetFiles(dir, "*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
                        yield return new Game { Id = "ubi:" + id, Name = Clean(name), Source = "ubisoft", InstallDir = dir.Replace('/', '\\').TrimEnd('\\'), Launch = "uplay://launch/" + id + "/0", IconExe = exe };
                    }
            }
        }
        // ---- GOG Galaxy: HKLM\...\GOG.com\Games\<id> (gameName, path, exe)
        static IEnumerable<Game> Gog()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games"))
            {
                if (k == null) yield break;
                foreach (var id in k.GetSubKeyNames())
                    using (var s = k.OpenSubKey(id))
                    {
                        if (s == null) continue;
                        var name = s.GetValue("gameName") as string; var dir = s.GetValue("path") as string; var exe = s.GetValue("exe") as string;
                        if (name == null || dir == null || !Directory.Exists(dir) || exe == null || !File.Exists(exe)) continue;
                        yield return new Game { Id = "gog:" + id, Name = Clean(name), Source = "gog", InstallDir = dir.TrimEnd('\\'), Launch = exe, IconExe = exe, Uninstall = s.GetValue("uninstallCommand") as string };
                    }
            }
        }
        // ---- Riot: the Riot Client starts its games (--launch-product); installed ones have a product_settings.yaml with their path
        static readonly Dictionary<string, string> RiotNames = new Dictionary<string, string> {
            { "valorant", "VALORANT" }, { "league_of_legends", "League of Legends" }, { "bacon", "Legends of Runeterra" }, { "lion", "2XKO" }, { "teamfighttactics", "Teamfight Tactics" } };
        static IEnumerable<Game> Riot()
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games");
            var cfg = Path.Combine(root, "RiotClientInstalls.json"); if (!File.Exists(cfg)) yield break;
            var rc = Regex.Match(File.ReadAllText(cfg), "\"rc_default\"\\s*:\\s*\"([^\"]+)\""); if (!rc.Success) yield break;
            var client = rc.Groups[1].Value.Replace('/', '\\'); if (!File.Exists(client)) yield break;
            var meta = Path.Combine(root, "Metadata"); if (!Directory.Exists(meta)) yield break;
            foreach (var d in Directory.GetDirectories(meta, "*.live"))
            {
                var product = Path.GetFileName(d); product = product.Substring(0, product.Length - 5);
                var yaml = Directory.GetFiles(d, "*.product_settings.yaml").FirstOrDefault(); if (yaml == null) continue;
                var m = Regex.Match(File.ReadAllText(yaml), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)\"?"); if (!m.Success) continue;
                var dir = m.Groups[1].Value.Trim().Replace('/', '\\'); if (!Directory.Exists(dir)) continue;
                string name; if (!RiotNames.TryGetValue(product, out name)) name = product.Replace('_', ' ');
                var exe = Directory.GetFiles(dir, "*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
                yield return new Game { Id = "riot:" + product, Name = name, Source = "riot", InstallDir = dir.TrimEnd('\\'), Launch = client, Args = "--launch-product=" + product + " --launch-patchline=live", IconExe = exe, Uninstall = "\"" + client + "\" --uninstall-product=" + product + " --uninstall-patchline=live" };
            }
        }
        // ---- Xbox app (PC Game Pass): <drive>:\XboxGames\<game>\Content\MicrosoftGame.config, started through Windows' app list
        // v2.34: also games the Store put in WindowsApps (a package whose folder has a MicrosoftGame.config); every one gets its real
        // name (never a package id), its package family (playtime follows the package's own processes; Settings uninstalls it) and
        // is started through its AppUserModelID. Packages are only read.
        static IEnumerable<Game> Xbox()
        {
            var apps = AppsFolder(); if (apps.Count == 0) return new List<Game>();
            var dirs = new List<string>();
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                var root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                try { if (Directory.Exists(root)) dirs.AddRange(Directory.GetDirectories(root)); } catch { }
            }
            dirs.AddRange(StorePackageRoots());
            return XboxFrom(dirs, apps);
        }
        // the games among these folders (an XboxGames\<game> folder with Content\MicrosoftGame.config, or a package folder with its
        // MicrosoftGame.config at the top), matched to Windows' app list (AUMID, display name). Tests call it with made-up folders.
        public static List<Game> XboxFrom(IEnumerable<string> dirs, List<Tuple<string, string>> apps)
        {
            var list = new List<Game>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir0 in dirs)
            {
                var dir = dir0.TrimEnd('\\');
                string content = Path.Combine(dir, "Content"), cfg = Path.Combine(content, "MicrosoftGame.config");
                try { if (!File.Exists(cfg)) { content = dir; cfg = Path.Combine(dir, "MicrosoftGame.config"); if (!File.Exists(cfg)) continue; } } catch { continue; }
                string idName, publisher, display; try
                {
                    var x = System.Xml.Linq.XDocument.Load(cfg).Root;
                    var ident = x.Element("Identity"); idName = (string)ident.Attribute("Name"); publisher = (string)ident.Attribute("Publisher");
                    var sv = x.Element("ShellVisuals"); display = sv == null ? null : (string)sv.Attribute("DefaultDisplayName");
                }
                catch { continue; }
                if (idName == null || publisher == null || !seen.Add(idName)) continue;
                var family = idName + "_" + PublisherId(publisher);
                var app = apps.FirstOrDefault(a => a.Item1.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase));
                if (app == null) { seen.Remove(idName); continue; }   // leftover files, not installed
                string exe = null; try { exe = Directory.GetFiles(content, "*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault(); } catch { }
                var xg = new Game { Id = "xbox:" + idName, Name = Clean(StoreName(display, app.Item2, Path.GetFileName(dir), idName)), Source = "xbox", InstallDir = dir,
                    Launch = "shell:AppsFolder\\" + app.Item1, IconExe = exe, PackageFamily = family };
                StoreArt.Find(xg, idName, content, dir);   // v2.33: the package's own tiles (read only) - Hub draws the cover from them
                list.Add(xg);
            }
            return list;
        }
        // v2.34: a Store game's real name: the game's own display name, else the name Windows shows in Start, else its folder - never
        // an "ms-resource:" reference or a package id (Contoso.BlockyBuilders, 9NBLGGH4R315, Name_1.0.0.0_x64__8wekyb3d8bbwe)
        public static string StoreName(string config, string shell, string folder, string identity)
        {
            foreach (var n in new[] { config, shell, folder })
                if (!string.IsNullOrWhiteSpace(n) && !LooksLikeId(n.Trim())) return n.Trim();
            // nothing better: the identity without its publisher part, its words split ("Contoso.BlockyBuilders" -> "Blocky Builders")
            var last = (identity ?? "").Split('.').Last();
            var words = Regex.Replace(last, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ").Trim();
            return words.Length > 0 ? words : identity ?? "";
        }
        public static bool LooksLikeId(string n)
        {
            if (string.IsNullOrEmpty(n)) return true;
            if (n.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase) || n.StartsWith("@{")) return true;
            if (n.Contains(" ")) return false;
            return Regex.IsMatch(n, "^[A-Za-z0-9-]+(\\.[A-Za-z0-9-]+)+$") || Regex.IsMatch(n, "_[0-9.]+_[A-Za-z0-9]*_") || Regex.IsMatch(n, "^9[0-9A-Z]{11}$") || n.Contains("_8wekyb3d8bbwe") || Regex.IsMatch(n, "_[a-z0-9]{13}$");
        }
        // the folders of the Store packages installed for you (Windows' own package list in the registry - read only)
        static List<string> StorePackageRoots()
        {
            var list = new List<string>();
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                {
                    if (k == null) return list;
                    foreach (var n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n))
                        {
                            var root = s == null ? null : s.GetValue("PackageRootFolder") as string;
                            if (!string.IsNullOrEmpty(root) && root.IndexOf(@"\XboxGames\", StringComparison.OrdinalIgnoreCase) < 0) list.Add(root);
                        }
                }
            }
            catch { }
            return list;
        }
        // the 13-letter id Windows derives from a package publisher (SHA-256 of the UTF-16 name, first 8 bytes, Crockford base32)
        public static string PublisherId(string publisher)
        {
            byte[] h; using (var sha = System.Security.Cryptography.SHA256.Create()) h = sha.ComputeHash(Encoding.Unicode.GetBytes(publisher));
            var bits = new StringBuilder(); for (int i = 0; i < 8; i++) bits.Append(Convert.ToString(h[i], 2).PadLeft(8, '0')); bits.Append('0');
            const string a = "0123456789abcdefghjkmnpqrstvwxyz"; var sb = new StringBuilder();
            for (int i = 0; i < 65; i += 5) sb.Append(a[Convert.ToInt32(bits.ToString(i, 5), 2)]);
            return sb.ToString();
        }
        // Windows' app list: each packaged app's AUMID and the name Start shows for it (v2.34: the name too)
        static List<Tuple<string, string>> AppsFolder()
        {
            var list = new List<Tuple<string, string>>();
            try
            {
                var t = Type.GetTypeFromProgID("Shell.Application"); var sh = Activator.CreateInstance(t);
                var ns = t.InvokeMember("NameSpace", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { "shell:AppsFolder" });
                var items = ns.GetType().InvokeMember("Items", System.Reflection.BindingFlags.InvokeMethod, null, ns, null);
                foreach (var it in (System.Collections.IEnumerable)items)
                {
                    var path = it.GetType().InvokeMember("Path", System.Reflection.BindingFlags.GetProperty, null, it, null) as string;
                    string name = null; try { name = it.GetType().InvokeMember("Name", System.Reflection.BindingFlags.GetProperty, null, it, null) as string; } catch { }
                    if (path != null && path.Contains("!")) list.Add(Tuple.Create(path, name));
                }
            }
            catch { }
            return list;
        }

        // ---- a game you add yourself (any .exe)
        public static Game FromExe(string exe)
        {
            var name = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).ProductName;
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(exe);
            return new Game { Id = "custom:" + exe.ToLowerInvariant(), Name = Clean(name), Source = "custom", InstallDir = Path.GetDirectoryName(exe), Launch = exe, IconExe = exe };
        }
    }
    // Valve's KeyValues text format: "key" "value" and "key" { ... }. Keys are case-insensitive.
    public static class Vdf
    {
        public static Dictionary<string, object> Parse(string t) { int i = 0; return Block(t, ref i); }
        static Dictionary<string, object> Block(string t, ref int i)
        {
            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                var key = Token(t, ref i);
                if (key == null || key == "}") return d;
                var val = Token(t, ref i);
                if (val == null) return d;
                if (val == "{") d[key] = Block(t, ref i); else d[key] = val;
            }
        }
        static string Token(string t, ref int i)
        {
            while (i < t.Length)
            {
                char c = t[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < t.Length && t[i + 1] == '/') { while (i < t.Length && t[i] != '\n') i++; continue; }
                if (c == '{' || c == '}') { i++; return c.ToString(); }
                if (c == '"')
                {
                    var sb = new StringBuilder(); i++;
                    while (i < t.Length && t[i] != '"') { if (t[i] == '\\' && i + 1 < t.Length) { i++; sb.Append(t[i] == 'n' ? '\n' : t[i]); } else sb.Append(t[i]); i++; }
                    i++; return sb.ToString();
                }
                var st = i; while (i < t.Length && !char.IsWhiteSpace(t[i]) && t[i] != '{' && t[i] != '}') i++;
                return t.Substring(st, i - st);
            }
            return null;
        }
        public static object Path(Dictionary<string, object> d, params string[] keys)
        {
            object cur = d;
            foreach (var k in keys) { var m = cur as Dictionary<string, object>; if (m == null || !m.TryGetValue(k, out cur)) return null; }
            return cur;
        }
        public static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) ? o as string : null; }
    }
}