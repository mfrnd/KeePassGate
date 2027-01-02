using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using KeePassGate.Pipeline;
using KeePassLib.Utility;

namespace KeePassGate.Bridge
{
    /// <summary>The picture an entry's icon is made of, out of the bytes a client sent.</summary>
    /// <remarks>
    /// **KeePass loads and scales the picture**, with the calls its own icon picker makes, so an icon
    /// comes out as if the operator had chosen the file there. Only the checks are the plugin's:
    /// KeePass takes any bytes as the picture of an icon and draws nothing where they cannot be
    /// decoded, and its picker trusts a file the operator chose. `DESIGN.md` §148.
    /// </remarks>
    internal static class IconPicture
    {
        /// <summary>The most bytes of a PNG that is stored as it came.</summary>
        public const int MaxKeptBytes = 64 * 1024;

        /// <summary>The width and the height KeePass scales a larger picture down to, `PwCustomIcon.MaxWidth`.</summary>
        public const int MaxPixels = 128;

        /// <summary>The PNG to store for these bytes, or null where they are no picture that is taken.</summary>
        /// <remarks>
        /// A PNG KeePass would not scale down is stored as it came, less all but the picture and
        /// short facts about it, so a client can compare the digest of a plain PNG with its own.
        /// Any other picture is made a PNG, and the same bytes make the same PNG, so sending a
        /// picture a second time changes nothing.
        /// </remarks>
        public static byte[] Stored(byte[] bytes)
        {
            var handed = PictureFile.Handed(bytes);
            if (handed == null)
            {
                return null;
            }

            try
            {
                if (!IsModest(handed))
                {
                    return null;
                }

                using (var picture = GfxUtil.LoadImage(handed))
                {
                    var isSmall = picture.Width <= MaxPixels && picture.Height <= MaxPixels;
                    if (isSmall)
                    {
                        return PictureFile.IsPng(handed) && handed.Length <= MaxKeptBytes ? handed : Encoded(picture);
                    }

                    // The picker scales to 128 by 128 whatever the proportion, and this does not.
                    var scale = (double)MaxPixels / Math.Max(picture.Width, picture.Height);
                    using (var scaled = GfxUtil.ScaleImage(
                        picture,
                        Math.Max(1, (int)Math.Round(picture.Width * scale)),
                        Math.Max(1, (int)Math.Round(picture.Height * scale))))
                    {
                        return Encoded(scaled);
                    }
                }
            }
            catch (Exception error) when (error is ArgumentException || error is ExternalException || error is OutOfMemoryException)
            {
                // The three GDI+ raises for a picture it cannot read, the last of them whatever memory
                // there is.
                return null;
            }
        }

        /// <summary>Whether the picture is of a size that is decoded. Nothing is decoded to tell.</summary>
        private static bool IsModest(byte[] handed)
        {
            using (var stream = new MemoryStream(handed, false))
            using (var image = Image.FromStream(stream, false, false))
            {
                return image.Width <= PictureFile.MaxPixels && image.Height <= PictureFile.MaxPixels;
            }
        }

        private static byte[] Encoded(Image picture)
        {
            // A PNG holds its resolution, which would be that of the screen otherwise, and the same
            // picture would be another PNG after the operator changed the scale of a screen.
            ((Bitmap)picture).SetResolution(96, 96);

            using (var stream = new MemoryStream())
            {
                picture.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }
    }
}
