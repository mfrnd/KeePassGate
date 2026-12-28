using System;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Announces that an admission record has landed in a database, or that a client's own
    /// revocation has, so that anything drawn from the records can read them again.
    /// </summary>
    /// <remarks>
    /// **The clients page is the reason this exists.** Records are read from the live database on
    /// every connection and never cached, so the gate needs telling nothing: a record that lands
    /// takes effect on the next request with nothing reloaded. A page is not a request. It draws
    /// what it read when it was last asked to, and the only things that asked were a page coming
    /// forward and a revocation, so an operator who paired a client while looking at the clients
    /// page watched the pairing succeed and the list not change. Switching away and back was the
    /// whole of the remedy, which is a thing nobody should have to know.
    ///
    /// **The grant editor on a group or an entry dialog listens as well**, because the write that
    /// lands a record can name a profile the database did not, and the editor's pick list is the
    /// database's list of profiles: the approval is answered over the very dialog the editor is on.
    ///
    /// **And it is raised for an answer to a renewal the plugin's memory holds**, by
    /// `SessionAnswerNotice`, which nothing writes and the clients page draws all the same.
    ///
    /// **And it is raised once KeePass's progress window closed**, `GroupDialogs.WorkEnded`, since
    /// a synchronize under the settings dialog can bring a client or a revocation.
    ///
    /// **Announced rather than polled.** A timer would have to run whenever that page is showing,
    /// ask the database on every tick for a list that changes a few times a year, and still answer
    /// late by up to its own interval. The writer knows the exact moment a record is on the disk,
    /// and announcing it takes one line at the end of the one method that puts it there.
    ///
    /// **It carries nothing, deliberately.** A page reads its own database when it hears this, so
    /// naming the database in the event would only let a page decide not to do something it can do
    /// for nothing. It must not read somebody else's database, and it cannot: it has only its own.
    /// </remarks>
    public interface IAdmissionNotice
    {
        /// <summary>
        /// Raised once a record is written, saved, and read back from the database it went into,
        /// and once a client's revocation of itself or a standing answer to a renewal is saved and
        /// verified, and once the plugin's memory holds an answer to a renewal it did not, and once
        /// KeePass's progress window closed.
        /// </summary>
        /// <remarks>
        /// On the user interface thread: inside the write it follows, which is marshaled there, or
        /// in the post `SessionAnswerNotice` makes for an answer held in memory. A handler may
        /// touch controls directly.
        /// </remarks>
        event EventHandler Landed;
    }

    /// <summary>
    /// The one of these the plugin owns, handed to the writer to raise and to every panel to
    /// listen to.
    /// </summary>
    /// <remarks>
    /// The writer is given <see cref="Raise"/> as a plain action rather than this object, because
    /// what a writer needs to know about drawing is that something wants telling. It already takes
    /// `redraw` on the same terms.
    /// </remarks>
    public sealed class AdmissionNotice : IAdmissionNotice
    {
        public event EventHandler Landed;

        /// <summary>Announces that a record landed, to whoever is listening.</summary>
        public void Raise()
        {
            var listening = Landed;
            if (listening != null)
            {
                listening(this, EventArgs.Empty);
            }
        }
    }
}
