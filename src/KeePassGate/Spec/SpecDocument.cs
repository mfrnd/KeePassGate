using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using KeePassGate.Acl;
using KeePassGate.Diagnostics;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Readers;

namespace KeePassGate.Spec
{
    /// <summary>One operation the document declares, as the router needs it.</summary>
    public sealed class SpecOperation
    {
        internal SpecOperation(
            string operationId,
            string method,
            PathTemplate path,
            IDictionary<string, OpenApiSchema> captures,
            bool needsIdentity,
            AclVerb verb,
            AclReach reach,
            OpenApiSchema body,
            ISet<string> query,
            bool takesIfMatch)
        {
            OperationId = operationId;
            Method = method;
            Path = path;
            Captures = new ReadOnlyDictionary<string, OpenApiSchema>(captures);
            NeedsIdentity = needsIdentity;
            Verb = verb;
            Reach = reach;
            Body = body;
            Maps = new ReadOnlyCollection<string>(
                body == null
                    ? new List<string>()
                    : body.Properties
                        .Where(member => member.Value != null && string.Equals(member.Value.Type, "object", StringComparison.Ordinal))
                        .Select(member => member.Key)
                        .ToList());
            _query = query;
            Query = new ReadOnlyCollection<string>(new List<string>(query));
            TakesIfMatch = takesIfMatch;
        }

        private readonly ISet<string> _query;

        /// <summary>The name a handler binds to. Never a path.</summary>
        public string OperationId { get; private set; }

        /// <summary>Upper case, as the wire sends it.</summary>
        public string Method { get; private set; }

        public PathTemplate Path { get; private set; }

        /// <summary>The schema each segment the path captures is held to, by the name it is captured under.</summary>
        /// <remarks>
        /// Internal for the reason <see cref="Body"/> is: the reader's schema has no read only form.
        /// </remarks>
        internal IReadOnlyDictionary<string, OpenApiSchema> Captures { get; private set; }

        /// <summary>
        /// Whether every segment a matched path captured is one its parameter allows.
        /// </summary>
        /// <remarks>
        /// **A segment the schema refuses is a path the document does not declare.** Its lengths
        /// were stated and nothing held a request to them: a uuid of three characters, or a field
        /// name longer than any a body may create, matched its route and was left for a lookup to
        /// answer, and a document declaring a parameter of 32 characters made a promise the plugin
        /// did not keep.
        /// </remarks>
        internal bool Admits(IReadOnlyDictionary<string, string> captured)
        {
            foreach (var pair in Captures)
            {
                string value;
                if (captured == null || !captured.TryGetValue(pair.Key, out value) || !BodyCheck.Fits(pair.Value, value))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// False only for the two routes an invitee may reach before it has a certificate. Default
        /// deny: an operation that does not declare otherwise needs a certificate.
        /// </summary>
        public bool NeedsIdentity { get; private set; }

        /// <summary>
        /// The verb for what this operation does to the database, which the access control layer
        /// asks a grant about. Declared in the document so that the document stays the single
        /// account of what this API permits, and never absent, because an operation that declares
        /// no verb stops the plugin loading.
        /// </summary>
        public AclVerb Verb { get; private set; }

        /// <summary>
        /// The part of an entry this operation reaches. `Fields` unless the operation declares
        /// otherwise, which is the same default deny as everything else in here: an operation that
        /// opens an attachment has to declare it, and without that declaration it reaches no
        /// further than the fields.
        /// </summary>
        public AclReach Reach { get; private set; }

        /// <summary>The schema a body is checked against, or null when the operation takes none.</summary>
        /// <remarks>
        /// **Internal, because it is the one part of this that cannot be made read only.** The
        /// routing table is shared by every connection, which is why its operations are wrapped
        /// before anybody is handed them, and `OpenApiSchema` is the reader's own object, with a
        /// setter on every facet and no read only form. So nothing outside the assembly is given
        /// it, and nothing inside it writes to it.
        /// </remarks>
        internal OpenApiSchema Body { get; private set; }

        /// <summary>
        /// The members of the body that the schema declares a map under, and the only names a
        /// body of this operation is read with a map under.
        /// </summary>
        /// <remarks>
        /// **Read off the schema, so that a map is allowed exactly where the document declares a
        /// map.** `BodyCheck.Supports` has kept every member of `type: object` to a map before this
        /// is made, and the router hands these names to `JsonBody`, which refuses an object under
        /// any other name before a schema is asked about it. The router also refuses to load a
        /// document in which an operation declares a map its handler does not name,
        /// `VaultHandlers.Maps`. Empty for every operation whose body is flat, which reads its body
        /// as the flat reader always did.
        /// </remarks>
        internal IReadOnlyCollection<string> Maps { get; private set; }

        /// <summary>
        /// The query parameters this operation declares, which today is `includeExpired` on the
        /// two entry listings and on the heads beside them.
        /// </summary>
        /// <remarks>
        /// Read off the document rather than assumed empty, because `API.md` §407 expects filtering
        /// and paging to arrive here as query parameters on the list routes, and one filter has.
        /// The router refuses a name that is not in this list: the transport parses a query and
        /// nothing consulted the answer, so a request scoping itself with one got the whole
        /// collection back and was told nothing. The handler reads the value of a declared name,
        /// since the router holds a value to nothing.
        ///
        /// **Read only, as the operations around it are.** This is read on every connection, and a
        /// set handed out as `ISet` needed no cast to be written to: anything holding the document
        /// could change what every later request was refused for.
        /// </remarks>
        public IReadOnlyCollection<string> Query { get; private set; }

        /// <summary>Whether a query parameter of this name is one the operation declares.</summary>
        public bool DeclaresQuery(string name)
        {
            return name != null && _query.Contains(name);
        }

        /// <summary>
        /// Whether the operation declares `If-Match`, which is every operation whose target has an
        /// `ETag`: one group, one entry, and an entry's fields and attachments.
        /// </summary>
        /// <remarks>
        /// **Read off the document, so that the document decides which requests a condition can
        /// stop.** The router hands the condition on only for these, and a handler only ever asks
        /// it of the node it answers about. Anywhere else the header is not read, which is what an
        /// operation whose target has no tag can do with one: a listing answers about a collection,
        /// and a collection here has nothing to match.
        /// </remarks>
        public bool TakesIfMatch { get; private set; }
    }

    /// <summary>
    /// The routing table, read from the document that ships inside the plugin.
    /// </summary>
    /// <remarks>
    /// **The document is the routing table rather than a description of one.** It is an embedded
    /// resource, so it cannot be edited apart from the assembly that serves it, and it is read once
    /// at startup: a document that will not parse, or that declares something the body checker
    /// cannot enforce, stops the plugin loading. A path it does not declare has nowhere to go,
    /// which is what makes routing default deny by construction rather than by remembering.
    ///
    /// `Microsoft.OpenApi` reads it. That is a real dependency and it was measured before it was
    /// taken: three assemblies, and it works on .NET Framework 4.8, which was the doubt.
    ///
    /// **It is YAML because one of those three assemblies is a YAML reader.** `SharpYaml` arrives
    /// with `Microsoft.OpenApi.Readers` whether anything reads YAML or not, so writing the document
    /// in JSON would have shipped it unused and spent the readability for nothing. YAML brings
    /// block scalars: the reasons in here are paragraphs, and in JSON they were one long line each
    /// with the newlines escaped.
    /// </remarks>
    public sealed class SpecDocument
    {
        /// <summary>Marks the routes an invitee reaches before it has a certificate.</summary>
        public const string UnauthenticatedExtension = "x-kpg-unauthenticated";

        /// <summary>
        /// Names what an operation does to the database, which every operation declares.
        /// </summary>
        public const string VerbExtension = "x-kpg-verb";

        /// <summary>Marks an operation that reaches the attachments inside an entry.</summary>
        public const string AttachmentsExtension = "x-kpg-attachments";

        /// <summary>The prefix of every extension this document gives a meaning to.</summary>
        private const string ExtensionPrefix = "x-kpg-";

        /// <summary>Every extension this document reads, each on an operation alone.</summary>
        private static readonly string[] Extensions =
        {
            UnauthenticatedExtension, VerbExtension, AttachmentsExtension,
        };

        /// <summary>The only body this API speaks.</summary>
        public const string MediaType = "application/json";

        /// <summary>
        /// The status the router answers for a body sent under any other media type.
        /// </summary>
        public const string UnsupportedMediaTypeStatus = "415";

        /// <summary>The status answered for a change that was made and not saved.</summary>
        public const string NotSavedStatus = "500";

        /// <summary>The header a request names the tag it expects in, RFC 9110 section 13.1.1.</summary>
        public const string IfMatchHeader = "If-Match";

        /// <summary>The status answered for a request whose `If-Match` does not hold.</summary>
        public const string PreconditionFailedStatus = "412";

        private const string ResourceName = "KeePassGate.Spec.openapi.yaml";

        private readonly IReadOnlyList<SpecOperation> _operations;

        private SpecDocument(List<SpecOperation> operations, string title)
        {
            // Wrapped rather than kept as the list it was built from. This is read on every
            // connection, and `IReadOnlyList` only promises a caller will not write to it.
            _operations = new ReadOnlyCollection<SpecOperation>(operations);
            Title = title;
        }

        public string Title { get; private set; }

        public IReadOnlyList<SpecOperation> Operations
        {
            get { return _operations; }
        }

        /// <summary>The document this build ships.</summary>
        public static SpecDocument Embedded()
        {
            var assembly = typeof(SpecDocument).Assembly;
            using (var stream = assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException(
                        "This build carries no " + ResourceName + ", so it has no routing table.");
                }

                using (var reader = new StreamReader(stream))
                {
                    return Parse(reader.ReadToEnd());
                }
            }
        }

        /// <summary>
        /// Reads a document, or refuses it. Everything that could be wrong with one is wrong here,
        /// at startup, rather than later on a connection.
        /// </summary>
        public static SpecDocument Parse(string text)
        {
            OpenApiDocument document;
            OpenApiDiagnostic diagnostic;

            try
            {
                document = new OpenApiStringReader().Read(text, out diagnostic);
            }
            catch (Exception error) when (Expected.OfDocument(error))
            {
                throw new InvalidOperationException("The routing table does not parse: " + error.Message, error);
            }

            // The document itself is null for some of what the reader reports, so it is asked
            // about on its own rather than left to the order of the tests after it.
            if (document == null || diagnostic.Errors.Count > 0 || document.Paths == null)
            {
                throw new InvalidOperationException(
                    "The routing table does not parse: " +
                    (diagnostic.Errors.Count > 0 ? diagnostic.Errors[0].Message : "it declares no paths"));
            }

            if (diagnostic.SpecificationVersion != OpenApiSpecVersion.OpenApi3_0)
            {
                // Asserted rather than inferred from what survived the read. A Swagger 2.0
                // document reads without complaint and means something else by half of this,
                // and this reader up-converts enough of it that the difference is not
                // otherwise visible from here.
                throw new InvalidOperationException(
                    "The routing table is not OpenAPI 3: it reads as " +
                    diagnostic.SpecificationVersion + ".");
            }

            var operations = new List<SpecOperation>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var templates = new List<PathTemplate>();

            foreach (var path in document.Paths)
            {
                PathTemplate template;
                try
                {
                    template = PathTemplate.Parse(path.Key);
                }
                catch (ArgumentException error)
                {
                    // Inside the same sentence as every other refusal here. `Parse` promises
                    // one exception carrying one account of what is wrong with the document,
                    // and a template that will not parse is exactly that.
                    throw new InvalidOperationException(
                        "The routing table does not parse: " + error.Message, error);
                }

                foreach (var earlier in templates)
                {
                    if (earlier.Overlaps(template))
                    {
                        // The same argument the duplicate operationId refusal makes below:
                        // one of them would be unreachable, and which one would depend on
                        // the order the document happened to be in. Matching stops at the
                        // first template that fits, so `/entries/search` declared after
                        // `/entries/{uuid}` is a route nothing can reach, and nothing reports it.
                        throw new InvalidOperationException(
                            path.Key + " and " + earlier +
                            " can both match one request, so one of them is unreachable.");
                    }
                }

                templates.Add(template);

                var onThePath = Ours(path.Value.Extensions);
                if (onThePath != null)
                {
                    // Nothing reads an extension on a path item, the three this document knows
                    // included, so even a well spelled extension meant for every operation under it
                    // would be read as absent, and absent is the permissive answer for the
                    // attachment switch.
                    throw new InvalidOperationException(
                        path.Key + " declares " + onThePath + " on the path rather than on an operation," +
                        " and an extension is read only where an operation declares it.");
                }

                foreach (var pair in path.Value.Operations)
                {
                    var operation = pair.Value;
                    if (string.IsNullOrEmpty(operation.OperationId))
                    {
                        throw new InvalidOperationException(
                            "An operation on " + path.Key + " has no operationId, so nothing can bind to it.");
                    }

                    if (!seen.Add(operation.OperationId))
                    {
                        // Two operations with one name would mean one of them unreachable, and
                        // which one would depend on the order the document happened to be in.
                        throw new InvalidOperationException(
                            "The routing table declares " + operation.OperationId + " twice.");
                    }

                    var method = pair.Key.ToString().ToUpperInvariant();

                    var written = Extension(operation.Extensions, VerbExtension);
                    if (written == null)
                    {
                        // The whole of what makes authorization something a route cannot be added
                        // without: not declaring a verb is not a permissive default, it is a plugin
                        // that does not load.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares no " + VerbExtension +
                            ", so nothing knows what it does to the database.");
                    }

                    var verb = AclVerbs.Read(written);
                    if (verb == null)
                    {
                        throw new InvalidOperationException(
                            operation.OperationId + " declares a " + VerbExtension +
                            " nobody recognizes: " + written);
                    }

                    if (AclVerbs.IsScope(verb.Value))
                    {
                        // No operation does attachments. One reads or replaces or removes, and
                        // whether the thing it reaches is an attachment is the other extension.
                        // Only one of the two scopes has an extension, so only one of them can
                        // be pointed at: `protected` is asked about by the handler on the way
                        // out, and there is nothing to declare here in its place.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + written + " as its " +
                            VerbExtension + ", which says how far a rule reaches rather than what " +
                            "an operation does." +
                            (verb.Value == AclVerb.Attachments ? " Use " + AttachmentsExtension + "." : string.Empty));
                    }

                    var reach = IsTrue(operation.Extensions, AttachmentsExtension, operation.OperationId)
                        ? AclReach.Attachments
                        : AclReach.Fields;

                    if (reach == AclReach.Attachments && verb.Value == AclVerb.Any)
                    {
                        // An operation asking about every verb is answered with both switches
                        // already, for each profile, so the switch would be a second answer to a
                        // question the first one settles, and one the router would never ask.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + AttachmentsExtension +
                            " with a verb of " + written + ", which already answers for both switches.");
                    }

                    if (reach == AclReach.Attachments && !AclVerbs.IsGrantable(verb.Value))
                    {
                        // An operation that touches no data cannot reach into an entry, and the
                        // author of an operation declaring both meant something this cannot
                        // express.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + AttachmentsExtension +
                            " with a verb of " + written + ", which touches no data at all.");
                    }

                    if (AclVerbs.IsGoverned(verb.Value)
                        && IsTrue(operation.Extensions, UnauthenticatedExtension, operation.OperationId))
                    {
                        // The same kind of disagreement. A grant is resolved from the profiles an
                        // admission record carries, and a caller with no certificate has no record,
                        // so this would publish a route as reachable without a certificate that no
                        // caller without one could ever be allowed. `any` as much as any verb: it
                        // is answered from the same profiles.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + UnauthenticatedExtension +
                            " with a verb of " + written + ", which only a caller with a certificate" +
                            " can be granted.");
                    }

                    var unknown = Ours(operation.Extensions, Extensions);
                    if (unknown != null)
                    {
                        // The three above are read by name, so a key that is none of them was
                        // read as absent: `x-kpg-attachment: true` loaded as an operation reaching
                        // no further than the fields, and a rule granting `read` without `A` was
                        // handed the attachment it was written to keep back. Refused for the reason
                        // a schema keyword nothing enforces is.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + unknown + ", which is no extension" +
                            " this document reads, so it would be read as absent whatever it was meant for." +
                            " The extensions it reads are " + string.Join(", ", Extensions) + ".");
                    }

                    OpenApiSchema body = null;

                    if (operation.RequestBody != null)
                    {
                        OpenApiMediaType content;
                        if (!operation.RequestBody.Content.TryGetValue(MediaType, out content))
                        {
                            throw new InvalidOperationException(
                                operation.OperationId + " declares a body that is not " + MediaType + ".");
                        }

                        if (operation.RequestBody.Content.Count != 1)
                        {
                            // The router answers any other type with a refusal it decides from
                            // `MediaType` rather than from what an operation declares, so a second
                            // type here is a body the document offers and the router turns away,
                            // under a schema nothing would ever have checked.
                            var other = operation.RequestBody.Content.Keys
                                .First(type => !string.Equals(type, MediaType, StringComparison.Ordinal));
                            throw new InvalidOperationException(
                                operation.OperationId + " declares a body under " + other + " beside " + MediaType +
                                ", which the router answers " + UnsupportedMediaTypeStatus + ".");
                        }

                        var unsupported = BodyCheck.Supports(content.Schema);
                        if (unsupported != null)
                        {
                            // A schema nobody can enforce would be a body nobody checks, so the
                            // plugin does not load rather than serving one.
                            throw new InvalidOperationException(
                                "The routing table declares a body this cannot check: " + unsupported);
                        }

                        if (!operation.RequestBody.Required)
                        {
                            // This wire has no optional bodies. Silence here would leave the
                            // schema's own `required` enforcing nothing, which is the only
                            // default in this document that would point at allow.
                            throw new InvalidOperationException(
                                operation.OperationId +
                                " declares a body and does not require it.");
                        }

                        if (!Answers(operation, UnsupportedMediaTypeStatus))
                        {
                            // The router refuses a body sent under any other media type, and it
                            // decides that from `MediaType` rather than from anything an
                            // operation declares. An operation declaring a body and not declaring
                            // that refusal is therefore a document that has stopped being the
                            // whole account of what this API answers, which is the one thing the
                            // document is for.
                            throw new InvalidOperationException(
                                operation.OperationId + " declares a body and no " +
                                UnsupportedMediaTypeStatus + ", so the document does not say what" +
                                " a body sent under another media type is answered with.");
                        }

                        body = content.Schema;
                    }
                    else if (TakesABody(method))
                    {
                        // The other direction, and the one that matters: a method that carries
                        // a body, declared with none, is a body nothing checks. The startup
                        // assertion holds the document and the handlers to each other; without this
                        // it would miss a `requestBody` block somebody forgot or mis-indented on a
                        // route that writes to the database.
                        throw new InvalidOperationException(
                            operation.OperationId + " is a " + method +
                            " and declares no requestBody, so nothing would check one.");
                    }

                    if (AclVerbs.Changes(verb.Value) && !Answers(operation, NotSavedStatus))
                    {
                        // Every one of these goes through `VaultHandlers.Answer`, which answers
                        // `500 not saved` for a change that was made in the database KeePass is
                        // holding and did not reach the disk. A route that changes something and
                        // does not declare that answer is a client generated from this document
                        // treating the one outcome it must not retry as an unknown.
                        throw new InvalidOperationException(
                            operation.OperationId + " changes the database and declares no " +
                            NotSavedStatus + ", so the document does not say what a change that" +
                            " was not saved is answered with.");
                    }

                    var captures = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);

                    foreach (var name in template.Parameters)
                    {
                        var declared = Declared(path.Value.Parameters, operation.Parameters, name);
                        if (declared == null)
                        {
                            // The document defines what this API is, so a route whose parameter it
                            // never declares is a route it does not describe. Checked here because
                            // a client is generated from this and would have no way to know the
                            // segment is a value.
                            throw new InvalidOperationException(
                                path.Key + " captures " + name + " and " +
                                operation.OperationId +
                                " declares no path parameter for it.");
                        }

                        var unsupported = Unkept(declared) ?? BodyCheck.SupportsParameter(declared.Schema);
                        if (unsupported != null)
                        {
                            // Refused for the same reason as a body schema that cannot be
                            // enforced: a constraint the document states and nothing checks.
                            throw new InvalidOperationException(
                                operation.OperationId + " declares a path parameter " + name +
                                " this cannot check: " + unsupported);
                        }

                        captures[name] = declared.Schema;
                    }

                    var cookie = Located(path.Value.Parameters, operation.Parameters, ParameterLocation.Cookie)
                        .FirstOrDefault();
                    if (cookie != null)
                    {
                        // Refused for the reason `TakesIfMatch` refuses any other header. This is
                        // the one location nothing reads at all: a cookie declared required, or
                        // held to a pattern, loaded and nothing enforced it.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares a cookie parameter " + cookie.Name +
                            ", and nothing reads a cookie, so what it declares would be kept by nobody.");
                    }

                    var takesIfMatch = TakesIfMatch(path.Value.Parameters, operation.Parameters, operation.OperationId);
                    if (takesIfMatch && !Answers(operation, PreconditionFailedStatus))
                    {
                        // `412` answers a condition that does not hold. A client is generated from
                        // this document, and a document declaring the header without that answer
                        // leaves out what its own condition does.
                        throw new InvalidOperationException(
                            operation.OperationId + " declares " + IfMatchHeader + " and no " +
                            PreconditionFailedStatus + ", so the document does not say what a" +
                            " condition that does not hold is answered with.");
                    }

                    operations.Add(new SpecOperation(
                        operation.OperationId,
                        method,
                        template,
                        captures,
                        !IsTrue(operation.Extensions, UnauthenticatedExtension, operation.OperationId),
                        verb.Value,
                        reach,
                        body,
                        QueryNames(path.Value.Parameters, operation.Parameters),
                        takesIfMatch));
                }
            }

            if (operations.Count == 0)
            {
                throw new InvalidOperationException("The routing table declares no operations.");
            }

            // Built before it is checked, because what makes two declarations a pair is a
            // question about the whole document and is answered in one place.
            var parsed = new SpecDocument(
                operations,
                document.Info == null ? string.Empty : document.Info.Title);

            parsed.AssertPaired();
            return parsed;
        }

        /// <summary>The other half of a `get` and `head` pair, or null if there is none.</summary>
        /// <remarks>
        /// The one place that decides which two declarations are a pair, so everything holding the
        /// two to each other is asking the same question, this document's own refusals and the
        /// router's alike. Anything else answers null, and so does a `head` on a path with no `get`:
        /// what this document requires is that a `get` has a `head`, not the reverse.
        /// </remarks>
        public SpecOperation Twin(SpecOperation operation)
        {
            if (operation == null)
            {
                return null;
            }

            string wanted;
            if (string.Equals(operation.Method, "GET", StringComparison.Ordinal))
            {
                wanted = "HEAD";
            }
            else if (string.Equals(operation.Method, "HEAD", StringComparison.Ordinal))
            {
                wanted = "GET";
            }
            else
            {
                return null;
            }

            foreach (var candidate in Operations)
            {
                if (string.Equals(candidate.Method, wanted, StringComparison.Ordinal) &&
                    string.Equals(candidate.Path.Text, operation.Path.Text, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>Holds every `get` to the `head` that answers for it.</summary>
        /// <remarks>
        /// RFC 9110 section 9.3.2: a `head` is identical to its `get` except that no content is
        /// sent. They share a handler, so they cannot disagree about whether something is there.
        /// They are still two declarations, and authorization is keyed on what each one declares.
        /// A `head` carrying a different verb would answer whether a node exists to a caller its
        /// `get` would have refused, which is an oracle rather than a route.
        ///
        /// Missing is refused too. A `get` with no `head` is a route this server answers `405` on
        /// for a method RFC 9110 section 9.1 expects of it, and leaving that to whoever remembers
        /// is the permissive default this design does not have anywhere else.
        /// </remarks>
        private void AssertPaired()
        {
            foreach (var operation in Operations)
            {
                if (!string.Equals(operation.Method, "GET", StringComparison.Ordinal))
                {
                    continue;
                }

                var head = Twin(operation);
                if (head == null)
                {
                    throw new InvalidOperationException(
                        operation.Path.Text +
                        " declares a get and no head, so a HEAD there would be refused.");
                }

                if (head.Verb != operation.Verb)
                {
                    throw new InvalidOperationException(
                        head.OperationId + " declares " + head.Verb + " and " +
                        operation.OperationId + " declares " + operation.Verb +
                        ", so the head would be governed differently from its own get.");
                }

                // The verb decides what a rule must grant; this decides whether anything is
                // asked for at all, and it is the more dangerous of the two to get wrong. A
                // head needing no certificate beside a get that needs one is not a laxer
                // route, it is the get's own handler reachable by a stranger. They share
                // one, and `SpecRouter` reads this off whichever of the pair was matched.
                // It also makes the whole path public, since a path is public if any
                // operation on it is, so every unpaired caller stops getting the uniform
                // refusal there.
                if (head.NeedsIdentity != operation.NeedsIdentity)
                {
                    throw new InvalidOperationException(
                        head.OperationId + " and " + operation.OperationId +
                        " disagree about needing a certificate, so the head would be reachable" +
                        " by a caller its own get would refuse.");
                }

                // Not a way in, because a body a caller cannot send is a body the check
                // refuses. It is here because the pair is meant to be one request with the
                // content left off. A head demanding a body is a route that answers nothing
                // to anybody, which is worth failing to load rather than serving.
                if ((head.Body == null) != (operation.Body == null))
                {
                    throw new InvalidOperationException(
                        head.OperationId + " and " + operation.OperationId +
                        " disagree about carrying a body, so they are not one request with" +
                        " the content left off.");
                }

                // And the same body where both carry a body, for the same reason: a schema is what
                // decides whether either of them serves the request at all.
                if (head.Body != null && !BodyCheck.Agree(head.Body, operation.Body))
                {
                    throw new InvalidOperationException(
                        head.OperationId + " and " + operation.OperationId +
                        " disagree about the body they take, so they are not one request with" +
                        " the content left off.");
                }

                // The lengths a captured segment is held to decide whether the path exists, before
                // a method is looked at. A head allowing a segment its get does not was a route
                // there for HEAD alone: a GET for it skipped the get, found the head, and was
                // answered `405` naming HEAD, while a HEAD ran the shared handler.
                foreach (var capture in operation.Captures)
                {
                    OpenApiSchema held;
                    if (!head.Captures.TryGetValue(capture.Key, out held) || !BodyCheck.Agree(held, capture.Value))
                    {
                        throw new InvalidOperationException(
                            head.OperationId + " and " + operation.OperationId + " hold " + capture.Key +
                            " to different schemas, so the head would answer on a path its own get" +
                            " does not declare.");
                    }
                }

                // The switch is not a verb, so it is asked about separately here as it is
                // everywhere else. A head reaching an attachment its own get does not would
                // answer whether that attachment is there to a caller holding no `A`.
                if (head.Reach != operation.Reach)
                {
                    throw new InvalidOperationException(
                        head.OperationId + " reaches " + head.Reach + " and " +
                        operation.OperationId + " reaches " + operation.Reach +
                        ", so the head would be scoped differently from its own get.");
                }

                // The query is part of the request the pair is one of. A name one of them
                // declares and the other does not is a target the router serves at one method and
                // refuses as undeclared at the other, so a head would report that nothing is there
                // where its own get answers.
                if (!new HashSet<string>(head.Query, StringComparer.Ordinal).SetEquals(operation.Query))
                {
                    throw new InvalidOperationException(
                        head.OperationId + " and " + operation.OperationId +
                        " disagree about the query parameters they take, so they are not one" +
                        " request with the content left off.");
                }

                // A condition is part of what is asked, so a head that ignored a condition its get
                // honors would report the node as there and unchanged where the get answers `412`.
                if (head.TakesIfMatch != operation.TakesIfMatch)
                {
                    throw new InvalidOperationException(
                        head.OperationId + " and " + operation.OperationId +
                        " disagree about taking " + IfMatchHeader + ", so they are not one" +
                        " request with the content left off.");
                }
            }
        }

        /// <summary>Every query parameter either list declares.</summary>
        /// <remarks>
        /// Both lists, for the reason `Declared` reads both: OpenAPI puts a parameter on the path
        /// item, where every operation under it inherits one, or on the operation itself.
        /// </remarks>
        private static ISet<string> QueryNames(
            IList<OpenApiParameter> onThePath, IList<OpenApiParameter> onTheOperation)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);

            foreach (var parameter in Located(onThePath, onTheOperation, ParameterLocation.Query))
            {
                var unsupported = Unkept(parameter) ?? BodyCheck.SupportsQuery(parameter.Schema);
                if (unsupported != null)
                {
                    // The router asks whether a name is declared and never looks at its
                    // value, so nothing would enforce what this declares about the value.
                    throw new InvalidOperationException(
                        "The routing table declares a query parameter " + parameter.Name +
                        " this cannot check: " + unsupported);
                }

                names.Add(parameter.Name);
            }

            return names;
        }

        /// <summary>
        /// Whether either list declares `If-Match`, refusing any other header parameter and any
        /// `If-Match` declared as something the router does not do with it.
        /// </summary>
        /// <remarks>
        /// **`If-Match` is the one header parameter the document declares.** The router reads one
        /// other header, `Content-Type`, and that one is declared as the media type of a body
        /// rather than as a parameter; the transport reads its own. Any other header parameter
        /// would be a promise nothing keeps, which is what refusing an unenforced schema keyword
        /// is about too.
        ///
        /// **And it is declared as the router treats it**: not required, since a request without
        /// one is served unconditionally, and a bare string, since its value is read by
        /// `VaultPrecondition` rather than checked against a schema. A document declaring it
        /// `required` would have every client generated from it expect a refusal for a request
        /// without the header, while the router serves such a request.
        /// </remarks>
        private static bool TakesIfMatch(
            IList<OpenApiParameter> onThePath, IList<OpenApiParameter> onTheOperation, string operationId)
        {
            var takes = false;

            foreach (var parameter in Located(onThePath, onTheOperation, ParameterLocation.Header))
            {
                if (!string.Equals(parameter.Name, IfMatchHeader, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        operationId + " declares a header parameter " + parameter.Name +
                        ", and " + IfMatchHeader + " is the only one the document may declare.");
                }

                var unkept = Unkept(parameter);
                if (unkept != null)
                {
                    throw new InvalidOperationException(
                        operationId + " declares " + IfMatchHeader + " as the router does not read it: " +
                        unkept);
                }

                var unsupported = BodyCheck.SupportsQuery(parameter.Schema);
                if (unsupported != null)
                {
                    throw new InvalidOperationException(
                        operationId + " declares " + IfMatchHeader + " with a schema this does not" +
                        " check: " + unsupported);
                }

                takes = true;
            }

            return takes;
        }

        /// <summary>
        /// The promise a parameter makes in its own fields, beside its schema, that the router does
        /// not keep, or null when there is none.
        /// </summary>
        /// <remarks>
        /// **A parameter's own fields are promises as much as its schema's keywords are.**
        /// `required` on a query parameter or on `If-Match` promises that a request without it is
        /// refused, and the router serves such a request; `style` and `explode` describe how a
        /// value is spelled on the wire, and `allowReserved` and `allowEmptyValue` what it may
        /// hold, and the router reads a path segment, one `name=value` pair or a header line as it
        /// arrives and holds it to none of them. So each is left as OpenAPI has it where the
        /// parameter sits, which is what the reader hands back for a parameter that declares none
        /// of them. A path parameter is required, and the reader refuses a path parameter that is
        /// not, so such a document never gets this far.
        /// </remarks>
        private static string Unkept(OpenApiParameter parameter)
        {
            if (parameter.In != ParameterLocation.Path && parameter.Required)
            {
                return "it is required, and a request without it is served";
            }

            // Form and exploded for a query parameter, as `name=value`; simple and not exploded
            // for a path segment and a header line, which are the value as it arrives.
            var form = parameter.In == ParameterLocation.Query;
            if (parameter.Style != (form ? ParameterStyle.Form : ParameterStyle.Simple) || parameter.Explode != form)
            {
                return "it is spelled " + parameter.Style + (parameter.Explode ? ", exploded" : string.Empty) +
                       ", and the router reads it " + (form ? "as Form, exploded" : "as Simple") +
                       ", as OpenAPI has it there";
            }

            if (parameter.AllowReserved)
            {
                return "it allows reserved characters unencoded, and the router decodes the value";
            }

            if (parameter.AllowEmptyValue)
            {
                return "it allows an empty value, and the router decides nothing about the value";
            }

            return null;
        }

        /// <summary>Every parameter either list declares in this location, the path's first.</summary>
        /// <remarks>
        /// One walk for every question about the two lists, so that how they combine cannot come
        /// to differ between a query name and a header.
        /// </remarks>
        private static IEnumerable<OpenApiParameter> Located(
            IList<OpenApiParameter> onThePath, IList<OpenApiParameter> onTheOperation, ParameterLocation location)
        {
            foreach (var parameters in new[] { onThePath, onTheOperation })
            {
                if (parameters == null)
                {
                    continue;
                }

                foreach (var parameter in parameters.Where(parameter => parameter.In == location))
                {
                    yield return parameter;
                }
            }
        }

        /// <summary>The path parameter either list declares under this name, or null.</summary>
        /// <remarks>
        /// Both lists, because OpenAPI allows a path parameter on the path item, where every
        /// operation under it inherits one, or on the operation itself. The operation's own comes
        /// first, because OpenAPI lets it override the one it would have inherited.
        /// </remarks>
        private static OpenApiParameter Declared(
            IList<OpenApiParameter> onThePath, IList<OpenApiParameter> onTheOperation, string name)
        {
            return Declared(onTheOperation, name) ?? Declared(onThePath, name);
        }

        private static OpenApiParameter Declared(IList<OpenApiParameter> parameters, string name)
        {
            if (parameters == null)
            {
                return null;
            }

            foreach (var parameter in parameters)
            {
                if (parameter.In == ParameterLocation.Path
                    && string.Equals(parameter.Name, name, StringComparison.Ordinal))
                {
                    return parameter;
                }
            }

            return null;
        }

        /// <summary>Whether the operation declares an answer under this status.</summary>
        private static bool Answers(OpenApiOperation operation, string status)
        {
            return operation.Responses != null && operation.Responses.ContainsKey(status);
        }

        /// <summary>The methods that carry a body, which is what the reader means by one too.</summary>
        private static bool TakesABody(string method)
        {
            return string.Equals(method, "POST", StringComparison.Ordinal)
                   || string.Equals(method, "PUT", StringComparison.Ordinal)
                   || string.Equals(method, "PATCH", StringComparison.Ordinal);
        }

        /// <summary>Whether this operation declares the switch, refusing anything that is not one.</summary>
        /// <remarks>
        /// **Absent is false and unreadable is a plugin that does not load**, which are two
        /// different answers and were one. A value the reader hands back as anything but a
        /// boolean is a line somebody wrote and meant something by: `x-kpg-attachments: "true"`
        /// is a string, reads as false, and lowers what a rule has to grant to reach an
        /// attachment. Silence is the only thing that may be taken as no.
        /// </remarks>
        private static bool IsTrue(IDictionary<string, Microsoft.OpenApi.Interfaces.IOpenApiExtension> extensions,
            string name, string operationId)
        {
            Microsoft.OpenApi.Interfaces.IOpenApiExtension value;
            if (extensions == null || !extensions.TryGetValue(name, out value))
            {
                return false;
            }

            var boolean = value as Microsoft.OpenApi.Any.OpenApiBoolean;
            if (boolean == null)
            {
                throw new InvalidOperationException(
                    operationId + " declares " + name +
                    " as something that is not true or false, and a switch that will not read is" +
                    " a switch this would have to guess at. Only leaving it out means no.");
            }

            return boolean.Value;
        }

        /// <summary>
        /// The first key here in this document's namespace that is none of these, or null when
        /// there is none.
        /// </summary>
        /// <remarks>
        /// The namespace is compared without case, so `x-KPG-attachments` is a key of ours and is
        /// refused, while each key it may hold is compared exactly: a spelling of a switch that
        /// is not the switch is the misspelling this exists to catch. An extension outside the
        /// namespace is somebody else's to give a meaning to, and is left alone.
        /// </remarks>
        private static string Ours(IDictionary<string, Microsoft.OpenApi.Interfaces.IOpenApiExtension> extensions,
            params string[] read)
        {
            if (extensions == null)
            {
                return null;
            }

            foreach (var key in extensions.Keys)
            {
                if (key.StartsWith(ExtensionPrefix, StringComparison.OrdinalIgnoreCase) && Array.IndexOf(read, key) < 0)
                {
                    return key;
                }
            }

            return null;
        }

        private static string Extension(IDictionary<string, Microsoft.OpenApi.Interfaces.IOpenApiExtension> extensions,
            string name)
        {
            Microsoft.OpenApi.Interfaces.IOpenApiExtension value;
            if (extensions == null || !extensions.TryGetValue(name, out value))
            {
                return null;
            }

            var text = value as Microsoft.OpenApi.Any.OpenApiString;
            return text == null ? null : text.Value;
        }
    }
}
