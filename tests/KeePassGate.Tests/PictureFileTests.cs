using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using KeePassGate.Pipeline;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>The files of a picture that are refused or cut down before anything decodes them, `DESIGN.md` §148.</summary>
    [TestFixture]
    public sealed class PictureFileTests
    {
        [Test]
        public void A_PNG_is_handed_on_without_a_color_profile_and_compressed_texts()
        {
            var plain = With(Pictures.Png(Color.Teal), "tEXt", "gAMA", "pHYs", "tIME");
            Assert.That(PictureFile.Handed(plain), Is.SameAs(plain));

            // 489 KB of either of the first two took KeePass's loader 24 seconds to unpack.
            Assert.That(PictureFile.Handed(With(plain, "iCCP", "iTXt", "zTXt", "eXIf", "abCd")), Is.EqualTo(plain));
            Assert.That(
                PictureFile.Handed(Pictures.Ico(With(plain, "iCCP"))), Is.EqualTo(plain), "and the same inside an ICO");
            Assert.That(PictureFile.Handed(plain.Concat(new byte[9]).ToArray()), Is.EqualTo(plain), "and bytes behind the last chunk");
        }

        [Test]
        public void A_PNG_of_more_than_100_chunks_beside_its_picture_is_refused()
        {
            // 27,000 short texts took 17 seconds. The PNG has five of its own beside its picture.
            var small = Pictures.Png(Color.Teal);
            Assert.That(PictureFile.Handed(With(small, Enumerable.Repeat("tEXt", 95).ToArray())), Is.Not.Null);
            Assert.That(PictureFile.Handed(With(small, Enumerable.Repeat("tEXt", 96).ToArray())), Is.Null);
            Assert.That(PictureFile.Handed(With(small, Enumerable.Repeat("iCCP", 96).ToArray())), Is.Null);
        }

        [Test]
        public void A_bitmap_in_a_favicon_lists_at_most_256_colors()
        {
            // A count of 536,870,912 had 2 GB reserved for it.
            var favicon = Pictures.IcoOfBitmap(Color.Teal, 32);
            favicon[22 + 33] = 1;
            Assert.That(PictureFile.Handed(favicon), Is.Not.Null, "256");

            favicon[22 + 32] = 1;
            Assert.That(PictureFile.Handed(favicon), Is.Null, "257");
        }

        [Test]
        public void A_bitmap_in_a_favicon_has_a_header_of_40_bytes()
        {
            var favicon = Pictures.IcoOfBitmap(Color.Teal, 32);
            foreach (var length in new byte[] { 12, 39, 41, 108, 124 })
            {
                favicon[22] = length;
                Assert.That(PictureFile.Handed(favicon), Is.Null, length + " bytes");
            }
        }

        [Test]
        public void A_damaged_PNG_inside_a_favicon_is_refused()
        {
            var favicon = Pictures.Ico(Pictures.Png(Color.Teal));
            favicon[favicon.Length - 20] ^= 1;

            Assert.That(PictureFile.Handed(favicon), Is.Null);
        }

        [Test]
        public void Every_other_format_GDI_reads_is_refused_as_a_file_and_inside_a_favicon()
        {
            var others = new[] { ImageFormat.Bmp, ImageFormat.Gif, ImageFormat.Jpeg, ImageFormat.Tiff }
                .ToDictionary(format => format.ToString(), format => Pictures.Encoded(Color.Teal, 16, 16, format));
            others.Add("Emf", Pictures.Emf());

            foreach (var other in others)
            {
                using (var stream = new MemoryStream(other.Value))
                using (Image.FromStream(stream))
                {
                    // Opened, so it is this file that GDI+ would have read.
                }

                Assert.That(PictureFile.Handed(other.Value), Is.Null, other.Key);
                Assert.That(PictureFile.Handed(Pictures.Ico(other.Value)), Is.Null, other.Key + " inside an ICO");
            }

            // The start of a WMF, with the header programs put before it and without.
            Assert.That(PictureFile.Handed(new byte[] { 0xD7, 0xCD, 0xC6, 0x9A }.Concat(new byte[100]).ToArray()), Is.Null);
            Assert.That(PictureFile.Handed(new byte[] { 1, 0, 9, 0 }.Concat(new byte[100]).ToArray()), Is.Null);
        }

        [Test]
        public void A_PNG_cut_short_anywhere_is_refused()
        {
            // GDI+ opens most of these and draws the rows it has.
            var whole = Pictures.Png(Color.Teal);

            for (var length = 0; length < whole.Length; length++)
            {
                Assert.That(PictureFile.Handed(whole.Take(length).ToArray()), Is.Null, length + " bytes");
            }
        }

        [Test]
        public void A_PNG_with_one_byte_changed_anywhere_is_refused()
        {
            var whole = Pictures.Png(Color.Teal);

            for (var at = 0; at < whole.Length; at++)
            {
                var damaged = (byte[])whole.Clone();
                damaged[at] ^= 1;

                Assert.That(PictureFile.Handed(damaged), Is.Null, "byte " + at);
            }
        }

        /// <summary>The PNG with chunks of these names in front of its picture, each of a few bytes.</summary>
        private static byte[] With(byte[] png, params string[] names)
        {
            // Behind the signature and the first chunk.
            const int At = 33;

            return png.Take(At)
                .Concat(names.SelectMany(name =>
                {
                    var named = System.Text.Encoding.ASCII.GetBytes(name + "invented");
                    return new byte[] { 0, 0, 0, 8 }.Concat(named)
                        .Concat(System.BitConverter.GetBytes(PictureFile.Checksum(named, 0, named.Length)).Reverse());
                }))
                .Concat(png.Skip(At))
                .ToArray();
        }
    }
}
