using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Ui;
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
        public void It_states_the_room_before_and_after_the_names_moved_and_what_the_compaction_rests_on()
        {
            using (var form = new CompactForm(3120, 7940, 1144))
            {
                Assert.That(form.Text, Is.EqualTo("Compact the store"));
                Assert.That(form.Name, Is.EqualTo(GateTab.CompactFormName));
                Assert.That(Text(form, "KpgCompactRoom"), Is.EqualTo(
                    "The store has room for about " + 3120.ToString("N0", CultureInfo.CurrentCulture) + " more changes. Compacted, it has room for about "
                    + 7940.ToString("N0", CultureInfo.CurrentCulture) + "."));
                Assert.That(Text(form, "KpgCompactMoved"), Is.EqualTo(
                    "Names of replaced summary entries moved into a record of their own: " + 1144.ToString("N0", CultureInfo.CurrentCulture) + "."));
                Assert.That(Text(form, "KpgCompactConsequence"), Is.EqualTo(
                    "Nothing a client reaches changes. A copy of this database that has not taken this file in reads as "
                    + "before, and a copy that lost a summary entry stays stopped."));
            }
        }

        [Test]
        public void Compact_is_the_default_and_Escape_cancels()
        {
            using (var form = new CompactForm(1, 2, 3))
            {
                Assert.That(((Button)form.AcceptButton).Name, Is.EqualTo(GateTab.CompactConfirmButtonName));
                Assert.That(((Button)form.AcceptButton).Text, Is.EqualTo("Compact"));
                Assert.That(((Button)form.CancelButton).Name, Is.EqualTo(GateTab.CompactCancelButtonName), "Escape presses Cancel");
                Assert.That(((Button)form.CancelButton).Text, Is.EqualTo("Cancel"));
                form.Cancel();
                Assert.That(form.Compacted, Is.False);
            }

            using (var form = new CompactForm(1, 2, 3))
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
            using (var form = new CompactForm(9999, 9999, 999999, larger))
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
