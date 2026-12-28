namespace KeePassGate.Testing
{
    /// <summary>
    /// The categories that put a tier's longest fixtures on a runner of their own in CI,
    /// `build.ps1 -Batch`. Every fixture without a category here runs in the first batch.
    /// </summary>
    /// <remarks>
    /// The choice of fixtures for each category is only about time, and `TESTING.md` explains how
    /// to make it. A fixture carries at most a single category of these, since its tests run in the
    /// batch of each it carries.
    /// </remarks>
    internal static class Batches
    {
        public const string Second = "Batch2";

        public const string Third = "Batch3";
    }
}
