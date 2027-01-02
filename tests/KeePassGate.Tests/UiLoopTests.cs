using System;
using System.Windows.Forms;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>The loop that stands in for KeePass's thread.</summary>
    [TestFixture]
    public sealed class UiLoopTests
    {
        [Test]
        public void An_exception_on_the_loop_is_thrown_as_the_loop_is_disposed()
        {
            var loop = new UiLoop();
            loop.Control.BeginInvoke((MethodInvoker)(() => throw new InvalidOperationException("invented")));

            Assert.That(loop.Dispose, Throws.InvalidOperationException.With.Message.EqualTo("invented"));
        }
    }
}
