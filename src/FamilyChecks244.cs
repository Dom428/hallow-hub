// Hallow Hub v2.44 - checks for Mixer 3.31's Hush, Vault 1.18's versions, Clips 1.18's library and Setup 1.18's --install, run by --snap
// into family-244-checks.txt, plus snapshots: the cards (cards-244*.png), the versions dialog (vault-versions-244*.png) and the game page's
// Saves card (saves-244*.png). Made-up statuses in memory; the two pipe round trips talk to made-up Mixer / Vault pipes (".test" names,
// only while HALLOW_FAMILY_TEST is set) - no real app, file or setting of this PC is touched.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    public static class FamilyChecks244
    {
        static Dictionary<string, object> Raw(string json) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        public static Dictionary<string, object> St(string app, string json) { return FamilyBoard.Safe(app, Raw(json)); }
        public static AppCard Card(string app, string json) { return FamilyBoard.Describe(app, true, true, null, St(app, json), null); }
        public static readonly DateTime Now = new DateTime(2026, 12, 23, 21, 0, 0, DateTimeKind.Local);
        static string Iso(DateTime t) { return t.ToString("yyyy-MM-ddTHH:mm:ss"); }

        public const string MixerOld = "{\"running\":true,\"version\":\"3.30\",\"spotifyAdMuted\":false,\"adsMutedToday\":3}";
        public const string MixerOn = "{\"running\":true,\"version\":\"3.31\",\"spotifyAdMuted\":false,\"adsMutedToday\":3,\"hushed\":false,\"hushedChannels\":[]}";
        public const string MixerHushed = "{\"running\":true,\"version\":\"3.31\",\"spotifyAdMuted\":false,\"adsMutedToday\":3,\"hushed\":true,\"hushedChannels\":[\"game\",\"music\",\"other\"]}";
        public const string VaultOld = "{\"running\":true,\"version\":\"1.6\",\"busy\":false,\"games\":[{\"name\":\"Hollow Pines\"},{\"name\":\"Delta Shift\"}]}";
        public static string VaultNew(bool failed)
        {
            return "{\"running\":true,\"version\":\"1.18\",\"busy\":false,\"lastBackupAt\":\"" + Iso(Now.AddHours(-2)) + "\",\"lastBackupOk\":" + (failed ? "false" : "true") + ",\"games\":["
                + "{\"name\":\"Hollow Pines\",\"installDir\":\"D:\\\\Games\\\\Hollow Pines\",\"lastBackup\":\"" + Iso(Now.AddHours(-2)) + "\",\"versions\":12,\"sizeBytes\":356515840,\"off\":false,\"pinned\":2,\"alarm\":false,\"check\":\"ok\"},"
                + "{\"name\":\"Delta Shift\",\"lastBackup\":\"" + Iso(Now.AddDays(-3)) + "\",\"versions\":4,\"sizeBytes\":52428800,\"off\":false,\"pinned\":0,\"alarm\":false},"
                + "{\"name\":\"Starfall Rangers\",\"lastBackup\":null,\"versions\":0,\"sizeBytes\":0,\"off\":false,\"pinned\":0,\"alarm\":false},"
                + "{\"name\":\"Lethal Orbit\",\"lastBackup\":\"" + Iso(Now.AddDays(-40)) + "\",\"versions\":2,\"sizeBytes\":10485760,\"off\":true,\"pinned\":0,\"alarm\":false},"
                + "{\"name\":\"C:\\\\Users\\\\someone\\\\secret\",\"versions\":1},{\"name\":\"Moonlit Market\",\"lastBackup\":\"" + Iso(Now.AddDays(-1)) + "\",\"versions\":3,\"sizeBytes\":2097152000,\"pinned\":0,\"alarm\":true}]}";
        }
        public static string Versions(string game)
        {
            var sb = new StringBuilder("ok {\"game\":\"" + game + "\",\"versions\":[");
            for (int i = 0; i < 12; i++)
                sb.Append((i > 0 ? "," : "") + "{\"file\":\"2026-12-" + (23 - i).ToString("00") + "_2100.zip\",\"when\":\"" + Iso(Now.AddHours(-2 - i * 26)) + "\",\"bytes\":" + (29000000 + i * 31337) + ",\"reason\":\"" + (i == 0 ? "Hollow Pines closed" : i == 1 ? "!you asked" : i % 3 == 0 ? "every 6 hours" : "Hollow Pines closed")
                    + "\",\"pinned\":" + (i == 2 || i == 7 ? "true" : "false") + ",\"note\":" + (i == 2 ? "\"Before the final boss \\u0007 - all side quests done\"" : "null") + ",\"check\":" + (i == 0 ? "\"ok\"" : i == 5 ? "\"damaged\"" : "null") + "}");
            return sb.Append("]}").ToString();
        }
        public static string ClipsOld() { return "{\"recording\":true,\"seconds\":60,\"clips\":[{\"file\":\"x.mp4\",\"time\":\"" + Iso(Now.AddHours(-1)) + "\"}]}"; }
        public static string ClipsNew(string space, int n, double free)
        {
            return "{\"recording\":true,\"seconds\":60,\"version\":\"1.18\",\"library\":{\"clips\":" + n + ",\"bytes\":19756849561,\"favorites\":12,\"damaged\":" + (n > 0 ? 2 : 0) + ",\"freeBytes\":" + free.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"space\":\"" + space + "\",\"sort\":\"new\"},"
                + "\"clips\":[" + (n > 0 ? "{\"file\":\"D:\\\\Clips\\\\a.mp4\",\"time\":\"" + Iso(Now.AddHours(-5)) + "\",\"title\":\"ace\"},{\"file\":\"D:\\\\Clips\\\\b.mp4\",\"time\":\"" + Iso(Now.AddHours(-2)) + "\"}" : "") + "]}";
        }

        // a made-up family app on its ".test" pipe: answers each line with answer(line) and remembers what it was asked
        public class FakePipe : IDisposable
        {
            public readonly List<string> Got = new List<string>(); volatile bool stop; volatile NamedPipeServerStream cur; readonly Thread t; readonly string name; readonly Func<string, string> answer;
            public FakePipe(string app, Func<string, string> answer)
            {
                this.answer = answer; name = Family.PipeName(app);
                t = new Thread(Loop) { IsBackground = true, Name = "fake " + app + " (checks)" }; t.Start();
                for (int i = 0; i < 40 && !Family.Running(app); i++) Thread.Sleep(50);
            }
            void Loop()
            {
                while (!stop)
                {
                    try
                    {
                        using (var s = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte))
                        {
                            cur = s; if (stop) return;
                            s.WaitForConnection(); if (stop) return;
                            var buf = new List<byte>(); int b;
                            while ((b = s.ReadByte()) >= 0 && b != '\n' && buf.Count < 4096) buf.Add((byte)b);
                            var line = Encoding.UTF8.GetString(buf.ToArray()).Trim(); lock (Got) Got.Add(line);
                            var r = Encoding.UTF8.GetBytes(answer(line) + "\n"); s.Write(r, 0, r.Length); s.Flush();
                            try { s.WaitForPipeDrain(); } catch { }
                        }
                    }
                    catch { Thread.Sleep(50); }
                }
            }
            public void Dispose()
            {
                stop = true;
                try { var c0 = cur; if (c0 != null) c0.Dispose(); } catch { }
                try { using (var c = new NamedPipeClientStream(".", name, PipeDirection.InOut)) c.Connect(500); } catch { }
                t.Join(2000);
            }
        }

        // stand-in names no Hallow app uses: the line Hub sends is what's checked, and even outside a test folder nothing real can answer
        const string MixerStandIn = "HubCheck244Mixer", VaultStandIn = "HubCheck244Vault";
        public static string Run()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            var keep = FamilyBoard.ClipsNow;
            try
            {
                FamilyBoard.ClipsNow = Now;
                // ---- Mixer
                var mo = Card("Mixer", MixerOld);
                ok(mo.Line == "Running" && mo.Sub == "3 ads muted today" && !mo.Actions.Any(a => a.Line != null && a.Line.StartsWith("hush")) && mo.Tip == null, "Mixer 3.30: as before - no Hush (" + mo.Line + " / " + mo.Sub + ")");
                var mn = Card("Mixer", MixerOn);
                ok(mn.Line == "Running" && mn.Sub == "3 ads muted today" && mn.Actions.Any(a => a.Label == "Hush" && a.Kind == "pipe" && a.Line == "hush on" && !a.IconOnly), "Mixer 3.31, not hushed: a Hush button (hush on)");
                ok(mn.Tip.Contains("Ctrl+Alt+H"), "Mixer 3.31: the tooltip says what Hush does");
                var mh = Card("Mixer", MixerHushed);
                ok(mh.Line == "Hushed - only Chat plays" && mh.LineLevel == 2 && mh.Sub == "Game, Music and System muted by Hush", "Mixer hushed: on the card with what Hush muted (" + mh.Sub + ")");
                ok(mh.Actions.Any(a => a.Label == "Bring sound back" && a.Line == "hush off") && !mh.Actions.Any(a => a.Label == "Hush"), "Mixer hushed: Bring sound back (hush off)");
                ok(mh.Tip.Contains("3 ads muted today") && mh.Tip.Contains("only what Hush muted"), "Mixer hushed: ads today and the undo rule in the tooltip");
                ok(Card("Mixer", MixerHushed.Replace("[\"game\",\"music\",\"other\"]", "[]")).Sub == "Nothing needed muting - Chat stays on", "Mixer hushed with nothing to mute");
                var mf = St("Mixer", "{\"hushed\":\"yes\",\"hushedChannels\":[\"game\",\"C:\\\\x\",5,\"discord.exe\",\"game\"],\"nowPlaying\":{\"title\":\"Song\"}}");
                ok(!mf.ContainsKey("hushed") && ((List<string>)mf["hushedChannels"]).SequenceEqual(new[] { "game" }) && !mf.ContainsKey("nowPlaying"), "Mixer: the filter keeps a true/false and Mixer's channel words only (never what plays)");
                ok(FamilyBoard.MixerHushText("ok {\"msg\":\"Hushed: Game, Music muted - Chat stays on\",\"hushed\":true}") == "Hallow Mixer: Hushed: Game, Music muted - Chat stays on." && FamilyBoard.MixerHushText("ok {\"msg\":\"<script>\"}") == null && FamilyBoard.MixerHushText("ok") == null,
                    "Mixer: its answer on Hub's status line (odd text ignored)");
                ok(new[] { "hushed", "hushedChannels" }.All(k => FamilyBoard.AllowedKeys("Mixer").Contains(k)), "Mixer: hushed / hushedChannels on the allowed list");

                // ---- Vault
                var vo = Card("Vault", VaultOld);
                ok(vo.Line == "2 games backed up" && vo.Sub == null && vo.Tip == null && !vo.Actions.Any(a => a.Kind == "vault-versions"), "Vault 1.6 (no versions fields): as before (" + vo.Line + ")");
                var vn = Card("Vault", VaultNew(false));
                ok(vn.Line == "3 games backed up (1 off)", "Vault 1.18: games with versions, the ones turned off (" + vn.Line + ")");
                ok(vn.Sub == "1 game's saves look damaged" && vn.SubLevel == 2, "Vault 1.18: a game whose saves look damaged comes first (" + vn.Sub + ")");
                var vc = Card("Vault", VaultNew(false).Replace("\"alarm\":true", "\"alarm\":false"));
                ok(vc.Sub == "21 versions \u00B7 2.5 GB \u00B7 last 2 h ago" && vc.SubLevel == 0, "Vault 1.18: versions, size and the last backup (" + vc.Sub + ")");
                ok(vn.Tip.StartsWith("Hollow Pines: 12 versions, 357 MB - last 2 h ago (2 pinned)") && vn.Tip.Contains("Moonlit Market: 3 versions, 2.1 GB - last 1 day ago - saves look damaged") && vn.Tip.Contains("Lethal Orbit: backups off") && vn.Tip.Contains("Starfall Rangers: not backed up yet") && vn.Tip.Contains("2 versions are pinned"),
                    "Vault 1.18: each game's versions, size and last backup in the tooltip, newest first");
                ok(!vn.Tip.Contains("secret") && !vn.AllText().Contains("D:\\"), "Vault: a path never becomes a name, an install folder never shows");
                ok(vn.Actions.Any(a => a.Label == "Versions..." && a.Kind == "vault-versions"), "Vault 1.18: Versions... (read only)");
                ok(!Card("Vault", VaultNew(false).Replace("\"1.18\"", "\"1.17\"")).Actions.Any(a => a.Kind == "vault-versions"), "Vault 1.17: no Versions... (it has no \"versions\" command)");
                ok(Card("Vault", VaultNew(true)).Sub == "The last backup didn't work - see Hallow Vault", "Vault: a failed last backup first");
                ok(Card("Vault", VaultNew(false).Replace("\"running\":true,", "\"running\":true,\"busy\":true,").Replace("\"busy\":false", "\"x\":0")).Line == "Backing up...", "Vault: Backing up... while busy");
                var vg = (List<Dictionary<string, object>>)St("Vault", VaultNew(false))["vaultGames"];
                ok(vg.Count == 5 && vg.All(g => !g.ContainsKey("installDir") && !g.ContainsKey("check")) && FamilyBoard.AllowedKeys("Vault").Contains("vaultGames"), "Vault: the filter keeps names and numbers only");
                var pv = FamilyBoard.ParseVersions(Versions("Hollow Pines"), "Hollow Pines");
                ok(pv.Error == null && pv.Versions.Count == 12 && pv.Versions[0].When > pv.Versions[1].When && pv.Versions.Count(v => v.Pinned) == 2 && pv.Versions[5].Check == "damaged", "Vault versions: 12, newest first, 2 pinned, a damaged one");
                ok(pv.Versions[2].Note == "Before the final boss - all side quests done" && FamilyBoard.ReasonText(pv.Versions[1].Reason) == "you asked", "Vault versions: the note without control characters, a forced backup's reason");
                ok(FamilyBoard.ParseVersions("error Hallow Vault doesn't know a game called X", "X").Error == "Hallow Vault doesn't know a game called X" && FamilyBoard.ParseVersions(null, "X").Error.Contains("isn't answering") && FamilyBoard.ParseVersions("ok {bad", "X").Error != null,
                    "Vault versions: errors are said, not shown as an empty list");
                ok(FamilyBoard.ParseVersions("ok {\"game\":\"X\",\"versions\":[{\"note\":\"" + new string('a', 400) + "\"}]}", "X").Versions[0].Note.Length == 120, "Vault versions: a long note is cut to 120");

                // ---- Clips
                var co = Card("Clips", ClipsOld());
                ok(co.Sub == "1 clip saved" && co.Tip == null, "Clips 1.17: as before (" + co.Sub + ")");
                var cn = Card("Clips", ClipsNew("ok", 1234, 120e9));
                ok(cn.Line == "Recording - keeps the last 60 s" && cn.Sub == "1,234 clips \u00B7 19.8 GB \u00B7 newest 2 h ago", "Clips 1.18: the library on the card (" + cn.Sub + ")");
                ok(cn.Tip.Contains("Library: 1,234 clips, 19.8 GB (12 favourites)") && cn.Tip.Contains("2 clips look damaged") && cn.Tip.Contains("120 GB free on the clips drive") && !cn.Tip.Contains("ace") && !cn.Tip.Contains("D:\\"), "Clips 1.18: the tooltip (no file name or title)");
                var cl = Card("Clips", ClipsNew("low", 1234, 8.2e9));
                ok(cl.Sub == "Clips drive low on space - 8.2 GB free" && cl.SubLevel == 2, "Clips 1.18: low space first (" + cl.Sub + ")");
                ok(Card("Clips", ClipsNew("full", 1234, 0.4e9)).Sub == "Clips drive full - 400 MB free - clips may not save", "Clips 1.18: a full drive");
                ok(Card("Clips", ClipsNew("ok", 0, 2.5e12)).Sub == "No clips yet" && Card("Clips", ClipsNew("ok", 0, 2.5e12)).Tip.Contains("2.5 TB free"), "Clips 1.18: an empty library (and free space past 1 TB)");
                var cf = St("Clips", ClipsNew("weird", 3, -1));
                ok(!cf.ContainsKey("librarySpace") && !cf.ContainsKey("libraryFreeBytes") && !cf.ContainsKey("librarySort") && cf.ContainsKey("clipsNewest"), "Clips: the filter drops odd words and numbers");

                // ---- Setup
                ok(FamilyBoard.SetupInstallArgs("1.29", "Mixer") == "--install Mixer" && FamilyBoard.SetupInstallArgs("1.18", "Shield") == "--install Shield", "Setup 1.18+: Install hands the app over (--install <App>)");
                ok(FamilyBoard.SetupInstallArgs("1.17", "Mixer") == null && FamilyBoard.SetupInstallArgs(null, "Mixer") == null && FamilyBoard.SetupInstallArgs("1.29", "Mixer --quiet") == null, "Setup 1.17 / unknown / odd names: open Setup as before");
                var inst = FamilyBoard.Describe("Clips", false, false, null, null, new FamilyBoard.Extra { SetupThere = true, SetupVersion = "1.29" });
                ok(inst.Actions.Any(a => a.Kind == "install" && a.Tip.StartsWith("Hallow Setup installs Hallow Clips")), "Install's tooltip: Setup installs it");
                var old = FamilyBoard.Describe("Clips", false, false, null, null, new FamilyBoard.Extra { SetupThere = true, SetupVersion = "1.10" });
                ok(old.Actions.Any(a => a.Kind == "install" && a.Tip.StartsWith("Opens Hallow Setup - tick")), "Install's tooltip with an older Setup: as before");

                // a check run never gets a real app's pipe name, even with no test folder set
                ok(Snap.On && Family.PostFor(true, null).EndsWith(".test") && Family.PostFor(false, "x").EndsWith(".test") && !Family.PostFor(false, null).EndsWith(".test") && Family.PipeName("Mixer").EndsWith(".test"), "pipe names: a check run always gets the .test ones (" + Family.PipeName("Mixer") + ")");

                // ---- the pipes (made-up Mixer and Vault)
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HALLOW_FAMILY_TEST")))
                {
                    using (var fm = new FakePipe(MixerStandIn, l => l == "hush on" ? "ok {\"msg\":\"Hushed: Game, Music muted - Chat stays on\",\"hushed\":true}" : "error unknown command"))
                    {
                        var act = mn.Actions.First(a => a.Label == "Hush");
                        var r = Family.Send(MixerStandIn, act.Line, 1000, 3000);
                        ok(fm.Got.SequenceEqual(new[] { "hush on" }) && act.OkFrom(r) == "Hallow Mixer: Hushed: Game, Music muted - Chat stays on.", "pipe: Hush sends \"hush on\" and shows Mixer's answer (got: " + string.Join(" | ", fm.Got) + "; reply: " + r + "; pipe " + Family.PipeName(MixerStandIn) + ")");
                    }
                    using (var fv = new FakePipe(VaultStandIn, l => l.StartsWith("versions ") ? Versions(l.Substring(9)) : "error unknown command"))
                    {
                        var r = FamilyBoard.ParseVersions(Family.Send(VaultStandIn, "versions Hollow Pines", 1000, 8000), "Hollow Pines");
                        ok(fv.Got.SequenceEqual(new[] { "versions Hollow Pines" }) && r.Versions.Count == 12 && r.Game == "Hollow Pines", "pipe: Versions asks \"versions Hollow Pines\" and nothing else (read only) (got: " + string.Join(" | ", fv.Got) + "; " + r.Versions.Count + " " + r.Error + ")");
                    }
                }
                else ok(false, "pipe checks need HALLOW_FAMILY_TEST");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally { FamilyBoard.ClipsNow = keep; }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
    }

    public partial class HubWindow
    {
        Window SnapWin244(UIElement content)
        {
            var win = new Window { Background = (Brush)FindResource("Bg"), Foreground = Foreground, FontFamily = FontFamily, FontSize = FontSize, Content = content };
            foreach (var k in Resources.Keys) win.Resources[k] = Resources[k];
            return win;
        }
        // run by --snap: the checks, the cards (old and new, wide and narrow), the versions dialog and the game page's Saves card
        void Snap244(string dir)
        {
            File.WriteAllText(Path.Combine(dir, "family-244-checks.txt"), FamilyChecks244.Run());
            var keep = FamilyBoard.ClipsNow; FamilyBoard.ClipsNow = FamilyChecks244.Now;
            try
            {
                var states = new List<Tuple<string, string, string>> {
                    Tuple.Create("Mixer", "3.30", FamilyChecks244.MixerOld), Tuple.Create("Mixer", "3.31", FamilyChecks244.MixerOn), Tuple.Create("Mixer", "3.31", FamilyChecks244.MixerHushed),
                    Tuple.Create("Vault", "1.6", FamilyChecks244.VaultOld), Tuple.Create("Vault", "1.18", FamilyChecks244.VaultNew(false).Replace("\"alarm\":true", "\"alarm\":false")), Tuple.Create("Vault", "1.18", FamilyChecks244.VaultNew(true)),
                    Tuple.Create("Clips", "1.17", FamilyChecks244.ClipsOld()), Tuple.Create("Clips", "1.18", FamilyChecks244.ClipsNew("ok", 1234, 120e9)), Tuple.Create("Clips", "1.18", FamilyChecks244.ClipsNew("low", 1234, 8.2e9)) };
                foreach (var width in new[] { 1180, 960 })
                {
                    var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(15) };
                    var tips = new StringBuilder();
                    foreach (var s in states)
                    {
                        var c = FamilyBoard.Describe(s.Item1, true, true, s.Item2, FamilyChecks244.St(s.Item1, s.Item3), null);
                        c.Line = Family.Pct(c.Line); c.Sub = Family.Pct(c.Sub);
                        grid.Children.Add(CardView(c));
                        tips.AppendLine("== Hallow " + s.Item1 + " " + s.Item2 + "\r\n" + c.Line + "\r\n" + c.Sub + "\r\n[" + string.Join("] [", c.Actions.Select(a => a.Label + " = " + a.Line)) + "]\r\n" + c.Tip + "\r\n");
                    }
                    var inst = FamilyBoard.Describe("Clips", false, false, null, null, new FamilyBoard.Extra { SetupThere = true, SetupVersion = "1.29" });
                    grid.Children.Add(CardView(inst)); tips.AppendLine("== not installed (Setup 1.29)\r\n" + inst.Actions[0].Tip);
                    Snap.Save(SnapWin244(grid), Path.Combine(dir, "cards-244" + (width < 1000 ? "-narrow" : "") + ".png"), width, 0);
                    if (width > 1000) File.WriteAllText(Path.Combine(dir, "cards-244.txt"), tips.ToString());
                }
                // the versions dialog: the games, one game's versions, an error - as the card on the dimmed layer
                var gl = (List<Dictionary<string, object>>)FamilyChecks244.St("Vault", FamilyChecks244.VaultNew(false))["vaultGames"];
                var pv = FamilyBoard.ParseVersions(FamilyChecks244.Versions("Hollow Pines"), "Hollow Pines");
                var views = new List<Tuple<string, string, Func<FrameworkElement>>> {
                    Tuple.Create("games", "Pick a game to see every version Hallow Vault keeps. Nothing is changed here - restoring stays in Hallow Vault.", (Func<FrameworkElement>)(() => VaultGamesView(gl, FamilyChecks244.Now, n => { }))),
                    Tuple.Create("list", "Every version Hallow Vault keeps. Nothing is changed here - restoring stays in Hallow Vault.", (Func<FrameworkElement>)(() => VaultVersionsView(pv, FamilyChecks244.Now, () => { }))),
                    Tuple.Create("error", "Every version Hallow Vault keeps. Nothing is changed here - restoring stays in Hallow Vault.", (Func<FrameworkElement>)(() => VaultVersionsView(FamilyBoard.ParseVersions(null, "Delta Shift"), FamilyChecks244.Now, null))) };
                foreach (var v in views)
                    foreach (var width in new[] { 760, 420 })
                    {
                        var layer = new Grid { Background = new SolidColorBrush(Color.FromArgb(0x8C, 0, 0, 0)) };
                        var card = HallowDialog.Preview(this, "Saved versions", v.Item2, v.Item3(), false, "Open Hallow Vault", "Close");
                        layer.Children.Add(card);
                        Snap.Save(SnapWin244(layer), Path.Combine(dir, "vault-versions-244-" + v.Item1 + (width < 500 ? "-narrow" : "") + ".png"), width, 640);
                        layer.Children.Clear();
                    }
                // the game page's Saves card with Versions (a made-up game and Vault status)
                var g = new Game { Id = "steam:244", Name = "Hollow Pines", Source = "steam" };
                var vs = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(FamilyChecks244.VaultNew(false));
                var vgRaw = Family.List(vs, "games").First();
                foreach (var width in new[] { 420, 300 })
                {
                    compactCards = width < 400;
                    var sc = SavesCard(g, vs, vgRaw, true);
                    Snap.Save(SnapWin244(new Border { Padding = new Thickness(12), Child = sc }), Path.Combine(dir, "saves-244" + (width < 400 ? "-narrow" : "") + ".png"), width, 0);
                }
                compactCards = false;
            }
            finally { FamilyBoard.ClipsNow = keep; }
        }
    }
}
