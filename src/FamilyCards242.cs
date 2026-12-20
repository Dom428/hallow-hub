// Hallow Hub v2.42 - the Hallow apps page's cards for Hallow Messages, Printer, Calculator and NAS. They only ever see the counts and
// states those apps write in status.json (filtered by FamilyBoard.Allowed first): never a name, a number, a text, a document, a
// printer, a file or an address.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowHub
{
    public static partial class FamilyBoard
    {
        static void MessagesCard(AppCard c, Dictionary<string, object> st)
        {
            string link = Str(st, "link"); int unread = Int(st, "unread"), conv = Int(st, "conversations"), notes = Int(st, "notifications"), failed = Int(st, "failed"), sched = Int(st, "scheduled");
            if (Is(st, "callRinging")) { c.Line = "Your phone is ringing"; c.LineLevel = 2; }
            else if (link == "notinstalled") { c.Line = "Needs Hallow Remote on this PC"; c.LineLevel = 2; }
            else if (link == "notpaired") { c.Line = "Pair your phone in Hallow Remote"; c.LineLevel = 2; }
            else if (link == "notrunning") { c.Line = "Hallow Remote isn't running"; c.LineLevel = 2; }
            else if (link == "tooold") { c.Line = "Hallow Remote needs an update"; c.LineLevel = 2; }
            else if (link == "messagesoff" || link == "nosmspermission") { c.Line = "Texts are off on the phone"; c.LineLevel = 2; }
            else if (link == "checking" || link == null) c.Line = "Connecting to your phone...";
            else if (unread > 0) { c.Line = Count(unread, "unread text", "unread texts"); c.LineLevel = 1; }
            else c.Line = conv > 0 ? "All read · " + Count(conv, "conversation", "conversations") : "No texts yet";
            if (Is(st, "callOnPc")) c.Sub = "On a call from the PC";
            else if (failed > 0) { c.Sub = Count(failed, "text", "texts") + " didn't send"; c.SubLevel = 2; }
            else if (Int(st, "sending") > 0) c.Sub = "Sending...";
            else if (notes > 0) c.Sub = Count(notes, "phone notification", "phone notifications");
            else if (sched > 0) c.Sub = Count(sched, "text", "texts") + " scheduled";
            var tip = new List<string>();
            if (Has(st, "notificationsOn")) tip.Add(Is(st, "notificationsOn") ? "Pop-ups for new texts are on" + (Is(st, "quietNow") ? " (quiet right now)" : "") : "Pop-ups for new texts are off");
            if (Is(st, "gameRunning")) tip.Add("A game is running - pop-ups wait");
            tip.Add("Texts, names and numbers stay in Hallow Messages - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
        }

        static void PrinterCard(AppCard c, Dictionary<string, object> st)
        {
            int printers = Int(st, "printers"), offline = Int(st, "offline"), paper = Int(st, "paperOut"), empty = Int(st, "suppliesEmpty"), low = Int(st, "suppliesLow");
            int jobs = Int(st, "jobs"), stuck = Int(st, "stuckJobs"), problems = Int(st, "problems"), dup = Int(st, "duplicates"), buy = Int(st, "buySoon");
            int faint = Int(st, "suppliesSuspect");   // v2.42.2: Printer 1.4 - cartridges you saw print faint, whatever their level says
            if (!Has(st, "printers")) c.Line = Is(st, "checking") ? "Looking at your printers..." : "Running";
            else if (printers == 0) c.Line = "No printers yet";
            else if (paper > 0) { c.Line = paper == 1 ? "Out of paper" : Count(paper, "printer", "printers") + " out of paper"; c.LineLevel = 2; }
            else if (empty > 0) { c.Line = Count(empty, "cartridge", "cartridges") + " empty"; c.LineLevel = 2; }
            else if (faint > 0) { c.Line = Count(faint, "cartridge", "cartridges") + " printing faint"; c.LineLevel = 1; }
            else if (stuck > 0) { c.Line = Count(stuck, "print job", "print jobs") + " stuck"; c.LineLevel = 2; }
            else if (jobs > 0) c.Line = "Printing " + Count(jobs, "job", "jobs");
            else if (low > 0) { c.Line = "Ink low on " + Count(low, "cartridge", "cartridges"); c.LineLevel = 1; }
            else c.Line = Count(printers, "printer", "printers") + " ready";
            if (offline > 0) { c.Sub = Count(offline, "printer", "printers") + " offline"; c.SubLevel = 1; }
            else if (problems > 0 || dup > 0) { c.Sub = problems > 0 ? Count(problems, "printer needs", "printers need") + " a look" : Count(dup, "duplicate printer", "duplicate printers") + " to tidy up"; c.SubLevel = 1; }
            else if (buy > 0) c.Sub = "Buy soon: " + Count(buy, "cartridge", "cartridges");
            else if (Has(st, "pagesThisWeek") && Int(st, "pagesThisWeek") > 0) c.Sub = Count(Int(st, "pagesThisWeek"), "page", "pages") + " this week";
            var tip = new List<string>();
            var last = When(st, "lastCheck"); if (last != null) tip.Add("Last look " + Ago(last.Value, DateTime.Now));
            if (Has(st, "startWithWindows")) tip.Add(Is(st, "startWithWindows") ? "Starts in the tray with Windows" : "Doesn't start with Windows - paper and ink alerts only come while it runs (its Settings)");
            tip.Add("Printer, document and cartridge names stay in Hallow Printer - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Ink and paper", Kind = "pipe", Line = "open ink", Tip = "Open Hallow Printer's Ink and paper page", OkText = "Opened Hallow Printer", Enabled = !Is(st, "busy") });
            c.Actions.Add(new CardAction { Label = "Check now", Kind = "pipe", Line = "check", Tip = "Ask the printers again for ink, paper and their state (read only)", OkText = "Checking the printers", Enabled = !Is(st, "checking") });
        }

        static void CalculatorCard(AppCard c, Dictionary<string, object> st)
        {
            int hist = Int(st, "history"), pinned = Int(st, "pinned");
            c.Line = !Has(st, "history") ? "Running" : hist > 0 ? Count(hist, "sum", "sums") + " in its history" + (pinned > 0 ? " · " + pinned + " pinned" : "") : "Ready";
            if (Is(st, "hotkeyTaken")) { c.Sub = "Its shortcut is taken by another app"; c.SubLevel = 1; }
            else if (Is(st, "mini")) c.Sub = "Mini calculator open";
            else if (Is(st, "memorySet")) c.Sub = "Memory set";
            var tip = new List<string>();
            if (Has(st, "angle")) tip.Add("Angles in " + (Str(st, "angle") == "rad" ? "radians" : "degrees") + (Is(st, "scientific") ? " · scientific keys on" : ""));
            if (Is(st, "hotkey")) tip.Add("Its shortcut opens it from anywhere");
            tip.Add("Sums stay in Hallow Calculator - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Mini", Kind = "pipe", Line = "open mini", Tip = "The small always-on-top calculator", OkText = "Opened the mini calculator" });
        }

        static void NasCard(AppCard c, Dictionary<string, object> st)
        {
            int down = Int(st, "servicesDown"), warn = Int(st, "driveWarnings"), full = Int(st, "volumesFull"), stale = Int(st, "backupsStale"), upd = Int(st, "serviceUpdates");
            if (Has(st, "setUp") && !Is(st, "setUp")) { c.Line = "Not set up yet"; c.LineLevel = 1; }
            else if (Has(st, "reachable") && !Is(st, "reachable")) { c.Line = Str(st, "problem") == "changed" ? "The NAS's key changed - check it" : "The NAS isn't reachable"; c.LineLevel = 2; }
            else if (warn > 0) { c.Line = Count(warn, "drive needs", "drives need") + " a look"; c.LineLevel = 2; }
            else if (down > 0) { c.Line = Count(down, "service is", "services are") + " down"; c.LineLevel = 2; }
            else if (full > 0) { c.Line = Count(full, "volume is", "volumes are") + " nearly full"; c.LineLevel = 2; }
            else if (!Has(st, "volumes")) c.Line = Is(st, "checking") ? "Looking at the NAS..." : "Running";
            else c.Line = "Healthy" + (Has(st, "fullestPercent") ? " · fullest drive " + Int(st, "fullestPercent") + "%" : "");
            if (Is(st, "updating")) c.Sub = "Changing something on the NAS - let it finish";
            else if (stale > 0) { c.Sub = Count(stale, "backup is", "backups are") + " out of date"; c.SubLevel = 1; }
            else if (Is(st, "storageFullSoon") && Has(st, "fullSoonDays")) { c.Sub = "Full in about " + Count(Int(st, "fullSoonDays"), "day", "days"); c.SubLevel = 1; }
            else if (upd > 0) c.Sub = Count(upd, "service update", "service updates") + " ready";
            else if (Has(st, "containers")) c.Sub = Int(st, "containersRunning") + " of " + Count(Int(st, "containers"), "container", "containers") + " running";
            var tip = new List<string>();
            if (Has(st, "temperatureC")) tip.Add("CPU " + Int(st, "cpuPercent") + "% · memory " + Int(st, "memoryPercent") + "% · " + Int(st, "temperatureC") + " °C");
            if (Has(st, "uptimeHours")) tip.Add("Up " + (Int(st, "uptimeHours") >= 48 ? Int(st, "uptimeHours") / 24 + " days" : Int(st, "uptimeHours") + " hours"));
            var last = When(st, "lastCheck"); if (last != null) tip.Add("Last look " + Ago(last.Value, DateTime.Now));
            tip.Add("Names, folders and addresses stay in Hallow NAS - Hub only sees counts");
            c.Tip = string.Join("\n", tip);
            c.Actions.Add(new CardAction { Label = "Check now", Kind = "pipe", Line = "check", Tip = "Look at the NAS again (read only)", OkText = "Checking the NAS", Enabled = !Is(st, "checking") && !Is(st, "updating") });
        }
    }
}
