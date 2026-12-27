using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The keys that could answer the store chooser, `STORE.md` §649, pressed on a dialog shown
    /// where nobody sees it, since a key reaches a window only once it is shown.
    /// </summary>
    /// <remarks>
    /// Keeping sets every other store aside, so it takes a press, as on the authority chooser: no
    /// letter and no Enter keeps, wherever the focus is.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class StoreChooserKeysTests
    {
        private const int WmKeyDown = 0x0100;
        private const int WmKeyUp = 0x0101;
        private const int WmChar = 0x0102;

        [TestCase(GateTab.StoreChooserCancelButtonName)]
        [TestCase(GateTab.KeepStoreButtonName)]
        [TestCase(GateTab.StoreChooserListName)]
        public void A_bare_K_keeps_nothing(string name)
        {
            using (var dialog = Shown())
            {
                var control = Focus(ControlTree.FindByName<Control>(dialog, name));

                TestNativeMethods.PostMessage(control.Handle, WmChar, (IntPtr)'k', IntPtr.Zero);
                OffScreenForm.Pump();

                Assert.That(dialog.Chosen, Is.Null, "a K on " + name + " kept");
            }
        }

        [TestCase(GateTab.KeepStoreButtonName)]
        [TestCase(GateTab.StoreChooserListName)]
        public void Enter_keeps_nothing(string name)
        {
            using (var dialog = Shown())
            {
                var control = Focus(ControlTree.FindByName<Control>(dialog, name));
                Assume.That(ControlTree.FindByName<Button>(dialog, GateTab.KeepStoreButtonName).Enabled, Is.True);

                TestNativeMethods.PostMessage(control.Handle, WmKeyDown, (IntPtr)(int)Keys.Enter, IntPtr.Zero);
                TestNativeMethods.PostMessage(control.Handle, WmKeyUp, (IntPtr)(int)Keys.Enter, IntPtr.Zero);
                OffScreenForm.Pump();

                Assert.That(dialog.Chosen, Is.Null, "Enter on " + name + " kept");
                Assert.That(dialog.Visible, Is.True, "and the question still stands");
            }
        }

        [Test]
        public void Escape_cancels()
        {
            using (var dialog = Shown())
            {
                var list = Focus(ControlTree.FindByName<Control>(dialog, GateTab.StoreChooserListName));

                TestNativeMethods.PostMessage(list.Handle, WmKeyDown, (IntPtr)(int)Keys.Escape, IntPtr.Zero);
                TestNativeMethods.PostMessage(list.Handle, WmKeyUp, (IntPtr)(int)Keys.Escape, IntPtr.Zero);
                OffScreenForm.Pump();

                Assert.That(dialog.Chosen, Is.Null);
                Assert.That(dialog.DialogResult, Is.EqualTo(DialogResult.Cancel));
            }
        }

        [Test]
        public void Space_on_a_focused_Keep_still_keeps()
        {
            // The press that is left, beside a click: what makes the tests above about stray keys
            // rather than about a button that cannot be pressed at all.
            using (var dialog = Shown())
            {
                var keep = Focus(ControlTree.FindByName<Button>(dialog, GateTab.KeepStoreButtonName));

                TestNativeMethods.PostMessage(keep.Handle, WmKeyDown, (IntPtr)(int)Keys.Space, IntPtr.Zero);
                TestNativeMethods.PostMessage(keep.Handle, WmKeyUp, (IntPtr)(int)Keys.Space, IntPtr.Zero);
                OffScreenForm.Pump();

                Assert.That(dialog.Chosen, Is.EqualTo(dialog.Selected().Name));
            }
        }

        /// <summary>A store chooser over the database's own store and a store from outside, shown where nobody sees it.</summary>
        private static StoreChooserForm Shown()
        {
            var store = new MemoryStore();
            StoreChooserTests.Own(store, 1);
            StoreChooserTests.Foreign(store, StoreComposer.Key("from outside"));
            StoreChoice choice;
            using (var reading = store.Read())
            {
                choice = StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);
            }

            var dialog = new StoreChooserForm(choice, null)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-4000, -4000),
                ShowInTaskbar = false
            };

            dialog.Show();
            OffScreenForm.Pump();
            Assert.That(dialog.Selected(), Is.Null, "showing the dialog selects no store");
            dialog.Select(choice.Options.First(option => option.CanKeep).Name);
            Assume.That(dialog.Selected(), Is.Not.Null.And.Property(nameof(StoreOption.CanKeep)).True, "a store that can be kept is selected");
            return dialog;
        }

        private static T Focus<T>(T control)
            where T : Control
        {
            control.Focus();
            OffScreenForm.Pump();
            Assert.That(control.Focused, Is.True, "the key has to start where an operator would press it");
            return control;
        }
    }
}
