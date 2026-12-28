using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The rows the authority chooser's two lists hold, measured on a dialog that has been shown
    /// with the theme KeePass draws its windows with.
    /// </summary>
    /// <remarks>
    /// **Shown and themed, or it proves nothing.** A list with no window handle reports no rows,
    /// and a list drawn without visual styles has a short, flat header. That is how the gallery
    /// draws this dialog, and it drew it without the scroll bar KeePass then showed beside two
    /// rows: KeePass turns visual styles on as it starts, and under them the header is taller than
    /// a row.
    ///
    /// **In an application domain of its own.** Visual styles are turned on for a whole domain
    /// and cannot be turned off again, so turning them on here would change every window every
    /// later test in this process creates, and which order the tests ran in would decide what they
    /// measured. A domain of its own has its own copy of Windows Forms, and its windows are
    /// registered under names of their own, so its theme stays in it. A domain for the fixture
    /// rather than a domain a case, since every case turns visual styles on and builds a dialog
    /// and a store of its own: what a case finds in the domain is what it would have found in a
    /// domain of its own.
    ///
    /// **Shown, so it runs alone and holds the desktop**: a window shown takes the activation
    /// from whatever held it, in this process or another test process on the same screen.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class ChooserListsFitTests
    {
        /// <summary>
        /// The domain the fixture's dialogs are shown in, made once for the fixture.
        /// </summary>
        private static AppDomain _domain;

        /// <summary>The object that shows them, made in that domain.</summary>
        private static ThemedChooser _chooser;

        [OneTimeSetUp]
        public static void MakeTheDomain()
        {
            var setup = new AppDomainSetup
            {
                ApplicationBase = AppDomain.CurrentDomain.BaseDirectory,
                ConfigurationFile = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile
            };

            _domain = AppDomain.CreateDomain("themed chooser", null, setup);
            _chooser = (ThemedChooser)_domain.CreateInstanceAndUnwrap(
                typeof(ThemedChooser).Assembly.FullName, typeof(ThemedChooser).FullName);
        }

        [OneTimeTearDown]
        public static void UnloadTheDomain()
        {
            AppDomain.Unload(_domain);
        }

        [Test]
        [TestCase(2, 2, 1.00f)]
        [TestCase(2, 2, 1.50f)]
        [TestCase(5, 8, 1.00f)]
        [TestCase(5, 8, 2.00f)]
        public void Every_row_a_list_is_sized_for_shows_without_a_scroll_bar(int authorities, int clients, float scaling)
        {
            foreach (var list in Themed(authorities, clients, scaling))
            {
                Assert.That(list.Scrolls, Is.False, list + " has a scroll bar beside rows it has room for");
                Assert.That(list.LastRowBottom, Is.LessThanOrEqualTo(list.ClientHeight), list + " hides part of its last row");
            }
        }

        [Test]
        public void A_list_given_more_rows_than_it_shows_scrolls_rather_than_growing()
        {
            // One more than each list is sized for: the dialog keeps its size, and the rows beyond
            // it are what a scroll bar is for. A list that came out a row taller than it was meant
            // to would show them all and fail this rather than the test above.
            foreach (var list in Themed(6, 9, 1.00f))
            {
                Assert.That(list.Scrolls, Is.True, list + " grew to fit rows it is meant to scroll");
            }
        }

        /// <summary>
        /// The dialog shown with visual styles in a domain of its own, and what its lists report.
        /// </summary>
        private static IReadOnlyList<ListFit> Themed(int authorities, int clients, float scaling)
        {
            return _chooser.Measure(authorities, clients, scaling);
        }
    }

    /// <summary>The values one list reported once the dialog was shown.</summary>
    [Serializable]
    internal sealed class ListFit
    {
        public string Name { get; set; }

        public int Rows { get; set; }

        public bool Scrolls { get; set; }

        public int LastRowBottom { get; set; }

        public int ClientHeight { get; set; }

        public override string ToString()
        {
            return Name + " (" + Rows.ToString(CultureInfo.InvariantCulture) + " rows, last ending at " +
                   LastRowBottom.ToString(CultureInfo.InvariantCulture) + " of " +
                   ClientHeight.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }

    /// <summary>
    /// The chooser as KeePass shows it, with visual styles on, in whichever domain this is created
    /// in. Only ever created in one made for it: see <see cref="ChooserListsFitTests"/>.
    /// </summary>
    internal sealed class ThemedChooser : MarshalByRefObject
    {
        /// <summary>`GWL_STYLE`.</summary>
        private const int StyleIndex = -16;

        /// <summary>`WS_VSCROLL`, the style a list carries while its vertical scroll bar is shown.</summary>
        private const int VerticalScrollBar = 0x00200000;

        /// <summary>
        /// No lease, so that the object lives as long as its domain, which the fixture unloads.
        /// </summary>
        /// <remarks>
        /// The default lease lets a remote object go once five minutes have passed since it was
        /// made and two since it was last called, and the fixture holds this object for all of
        /// its cases.
        /// </remarks>
        public override object InitializeLifetimeService()
        {
            return null;
        }

        public ListFit[] Measure(int authorities, int clients, float scaling)
        {
            Application.EnableVisualStyles();

            var records = new MemoryStore();
            var service = new AuthorityService(records, null);
            var chosen = Authorities(records, authorities);
            Admit(records, chosen, clients);

            AuthorityChoice choice;
            using (var reading = service.Read())
            {
                choice = AuthorityChoice.From(reading, candidate => StoreSeeds.Listed(records, candidate), null, null);
            }

            using (var dialog = new AuthorityChooserForm(choice, "Invented Vault"))
            using (var font = new Font(dialog.Font.FontFamily, dialog.Font.Size * scaling, dialog.Font.Style))
            {
                dialog.Font = font;
                dialog.Select(chosen);
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(-4000, -4000);
                dialog.ShowInTaskbar = false;
                dialog.Show();
                OffScreenForm.Pump();

                var measured = new[]
                {
                    Measured(dialog, GateTab.ChooserAuthorityListName),
                    Measured(dialog, GateTab.ChooserClientListName)
                };

                dialog.Close();
                OffScreenForm.Pump();
                return measured;
            }
        }

        private static ListFit Measured(Control dialog, string name)
        {
            var list = ControlTree.FindByName<ListView>(dialog, name);
            var rows = list.Items.Count;

            return new ListFit
            {
                Name = name,
                Rows = rows,
                Scrolls = (TestNativeMethods.GetWindowLong(list.Handle, StyleIndex) & VerticalScrollBar) != 0,
                LastRowBottom = rows == 0 ? 0 : list.GetItemRect(rows - 1).Bottom,
                ClientHeight = list.ClientSize.Height
            };
        }

        /// <summary>
        /// This many authorities side by side and none retired, answering with the first, which is
        /// the one the clients are admitted under.
        /// </summary>
        private static string Authorities(MemoryStore records, int count)
        {
            var first = StoreSeeds.Authority(records);
            for (var i = 1; i < count; i++)
            {
                StoreSeeds.Beside(records);
            }

            return first;
        }

        private static void Admit(MemoryStore records, string fingerprint, int count)
        {
            var authority = StoreSeeds.KeyOf(records, fingerprint);
            for (var i = 0; i < count; i++)
            {
                var name = "agent-" + i.ToString("00", CultureInfo.InvariantCulture);
                using (var client = new AuthorityIssuer().IssueClient(authority, name, new[] { "ops" }).Read())
                {
                    StoreSeeds.Client(records, AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "ops" }, fingerprint).Members());
                }
            }
        }
    }
}
