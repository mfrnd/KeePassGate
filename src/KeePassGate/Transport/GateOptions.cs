using System;
using System.Globalization;
using System.Text;

namespace KeePassGate.Transport
{
    /// <summary>
    /// What the transport will and will not do. Every limit here is a refusal the design names in
    /// `DESIGN.md` §104, gathered in one place so none of them is a number buried in a method.
    /// </summary>
    public sealed class GateOptions
    {
        /// <summary>
        /// No standard port. It binds loopback only, which a web page open in a browser on the
        /// machine reaches as well as a program does.
        ///
        /// Inside the range Windows gives out by itself, 49152 to 65535, so another program or a
        /// block Windows reserves can hold it. The gate then stays down and names the reason, and
        /// the operator sets another port; a lower default would not be safe either, since the
        /// range can be moved.
        /// </summary>
        public const int DefaultPort = 51776;

        /// <summary>
        /// Overrides the port. Read from the environment so that a test can take a free one
        /// without touching anybody's settings, and the only answer there is until an operator has
        /// somewhere to give one. The window under the Tools menu is where that setting is edited.
        /// </summary>
        public const string PortVariable = "KEEPASSGATE_PORT";

        /// <summary>
        /// <see cref="PairingBudget"/> as the gate starts with it, which is also how long an
        /// approval that could not be written is held for the client's retry.
        /// </summary>
        public static readonly TimeSpan DefaultPairingBudget = TimeSpan.FromMinutes(6);

        public GateOptions()
        {
            Port = DefaultPort;
            MaxHeadBytes = 8 * 1024;
            MaxBodyBytes = 1024 * 1024;
            MaxConnections = 32;
            Timeout = TimeSpan.FromSeconds(10);
            Budget = TimeSpan.FromSeconds(90);
            PairingBudget = DefaultPairingBudget;
            Linger = TimeSpan.FromSeconds(2);
        }

        public int Port { get; set; }

        /// <summary>The request line and headers together. Eight kilobytes, then refused.</summary>
        public int MaxHeadBytes { get; set; }

        /// <summary>One megabyte, refused by `Content-Length` before a byte of it is read.</summary>
        public int MaxBodyBytes { get; set; }

        /// <summary>
        /// How many connections are served at once. Everything past it is closed rather than
        /// queued.
        /// </summary>
        /// <remarks>
        /// The gate runs inside the password manager, and each connection holds a thread of the
        /// gate's own for as long as it is served, never a thread of KeePass's thread pool, which
        /// KeePass waits on from its own thread: `GateListener.Started` has the measurement. So
        /// this bounds the threads the gate holds, and leaves the pool alone however many a peer
        /// that proved nothing opens. Far more than any agent needs.
        /// </remarks>
        public int MaxConnections { get; set; }

        /// <summary>
        /// How long a single read or a single send may block before it fails.
        /// </summary>
        /// <remarks>
        /// A send is one TLS record, so this bounds neither a request nor an answer: a peer that
        /// moves a record inside it every time is never cut off by it. <see cref="Budget"/> is what
        /// bounds both.
        ///
        /// A send that fails does not end the connection there: Bouncy Castle then sends its fatal
        /// alert on the same socket, which waits as long again on a peer that reads nothing, and
        /// <see cref="Linger"/> runs after that. Such a peer keeps its slot for about twice this
        /// plus the linger, inside <see cref="Budget"/>.
        /// </remarks>
        public TimeSpan Timeout { get; set; }

        /// <summary>
        /// How long an answered connection waits on a quiet peer, once its own sending half is
        /// shut, before closing. Two seconds.
        /// </summary>
        /// <remarks>
        /// What the peer sent after its request is read and dropped first, because a socket
        /// closed over unread bytes is answered by the stack with a reset, and the reset discards
        /// the answer the peer has not read yet: `GateListener.Linger` has the reasons. A client
        /// that closes ends the wait at once, so this is the time a peer that neither sends nor
        /// closes keeps its slot. Two seconds is the pause Apache's lingering close allows between
        /// reads, and the connection's deadline bounds the whole.
        ///
        /// The quiet is counted from the gate's last write, which returns once the answer is in
        /// the gate's send buffer and not once the peer has read it. A peer still reading a large
        /// answer when the quiet ends reads the rest if it stays silent, and loses whatever it has
        /// not read if it sends anything after the close, since that is answered with a reset.
        /// </remarks>
        public TimeSpan Linger { get; set; }

        /// <summary>
        /// How long a connection may take to deliver its request once its name has resolved, and
        /// again to have its answer read, however slowly the peer sends or reads.
        /// </summary>
        /// <remarks>
        /// Separate from <see cref="Timeout"/> because that one bounds a read and not a
        /// conversation: a peer sending a byte just inside it satisfies every read and still never
        /// finishes, which is a thread held for as long as the caps allow rather than for ten
        /// seconds.
        ///
        /// **It bounds what the peer controls and stops there.** The connection's deadline is
        /// dropped the moment the whole request is off the wire, because after that the thread is
        /// blocked on this plugin rather than on the socket and closing the socket frees neither
        /// the thread nor the connection slot: all it does is destroy the answer to a write that
        /// lands anyway, leaving a client that has to guess whether its create happened and holds
        /// no identifier for the entry if it did. `GateListener.Deadline.Disarm` is where that is,
        /// with the argument. It is set again, counted afresh, once the answer is being written,
        /// because how fast an answer is read is the peer's doing: `GateListener.Deadline.Writing`.
        /// For an answer written as it is sent, that second span holds the plugin's reading of
        /// the values as well, so what it can cut short is the answer to a read and never a
        /// change, `DESIGN.md` §143.
        ///
        /// **It used to be said to have a floor**, and the floor was `DatabaseWriter.LockTimeout`
        /// plus `DatabaseWriter.WriteTimeout`, on the ground that the second of those bounds the
        /// marshaled write and save. It does not: it bounds the wait for that call to *start*, and
        /// a call that has started is waited out with no clock on it at all. So the sum was not an
        /// upper bound on anything a writing request can spend, and no number is: a save is a
        /// whole-database write of whatever size the database is, over whatever storage it is on.
        /// A raised budget made the loss rarer and nothing more.
        /// </remarks>
        public TimeSpan Budget { get; set; }

        /// <summary>
        /// How long a connection may take, once it turns out to be a pairing or a renewal, the two
        /// exchanges that wait on a person, from the end of its request to the start of its write.
        /// </summary>
        /// <remarks>
        /// **A pairing connection is not slow, it is blocked on somebody reading a dialog**, and
        /// <see cref="Budget"/> cannot tell those apart. Measured against the ordinary budget it is
        /// always over: the operator is given two minutes to decide, and the prompt waits a little
        /// longer than that. Closing the socket underneath all that does not stop the pairing. The
        /// invitation is still spent and the record still saved; it only throws away the answer,
        /// leaving a record on disk for a certificate nobody ever received.
        ///
        /// **There are two waits on the screen and not one**, which is what the number was short
        /// by. `PairingApprovalPrompt` lets one pairing at a time in front of the operator, and a
        /// second one waits for the screen for as long as it was going to give the operator anyway
        /// before it can start giving it. So a pairing that takes the screen just inside that wait
        /// still has the whole of the dialog ahead of it.
        ///
        /// **And these are the connections that keep a deadline after their request is read**,
        /// where <see cref="Budget"/> drops it, **until a write of theirs begins**, where it is
        /// dropped for them too. The difference is that what a pairing waits for ahead of its write is a
        /// sum somebody can write down, so a number for it means something; a write is a save of
        /// unknown length, a pairing's as much as any other, so a number for it can only cut a
        /// landing write off from its answer, and a pairing's write spends the invitation as well.
        /// The handler marks where the write begins, through `ConnectionDeadline`. **A pairing whose
        /// write finds its approval stale takes the deadline up again** for the dialog it puts to
        /// the operator again, to the end of this budget counted from the request, and its next
        /// write drops it once more.
        ///
        /// **A dialog that comes up late is given what is left of this, not the whole of
        /// `ApprovalTimeout`**, which reverses a decision. The dialog's countdown starts when it is
        /// built, and a dialog that waited `ApprovalTimeout` for the screen and then
        /// `ApprovalTimeout + PairingApprovalPrompt.Grace` for its turn on KeePass's thread used to
        /// give the operator the whole of their time on purpose, which came to 427 seconds against
        /// these 360. Now `PairingOptions.DialogLeft` sets aside what follows the dialog,
        /// `PairingOptions.AfterTheDialog`: the grace, `ApprovalSettle` for a busy KeePass to
        /// settle once the operator has approved, and `DatabaseWriter.LockTimeout +
        /// DatabaseWriter.WriteTimeout` for the writer's lock and turn. Those two run after the
        /// deadline is dropped and are set aside all the same, so that a client waiting as long
        /// as this budget is still waiting when the save begins. The dialog is given the rest or
        /// `ApprovalTimeout`, whichever is less, and is not shown with less than
        /// `PairingApprovalPrompt.Shortest` left.
        /// `GateOptionsTests.The_pairing_budget_outlasts_everything_a_pairing_waits_for` keeps that
        /// floor under what a dialog still has when it comes up as late as those waits allow.
        ///
        /// **A renewal is measured against it too**, because it waits for the same things: the
        /// same screen, which it shares with every pairing, the same dialog and grace, and the same
        /// settling of a busy KeePass, and its dialog is shortened the same way.
        /// </remarks>
        public TimeSpan PairingBudget { get; set; }

        /// <summary>
        /// What the environment gives <see cref="PortVariable"/>, exactly as it gives it, or null
        /// when it gives nothing.
        /// </summary>
        /// <remarks>
        /// The text rather than a number, because whether it is a port is the question
        /// <see cref="PortToTake"/> has to answer and then report. A policy that forbids reading the
        /// environment is an environment that names nothing.
        /// </remarks>
        public static string PortFromEnvironment()
        {
            try
            {
                return Environment.GetEnvironmentVariable(PortVariable);
            }
            catch (System.Security.SecurityException)
            {
                return null;
            }
        }

        /// <summary>
        /// The port the gate takes as KeePass starts, or zero, with the reason, when the
        /// environment names something that is not a port.
        /// </summary>
        /// <param name="chosen">What the operator chose on the Tools window, or zero for nothing.</param>
        /// <param name="named">What <see cref="PortFromEnvironment"/> read, or null when it read nothing.</param>
        /// <param name="refused">Why nothing may be taken, or null when a port may.</param>
        /// <remarks>
        /// **The operator's choice first**, because it is the only one of the three a person made
        /// deliberately; then the variable, which is how a test takes a free port without touching
        /// anybody's settings; then <see cref="DefaultPort"/>. The variable is read only when
        /// nothing is chosen, so a chosen port stands whatever the variable holds.
        ///
        /// **A variable naming something that is not a port stops the gate**, and it used to be
        /// passed over for the default instead. The variable is read by the plugin, so a value in
        /// it that is not a port is a mistake in something somebody configured, and serving on a
        /// port nobody named hides that mistake behind a gate that looks healthy while every
        /// client set up with the intended port fails to connect. A port is what
        /// `GatePort` allows an operator to type, 1024 to 65535, written as digits and nothing
        /// else: a sign, a space, an empty value and a number out of range are all refused,
        /// because each is somebody's mistake rather than a port.
        /// </remarks>
        public static int PortToTake(int chosen, string named, out string refused)
        {
            refused = null;

            if (GatePort.Refuse(chosen) == null)
            {
                return chosen;
            }

            if (named == null)
            {
                return DefaultPort;
            }

            int port;
            if (int.TryParse(named, NumberStyles.None, CultureInfo.InvariantCulture, out port)
                && GatePort.Refuse(port) == null)
            {
                return port;
            }

            refused = PortVariable
                + (named.Length == 0 ? " is set but empty" : " is set to \"" + Shown(named) + "\"")
                + ", which is not a port the gate may listen on: a port is a number from "
                + GatePort.Lowest.ToString(CultureInfo.InvariantCulture) + " to "
                + GatePort.Highest.ToString(CultureInfo.InvariantCulture)
                + ", so the gate is not listening until the variable names one or is removed.";

            return 0;
        }

        /// <summary>
        /// A value somebody set, as it can be quoted in one line: control characters as spaces,
        /// and cut once it is longer than any port could be written.
        /// </summary>
        private static string Shown(string value)
        {
            var shown = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                shown.Append(char.IsControl(character) ? ' ' : character);
            }

            return shown.Length <= ShownLength
                ? shown.ToString()
                : shown.ToString(0, ShownLength) + "...";
        }

        /// <summary>How much of a refused value is quoted back.</summary>
        private const int ShownLength = 32;
    }
}
