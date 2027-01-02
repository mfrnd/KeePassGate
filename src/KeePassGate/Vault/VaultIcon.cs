using System;
using System.Globalization;
using System.Security.Cryptography;

namespace KeePassGate.Vault
{
    /// <summary>The icon of an entry, as the API answers about one, `openapi.yaml` §517.</summary>
    public sealed class VaultIcon
    {
        private readonly byte[] _picture;

        private VaultIcon(string id, string name, byte[] picture)
        {
            Id = id;
            Name = name;
            _picture = picture;
        }

        /// <summary>The number of a built-in icon in decimal, or the identifier of a custom icon.</summary>
        public string Id { get; private set; }

        /// <summary>The name of a custom icon, or null for a built-in icon and for an icon without a name.</summary>
        public string Name { get; private set; }

        /// <summary>
        /// The SHA-256 of a custom icon's picture in lower case hexadecimal, or null for a built-in
        /// icon.
        /// </summary>
        /// <remarks>
        /// Computed when it is asked for, since a description is made for requests that never ask. A
        /// read asks after the hold, which KeePass never changing the bytes of an icon allows, and a
        /// change that takes a tag asks inside its turn.
        /// </remarks>
        public string Sha256()
        {
            if (_picture == null)
            {
                return null;
            }

            using (var sha256 = SHA256.Create())
            {
                return BitConverter.ToString(sha256.ComputeHash(_picture)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        public static VaultIcon BuiltIn(int number)
        {
            return new VaultIcon(number.ToString(CultureInfo.InvariantCulture), null, null);
        }

        /// <summary>A custom icon of the database.</summary>
        /// <param name="uuid">The identifier of the icon.</param>
        /// <param name="name">Its name, where KeePass keeps an empty text for an icon without one.</param>
        /// <param name="picture">Its picture, as the database holds it.</param>
        public static VaultIcon Custom(string uuid, string name, byte[] picture)
        {
            return new VaultIcon(
                uuid, string.IsNullOrEmpty(name) ? null : name, picture ?? throw new ArgumentNullException(nameof(picture)));
        }
    }

    /// <summary>The icon a create or an update asks for.</summary>
    /// <remarks>
    /// **Null in place of this means the request named no icon**, which a create reads as the
    /// built-in icon `0` and an update as the icon the entry already has. Exactly one of
    /// <see cref="BuiltIn"/>, <see cref="Uuid"/>, <see cref="Picture"/> and, without a picture,
    /// <see cref="Name"/> is set.
    /// </remarks>
    public sealed class VaultIconAsked
    {
        /// <summary>The number of KeePass's last built-in icon, `PwIcon.Count` less one.</summary>
        public const int LastBuiltIn = 68;

        private const int UuidCharacters = 32;

        private VaultIconAsked()
        {
        }

        /// <summary>The number of a built-in icon, or null.</summary>
        public int? BuiltIn { get; private set; }

        /// <summary>The identifier of a custom icon the database holds, or null.</summary>
        public string Uuid { get; private set; }

        /// <summary>
        /// The name of a custom icon the database holds or, beside a <see cref="Picture"/>, the name
        /// to store the picture under.
        /// </summary>
        public string Name { get; private set; }

        /// <summary>The PNG to use as the icon, or null.</summary>
        public byte[] Picture { get; private set; }

        /// <summary>
        /// The icon a read answered with this text, or null for a text no read answers: a number
        /// with a sign or a leading zero, a number past the last built-in icon, and anything that is
        /// neither a number nor an identifier.
        /// </summary>
        public static VaultIconAsked Of(string id)
        {
            int number;
            if (int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                && number <= LastBuiltIn
                && string.Equals(number.ToString(CultureInfo.InvariantCulture), id, StringComparison.Ordinal))
            {
                return new VaultIconAsked { BuiltIn = number };
            }

            if (id == null || id.Length != UuidCharacters)
            {
                return null;
            }

            foreach (var c in id)
            {
                if (!Ascii.IsHexDigit(c))
                {
                    return null;
                }
            }

            return new VaultIconAsked { Uuid = id };
        }

        /// <summary>The only custom icon of this name.</summary>
        public static VaultIconAsked Named(string name)
        {
            return new VaultIconAsked { Name = name ?? throw new ArgumentNullException(nameof(name)) };
        }

        /// <summary>A picture to store, or to find among the icons of the database.</summary>
        /// <param name="picture">A PNG, which the handler has checked.</param>
        /// <param name="name">The name to store it under, or null for none.</param>
        public static VaultIconAsked Pictured(byte[] picture, string name)
        {
            return new VaultIconAsked
            {
                Picture = picture ?? throw new ArgumentNullException(nameof(picture)),
                Name = name,
            };
        }
    }
}
