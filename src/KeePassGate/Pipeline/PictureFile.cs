using System;
using System.IO;
using System.Linq;
using System.Text;

namespace KeePassGate.Pipeline
{
    /// <summary>The part of a picture a client sent that KeePass and GDI+ are handed.</summary>
    /// <remarks>
    /// **GDI+ does far more work than a picture needs where a file asks for it**: 489 KB of PNG took 24
    /// seconds. So the formats are two, a PNG and an ICO such as a favicon, and a file is refused or
    /// cut down to what draws its one picture. `DESIGN.md` §148 has the formats left out.
    /// </remarks>
    internal static class PictureFile
    {
        /// <summary>The most bytes a client sends, which is also the most of an attachment.</summary>
        public const int MaxBytes = 512 * 1024;

        /// <summary>
        /// The size of the picture taken from a favicon, the operator's ruling of 2027-01-01.
        /// </summary>
        /// <remarks>
        /// KeePass shows an icon at 16 pixels times the scale of the screen. 32 is shown as it is at
        /// 200 % and halved at 100 %. The size is no setting and does not follow the screen, since the
        /// same favicon would be another icon on another computer.
        /// </remarks>
        public const int ShownPixels = 32;

        /// <summary>The largest width and height of a picture that is decoded.</summary>
        public const int MaxPixels = 1024;

        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>The first bytes of an ICO, before the number of its pictures.</summary>
        private static readonly byte[] Ico = { 0, 0, 1, 0 };

        /// <summary>The chunks of a PNG that are kept: the picture, its plain colors, and short facts.</summary>
        private static readonly string[] PngChunks =
        {
            "IHDR", "PLTE", "tRNS", "IDAT", "IEND", "gAMA", "cHRM", "sRGB", "sBIT", "bKGD", "pHYs", "tIME", "tEXt",
        };

        /// <summary>The most chunks of a PNG beside those of its picture, the first and the last among them.</summary>
        /// <remarks>27,000 short texts took 17 seconds.</remarks>
        private const int MaxChunks = 100;

        /// <summary>The bytes of a PNG's chunk beside its data: its length, its name and its checksum.</summary>
        private const int AroundData = 12;

        /// <summary>Where the list of an ICO's pictures starts, and the bytes of each entry of the list.</summary>
        private const int IcoList = 6;

        private const int IcoEntry = 16;

        /// <summary>The length of the header of a bitmap in an ICO, and the most colors it lists.</summary>
        private const int BitmapHeader = 40;

        private const int BitmapColors = 256;

        /// <summary>The bytes to decode, or null for a file that is not taken.</summary>
        public static byte[] Handed(byte[] file)
        {
            if (file.Length > MaxBytes)
            {
                return null;
            }

            return IsPng(file) ? Drawing(file) : StartsWith(file, Ico) ? Closest(file) : null;
        }

        public static bool IsPng(byte[] file)
        {
            return StartsWith(file, Png);
        }

        /// <summary>
        /// The picture of an ICO whose size is closest to <see cref="ShownPixels"/>, or null where it
        /// is not all there.
        /// </summary>
        /// <remarks>
        /// **Chosen so that nothing has to be scaled here**: a favicon holds a picture drawn for each
        /// size, and a large one scaled down is less clear than the one drawn small. KeePass's picker
        /// takes the largest, and GDI+ the last. Only the chosen picture is handed on, since GDI+ goes
        /// through all of them, and a file that named one picture 15,000 times took 2.4 seconds.
        /// </remarks>
        private static byte[] Closest(byte[] ico)
        {
            var pictures = ico.Length < IcoList ? 0 : BitConverter.ToUInt16(ico, Ico.Length);
            if (pictures == 0 || IcoList + (pictures * IcoEntry) > ico.Length)
            {
                return null;
            }

            // Of two equally close the larger, and of two of a size the picture of more colors.
            var entry = Enumerable.Range(0, pictures)
                .Select(index => IcoList + (index * IcoEntry))
                .OrderBy(at => Math.Abs(Side(ico, at) - ShownPixels))
                .ThenByDescending(at => Side(ico, at))
                .ThenByDescending(at => BitConverter.ToUInt16(ico, at + 6))
                .First();

            long length = BitConverter.ToUInt32(ico, entry + 8);
            long start = BitConverter.ToUInt32(ico, entry + 12);
            if (start + length > ico.Length)
            {
                return null;
            }

            var picture = new byte[length];
            Array.Copy(ico, start, picture, 0, length);
            if (IsPng(picture))
            {
                return Drawing(picture);
            }

            // A bitmap without the header of its file, which only an ICO can hold. Its own header
            // starts with the length of it, and declares the size again, with the height doubled for
            // the mask behind the picture.
            if (length < BitmapHeader
                || BitConverter.ToUInt32(picture, 0) != BitmapHeader
                || BitConverter.ToUInt32(picture, 4) > MaxPixels
                || BitConverter.ToUInt32(picture, 8) > 2 * MaxPixels
                || BitConverter.ToUInt32(picture, 32) > BitmapColors)
            {
                return null;
            }

            var alone = new byte[IcoList + IcoEntry + length];
            Ico.CopyTo(alone, 0);
            alone[Ico.Length] = 1;
            Array.Copy(ico, entry, alone, IcoList, IcoEntry);
            BitConverter.GetBytes(IcoList + IcoEntry).CopyTo(alone, IcoList + 12);
            picture.CopyTo(alone, IcoList + IcoEntry);
            return alone;
        }

        /// <summary>The longer side of a picture as the list of an ICO has it, where 0 is 256.</summary>
        private static int Side(byte[] ico, int entry)
        {
            return Math.Max(ico[entry] == 0 ? 256 : ico[entry], ico[entry + 1] == 0 ? 256 : ico[entry + 1]);
        }

        /// <summary>
        /// A PNG of the chunks of this PNG that draw it, or null where a chunk up to and including the
        /// last is not there as it was written.
        /// </summary>
        /// <remarks>
        /// **The checksums are looked at** because GDI+ opens a PNG that was cut short or damaged and
        /// draws what it can.
        ///
        /// **All but the picture and short facts about it is left out**, a color profile and EXIF
        /// data among it, since KeePass's loader has GDI+ unpack what is compressed: 489 KB took 24
        /// seconds. KeePass would do so in its window too, at every start, for a PNG stored with
        /// it. KeePass draws no icon by its color profile, so none looks different.
        /// </remarks>
        private static byte[] Drawing(byte[] png)
        {
            using (var kept = new MemoryStream())
            {
                var at = Png.Length;
                var beside = 0;
                kept.Write(png, 0, at);

                while (at + AroundData <= png.Length)
                {
                    var data = Number(png, at);
                    if (data > png.Length - at - AroundData)
                    {
                        return null;
                    }

                    var length = AroundData + (int)data;
                    var checksumAt = at + length - sizeof(int);
                    var name = Encoding.ASCII.GetString(png, at + sizeof(int), sizeof(int));
                    if (Checksum(png, at + sizeof(int), checksumAt) != Number(png, checksumAt)
                        || (name != "IDAT" && ++beside > MaxChunks))
                    {
                        return null;
                    }

                    if (PngChunks.Contains(name))
                    {
                        kept.Write(png, at, length);
                    }

                    at += length;
                    if (name == "IEND")
                    {
                        return kept.Length == png.Length ? png : kept.ToArray();
                    }
                }

                return null;
            }
        }

        /// <summary>The CRC-32 a PNG keeps of a chunk's name and data, ISO 3309.</summary>
        internal static uint Checksum(byte[] bytes, int from, int to)
        {
            var checksum = uint.MaxValue;

            for (var at = from; at < to; at++)
            {
                checksum ^= bytes[at];
                for (var bit = 0; bit < 8; bit++)
                {
                    checksum = (checksum & 1) == 0 ? checksum >> 1 : (checksum >> 1) ^ 0xEDB88320;
                }
            }

            return ~checksum;
        }

        private static bool StartsWith(byte[] bytes, byte[] start)
        {
            return bytes.Take(start.Length).SequenceEqual(start);
        }

        /// <summary>A number of four bytes as a PNG keeps it, the highest first.</summary>
        private static long Number(byte[] png, int at)
        {
            return ((long)png[at] << 24) | ((long)png[at + 1] << 16) | ((long)png[at + 2] << 8) | png[at + 3];
        }
    }
}
