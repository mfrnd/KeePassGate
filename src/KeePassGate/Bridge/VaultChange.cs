using System;
using KeePassGate.Vault;

namespace KeePassGate.Bridge
{
    /// <summary>What a change did, and how to put it back if it never reaches the disk.</summary>
    /// <remarks>
    /// **The undo comes from the change itself**, because only the change knows it: the entry
    /// that was created, the string that was written over, the group a removal came out of. A
    /// writer holding a database cannot work any of that out afterwards, and a snapshot of the
    /// whole thing is not something KeePass offers.
    ///
    /// **A refusal carries none**, which is what the conversion below is for: `VaultWrite.Missing`
    /// and its neighbors are returned from a dozen places that touched nothing, and each of them
    /// stays the single line it was rather than restating that there is nothing to take back.
    ///
    /// **And an update that found the node already holding what it asked for carries none either**,
    /// because it touched nothing as well, and says so with <see cref="Unchanged"/>: unlike a
    /// refusal it is answered as having worked, so the writer has to be told that there is nothing
    /// to save rather than work it out.
    /// </remarks>
    public sealed class VaultChange
    {
        public VaultChange(VaultWrite outcome, Action undo)
        {
            Outcome = outcome;
            Undo = undo;
            Changed = true;
        }

        /// <summary>What the caller is told.</summary>
        public VaultWrite Outcome { get; private set; }

        /// <summary>Puts the database back as it was, or null when nothing was changed.</summary>
        public Action Undo { get; private set; }

        /// <summary>
        /// Whether the database was changed, and so whether there is anything to save.
        /// </summary>
        /// <remarks>
        /// False only for <see cref="Unchanged"/>. A refusal changed nothing either, and is never
        /// saved because it is a refusal, so the writer does not need this to know that.
        /// </remarks>
        public bool Changed { get; private set; }

        /// <summary>
        /// Whether what was written is still in the database, asked once its save has ended, or
        /// null for a change that is not asked, <see cref="Proven"/>.
        /// </summary>
        public Func<bool> Holds { get; private set; }

        /// <summary>
        /// The same change, believed only where it is shown to be in the database and in the file
        /// once its save has ended, and taken back out otherwise.
        /// </summary>
        /// <remarks>
        /// **For an admission**, whose certificate is handed over on the answer: every other change
        /// over a file that does not read back stays where it is, since nothing knows which of the
        /// two the file holds.
        /// </remarks>
        public VaultChange Proven(Func<bool> holds)
        {
            Holds = holds;
            return this;
        }

        /// <summary>
        /// A change made here, with its undo in hand before anything is touched.
        /// </summary>
        /// <remarks>
        /// **Any part can throw.** Keeping an entry's revision measures its history, which decrypts
        /// every protected value of it, a new protected value is encrypted, a touched node raises
        /// an event to every other plugin, and an outcome carrying a tag decrypts and digests the
        /// values its caller sees. A change left half made stood in memory, unmarked, for the next
        /// save to write although its client was told `500`. So whatever throws puts the change
        /// back first, and the exception goes on.
        /// </remarks>
        /// <param name="undo">Puts the node back as it was, however far the change came.</param>
        public static VaultChange Made(Action change, Func<VaultWrite> outcome, Action undo)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            if (outcome == null)
            {
                throw new ArgumentNullException(nameof(outcome));
            }

            return Guarded(
                () =>
                {
                    change();
                    return new VaultChange(outcome(), undo);
                },
                undo);
        }

        /// <summary>The next step after a change, which is taken back where the step throws.</summary>
        internal static T Guarded<T>(Func<T> step, Action undo)
        {
            if (undo == null)
            {
                throw new ArgumentNullException(nameof(undo));
            }

            var done = false;
            try
            {
                var answer = step();
                done = true;
                return answer;
            }
            finally
            {
                if (!done)
                {
                    undo();
                }
            }
        }

        /// <summary>An outcome that carries nothing to undo, which is what every refusal is.</summary>
        public static implicit operator VaultChange(VaultWrite outcome)
        {
            return new VaultChange(outcome, null);
        }

        /// <summary>
        /// An update every one of whose values the node already held, answered as having worked
        /// without anything being changed or saved.
        /// </summary>
        /// <remarks>
        /// `openapi.yaml` §504 argues it: writing anyway took a history revision, moved the node's
        /// modification time and usage count, and saved the whole database, for a request whose
        /// answer would have been the same without any of it. So a client with `update` and no
        /// other verb could move an entry's timestamps at will and, in `HistoryMaxItems` calls,
        /// push every real revision out of the history KeePass keeps so that an overwritten
        /// password can be recovered.
        ///
        /// **A body naming nothing is one of these**, since every value it names is already held,
        /// and it goes through the writer like any other update rather than being answered on the
        /// connection thread. It used to be answered there, with a lookup and its own copy of the
        /// precondition, which put a node that was busy or gone in front of the precondition on one
        /// path and behind it on the other, and asked the precondition outside the lock every
        /// other change asks it under.
        /// </remarks>
        public static VaultChange Unchanged(VaultWrite outcome)
        {
            return new VaultChange(outcome, null) { Changed = false };
        }
    }
}
