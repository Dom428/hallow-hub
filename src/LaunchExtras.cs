// Hallow Hub v2.38 - per-game launch extras: asking before the apps you listed are closed (and, if you like, before they open again),
// and a CPU priority for the game's own processes once it runs. Closing stays "like clicking X" (nothing is ever force-closed); the
// priority is never touched for games with kernel-level anti-cheat, and never for the launcher, the anti-cheat or anything else.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace HallowHub
{
    public partial class HubWindow
    {
        readonly Dictionary<string, bool> closeAnswer = new Dictionary<string, bool>();   // game id -> your answer when you pressed Play
        Tuple<string, List<string>> reopenOffer;   // game name, apps to open again - waiting to be offered
        public readonly List<string> asked238 = new List<string>();   // tests: what would have been asked / shown

        // ---- before Play: "Close Chrome and Discord first?" - only about the ones open right now
        void AskToClose(Game g)
        {
            var d = S.For(g.Id); closeAnswer.Remove(g.Id);
            if (d.CloseFirst.Count == 0 || d.CloseNoAsk) return;
            var open = d.CloseFirst.Where(CloseApps.Allowed).Where(CloseApps.IsRunning).Select(CloseApps.Shown).Distinct().ToList();
            if (open.Count == 0) { closeAnswer[g.Id] = true; return; }   // nothing open to ask about
            var them = open.Count == 1 ? "it" : "them";
            var names = open.Count == 1 ? open[0] : string.Join(", ", open.Take(open.Count - 1)) + " and " + open.Last();
            var after = d.NoReopen ? "They stay closed after the game." : d.ReopenAsk ? "Hub offers to open " + them + " again when the game closes." : "Hub opens " + them + " again when the game closes.";
            closeAnswer[g.Id] = HallowDialog.Confirm(this, "Close " + names + " first?",
                "When " + g.Name + " starts, Hub asks " + them + " to close like clicking X - if there's unsaved work, " + (open.Count == 1 ? "it" : "each one") + " can still ask you to save. Nothing is force-closed. " + after,
                "Close " + them, "Leave " + them + " open", false);
        }

        // ---- after the game: "Open Chrome and Discord again?" - in the window when it's open, else a quiet tray note you can click;
        // held while a game runs
        void FlushReopenOffer()
        {
            if (reopenOffer == null || Gaming()) return;
            var o = reopenOffer; reopenOffer = null;
            var names = o.Item2.Select(CloseApps.Shown).Distinct().ToList(); var list = string.Join(", ", names);
            if (Snap.On || (IsVisible && WindowState != WindowState.Minimized))
            {
                Action ask = () =>
                {
                    if (HallowDialog.Confirm(this, "Open " + list + " again?", "You closed " + (names.Count == 1 ? "it" : "them") + " for " + o.Item1 + ".", "Open again", "Not now", false))
                    { var back = CloseApps.Reopener(o.Item2); Status(back.Count > 0 ? "Opened " + string.Join(", ", back) + " again." : "Nothing to open - " + (names.Count == 1 ? "it's" : "they're") + " already running."); }
                };
                if (Snap.On) ask(); else Dispatcher.BeginInvoke(ask, DispatcherPriority.Background);
                return;
            }
            if (tray == null) return;
            pendingReopen = o.Item2;
            if (!reopenHooked) { reopenHooked = true; tray.BalloonTipClicked += (s, e) => { var l = pendingReopen; pendingReopen = null; if (l != null) { var back = CloseApps.Reopener(l); Status(back.Count > 0 ? "Opened " + string.Join(", ", back) + " again." : "Nothing to open."); } }; tray.BalloonTipClosed += (s, e) => pendingReopen = null; }
            tray.ShowBalloonTip(8000, "Open " + list + " again?", "You closed " + (names.Count == 1 ? "it" : "them") + " for " + o.Item1 + ". Click here to open " + (names.Count == 1 ? "it" : "them") + ".", WF.ToolTipIcon.None);
        }
        List<string> pendingReopen; bool reopenHooked;

        // ---- CPU priority: the game's own processes (from its install folder), a few seconds after it starts and once more later
        // (games often start through a small launcher first). Tests swap SetPriority for a stand-in.
        public static Func<int, ProcessPriorityClass, string> SetPriority = (pid, cls) =>
        {
            try { using (var p = Process.GetProcessById(pid)) { p.PriorityClass = cls; return null; } }
            catch (System.ComponentModel.Win32Exception) { return "denied"; }   // a game running as administrator
            catch (Exception ex) { return ex.Message; }
        };
        readonly Dictionary<string, HashSet<int>> prioDone = new Dictionary<string, HashSet<int>>();
        static ProcessPriorityClass? PriorityClassOf(string p) { return p == "high" ? ProcessPriorityClass.High : p == "above" ? ProcessPriorityClass.AboveNormal : (ProcessPriorityClass?)null; }
        string PriorityLine(Game g, GameData d)
        {
            if (PriorityClassOf(d.Priority) == null) return null;
            return KernelAc(g) ? "•  CPU priority left alone (kernel-level anti-cheat)" : "•  CPU priority " + (d.Priority == "high" ? "High" : "Above normal");
        }
        List<string> PriorityOnStart(Game g, GameData d)
        {
            var said = new List<string>(); var cls = PriorityClassOf(d.Priority); if (cls == null) return said;
            var ac = AcOf(g, true); var kernel = ac == null ? new List<AntiCheat.Found>() : ac.Where(f => f.Kernel).ToList();
            if (kernel.Count > 0) { said.Add("CPU priority left alone - " + kernel[0].Name + " is kernel-level anti-cheat"); return said; }
            prioDone[g.Id] = new HashSet<int>();
            var r = ApplyPriority(g, cls.Value);
            if (r != null) said.Add(r);
            if (!Snap.On)   // once more in 20 seconds, for a game that started through a small launcher
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
                t.Tick += (s, e) => { t.Stop(); if (IsRunning(g)) { var r2 = ApplyPriority(g, cls.Value); if (r2 != null && r2.StartsWith("CPU priority") ) Status(g.Name + ": " + r2 + "."); } };
                t.Start();
            }
            return said;
        }
        // returns what was done (null = nothing new)
        public string ApplyPriority(Game g, ProcessPriorityClass cls)
        {
            HashSet<int> done; if (!prioDone.TryGetValue(g.Id, out done)) { done = new HashSet<int>(); prioDone[g.Id] = done; }
            var dirs = new[] { g }.Concat(g.Alts).Where(c => !string.IsNullOrEmpty(c.InstallDir)).Select(c => c.InstallDir.TrimEnd('\\') + "\\").ToList();
            if (dirs.Count == 0) return null;
            int set = 0, denied = 0;
            foreach (var p in Tracker.Processes())
            {
                if (p.Path == null || done.Contains(p.Id) || !dirs.Any(x => p.Path.StartsWith(x, StringComparison.OrdinalIgnoreCase))) continue;
                if (Tracker.IsHelper(p.Name) || AntiCheat.IsAntiCheatExe(p.Name) || AntiCheat.IsAntiCheatExe(System.IO.Path.GetFileName(p.Path))) continue;   // never the anti-cheat or crash helpers
                var err = SetPriority(p.Id, cls); done.Add(p.Id);
                if (err == null) set++; else denied++;
            }
            var word = cls == ProcessPriorityClass.High ? "High" : "Above normal";
            if (set > 0) return "CPU priority " + word;
            if (denied > 0) return "couldn't set the CPU priority (the game runs as administrator)";
            return null;
        }
    }
}
