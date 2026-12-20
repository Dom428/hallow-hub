// Hallow Hub v2.42 - checks for the Messages, Printer, Calculator and NAS cards, run by --snap into family-242-checks.txt.
// Made-up status dictionaries in memory only - no file, pipe, registry or app of this PC is read, and no action is sent.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace HallowHub
{
    public static class FamilyChecks242
    {
        static Dictionary<string, object> Raw(string json) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        static AppCard Card(string app, string json) { return FamilyBoard.Describe(app, true, true, null, FamilyBoard.Safe(app, Raw(json)), null); }

        public static string Run()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            try
            {
                foreach (var a in new[] { "Messages", "Printer", "Calculator", "NAS" })
                {
                    ok(FamilyBoard.AllApps.Contains(a) && FamilyTray.IsNewer(a) && !FamilyTray.IsWindowed(a) && FamilyTray.StartArgs(a) == "--tray", a + ": on the board, a newer app, starts in the tray");
                    var c = Card(a, "{\"running\":true}");
                    ok(c.Actions.Any(x => x.Label == "Settings" && x.Line == "open settings"), a + ": Settings over its pipe (open settings)");
                    ok(c.Actions.Any(x => x.Line == "open"), a + ": Open over its pipe");
                    ok(!string.IsNullOrEmpty(FamilyBoard.Describe(a, false, false, null, null, null).Sub ?? "x"), a + ": a card while it's closed");
                }
                ok(FamilyBoard.Layout[1].Contains("NAS") && FamilyBoard.Layout[2].Contains("Printer"), "NAS under Protect, Printer under Everyday");

                // ---- Messages
                var m = Card("Messages", "{\"running\":true,\"link\":\"ready\",\"paired\":true,\"conversations\":12,\"unread\":3,\"notifications\":2}");
                ok(m.Line == "3 unread texts" && m.Sub == "2 phone notifications", "Messages: unread texts (" + m.Line + " / " + m.Sub + ")");
                ok(Card("Messages", "{\"running\":true,\"link\":\"ready\",\"conversations\":5,\"unread\":0}").Line == "All read · 5 conversations", "Messages: all read");
                var np = Card("Messages", "{\"running\":true,\"link\":\"notpaired\"}");
                ok(np.Line == "Pair your phone in Hallow Remote" && np.LineLevel == 2, "Messages: not paired says what to do");
                ok(Card("Messages", "{\"running\":true,\"link\":\"ready\",\"failed\":1}").Sub == "1 text didn't send", "Messages: a failed text");
                ok(Card("Messages", "{\"running\":true,\"link\":\"ready\",\"callRinging\":true}").Line == "Your phone is ringing", "Messages: a call ringing");
                var ml = FamilyBoard.Safe("Messages", Raw("{\"unread\":2,\"lastFrom\":\"Mum\",\"lastText\":\"call me\",\"number\":\"+15550100\",\"link\":\"<b>x</b>\"}"));
                ok(!ml.ContainsKey("lastFrom") && !ml.ContainsKey("lastText") && !ml.ContainsKey("number") && !ml.ContainsKey("link") && ml.ContainsKey("unread"), "Messages: the filter drops names, texts, numbers and odd states");

                // ---- Printer
                var p = Card("Printer", "{\"running\":true,\"printers\":2,\"paperOut\":1,\"suppliesLow\":1,\"jobs\":1}");
                ok(p.Line == "Out of paper" && p.LineLevel == 2, "Printer: out of paper first (" + p.Line + ")");
                var pfa = Card("Printer", "{\"running\":true,\"printers\":2,\"suppliesSuspect\":1,\"suppliesLow\":1,\"jobs\":1}");
                ok(pfa.Line == "1 cartridge printing faint" && pfa.LineLevel == 1, "Printer 1.4: a cartridge seen printing faint comes before printing / low ink (" + pfa.Line + ")");
                var pe = Card("Printer", "{\"running\":true,\"printers\":2,\"suppliesEmpty\":1,\"suppliesSuspect\":2}");
                ok(pe.Line == "1 cartridge empty", "Printer 1.4: empty still comes first (" + pe.Line + ")");
                var pl = Card("Printer", "{\"running\":true,\"printers\":2,\"suppliesLow\":1,\"buySoon\":1,\"startWithWindows\":false}");
                ok(pl.Line == "Ink low on 1 cartridge" && pl.Sub == "Buy soon: 1 cartridge" && pl.Tip.Contains("Doesn't start with Windows"), "Printer: low ink, buy soon, and where to turn on start with Windows");
                ok(Card("Printer", "{\"running\":true,\"printers\":2,\"pagesThisWeek\":14}").Line == "2 printers ready", "Printer: all ready");
                ok(Card("Printer", "{\"running\":true,\"printers\":1,\"stuckJobs\":2}").Line == "2 print jobs stuck", "Printer: stuck jobs");
                var pc = Card("Printer", "{\"running\":true,\"printers\":1,\"checking\":true}");
                ok(pc.Actions.Any(x => x.Line == "open ink") && !pc.Actions.First(x => x.Line == "check").Enabled, "Printer: Ink and paper, Check now greyed while it checks");
                var pf = FamilyBoard.Safe("Printer", Raw("{\"printers\":1,\"printer\":\"HP DeskJet\",\"document\":\"tax.pdf\",\"pagesThisWeek\":\"ten\"}"));
                ok(!pf.ContainsKey("printer") && !pf.ContainsKey("document") && !pf.ContainsKey("pagesThisWeek"), "Printer: the filter drops printer and document names and wrong types");

                // ---- Calculator
                var k = Card("Calculator", "{\"running\":true,\"history\":8,\"pinned\":2,\"angle\":\"rad\",\"hotkey\":true}");
                ok(k.Line == "8 sums in its history · 2 pinned" && k.Tip.Contains("radians") && k.Actions.Any(x => x.Line == "open mini"), "Calculator: history, angles, Mini (" + k.Line + ")");
                ok(Card("Calculator", "{\"running\":true,\"history\":0,\"hotkeyTaken\":true}").Sub == "Its shortcut is taken by another app", "Calculator: a taken shortcut");
                ok(!FamilyBoard.Safe("Calculator", Raw("{\"last\":\"2+2\",\"page\":\"secret\"}")).Any(), "Calculator: no sums and no unknown pages");

                // ---- NAS
                var n = Card("NAS", "{\"running\":true,\"setUp\":true,\"reachable\":true,\"volumes\":2,\"fullestPercent\":61,\"containers\":9,\"containersRunning\":8}");
                ok(n.Line == "Healthy · fullest drive 61%" && n.Sub == "8 of 9 containers running", "NAS: healthy (" + n.Line + " / " + n.Sub + ")");
                ok(Card("NAS", "{\"running\":true,\"setUp\":true,\"reachable\":true,\"volumes\":2,\"driveWarnings\":1}").Line == "1 drive needs a look", "NAS: a drive warning");
                ok(Card("NAS", "{\"running\":true,\"setUp\":true,\"reachable\":true,\"volumes\":2,\"servicesDown\":2}").Line == "2 services are down", "NAS: services down");
                var nr = Card("NAS", "{\"running\":true,\"setUp\":true,\"reachable\":false,\"problem\":\"unreachable\"}");
                ok(nr.Line == "The NAS isn't reachable" && nr.LineLevel == 2, "NAS: not reachable");
                ok(Card("NAS", "{\"running\":true,\"setUp\":false}").Line == "Not set up yet", "NAS: not set up");
                var nb = Card("NAS", "{\"running\":true,\"setUp\":true,\"reachable\":true,\"volumes\":1,\"updating\":true}");
                ok(nb.Sub.StartsWith("Changing something") && !nb.Actions.First(x => x.Line == "check").Enabled, "NAS: busy - Check now greyed");
                var nf = FamilyBoard.Safe("NAS", Raw("{\"volumes\":1,\"host\":\"192.168.4.10\",\"share\":\"\\\\\\\\nas\\\\media\",\"agentVersion\":\"1.1\",\"problem\":\"rm -rf\"}"));
                ok(!nf.ContainsKey("host") && !nf.ContainsKey("share") && !nf.ContainsKey("agentVersion") && !nf.ContainsKey("problem"), "NAS: the filter drops addresses, shares and odd states");
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
    }
}
