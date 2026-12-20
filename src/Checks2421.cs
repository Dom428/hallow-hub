// Hallow Hub v2.42.1 - checks that the tray quick menu closes once, run by --snap into quick-2421-checks.txt. Off-screen windows
// in this process only; nothing on the PC is read or changed.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;

namespace HallowHub
{
    public partial class HubWindow
    {
        string Checks2421()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            Action<bool, string> ok = (cond, name) => { if (cond) pass++; else fail++; lines.Add((cond ? "ok   " : "FAIL ") + name); };
            Func<Window> make = () => new Window { WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Width = 20, Height = 20, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000 };
            var keep = quick;
            try
            {
                var w = make(); quick = w; WireQuick(w); Exception err = null;
                w.Closing += (s, e) => { try { QuickDeactivated(w); } catch (Exception ex) { err = ex; } };   // what Open / Play does: deactivated while it closes
                w.Show(); w.Close();
                Dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
                ok(err == null, "2.42.1: deactivated while closing doesn't close it again" + (err != null ? " - " + err.Message : ""));
                ok(quick == null, "2.42.1: closed = forgotten");
                var w2 = make(); quick = w2; WireQuick(w2); bool closed = false; w2.Closed += (s, e) => closed = true;
                w2.Show(); QuickDeactivated(w2);
                ok(closed && quick == null, "2.42.1: clicking elsewhere still closes the quick menu");
                var w3 = make(); quick = w3; WireQuick(w3); bool c3 = false; w3.Closed += (s, e) => c3 = true; w3.Show();
                var w4 = make(); WireQuick(w4); QuickDeactivated(w4);
                ok(!c3 && quick == w3, "2.42.1: an old quick menu's events never close the new one");
                w3.Close(); w4.Close();
            }
            catch (Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally { quick = keep; quickClosing = false; }
            lines.Add(pass + " passed, " + fail + " failed");
            return string.Join("\r\n", lines) + "\r\n";
        }
    }
}
