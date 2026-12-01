// Hallow Hub v2.32 - checks for updating games from Hub, run by --snap into games-232-checks.txt ("ok" / "FAIL" per line, the
// count at the end). Made-up appmanifest text and the made-up test library only; the launcher is a stub that records what would
// open - no Steam, Epic or other launcher link is ever opened, and no game is started.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace HallowHub
{
    public partial class HubWindow
    {
        public string Checks232()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var realOpen = GameUpdates.Open; var opened = new List<string>();
            var keepUbi = GameUpdates.UbisoftClient; var keepAsk = askUpdate; var keepRun = snapRunning; var keepFilter = S.Filter; var keepSel = sel;
            var keepFlags = AllCopies().ToDictionary(c => c, c => new object[] { c.NeedsUpdate, c.Updating, c.UpdatePaused, c.Progress });
            try
            {
                GameUpdates.Open = (t, ar) => { opened.Add((t + " " + ar).Trim()); return null; };
                // ---- reading Steam's appmanifest (made-up text)
                Func<string, Game> acf = body => { var g = new Game { Id = "steam:1", Source = "steam" }; Library.SteamState(g, "\"AppState\"\n{\n" + body + "\n}", DateTime.Now, DateTime.Now); return g; };   // v2.33: a manifest Steam is writing now (games-233-checks has the stopped cases)
                var a = acf("\"StateFlags\" \"4\"");
                ok(!a.NeedsUpdate && !a.Updating && !a.UpdatePaused, "Steam: StateFlags 4 (installed) - no update");
                a = acf("\"StateFlags\" \"6\"");
                ok(a.NeedsUpdate && !a.Updating, "Steam: StateFlags 6 - update waiting");
                a = acf("\"StateFlags\" \"1026\"\n\"BytesToDownload\" \"4000\"\n\"BytesDownloaded\" \"1000\"");
                ok(a.Updating && !a.NeedsUpdate && Math.Abs(a.Progress - 0.25) < 1e-9 && a.BytesTotal == 4000 && a.BytesDone == 1000, "Steam: StateFlags 1026 with bytes - updating 25%, 1000 of 4000 bytes");
                a = acf("\"StateFlags\" \"518\"\n\"BytesToDownload\" \"100\"\n\"BytesDownloaded\" \"40\"");
                ok(a.UpdatePaused && a.NeedsUpdate && !a.Updating && Math.Abs(a.Progress - 0.4) < 1e-9, "Steam: StateFlags 518 (paused) - waiting at 40%, not 'updating'");
                a = acf("\"StateFlags\" \"4\"\n\"BytesToDownload\" \"500\"\n\"BytesDownloaded\" \"500\"");
                ok(!a.NeedsUpdate && !a.Updating, "Steam: a finished download (bytes equal) - no update");
                a = acf("\"StateFlags\" \"6\"\n\"BytesToDownload\" \"500\"\n\"BytesDownloaded\" \"20\"");
                ok(a.Updating && !a.NeedsUpdate, "Steam: bytes still coming in (manifest just written) without the started flag - updating");
                // ---- what Update does per store
                var steam = GameUpdates.Plan(new Game { Id = "steam:5", Source = "steam", Launch = "steam://rungameid/5" });
                ok(steam.Target == "steam://open/downloads" && steam.Says == "Opens Steam's Downloads - Steam updates it" && steam.Detects && steam.Tip.Contains("Steam decides when it downloads"), "Steam: opens Steam's Downloads, says so, and is honest that Steam starts it");
                var epic = GameUpdates.Plan(new Game { Id = "epic:Demo", Source = "epic", Launch = "com.epicgames.launcher://apps/Demo?action=launch&silent=true" });
                ok(epic.Target == "com.epicgames.launcher://library" && epic.Says.StartsWith("Opens your Epic library") && !epic.Detects, "Epic: opens your library (never its action=launch link)");
                var bn = GameUpdates.Plan(new Game { Id = "bnet:Demo", Source = "battlenet", Launch = @"C:\Demo\Battle.net\Battle.net.exe", Args = "--exec=\"launch Pro\"", InstallDir = @"C:\Demo\Game" });
                ok(bn.Target == @"C:\Demo\Battle.net\Battle.net.exe" && bn.Args == "" && bn.Says.StartsWith("Opens Battle.net"), "Battle.net: opens Battle.net.exe with no --exec (the game isn't started)");
                var bn2 = GameUpdates.Plan(new Game { Id = "bnet:Odd", Source = "battlenet", Launch = @"C:\Demo\Game\game.exe", Args = "", InstallDir = @"C:\Demo\Game" });
                ok(bn2.Target == null && bn2.Says.StartsWith("Open Battle.net to update it"), "Battle.net: without Battle.net.exe Hub never starts the game's own exe");
                var ea = GameUpdates.Plan(new Game { Id = "ea:demo", Source = "ea", Launch = @"C:\Demo\EA\game.exe", InstallDir = @"C:\Demo\EA" });
                ok(ea.Target == "origin2://library/open" && ea.Says.Contains("EA app"), "EA app: opens its library (origin2://library/open)");
                GameUpdates.UbisoftClient = () => @"C:\Demo\Ubisoft Game Launcher\UbisoftConnect.exe";
                var ubi = GameUpdates.Plan(new Game { Id = "ubi:4", Source = "ubisoft", Launch = "uplay://launch/4/0", InstallDir = @"C:\Demo\Ubi" });
                GameUpdates.UbisoftClient = () => null;
                var ubi2 = GameUpdates.Plan(new Game { Id = "ubi:4", Source = "ubisoft", Launch = "uplay://launch/4/0", InstallDir = @"C:\Demo\Ubi" });
                ok(ubi.Target.EndsWith("UbisoftConnect.exe") && ubi2.Target == null && ubi2.Says.Contains("couldn't find"), "Ubisoft: opens Ubisoft Connect (never uplay://launch); not found - says so");
                var gog = GameUpdates.Plan(new Game { Id = "gog:1207658924", Source = "gog", Launch = @"C:\Demo\GOG\game.exe", InstallDir = @"C:\Demo\GOG" });
                ok(gog.Target == "goggalaxy://openGameView/1207658924" && gog.Says.Contains("GOG Galaxy"), "GOG: opens the game's page in GOG Galaxy");
                var xb = GameUpdates.Plan(new Game { Id = "xbox:Demo", Source = "xbox", Launch = "shell:AppsFolder\\Demo!App" });
                ok(xb.Target == "ms-windows-store://downloadsandupdates" && xb.Says.Contains("Microsoft Store"), "Xbox: opens the Microsoft Store's Downloads (never the game's AppsFolder link)");
                var riot = GameUpdates.Plan(new Game { Id = "riot:valorant", Source = "riot", Launch = @"C:\Demo\Riot\RiotClientServices.exe", Args = "--launch-product=valorant" });
                var cus = GameUpdates.Plan(new Game { Id = "custom:x", Source = "custom", Launch = @"C:\Demo\x.exe" });
                var rom = GameUpdates.Plan(new Game { Id = "rom:x", Source = "rom" });
                ok(riot.Target == null && cus.Target == null && rom.Target == null && riot.Says.Contains("Riot Client"), "Riot, added games and ROMs: nothing to hand over, and the reason on screen");
                ok(new[] { steam, epic, bn, ea, ubi, gog, xb }.All(p => GameUpdates.Safe(p, null)), "every store's Update link passes the safety check");
                ok(!GameUpdates.Safe(new UpdatePlan { Target = "steam://rungameid/5" }, null) && !GameUpdates.Safe(new UpdatePlan { Target = "steam://validate/5" }, null) &&
                    !GameUpdates.Safe(new UpdatePlan { Target = "com.epicgames.launcher://apps/x?action=launch" }, null) &&
                    !GameUpdates.Safe(new UpdatePlan { Target = @"C:\Demo\Game\game.exe" }, new Game { InstallDir = @"C:\Demo\Game" }), "safety: links that start or validate a game, and exes in the game's folder, are refused");
                ok(GameUpdates.Bytes(1400L << 20, 3L << 30) == "1.4 of 3.0 GB" && GameUpdates.Bytes(360L << 20, 1200L << 20) == "360 MB of 1.2 GB" && GameUpdates.Bytes(1, 0) == null, "bytes in words (" + GameUpdates.Bytes(1400L << 20, 3L << 30) + ", " + GameUpdates.Bytes(360L << 20, 1200L << 20) + ")");
                // ---- in Hub (the made-up library; the launcher is the stub above)
                Func<string, Game> G = n => games.First(x => x.Name == n);
                Game pines = G("Hollow Pines"), ember = G("Ember Road"), tide = G("Tidecaller"), moon = G("Moonlit Market"), quiet = G("Quiet Signal"), delta = G("Delta Shift");
                updateAfter.Clear(); updateAfterGame = null; snapRunning = null; handedOff.Clear();
                ok(GameUpdates.State(ember) == "Update paused at 30%  \u00B7  360 MB of 1.2 GB" && GameUpdates.State(tide).StartsWith("Updating 42%  \u00B7  1.3 of 3.0 GB"), "the page's words: " + GameUpdates.State(ember) + " | " + GameUpdates.State(tide));
                Select(pines);
                ok(updBox.Visibility == System.Windows.Visibility.Visible && AllText(updBox).Contains("Opens Steam's Downloads - Steam updates it") && AllText(updBox).Contains("Update"), "game page: Update and what it does (" + AllText(updBox) + ")");
                opened.Clear(); RequestUpdate(new[] { pines }, false);
                ok(opened.SequenceEqual(new[] { "steam://open/downloads" }) && statusText.Text.Contains("Opened Steam's Downloads") && handedOff.ContainsKey(pines.Id), "Update: one hand-off to Steam's Downloads (" + statusText.Text + ")");
                opened.Clear(); RequestUpdate(new[] { tide }, false);
                ok(opened.Count == 0 && statusText.Text.StartsWith("Nothing to update"), "Update on a game that's already updating opens nothing");
                S.Filter = "upd"; RebuildChips(); RebuildGrid();
                ok(updAllBar.Visibility == System.Windows.Visibility.Visible && AllText(updAllBar).Contains("Update all (2)") && AllText(updAllBar).Contains("1 updating"), "Needs update: Update all (2) - waiting and updating counted (" + AllText(updAllBar) + ")");
                opened.Clear(); RequestUpdate(Visible().Where(x => HasUpdate(x)).ToList(), false);
                ok(opened.SequenceEqual(new[] { "steam://open/downloads" }) && statusText.Text.Contains("Steam updates 2 games there"), "Update all: Steam's Downloads opens once for 2 games (" + statusText.Text + ")");
                S.Filter = "all"; RebuildChips(); RebuildGrid();
                // a game running: ask, queue, nothing opens until it closes
                snapRunning = "Delta Shift"; string asked = null;
                askUpdate = (t, ti) => { asked = t; return false; }; opened.Clear(); RequestUpdate(new[] { pines }, false);
                ok(asked != null && asked.Contains("Delta Shift is running") && opened.Count == 0 && updateAfter.Count == 0, "while a game runs: asks first; No - nothing queued, nothing opened");
                askUpdate = (t, ti) => true; RequestUpdate(new[] { pines }, false); Select(pines);
                ok(opened.Count == 0 && updateAfter.Contains(pines.Id) && AllText(updBox).Contains("Updates after you close Delta Shift"), "Yes - queued until Delta Shift closes (" + AllText(updBox) + ")");
                ok(AllText(cards[pines.Id]).Contains("AFTER GAME") && statusText.Text.Contains("after you close Delta Shift"), "the card says AFTER GAME, the bottom bar says why");
                UpdatesAfterGame();
                ok(opened.Count == 0 && updateAfter.Count == 1, "another check while it still runs - still waiting");
                snapRunning = null; UpdatesAfterGame();
                ok(opened.SequenceEqual(new[] { "steam://open/downloads" }) && updateAfter.Count == 0 && updateAfterGame == null, "Delta Shift closed - handed to Steam's Downloads once, queue empty");
                snapRunning = "Delta Shift"; RequestUpdate(new[] { pines }, false); CancelQueued(pines);
                ok(updateAfter.Count == 0 && statusText.Text.StartsWith("Not updating"), "Cancel takes it off the queue");
                snapRunning = null;
                // other stores: Check for updates in <store>
                opened.Clear(); RequestUpdate(new[] { moon }, true);
                ok(opened.SequenceEqual(new[] { "com.epicgames.launcher://library" }) && statusText.Text.Contains("your Epic library"), "Epic game: Check for updates opens your Epic library (" + statusText.Text + ")");
                opened.Clear(); RequestUpdate(new[] { quiet }, true);
                ok(opened.Count == 0 && statusText.Text.Contains("doesn't know where"), "a game you added: nothing opens, it says why");
                Func<Game, List<string>> heads = g => Menu(g).Items.OfType<MenuItem>().Select(m => m.Header as string).ToList();
                var hp = heads(pines); var hm = heads(moon); var hd = heads(delta); var hq = heads(quiet); var ht = heads(tide);
                ok(hp.Count > 1 && hp[1] == "Update - Opens Steam's Downloads, Steam updates it", "menu: Update under Play (" + (hp.Count > 1 ? hp[1] : "") + ")");
                ok(hm.Contains("Check for updates in Epic Games") && !hd.Any(h => h.StartsWith("Update") || h.StartsWith("Check for updates")) && !hq.Any(h => h.StartsWith("Check for updates")) && !ht.Any(h => h.StartsWith("Update -")),
                    "menu: Check for updates in Epic Games; nothing for a Steam game without one, an added game or one updating");
                // done: the badge goes and it says so
                var before = new Dictionary<string, bool> { { pines.Id, true } }; pines.NeedsUpdate = false;
                NoteUpdatesDone(before); RebuildChips(); RebuildGrid();
                ok(statusText.Text == "Hollow Pines is up to date." && !AllText(cards[pines.Id]).Contains("UPDATE") && !handedOff.ContainsKey(pines.Id), "update done: the badge is gone and Hub says so once");
                // the real hand-off records only in --snap / tests
                GameUpdates.Open = realOpen; int n0 = GameUpdates.Opened.Count; var err = GameUpdates.Open("steam://open/downloads", "");
                ok(err == null && GameUpdates.Opened.Count == n0 + 1, "in --snap the launcher is never opened - the link is only recorded");
                ok(new Version(typeof(Program).Assembly.GetName().Version.ToString()) >= new Version(2, 32), "version 2.32 or later (" + typeof(Program).Assembly.GetName().Version + ")");   // v2.33: games-233-checks has the exact version
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                GameUpdates.Open = realOpen; GameUpdates.UbisoftClient = keepUbi; askUpdate = keepAsk; snapRunning = keepRun; updateAfter.Clear(); updateAfterGame = null; handedOff.Clear();
                foreach (var kv in keepFlags) { kv.Key.NeedsUpdate = (bool)kv.Value[0]; kv.Key.Updating = (bool)kv.Value[1]; kv.Key.UpdatePaused = (bool)kv.Value[2]; kv.Key.Progress = (double)kv.Value[3]; }
                S.Filter = keepFilter; RebuildChips(); RebuildGrid(); if (keepSel != null) Select(keepSel);
            }
            lines.Add(""); lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines);
        }
        // every TextBlock's text under an element (checks only)
        static string AllText(System.Windows.DependencyObject o)
        {
            var parts = new List<string>(); var tb = o as TextBlock; if (tb != null && !string.IsNullOrEmpty(tb.Text)) parts.Add(tb.Text);
            var cc = o as ContentControl; if (cc != null && cc.Content is string) parts.Add((string)cc.Content);
            foreach (var ch in System.Windows.LogicalTreeHelper.GetChildren(o)) { var d = ch as System.Windows.DependencyObject; if (d != null) parts.Add(AllText(d)); }
            return string.Join(" ", parts.Where(p => p.Length > 0));
        }
    }
}
