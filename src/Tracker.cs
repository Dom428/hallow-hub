// Hallow Hub - notices when a game is running (any process started from the game's folder), however it was launched,
// and counts its playtime. Reading a process's path needs no admin (PROCESS_QUERY_LIMITED_INFORMATION).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace HallowHub
{
    public class Tracker
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

        // helpers that live in a game's folder but aren't the game
        static readonly HashSet<string> Ignore = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "crashpad_handler", "UnityCrashHandler64", "UnityCrashHandler32", "CrashReportClient", "CrashSender", "BsSndRpt64", "BsSndRpt", "EasyAntiCheat_EOS_Setup" };

        public static bool IsHelper(string name) { return Ignore.Contains(name ?? ""); }   // v2.38: crash reporters and the like (never given a CPU priority)
        public static string PathOf(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString(0, n) : null; }
            finally { CloseHandle(h); }
        }

        // v2.34: a running process - its name, its path, and the Store package it belongs to (null when it isn't packaged)
        public class Proc { public int Id; public string Name, Path, Family; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackageFamilyName(IntPtr h, ref uint length, StringBuilder name);
        public static Func<List<Proc>> Processes = RealProcesses;   // tests swap this for made-up processes
        static List<Proc> RealProcesses()
        {
            var list = new List<Proc>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id <= 4 || Ignore.Contains(p.ProcessName)) continue;
                    var h = OpenProcess(0x1000, false, p.Id); if (h == IntPtr.Zero) continue;
                    try
                    {
                        var sb = new StringBuilder(1024); int n = sb.Capacity; string path = QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString(0, n) : null;
                        string fam = null; uint len = 256; var fb = new StringBuilder(256);
                        try { if (GetPackageFamilyName(h, ref len, fb) == 0) fam = fb.ToString(); } catch { }   // 15700 = not a packaged process
                        if (path != null || fam != null) list.Add(new Proc { Id = p.Id, Name = p.ProcessName, Path = path, Family = fam });
                    }
                    finally { CloseHandle(h); }
                }
                catch { }
                finally { p.Dispose(); }
            }
            return list;
        }

        public class Running { public Game Game; public DateTime Since; public DateTime LastCount; public int Missed; public string Process; }
        public readonly Dictionary<string, Running> Now = new Dictionary<string, Running>();
        public readonly Dictionary<string, int> Pids = new Dictionary<string, int>();   // v2.9: game id -> the emulator process Hub started for it
        public Action<Game> Started; public Action<Game, DateTime> Stopped;   // Stopped gets when the session began
        public Action<Game, double> Counted;   // minutes to add to a game's playtime

        // Call every few seconds with the current library.
        public void Poll(List<Game> games)
        {
            var dirs = games.Where(g => !string.IsNullOrEmpty(g.InstallDir)).Select(g => Tuple.Create(g, g.InstallDir.TrimEnd('\\') + "\\")).ToList();
            var fams = games.Where(g => !string.IsNullOrEmpty(g.PackageFamily)).ToList();   // v2.34: Store / Xbox games - their package's own processes
            var seen = new Dictionary<string, string>();
            foreach (var p in Processes())
            {
                try
                {
                    if (p.Id <= 4 || Ignore.Contains(p.Name ?? "")) continue;
                    Game hit = null;
                    if (p.Path != null) foreach (var d in dirs) if (p.Path.StartsWith(d.Item2, StringComparison.OrdinalIgnoreCase)) { hit = d.Item1; break; }
                    if (hit == null && p.Family != null) hit = fams.FirstOrDefault(g => string.Equals(g.PackageFamily, p.Family, StringComparison.OrdinalIgnoreCase));
                    if (hit != null && !seen.ContainsKey(hit.Id)) seen[hit.Id] = p.Name;
                }
                catch { }
            }
            foreach (var kv in Pids.ToList())
            {
                bool alive = false;
                try { using (var p = Process.GetProcessById(kv.Value)) alive = !p.HasExited; } catch { }
                if (alive && games.Any(x => x.Id == kv.Key)) { if (!seen.ContainsKey(kv.Key)) seen[kv.Key] = "emulator"; } else if (!alive) Pids.Remove(kv.Key);
            }
            var now = DateTime.Now;
            foreach (var id in seen.Keys)
            {
                Running r;
                if (!Now.TryGetValue(id, out r))
                {
                    var g = games.First(x => x.Id == id);
                    r = new Running { Game = g, Since = now, LastCount = now, Process = seen[id] }; Now[id] = r;
                    if (Started != null) Started(g);
                }
                r.Missed = 0;
                var mins = (now - r.LastCount).TotalMinutes;
                if (mins >= 1) { r.LastCount = now; if (Counted != null) Counted(r.Game, mins); }
            }
            foreach (var id in Now.Keys.Where(k => !seen.ContainsKey(k)).ToList())
            {
                var r = Now[id];
                if (++r.Missed < 2) continue;   // gone twice in a row (games restart themselves when patching)
                Now.Remove(id);
                var mins = (now - r.LastCount).TotalMinutes; if (mins > 0 && Counted != null) Counted(r.Game, Math.Min(mins, 1.0));
                if (Stopped != null) Stopped(r.Game, r.Since);
            }
        }
    }
}
