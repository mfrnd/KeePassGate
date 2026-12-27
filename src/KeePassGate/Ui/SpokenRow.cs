using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// A row of a table that tells UI automation more than its cells show.
    /// </summary>
    /// <remarks>
    /// The focus of a table is on a cell and never on a row, so a text a screen reader is to read
    /// out as the operator moves down the table belongs on a <see cref="SpokenCell"/> as well.
    /// </remarks>
    internal class SpokenRow : DataGridViewRow
    {
        /// <summary>The row's name, or null for the name WinForms makes of its place.</summary>
        public string Spoken { get; set; }

        /// <summary>A text about the row beside its name, or null for none.</summary>
        public string Description { get; set; }

        public override object Clone()
        {
            var clone = (SpokenRow)base.Clone();
            clone.Spoken = Spoken;
            clone.Description = Description;
            return clone;
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new Accessible(this);
        }

        private sealed class Accessible : DataGridViewRowAccessibleObject
        {
            private readonly SpokenRow _row;

            public Accessible(SpokenRow row)
                : base(row)
            {
                _row = row;
            }

            public override string Name
            {
                get { return _row.Spoken ?? base.Name; }
            }

            public override string Description
            {
                get { return _row.Description ?? base.Description; }
            }

            /// <summary>
            /// The description again, since UI automation reads the help as its help text and
            /// hands the description out only in the legacy pattern, where nothing reads it.
            /// </summary>
            public override string Help
            {
                get { return _row.Description ?? base.Help; }
            }
        }
    }

    /// <summary>
    /// A cell of text that tells UI automation more than it shows, as <see cref="SpokenRow"/> does
    /// for its row.
    /// </summary>
    internal sealed class SpokenCell : DataGridViewTextBoxCell
    {
        /// <summary>
        /// The cell's name, or null for the name WinForms makes of its column and its row.
        /// </summary>
        public string Spoken { get; set; }

        /// <summary>A text about the cell beside its name and its value, or null for none.</summary>
        public string Description { get; set; }

        public override object Clone()
        {
            var clone = (SpokenCell)base.Clone();
            clone.Spoken = Spoken;
            clone.Description = Description;
            return clone;
        }

        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new Accessible(this);
        }

        private sealed class Accessible : DataGridViewCellAccessibleObject
        {
            private readonly SpokenCell _cell;

            public Accessible(SpokenCell cell)
                : base(cell)
            {
                _cell = cell;
            }

            public override string Name
            {
                get { return _cell.Spoken ?? base.Name; }
            }

            /// <summary>The text shown, which WinForms gives as `(null)` for an empty cell.</summary>
            public override string Value
            {
                get { return _cell.FormattedValue as string ?? string.Empty; }
            }

            public override string Description
            {
                get { return string.IsNullOrEmpty(_cell.Description) ? base.Description : _cell.Description; }
            }

            /// <summary>The description again, for the reason the row's help is.</summary>
            public override string Help
            {
                get { return string.IsNullOrEmpty(_cell.Description) ? base.Help : _cell.Description; }
            }
        }
    }
}
