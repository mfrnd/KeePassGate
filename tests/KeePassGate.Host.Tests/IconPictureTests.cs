using System;
using System.Drawing;
using System.IO;
using System.Linq;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>The PNG stored for a picture a client sent, made with KeePass's own calls, `DESIGN.md` §148.</summary>
    [TestFixture]
    public sealed class IconPictureTests
    {
        [TestCase(1, 1)]
        [TestCase(16, 16)]
        [TestCase(128, 128)]
        [TestCase(128, 1)]
        public void A_PNG_KeePass_would_not_scale_down_is_stored_as_it_came(int width, int height)
        {
            var sent = Pictures.Png(Color.Teal, width, height);

            Assert.That(IconPicture.Stored(sent), Is.SameAs(sent));
        }

        [TestCase(129, 1, 128, 1)]
        [TestCase(256, 256, 128, 128)]
        [TestCase(1024, 512, 128, 64)]
        [TestCase(1, 1024, 1, 128)]
        public void A_larger_picture_is_scaled_down_in_proportion(int width, int height, int storedWidth, int storedHeight)
        {
            using (var stored = Opened(IconPicture.Stored(Pictures.Png(Color.Teal, width, height))))
            {
                Assert.That(stored.Size, Is.EqualTo(new Size(storedWidth, storedHeight)));
                Assert.That(
                    stored.GetPixel(storedWidth / 2, storedHeight / 2).G, Is.EqualTo(Color.Teal.G).Within(1), "the picture is there");
            }
        }

        [TestCase(1025, 1)]
        [TestCase(1, 1025)]
        public void A_picture_of_more_than_1024_pixels_is_refused(int width, int height)
        {
            Assert.That(IconPicture.Stored(Pictures.Png(Color.Teal, width, height)), Is.Null);
        }

        [TestCase("16 32 48", 32)]
        [TestCase("48 32 16", 32)]
        [TestCase("256 64 24 16", 24)]
        [TestCase("16 48", 48, Description = "Two equally close, of which the larger is taken.")]
        [TestCase("48 16", 48, Description = "And the same in the other order.")]
        [TestCase("16", 16)]
        [TestCase("256 180", 180)]
        public void Of_a_favicon_the_picture_closest_to_32_pixels_is_stored_as_it_came(string sides, int chosen)
        {
            // 180 is over 128 pixels, so that picture alone is scaled, as any picture of that size is.
            var pictures = sides.Split(' ').Select(int.Parse).ToDictionary(
                side => side, side => Pictures.Png(Color.FromArgb(0, 0, side - 1), side, side));

            var stored = IconPicture.Stored(Pictures.Ico(pictures.Values.ToArray()));

            if (chosen <= IconPicture.MaxPixels)
            {
                Assert.That(stored, Is.EqualTo(pictures[chosen]));
                return;
            }

            using (var picture = Opened(stored))
            {
                Assert.That(picture.Size, Is.EqualTo(new Size(128, 128)));
                Assert.That(picture.GetPixel(64, 64).B, Is.EqualTo(chosen - 1).Within(1));
            }
        }

        [Test]
        public void Of_two_pictures_of_a_size_the_favicon_gives_the_picture_of_more_colors()
        {
            var favicon = Pictures.Ico(Pictures.Png(Color.Red), Pictures.Png(Color.Teal));
            favicon[6 + 6] = 8;

            Assert.That(IconPicture.Stored(favicon), Is.EqualTo(Pictures.Png(Color.Teal)));
        }

        [Test]
        public void A_favicon_of_a_bitmap_is_stored_as_a_PNG_of_the_same_pixels_every_time()
        {
            using (var drawn = Pictures.Pattern(32, 32))
            {
                var sent = Pictures.IcoOfBitmap(drawn);
                var stored = IconPicture.Stored(sent);

                Assert.That(PictureFile.IsPng(stored), Is.True);
                Assert.That(IconPicture.Stored(sent), Is.EqualTo(stored));
                using (var picture = Opened(stored))
                {
                    Assert.That(Pictures.Pixels(picture), Is.EqualTo(Pictures.Pixels(drawn)));
                }
            }
        }

        [Test]
        public void A_favicon_of_a_bitmap_is_stored_with_its_transparency()
        {
            using (var stored = Opened(IconPicture.Stored(Pictures.IcoOfBitmap(Color.Teal, 32))))
            {
                Assert.That(stored.Size, Is.EqualTo(new Size(32, 32)));
                Assert.That(stored.GetPixel(15, 16).A, Is.Zero, "the last transparent column");
                Assert.That(stored.GetPixel(16, 16).ToArgb(), Is.EqualTo(Color.Teal.ToArgb()), "the first column of color");
            }
        }

        [Test]
        public void A_favicon_cut_short_within_its_chosen_picture_or_its_list_is_refused()
        {
            var favicon = Pictures.Ico(Pictures.Png(Color.Red, 16, 16), Pictures.Png(Color.Teal, 32, 32));

            Assert.That(IconPicture.Stored(favicon.Take(favicon.Length - 1).ToArray()), Is.Null);
            Assert.That(IconPicture.Stored(favicon.Take(30).ToArray()), Is.Null);
        }

        [Test]
        public void An_ICO_cannot_hide_a_picture_over_the_size_behind_a_small_entry()
        {
            Assert.That(IconPicture.Stored(Pictures.Ico(Pictures.Png(Color.Teal, 1025, 1025))), Is.Null, "a PNG");

            // The width and the height a bitmap in an ICO declares again, behind its list.
            foreach (var at in new[] { 22 + 4, 22 + 8 })
            {
                foreach (var side in new[] { 6000, -6000 })
                {
                    var favicon = Pictures.IcoOfBitmap(Color.Teal, 32);
                    BitConverter.GetBytes(side).CopyTo(favicon, at);

                    Assert.That(IconPicture.Stored(favicon), Is.Null, side + " at " + at);
                }
            }
        }

        [Test]
        public void The_start_of_a_format_with_nothing_behind_it_is_refused()
        {
            var png = Pictures.Png(Color.Teal).Take(8).ToArray();
            foreach (var start in new[] { png, new byte[] { 0, 0, 1, 0 }, new byte[] { 0, 0, 1, 0, 1, 0 } })
            {
                Assert.That(IconPicture.Stored(start), Is.Null, string.Join(" ", start));
                Assert.That(IconPicture.Stored(start.Concat(new byte[200]).ToArray()), Is.Null, string.Join(" ", start) + " and zeros");
            }
        }

        [Test]
        public void Bytes_that_are_no_picture_are_refused()
        {
            Assert.That(IconPicture.Stored(Array.Empty<byte>()), Is.Null);
            Assert.That(IconPicture.Stored(new byte[1000]), Is.Null);
        }

        [Test]
        public void A_header_with_nothing_to_draw_behind_it_is_refused()
        {
            // The signature, the first chunk and the last, with every checksum right.
            var whole = Pictures.Png(Color.Teal);
            var empty = whole.Take(33).Concat(whole.Skip(whole.Length - 12)).ToArray();

            Assert.That(IconPicture.Stored(empty), Is.Null);
        }

        [TestCase(0, 16)]
        [TestCase(16, 0)]
        [TestCase(-1, 16)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void The_size_a_header_declares_is_what_is_judged(int width, int height)
        {
            var lying = Pictures.Png(Color.Teal);
            Declare(lying, 16, width);
            Declare(lying, 20, height);
            Declare(lying, 29, unchecked((int)PictureFile.Checksum(lying, 12, 29)));

            Assert.That(IconPicture.Stored(lying), Is.Null);
        }

        [Test]
        public void A_PNG_over_64_KiB_is_drawn_again_and_a_picture_over_512_KiB_is_refused()
        {
            // A long text, so that only the length differs.
            var kept = Padded(Pictures.Png(Color.Teal), IconPicture.MaxKeptBytes);

            Assert.That(IconPicture.Stored(kept), Is.SameAs(kept));
            Assert.That(IconPicture.Stored(Padded(Pictures.Png(Color.Teal), IconPicture.MaxKeptBytes + 1)).Length, Is.LessThan(1000));
            Assert.That(IconPicture.Stored(Padded(Pictures.Png(Color.Teal), PictureFile.MaxBytes)), Is.Not.Null);
            Assert.That(IconPicture.Stored(Padded(Pictures.Png(Color.Teal), PictureFile.MaxBytes + 1)), Is.Null);
        }

        [Test]
        public void A_PNG_that_is_drawn_again_holds_96_dots_an_inch()
        {
            // Otherwise it would hold the scale of the screen, and the same file sent after a change
            // of that scale would be another icon.
            using (var drawn = new Bitmap(16, 16))
            using (var stream = new MemoryStream())
            {
                drawn.SetResolution(300, 300);
                drawn.Save(stream, System.Drawing.Imaging.ImageFormat.Png);

                using (var kept = new MemoryStream(IconPicture.Stored(Padded(stream.ToArray(), IconPicture.MaxKeptBytes + 1))))
                using (var stored = Image.FromStream(kept))
                {
                    Assert.That(stored.HorizontalResolution, Is.EqualTo(96).Within(0.1));
                    Assert.That(stored.VerticalResolution, Is.EqualTo(96).Within(0.1));
                }
            }
        }

        /// <summary>The PNG with a text that brings it to this length.</summary>
        private static byte[] Padded(byte[] png, int length)
        {
            const int At = 33;
            var text = new byte[] { 0x74, 0x45, 0x58, 0x74, 0x41, 0 }.Concat(Enumerable.Repeat((byte)0x42, length - png.Length - 14)).ToArray();

            return png.Take(At)
                .Concat(BitConverter.GetBytes(text.Length - 4).Reverse())
                .Concat(text)
                .Concat(BitConverter.GetBytes(PictureFile.Checksum(text, 0, text.Length)).Reverse())
                .Concat(png.Skip(At))
                .ToArray();
        }

        /// <summary>A copy of the picture, which needs no stream kept open beside it.</summary>
        private static Bitmap Opened(byte[] picture)
        {
            using (var stream = new MemoryStream(picture))
            using (var opened = Image.FromStream(stream))
            {
                return new Bitmap(opened);
            }
        }

        private static void Declare(byte[] png, int at, int value)
        {
            for (var i = 0; i < 4; i++)
            {
                png[at + i] = (byte)(value >> (24 - (8 * i)));
            }
        }
    }
}
