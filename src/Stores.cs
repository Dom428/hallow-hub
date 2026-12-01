// Hallow Hub v2.35 - three more stores: itch.io, Amazon Games and the Rockstar Games Launcher. Like every store, they are only read
// (folders, receipts, uninstall entries); each game starts the store's own way and its playtime counts by its install folder.
// What Hub can't read without a library it doesn't have (the itch app's and Amazon Games' SQLite databases) it leaves alone.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public static partial class Library
    {
        // ---- itch.io: the itch app installs each game into a folder of its own and leaves a receipt there (<game>\.itch\receipt.json.gz:
        // the game's id, title and kind, and the files it put there). Its default place is %APPDATA%\itch\apps; other install locations you
        // added are only in the app's SQLite database (butler.db), so those aren't found. itch games are plain DRM-free folders: the itch
        // app itself just runs the game's .exe - and so does Hub.
        static IEnumerable<string> ItchRoots()
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"itch\apps");
            return Directory.Exists(d) ? new[] { d } : new string[0];
        }
        static readonly Regex NotTheGame = new Regex(@"unins|setup|install|crash|redist|dxsetup|directx|dotnet|notification_helper", RegexOptions.IgnoreCase);
        public static List<Game> ItchFrom(IEnumerable<string> roots)
        {
            var list = new List<Game>(); var js = new JavaScriptSerializer();
            foreach (var root in roots)
            {
                string[] dirs; try { dirs = Directory.GetDirectories(root); } catch { continue; }
                foreach (var dir in dirs)
                {
                    var receipt = Path.Combine(dir, @".itch\receipt.json.gz"); if (!File.Exists(receipt)) continue;
                    Dictionary<string, object> r;
                    try
                    {
                        using (var f = File.OpenRead(receipt)) using (var z = new System.IO.Compression.GZipStream(f, System.IO.Compression.CompressionMode.Decompress)) using (var sr = new StreamReader(z, Encoding.UTF8))
                            r = js.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    }
                    catch { continue; }   // a broken receipt: skipped, never guessed
                    object go; var game = r != null && r.TryGetValue("game", out go) ? go as Dictionary<string, object> : null; if (game == null) continue;
                    object v;
                    string title = game.TryGetValue("title", out v) && v != null ? v.ToString() : null, id = game.TryGetValue("id", out v) && v != null ? v.ToString() : null;
                    string kind = game.TryGetValue("classification", out v) && v != null ? v.ToString() : "game";
                    if (string.IsNullOrWhiteSpace(title) || string.IsNullOrEmpty(id) || kind != "game") continue;   // tools, soundtracks, books and assets aren't games
                    // the game's .exe: one the receipt lists, else the biggest .exe near the top of its folder (never an installer, crash handler or redistributable)
                    var listed = new List<string>();
                    if (r.TryGetValue("files", out v) && v is System.Collections.ArrayList)
                        foreach (var x in (System.Collections.ArrayList)v) if (x != null && x.ToString().EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) listed.Add(Path.Combine(dir, x.ToString().Replace('/', '\\')));
                    var exe = BestExe(listed.Where(File.Exists)) ?? BestExe(SafeExes(dir, 2));
                    if (exe == null) continue;   // nothing to start (a browser game, or not unpacked)
                    list.Add(new Game { Id = "itch:" + id, Name = Clean(title), Source = "itch", InstallDir = dir.TrimEnd('\\'), Launch = exe, IconExe = exe });
                }
            }
            return list;
        }
        // the game's own .exe among these: the one nearest the top of its folder, then the biggest
        static string BestExe(IEnumerable<string> exes)
        {
            return exes.Where(f => !NotTheGame.IsMatch(Path.GetFileName(f))).OrderBy(f => f.Count(ch => ch == '\\'))
                .ThenByDescending(f => { try { return new FileInfo(f).Length; } catch { return 0L; } }).FirstOrDefault();
        }
        static List<string> SafeExes(string dir, int depth)
        {
            var r = new List<string>();
            try { r.AddRange(Directory.GetFiles(dir, "*.exe")); } catch { }
            if (depth > 1) try { foreach (var d in Directory.GetDirectories(dir)) if (!Path.GetFileName(d).StartsWith(".")) r.AddRange(SafeExes(d, depth - 1)); } catch { }
            return r;
        }

        // ---- Amazon Games: its own install list is a SQLite database (GameInstallInfo.sqlite) Hub can't read without a library it doesn't
        // have, so Hub reads what the Amazon Games app also writes for Windows: each game's uninstall entry, whose "Amazon Game Remover.exe
        // ... -p <product id>" names the game, with its install folder. The game starts through the app's own link (amazon-games://play/<id>);
        // its .exe (for the icon) comes from the fuel.json in its folder.
        public static List<Game> AmazonFrom(IEnumerable<Entry> entries)
        {
            var list = new List<Game>(); var js = new JavaScriptSerializer(); var seen = new HashSet<string>();
            foreach (var e in entries)
            {
                var u = e.Uninstall ?? ""; if (u.IndexOf("Amazon Game Remover", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var m = Regex.Match(u, "-p\\s+\"?([A-Za-z0-9._-]+)\"?"); if (!m.Success) continue;
                if (string.IsNullOrEmpty(e.Location) || !Directory.Exists(e.Location) || string.IsNullOrWhiteSpace(e.Name)) continue;
                var id = m.Groups[1].Value; if (!seen.Add(id)) continue;
                string exe = null;
                try
                {
                    var fuel = Path.Combine(e.Location, "fuel.json");
                    if (File.Exists(fuel))
                    {
                        var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(fuel)); object mo, c;
                        var main = d != null && d.TryGetValue("Main", out mo) ? mo as Dictionary<string, object> : null;
                        if (main != null && main.TryGetValue("Command", out c) && c != null) { var f = Path.Combine(e.Location, c.ToString().Replace('/', '\\')); if (File.Exists(f)) exe = f; }
                    }
                }
                catch { }
                if (exe == null) exe = BestExe(SafeExes(e.Location, 2));
                list.Add(new Game { Id = "amazon:" + id, Name = Clean(e.Name), Source = "amazon", InstallDir = e.Location.TrimEnd('\\'), Launch = "amazon-games://play/" + id, IconExe = exe, Uninstall = e.Uninstall });
            }
            return list;
        }

        // ---- Rockstar Games Launcher: its games' uninstall entries ("...\Launcher\uninstall.exe" -uninstall=<title>, with their install
        // folder, publisher Rockstar Games). Its titles.dat isn't read - it isn't a documented format. Games start through the launcher
        // (-launchTitleInFolder "<folder>"), so it signs you in first, as it insists on.
        static readonly Dictionary<string, string> RockstarExes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "gta5", "GTA5.exe" }, { "gta5_gen9", "GTA5_Enhanced.exe" }, { "rdr2", "RDR2.exe" }, { "rdr", "RDR.exe" }, { "lanoire", "LANoire.exe" }, { "mp3", "MaxPayne3.exe" },
            { "gta4", "GTAIV.exe" }, { "gtasa", "gta_sa.exe" }, { "gta3", "gta3.exe" }, { "gtavc", "gta-vc.exe" }, { "bully", "Bully.exe" } };
        static string RockstarLauncher()
        {
            foreach (var e in Uninstall())
                if (string.Equals(e.Name, "Rockstar Games Launcher", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(e.Location))
                    foreach (var n in new[] { "LauncherPatcher.exe", "Launcher.exe" }) { var f = Path.Combine(e.Location, n); if (File.Exists(f)) return f; }
            return null;
        }
        public static List<Game> RockstarFrom(IEnumerable<Entry> entries, string launcher)
        {
            var list = new List<Game>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                if (e.Publisher == null || e.Publisher.IndexOf("Rockstar Games", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var m = Regex.Match(e.Uninstall ?? "", "-uninstall=([A-Za-z0-9_]+)"); if (!m.Success) continue;
                var title = m.Groups[1].Value;
                if (title.Equals("launcher", StringComparison.OrdinalIgnoreCase) || title.Equals("socialclub", StringComparison.OrdinalIgnoreCase) || !seen.Add(title)) continue;
                if (string.IsNullOrEmpty(e.Location) || !Directory.Exists(e.Location) || string.IsNullOrWhiteSpace(e.Name)) continue;
                string known, exe = null;
                if (RockstarExes.TryGetValue(title, out known) && File.Exists(Path.Combine(e.Location, known))) exe = Path.Combine(e.Location, known);
                if (exe == null) exe = BestExe(SafeExes(e.Location, 1).Where(f => !Path.GetFileName(f).StartsWith("Play", StringComparison.OrdinalIgnoreCase)));
                var dir = e.Location.TrimEnd('\\');
                var g = new Game { Id = "rockstar:" + title.ToLowerInvariant(), Name = Clean(e.Name), Source = "rockstar", InstallDir = dir, IconExe = exe, Uninstall = e.Uninstall };
                if (launcher != null) { g.Launch = launcher; g.Args = "-launchTitleInFolder \"" + dir + "\""; }
                else if (exe != null) g.Launch = exe;   // no launcher found: the game's own .exe (it opens the launcher itself)
                else continue;
                list.Add(g);
            }
            return list;
        }
    }
}
