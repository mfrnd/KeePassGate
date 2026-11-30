using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassLib;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A store as writes above leave it, composed directly rather than written by as many OKs,
    /// `STORE.md` §617 and §643: versions below the root that let a profile through, each the
    /// newest of its object after its share of the renewals, each renewal an identifier at its own
    /// object's place with a deletion record, which KeePass keeps for good, the deletion records
    /// in the order those writes leave them, a version of each object in turn; and a row at the
    /// root.
    /// </summary>
    /// <remarks>
    /// **Untrimmed**, each version names in `after` every renewal of its object. **Trimmed**, each
    /// version names the renewal it replaced last, and a ledger of replaced entries names every
    /// other renewal: the deletion records are the same in both, and so are the objects and the
    /// texts that stand.
    /// </remarks>
    internal static class RenewedShapes
    {
        /// <summary>The profile the versions let through.</summary>
        public const string Profile = "agent";

        /// <summary>
        /// Writes versions of the first <paramref name="standing"/> entries' rows for the
        /// profile, naming between them <paramref name="renewals"/> renewals, and a row at the
        /// root, into a store under this key; answers the identifiers each version's renewals
        /// were given, by version.
        /// </summary>
        public static List<List<byte[]>> Compose(
            PwDatabase database, IGateStore store, byte[] key, IReadOnlyList<PwEntry> entries, int standing, int renewals, bool trimmed)
        {
            var root = Hex.Of(database.RootGroup.Uuid.UuidBytes);
            var objects = entries.Take(standing).Select(entry => StoreComposer.RowObject(Hex.Of(entry.Uuid.UuidBytes), Profile)).ToList();
            var named = objects.Select((objectName, at) => Replaced(key, objectName, Share(renewals, at, standing))).ToList();
            for (var round = 0; round < named.Max(identifiers => identifiers.Count); round++)
            {
                foreach (var identifiers in named.Where(identifiers => round < identifiers.Count))
                {
                    database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(identifiers[round]), DateTime.UtcNow));
                }
            }

            var versions = objects
                .Select((objectName, at) => Renewed(key, objectName, trimmed ? named[at].Skip(named[at].Count - 1) : named[at]))
                .Concat(new[] { RuleVersionOf(key, StoreComposer.RowObject(root, Profile), "row:R") })
                .ToList();
            if (trimmed)
            {
                var inLedger = named.SelectMany(identifiers => identifiers.Take(identifiers.Count - 1)).Select(Hex.Of).ToList();
                versions.Add(StoreRecord.Compose(key, StoreKinds.Replaced, new Dictionary<string, string>(StringComparer.Ordinal), names: inLedger));
            }

            var written = store.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), versions, null) });
            if (!written.Taken)
            {
                throw new InvalidOperationException("The versions could not be written: " + written.Reason);
            }

            return named;
        }

        /// <summary>The renewals of a store's that the version at this place of so many below the root names.</summary>
        public static int Share(int renewals, int at, int standing)
        {
            return (renewals / standing) + (at < renewals % standing ? 1 : 0);
        }

        /// <summary>
        /// The identifiers of as many versions of this object a renewal replaced, each at the
        /// object's own place.
        /// </summary>
        public static List<byte[]> Replaced(byte[] key, string objectName, int count)
        {
            var slash = objectName.IndexOf('/');
            var place = StoreComposer.IdentifierOf(
                key, "version", objectName.Substring(0, slash), StoreComposer.ProfileTag(key, objectName.Substring(slash + 1)), new string('0', 64));
            var replaced = new List<byte[]>(count);
            for (var index = 0; index < count; index++)
            {
                replaced.Add(At(place, index));
            }

            return replaced;
        }

        /// <summary>The identifier at this place holding this index in its last four bytes.</summary>
        public static byte[] At(byte[] place, int index)
        {
            var identifier = (byte[])place.Clone();
            identifier[12] = (byte)(index >> 24);
            identifier[13] = (byte)(index >> 16);
            identifier[14] = (byte)(index >> 8);
            identifier[15] = (byte)index;
            return identifier;
        }

        /// <summary>
        /// A version of this object that takes the rule off for the profile, naming these
        /// identifiers: what a version below is after as many renewals of it.
        /// </summary>
        public static StoreRecord Renewed(byte[] key, string objectName, IEnumerable<byte[]> replaced)
        {
            var named = replaced.Select(Hex.Of).OrderBy(hex => hex, StringComparer.Ordinal);
            return StoreRecord.Compose(key, "version", new Dictionary<string, string>
            {
                { "after", string.Join(" ", named) },
                { "doc", "off:R" },
                { "object", objectName },
            });
        }

        /// <summary>A version of a rule's object under this key, holding this text and naming nothing.</summary>
        public static StoreRecord RuleVersionOf(byte[] key, string objectName, string doc)
        {
            return StoreRecord.Compose(key, "version", new Dictionary<string, string>
            {
                { "after", string.Empty },
                { "doc", doc },
                { "object", objectName },
            });
        }
    }
}
