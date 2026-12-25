// Hallow Hub v2.47 - checks for Remove (Removal.cs), run by --snap into remove-247-checks.txt. What would open is only recorded; no
// launcher, uninstaller or folder is opened and nothing is deleted.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace HallowHub
{
    public partial class HubWindow
    {
        string RemoveChecks247()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keepOpen = GameUpdates.Open; var keepEx = Removal.Exists; var keepItch = Removal.ItchApp; var keepShown = HallowDialog.Shown; var keepOff = HallowDialog.Offscreen; var keepGames = games; var keepSel = sel; var keepVis = storagePanel.Visibility;
            var opened = new List<string>(); string openErr = null;
            try
            {
                GameUpdates.Open = (t, a) => { opened.Add((t + " " + a).Trim()); return openErr; }; Removal.Exists = p => true;
                Func<string, string, string, Game> mk = (id, src, un) => new Game { Id = id, Name = "Test " + src, Source = src, Uninstall = un, InstallDir = System.IO.Path.GetTempPath().TrimEnd('\\'), Drive = "C:", SizeBytes = 2L << 30 };
                var ea = mk("ea:testgame", "ea", "\"C:\\Program Files\\EA Games\\Test Game\\__Installer\\Cleanup.exe\" uninstall_game -autologging");
                var riot = mk("riot:valorant", "riot", "\"C:\\Riot Games\\Riot Client\\RiotClientServices.exe\" --uninstall-product=valorant --uninstall-patchline=live");
                var gog = mk("gog:1207", "gog", "\"D:\\GOG\\Test\\unins000.exe\""); var ubi = mk("ubi:635", "ubisoft", null); var steam = mk("steam:42", "steam", null);
                var bnet = mk("battlenet:x", "battlenet", "\"C:\\ProgramData\\Battle.net\\Agent\\Blizzard Uninstaller.exe\" --lang=enUS --uid=x"); var epic = mk("epic:App", "epic", null); var itch = mk("itch:5146", "itch", null);

                Func<Game, string> to = g => { var p = Removal.Plan(g); return (p.Target + " " + p.Args).Trim(); };
                ok(to(ea) == "C:\\Program Files\\EA Games\\Test Game\\__Installer\\Cleanup.exe uninstall_game -autologging" && Removal.Plan(ea).Button == "Uninstall", "EA app: its own uninstaller - " + to(ea));
                ok(to(riot) == "C:\\Riot Games\\Riot Client\\RiotClientServices.exe --uninstall-product=valorant --uninstall-patchline=live", "Riot: the Riot Client's uninstall");
                ok(to(gog) == "D:\\GOG\\Test\\unins000.exe" && to(ubi) == "uplay://uninstall/635" && to(steam) == "steam://uninstall/42" && to(bnet).EndsWith("Blizzard Uninstaller.exe --lang=enUS --uid=x"), "GOG, Ubisoft, Steam and Battle.net: each its own");
                ok(to(itch) == "itch://games/5146" && Removal.Plan(itch).Button == "Open the itch app" && Removal.Plan(epic).Button == "Open Epic Games", "itch.io and Epic can't be uninstalled from outside: the button says it opens their app");
                Removal.Exists = p => false;
                ok(to(ea) == "origin2://library/open" && Removal.Plan(ea).Button == "Open the EA app" && Removal.Plan(ea).Next.Contains("Uninstall"), "EA, uninstaller missing: opens the EA app's library instead");
                ok(Removal.Plan(bnet).Target == null && Removal.Plan(bnet).How.Contains("Uninstall it in Battle.net"), "Battle.net, uninstaller missing: says where to do it");
                Removal.Exists = p => true;
                ok(Removal.Plan(mk("ea:bad", "ea", "MsiExec.exe /X{1}")).Target == "origin2://library/open", "an uninstall command without a full path is never run");
                ok(new[] { "steam", "epic", "battlenet", "ea", "ubisoft", "gog", "riot", "xbox", "itch", "amazon", "rockstar" }.All(s => !Removal.Plan(mk("x:1", s, "\"C:\\a\\b.exe\"")).FromHub), "every store Hub knows has its own way");

                Removal.ItchApp = () => false; ok(to(itch) == "explorer.exe /select,\"" + itch.InstallDir + "\"" && Removal.Plan(itch).Button == "Show its folder" && Removal.Plan(itch).How.Contains("isn't on this PC"), "itch.io, the itch app gone: shows the game's folder to delete, and says why"); Removal.ItchApp = keepItch;

                // through the page: click Remove, answer the question
                var lib = keepGames.ToList(); lib.Add(ea); lib.Add(itch); Apply(lib); FillStorage(); storagePanel.Visibility = Visibility.Visible;
                Func<string, Button> btn = src => Under(storageBody).OfType<Button>().First(b => (b.Content as string) == "Remove" && ((string)b.ToolTip) == "Uninstall through " + src);
                Action<string> click = src => btn(src).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                HallowDialog.Offscreen = true; string[] labels = null; int press = 1;
                HallowDialog.Shown = d => { labels = d.Labels; d.Press(press); };
                opened.Clear(); click("EA app"); ok(opened.Count == 0 && labels[0] == "Uninstall" && going.Count == 0, "Remove on an EA game, Keep it: nothing opens");
                press = 0; click("EA app"); ok(opened.Count == 1 && opened[0].Contains("Cleanup.exe uninstall_game") && going.ContainsKey("ea:testgame"), "Uninstall: EA's uninstaller opens, once");
                ok(games.Contains(ea) && AllText(storageBody).Contains("Hub is watching for it"), "it stays on the list until it's gone, and says Hub is watching");
                click("itch.io"); ok(labels[0] == "Open the itch app" && opened.Last() == "itch://games/5146", "Remove on an itch.io game opens its page in the itch app (did nothing before)");
                openErr = "that launcher isn't installed"; var shown = new List<string>(); HallowDialog.Shown = d => { shown.Add(d.Title + " / " + d.Text); d.Press(0); };
                going.Clear(); click("itch.io"); ok(shown.Count == 2 && shown[1].Contains("Couldn't") && shown[1].Contains("isn't installed") && going.Count == 0, "a launcher that doesn't open: said in a box, not only in the bottom line");
                openErr = null;

                // the game is gone after a rescan
                StartUninstall(ea); StartUninstall(itch); var less = keepGames.ToList(); less.Add(itch); Apply(less);
                ok(!going.ContainsKey(ea.Id) && going.ContainsKey(itch.Id) && statusText.Text.StartsWith("Test ea is uninstalled"), "gone: \"" + statusText.Text + "\", the other one is still watched");
                ok(!AllText(storageBody).Contains("Test ea") && AllText(storageBody).Contains("Test itch"), "the open Storage page drops it by itself");

                // running: not offered
                shown.Clear(); int had = opened.Count; tracker.Now[itch.Id] = new Tracker.Running { Game = itch, Since = DateTime.Now, LastCount = DateTime.Now };
                Uninstall(itch); tracker.Now.Clear();
                ok(shown.Count == 1 && shown[0].Contains("is running") && opened.Count == had, "a running game: close it first, nothing opens");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                GameUpdates.Open = keepOpen; Removal.Exists = keepEx; Removal.ItchApp = keepItch; HallowDialog.Shown = keepShown; HallowDialog.Offscreen = keepOff; going.Clear(); tracker.Now.Clear(); storagePanel.Visibility = keepVis;
                Apply(keepGames); if (keepSel != null) Select(games.FirstOrDefault(x => x.Id == keepSel.Id) ?? keepSel);
            }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
        static IEnumerable<DependencyObject> Under(DependencyObject o)
        {
            foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { yield return c; foreach (var x in Under(c)) yield return x; }
        }
    }
}
