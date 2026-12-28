using System;
using System.Collections.Generic;
using System.Windows.Forms;
using KeePassGate.Acl;
using KeePassGate.Ui;

namespace KeePassGate.Tests.Fakes
{
    /// <summary>
    /// Takes the writes of an OK on a node's tab: it keeps every change handed over, and gives the
    /// answer the test chose.
    /// </summary>
    internal sealed class FakeNodeRules : INodeRules
    {
        /// <summary>Every set of changes handed over, in order.</summary>
        public List<RuleChanges> Written { get; } = new List<RuleChanges>();

        /// <summary>
        /// The answer to a write: null when every change was kept, or the text the operator is told
        /// about the changes not kept.
        /// </summary>
        public string Refusal { get; set; }

        /// <summary>The exception a write throws, or null for none.</summary>
        public Exception Thrown { get; set; }

        public string Write(RuleChanges changes)
        {
            if (Thrown != null)
            {
                throw Thrown;
            }

            Written.Add(changes);
            return Refusal;
        }
    }

    /// <summary>A dialog source handing every dialog the same tab.</summary>
    internal sealed class FakeNodeDialogs : INodeDialogSource
    {
        private readonly NodeTab _tab;

        public FakeNodeDialogs(NodeTab tab)
        {
            _tab = tab;
        }

        public NodeTab TabFor(Form dialog)
        {
            return _tab;
        }
    }
}
