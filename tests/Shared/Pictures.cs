using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace KeePassGate.Testing
{
    /// <summary>Pictures made for a test, for the icons of entries.</summary>
    internal static class Pictures
    {
        /// <summary>A PNG of one color.</summary>
        public static byte[] Png(Color color, int width = 16, int height = 16)
        {
            return Encoded(color, width, height, ImageFormat.Png);
        }

        /// <summary>An ICO of one bitmap of this color with a transparent left half.</summary>
        public static byte[] IcoOfBitmap(Color color, int side)
        {
            using (var drawn = new Bitmap(side, side, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(drawn))
            using (var brush = new SolidBrush(color))
            {
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.FillRectangle(brush, side / 2, 0, side - (side / 2), side);
                return IcoOfBitmap(drawn);
            }
        }

        /// <summary>
        /// An ICO of one bitmap, kept as a BMP without its file header and with a mask behind it, as
        /// many an older favicon is.
        /// </summary>
        public static byte[] IcoOfBitmap(Bitmap drawn)
        {
            var side = drawn.Width;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new byte[] { 0, 0, 1, 0, 1, 0, (byte)side, (byte)side, 0, 0, 1, 0, 32, 0 });
                var mask = (side + 31) / 32 * 4 * side;
                writer.Write(40 + (4 * side * side) + mask);
                writer.Write(22);

                // The header of the bitmap, whose height counts the mask as well.
                foreach (var number in new[] { 40, side, 2 * side, 1 | (32 << 16), 0, 0, 0, 0, 0, 0 })
                {
                    writer.Write(number);
                }

                // The rows from the bottom up.
                for (var y = side - 1; y >= 0; y--)
                {
                    for (var x = 0; x < side; x++)
                    {
                        writer.Write(drawn.GetPixel(x, y).ToArgb());
                    }
                }

                writer.Write(new byte[mask]);
                return stream.ToArray();
            }
        }

        /// <summary>An ICO of these PNG pictures, as a favicon is.</summary>
        public static byte[] Ico(params byte[][] pictures)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)pictures.Length);

                var at = 6 + (16 * pictures.Length);
                foreach (var picture in pictures)
                {
                    // The low byte of each side as a PNG declares it, 0 for 256. Nothing depends on it in an
                    // ICO of a single picture.
                    writer.Write(picture[19]);
                    writer.Write(picture[23]);
                    writer.Write((short)0);
                    writer.Write((short)1);
                    writer.Write((short)32);
                    writer.Write(picture.Length);
                    writer.Write(at);
                    at += picture.Length;
                }

                foreach (var picture in pictures)
                {
                    writer.Write(picture);
                }

                return stream.ToArray();
            }
        }

        /// <summary>An EMF, which holds drawing commands.</summary>
        public static byte[] Emf()
        {
            using (var bitmap = new Bitmap(16, 16))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            {
                var device = graphics.GetHdc();
                using (var metafile = new Metafile(stream, device))
                {
                    graphics.ReleaseHdc(device);
                    using (var drawing = Graphics.FromImage(metafile))
                    {
                        drawing.FillRectangle(Brushes.Teal, 0, 0, 16, 16);
                    }
                }

                return stream.ToArray();
            }
        }

        /// <summary>A picture in which no two neighbors are alike.</summary>
        public static Bitmap Pattern(int width, int height)
        {
            var colors = new[] { Color.Black, Color.White, Color.Red, Color.Blue };
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    bitmap.SetPixel(x, y, colors[(x + (2 * y) + (x * y / 7)) % colors.Length]);
                }
            }

            return bitmap;
        }

        /// <summary>The size and every pixel, for a comparison of two pictures.</summary>
        public static int[] Pixels(Bitmap bitmap)
        {
            return new[] { bitmap.Width, bitmap.Height }
                .Concat(Enumerable.Range(0, bitmap.Width * bitmap.Height)
                    .Select(at => bitmap.GetPixel(at % bitmap.Width, at / bitmap.Width).ToArgb()))
                .ToArray();
        }

        public static byte[] Encoded(Color color, int width, int height, ImageFormat format)
        {
            using (var bitmap = new Bitmap(width, height))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            {
                graphics.Clear(color);
                bitmap.Save(stream, format);
                return stream.ToArray();
            }
        }
    }
}
