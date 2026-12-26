using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Pairing;

namespace KeePassGate.Ui
{
    /// <summary>
    /// What the tab says about outstanding invitations. Separate from the panel because the wording
    /// carries a warning the operator has to act on, and a form is a poor place to test one.
    /// </summary>
    public static class InvitationText
    {
        /// <summary>
        /// What the empty code box shows in gray, which is whenever there is no code an operator
        /// could hand to anybody.
        /// </summary>
        /// <remarks>
        /// **Including when one is in the book and this authority has expired**, which is a code
        /// nobody can redeem and nothing can bring back: `PAIRING.md` §311 refuses the redemption,
        /// and recreating the authority changes the digest the book answers on. The line over the
        /// box used to give the authority's expiry as the reason, which is the sentence the notice
        /// above the button is already showing whenever this state is reached, so the page stated
        /// one thing twice on a tab that is 449 by 314. The reason belongs to the notice, because
        /// that is the band that also names the remedy.
        ///
        /// **In the box and not on that line**, the operator's ruling of 2026-11-09: a line over an
        /// empty box stating that it is empty spent a line of the page on what the box can show by
        /// itself. See `CodeBox`, which keeps it out of the box's text.
        /// </remarks>
        public const string None = "No code is outstanding.";

        /// <summary>
        /// Said after the copy button, because a copy that worked and a copy that did nothing look
        /// identical on screen.
        /// </summary>
        public const string Copied = "The code is on the clipboard.";

        /// <summary>
        /// Said when the copy button is pressed over a code that is no longer outstanding.
        /// </summary>
        /// <remarks>
        /// It has run out or been spent since the page last looked, and the gate drops a
        /// connection that presents it without saying anything, so nothing is copied and the box
        /// is emptied: handing it over would send somebody off to fail.
        /// </remarks>
        public const string NotCopied = "That code is no longer outstanding, so nothing was copied.";

        /// <summary>
        /// The clipboard is one lock the whole desktop shares, so any program can be holding it
        /// when we ask. The box is still on screen, so there is something the operator can do.
        /// </summary>
        public const string ClipboardBusy =
            "Another program is holding the clipboard. Select the code and copy it.";

        public const string NoAuthority =
            "This database has no authority, so there is nothing to invite anybody to.";

        /// <summary>
        /// Said when the authority on screen has not reached the database yet.
        /// </summary>
        /// <remarks>
        /// The tab reads its own unapplied changes, so an authority created a moment ago describes
        /// itself here perfectly well. The gate reads the live database and would find nothing, so
        /// a code minted now would look right, count down, and resolve to nothing at all.
        /// </remarks>
        public const string AuthorityWaiting =
            "This authority has not been applied yet. Press OK, reopen this dialog, and invite then.";

        /// <summary>
        /// Said when a profile edit on this dialog has not reached the database yet.
        /// </summary>
        /// <remarks>
        /// The button is dead in this state, so nothing an operator does with it reaches this.
        /// What does is a profile typed on the second page after the clients page was last drawn,
        /// which leaves a live button over a list that is about to change under whoever is
        /// approved next.
        /// </remarks>
        public const string ProfilesWaiting =
            "A profile change has not been applied yet. Press OK, reopen this dialog, and invite then.";

        /// <summary>
        /// Shown when the store is full, `STORE.md` §643, which the gate answers a pairing
        /// `frozen` over.
        /// </summary>
        /// <remarks>
        /// The button is off in this state, so what reaches this is a store that filled under the
        /// dialog after the clients page was last drawn, as a pairing landing there fills it.
        /// </remarks>
        public const string StoreFull = "The store is full, so no code was made.";

        /// <summary>
        /// A gate that listens nowhere answers no program, and a code does not outlive this
        /// KeePass, so the window under Tools is where the reason and the port are.
        /// </summary>
        public const string NotListening =
            "The gate is not listening, so no code was made. The " + GateName.Full + " window under Tools gives the reason.";

        /// <summary>
        /// The code that is outstanding, and what an approval dialog will call it, or nothing when
        /// no code is out.
        /// </summary>
        /// <remarks>
        /// A list arrives rather than one invitation because that is what the book holds, and it
        /// holds at most one per database. The soonest expiry is taken rather than the first, so
        /// this stays right whatever order they come in, and the identifier is read off that same
        /// invitation: a countdown about one and a name about another is worse than either alone.
        ///
        /// **The identifier is here because it is the only thing an approval dialog can be checked
        /// against.** The code is never shown there, so without this the dialog names the
        /// invitation with something the operator has never seen.
        /// </remarks>
        public static string For(IReadOnlyList<Invitation> invitations, DateTimeOffset now)
        {
            // Nothing, so that the line over the box goes: the empty box shows `None` itself.
            if (invitations == null || invitations.Count == 0)
            {
                return string.Empty;
            }

            var soonest = invitations.Aggregate(
                (earliest, invitation) => invitation.Expires < earliest.Expires ? invitation : earliest);

            var minutes = (int)Math.Ceiling((soonest.Expires - now).TotalMinutes);

            if (minutes <= 0)
            {
                return "The code has just run out.";
            }

            // What changes from one look to the next, and nothing else: the minutes and the name.
            // Three things about a code used to be a line of their own under it, and then a
            // second line of this one: that it lives in memory, that the first client to use it
            // spends it, and that renewing replaces it. They read the same on every visit, so they
            // are the box's tooltip now, `GateTab.InvitationBoxHelp`, the operator's ruling of
            // 2026-11-09, and the client list has the line back. No full stop after the name,
            // which would read as part of it.
            return "Expires in " + minutes.ToString(CultureInfo.InvariantCulture) + " min; "
                + "the approval dialog shows " + soonest.Id;
        }
    }
}
