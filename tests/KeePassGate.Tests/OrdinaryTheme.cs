using System.Windows.Forms;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// A display in its ordinary colors, which a test that measures them needs and a machine in
    /// high contrast does not have: the plugin leaves every color to the theme there.
    /// </summary>
    internal static class OrdinaryTheme
    {
        /// <summary>Ignores the test asking where the display is in high contrast.</summary>
        public static void OrIgnore()
        {
            if (SystemInformation.HighContrast)
            {
                Assert.Ignore("this display is in high contrast, and the colors of the ordinary theme are measured");
            }
        }
    }
}
