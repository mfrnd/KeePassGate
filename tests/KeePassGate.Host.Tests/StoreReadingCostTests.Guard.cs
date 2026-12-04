using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Bridge;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// What the guard over KeePass's window costs at a selection change, `STORE.md` §635 and §644:
    /// a reading of the store afresh, made where an ordinary entry is selected.
    /// </summary>
    public sealed partial class StoreReadingCostTests
    {
        [TestCase(1000, false)]
        [TestCase(1000, true)]
        [TestCase(10000, false)]
        [TestCase(10000, true)]
        [TestCase(100000, false)]
        [TestCase(100000, true)]
        public void What_the_guard_s_judgment_of_a_selection_costs(int entries, bool store)
        {
            using (var database = TemporaryDatabase.New())
            {
                var made = Fill(database.Database, 10, null, entries);
                if (store)
                {
                    AtTheCeilings(database.Database);
                }

                var runs = entries >= 100000 ? 5 : Runs;
                var reads = new List<double>();
                for (var run = 0; run <= runs; run++)
                {
                    var clock = Stopwatch.StartNew();
                    using (new KdbxStore(database.Database, GateVersion.Current, null).Read())
                    {
                    }

                    reads.Add(clock.Elapsed.TotalMilliseconds);
                }

                Print(Shape(entries, store) + ", a reading afresh", reads);

                // The guard's own handler of KeePass's update, an ordinary entry selected, as a
                // selection change raises it.
                var window = new Selecting(database.Database, made[made.Count / 2]);
                using (var guard = new StoreGuard(window, new Quiet(), text => { }, null, null))
                {
                    guard.Switch(true);
                    var judged = new List<double>();
                    for (var run = 0; run <= runs; run++)
                    {
                        var clock = Stopwatch.StartNew();
                        window.Raise();
                        judged.Add(clock.Elapsed.TotalMilliseconds);
                    }

                    Print(Shape(entries, store) + ", the guard's judgment at an update", judged);
                }
            }
        }

        private static string Shape(int entries, bool store)
        {
            return entries.ToString("N0", CultureInfo.InvariantCulture) + " entries with ten history items each"
                   + (store ? ", beside a store at the plugin's ceilings" : ", no store");
        }

        private sealed class Selecting : IGuardedWindow
        {
            private readonly PwEntry _selected;
            private EventHandler _updated;

            public Selecting(PwDatabase database, PwEntry selected)
            {
                Database = database;
                _selected = selected;
            }

            public PwDatabase Database { get; private set; }

            public Form Form
            {
                get { return null; }
            }

            public PwEntry[] Entries
            {
                get { return new[] { _selected }; }
            }

            public PwGroup Group
            {
                get { return _selected.ParentGroup; }
            }

            public event EventHandler Updated
            {
                add { _updated += value; }
                remove { _updated -= value; }
            }

            public void Raise()
            {
                _updated(this, EventArgs.Empty);
            }

            public void Refresh()
            {
            }
        }

        private sealed class Quiet : IWindowEventSource
        {
            public event EventHandler<GateWindowEventArgs> WindowAdded
            {
                add { }
                remove { }
            }

            public event EventHandler<GateWindowEventArgs> WindowRemoved
            {
                add { }
                remove { }
            }
        }
    }
}
