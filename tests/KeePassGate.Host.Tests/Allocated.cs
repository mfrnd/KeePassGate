using System;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The bytes a thread is charged for allocating while it runs a piece of work, measured right
    /// after a collection that blocks.
    /// </summary>
    /// <remarks>
    /// **A background collection charges a thread for allocation it never made.** A collection
    /// that blocks leaves `GC.GetAllocatedBytesForCurrentThread` exact, but while a background
    /// collection runs, a thread that allocates nothing can be charged for up to 8 KiB, on .NET
    /// Framework 4.8 and never with concurrent collection turned off, `FINDINGS.md`. A test that
    /// makes large objects just before it measures can start such a collection itself, and a
    /// read that allocates nothing, charged 7648 bytes once on a hosted runner, fits that. So
    /// the work runs right after a full collection that blocks, which does two things: it waits
    /// out a background collection under way, and it leaves a thread that has allocated nothing
    /// since with nothing to be charged for, so that a background collection another thread
    /// starts while the work runs charges it nothing either. Measured with a second thread
    /// starting collections, no window allocating nothing was charged, though a background
    /// collection started inside about 1100 of 24000.
    ///
    /// **Exact only for work that allocates nothing.** Work that allocates even a few bytes is
    /// exposed again: in the same measurement, work allocating 24 bytes was charged 8168 in 2 of
    /// 23000 windows. So a bound of 4 KiB over work measured here stays steady only while the
    /// work allocates nothing, as the two reads measured through it do.
    ///
    /// **Not inside `GC.TryStartNoGCRegion`**, which held the charge off as well and does not
    /// hold for certain: in the test host under coverage, a collection induced from elsewhere
    /// ended the region in 2 of 16 runs of the two fixtures measuring through it, and ending a
    /// region that did not hold throws.
    /// </remarks>
    internal static class Allocated
    {
        /// <summary>
        /// Runs <paramref name="work"/>, and answers how many bytes the thread was charged for
        /// allocating while it ran.
        /// </summary>
        internal static long By(Action work)
        {
            if (work == null)
            {
                throw new ArgumentNullException(nameof(work));
            }

            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
            var before = GC.GetAllocatedBytesForCurrentThread();
            work();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }
}
