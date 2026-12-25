// Hallow Hub v2.47 - checks that nothing stays "Playing" after a game closes, run by --snap into playing-247-checks.txt. Made-up
// processes and the test library only; nothing on the PC is read, started or changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HallowHub
{
    public partial class HubWindow
    {
        string Checks247()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepProcs = Tracker.Processes; var keepSel = sel; var keepGames = games; var keepStop = tracker.Stopped; var keepDir = new Dictionary<Game, string>(); bool keepDisc = S.DiscordOnStart; string testId = null; GameData keepData = null;
            // every Game object made anew, as a rescan does
            Action rescan = () => { var copy = games.Select(g => Again(g)).ToList(); Apply(copy); };
            Func<Game, bool> side = g => sideRows.ContainsKey(g.Id) && sideRows[g.Id].Any(r => AllText(r).Contains("Playing"));
            Func<bool> page = () => ((playBtn.Content as string) ?? AllText(playBtn)).Contains("Playing") || AllText(heroFacts).Contains("Playing now");
            Func<bool> cont = () => AllText(contRow).Contains("Playing");
            try
            {
                var dir = @"C:\Hallow Hub test\Playing 247"; var g0 = games.First(x => x.Alts.Count == 0 && !S.For(x.Id).Hidden && !x.NotInstalled); var id = g0.Id;
                keepDir[g0] = g0.InstallDir; testId = id; keepData = S.For(id); S.Games[id] = new GameData(); S.DiscordOnStart = false;   // no presets, companions, sessions or posts
                g0.InstallDir = dir; S.Filter = "all"; RebuildGrid(); Select(g0);
                Func<Game> G = () => games.First(x => x.Id == id);
                var on = new List<Tracker.Proc> { new Tracker.Proc { Id = 4242, Name = "Game247", Path = dir + @"\Game247.exe" } }; var off = new List<Tracker.Proc>();
                Action<List<Tracker.Proc>> poll = p => { Tracker.Processes = () => p; PollGames(); };

                poll(off); poll(off); ok(!side(G()) && !page(), "before: not playing");
                poll(on); ok(side(G()) && page() && cont(), "a game starts: Playing in the game list, on its page and under continue playing");
                poll(off); ok(side(G()) && IsRunning(G()), "gone once: may be restarting itself, still Playing");
                poll(off); ok(!side(G()) && !page() && !cont() && !IsRunning(G()), "closed: all three stop saying Playing");

                poll(on); var before = G(); rescan();
                ok(!ReferenceEquals(before, G()) && side(G()) && page(), "a rescan while it runs makes new game objects; still Playing");
                poll(off); poll(off);
                ok(!side(G()), "closed after a rescan: the game list stops saying Playing");
                ok(!page(), "closed after a rescan: its page goes back to Play");
                ok(!cont() && cards.ContainsKey(id), "closed after a rescan: continue playing too");

                // another game's page open meanwhile
                var other = games.First(x => x.Id != id && !S.For(x.Id).Hidden && !x.NotInstalled);
                poll(on); Select(other); poll(off); poll(off); ok(!side(G()) && IsSel(other), "another game's page open: the list still follows, the page stays where it was");

                // a step that fails while the game closes
                poll(on); Select(G()); ok(side(G()) && page(), "started again");
                tracker.Stopped = (g, t) => { throw new InvalidOperationException("made-up failure"); };
                poll(off); poll(off); tracker.Stopped = keepStop;
                ok(!side(G()) && !page(), "a step that fails while it closes: the view still catches up");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                tracker.Stopped = keepStop; Tracker.Processes = keepProcs; tracker.Now.Clear(); drawnPlaying = ""; S.DiscordOnStart = keepDisc; if (testId != null) S.Games[testId] = keepData;
                foreach (var kv in keepDir) kv.Key.InstallDir = kv.Value;
                Apply(keepGames); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
        static readonly System.Reflection.MethodInfo cloneGame = typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static Game Again(Game g)
        {
            var c = (Game)cloneGame.Invoke(g, null); c.Alts = g.Alts.Select(Again).ToList(); foreach (var a in c.Alts) a.Parent = c; return c;
        }
    }
}
