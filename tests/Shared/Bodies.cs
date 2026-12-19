using System;
using System.Collections.Generic;
using System.Text;
using KeePassGate.Transport;

namespace KeePassGate.Testing
{
    /// <summary>
    /// A request body as a test means it, written by the writer the plugin answers with.
    /// </summary>
    /// <remarks>
    /// **For a body built from values rather than spelled out**, because a value pasted between two
    /// quotes is escaped by nobody. One holding a quote, a backslash or a line break makes a body
    /// that is not JSON, or JSON about something else, and a test expecting a refusal then passes
    /// for that reason. Written here, every value is escaped as Json.NET escapes it, which is how
    /// <see cref="JsonWriter"/> escapes everything the plugin writes.
    ///
    /// Literal text stays where the bytes are what is being tested: an escape spelled one way
    /// rather than another, a body that is not JSON, and the reader's own tests.
    /// </remarks>
    public static class Bodies
    {
        /// <summary>
        /// An object of members in the order given, each value a string, a list of strings or a
        /// <see cref="Map"/>, which is everything a request body here may hold.
        /// </summary>
        /// <remarks>
        /// A pair per member rather than names and values in turn, so a name cannot lose its value
        /// to a miscount. A name given twice throws, since the gate refuses a body that holds one
        /// twice and a test expecting a refusal would pass for that reason.
        /// </remarks>
        public static string Of(params (string Name, object Value)[] members)
        {
            var named = new HashSet<string>(StringComparer.Ordinal);

            using (var writer = new JsonWriter())
            {
                foreach (var member in members)
                {
                    if (member.Name == null || !named.Add(member.Name))
                    {
                        throw new ArgumentException(
                            (member.Name ?? "A member") + " is named twice or not at all.", nameof(members));
                    }

                    switch (member.Value)
                    {
                        case string text:
                            writer.Text(member.Name, text);
                            break;

                        case IEnumerable<string> items:
                            writer.Array(member.Name);
                            foreach (var item in items)
                            {
                                // Refused as a null member is, rather than written as the empty
                                // string the writer makes of it: a body about a value the test
                                // never gave.
                                if (item == null)
                                {
                                    throw new ArgumentException(
                                        member.Name + " holds an item that is not there.", nameof(members));
                                }

                                writer.Item(item);
                            }

                            writer.End();
                            break;

                        case Mapped map:
                            Write(writer, member.Name, map);
                            break;

                        default:
                            throw new ArgumentException(
                                member.Name + " is neither a string, a list of strings nor a map.", nameof(members));
                    }
                }

                return writer.Done();
            }
        }

        /// <summary>
        /// A map for <see cref="Of"/> to write: members in the order given, each an object of
        /// strings in the order given.
        /// </summary>
        /// <remarks>
        /// A name given twice, in the map or in a member, throws, for the reason <see cref="Of"/>
        /// gives.
        /// </remarks>
        public static Mapped Map(params (string Name, (string Name, string Value)[] Strings)[] members)
        {
            return new Mapped(members);
        }

        /// <summary>A map, as <see cref="Map"/> makes it.</summary>
        public sealed class Mapped
        {
            internal Mapped((string Name, (string Name, string Value)[] Strings)[] members)
            {
                Members = members;
            }

            internal (string Name, (string Name, string Value)[] Strings)[] Members { get; private set; }
        }

        private static void Write(JsonWriter writer, string name, Mapped map)
        {
            var named = new HashSet<string>(StringComparer.Ordinal);

            writer.Object(name);
            foreach (var member in map.Members)
            {
                if (member.Name == null || !named.Add(member.Name))
                {
                    throw new ArgumentException(
                        (member.Name ?? "A member") + " is named twice or not at all.", nameof(map));
                }

                var strings = new HashSet<string>(StringComparer.Ordinal);
                writer.Object(member.Name);
                foreach (var text in member.Strings)
                {
                    if (text.Name == null || text.Value == null || !strings.Add(text.Name))
                    {
                        throw new ArgumentException(
                            member.Name + " holds a string named twice, or not there.", nameof(map));
                    }

                    writer.Text(text.Name, text.Value);
                }

                writer.End();
            }

            writer.End();
        }

        /// <summary>
        /// The length a connection would announce for this body, which counts its bytes in UTF-8
        /// rather than its characters.
        /// </summary>
        public static long LengthOf(string body)
        {
            return body == null ? 0 : Encoding.UTF8.GetByteCount(body);
        }
    }
}
