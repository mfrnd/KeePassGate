using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using KeePassGate.Transport;
using Microsoft.OpenApi.Models;

namespace KeePassGate.Spec
{
    /// <summary>
    /// Checks a request body against the schema the document declares for it, before a handler runs.
    /// </summary>
    /// <remarks>
    /// **A subset, and the subset is enforced rather than assumed.** `Supports` and the two beside
    /// it answer whether a schema uses only what this understands, and the loader asks them, as it
    /// reads the document at startup, about every request body and every path, query and header
    /// parameter. A response's schema is not asked about, since nothing here checks an answer. A
    /// construct nobody implemented in a request is therefore a plugin that does not load, never a
    /// body that goes unchecked because the checker did not recognize its schema.
    /// That is the difference between a subset and a gap.
    ///
    /// The checker understands exactly what `JsonBody` can read and what this wire carries: one
    /// object whose values are strings or arrays of strings, `required`,
    /// `additionalProperties: false`, lengths, a pattern a string is held to, and a cap on how many
    /// items an array may hold, which every array declares. **And a map**, a member of
    /// `type: object` whose `additionalProperties` is the schema of each of its members and whose
    /// `maxProperties` caps how many it holds, each member an object of strings whose names the
    /// schema fixes with `properties`, `required` and `additionalProperties: false`, and whose
    /// strings are held to what a string at the top is held to. That is one level of nesting,
    /// declared and checked, and nothing inside a map's member may be a list or a map. **This
    /// reverses the rule that a body is one flat object**, for the reason `JsonBody` gives:
    /// `createEntry` takes an entry's custom fields with it, under `fields`, so that the entry and
    /// its fields are one write. The router reads a body with a map allowed under the names the
    /// schema declares a map under, `SpecOperation.Maps`, and under no other, and refuses to load a
    /// document in which an operation declares a map its handler does not name. **No more than
    /// `JsonBody` reads, either**: an array may hold no more than `JsonBody.MaxItems` items, a map
    /// no more than `JsonBody.MaxMapMembers` members, and a body or a map's member no more than
    /// `JsonBody.MaxMembers` members, because the reader refuses a larger body before this is
    /// asked, and a document allowing more would offer bodies nothing accepts. No schema library
    /// does this job. The cheapest brings two assemblies and a license an MIT plugin cannot take;
    /// the cheapest it can take brings fourteen into the process that holds somebody's password
    /// database, against three for reading the document, and would validate constructs this
    /// document is not allowed to contain anyway. The counts are on the `spikes/json-reading`
    /// branch.
    ///
    /// The refusals here are one word, because a message that named the member would echo a
    /// caller's own bytes back at it. Not every refusal this API makes is one word: the ones a
    /// client is meant to act on are, and the rest are told apart by their status.
    /// </remarks>
    internal static class BodyCheck
    {
        /// <summary>The word every refusal in here answers with.</summary>
        public const string Refusal = "malformed";

        /// <summary>
        /// The time limit for matching a value against a pattern, after which the value is refused.
        /// </summary>
        /// <remarks>
        /// A pattern is the document's, so whoever writes one can write one that backtracks
        /// without end, and the value it is tried on is a stranger's. A value that takes longer
        /// than this to decide is refused, which is the direction everything here fails in.
        /// </remarks>
        private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(100);

        /// <summary>Every pattern of the document, compiled once and kept, by its text.</summary>
        private static readonly ConcurrentDictionary<string, Regex> Patterns =
            new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

        /// <summary>
        /// The reason this schema cannot be checked, or null when it can be.
        /// </summary>
        /// <remarks>
        /// Called for every request body the document declares, at startup, so the answer is a
        /// sentence for whoever is editing the document rather than something a client sees.
        /// </remarks>
        public static string Supports(OpenApiSchema schema)
        {
            if (schema == null)
            {
                return "there is no schema";
            }

            if (!string.Equals(schema.Type, "object", StringComparison.Ordinal))
            {
                return "a request body is an object, and this declares " + Describe(schema.Type);
            }

            if (!Closed(schema))
            {
                // Without this a member nobody declared is a member nobody checked, and the
                // handler would be reading whatever arrived.
                return "a request body declares additionalProperties: false";
            }

            if (schema.Properties == null || schema.Properties.Count == 0)
            {
                return "a request body declares its properties";
            }

            if (schema.Properties.Count > JsonBody.MaxMembers)
            {
                // The reader refuses a body of more members than that before this is asked, so a
                // document declaring more would offer bodies nothing accepts.
                return "a request body declares at most " + JsonBody.MaxMembers +
                       " properties, which is as many members as the reader takes";
            }

            foreach (var property in schema.Properties)
            {
                var reason = SupportsMember(property.Value);
                if (reason != null)
                {
                    return "property " + property.Key + ": " + reason;
                }
            }

            foreach (var required in schema.Required)
            {
                if (!schema.Properties.ContainsKey(required))
                {
                    return "required names " + required + ", which is not declared";
                }
            }

            return Unimplemented(schema, "properties", "required", "additionalProperties");
        }

        /// <summary>
        /// The reason a path parameter's schema cannot be enforced, or null when it can be.
        /// </summary>
        /// <remarks>
        /// **The same rule as a body, for the other half of a request.** A path parameter is a
        /// string, and its schema may bound its length, which the router holds a captured segment
        /// to before it counts the path as matched. Any other keyword, a `pattern` on a uuid or an
        /// `enum` of names, is refused as the document is read. So a constraint on a parameter is
        /// either enforced or stops the plugin loading, and is never one the document states and
        /// nothing checks.
        /// </remarks>
        public static string SupportsParameter(OpenApiSchema schema)
        {
            if (schema == null)
            {
                return "there is no schema";
            }

            if (!string.Equals(schema.Type, "string", StringComparison.Ordinal))
            {
                return "a path parameter is a string, and this declares " + Describe(schema.Type);
            }

            return Unimplemented(schema, "minLength", "maxLength");
        }

        /// <summary>
        /// The reason a query parameter's schema cannot be enforced, or null when it can be.
        /// </summary>
        /// <remarks>
        /// **Stricter than a path parameter's**, because the router asks only whether a query name
        /// is declared and never holds a value to anything. So a query parameter is declared as a
        /// string and nothing more, and a document that wants a bound on one, the paging `API.md`
        /// §407 expects included, brings the check with it or does not load. `If-Match` is held to
        /// the same, since `VaultPrecondition` reads its value and no schema checks it.
        /// </remarks>
        public static string SupportsQuery(OpenApiSchema schema)
        {
            if (schema == null)
            {
                return "there is no schema";
            }

            if (!string.Equals(schema.Type, "string", StringComparison.Ordinal))
            {
                return "a query or header parameter is a string, and this declares " + Describe(schema.Type);
            }

            return Unimplemented(schema);
        }

        /// <summary>
        /// The word this body is refused with, or null when it is what the document declared.
        /// </summary>
        public static string Validate(OpenApiSchema schema, JsonBody body)
        {
            if (body == null)
            {
                return Refusal;
            }

            foreach (var required in schema.Required)
            {
                if (!body.Has(required))
                {
                    return Refusal;
                }
            }

            foreach (var name in body.Names)
            {
                OpenApiSchema declared;
                if (!schema.Properties.TryGetValue(name, out declared))
                {
                    // `additionalProperties: false`, which `Supports` has already insisted on.
                    return Refusal;
                }

                if (!Matches(declared, body, name))
                {
                    return Refusal;
                }
            }

            return null;
        }

        /// <summary>
        /// The first keyword this schema writes that its type may not, or null when there is none.
        /// </summary>
        /// <remarks>
        /// **An allow list of keywords, for each type.** A string may declare its length and its
        /// pattern, an array how many strings it holds, and a map how many members it holds and
        /// the schema of each. The body itself and a map's member may declare their members, which
        /// of them are required and that there are no others. Every other keyword the reader models
        /// that bears on a value is refused wherever it is written, so a constraint nothing
        /// enforces stops the plugin loading: `pattern` on a uuid, `minItems` on a list of
        /// profiles, a whole `allOf`, and a keyword on a type it does not apply to, such as
        /// `maxLength` on an array, which reads as a bound on the array and bounds nothing.
        ///
        /// **It was a list of refusals, and it was called a whitelist.** A keyword it did not name
        /// went through, and a plugin that loads with a constraint checked nowhere is the gap this
        /// class exists to make impossible rather than the subset it claims to be.
        ///
        /// Annotations are deliberately not in <see cref="Keywords"/>: `title`, `description`,
        /// `example`, `deprecated`, `externalDocs`, `xml` and extensions put no limit on what a
        /// body may contain, so nothing has to enforce them. `BodyCheckTests` holds the reader's
        /// schema object to that account, so a reader that learns a new keyword stops the build
        /// rather than bringing one nothing refuses.
        ///
        /// **Four keywords that look like annotations and are not.** `readOnly` on a member of a
        /// request body means that the member must not be sent, and letting the keyword through
        /// accepted a member the document forbids, which is the fail-open direction. `default`
        /// gives the value an absent member stands for, and nothing here applies one, so a handler
        /// saw absent where the document promised a value. `nullable` lets a member be null, which
        /// `JsonBody` cannot carry at all, so the document would be permitting a body the reader
        /// refuses. `writeOnly` is the mirror of `readOnly` and asks nothing of a request on its
        /// own, and it is refused anyway: a document using it was written by somebody expecting the
        /// distinction to be enforced, and this is not the place to decide it does not matter.
        /// </remarks>
        private static string Unimplemented(OpenApiSchema schema, params string[] allowed)
        {
            foreach (var keyword in Keywords)
            {
                if (keyword.Written(schema) && Array.IndexOf(allowed, keyword.Name) < 0)
                {
                    return keyword.Name;
                }
            }

            return null;
        }

        /// <summary>
        /// Every keyword of the schema object the reader models that bears on a value, each with
        /// the test for whether it was written.
        /// </summary>
        private static readonly Keyword[] Keywords =
        {
            new Keyword("pattern", s => s.Pattern != null),
            new Keyword("format", s => s.Format != null),
            new Keyword("enum", s => s.Enum != null && s.Enum.Count > 0),
            new Keyword("default", s => s.Default != null),
            new Keyword("nullable", s => s.Nullable),
            new Keyword("readOnly", s => s.ReadOnly),
            new Keyword("writeOnly", s => s.WriteOnly),
            new Keyword("minLength", s => s.MinLength.HasValue),
            new Keyword("maxLength", s => s.MaxLength.HasValue),
            new Keyword("items", s => s.Items != null),
            new Keyword("minItems", s => s.MinItems.HasValue),
            new Keyword("maxItems", s => s.MaxItems.HasValue),
            new Keyword("uniqueItems", s => s.UniqueItems.HasValue && s.UniqueItems.Value),
            new Keyword("properties", s => s.Properties != null && s.Properties.Count > 0),
            new Keyword("required", s => s.Required != null && s.Required.Count > 0),
            new Keyword("additionalProperties", s => !s.AdditionalPropertiesAllowed || s.AdditionalProperties != null),
            new Keyword("minProperties", s => s.MinProperties.HasValue),
            new Keyword("maxProperties", s => s.MaxProperties.HasValue),
            new Keyword("allOf", s => s.AllOf != null && s.AllOf.Count > 0),
            new Keyword("anyOf", s => s.AnyOf != null && s.AnyOf.Count > 0),
            new Keyword("oneOf", s => s.OneOf != null && s.OneOf.Count > 0),
            new Keyword("not", s => s.Not != null),
            new Keyword("discriminator", s => s.Discriminator != null),
            new Keyword("multipleOf", s => s.MultipleOf.HasValue),
            new Keyword("minimum", s => s.Minimum.HasValue),
            new Keyword("exclusiveMinimum", s => s.ExclusiveMinimum.HasValue),
            new Keyword("maximum", s => s.Maximum.HasValue),
            new Keyword("exclusiveMaximum", s => s.ExclusiveMaximum.HasValue),
        };

        private static string SupportsMember(OpenApiSchema member)
        {
            if (member == null)
            {
                return "there is no schema";
            }

            if (string.Equals(member.Type, "string", StringComparison.Ordinal))
            {
                return SupportsText(member);
            }

            if (string.Equals(member.Type, "object", StringComparison.Ordinal))
            {
                return SupportsMap(member);
            }

            if (string.Equals(member.Type, "array", StringComparison.Ordinal))
            {
                if (member.Items == null || !string.Equals(member.Items.Type, "string", StringComparison.Ordinal))
                {
                    return "an array on this wire holds strings";
                }

                var unimplemented = Unimplemented(member, "items", "maxItems")
                                    ?? Unimplemented(member.Items, "minLength", "maxLength");
                if (unimplemented != null)
                {
                    return unimplemented;
                }

                // A bound of its own, and no higher than the reader's, which refuses a longer list
                // before this is asked: an array allowing more, or declaring no bound, offered
                // lists the reader answered as malformed past that length.
                if (!member.MaxItems.HasValue || member.MaxItems.Value > JsonBody.MaxItems)
                {
                    return "an array declares maxItems of at most " + JsonBody.MaxItems +
                           ", which is as many items as the reader takes";
                }

                return null;
            }

            return "this wire carries strings, arrays of strings and maps, and this declares " + Describe(member.Type);
        }

        /// <summary>The reason a string cannot be checked, or null when it can be.</summary>
        private static string SupportsText(OpenApiSchema text)
        {
            return Unimplemented(text, "minLength", "maxLength", "pattern") ?? Compiles(text.Pattern);
        }

        /// <summary>
        /// The reason a map cannot be checked, or null when it can be: a member of `type: object`
        /// whose members the caller names, each an object of strings whose names the schema fixes.
        /// </summary>
        /// <remarks>
        /// **The names are the caller's and nothing here holds them to a schema**, because OpenAPI
        /// 3.0 has no keyword for it: `propertyNames` is a later JSON Schema's, and the reader
        /// models none. `JsonBody` holds each to what it holds every string to, and the handler
        /// that reads the map holds them to the rest, which its operation's description states.
        ///
        /// **A cap of its own, and no higher than the reader's**, for the reason an array has a
        /// cap: the reader refuses a map of more than `JsonBody.MaxMapMembers` members before this
        /// is asked.
        /// </remarks>
        private static string SupportsMap(OpenApiSchema map)
        {
            var unimplemented = Unimplemented(map, "additionalProperties", "maxProperties");
            if (unimplemented != null)
            {
                return unimplemented;
            }

            if (!map.AdditionalPropertiesAllowed || map.AdditionalProperties == null)
            {
                return "a map declares the schema of its members as additionalProperties";
            }

            if (!map.MaxProperties.HasValue || map.MaxProperties.Value > JsonBody.MaxMapMembers)
            {
                return "a map declares maxProperties of at most " + JsonBody.MaxMapMembers +
                       ", which is as many members as the reader takes in a map";
            }

            var member = map.AdditionalProperties;
            if (!string.Equals(member.Type, "object", StringComparison.Ordinal))
            {
                return "a member of a map is an object of strings, and this declares " + Describe(member.Type);
            }

            if (!Closed(member))
            {
                return "a member of a map declares additionalProperties: false";
            }

            if (member.Properties == null || member.Properties.Count == 0)
            {
                return "a member of a map declares its properties";
            }

            if (member.Properties.Count > JsonBody.MaxMembers)
            {
                return "a member of a map declares at most " + JsonBody.MaxMembers +
                       " properties, which is as many as the reader takes";
            }

            foreach (var property in member.Properties)
            {
                if (property.Value == null || !string.Equals(property.Value.Type, "string", StringComparison.Ordinal))
                {
                    return "property " + property.Key + " of a map's member: a member of a map" +
                           " holds strings, and this declares " +
                           Describe(property.Value == null ? null : property.Value.Type);
                }

                var reason = SupportsText(property.Value);
                if (reason != null)
                {
                    return "property " + property.Key + " of a map's member: " + reason;
                }
            }

            foreach (var required in member.Required)
            {
                if (!member.Properties.ContainsKey(required))
                {
                    return "a map's member requires " + required + ", which is not declared";
                }
            }

            return Unimplemented(member, "properties", "required", "additionalProperties");
        }

        /// <summary>
        /// Whether an object declares `additionalProperties: false`, and no schema for members it
        /// does not declare, which nothing would hold them to.
        /// </summary>
        private static bool Closed(OpenApiSchema schema)
        {
            return !schema.AdditionalPropertiesAllowed && schema.AdditionalProperties == null;
        }

        /// <summary>One keyword, by the name the document writes it under.</summary>
        private sealed class Keyword
        {
            public Keyword(string name, Func<OpenApiSchema, bool> written)
            {
                Name = name;
                Written = written;
            }

            public string Name { get; private set; }

            public Func<OpenApiSchema, bool> Written { get; private set; }
        }

        private static bool Matches(OpenApiSchema declared, JsonBody body, string name)
        {
            if (string.Equals(declared.Type, "object", StringComparison.Ordinal))
            {
                // A map, each member held to the schema of a member as a body is held to its
                // own, which `Supports` has kept to strings.
                var members = body.Map(name);
                if (members == null)
                {
                    return false;
                }

                if (declared.MaxProperties.HasValue && members.Count > declared.MaxProperties.Value)
                {
                    return false;
                }

                foreach (var member in members)
                {
                    if (Validate(declared.AdditionalProperties, member.Value) != null)
                    {
                        return false;
                    }
                }

                return true;
            }

            if (string.Equals(declared.Type, "array", StringComparison.Ordinal))
            {
                var items = body.Array(name);
                if (items == null)
                {
                    return false;
                }

                if (declared.MaxItems.HasValue && items.Count > declared.MaxItems.Value)
                {
                    return false;
                }

                foreach (var item in items)
                {
                    if (!Fits(declared.Items, item))
                    {
                        return false;
                    }
                }

                return true;
            }

            var text = body.Text(name);
            return text != null && Fits(declared, text);
        }

        /// <summary>
        /// Whether a string is as long as the document allows, counted as it counts, and has the
        /// shape its pattern gives it.
        /// </summary>
        /// <remarks>
        /// **In characters, not in the UTF-16 units `string.Length` counts.** JSON Schema measures
        /// `minLength` and `maxLength` in characters, and a character outside the Basic
        /// Multilingual Plane is one of those and two of these, so a name of 512 emoji was refused
        /// under the `maxLength` of 512 that allows it, and a client validating against the
        /// document sent a body the gate turned away.
        /// </remarks>
        public static bool Fits(OpenApiSchema declared, string value)
        {
            var length = Characters(value);

            if (declared.MinLength.HasValue && length < declared.MinLength.Value)
            {
                return false;
            }

            if (declared.MaxLength.HasValue && length > declared.MaxLength.Value)
            {
                return false;
            }

            return declared.Pattern == null || Matches(declared.Pattern, value);
        }

        /// <summary>
        /// Whether two schemas hold a request to the same thing, as far as anything here holds a
        /// request to a schema.
        /// </summary>
        /// <remarks>
        /// **Every keyword this implements, and nothing else**, which is enough because a schema
        /// writing anything beyond them was refused before this is asked: the type, the lengths,
        /// the pattern, the cap on items, what the items are, the cap on a map's members, what a
        /// map's members are, which members there are, which are required and that there are no
        /// others. An annotation is not compared, since nothing holds a request to an annotation.
        /// </remarks>
        public static bool Agree(OpenApiSchema first, OpenApiSchema second)
        {
            if (first == null || second == null)
            {
                return first == second;
            }

            if (!string.Equals(first.Type, second.Type, StringComparison.Ordinal)
                || first.MinLength != second.MinLength
                || first.MaxLength != second.MaxLength
                || !string.Equals(first.Pattern, second.Pattern, StringComparison.Ordinal)
                || first.MaxItems != second.MaxItems
                || first.MaxProperties != second.MaxProperties
                || first.AdditionalPropertiesAllowed != second.AdditionalPropertiesAllowed
                || !Agree(first.AdditionalProperties, second.AdditionalProperties)
                || !Agree(first.Items, second.Items)
                || !new HashSet<string>(first.Required, StringComparer.Ordinal).SetEquals(second.Required)
                || first.Properties.Count != second.Properties.Count)
            {
                return false;
            }

            foreach (var property in first.Properties)
            {
                OpenApiSchema theirs;
                if (!second.Properties.TryGetValue(property.Key, out theirs) || !Agree(property.Value, theirs))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The reason a pattern cannot be enforced, or null when it can be.</summary>
        /// <remarks>
        /// Compiled as the document is read, so that a pattern nothing could match against stops
        /// the plugin loading rather than refusing every body sent to the route.
        /// </remarks>
        private static string Compiles(string pattern)
        {
            if (pattern == null)
            {
                return null;
            }

            var foreign = Portable(pattern);
            if (foreign != null)
            {
                return "a pattern holding " + foreign + ", which ECMA-262 and .NET read differently or only one of them reads";
            }

            try
            {
                Pattern(pattern);
                return null;
            }
            catch (ArgumentException error)
            {
                return "a pattern that does not compile: " + error.Message;
            }
        }

        private static bool Matches(string pattern, string value)
        {
            try
            {
                return Pattern(pattern).IsMatch(value);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        /// <summary>
        /// A pattern compiled to mean what JSON Schema means by it.
        /// </summary>
        /// <remarks>
        /// **JSON Schema's patterns are ECMA-262's**, and anchored only where they are written so.
        /// `RegexOptions.ECMAScript` brings .NET's classes into line with that, `\d` among them,
        /// within the subset <see cref="Portable"/> holds the document to, and leaves one
        /// difference inside it that a pattern anchored at its end meets at once: .NET's `$` also
        /// matches before a final line feed, so `^P30D$` accepted `"P30D\n"`. <see cref="Ecma"/>
        /// writes that `$` as `\z`, which is what ECMA-262 means by it.
        /// </remarks>
        private static Regex Pattern(string pattern)
        {
            return Patterns.GetOrAdd(
                pattern, written => new Regex(Ecma(written), RegexOptions.ECMAScript, PatternTimeout));
        }

        /// <summary>
        /// The first construct in a pattern outside the subset both readers agree on, or null when
        /// there is none.
        /// </summary>
        /// <remarks>
        /// **The subset is enforced as the class enforces every other one**: a pattern stepping
        /// outside it stops the plugin loading rather than meaning one thing in the document and
        /// another here. Inside it: literals, `^` and `$`, alternation, groups that capture, `(?:`,
        /// `(?=` and `(?!`, the quantifiers, classes with ranges and negation, and the escapes
        /// `\d`, `\D`, `\w`, `\W`, `\b`, `\B`, `\n`, `\r`, `\t`, `\f`, `\v`, `\0`, `\x` and `\u` with
        /// their digits, and an escaped syntax character. Outside it, because the two read them
        /// differently: `.`, which .NET lets match a carriage return and the line and paragraph
        /// separators; `\s` and `\S`, whose classes differ by the no-break space, the byte order
        /// mark and the spaces of category Zs; `\a` and `\e`, which are control characters to
        /// .NET and letters to ECMA-262; an empty class, `[]` or `[^]`. And because only .NET
        /// reads them: `\A`, `\Z`, `\z`, `\G`, `\p`, `\P`, `\k`, every other `(?` group, which
        /// covers atomic groups, comments, inline options and quoted names, and class subtraction.
        /// </remarks>
        internal static string Portable(string pattern)
        {
            // The class escapes, the word boundaries and the control escapes, one letter each.
            var escapes = new[] { 'd', 'D', 'w', 'W', 'b', 'B', 'n', 'r', 't', 'f', 'v', '0' };
            const string Syntax = "^$\\.*+?()[]{}|/-";
            var inClass = false;
            var classStart = -1;

            for (var at = 0; at < pattern.Length; at++)
            {
                var character = pattern[at];

                if (character == '\\')
                {
                    if (at + 1 >= pattern.Length)
                    {
                        return "a backslash with nothing after it";
                    }

                    var escaped = pattern[++at];
                    if (Array.IndexOf(escapes, escaped) >= 0 || Syntax.IndexOf(escaped) >= 0)
                    {
                        continue;
                    }

                    var digits = escaped == 'x' ? 2 : escaped == 'u' ? 4 : 0;
                    if (digits == 0 || !Hexadecimal(pattern, at + 1, digits))
                    {
                        return "\\" + escaped;
                    }

                    at += digits;
                    continue;
                }

                if (inClass)
                {
                    if (character == ']' && at == classStart)
                    {
                        return "an empty class";
                    }

                    if (character == '-' && at + 1 < pattern.Length && pattern[at + 1] == '[')
                    {
                        return "class subtraction";
                    }

                    if (character == ']')
                    {
                        inClass = false;
                    }

                    continue;
                }

                if (character == '[')
                {
                    inClass = true;
                    classStart = at + 1 < pattern.Length && pattern[at + 1] == '^' ? at + 2 : at + 1;
                    if (classStart > at + 1)
                    {
                        at++;
                    }

                    continue;
                }

                if (character == '.')
                {
                    return "`.`";
                }

                if (character == '(' && at + 1 < pattern.Length && pattern[at + 1] == '?')
                {
                    var kind = at + 2 < pattern.Length ? pattern[at + 2] : '\0';
                    if (kind != ':' && kind != '=' && kind != '!')
                    {
                        return "a `(?` group other than `(?:`, `(?=` and `(?!`";
                    }
                }
            }

            return null;
        }

        private static bool Hexadecimal(string text, int from, int count)
        {
            if (from + count > text.Length)
            {
                return false;
            }

            for (var at = from; at < from + count; at++)
            {
                if (!Uri.IsHexDigit(text[at]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The pattern with every `$` outside a character class written as `\z`, and everything
        /// else as it was written.
        /// </summary>
        internal static string Ecma(string pattern)
        {
            var text = new StringBuilder(pattern.Length + 4);
            var inClass = false;

            for (var at = 0; at < pattern.Length; at++)
            {
                var character = pattern[at];

                if (character == '\\' && at + 1 < pattern.Length)
                {
                    // An escape is two characters, and the second is never a token of its own.
                    text.Append(character).Append(pattern[++at]);
                    continue;
                }

                if (character == '[')
                {
                    inClass = true;
                }
                else if (character == ']')
                {
                    inClass = false;
                }
                else if (character == '$' && !inClass)
                {
                    text.Append(@"\z");
                    continue;
                }

                text.Append(character);
            }

            return text.ToString();
        }

        /// <summary>
        /// The number of characters a string holds, with a surrogate pair counted once.
        /// </summary>
        /// <remarks>
        /// A surrogate without its pair counts as one on its own, which is the most it can be to
        /// anything counting characters.
        /// </remarks>
        private static int Characters(string value)
        {
            var count = 0;

            for (var i = 0; i < value.Length; i++)
            {
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    i++;
                }

                count++;
            }

            return count;
        }

        private static string Describe(string type)
        {
            return string.IsNullOrEmpty(type) ? "nothing" : type;
        }
    }
}
