using System;
using System.Linq;
using System.Reflection;
using KeePassGate.Diagnostics;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Serialization;
using KeePassLib.Utility;

namespace KeePassGate.Bridge
{
    /// <summary>An icon a request asked for, found in the database or ready to be added to it.</summary>
    /// <remarks>
    /// **No icon of the database is changed, renamed or removed here**, since entries share icons,
    /// entries the client cannot reach among them. `DESIGN.md` §148.
    /// </remarks>
    internal sealed class EntryIcon
    {
        private readonly PwIcon _builtIn;

        /// <summary>The custom icon, or null for a built-in icon.</summary>
        private readonly PwCustomIcon _custom;

        private readonly bool _isNew;

        private EntryIcon(PwIcon builtIn, PwCustomIcon custom, bool isNew, bool? nameStored)
        {
            _builtIn = builtIn;
            _custom = custom;
            _isNew = isNew;
            NameStored = nameStored;
        }

        /// <summary>
        /// Whether the icon carries the name the request gave its picture, or null for a request
        /// that did not name a picture.
        /// </summary>
        public bool? NameStored { get; private set; }

        /// <summary>
        /// The icon asked for, or null where the database holds no such icon, or several of the
        /// name. Nothing is changed.
        /// </summary>
        /// <remarks>
        /// **A picture is used again only where its name is equal too.** A client reads the name of
        /// the icon its entry has, so an icon of another name would tell it that the picture was
        /// there already, and under which name.
        ///
        /// Names are compared byte for byte. Two icons whose names only look alike are two names.
        ///
        /// A merge can leave two equal icons, so the icon the entry has comes first: an update naming
        /// the picture the entry shows already is no change.
        /// </remarks>
        /// <param name="entry">The entry the icon is for.</param>
        public static EntryIcon Find(PwDatabase database, PwEntry entry, VaultIconAsked asked)
        {
            if (asked.BuiltIn.HasValue)
            {
                return new EntryIcon((PwIcon)asked.BuiltIn.Value, null, false, null);
            }

            if (asked.Picture != null)
            {
                var keeps = asked.Name != null && KeepsNames(database);
                var name = keeps ? asked.Name : string.Empty;
                var equal = database.CustomIcons
                    .Where(icon => string.Equals(icon.Name, name, StringComparison.Ordinal)
                                   && MemUtil.ArraysEqual(icon.ImageDataPng, asked.Picture))
                    .OrderByDescending(icon => icon.Uuid.Equals(entry.CustomIconUuid))
                    .FirstOrDefault();

                return new EntryIcon(
                    PwIcon.Key,
                    equal ?? new PwCustomIcon(new PwUuid(true), asked.Picture) { Name = name },
                    equal == null,
                    asked.Name == null ? (bool?)null : keeps);
            }

            var found = database.CustomIcons
                .Where(icon => asked.Uuid != null
                    ? string.Equals(icon.Uuid.ToHexString(), asked.Uuid, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(icon.Name, asked.Name, StringComparison.Ordinal))
                .Take(2)
                .ToList();

            return found.Count == 1 ? new EntryIcon(PwIcon.Key, found[0], false, null) : null;
        }

        /// <summary>The icon of an entry, as a read answers it.</summary>
        /// <remarks>
        /// An entry can name a custom icon the database does not hold, where another program removed
        /// the icon and left the entry. KeePass's entry dialog shows the built-in icon then, and so
        /// does this.
        /// </remarks>
        public static VaultIcon Of(PwDatabase database, PwEntry entry)
        {
            var custom = entry.CustomIconUuid.IsZero ? -1 : database.GetCustomIconIndex(entry.CustomIconUuid);
            if (custom < 0)
            {
                return VaultIcon.BuiltIn((int)entry.IconId);
            }

            var icon = database.CustomIcons[custom];
            return VaultIcon.Custom(icon.Uuid.ToHexString(), icon.Name, icon.ImageDataPng);
        }

        /// <summary>Whether the entry has this icon already.</summary>
        public bool IsOn(PwEntry entry)
        {
            return _custom == null
                ? entry.CustomIconUuid.IsZero && entry.IconId == _builtIn
                : !_isNew && entry.CustomIconUuid.Equals(_custom.Uuid);
        }

        /// <summary>Gives the entry this icon, and answers how to take it back.</summary>
        /// <remarks>
        /// As KeePass's own entry dialog sets it: a custom icon leaves the built-in icon stored
        /// beside it, which KeePass falls back to once the custom icon is deleted.
        /// </remarks>
        public Action Put(PwDatabase database, PwEntry entry)
        {
            var wasBuiltIn = entry.IconId;
            var wasCustom = entry.CustomIconUuid;

            if (_isNew)
            {
                database.CustomIcons.Add(_custom);

                // KeePass draws its lists from a copy of the icons, which it makes again only when
                // it finds this set.
                database.UINeedsIconUpdate = true;
            }

            if (_custom == null)
            {
                entry.IconId = _builtIn;
                entry.CustomIconUuid = PwUuid.Zero;
            }
            else
            {
                entry.CustomIconUuid = _custom.Uuid;
            }

            return () =>
            {
                entry.IconId = wasBuiltIn;
                entry.CustomIconUuid = wasCustom;

                if (_isNew && database.CustomIcons.Remove(_custom))
                {
                    database.UINeedsIconUpdate = true;
                }
            };
        }

        /// <summary>
        /// Whether KeePass would save this database as a KDBX 4.1 file, the first format that holds
        /// the name of an icon.
        /// </summary>
        /// <remarks>
        /// **A name is stored only where it changes no format**, since this plugin takes no
        /// database from KDBX 4.0 to 4.1, `DECISIONS.md`. KeePass is asked rather than its
        /// conditions written out a second time: it decides the format at every save, by a method
        /// of its own. A KeePass whose method is gone or fails keeps no names, which the answer to
        /// the request tells. The method walks the tree, as every save does, and is asked only for
        /// a picture with a name.
        /// </remarks>
        internal static bool KeepsNames(PwDatabase database)
        {
            var format = typeof(KdbxFile).GetMethod(
                KeePassContract.LeastFormatMethod, BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

            try
            {
                return format != null
                       && format.ReturnType == typeof(uint)
                       && (uint)format.Invoke(new KdbxFile(database), null) >= KeePassContract.FormatWithIconNames;
            }
            catch (Exception error) when (Expected.OfReflection(error))
            {
                return false;
            }
        }
    }
}
