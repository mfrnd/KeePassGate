using System;
using System.Drawing;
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
    /// The lines the Assignments list draws across itself: a line under each group's last line, the
    /// list's last line among them, and none between the lines of a group.
    /// </summary>
    /// <remarks>
    /// **Shown, so it runs alone and holds the desktop**, for the reason `GrantDrawingTests` gives:
    /// a grid with no window lays nothing out and draws nothing.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class AssignmentListDrawingTests
    {
        [Test]
        public void A_line_is_drawn_under_each_group_s_last_line_and_none_inside_a_group()
        {
            using (var form = OffScreenForm.New())
            using (var list = new AssignmentList())
            {
                list.Dock = DockStyle.Fill;
                form.Controls.Add(list);
                form.Show();

                var records = new[] { Record("agent-nightly", "reader", "ops"), Record("agent-backup", "reader") };
                list.Fill(
                    new AdmissionListing(records, true),
                    records.ToDictionary(record => record.AdmissionKey, record => ClientReach.Reaches),
                    null,
                    DateTimeOffset.UtcNow);
                OffScreenForm.Pump();

                var grid = ControlTree.FindByName<DataGridView>(list, AssignmentList.ListName);
                Assert.That(grid, Is.Not.Null);
                grid.ClearSelection();
                OffScreenForm.Pump();

                Assert.That(list.Rows.Select(row => row.Last), Is.EqualTo(new[] { true, false, true }),
                    "agent-backup's one line, then agent-nightly's two");

                using (var picture = new Bitmap(grid.Width, grid.Height))
                {
                    grid.DrawToBitmap(picture, new Rectangle(0, 0, grid.Width, grid.Height));
                    var rule = grid.GridColor.ToArgb();

                    for (var row = 0; row < list.Rows.Count; row++)
                    {
                        var line = InPicture(grid, row);
                        var under = picture.GetPixel(line.Left + (line.Width / 2), line.Bottom - 1).ToArgb();

                        if (list.Rows[row].Last)
                        {
                            Assert.That(under, Is.EqualTo(rule), "line " + row + " ends its group, so a line is under it");
                        }
                        else
                        {
                            Assert.That(under, Is.Not.EqualTo(rule), "line " + row + " is inside its group, so nothing is under it");
                        }
                    }
                }

                form.Close();
                OffScreenForm.Pump();
            }
        }

        /// <summary>
        /// The rectangle of a line's client cell in a picture of the whole grid. The picture holds
        /// the grid's frame, and the cell's own rectangle does not count it.
        /// </summary>
        private static Rectangle InPicture(DataGridView grid, int row)
        {
            var cell = grid.GetCellDisplayRectangle(0, row, false);
            Assert.That(cell.Width, Is.GreaterThan(0), "line " + row + " was never laid out");
            cell.Offset((grid.Width - grid.ClientSize.Width) / 2, (grid.Height - grid.ClientSize.Height) / 2);
            return cell;
        }

        private static AdmissionRecord Record(string name, params string[] profiles)
        {
            using (var certificate = Minted.Named("CN=" + name)
                       .Lasting(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30))
                       .SelfSigned()
                       .Read())
            {
                return AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, profiles, InventedIssuer.Id);
            }
        }
    }
}
