using System;
using System.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// Decides how long a test reads KeePass's tree while KeePass's thread changes it: two seconds,
    /// and past them for as long as either side has run too seldom to prove anything, up to a
    /// minute.
    /// </summary>
    /// <remarks>
    /// Two seconds alone would make a slow machine a failure, since how often each side runs in
    /// them is the machine's doing. Past a minute the race ends short, and `AssertBothRan` fails
    /// with how often each side ran.
    /// </remarks>
    internal sealed class Race
    {
        private const int Changes = 20;
        private const int Reads = 100;

        private static readonly TimeSpan Least = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan Most = TimeSpan.FromMinutes(1);

        private readonly Stopwatch _clock = Stopwatch.StartNew();

        /// <summary>Whether to go around again, given how often each side has run.</summary>
        public bool GoesOn(int changes, int reads)
        {
            return _clock.Elapsed < (changes > Changes && reads > Reads ? Least : Most);
        }

        /// <summary>That each side ran often enough for the race to have proved anything.</summary>
        public static void AssertBothRan(int changes, int reads)
        {
            Assert.Multiple(() =>
            {
                Assert.That(changes, Is.GreaterThan(Changes), "KeePass's thread really was changing the tree");
                Assert.That(reads, Is.GreaterThan(Reads), "and the reads really were being served beside it");
            });
        }
    }
}
