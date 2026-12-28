using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Diagnostics;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class TabPageInjectorTests
    {
        private RecordingGateLog _log;
        private StubPanelFactory _panels;
        private TabPageInjector _injector;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingGateLog();
            _panels = new StubPanelFactory();
            _injector = new TabPageInjector(_panels, _log);
        }

        [Test]
        public void Attaching_adds_one_page_captioned_KPG_at_the_end()
        {
            using (var form = Dialogs.WithNestedTabControl("General", "Security"))
            {
                Assert.That(_injector.Attach(form), Is.True);

                var tabs = Dialogs.TabsOf(form);
                Assert.That(tabs.TabPages.Cast<TabPage>().Select(p => p.Text),
                    Is.EqualTo(new[] { "General", "Security", GateTab.Text }));
            }
        }

        [Test]
        public void The_page_carries_the_control_name_everything_finds_it_by()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(form);

                var page = PageOf(form);
                Assert.That(page.Name, Is.EqualTo(GateTab.PageControlName));
            }
        }

        [Test]
        public void A_second_page_is_told_apart_by_its_name_rather_than_its_caption()
        {
            // The plugin builds two different pages across three dialogs, and both carry the
            // plugin's name because that is what somebody is looking for. They never appear beside
            // each other, so the caption does not have to tell them apart; the control name does,
            // and that is what everything here finds them by.
            var editor = new TabPageInjector(
                _panels, _log, "m_tabMain", GrantTab.Text, GrantTab.PageControlName);

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(editor.Attach(form), Is.True);

                var page = Dialogs.TabsOf(form).TabPages.Cast<TabPage>().Last();

                Assert.That(page.Text, Is.EqualTo(GrantTab.Text));
                Assert.That(page.Name, Is.EqualTo(GrantTab.PageControlName));
                Assert.That(GrantTab.PageControlName, Is.Not.EqualTo(GateTab.PageControlName));
            }
        }

        [Test]
        public void The_page_holds_the_factory_panel_filling_it()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(form);

                var page = PageOf(form);
                Assert.That(_panels.CreatedCount, Is.EqualTo(1));
                Assert.That(page.Controls.Cast<Control>().Single(), Is.SameAs(_panels.Last));
                Assert.That(_panels.Last.Dock, Is.EqualTo(DockStyle.Fill));
            }
        }

        [Test]
        public void The_page_reads_left_to_right_on_a_dialog_that_reads_right_to_left()
        {
            // A right to left translation sets the dialog before the page is built. Inherited, it
            // draws `2-ops` and `ops-2` alike, so the one chosen by what it reads is the other.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                form.RightToLeft = RightToLeft.Yes;

                _injector.Attach(form);

                Assert.That(PageOf(form).RightToLeft, Is.EqualTo(RightToLeft.No));
                Assert.That(_panels.Last.RightToLeft, Is.EqualTo(RightToLeft.No),
                    "and everything on it, which inherits from the page");
            }
        }

        [Test]
        public void Attaching_twice_leaves_one_page_and_builds_one_panel()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(_injector.Attach(form), Is.True);
                Assert.That(_injector.Attach(form), Is.True);

                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(2));
                Assert.That(_panels.CreatedCount, Is.EqualTo(1));
                Assert.That(_injector.AttachedCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void Two_dialogs_open_at_once_each_get_their_own_page()
        {
            using (var first = Dialogs.WithNestedTabControl("General"))
            using (var second = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(first);
                _injector.Attach(second);

                Assert.That(_injector.AttachedCount, Is.EqualTo(2));
                Assert.That(PageOf(first), Is.Not.SameAs(PageOf(second)));
            }
        }

        [Test]
        public void A_dialog_without_a_tab_control_is_refused_and_reported()
        {
            using (var form = Dialogs.WithoutTabControl())
            {
                Assert.That(_injector.Attach(form), Is.False);
                Assert.That(_injector.AttachedCount, Is.Zero);
                Assert.That(_log.Warnings.Any(w => w.Message.Contains("no tab control")), Is.True);
            }
        }

        [Test]
        public void A_null_form_is_refused_rather_than_throwing()
        {
            Assert.That(_injector.Attach(null), Is.False);
            Assert.That(_log.Warnings, Is.Not.Empty);
        }

        [Test]
        public void A_renamed_tab_control_is_used_as_a_fallback_and_the_fallback_is_reported()
        {
            using (var form = Dialogs.WithTabControlNamed("m_tabSomethingElse", "General"))
            {
                Assert.That(_injector.Attach(form), Is.True);
                Assert.That(PageOf(form), Is.Not.Null);
                Assert.That(_log.Warnings.Any(w => w.Message.Contains("falling back")), Is.True);
            }
        }

        [Test]
        public void The_named_tab_control_wins_over_an_earlier_unnamed_one()
        {
            using (var form = new Form())
            {
                var decoy = new TabControl { Name = "m_tabDecoy" };
                var real = new TabControl { Name = KeePassContract.DatabaseSettingsTabControlName };
                form.Controls.Add(decoy);
                form.Controls.Add(real);

                _injector.Attach(form);

                Assert.That(decoy.TabPages.Count, Is.Zero);
                Assert.That(real.TabPages.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_panel_that_throws_leaves_no_page_behind_and_is_reported()
        {
            var injector = new TabPageInjector(new ThrowingPanelFactory(), _log);
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(injector.Attach(form), Is.False);
                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(1));
                Assert.That(injector.AttachedCount, Is.Zero);
                Assert.That(_log.Errors.Any(e => e.Error != null && e.Error.Message == ThrowingPanelFactory.Message), Is.True);
            }
        }

        [Test]
        public void A_panel_that_is_silently_missing_leaves_no_empty_page()
        {
            var injector = new TabPageInjector(new NullPanelFactory(), _log);
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(injector.Attach(form), Is.False);
                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(1));
                Assert.That(_log.Errors, Is.Not.Empty);
            }
        }

        [Test]
        public void A_panel_the_page_would_not_take_is_let_go_of_with_the_page()
        {
            // Built, then docked and added, and a failure in either of the last two disposed the
            // page alone. The panel had never reached the page, so nothing disposed it, and
            // whatever it had subscribed to as it was built went on holding it.
            var panels = new RefusedPanelFactory();
            var injector = new TabPageInjector(panels, _log);

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(injector.Attach(form), Is.False);
                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(1));

                Assert.That(panels.Last, Is.Not.Null, "no panel was built, so nothing was measured");
                Assert.That(panels.Last.IsDisposed, Is.True, "the refused panel was left to live on");
            }
        }

        [Test]
        public void A_page_is_scaled_as_the_dialog_it_lands_on_was()
        {
            // KeePass's dialogs scale by their font as they are built, before this page exists, so
            // that pass never reaches it. Left alone, it sat eight pixels in from its edge on a
            // dialog at 200 percent whose own pages sat twice as far in.
            var panels = new InsetPanelFactory();
            var injector = new TabPageInjector(panels, _log);

            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var twice = new System.Drawing.Font(form.Font.FontFamily, form.Font.Size * 2))
            {
                form.AutoScaleMode = AutoScaleMode.Font;
                form.Font = twice;

                var scale = Spacing.ScaleOf(form);
                Assert.That(scale.Width, Is.GreaterThan(1.5F), "the dialog was not drawn larger");

                Assert.That(injector.Attach(form), Is.True);

                Assert.That(panels.Last.Padding.Left, Is.EqualTo((int)System.Math.Round(Spacing.Gap * scale.Width)));
                Assert.That(panels.Last.Padding.Top, Is.EqualTo((int)System.Math.Round(Spacing.Gap * scale.Height)));
            }
        }

        [Test]
        public void A_page_on_a_dialog_drawn_as_designed_is_left_as_it_was_built()
        {
            var panels = new InsetPanelFactory();
            var injector = new TabPageInjector(panels, _log);

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(Spacing.ScaleOf(form), Is.EqualTo(Spacing.AsDesigned));
                Assert.That(injector.Attach(form), Is.True);

                Assert.That(panels.Last.Padding, Is.EqualTo(new Padding(Spacing.Gap)));
            }
        }

        [Test]
        public void Detaching_removes_the_page_and_leaves_the_hosts_own_tabs_in_order()
        {
            using (var form = Dialogs.WithNestedTabControl("General", "Security", "Advanced"))
            {
                _injector.Attach(form);
                _injector.Detach(form);

                var tabs = Dialogs.TabsOf(form);
                Assert.That(tabs.TabPages.Cast<TabPage>().Select(p => p.Text),
                    Is.EqualTo(new[] { "General", "Security", "Advanced" }));
                Assert.That(_injector.AttachedCount, Is.Zero);
            }
        }

        [Test]
        public void Detaching_disposes_the_page_and_the_panel_it_held()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(form);
                var page = PageOf(form);
                var panel = _panels.Last;

                _injector.Detach(form);

                Assert.That(page.IsDisposed, Is.True);
                Assert.That(panel.IsDisposed, Is.True);
            }
        }

        [Test]
        public void Detaching_a_form_that_was_never_attached_does_nothing()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.DoesNotThrow(() => _injector.Detach(form));
                Assert.DoesNotThrow(() => _injector.Detach(null));
                Assert.That(_log.Errors, Is.Empty);
            }
        }

        [Test]
        public void Attaching_again_after_a_detach_works()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(form);
                _injector.Detach(form);

                Assert.That(_injector.Attach(form), Is.True);
                Assert.That(PageOf(form), Is.Not.Null);
                Assert.That(_panels.CreatedCount, Is.EqualTo(2));
            }
        }

        [Test]
        public void DetachAll_clears_every_dialog()
        {
            using (var first = Dialogs.WithNestedTabControl("General"))
            using (var second = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(first);
                _injector.Attach(second);

                _injector.DetachAll();

                Assert.That(_injector.AttachedCount, Is.Zero);
                Assert.That(PageOf(first), Is.Null);
                Assert.That(PageOf(second), Is.Null);
            }
        }

        [Test]
        public void DetachAll_on_nothing_is_harmless()
        {
            Assert.DoesNotThrow(() => _injector.DetachAll());
            Assert.That(_log.Errors, Is.Empty);
        }

        [Test]
        public void A_dialog_that_closes_without_being_announced_still_detaches()
        {
            // KeePass does announce closing windows, so this is defense in depth rather than the
            // expected path. It is the difference between a leak and a bug report.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _injector.Attach(form);

                form.RaiseClosed();

                Assert.That(_injector.AttachedCount, Is.Zero);
            }
        }

        [Test]
        public void A_panel_that_will_not_go_as_an_unannounced_dialog_closes_is_counted_rather_than_thrown()
        {
            // The close handler above runs the detach the host normally runs first, as KeePass's
            // dialog closes and with nothing of KeePass's around it. A defect in disposing the
            // panel there went past `Release`'s filter into WinForms, which keeps the dialog open.
            var incidents = new GateIncidents(_log);
            var injector = new TabPageInjector(
                new PanelThatWillNotGoFactory(),
                _log,
                KeePassContract.DatabaseSettingsTabControlName,
                GateTab.Text,
                GateTab.PageControlName,
                null,
                incidents);

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(injector.Attach(form), Is.True);

                Assert.DoesNotThrow(() => form.RaiseClosed());

                Assert.That(incidents.Count, Is.EqualTo(1));
                Assert.That(incidents.Recent.Single(), Does.Contain(nameof(System.NullReferenceException)));
            }
        }

        [Test]
        public void IsAttached_reports_what_the_dialog_actually_carries()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(_injector.IsAttached(form), Is.False);
                _injector.Attach(form);
                Assert.That(_injector.IsAttached(form), Is.True);
                _injector.Detach(form);
                Assert.That(_injector.IsAttached(form), Is.False);
            }
        }

        [Test]
        public void The_page_carries_the_plugins_icon_and_gives_it_back()
        {
            // A tab strip shows pictures only if the whole control has an image list, and the three
            // KeePass dialogs this lands on bring none. So one is made here, which makes every tab
            // on that dialog a little taller: WinForms has no way to put a picture on one tab and
            // leave the others alone. Taking it away again is what leaves the dialog as it was.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                var tabs = Dialogs.TabsOf(form);
                Assert.That(tabs.ImageList, Is.Null, "the dialog brought its own");

                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => new System.Drawing.Bitmap(16, 16));

                Assert.That(injector.Attach(form), Is.True);

                Assert.That(tabs.ImageList, Is.Not.Null);
                Assert.That(tabs.ImageList.Images.Count, Is.EqualTo(1));
                Assert.That(PageOf(form).ImageIndex, Is.EqualTo(0));

                injector.DetachAll();

                Assert.That(tabs.ImageList, Is.Null, "the dialog is left as it was found");
            }
        }

        [Test]
        public void The_picture_lives_as_long_as_the_list_that_shows_it()
        {
            // Neither platform has read the picture when `Images.Add` returns: Windows reads it when
            // the list's handle is made, and Mono when the tab is first drawn, so a picture disposed
            // as soon as the list had it was one neither could be relied on to draw. A disposed
            // GDI+ image answers its size with `ArgumentException`.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                System.Drawing.Image made = null;
                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => made = new System.Drawing.Bitmap(16, 16));

                Assert.That(injector.Attach(form), Is.True);
                Assert.That(made, Is.Not.Null);
                Assert.That(() => made.Width, Throws.Nothing, "still there while the tab can be drawn");

                injector.DetachAll();

                Assert.That(() => made.Width, Throws.ArgumentException, "and let go with the list");
            }
        }

        [Test]
        public void The_list_goes_before_the_picture_it_shows()
        {
            // Mono reads the picture whenever its list draws, so the list goes first: a picture
            // disposed under a list that can still draw it is one that list cannot draw. Windows has
            // its own copy by then, which is why this asks about the order rather than about
            // anything drawn.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                System.Drawing.Image made = null;
                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => made = new System.Drawing.Bitmap(16, 16));

                Assert.That(injector.Attach(form), Is.True);

                bool? aliveAsTheListWent = null;
                Dialogs.TabsOf(form).ImageList.Disposed += (sender, e) => aliveAsTheListWent = Alive(made);

                injector.DetachAll();

                Assert.That(aliveAsTheListWent, Is.True, "the picture was still there when its list went");
                Assert.That(Alive(made), Is.False, "and went after it");
            }
        }

        [Test]
        public void A_picture_the_list_will_not_take_is_still_let_go_with_the_tab()
        {
            // An image list holds pictures of 1 to 256 pixels a side and refuses anything larger
            // as its size is set, so this list never reaches the control and the tab is a tab
            // without a picture. The picture was recorded before that, and goes when the tab does.
            // So does the list, recorded before its size was set, which nothing outside can see:
            // nothing else ever held it.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                System.Drawing.Image made = null;
                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => made = new System.Drawing.Bitmap(300, 300));

                Assert.That(injector.Attach(form), Is.True);
                Assert.That(Dialogs.TabsOf(form).ImageList, Is.Null);
                Assert.That(_log.Warnings.Any(w => w.Message.Contains("could not be given an icon")), Is.True);
                Assert.That(Alive(made), Is.True);

                injector.DetachAll();

                Assert.That(Alive(made), Is.False, "let go with the tab");
            }
        }

        [Test]
        public void A_panel_that_fails_in_a_way_no_page_expects_still_takes_its_page_with_it()
        {
            // The settings tab's panel threw `InvalidCastException` as it was built, for a record
            // whose certificate named Ed25519, and the page made for it was disposed only for a
            // failure of the user interface, and the page and everything on it were left to the
            // garbage collector every time the dialog opened. This panel throws the same as the
            // page takes it, which is the one moment the page can be seen from outside.
            var panels = new HeldPanelFactory();
            var injector = new TabPageInjector(panels, _log);

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                Assert.That(() => injector.Attach(form), Throws.InstanceOf<System.InvalidCastException>());
                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(1));
                Assert.That(injector.AttachedCount, Is.Zero);

                var panel = panels.Last;
                Assert.That(panel.HeldBy, Is.Not.Null, "the panel never reached a page, so nothing was measured");
                Assert.That(panel.HeldBy.IsDisposed, Is.True, "the page was left to live on");
                Assert.That(panel.IsDisposed, Is.True, "and the panel on it");
            }
        }

        [Test]
        public void A_tab_strip_that_throws_on_taking_the_page_is_left_without_it()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                var tabs = Dialogs.TabsOf(form);
                Control refused = null;
                ControlEventHandler refusing = (sender, e) =>
                {
                    refused = e.Control;
                    throw new System.InvalidCastException("an invented failure of another plugin");
                };
                tabs.ControlAdded += refusing;
                var injector = new TabPageInjector(_panels, _log);

                Assert.That(() => injector.Attach(form), Throws.InstanceOf<System.InvalidCastException>());

                Assert.That(tabs.TabPages.Count, Is.EqualTo(1));
                Assert.That(refused.IsDisposed, Is.True);
                Assert.That(injector.AttachedCount, Is.Zero);

                tabs.ControlAdded -= refusing;
                Assert.That(injector.Attach(form), Is.True);
                Assert.That(tabs.TabPages.Count, Is.EqualTo(2), "a second announcement adds a single tab");
            }
        }

        [Test]
        public void A_list_of_icons_put_on_the_strip_after_the_attach_is_left_there()
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var theirs = new ImageList())
            {
                var tabs = Dialogs.TabsOf(form);
                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => new System.Drawing.Bitmap(16, 16));
                Assert.That(injector.Attach(form), Is.True);
                tabs.ImageList = theirs;

                injector.Detach(form);

                Assert.That(tabs.ImageList, Is.SameAs(theirs));
            }
        }

        [Test]
        public void A_panel_that_fails_in_a_way_no_page_expects_is_counted_as_an_incident()
        {
            // A failure of reflection out of a panel being built is a defect, since nothing the
            // attach calls reaches into KeePass by reflection without catching its own. Taken for
            // an attach that failed, it was logged as one more dialog the tab could not go on and
            // never counted, so the plugin's window showed nothing wrong.
            var incidents = new GateIncidents(_log);
            var windows = new FakeWindowEventSource();
            var injector = new TabPageInjector(
                new HeldPanelFactory(),
                _log,
                KeePassContract.DatabaseSettingsTabControlName,
                GateTab.Text,
                GateTab.PageControlName,
                null,
                incidents);

            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var host = new GateHost(
                windows, new TypeNameFormMatcher(form.GetType().FullName), injector, incidents, _log))
            {
                host.Start();

                Assert.DoesNotThrow(() => windows.RaiseWindowAdded(form));

                Assert.That(incidents.Count, Is.EqualTo(1));
                Assert.That(incidents.Recent.Single(), Does.Contain(nameof(System.InvalidCastException)));
                Assert.That(Dialogs.TabsOf(form).TabPages.Count, Is.EqualTo(1));
            }
        }

        /// <summary>Whether a GDI+ image has not been disposed, which its size is how to ask.</summary>
        private static bool Alive(System.Drawing.Image image)
        {
            try
            {
                return image.Width > 0;
            }
            catch (System.ArgumentException)
            {
                return false;
            }
        }

        [Test]
        public void A_dialog_with_no_icon_to_offer_still_gets_its_tab()
        {
            // The tests of this have no icon to offer, and neither has any KeePass with no main
            // window to read icons off. A tab without a picture on it is a tab.
            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => null);

                Assert.That(injector.Attach(form), Is.True);
                Assert.That(PageOf(form), Is.Not.Null);
                Assert.That(Dialogs.TabsOf(form).ImageList, Is.Null);
            }
        }

        [Test]
        public void A_dialog_that_brought_its_own_image_list_keeps_it_untouched()
        {
            // The list belongs to whoever made it, so nothing of ours goes into it: an entry
            // added here would still be there after the detach, and taking it out again would
            // renumber what that plugin had already put in. A tab without a picture is a tab.
            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var theirs = new ImageList())
            {
                var tabs = Dialogs.TabsOf(form);
                theirs.Images.Add(new System.Drawing.Bitmap(16, 16));
                tabs.ImageList = theirs;

                var injector = new TabPageInjector(
                    _panels,
                    _log,
                    KeePassContract.DatabaseSettingsTabControlName,
                    GateTab.Text,
                    GateTab.PageControlName,
                    () => new System.Drawing.Bitmap(16, 16));

                Assert.That(injector.Attach(form), Is.True);

                Assert.That(tabs.ImageList, Is.SameAs(theirs), "the list is somebody else's");
                Assert.That(theirs.Images.Count, Is.EqualTo(1), "and holds only what it held");
                Assert.That(PageOf(form).ImageIndex, Is.EqualTo(-1));

                injector.DetachAll();

                Assert.That(tabs.ImageList, Is.SameAs(theirs), "left exactly as it was found");
                Assert.That(theirs.Images.Count, Is.EqualTo(1));
            }
        }

        private static TabPage PageOf(Form form)
        {
            return ControlTree.FindByName<TabPage>(form, GateTab.PageControlName);
        }

        /// <summary>A factory whose panel cannot be docked, which is one way a page refuses it.</summary>
        private sealed class RefusedPanelFactory : IGatePanelFactory
        {
            public Control Last { get; private set; }

            public Control CreatePanel(Form dialog)
            {
                Last = new PanelThatWillNotDock();
                return Last;
            }
        }

        private sealed class PanelThatWillNotDock : Panel
        {
            public override DockStyle Dock
            {
                get { return base.Dock; }
                set { throw new System.InvalidOperationException("this panel cannot be docked"); }
            }
        }

        /// <summary>A factory whose panel throws a defect's exception as it is disposed.</summary>
        private sealed class PanelThatWillNotGoFactory : IGatePanelFactory
        {
            public Control CreatePanel(Form dialog)
            {
                return new PanelThatWillNotGo();
            }
        }

        private sealed class PanelThatWillNotGo : Panel
        {
            private bool _thrown;

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing && !_thrown)
                {
                    _thrown = true;
                    throw new System.NullReferenceException("this panel would not go");
                }
            }
        }

        /// <summary>A factory whose panel throws a reflection failure as a page takes it.</summary>
        private sealed class HeldPanelFactory : IGatePanelFactory
        {
            public PanelThatThrowsOnceHeld Last { get; private set; }

            public Control CreatePanel(Form dialog)
            {
                Last = new PanelThatThrowsOnceHeld();
                return Last;
            }
        }

        /// <summary>
        /// A panel that remembers what took it and then throws `InvalidCastException`, which is
        /// what `Expected.OfReflection` names and `Expected.OfUserInterface` does not.
        /// </summary>
        private sealed class PanelThatThrowsOnceHeld : Panel
        {
            public Control HeldBy { get; private set; }

            protected override void OnParentChanged(System.EventArgs e)
            {
                base.OnParentChanged(e);
                if (Parent != null && HeldBy == null)
                {
                    HeldBy = Parent;
                    throw new System.InvalidCastException("this panel would not be built");
                }
            }
        }

        /// <summary>A factory whose panel is inset as the plugin's pages are, so a scaling shows.</summary>
        private sealed class InsetPanelFactory : IGatePanelFactory
        {
            public Control Last { get; private set; }

            public Control CreatePanel(Form dialog)
            {
                Last = new Panel { Padding = new Padding(Spacing.Gap) };
                return Last;
            }
        }
    }
}
