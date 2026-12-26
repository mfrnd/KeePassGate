namespace KeePassGate.Bridge
{
    /// <summary>What is known of the save the plugin made last, <see cref="OwnSave"/>.</summary>
    public interface IOwnSave
    {
        /// <summary>
        /// Whether a save of the database reached the file, whoever made it: the plugin's own, or
        /// the save KeePass made as it closed the database inside the plugin's.
        /// </summary>
        bool Landed { get; }

        /// <summary>
        /// Whether anything but the plugin changed the database while the save ran, so that the
        /// file may not hold the whole of the database.
        /// </summary>
        bool Changed { get; }
    }
}
