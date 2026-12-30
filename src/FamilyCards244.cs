// Hallow Hub v2.44 - this round's family follow-ups, on the Hallow apps page and the game page:
//   Mixer 3.31 - Hush: "Hushed - only Chat plays" with what Hush muted, and Hush / Bring sound back over Mixer's pipe ("hush on" / "hush off")
//   Vault 1.18 - versions, size and the last backup per game (card + tooltip), and the versions of a game read only ("versions <game>")
//   Clips 1.18 - the library at a glance ("1,234 clips · 18.4 GB · newest 2 h ago"), low space and damaged clips
//   Setup 1.18 - Install hands the one app to Hallow Setup ("--install <App>": its window opens and installs it)
// Every field may be missing (an older app): the card is exactly what it was before. The privacy filter (FamilyBoard.Allowed) runs first.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HallowHub
{
    // one version of a game in Hallow Vault ("versions <game>"), as Hub shows it - read only
    public class VaultVersion { public DateTime? When; public double Bytes; public string Reason, Note, Check; public bool Pinned; }
    public class VaultVersionList { public string Game; public List<VaultVersion> Versions = new List<VaultVersion>(); public string Error; }

    public static partial class FamilyBoard
    {
        // ---- the filter's helpers (v2.44 kinds: ct, vault)
        static DateTime? NewestOf(ArrayList a)
        {
            DateTime? best = null;
            foreach (var o in a)
            {
                var e = o as Dictionary<string, object>; if (e == null) continue;
                var s = Family.Str(e, "time"); DateTime t;
                if (s != null && s.Length <= 40 && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t) && (best == null || t > best.Value)) best = t;
            }
            return best;
        }
        // a game's name as Vault gives it: a name, not a path, an address or a long text
        public static string GameName(string s)
        {
            if (s == null) return null; s = s.Trim();
            if (s.Length == 0 || s.Length > 80 || s.Any(char.IsControl) || s.Contains("\\") || s.Contains("/") || s.Contains("@") || s.Contains("://")) return null;
            return s;
        }
        static double SafeNum(Dictionary<string, object> e, string k, double max)
        {
            object v; if (e == null || !e.TryGetValue(k, out v) || v == null || v is string || v is bool) return 0;
            double x; return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0 && x < max ? x : 0;
        }
        static DateTime? SafeTime(Dictionary<string, object> e, string k)
        {
            var s = Family.Str(e, k); DateTime t;
            return s != null && s.Length <= 40 && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t) ? (DateTime?)t : null;
        }
        // Vault's games: name, last backup, versions, size, pinned, alarm, off - never the install folder, a check's words or a note
        static List<Dictionary<string, object>> VaultGames(ArrayList a)
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var o in a)
            {
                var e = o as Dictionary<string, object>; if (e == null) continue; if (r.Count >= 500) break;
                var n = GameName(Family.Str(e, "name")); if (n == null) continue;
                r.Add(new Dictionary<string, object> { { "name", n }, { "lastBackup", SafeTime(e, "lastBackup") }, { "versions", SafeNum(e, "versions", 1e6) }, { "sizeBytes", SafeNum(e, "sizeBytes", 1e16) },
                    { "pinned", SafeNum(e, "pinned", 1e6) }, { "alarm", Family.Bool(e, "alarm") }, { "off", Family.Bool(e, "off") }, { "v", e.ContainsKey("versions") } });
            }
            return r;
        }

        public static DateTime? WhenOf(Dictionary<string, object> d, string k) { return When(d, k); }

        // ---- Mixer 3.31: Hush
        static readonly Dictionary<string, string> MixerChannel = new Dictionary<string, string> { { "game", "Game" }, { "chat", "Chat" }, { "music", "Music" }, { "media", "Media" }, { "other", "System" } };
        public static string ChannelNames(IEnumerable<string> ids)
        {
            var n = ids.Where(MixerChannel.ContainsKey).Select(i => MixerChannel[i]).ToList();
            if (n.Count == 0) return "";
            if (n.Count == 1) return n[0];
            return string.Join(", ", n.Take(n.Count - 1)) + " and " + n[n.Count - 1];
        }
        static void MixerHush(AppCard c, Dictionary<string, object> st)
        {
            if (!Has(st, "hushed")) return;   // Mixer 3.30 and older: no Hush
            object o; var ch = st.TryGetValue("hushedChannels", out o) ? o as List<string> : null; ch = ch ?? new List<string>();
            bool hushed = Is(st, "hushed");
            var tip = new List<string>();
            if (hushed)
            {
                int ads = Int(st, "adsMutedToday");
                c.Line = "Hushed - only Chat plays"; c.LineLevel = 2;
                c.Sub = ch.Count == 0 ? "Nothing needed muting - Chat stays on" : ChannelNames(ch) + " muted by Hush";
                tip.Add(ch.Count == 0 ? "Hushed: everything but Chat was muted already" : "Hushed: Hush muted " + ChannelNames(ch) + " - Chat stays on");
                tip.Add("Bring sound back (or Ctrl+Alt+H) unmutes only what Hush muted - a channel you had muted stays muted");
                if (ads > 0) tip.Add(Count(ads, "ad muted today", "ads muted today"));
            }
            else tip.Add("Hush mutes everything but Chat (Ctrl+Alt+H in Hallow Mixer); pressing it again brings back only what it muted");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(hushed
                ? new CardAction { Label = "Bring sound back", Kind = "pipe", Line = "hush off", Tip = "Unmute what Hush muted (" + (ch.Count == 0 ? "nothing" : ChannelNames(ch)) + ")",
                    OkText = "Hallow Mixer: sound back.", FailText = "Hallow Mixer didn't bring the sound back", OkFrom = MixerHushText }
                : new CardAction { Label = "Hush", Kind = "pipe", Line = "hush on", Tip = "Hush - mute everything but Chat (you still hear your friends); Bring sound back undoes it",
                    OkText = "Hallow Mixer: hushed - only Chat.", FailText = "Hallow Mixer didn't hush", OkFrom = MixerHushText });
        }
        static readonly Regex MixerMsg = new Regex(@"^[A-Za-z0-9 ,.:&'()-]{1,120}$");
        // Mixer's answer: ok {"msg":"Hushed: Game, Music muted - Chat stays on","hushed":true}
        public static string MixerHushText(string reply)
        {
            try
            {
                if (reply == null || !reply.StartsWith("ok {")) return null;
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Substring(3));
                var m = Family.Str(d, "msg");
                return m != null && MixerMsg.IsMatch(m) ? "Hallow Mixer: " + m.TrimEnd('.') + "." : null;
            }
            catch { return null; }
        }

        // ---- Clips 1.18: the library
        static void ClipsLibrary(AppCard c, Dictionary<string, object> st)
        {
            if (!Has(st, "libraryClips")) return;   // Clips 1.17 and older: "N clips saved" as before
            int n = Int(st, "libraryClips"), fav = Int(st, "libraryFavorites"), bad = Int(st, "libraryDamaged");
            double bytes = Num(st, "libraryBytes"); var newest = When(st, "clipsNewest"); var space = Str(st, "librarySpace");
            bool hasFree = Has(st, "libraryFreeBytes"); double free = Num(st, "libraryFreeBytes");
            var now = ClipsNow ?? DateTime.Now;
            if (space == "full") { c.Sub = "Clips drive full" + (hasFree ? " - " + Bytes(free) + " free" : "") + " - clips may not save"; c.SubLevel = 2; }
            else if (space == "low") { c.Sub = "Clips drive low on space" + (hasFree ? " - " + Bytes(free) + " free" : ""); c.SubLevel = 2; }
            else if (n == 0) c.Sub = "No clips yet";
            else c.Sub = Count(n, "clip", "clips") + " \u00B7 " + Bytes(bytes) + (newest != null ? " \u00B7 newest " + Ago(newest.Value, now) : "");
            var tip = new List<string>();
            tip.Add(n == 0 ? "Your clips folder is empty" : "Library: " + Count(n, "clip", "clips") + ", " + Bytes(bytes) + (fav > 0 ? " (" + Count(fav, "favourite", "favourites") + ")" : ""));
            if (newest != null) tip.Add("Newest clip " + Ago(newest.Value, now));
            if (bad > 0) tip.Add(Count(bad, "clip looks", "clips look") + " damaged - Hallow Clips marks " + (bad == 1 ? "it" : "them"));
            if (hasFree) tip.Add(Bytes(free) + " free on the clips drive");
            tip.Add("File names and titles stay in Hallow Clips - this card only sees counts");
            c.Tip = string.Join("\n", tip);
        }
        public static DateTime? ClipsNow;   // a fixed "now" for the checks

        // ---- Vault 1.18: versions per game
        static void VaultVersions(AppCard c, Dictionary<string, object> st)
        {
            object o; var gl = st.TryGetValue("vaultGames", out o) ? o as List<Dictionary<string, object>> : null;
            if (gl == null || !gl.Any(g => Is(g, "v"))) return;   // an older Vault: "N games backed up" as before
            var now = ClipsNow ?? DateTime.Now;
            var on = gl.Where(g => !Is(g, "off")).ToList();
            int tv = (int)gl.Sum(g => Num(g, "versions")); double size = gl.Sum(g => Num(g, "sizeBytes"));
            var last = When(st, "lastBackupAt") ?? gl.Select(g => When(g, "lastBackup")).Where(t => t != null).OrderByDescending(t => t).FirstOrDefault();
            int alarms = gl.Count(g => Is(g, "alarm")), pinned = (int)gl.Sum(g => Num(g, "pinned"));
            if (!Is(st, "busy")) c.Line = Count(on.Count(g => Num(g, "versions") > 0), "game", "games") + " backed up" + (gl.Count(g => Is(g, "off")) > 0 ? " (" + gl.Count(g => Is(g, "off")) + " off)" : "");
            if (Has(st, "lastBackupOk") && !Is(st, "lastBackupOk")) { c.Sub = "The last backup didn't work - see Hallow Vault"; c.SubLevel = 2; }
            else if (alarms > 0) { c.Sub = Count(alarms, "game's saves look", "games' saves look") + " damaged"; c.SubLevel = 2; }
            else if (tv == 0) c.Sub = "No versions saved yet";
            else c.Sub = Count(tv, "version", "versions") + " \u00B7 " + Bytes(size) + (last != null ? " \u00B7 last " + Ago(last.Value, now) : "");
            var tip = new List<string>();
            foreach (var g in gl.OrderByDescending(g => When(g, "lastBackup") ?? DateTime.MinValue).ThenBy(g => Str(g, "name"), StringComparer.OrdinalIgnoreCase).Take(8))
                tip.Add(VaultGameLine(g, now));
            if (gl.Count > 8) tip.Add("... and " + (gl.Count - 8) + " more (Versions... lists every game)");
            if (pinned > 0) tip.Add(Count(pinned, "version is", "versions are") + " pinned - Hallow Vault never prunes those");
            c.Tip = string.Join("\n", tip);
            if (VerAtLeast(Str(st, "version"), 1, 18, 0) && gl.Any(g => Num(g, "versions") > 0))
                c.Actions.Add(new CardAction { Label = "Versions...", Kind = "vault-versions", Tip = "Every saved version of a game - when, how big, why, its name (read only; restoring stays in Hallow Vault)" });
        }
        // does this Vault answer "versions <game>"? (1.18+)
        public static bool VaultLists(Dictionary<string, object> rawStatus) { return rawStatus != null && VerAtLeast(Family.Str(rawStatus, "version"), 1, 18, 0); }
        public static string VaultGameLine(Dictionary<string, object> g, DateTime now)
        {
            var n = Str(g, "name");
            if (Is(g, "off")) return n + ": backups off";
            int v = Int(g, "versions"); var lb = When(g, "lastBackup");
            if (v == 0) return n + ": not backed up yet";
            return n + ": " + Count(v, "version", "versions") + ", " + Bytes(Num(g, "sizeBytes")) + (lb != null ? " - last " + Ago(lb.Value, now) : "") + (Int(g, "pinned") > 0 ? " (" + Int(g, "pinned") + " pinned)" : "") + (Is(g, "alarm") ? " - saves look damaged" : "");
        }

        // "ok {"game":..,"versions":[{file, when, bytes, reason, pinned, note, check}]}" -> what Hub shows (no file names; texts cut short, no control characters)
        static string Clean(string s, int max)
        {
            if (s == null) return null;
            s = new string(s.Select(ch => char.IsControl(ch) ? ' ' : ch).ToArray()).Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            if (s.Length == 0) return null;
            return s.Length > max ? s.Substring(0, max - 1).TrimEnd() + "\u2026" : s;
        }
        public static VaultVersionList ParseVersions(string reply, string asked)
        {
            var r = new VaultVersionList { Game = asked };
            if (reply == null) { r.Error = "Hallow Vault isn't answering - is it running?"; return r; }
            if (!reply.StartsWith("ok {")) { r.Error = reply.StartsWith("error ") ? Clean(reply.Substring(6), 160) : "Hallow Vault didn't list the versions"; return r; }
            try
            {
                var d = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(reply.Substring(3));
                r.Game = GameName(Family.Str(d, "game")) ?? asked;
                foreach (var e in Family.List(d, "versions").Take(1000))
                {
                    var ck = Family.Str(e, "check");
                    r.Versions.Add(new VaultVersion { When = SafeTime(e, "when"), Bytes = SafeNum(e, "bytes", 1e16), Reason = Clean(Family.Str(e, "reason"), 60), Note = Clean(Family.Str(e, "note"), 120),
                        Pinned = Family.Bool(e, "pinned"), Check = ck == "ok" || ck == "warning" || ck == "damaged" ? ck : null });
                }
                r.Versions = r.Versions.OrderByDescending(v => v.When ?? DateTime.MinValue).ToList();
            }
            catch { r.Error = "Hallow Vault's answer couldn't be read"; r.Versions.Clear(); }
            return r;
        }
        public static string ReasonText(string reason)
        {
            if (reason == null || reason == "?") return null;
            return reason.TrimStart('!');   // Vault marks a forced backup with "!"
        }

        // ---- Setup 1.18: "--install <App>" (the window opens and installs that app at once); null = an older Setup (open it, tick the app)
        public static string SetupInstallArgs(string setupVersion, string app)
        {
            if (app == null || !Regex.IsMatch(app, "^[A-Za-z]{2,24}$") || !VerAtLeast(setupVersion, 1, 18, 0)) return null;
            return "--install " + app;
        }
    }

    public partial class HubWindow
    {
        // ---- Hallow Vault's versions, read only: from the Hallow apps page (pick a game first) or a game page (that game)
        void ShowVaultVersions(string game)
        {
            var host = new ContentControl { Focusable = false };
            var title = "Saved versions";
            Action<string> load = null;
            Action showGames = () =>
            {
                var st = FamilyBoard.Safe("Vault", Family.Status("Vault")); object o;
                var gl = st != null && st.TryGetValue("vaultGames", out o) ? o as List<Dictionary<string, object>> : null;
                host.Content = VaultGamesView(gl ?? new List<Dictionary<string, object>>(), DateTime.Now, n => load(n));
            };
            load = n =>
            {
                host.Content = new TextBlock { Text = "Asking Hallow Vault for " + n + "'s versions...", Foreground = (Brush)FindResource("Muted"), FontSize = 12.5 };
                new Thread(() =>
                {
                    var r = FamilyBoard.ParseVersions(Family.Send("Vault", "versions " + n, 1000, 8000), n);
                    Dispatcher.BeginInvoke(new Action(() => host.Content = VaultVersionsView(r, DateTime.Now, game == null ? showGames : null)));
                }) { IsBackground = true, Name = "vault versions" }.Start();
            };
            if (game == null) showGames(); else load(game);
            var pick = HallowDialog.Show(this, title, game == null ? "Pick a game to see every version Hallow Vault keeps. Nothing is changed here - restoring stays in Hallow Vault." : "Every version Hallow Vault keeps. Nothing is changed here - restoring stays in Hallow Vault.",
                host, false, "Open Hallow Vault", "Close");
            if (pick == 0) FamilySend("Vault", "open", "Opened Hallow Vault.", "Hallow Vault didn't open");
        }
        // the games (newest backup first), each a row to click
        FrameworkElement VaultGamesView(List<Dictionary<string, object>> gl, DateTime now, Action<string> pick)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };   // room for the scroll bar
            var list = gl.Where(g => !Family.Bool(g, "off")).OrderByDescending(g => FamilyBoard.WhenOf(g, "lastBackup") ?? DateTime.MinValue).ThenBy(g => Family.Str(g, "name"), StringComparer.OrdinalIgnoreCase).ToList();
            if (list.Count == 0) { sp.Children.Add(new TextBlock { Text = "Hallow Vault hasn't backed up a game yet.", Foreground = (Brush)FindResource("Muted"), FontSize = 12.5 }); return sp; }
            foreach (var g in list)
            {
                var n = Family.Str(g, "name"); var line = FamilyBoard.VaultGameLine(g, now);
                var b = new Button { Style = (Style)FindResource("Ghost"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 2),
                    IsEnabled = Family.Num(g, "versions") > 0, ToolTip = "See " + n + "'s versions" };
                var row = new StackPanel();
                row.Children.Add(new TextBlock { Text = n, FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = (Brush)FindResource("Text"), TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(new TextBlock { Text = line.Substring(n.Length + 2), FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
                b.Content = row;
                b.SizeChanged += (s, e) => row.Width = Math.Max(0, b.ActualWidth - 22);   // the Ghost template centres its content: a row as wide as the button, so names line up and trim
                var name = n; b.Click += (s, e) => pick(name);
                sp.Children.Add(b);
            }
            return new ScrollViewer { Content = sp, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        }
        // one game's versions, newest first: when, size, why, pinned, its name, the last check
        FrameworkElement VaultVersionsView(VaultVersionList r, DateTime now, Action back)
        {
            var sp = new StackPanel();
            if (back != null)
            {
                var bb = new Button { Content = "All games", Style = (Style)FindResource("Ghost"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 3, 10, 3), Margin = new Thickness(-8, 0, 0, 6), ToolTip = "Back to the list of games" };
                bb.Click += (s, e) => back(); sp.Children.Add(bb);
            }
            sp.Children.Add(new TextBlock { Text = r.Game ?? "", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Text"), TextTrimming = TextTrimming.CharacterEllipsis });
            if (r.Error != null) { sp.Children.Add(new TextBlock { Text = r.Error, Foreground = (Brush)FindResource("Muted"), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }); return sp; }
            var total = r.Versions.Sum(v => v.Bytes);
            sp.Children.Add(new TextBlock { Text = r.Versions.Count == 0 ? "No versions yet" : FamilyBoard.Count(r.Versions.Count, "version", "versions") + " \u00B7 " + FamilyBoard.Bytes(total) + (r.Versions.Count(v => v.Pinned) > 0 ? " \u00B7 " + r.Versions.Count(v => v.Pinned) + " pinned" : ""),
                Foreground = (Brush)FindResource("Muted"), FontSize = 11.5, Margin = new Thickness(0, 1, 0, 8) });
            var rows = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };   // room for the scroll bar
            foreach (var v in r.Versions)
            {
                var item = new Border { Background = (Brush)FindResource("PanelHi"), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 10, 7), Margin = new Thickness(0, 0, 0, 4) };
                var g = new DockPanel();
                var right = new TextBlock { Text = FamilyBoard.Bytes(v.Bytes), FontSize = 11.5, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 1, 0, 0) };
                DockPanel.SetDock(right, Dock.Right); g.Children.Add(right);
                var left = new StackPanel();
                var head = new TextBlock { FontSize = 12.5, Foreground = (Brush)FindResource("Text"), TextTrimming = TextTrimming.CharacterEllipsis };
                head.Inlines.Add(new System.Windows.Documents.Run(v.When != null ? v.When.Value.ToString("ddd d MMM yyyy, HH:mm") : "Unknown time") { FontWeight = FontWeights.SemiBold });
                if (v.When != null) head.Inlines.Add(new System.Windows.Documents.Run("  " + FamilyBoard.Ago(v.When.Value, now)) { Foreground = (Brush)FindResource("Muted"), FontSize = 11.5 });
                left.Children.Add(head);
                var bits = new List<string>(); var why = FamilyBoard.ReasonText(v.Reason); if (why != null) bits.Add(why);
                if (v.Pinned) bits.Add("pinned"); if (v.Check == "damaged") bits.Add("damaged"); else if (v.Check == "warning") bits.Add("check: needs a look"); else if (v.Check == "ok") bits.Add("checked");
                if (bits.Count > 0) left.Children.Add(new TextBlock { Text = string.Join(" \u00B7 ", bits), FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = v.Check == "damaged" || v.Check == "warning" ? B("#F0BE5A") : (Brush)FindResource("Muted") });
                if (v.Note != null) left.Children.Add(new TextBlock { Text = "\u201C" + v.Note + "\u201D", FontSize = 12, FontStyle = FontStyles.Italic, Foreground = (Brush)FindResource("Text"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
                g.Children.Add(left);
                item.Child = g; rows.Children.Add(item);
            }
            sp.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false });
            return sp;
        }
    }
}
