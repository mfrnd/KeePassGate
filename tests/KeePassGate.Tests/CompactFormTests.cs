using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Ui;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The compaction's dialog, `STORE.md` §643: every string it shows, worded for any number; its
    /// buttons and Escape; and the room it takes at every scaling.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class CompactFormTests
    {
        private const int SmallestScreenWidth = 1024;

        /// <summary>A screen 768 pixels tall less a taskbar of 48, at 100%.</summary>
        private const int SmallestWorkingHeight = 720;

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            using (var form = new CompactForm(3120, 7940, 1144, 2402, 1230))
            {
                Assert.That(Unnamed.On(form), Is.Empty);
            }
        }

        [Test]
        public void It_states_the_room_before_and_after_what_moves_and_what_the_compaction_rests_on()
        {
            using (var form = new CompactForm(3120, 7940, 1144, 2402, 1230))
            {
                Assert.That(form.Text, Is.EqualTo("Compact the store"));
                Assert.That(form.Name, Is.EqualTo(GateTab.CompactFormName));
                Assert.That(Text(form, "KpgCompactRoom"), Is.EqualTo(
                    "Changes left in the store: about " + 3120.ToString("N0", CultureInfo.CurrentCulture) + ". After compacting: about "
                    + 7940.ToString("N0", CultureInfo.CurrentCulture) + "."));
                Assert.That(Text(form, "KpgCompactMoved"), Is.EqualTo(
                    "Moved into a record of their own: the names of replaced summary entries, " + 1144.ToString("N0", CultureInfo.CurrentCulture)
                    + ", the names of replaced versions, " + 2402.ToString("N0", CultureInfo.CurrentCulture)
                    + ", and the statements of certificates taken away, " + 1230.ToString("N0", CultureInfo.CurrentCulture) + "."));
                Assert.That(Text(form, "KpgCompactConsequence"), Is.EqualTo(
                    "Nothing a client reaches changes. A copy of this database that has not taken this file in reads as "
                    + "before, and a copy that lost a summary entry stays stopped."));
            }
        }

        [TestCase(1144, 0, 1230, "the names of replaced summary entries, 1,144, and the statements of certificates taken away, 1,230")]
        [TestCase(1144, 0, 0, "the names of replaced summary entries, 1,144")]
        [TestCase(0, 0, 1230, "the statements of certificates taken away, 1,230")]
        [TestCase(0, 0, 0, "the names of replaced summary entries, 0")]
        [TestCase(1, 0, 1, "the names of replaced summary entries, 1, and the statements of certificates taken away, 1")]
        [TestCase(0, 2402, 0, "the names of replaced versions, 2,402")]
        [TestCase(3, 1, 0, "the names of replaced summary entries, 3, and the names of replaced versions, 1")]
        [TestCase(0, 1, 2, "the names of replaced versions, 1, and the statements of certificates taken away, 2")]
        [TestCase(3, 2402, 2, "the names of replaced summary entries, 3, the names of replaced versions, 2,402, and the statements of certificates taken away, 2")]
        public void The_line_of_what_moves_names_each_count_and_leaves_out_a_count_of_none_beside_the_others(int moved, int versions, int statements, string expected)
        {
            // `STORE.md` §643: worded for any number, a count of none left out beside the others.
            var culture = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            try
            {
                Assert.That(CompactForm.MovedLine(moved, versions, statements), Is.EqualTo("Moved into a record of their own: " + expected + "."));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Test]
        public void Compact_is_the_default_and_Escape_cancels()
        {
            using (var form = new CompactForm(1, 2, 3, 4, 5))
            {
                Assert.That(((Button)form.AcceptButton).Name, Is.EqualTo(GateTab.CompactConfirmButtonName));
                Assert.That(((Button)form.AcceptButton).Text, Is.EqualTo("Compact"));
                Assert.That(((Button)form.CancelButton).Name, Is.EqualTo(GateTab.CompactCancelButtonName), "Escape presses Cancel");
                Assert.That(((Button)form.CancelButton).Text, Is.EqualTo("Cancel"));
                form.Cancel();
                Assert.That(form.Compacted, Is.False);
            }

            using (var form = new CompactForm(1, 2, 3, 4, 5))
            {
                form.Compact();
                Assert.That(form.Compacted, Is.True);
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_dialog_with_its_longest_counts_fits_at_any_scaling(float scaling)
        {
            using (var larger = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling, Control.DefaultFont.Style))
            using (var form = new CompactForm(9999, 9999, 999999, 9999999, 9999999, larger))
            {
                form.CreateControl();
                form.PerformLayout();

                var room = form.PreferredSize - (form.Size - form.ClientSize);
                Assert.That(form.PreferredSize.Width, Is.LessThanOrEqualTo(SmallestScreenWidth * scaling), "wider than the smallest screen at " + scaling);
                Assert.That(form.PreferredSize.Height, Is.LessThanOrEqualTo(SmallestWorkingHeight * scaling), "taller than the smallest screen's working area at " + scaling);
                foreach (var name in new[] { GateTab.CompactConfirmButtonName, GateTab.CompactCancelButtonName, "KpgCompactRoom", "KpgCompactMoved", "KpgCompactConsequence" })
                {
                    var control = ControlTree.FindByName<Control>(form, name);
                    var inside = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.That(inside.Right, Is.LessThanOrEqualTo(room.Width), name + " is off the side at " + scaling);
                    Assert.That(inside.Bottom, Is.LessThanOrEqualTo(room.Height), name + " is off the bottom at " + scaling);
                }

                var consequence = ControlTree.FindByName<Label>(form, "KpgCompactConsequence");
                Assert.That(consequence.Height, Is.GreaterThan(consequence.Font.Height), "the sentences wrap rather than widen the dialog");
                Assert.That(form.AutoScroll, Is.False);
            }
        }

        private static string Text(Form form, string name)
        {
            var control = ControlTree.FindByName<Control>(form, name);
            Assert.That(control, Is.Not.Null, "no control called " + name);
            return control.Text;
        }
    }
}
