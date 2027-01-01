using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using KeePassGate.Acl;
using KeePassGate.Diagnostics;
using KeePassGate.Spec;
using KeePassGate.Transport;
using KeePassGate.Vault;
using Microsoft.OpenApi.Models;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// Serves every route that touches the database, once the router has authorized it.
    /// </summary>
    /// <remarks>
    /// **A handler never asks whether it may.** By the time one of these runs, the router has taken
    /// the node it named, intersected the admission record with the rules, and kept the decision to
    /// write down. A handler does the thing and reports what happened, which is why these are
    /// short.
    ///
    /// **A read runs inside the hold it was decided in.** The router holds KeePass's thread around
    /// the decision and the handler both, so what a handler here looks up is the database the
    /// router asked the rules about: the node is the node the router found, and a tag and the
    /// content it is served with are of one moment whichever is taken first. A read's handler
    /// therefore looks each thing up once and takes no hold of its own. The one thing it can still
    /// find missing is a name inside the node: a field or an attachment the entry does not hold.
    /// Anything else missing is a hold that did not last, and the router answers that `503 busy`
    /// whatever was made of it here.
    ///
    /// **A read of an entry leaves the hold with the caller's view and makes its answer after
    /// it**, <see cref="Later"/>. The view keeps the objects the entry's values were held in
    /// when it was taken, so the values, the tag and the answer made from them afterwards are
    /// still of that one moment, and none of that work, which grows with the entry, is done on
    /// KeePass's thread. Everything that reads the database stays inside:
    /// finding the entry, the rules, and the line for a value withheld. A name in the entry is
    /// looked for after the hold, in the view, since the view's strings are made of a copy of
    /// the entry's own list when they are first asked for. A listing leaves the hold the same
    /// way, with which groups or entries its caller is shown decided, and is written after it.
    ///
    /// **A change is decided again where it is made**, and still not by its handler. The router
    /// answered before the change waited for its turn on KeePass's thread, so the handler of a
    /// change looks nothing up and decides nothing: it hands the vault the router's question and
    /// its own, `Asking`, and the vault asks them of the node it finds inside that turn.
    ///
    /// **The one exception is a listing**, and it is not an exception to the rule so much as a
    /// consequence of it. A list is a question about a collection, so the router authorizes the
    /// group it is anchored at and the handler leaves out what the rules do not allow. An entry
    /// omitted is not a refusal and does not get its own audit line: it is the normal case, and a
    /// line per invisible entry would bury the decisions worth reading.
    ///
    /// **Absent and refused answer the same 404** for the node an operation is about, which the
    /// router decides, and these use the same words for the node wherever they find it missing.
    /// A node that has gone by the time a change's turn comes is absent too, and a change the
    /// rules refuse inside its turn answers as that node does. A database that locked while the
    /// change waited is not absent, and `Answer` is where the two part.
    ///
    /// **A part the entry does not carry is a 404 of its own word**, `no field` or
    /// `no attachment`, `openapi.yaml` §515, on the routes naming a part, once the caller has
    /// reached the entry: a string the plugin keeps for itself and a protected value the caller
    /// may not set or take away are answered as that absence too, whether or not the entry
    /// holds the string. A caller reaching the entry learns nothing by it that the entry's own
    /// routes do not show it already.
    ///
    /// Inside an answer they are told apart on purpose. A route that is allowed and a value that is
    /// not gives `null` beside a `protected` member that names the values that could have been
    /// withheld, because the caller reached the node and only the value was refused.
    /// </remarks>
    public static class VaultHandlers
    {
        /// <summary>The status a create answers with.</summary>
        public const int Created = 201;

        /// <summary>
        /// The members a handler here reads a map under, by the operation it answers, which are
        /// the only maps those operations may declare.
        /// </summary>
        /// <remarks>
        /// **The router holds the document to this as the plugin loads**, so a map an operation
        /// declares and its handler does not name stops the plugin loading rather than reaching a
        /// handler that reads its body flat. An operation that is not here reads no map.
        /// </remarks>
        internal static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> Maps =
            new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
            {
                { GateOperations.CreateEntry, new[] { FieldsMember } },
            };

        /// <summary>
        /// The member an entry's expiry travels under: answered by a read, and taken by a create
        /// and an update beside KeePass's five strings.
        /// </summary>
        private const string ExpiresMember = "expires";

        /// <summary>
        /// The value of a create's `expires` that asks for KeePass's own expiry for new entries.
        /// </summary>
        private const string AutoExpiry = "auto";

        /// <summary>
        /// The members an entry's icon travels under, `openapi.yaml` §517: the icon itself and its
        /// name in a read, a create and an update, the picture in the last two and its digest in a
        /// read.
        /// </summary>
        private const string IconMember = "icon";

        private const string IconNameMember = "iconName";

        private const string IconPictureMember = "iconPicture";

        private const string IconSha256Member = "iconSha256";

        /// <summary>
        /// The word a `409` carries where the database holds no custom icon the request names, or
        /// several of the name.
        /// </summary>
        public const string NoIconError = "no icon";

        /// <summary>The query parameter that leaves expired entries out of a listing when it is `false`.</summary>
        private const string IncludeExpiredParameter = "includeExpired";

        /// <summary>
        /// The member of a create's body holding the custom fields its entry is made with, keyed
        /// by name: the one map a handler here reads, <see cref="Maps"/>.
        /// </summary>
        internal const string FieldsMember = "fields";

        /// <summary>
        /// The member of a create's body carrying the random value every try of that create
        /// carries, from which the new entry's identifier is derived, `API.md` §413: a string the
        /// entry does not hold, read by <see cref="CreateEntry"/> and kept out of
        /// <see cref="Standard"/>.
        /// </summary>
        internal const string CreateKeyMember = "createKey";

        /// <summary>
        /// The word a `409` carries where the identifier a create key gives is taken already: on a
        /// try after the first an earlier try landed, and on the first try the identifier is
        /// taken and nothing more is known, `API.md` §413.
        /// </summary>
        public const string AlreadyCreatedError = "already created";

        /// <summary>
        /// The bounds on the name of a custom field a create makes, the same as `createField` sets
        /// on its `name`: at least one character and at most 512, counted as the document counts
        /// them.
        /// </summary>
        /// <remarks>
        /// **Here rather than in the document**, because a name is the key of a map and OpenAPI
        /// 3.0 holds the keys of a map to nothing, having no `propertyNames`.
        /// `EmbeddedDocumentTests` holds this to agreeing with the `name` `createField` declares.
        /// </remarks>
        internal static readonly OpenApiSchema FieldName = new OpenApiSchema
        {
            Type = "string",
            MinLength = 1,
            MaxLength = 512,
        };

        public static void ListGroups(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            Listed(context, Groups(context, vault.Groups()));
        }

        public static void ListSubgroups(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");
            Listed(context, Groups(context, vault.Subgroups(uuid)));
        }

        public static void ReadGroup(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");
            var group = vault.Group(uuid);
            if (group == null)
            {
                Unreachable(context);
                return;
            }

            var tag = MayTag(context, group) ? vault.GroupTag(uuid) : null;
            if (PreconditionFails(context, tag))
            {
                return;
            }

            var json = new JsonWriter();
            Describe(json, group);
            context.Respond(200, json.Done(), Tagged(tag));
        }

        public static void CreateGroup(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);
            var name = body.Text("Name");
            var notes = body.Text("Notes");
            if (!Storable(context, name, WrittenTextKind.Line) || !Storable(context, notes, WrittenTextKind.Lines))
            {
                return;
            }

            Answer(context, vault.CreateGroup(Captured(context, "uuid"), name, notes, Asking(context, false)));
        }

        public static void UpdateGroup(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");
            var body = JsonBody.Read(context.Body);
            var name = body.Text("Name");
            var notes = body.Text("Notes");
            if (!Storable(context, name, WrittenTextKind.Line) || !Storable(context, notes, WrittenTextKind.Lines))
            {
                return;
            }

            Answer(context, vault.UpdateGroup(uuid, name, notes, Asking(context, true)));
        }

        public static void DeleteGroup(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            Answer(context, vault.DeleteGroup(Captured(context, "uuid"), Asking(context, false)));
        }

        public static void ListEntries(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            bool withExpired;
            if (!IncludesExpired(context, out withExpired))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            Listed(context, Entries(context, vault.Entries(), withExpired));
        }

        public static void ListGroupEntries(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            bool withExpired;
            if (!IncludesExpired(context, out withExpired))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            var uuid = Captured(context, "uuid");
            Listed(context, Entries(context, vault.Entries(uuid), withExpired));
        }

        public static void ReadEntry(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");

            // The view is taken inside the hold with nothing read, and everything made of its
            // values is left for after the hold, `Later`.
            Reading asked;
            var view = View(context, vault, uuid, out asked);
            if (view == null)
            {
                Unreachable(context);
                return;
            }

            // The view decides what is served: a value is in the answer exactly when the view
            // holds it, and the view holds what any route shows this caller, a protected title
            // a listing shows it among them. If the view withholds a value, the refusal is
            // composed here, once, however many it withholds, from the walk the view's sight was
            // decided by, with nothing asked of the rules again, and written down where the
            // entry is served.
            var withholding = Withholding(context, view, asked);

            Later(context, () =>
            {
                // The view's own tag, so it is of exactly what this caller may read, and null
                // from a view whose sight does not read. It covers every value in sight by the
                // digest kept against that value, so it reads a value only where no tag was
                // taken over the value before.
                var tag = view.Tag;
                if (PreconditionFails(context, tag))
                {
                    return;
                }

                var entry = view.Entry;
                var fields = view.Fields;
                var names = view.Protected;

                // Served, so the refusal composed inside the hold is written down, where the
                // view withholds a value. Here and not as the answer is written, since
                // nothing can be written down once the answer's content is being sent.
                withholding(fields)();

                // Written as it is sent, a value at a time and a protected value a piece at a
                // time, so that what is alive of the entry is the string KeePass keeps or the
                // piece being written, however much the entry holds, and no read is
                // refused for an entry's size. Everything that can refuse stands above: what
                // this writes follows a `200` that is already on the wire. A HEAD is answered
                // without it, so no value is read for a HEAD's answer, and asking whether an
                // entry is there reads what the tag above reads and nothing more: a value no
                // tag was taken over before.
                context.Respond(
                    200,
                    text => JsonWriter.Into(text, json =>
                    {
                        json.Text("uuid", entry.Uuid);
                        json.Text("group", entry.Group);
                        json.Text("created", Moments.Wire(entry.Created));
                        json.Text("modified", Moments.Wire(entry.Modified));

                        // `null` for an entry that does not expire, as `parent` is for the group
                        // with nothing above it. `read` is all it needs, since when an entry
                        // expires is not a value the database protects, and a listing leaves
                        // it out, because `list` gives names.
                        json.Text(ExpiresMember, entry.Expires.HasValue ? Moments.Wire(entry.Expires.Value) : null);

                        json.Text(IconMember, entry.Icon.Id);
                        json.Text(IconNameMember, entry.Icon.Name);
                        json.Text(IconSha256Member, entry.Icon.Sha256());

                        json.Object("fields");
                        foreach (var field in fields)
                        {
                            // Withheld as `null` rather than left out, so a client can tell a
                            // value it may not have from a field that is not there. The
                            // `protected` member below names which could have been, which is
                            // what makes the difference readable rather than guessed at. A
                            // withheld field has no value behind it, so what is written for
                            // it is `null`. Read here, a piece at a time, and kept nowhere.
                            Value(json, field.Name, field);
                        }

                        json.End();

                        json.Array("protected");
                        foreach (var name in names)
                        {
                            json.Item(name);
                        }

                        json.End();
                    }),
                    Tagged(tag));
            });
        }

        public static void CreateEntry(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            // With the map the schema declares, as the router read it. Read flat, a body making
            // custom fields would read as no body at all, and the entry would be made with the five
            // empty, without the values the body named and without its custom fields.
            var body = JsonBody.Read(context.Body, Maps[GateOperations.CreateEntry]);

            VaultExpiry expiry;
            if (!Expiring(body, true, out expiry))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            VaultIconAsked icon;
            if (!Iconic(context, vault, body, out icon))
            {
                return;
            }

            IReadOnlyList<VaultNewField> custom;
            if (!Custom(context, vault, body, out custom))
            {
                return;
            }

            var standard = Standard(body);
            if (!Storable(context, standard))
            {
                return;
            }

            // Whether a protected value may be set is asked by the write, of the group it finds
            // and of what the database protects at that moment: `Asking` has the reason. A custom
            // field marked protected is a protected value, so the switch is asked of the group as
            // it is asked for the password, which is where `createField` would ask it of the entry
            // this makes: the entry holds no rule of its own, so the group's rules are its rules.
            Answer(context, vault.CreateEntry(
                Captured(context, "uuid"),
                standard,
                Asking(context, false, Setting(AclVerb.Create)),
                expiry,
                custom,
                Derived(context, body),
                icon));
        }

        /// <summary>
        /// The identifier the body's create key gives the entry, or null for a body carrying none,
        /// whose entry KeePass gives an identifier at random.
        /// </summary>
        /// <remarks>
        /// **Derived, and never taken from the request**, `API.md` §413: the caller's client key
        /// is in the digest, so no client reaches an identifier another client's create keys give,
        /// and reaching an identifier chosen beforehand takes a SHA-256 preimage. Whether the
        /// identifier is held already is the vault's to answer, inside the change.
        /// </remarks>
        private static string Derived(IGateContext context, JsonBody body)
        {
            var createKey = body == null ? null : body.Text(CreateKeyMember);
            return createKey == null ? null : CreateKey.Uuid(context.Client.ClientKey, createKey);
        }

        /// <summary>
        /// The custom fields a create's body makes its entry with, or false once one of them is
        /// refused, in which case the refusal is written.
        /// </summary>
        /// <remarks>
        /// **The questions `CreateField` asks of its body, with its answers**, asked of each field
        /// by <see cref="Makes"/>, which `CreateField` asks them through; the router has held each
        /// value and marker to the schema of a map's member, which repeats `createField`'s.
        ///
        /// Whether a name is taken, by one of the five or by another name in the body, is the
        /// vault's to answer, inside the change and before whether a dialog is filling the group,
        /// as `CreateField` leaves it.
        /// </remarks>
        private static bool Custom(
            IGateContext context, IVault vault, JsonBody body, out IReadOnlyList<VaultNewField> custom)
        {
            custom = null;

            var map = body == null ? null : body.Map(FieldsMember);
            if (map == null)
            {
                return true;
            }

            var fields = new List<VaultNewField>(map.Count);
            foreach (var member in map)
            {
                bool marked;
                var value = member.Value.Text("value");
                if (!Makes(context, vault, member.Key, value, member.Value.Text("protected"), out marked))
                {
                    return false;
                }

                fields.Add(new VaultNewField(member.Key, value, marked));
            }

            custom = fields;
            return true;
        }

        /// <summary>
        /// Whether a custom field may be made under this name, with this value and this marker, and
        /// which of the two markers it carries, or false once it is refused, in which case the
        /// refusal is written: a `400`, for the field `createField` makes and for each field
        /// `createEntry` makes under `fields` alike.
        /// </summary>
        /// <remarks>
        /// **One place for both creates**, so that a field refused by either create is refused by
        /// the other, with the same answer and after the same questions. A marker this does not
        /// read, <see cref="Marked"/>, is refused rather than read as `false`: everything else in
        /// this plugin denies on a marker it does not recognize, and this marker used to be the
        /// exception, so a caller that meant to store a secret stored it in clear and was told
        /// `201`. So is a name outside the lengths `createField` declares,
        /// <see cref="FieldName"/>, which the router has already held `createField`'s own name
        /// to; a name of the plugin's store; a name holding a brace, since KeePass reaches a field
        /// by its name between two braces and its own dialog takes none there; and a name the
        /// routes could not name again, <see cref="Unnameable"/>. The name and the value are then
        /// held to what every text a client writes is held to,
        /// <see cref="Storable(IGateContext, string, WrittenTextKind)"/>.
        ///
        /// **A name of the plugin's store is refused for what it is**, whatever the database
        /// holds. Every route answers a string of the store as a string the entry does not hold,
        /// `STORE.md` §633, so no route could name such a string again. `createField` used to
        /// answer it as a node that is not there, `404 no such route`, which told a caller that
        /// had reached the entry that the entry was not there, and on `createEntry`, whose node is
        /// the group, it would tell a caller the group was not there.
        ///
        /// **Asked after the router and before the vault.** So a caller the rules do not let
        /// reach the node is answered as a node that is not there whatever the body names, and
        /// the rules at the write are never asked about such a name, nor whether it is taken.
        /// </remarks>
        private static bool Makes(
            IGateContext context, IVault vault, string name, string value, string marker, out bool marked)
        {
            if (!Marked(marker, out marked) || name == null || !BodyCheck.Fits(FieldName, name) || vault.Reserves(name)
                || name.IndexOfAny(Braces) >= 0)
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return false;
            }

            return !Unnameable(context, name, FieldRouteCharacters)
                   && Storable(context, name, WrittenTextKind.Line)
                   && Storable(context, value, WrittenText.KindOf(name));
        }

        /// <summary>The characters no name of a custom field holds.</summary>
        private static readonly char[] Braces = { '{', '}' };

        /// <summary>
        /// Whether a text of the body may be stored, or false once it is refused, in which case the
        /// refusal is written: a `400` with a word of <see cref="WrittenText"/>, `openapi.yaml`
        /// §516. A text the body does not carry may be stored.
        /// </summary>
        /// <remarks>
        /// **Every text a client writes comes through here before the vault is handed it**, each
        /// handler asking of the strings its own operation takes, which `EveryWrittenTextTests`
        /// holds to the document. Nothing is looked up, so a value the entry holds already is
        /// refused like any other: `DESIGN.md` §146 has why.
        ///
        /// Logged as a change the vault refuses is, since the audit has the request as `permitted`,
        /// and without the text, which can be a password.
        /// </remarks>
        private static bool Storable(IGateContext context, string text, WrittenTextKind kind)
        {
            var refusal = WrittenText.Refusal(text, kind, ServedDatabase.Of(context).AnnouncedPlaceholders);
            if (refusal == null)
            {
                return true;
            }

            ServedDatabase.LogOf(context).Warn("a change was refused: a text in it holds a " + refusal);
            context.Respond(400, HttpResponse.ErrorBody(refusal));
            return false;
        }

        /// <summary>The same of the strings of an entry a body names, each by the name it goes under.</summary>
        private static bool Storable(IGateContext context, IReadOnlyDictionary<string, string> fields)
        {
            return fields.All(field => Storable(context, field.Value, WrittenText.KindOf(field.Key)));
        }

        public static void UpdateEntry(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);

            VaultExpiry expiry;
            if (!Expiring(body, false, out expiry))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            VaultIconAsked icon;
            if (!Iconic(context, vault, body, out icon))
            {
                return;
            }

            var standard = Standard(body);
            if (!Storable(context, standard))
            {
                return;
            }

            Answer(context, vault.UpdateEntry(
                Captured(context, "uuid"), standard, Asking(context, true, Setting(AclVerb.Update)), expiry, icon));
        }

        public static void DeleteEntry(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            Answer(context, vault.DeleteEntry(Captured(context, "uuid"), Asking(context, false)));
        }

        public static void ListFields(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            // One read, which answers for the entry as well as for its strings: null is an entry
            // that is not there, and never an entry holding no strings. The listing itself is
            // names and flags, so nothing is read for a caller that only lists, whose
            // view holds no value and has no tag. A caller holding `read` beside `list` is handed
            // the entry's tag, and the first tag taken over a value reads it, every value in that
            // caller's sight at worst, which is why the tag and the answer it travels with are
            // left for after the hold.
            var uuid = Captured(context, "uuid");
            var view = View(context, vault, uuid);
            if (view == null)
            {
                Unreachable(context);
                return;
            }

            // **Every name in a single answer, written as it is sent, and never refused for its
            // size.** No write is refused for how many strings an entry holds, so the names can
            // come to any size, and a listing handed over whole is alive several times over
            // while it goes out. Written as it is sent, what stays alive is the view's own
            // strings, which finding the entry already holds, so nothing has to part the
            // listing or refuse it.
            //
            // Walked once the hold has ended, with the tag: walking the strings makes them,
            // and that grows with how many the entry holds.
            Later(context, () =>
            {
                var tag = view.Tag;
                if (PreconditionFails(context, tag))
                {
                    return;
                }

                var fields = view.Fields;
                context.Respond(
                    200,
                    text => JsonWriter.Into(text, json =>
                    {
                        json.Array("fields");

                        foreach (var field in fields)
                        {
                            json.Item();
                            json.Text("name", field.Name);
                            json.Flag("protected", field.IsProtected);
                            json.End();
                        }

                        json.End();
                    }),
                    Tagged(tag));
            });
        }

        public static void ReadField(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");
            var name = Captured(context, "name");

            // The entry's view, and the string in it. The view carries the node the rules are
            // asked about, the string's name and its flag, and reads a value for an answer only
            // when asked for that value, which is as the answer is written. A request refused
            // for a name the entry does not hold is refused before the tag is taken, and reads
            // no value. A request refused by its condition has taken the tag, and reads no
            // value beyond that. The tag, which every caller reaching this route is handed,
            // reads a value the first time a tag is taken over that value, every value in the
            // caller's sight at worst; a value out of that sight is never read. A null view is
            // an entry that is not there, and a null string a name the entry does not hold,
            // which the view's strings leave every name beginning `KPG.` out of. The view is
            // taken inside the hold, and the name is looked for in it and the tag taken after
            // it, `Later`: finding a name makes the view's strings, which grows with how many
            // the entry holds.
            //
            // The saving on a refusal is the whole of the reason for reading late. It is not a
            // claim that a value a caller is refused is safer for not having been decrypted:
            // `AGENTS.md` concedes local code execution as the user and forbids claiming a
            // control that only defends against it, which is the only thing such a property
            // would be.
            Reading asked;
            var view = View(context, vault, uuid, out asked);
            if (view == null)
            {
                Unreachable(context);
                return;
            }

            // The view decides: the value is served exactly when the view holds it, and a refusal
            // is composed here where it does not and written down where the field is served, as
            // `readEntry` does. The flag and the value are of one string of one view, so neither
            // is ever answered about a string the other was not read from.
            var withholding = Withholding(context, view, asked);

            Later(context, () =>
            {
                var field = view.Field(name);
                if (field == null)
                {
                    Lacking(context, VaultPart.Field);
                    return;
                }

                var tag = view.Tag;
                if (PreconditionFails(context, tag))
                {
                    return;
                }

                // Served, so the refusal composed inside the hold is written down, where the
                // view withholds this value, before the answer is given, as `readEntry` does.
                withholding(new[] { field })();

                // Written as it is sent, as `readEntry` writes, so a value is never refused
                // for how long it is. Whether the value is withheld is the view's to decide:
                // a withheld value has nothing behind it to read, and is written as the `null`
                // every withheld value is.
                context.Respond(
                    200,
                    text => JsonWriter.Into(text, json =>
                    {
                        json.Text("name", name);
                        Value(json, "value", field);
                        json.Flag("protected", field.IsProtected);
                    }),
                    Tagged(tag));
            });
        }

        public static void CreateField(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);
            var uuid = Captured(context, "uuid");
            var name = body == null ? null : body.Text("name");
            var value = body == null ? null : body.Text("value");

            // Asked as each field `createEntry` makes is asked, with the same answer, `Makes`.
            bool marked;
            if (!Makes(context, vault, name, value, body == null ? null : body.Text("protected"), out marked))
            {
                return;
            }

            // There is a body here: without one there is no name, and a missing name was refused
            // above. Only the caller's own marker goes down with it. Whether the database protects
            // the name is the vault's to decide, where the value is stored, so that what the rules
            // are asked about and what is stored are one answer: `IVault.CreateField`.
            Answer(context, vault.CreateField(
                uuid, name, value, marked, Asking(context, true, Setting(AclVerb.Create))));
        }

        public static void UpdateField(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);
            var name = Captured(context, "name");
            var written = body == null ? null : body.Text("value");

            // Held to what the name in the path makes of it, since a user name written through this
            // route is the user name `updateEntry` writes.
            if (!Storable(context, written, WrittenText.KindOf(name)))
            {
                return;
            }

            // Both halves of protected, which the vault finds: what the database decides about
            // the name and the flag this string carries. While only the flag was asked, this
            // route wrote a password the entry route refused. Asked as the field's question,
            // so that a refusal reads as the field not being there, `VaultAsking.AllowsField`.
            Answer(context, vault.UpdateField(
                Captured(context, "uuid"),
                name,
                written,
                Asking(context, true, field: Setting(AclVerb.Update))));
        }

        public static void StripField(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            // A removal asks no switch, and this is not the removal being asked about: it is the
            // pair. Taking a protected string off an entry destroys the only mark showing that the
            // name was a secret, so a caller that may then put a name back in its place writes an
            // unprotected value where the credential was, and every rule holding `read` without
            // `protected` is handed it from then on. That pair is an overwrite, which is what
            // `updateField` refuses one line up, and nothing stopped it here because each half is
            // allowed on its own.
            //
            // Asked of `create` rather than of `strip`, which is what keeps `...S....` exactly as
            // `DESIGN.md` §114 spells it out: a rule that may strip and may not create takes a
            // protected field off as before, because it has nowhere to put anything back. The strip
            // is refused where any rule the client holds, each asked on its own, could create in
            // the field's place and could not have created the protected value being taken away. It
            // is refused as the field not being there, as `UpdateField` refuses.
            Answer(context, vault.DeleteField(
                Captured(context, "uuid"),
                Captured(context, "name"),
                Asking(context, true, field: Stripping)));
        }

        /// <summary>
        /// Whether one of the client's profiles could put a value back where a protected field was,
        /// and could not put back a protected value.
        /// </summary>
        /// <remarks>
        /// **Each profile asked on its own**, the operator's ruling R10. Asked as two questions of
        /// every profile at once, the guard let a strip through whenever any profile could create a
        /// protected value, though another could still put an unprotected value back. A profile
        /// that may create and reach protected values could write the protected value anyway, and
        /// a profile that may not create has nowhere to put anything back.
        ///
        /// **The refusal is written down for the profile that could put a value back**, through
        /// <see cref="Reaches(IGateContext, IAclNode, AclVerb, IReadOnlyList{string}, bool)"/>
        /// asked of that profile alone, so the strip the guard stops is on record as the attempt
        /// it is. Recorded by a walk pooling every profile, it was written down only when no
        /// profile at all could create a protected value here, and the case R10 made this guard
        /// refuse wrote nothing. Whether a profile could put anything back at all refuses nothing
        /// on its own, so that question is put to the resolver and not written down.
        /// </remarks>
        /// <param name="written">Whether that refusal is written down, or only paced.</param>
        private static bool CouldPutBackUnprotected(IGateContext context, IAclNode node, bool written)
        {
            // `Any` stops at the first profile that could, so one refusal is written down or paced.
            return context.Client.Profiles
                .Select(profile => new[] { profile })
                .Any(alone => AclResolver.Permits(node, alone, AclVerb.Create, AclReach.Fields)
                              && !Reaches(context, node, AclVerb.Create, alone, written));
        }

        public static void ListAttachments(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            // One read, as `ListFields` makes it. The view holds no attachments for a caller whose
            // rules open none, which the router refused before this ran, so finding none here is
            // answered as the entry not being there is. Names and sizes are in the view for a
            // caller that may list attachments and for a caller that may read them alike, and
            // are all this route serves.
            var uuid = Captured(context, "uuid");
            var view = View(context, vault, uuid);
            if (view == null || view.Sight.Attachments == VaultAttachmentSight.None)
            {
                Unreachable(context);
                return;
            }

            // The first tag taken over a value reads it, so the tag and the answer it travels
            // with are left for after the hold, as `ListFields` leaves them, and the answer is
            // written as it is sent for the reason `ListFields` gives: no write is refused for
            // how many attachments an entry holds, so their names can come to any size.
            Later(context, () =>
            {
                var tag = view.Tag;
                if (PreconditionFails(context, tag))
                {
                    return;
                }

                var attachments = view.Attachments;
                context.Respond(
                    200,
                    text => JsonWriter.Into(text, json =>
                    {
                        json.Array("attachments");

                        foreach (var attachment in attachments)
                        {
                            json.Item();
                            json.Text("name", attachment.Name);
                            json.Number("size", attachment.Size);
                            json.End();
                        }

                        json.End();
                    }),
                    Tagged(tag));
            });
        }

        /// <summary>
        /// The largest attachment this gate will take. An attachment is handed out at any
        /// size.
        /// </summary>
        /// <remarks>
        /// **A write is held to the size a request can carry.** An attachment arrives as base64
        /// inside a body, and a body is held to `GateOptions.MaxBodyBytes`, so half a megabyte of
        /// bytes is what fits with room for the rest of the request. The routing document names it
        /// as a length of base64, and it cannot name it exactly, since a base64 length names two
        /// sizes at this size, so `Decoded` asks it of what it decoded as well.
        ///
        /// **A read is held to no size.** It was held to this number, and answered `413` past
        /// it, so that what the gate handed out it could also be given back, and because an
        /// answer built whole kept about eight times the attachment alive at once. An attachment is
        /// read a piece at a time from where KeePass keeps it, `StoredBinaries`, and written
        /// as it is sent, so a read in place keeps a piece of it alive, whatever its size, and
        /// a read through KeePass's own read a copy of it. The operator
        /// ruled on 2026-11-14 that what others have written is to be readable: a file
        /// attached in KeePass can be read through the gate at any size, and what is written
        /// through the gate is still held to this. `API.md` §412.
        /// </remarks>
        public const int MaxAttachmentBytes = 512 * 1024;

        public static void ReadAttachment(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var uuid = Captured(context, "uuid");
            var name = Captured(context, "name");

            // Null is an entry that is not there, and attachments out of the caller's sight are
            // answered as that entry: the router refused such a caller before this ran, and an
            // attachment it may list and not read is in the view with no bytes behind it. A name
            // the entry does not hold is the attachment's own absence, `no attachment`, below.
            var view = View(context, vault, uuid);
            if (view == null || view.Sight.Attachments != VaultAttachmentSight.Read)
            {
                Unreachable(context);
                return;
            }

            // The name is looked for and the tag taken after the hold: the view keeps the object
            // each attachment was held in when it was taken, `Later`.
            Later(context, () =>
            {
                var attachment = view.Attachment(name);
                if (attachment == null)
                {
                    Lacking(context, VaultPart.Attachment);
                    return;
                }

                var tag = view.Tag;
                if (PreconditionFails(context, tag))
                {
                    return;
                }

                // Written as it is sent, a piece of the attachment at a time, read from where
                // KeePass keeps it wherever it can be read there, so that what is alive is the
                // piece being written, whatever the attachment's size, and no read is refused
                // for it. A HEAD writes none of it.
                context.Respond(
                    200,
                    text => JsonWriter.Into(text, json =>
                    {
                        json.Text("name", name);
                        json.Number("size", attachment.Size);
                        json.Base64("content", attachment.Read);
                    }),
                    Tagged(tag));
            });
        }

        public static void CreateAttachment(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);

            byte[] content;
            if (!Decoded(body.Text("content"), MaxAttachmentBytes, out content))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            var name = body.Text("name");
            if (Unnameable(context, name, AttachmentRouteCharacters)
                || !Storable(context, name, WrittenTextKind.Line))
            {
                return;
            }

            Answer(context, vault.CreateAttachment(
                Captured(context, "uuid"), name, content, Asking(context, true)));
        }

        public static void UpdateAttachment(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            var body = JsonBody.Read(context.Body);

            byte[] content;
            if (!Decoded(body.Text("content"), MaxAttachmentBytes, out content))
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return;
            }

            Answer(context, vault.UpdateAttachment(
                Captured(context, "uuid"),
                Captured(context, "name"),
                content,
                Asking(context, true)));
        }

        public static void StripAttachment(IGateContext context)
        {
            var vault = Vault(context);
            if (vault == null)
            {
                return;
            }

            Answer(context, vault.DeleteAttachment(
                Captured(context, "uuid"), Captured(context, "name"), Asking(context, true)));
        }

        /// <summary>
        /// The node of the group an operation is about, for the router to ask the rules about.
        /// </summary>
        public static IAclNode GroupNode(IGateContext context)
        {
            var vault = ServedDatabase.Of(context);
            if (vault == null)
            {
                return null;
            }

            var group = vault.Group(Captured(context, "uuid"));
            return group == null ? null : group.Node;
        }

        /// <summary>The node of the entry an operation is about, for the same question.</summary>
        public static IAclNode EntryNode(IGateContext context)
        {
            var vault = ServedDatabase.Of(context);
            if (vault == null)
            {
                return null;
            }

            var entry = vault.Entry(Captured(context, "uuid"));
            return entry == null ? null : entry.Node;
        }

        /// <summary>
        /// The root group, for the two routes that are anchored there rather than at a named node.
        /// </summary>
        public static IAclNode RootNode(IGateContext context)
        {
            var vault = ServedDatabase.Of(context);
            if (vault == null)
            {
                return null;
            }

            var root = vault.Group(vault.RootAlias);
            return root == null ? null : root.Node;
        }

        /// <summary>
        /// Writes a string's value under a name as it is read, a piece at a time, or `null`
        /// for a value the view withholds.
        /// </summary>
        private static void Value(JsonWriter json, string name, VaultViewField field)
        {
            if (field.IsWithheld)
            {
                json.Text(name, null);
                return;
            }

            json.TextInPieces(name, field.Read);
        }

        private static IVault Vault(IGateContext context)
        {
            var vault = ServedDatabase.Of(context);
            if (vault == null)
            {
                // A connection with no database behind it. The router refuses a locked one long
                // before this, so arriving here would be a defect, and what it answers is what
                // every other absence answers.
                Unreachable(context);
                return null;
            }

            return vault;
        }

        private static void Unreachable(IGateContext context)
        {
            context.Respond(404, HttpResponse.ErrorBody(SpecRouter.UnreachableError));
        }

        /// <summary>
        /// Answers a route naming a part of an entry when the caller reached the entry and the
        /// entry carries no such part for it.
        /// </summary>
        private static void Lacking(IGateContext context, VaultPart part)
        {
            var word = part == VaultPart.Attachment ? NoAttachmentError : NoFieldError;
            context.Respond(404, HttpResponse.ErrorBody(word));
        }

        /// <summary>
        /// The word a `404` carries on a route naming a field, where the caller reached the entry
        /// and the entry carries no such field for it, `openapi.yaml` §515.
        /// </summary>
        public const string NoFieldError = "no field";

        /// <summary>The same word, on a route naming an attachment.</summary>
        public const string NoAttachmentError = "no attachment";

        private static string Captured(IGateContext context, string name)
        {
            object found;
            if (!context.Items.TryGetValue(SpecRouter.ParametersItem, out found))
            {
                return null;
            }

            var captured = found as IReadOnlyDictionary<string, string>;
            if (captured == null)
            {
                return null;
            }

            string value;
            return captured.TryGetValue(name, out value) ? value : null;
        }

        /// <summary>The standard fields a body named, and only those it named.</summary>
        /// <remarks>
        /// The members in <see cref="Beside"/> are strings of those bodies that are not strings the
        /// entry holds, and <see cref="Expiring"/>, <see cref="Iconic"/> and <see cref="Derived"/>
        /// read them instead: written here, each would be a custom field. A create's `fields` is a
        /// map rather than a string, which <see cref="Custom"/> reads.
        /// </remarks>
        private static IReadOnlyDictionary<string, string> Standard(JsonBody body)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);

            if (body == null)
            {
                return fields;
            }

            foreach (var name in body.Names)
            {
                var value = body.Text(name);
                if (value != null && !Beside.Contains(name, StringComparer.Ordinal))
                {
                    fields[name] = value;
                }
            }

            return fields;
        }

        /// <summary>
        /// Reads the expiry a create or an update body asks for. False when the body asks in a way
        /// this gate does not read.
        /// </summary>
        /// <remarks>
        /// **One member with four meanings.** Absent asks nothing: a create then makes an entry
        /// that does not expire, and an update leaves the expiry as it is. Empty asks for no
        /// expiry, which takes one off. A moment asks for that moment, written the one way
        /// `Moments.WireFormat` writes every moment this gate answers with, so the `expires` a read
        /// answers goes back as it came. And `auto` asks a create for whatever KeePass's options
        /// give a new entry, and is refused on an update, whose entry has the expiry somebody
        /// already decided on. Anything else is refused rather than guessed at, as an unreadable
        /// `protected` marker is.
        ///
        /// Checked here because the document cannot express it: the member is a string with a
        /// length, and `BodyCheck` implements neither `format` nor `enum`, so it refuses at startup
        /// a schema declaring either.
        /// </remarks>
        private static bool Expiring(JsonBody body, bool creating, out VaultExpiry expiry)
        {
            expiry = null;

            var asked = body == null ? null : body.Text(ExpiresMember);

            if (asked == null)
            {
                return true;
            }

            if (asked.Length == 0)
            {
                expiry = VaultExpiry.Never;
                return true;
            }

            if (string.Equals(asked, AutoExpiry, StringComparison.Ordinal))
            {
                expiry = creating ? VaultExpiry.Auto : null;
                return creating;
            }

            DateTimeOffset when;
            if (!DateTimeOffset.TryParseExact(
                    asked,
                    Moments.WireFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out when))
            {
                return false;
            }

            expiry = VaultExpiry.At(when);
            return true;
        }

        /// <summary>The text members of a create's and an update's body that are no string of the entry.</summary>
        private static readonly string[] Beside =
        {
            ExpiresMember, IconMember, IconNameMember, IconPictureMember, CreateKeyMember,
        };

        /// <summary>
        /// Reads the icon a create or an update body asks for, or answers false once it is refused,
        /// in which case the refusal is written.
        /// </summary>
        /// <remarks>
        /// Checked here because the document cannot express it: `BodyCheck` holds each member to a
        /// length, and nothing there compares one member with another or looks into base64.
        ///
        /// A name is a text a client writes only beside a picture, so only there is it held to what
        /// such a text is held to. Alone it is compared with the names of icons and stored nowhere.
        /// </remarks>
        private static bool Iconic(IGateContext context, IVault vault, JsonBody body, out VaultIconAsked asked)
        {
            asked = null;

            var icon = body == null ? null : body.Text(IconMember);
            var name = body == null ? null : body.Text(IconNameMember);
            var picture = body == null ? null : body.Text(IconPictureMember);

            if (icon == null && name == null && picture == null)
            {
                return true;
            }

            byte[] sent;
            if (icon != null)
            {
                asked = name == null && picture == null ? VaultIconAsked.Of(icon) : null;
            }
            else if (picture == null)
            {
                asked = VaultIconAsked.Named(name);
            }
            else if (Decoded(picture, PictureFile.MaxBytes, out sent) && vault.IconPicture(sent) is byte[] png)
            {
                if (!Storable(context, name, WrittenTextKind.Line))
                {
                    return false;
                }

                asked = VaultIconAsked.Pictured(png, name);
            }

            if (asked == null)
            {
                context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
                return false;
            }

            return true;
        }

        /// <summary>
        /// Reads whether a listing keeps the entries that have expired. False when the query asks
        /// in a way this gate does not read.
        /// </summary>
        /// <remarks>
        /// **Kept unless the parameter is `false`**, because a listing is of what is there and
        /// KeePass lists an expired entry too, struck through. The two words are compared exactly
        /// and anything else is refused rather than read as either, for the reason
        /// <see cref="Marked"/> gives: a caller that meant to leave expired entries out and spelled
        /// it some other way would be handed them and told nothing. The document declares the name
        /// and cannot enumerate the words, because `BodyCheck` holds a query parameter to a bare
        /// string.
        /// </remarks>
        private static bool IncludesExpired(IGateContext context, out bool included)
        {
            included = true;

            string flag;
            if (context.Query == null || !context.Query.TryGetValue(IncludeExpiredParameter, out flag))
            {
                return true;
            }

            if (string.Equals(flag, "true", StringComparison.Ordinal))
            {
                return true;
            }

            if (string.Equals(flag, "false", StringComparison.Ordinal))
            {
                included = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Whether a `protected` marker is one this gate reads, and which of the two it is.
        /// </summary>
        /// <remarks>
        /// Absent is a marker too, and means the database decides: `IVault.Protects` answers for
        /// the names it protects by setting, and nothing else is a secret until somebody says so.
        /// The two words are compared exactly. The document states which two and bounds their
        /// length, and it cannot enumerate them, because `BodyCheck` implements no `enum` and
        /// refuses at startup a schema declaring one, so the last word on the pair is here.
        /// `openapi.yaml` §505 explains why a boolean is spelled out rather than sent as one.
        /// </remarks>
        private static bool Marked(string marker, out bool guarded)
        {
            guarded = string.Equals(marker, "true", StringComparison.Ordinal);

            return marker == null || guarded || string.Equals(marker, "false", StringComparison.Ordinal);
        }

        /// <summary>
        /// Whether a name a body is about to make is one its own routes could name again, and the
        /// refusal when it is not.
        /// </summary>
        /// <remarks>
        /// **A stricter question than the body's**, which lets a line break through because a
        /// value has to carry one. A name does not, and one holding a control character, or
        /// decoding into a climb, is refused by every route that would address it, so it was
        /// created with `201` and could never be read, changed or stripped by this API again.
        ///
        /// **A carriage return is the one that costs more than that.** KeePass writes a name into
        /// the file as XML, and the XML reader turns a carriage return into a line feed on the
        /// way back in, so `api\rkey` and `api\nkey` are two names in memory and one after the
        /// next unlock, with the later element winning. Every check a create makes, whether the
        /// name is taken and whether it is protected, runs on the spelling in memory: a client
        /// holding only `create` could write beside an existing protected field, be answered
        /// `201`, and find its own value there in clear once the file was reopened.
        ///
        /// **And a name holding a format character**, for the reasons <see cref="Formats"/> gives.
        ///
        /// **And a name too long to travel in a path.** A name goes into the routes naming it
        /// percent-encoded, three characters for each byte of its UTF-8 but an unreserved one, so
        /// nine for a Chinese character and twelve for a character beyond the first plane, and the
        /// transport refuses a target over
        /// <see cref="HttpRequestReader.MaxTargetCharacters"/> before a route is chosen. So a name
        /// of a few hundred such characters, inside the 512 the body allows, was made with `201`
        /// and every route naming it was answered `414`. Measured against the route the name
        /// would be named in, <see cref="FieldRouteCharacters"/> or
        /// <see cref="AttachmentRouteCharacters"/> before it.
        /// </remarks>
        /// <param name="before">The characters of the route naming it that come before the name.</param>
        private static bool Unnameable(IGateContext context, string name, int before)
        {
            if (PathTemplate.IsCapture(name) && !Formats(name)
                && before + InPath(name) <= HttpRequestReader.MaxTargetCharacters)
            {
                return false;
            }

            context.Respond(400, HttpResponse.ErrorBody(BodyCheck.Refusal));
            return true;
        }

        /// <summary>
        /// The characters before the name in the routes naming a field: `/entries/`, the entry's
        /// identifier and `/fields/`.
        /// </summary>
        internal static readonly int FieldRouteCharacters = "/entries/".Length + 32 + "/fields/".Length;

        /// <summary>The same, for the routes naming an attachment.</summary>
        internal static readonly int AttachmentRouteCharacters = "/entries/".Length + 32 + "/attachments/".Length;

        /// <summary>
        /// The number of characters a name takes in a path, percent-encoded as the reference client
        /// writes it: every byte of its UTF-8 but an unreserved character as three.
        /// </summary>
        /// <remarks>
        /// The unreserved characters of RFC 3986 section 2.3 are the ASCII letters and digits and
        /// `-`, `.`, `_` and `~`. A client leaving more of a name unencoded takes fewer, so a
        /// name measured here travels however it is written.
        /// </remarks>
        private static int InPath(string name)
        {
            var length = 0;
            foreach (var octet in System.Text.Encoding.UTF8.GetBytes(name))
            {
                var c = (char)octet;
                length += octet < 0x80 && (Ascii.IsLetterOrDigit(c) || c == '-' || c == '.' || c == '_' || c == '~')
                    ? 1
                    : 3;
            }

            return length;
        }

        /// <summary>
        /// Whether a name holds a Unicode format character, a character of general category Cf, or
        /// a default ignorable code point.
        /// </summary>
        /// <remarks>
        /// **Refused in a name, because KeePass acts on a name as it is spelled.** It lists an
        /// attachment under its name and opens one it cannot show itself with whatever Windows
        /// starts for its real suffix, a program included, on the operator's double click. So a
        /// name ending in the right to left override and then `fdp.exe` is listed as ending in
        /// `.pdf` and started as a program, and a client allowed to create attachments could offer
        /// the operator a program dressed as a document. A field name is refused the same way,
        /// since the same dialog shows those. Every bidirectional control Unicode has, the Arabic
        /// letter mark, the two directional marks, the five embeddings and overrides and the four
        /// isolates, is a format character.
        ///
        /// **The rest of the category is drawn as nothing at all**: the zero-width space, the
        /// joiners, the soft hyphen, the byte order mark, the tag characters. A name holding any of
        /// them is drawn exactly as the name without it, so a client allowed to create fields could
        /// put a second `Password` on an entry, unprotected and holding what the client chose,
        /// beside the real `Password`, for the operator to type a credential into or copy from. The
        /// database cannot be left to refuse it: it tells names apart by the culture's collation,
        /// which weighs some of these and not others, so `Pass` and `word` around a zero-width
        /// space were a second name to KeePass and the same name to the eye.
        ///
        /// **And so is every default ignorable code point**, which Unicode asks a program with no
        /// use for it to draw as nothing, and not every one of which is a format character. The
        /// Hangul fillers are letters, so a category test let them through, and the collation
        /// weighs them, so `Pass` and `word` around one were made with `201` as a second name
        /// beside `Password`. The combining grapheme joiner, the variation selectors and the Khmer
        /// inherent vowels are marks. <see cref="Ignorable"/> holds the property's code points,
        /// written out rather than asked of the framework, whose tables have no such property.
        ///
        /// Asked of each character as Unicode classes it, a pair of surrogates as the character it
        /// encodes, so that a format character beyond the first plane is refused as well. A value
        /// is not a name and keeps them, because right to left text is ordinary in a note. A name
        /// that looks like another in any other way, a letter of another script or a space at its
        /// end, is not asked about here.
        /// </remarks>
        private static bool Formats(string name)
        {
            for (var at = 0; at < name.Length; at++)
            {
                var paired = char.IsSurrogatePair(name, at);
                var code = paired ? char.ConvertToUtf32(name, at) : name[at];

                if (CharUnicodeInfo.GetUnicodeCategory(name, at) == UnicodeCategory.Format
                    || Within(Ignorable, code) || Within(MissedFormats, code))
                {
                    return true;
                }

                if (paired)
                {
                    at++;
                }
            }

            return false;
        }

        /// <summary>
        /// The default ignorable code points of Unicode 16.0, `DerivedCoreProperties.txt`, as
        /// pairs of the first and the last code point of each range.
        /// </summary>
        /// <remarks>
        /// Unassigned code points inside the property are kept in it, as Unicode reserves them to
        /// be drawn as nothing once assigned.
        /// </remarks>
        private static readonly int[] Ignorable =
        {
            0x00AD, 0x00AD,
            0x034F, 0x034F,
            0x061C, 0x061C,
            0x115F, 0x1160,
            0x17B4, 0x17B5,
            0x180B, 0x180F,
            0x200B, 0x200F,
            0x202A, 0x202E,
            0x2060, 0x206F,
            0x3164, 0x3164,
            0xFE00, 0xFE0F,
            0xFEFF, 0xFEFF,
            0xFFA0, 0xFFA0,
            0xFFF0, 0xFFF8,
            0x1BCA0, 0x1BCA3,
            0x1D173, 0x1D17A,
            0xE0000, 0xE0FFF,
        };

        /// <summary>
        /// The format characters of Unicode 16.0 that .NET Framework's tables do not class as such.
        /// </summary>
        private static readonly int[] MissedFormats =
        {
            0x0890, 0x0891,
            0x08E2, 0x08E2,
            0x110CD, 0x110CD,
            0x13430, 0x1343F,
        };

        private static bool Within(int[] ranges, int code)
        {
            for (var at = 0; at < ranges.Length; at += 2)
            {
                if (code >= ranges[at] && code <= ranges[at + 1])
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Decoded(string base64, int most, out byte[] content)
        {
            content = null;

            if (base64 == null)
            {
                return false;
            }

            try
            {
                content = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                // The schema only declares a string, so base64 is checked here. A body that
                // declares base64 and is not is malformed in the same way a missing member is.
                return false;
            }

            // The document's `maxLength` counts characters, and base64 spells the ceiling and one
            // byte more in the same number of them: 524288 bytes pad to 699052, 524289 need no
            // padding and are 699052 too. So the ceiling a write is held to is asked again of
            // the bytes, or an attachment a byte over it is taken. Refused the way the next size
            // up already is, by the document, so a client meets one answer for too large however
            // it got there.
            if (content.Length > most)
            {
                content = null;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Answers a listing, or that the node it was taken from is not there.
        /// </summary>
        /// <remarks>
        /// **A listing is judged against the tree it was taken from.** The sweep and the rules
        /// asked of everything in it run inside the hold the router decided the request in, which
        /// is one turn on KeePass's thread rather than one an entry. **Its content is decided there
        /// and written once that hold is let go**, `Later`: which groups and entries the caller is
        /// shown, and which titles and addresses of them, are rules asked inside the hold, and
        /// writing them out, megabytes of it for a large database, with a copy of every protected
        /// title it shows decrypted, needs nothing of the database but the descriptions already
        /// taken.
        ///
        /// **Written as it is sent**, `IGateContext.Respond`, since a listing grows with the
        /// database. Handed over whole it was a document, the text of that document and the
        /// bytes of that text beside the descriptions it was written from; written as it is
        /// sent, the descriptions are what is alive, and a HEAD writes none of it, so asking
        /// whether a listing is there decrypts no title.
        ///
        /// Null is a listing of something that is not there, which `IVault` never answers as an
        /// empty list, and is never an empty list here either.
        /// </remarks>
        private static void Listed(IGateContext context, Action<JsonWriter> listing)
        {
            if (listing == null)
            {
                Unreachable(context);
                return;
            }

            Later(context, () => context.Respond(200, text => JsonWriter.Into(text, listing), null));
        }

        /// <summary>
        /// Returns the action that writes the listing of the groups among these that the client may
        /// see, or null when there are none to list.
        /// </summary>
        private static Action<JsonWriter> Groups(IGateContext context, IReadOnlyList<VaultGroup> groups)
        {
            if (groups == null)
            {
                return null;
            }

            var shown = groups.Where(group => Visible(context, group.Node)).ToList();

            return json =>
            {
                json.Array("groups");

                foreach (var group in shown)
                {
                    json.Item();
                    Summarize(json, group);
                    json.End();
                }

                json.End();
                json.Number("count", shown.Count);
            };
        }

        /// <summary>
        /// Returns the action that writes the listing of the entries among these that the client
        /// may see, or null when there are none to list.
        /// </summary>
        private static Action<JsonWriter> Entries(
            IGateContext context, IReadOnlyList<VaultEntry> entries, bool withExpired)
        {
            if (entries == null)
            {
                return null;
            }

            // Each entry the caller is shown, with whether its protected title and address are
            // withheld from it: everything the rules decide, decided here, inside the hold.
            var shown = new List<KeyValuePair<VaultEntry, bool>>();

            // Taken once, so that one listing judges every entry against the same moment.
            var now = DateTimeOffset.UtcNow;

            foreach (var entry in entries)
            {
                // Left out as the rules leave an entry out: not a refusal, and not recorded.
                if (!withExpired && Expired(entry, now))
                {
                    continue;
                }

                if (!Visible(context, entry.Node))
                {
                    continue;
                }

                // The question a read of the entry asks about the title and the URL, asked in the
                // same place, `ShowsListedProtected`, so a listing and a read show a caller the
                // same of them. Without it a client holding `list` alone would be told a title
                // that `read` without `protected` refuses, which would make the smaller grant the
                // more revealing one. Asked only of an entry with a protected title or address,
                // since nothing else in its line of the listing depends on the answer, and
                // asking it of every entry was a second walk to the root for each entry.
                var withheld = (entry.TitleProtected || entry.UrlProtected)
                               && !ShowsListedProtected(context, entry.Node);

                shown.Add(new KeyValuePair<VaultEntry, bool>(entry, withheld));
            }

            return json =>
            {
                json.Array("entries");

                foreach (var listed in shown)
                {
                    // A title or an address is read here, the first time it is asked for, and
                    // only where it is shown: the description keeps the string the entry held
                    // inside the hold, and a protected string is decrypted to be read.
                    var entry = listed.Key;
                    var withheld = listed.Value;

                    json.Item();
                    json.Text("uuid", entry.Uuid);
                    json.Text("group", entry.Group);
                    json.Text("title", withheld && entry.TitleProtected ? null : entry.Title);
                    json.Text("url", withheld && entry.UrlProtected ? null : entry.Url);
                    json.Text("created", Moments.Wire(entry.Created));
                    json.Text("modified", Moments.Wire(entry.Modified));
                    json.End();
                }

                json.End();
                json.Number("count", shown.Count);
            };
        }

        /// <summary>
        /// Whether one thing in a listing may be seen.
        /// </summary>
        /// <remarks>
        /// Asked of the resolver directly rather than through the check the router uses, because
        /// this one is not recorded. A rule lives on a node and a list crosses many of them, so an
        /// audit line per invisible entry would be a line for the normal case, and the decision
        /// worth reading, the one about the collection itself, is already written down.
        ///
        /// The profiles are the client's own, out of its admission record, so the intersection is
        /// the same one every other question makes.
        ///
        /// **Every profile the client holds, item by item**, the operator's ruling R10 as amended on
        /// 2026-11-03. The router let the listing be taken because some profile may list from where
        /// it is taken, and an item is shown through whichever profile may list it, which can be
        /// another. A listing is a read: an item appears only to a client holding a profile entitled
        /// to it, and what the profiles pool is the way to it. A change is allowed by one profile.
        /// </remarks>
        private static bool Visible(IGateContext context, IAclNode node)
        {
            return AclResolver.Permits(node, context.Client.Profiles, AclVerb.List, AclReach.Fields);
        }

        /// <summary>Whether an entry has expired, judged the way KeePass judges one.</summary>
        /// <remarks>
        /// It expires, and its moment is now or earlier. That one comparison is what strikes an
        /// entry through in KeePass's list, leaves it out of a search asked to exclude expired
        /// entries, and keeps auto-type from it. On the gate's clock, which is where the answer is
        /// made.
        /// </remarks>
        private static bool Expired(VaultEntry entry, DateTimeOffset now)
        {
            return entry.Expires.HasValue && entry.Expires.Value <= now;
        }

        /// <summary>
        /// The whole of an entry as this caller may read it, which a read's answer and its tag are
        /// both made from, or null when the entry is not there.
        /// </summary>
        /// <remarks>
        /// **One view for a request**, so the string a read answers with, the flag beside it, the
        /// node the rules are asked about and the tag are all of one entry at one moment, and the
        /// tag covers exactly what the view holds.
        ///
        /// **The same view whichever route asks**, since the sight it is taken with is about the
        /// caller and the entry and nothing else. So every route answering about an entry hands
        /// its caller the same tag, and a change is asked against that tag and answers with it.
        ///
        /// **The resolver decides, without a line, what the caller may read** of the entry the
        /// vault found. A view leaving a value out is the decision, and the routes that serve
        /// values write its refusal down from the walk that made it, <see cref="Withholding"/>.
        /// </remarks>
        private static VaultEntryView View(IGateContext context, IVault vault, string uuid)
        {
            return vault.View(uuid, found => Sight(context, found));
        }

        /// <summary>
        /// The same view, with how its sight was decided, for a route that serves values and
        /// writes down the value it withholds.
        /// </summary>
        /// <param name="asked">
        /// The sight the view was taken with and the walk that decided its reach into protected
        /// values, or null when the entry is not there.
        /// </param>
        private static VaultEntryView View(IGateContext context, IVault vault, string uuid, out Reading asked)
        {
            Reading decided = null;
            var view = vault.View(uuid, found =>
            {
                decided = Read(context, found);
                return decided.Sight;
            });

            asked = decided;
            return view;
        }

        /// <summary>
        /// A caller's sight of what was found, with the walk that decided whether protected values
        /// are in sight.
        /// </summary>
        /// <remarks>
        /// The walk is kept so that a value a view withholds is written down as the decision that
        /// withheld it, and not by asking the rules a second time: <see cref="Withholding"/>.
        /// </remarks>
        private sealed class Reading
        {
            public Reading(VaultSight sight, AclDecision protectedValues)
            {
                Sight = sight;
                ProtectedValues = protectedValues;
            }

            public VaultSight Sight { get; private set; }

            /// <summary>
            /// The rules' decision on `read` reaching protected values, or null where that was not
            /// asked: a group, and a caller with no client behind it.
            /// </summary>
            public AclDecision ProtectedValues { get; private set; }
        }

        /// <summary>
        /// This caller's sight of what a read or a change found, through any profile it holds.
        /// </summary>
        /// <remarks>
        /// **About the caller and the node, never about the route**, so a caller has the same
        /// sight of an entry, and with it the same tag, on every route and in every change.
        ///
        /// An entry is read by a rule holding `read`. Its protected values are in sight for a
        /// rule holding `read` and `protected` together, asked whatever strings the entry
        /// holds. The protected strings a listing of entries shows, its title and its URL, are
        /// in sight wherever a listing shows them, which is `protected` beside `list` as well as
        /// beside `read`, asked through the question the listing itself asks,
        /// `ShowsListedProtected`, so that
        /// what a listing shows a caller and what a read serves it cannot come apart. Its
        /// attachments are read by a rule holding `read` and `attachments` together,
        /// and listed, names and sizes, by a rule holding `list` and `attachments` together,
        /// which is what the routing table opens the listing of attachments to. Each switch
        /// counts in the rule it stands in, and profiles are combined with or, as a read
        /// combines them.
        ///
        /// A group has no switches to read by, so whether the caller holds `read` on it is the
        /// whole of its sight, and a group's tag is handed out on that.
        ///
        /// **Asked of the resolver without a line**, each question once, all of them of the rules
        /// of the hold's reading. A caller with no client behind it sees the least, which has no
        /// tag.
        /// </remarks>
        private static VaultSight Sight(IGateContext context, VaultFound found)
        {
            return Read(context, found).Sight;
        }

        /// <summary>
        /// The same answer, with the walk that decided whether protected values are in sight.
        /// </summary>
        private static Reading Read(IGateContext context, VaultFound found)
        {
            if (found == null || context.Client == null)
            {
                return new Reading(VaultSight.Least, null);
            }

            var profiles = context.Client.Profiles;
            var node = found.Node;
            var reads = AclResolver.Permits(node, profiles, AclVerb.Read, AclReach.Fields);

            if (found.Entry == null)
            {
                return new Reading(new VaultSight(reads, false, VaultAttachmentSight.None), null);
            }

            var attachments = VaultAttachmentSight.None;
            if (reads && AclResolver.Permits(node, profiles, AclVerb.Read, AclReach.Attachments))
            {
                attachments = VaultAttachmentSight.Read;
            }
            else if (AclResolver.Permits(node, profiles, AclVerb.List, AclReach.Attachments))
            {
                attachments = VaultAttachmentSight.Listed;
            }

            var protectedValues = AclResolver.Decide(node, profiles, AclVerb.Read, AclReach.Protected);
            var sight = new VaultSight(
                reads,
                reads && protectedValues.Permitted,
                attachments,
                reads && ShowsListedProtected(context, node, protectedValues.Permitted));

            return new Reading(sight, protectedValues);
        }

        /// <summary>
        /// The questions a change asks about its caller from inside its own turn, once it has
        /// found its node.
        /// </summary>
        /// <remarks>
        /// **Nothing about a change is decided here, on the connection's thread.** These used to
        /// look the node up, ask whether a protected value may be set and whether the caller may
        /// be handed the tag, and hand the vault the answers; the write then waited for its turn
        /// on KeePass's thread and acted on them, whatever the operator had done to the node, its
        /// rules or its strings in that wait. A string marked protected in the wait was
        /// overwritten for a rule without `protected`. So the vault is handed the questions and
        /// asks them of the node it finds: <see cref="VaultAsking"/> has the argument.
        ///
        /// **The router's question first, and every other question of the request it answers
        /// with.** The <see cref="DecidedInside"/> the router left reads the client's record again
        /// and asks the rules about the node the change found. The handler's own questions, and how
        /// far the caller may read, are asked of that request and not of the request that queued,
        /// so every answer is about one client and one node at one moment.
        ///
        /// **The caller's sight is the same question a read asks**, <see cref="Sight"/>, so the
        /// tag a change is asked against and the tag it answers with are the tag every read
        /// route hands that caller, and whether an update that would change nothing is skipped,
        /// <see cref="VaultEntryView.Reads"/>, is read off the view taken with the same answer.
        ///
        /// **A request the router left no question for is refused**, which is the direction a
        /// defect has to fail in.
        /// </remarks>
        /// <param name="answers">Whether the answer carries the tag the change leaves.</param>
        /// <param name="also">
        /// The question this change asks beside the router's, of the request as it is decided
        /// inside the turn, or null when the router's question is all there is. Its refusal is the
        /// node's.
        /// </param>
        /// <param name="field">
        /// The question a change on a route naming a string asks about that string, of the same
        /// request, once the router's question has let it through, or null for a change that asks
        /// nothing of the kind. Its refusal is the string's, <see cref="VaultAsking.AllowsField"/>.
        /// </param>
        private static VaultAsking Asking(
            IGateContext context,
            bool answers,
            Func<IGateContext, VaultFound, bool> also = null,
            Func<IGateContext, VaultFound, bool> field = null)
        {
            object left;
            var again = context.Items.TryGetValue(SpecRouter.InsideItem, out left) ? left as DecidedInside : null;

            // The request as it was decided inside the turn, kept for the questions that follow
            // the first in that same turn.
            IGateContext inside = null;

            return new VaultAsking(
                found =>
                {
                    inside = again == null ? null : again(found.Node);
                    return inside != null && (also == null || also(inside, found));
                },
                found => inside == null ? null : Sight(inside, found),
                Precondition(context),
                answers,
                field == null ? (Func<VaultFound, bool>)null : found => inside != null && field(inside, found));
        }

        /// <summary>
        /// The question a change that sets a string asks beside the router's: whether this caller
        /// may set a protected value, where the change would set one.
        /// </summary>
        /// <remarks>
        /// **Whether it would is the vault's to find**, <see cref="VaultFound.Guarded"/>, and both
        /// halves of it: a field is protected because of what it is called, which the database
        /// decides, or because somebody marked that string on that entry, and the two disagree
        /// whenever an operator turns a protection on, since KeePass does not go back and
        /// re-flag what is already there. Overwriting either is setting a secret.
        ///
        /// **Refused as a `404`**, for the reason `Answer` gives: as the rules refusing the
        /// change is where the route names the entry or creates, and as the field not being there
        /// on `updateField`, which asks it as the field's question.
        /// </remarks>
        private static Func<IGateContext, VaultFound, bool> Setting(AclVerb verb)
        {
            return (inside, found) =>
            {
                if (found.Guarded)
                {
                    return Reaches(inside, found.Node, verb);
                }

                // A string the entry does not hold is answered as that refusal is, and paced as
                // it is, `DESIGN.md` §120.
                if (found.Absent)
                {
                    Reaches(inside, found.Node, verb, null, false);
                }

                return true;
            };
        }

        /// <summary>
        /// The question a strip asks beside the router's: whether it may take away the string it
        /// names. It may not where the string is protected and a profile the client holds could put
        /// an unprotected value back in its place.
        /// </summary>
        /// <remarks>
        /// <see cref="CouldPutBackUnprotected"/> has the question. A string the entry does not
        /// hold is answered as its refusal is, and paced as it is, `DESIGN.md` §120.
        /// </remarks>
        private static bool Stripping(IGateContext inside, VaultFound found)
        {
            if (found.Guarded)
            {
                return !CouldPutBackUnprotected(inside, found.Node, true);
            }

            if (found.Absent)
            {
                CouldPutBackUnprotected(inside, found.Node, false);
            }

            return true;
        }

        /// <summary>
        /// Runs the part of a read's answer that is made of an entry's values once the hold the
        /// read was decided in has ended, or where it stands for a request nothing holds.
        /// </summary>
        /// <remarks>
        /// <see cref="ServedAfter"/> has the reason and what may be left: the view, and what
        /// the hold already decided, and nothing that reads the database. Every read of an
        /// entry leaves its tag, its condition and its answer here, and asks its view for its
        /// strings and attachments only here, so no such read does work on KeePass's thread
        /// that grows with how long the entry's values are or with how many it holds, beyond
        /// the copy of its lists the view is taken with. An entry's values are read later
        /// still, as the answer is written, `IGateContext.Respond`. The function that writes a
        /// listing is handed over here too, and the listing is written later still, the same way.
        /// </remarks>
        private static void Later(IGateContext context, Action serve)
        {
            object left;
            var after = context.Items.TryGetValue(SpecRouter.AfterItem, out left) ? left as ServedAfter : null;
            if (after == null)
            {
                serve();
                return;
            }

            after(serve);
        }

        /// <summary>
        /// Composes the line for a value withheld from an answer. The function handed back takes
        /// the strings a read goes on to serve, and returns the action that writes the line down
        /// where the view withholds the value of any of them.
        /// </summary>
        /// <remarks>
        /// **The view decides what a read serves, and this records what it left out.** A value
        /// is in an answer exactly when the caller's view holds it, and the line written is the
        /// walk the view's sight was decided by, `read` reaching protected values, kept from
        /// that asking and handed to the router's <see cref="ProtectedWithheld"/>. So the
        /// refusal on record is the decision that withheld the value, and no second walk is
        /// asked that could answer otherwise: asked again, a refusal went unwritten whenever
        /// the two disagreed.
        ///
        /// **A value withheld from an answer is always written down.** A view that withholds
        /// with no refusal behind it, which a sight nobody decided comes to, is recorded as
        /// that, and a request the router left no recorder for writes nothing and still serves
        /// nothing withheld.
        ///
        /// **Composed here, inside the hold, and written by what comes back**, which the read runs
        /// where it serves the answer, after the hold: the line names the node and asks the rules
        /// what a removed profile would have allowed, which reads the database, and a read refused
        /// by its condition serves nothing and writes no line, <see cref="ProtectedWithheld"/>.
        /// **Composed before it is known that anything is withheld**, for any sight that could
        /// withhold a value: which strings a view withholds is known once its strings are made, and
        /// those are made after the hold, `VaultEntryView`. Neither the function handed back nor
        /// the action it returns is ever null.
        ///
        /// Not written where the view serves every value, so a caller shown a protected title
        /// through the listing's reach, reading an entry with nothing else protected on it,
        /// writes no second line.
        ///
        /// **The recorder is told when every value withheld is a string the listings show**, a
        /// title or a URL. Those are in sight on `list` with `protected` as well, so a profile
        /// taken off the database's list can be the reason on that reach too, and the line
        /// names it: `AccessCheck.Withheld`.
        /// </remarks>
        private static Func<IEnumerable<VaultViewField>, Action> Withholding(
            IGateContext context, VaultEntryView view, Reading asked)
        {
            // A sight that reads and reaches protected values holds every value, so there is
            // nothing a view taken with it could withhold, and nothing to compose.
            if (view.Sight.Reads && view.Sight.Protected)
            {
                return served => Nothing;
            }

            object found;
            var record = context.Items.TryGetValue(SpecRouter.WithheldItem, out found) ? found as ProtectedWithheld : null;
            if (record == null)
            {
                return served => Nothing;
            }

            var decided = asked == null ? null : asked.ProtectedValues;
            var refusal = decided != null && !decided.Permitted
                ? decided
                : AclDecisions.Refused("a value was withheld by a view with no refusal behind it");

            // Both forms of the line, since which of them is written depends on which strings
            // turn out withheld, and that is known once the view's strings are made, after the
            // hold. The line itself reads the database, so both are composed here.
            var listed = record(view.Entry.Node, AclVerb.Read, refusal, true) ?? Nothing;
            var other = record(view.Entry.Node, AclVerb.Read, refusal, false) ?? Nothing;

            return served =>
            {
                var withheld = served.Where(field => field.IsWithheld).ToList();
                if (withheld.Count == 0)
                {
                    return Nothing;
                }

                return withheld.All(field => field.IsListed) ? listed : other;
            };
        }

        /// <summary>Writes nothing down, for a read that withheld nothing.</summary>
        private static void Nothing()
        {
        }

        /// <summary>
        /// Whether this caller may have the values the database protects on this node, a refusal
        /// written down by the walk that decides it.
        /// </summary>
        /// <remarks>
        /// **The one question a handler of a change asks and records rather than the router**,
        /// and the asymmetry is worth naming. An attachment is a route of its own, so the router
        /// asks, and records, before dispatch. A protected value arrives inside the body of a
        /// change the router has allowed, so the only moment the question exists is while that
        /// change is being made. So each handler that takes a field value from a body asks it,
        /// which is a check every such handler has to remember: the arrangement every other
        /// question is kept out of, and the arrangement this question needs, since only the
        /// handler holds the values, `DESIGN.md` §137. A change added later that takes field
        /// values has to ask it as well.
        ///
        /// **A read asks nothing here.** <see cref="Sight"/> asks silently, for every view, how far
        /// the caller may read. The vault leaves out of the view what that answer does not open,
        /// and a route serving values serves what the view holds and writes a withheld value down
        /// from the walk the sight was decided by, <see cref="Withholding"/>. A read route added
        /// later takes its values from the view and records through that, and never asks this.
        ///
        /// **Asked through the router's <see cref="ProtectedReach"/>, which decides and records in
        /// one walk.** The router keeps a line for the verb it granted, and that
        /// line is true; a value refused is a second decision on the same request, and without
        /// its line the audit held that a client had set what the gate refused. That
        /// attempt is exactly what the `protected` switch exists to stop, so its line is exactly
        /// the line an operator opens the file to find. Decided here and written down by a second
        /// walk, as it was, the two could disagree, and a refusal went unwritten whenever they did.
        ///
        /// **Only where a protected value would be set.** Each caller asks once it holds a
        /// protected value to write, so a change naming nothing protected writes no second
        /// line. A handler the router did not hand the question to refuses, which is the
        /// direction a defect has to fail in.
        /// </remarks>
        private static bool Reaches(IGateContext context, IAclNode node, AclVerb verb)
        {
            return Reaches(context, node, verb, null, true);
        }

        /// <summary>
        /// The same question, asked of some of the caller's profiles or of all of them, and
        /// written down or only paced, as <see cref="ProtectedReach"/> takes it.
        /// </summary>
        private static bool Reaches(
            IGateContext context, IAclNode node, AclVerb verb, IReadOnlyList<string> profiles, bool written)
        {
            object found;
            var reach = context.Items.TryGetValue(SpecRouter.ReachItem, out found) ? found as ProtectedReach : null;
            return reach != null && reach(node, verb, profiles, written);
        }

        /// <summary>
        /// Whether this caller is shown a protected title or URL of this entry: `protected`
        /// beside `list` or beside `read` in one rule it holds there. Asked per item and
        /// deliberately not recorded.
        /// </summary>
        /// <remarks>
        /// **The one place the condition is, for a listing and for a read alike.** A listing asks
        /// it of each entry whose title or URL is protected, and <see cref="Read"/> asks it for the
        /// view every read of an entry is served from, so what a listing shows a caller of the
        /// title and the URL is what that caller's view holds of them, in both directions: a title
        /// a listing shows is served by a read, and a title a read serves is shown by a listing.
        /// The router still decides which route a caller may ask at all, on that route's own verb.
        ///
        /// **Each question once.** The view has already asked `read` with `protected` to decide
        /// its sight, so it hands that answer in and `list` with `protected` is asked only where
        /// that answer did not settle it.
        ///
        /// Not recorded, for the reason `Visible` gives just above: a listing asks this about
        /// every entry it walks, so recording it would be a line per item for the ordinary case.
        /// Asked of every profile the client holds, as `Visible` is, so a protected title is
        /// shown through any profile holding `protected` beside `list` or `read` on the entry,
        /// which can be another profile than the profile the listing was taken through.
        /// </remarks>
        private static bool ShowsListedProtected(IGateContext context, IAclNode node)
        {
            var readsProtected = AclResolver.Permits(
                node, context.Client.Profiles, AclVerb.Read, AclReach.Protected);

            return ShowsListedProtected(context, node, readsProtected);
        }

        /// <summary>
        /// The same condition, for a caller whose `read` with `protected` on this entry has
        /// been answered already.
        /// </summary>
        private static bool ShowsListedProtected(
            IGateContext context, IAclNode node, bool readsProtected)
        {
            return readsProtected
                   || AclResolver.Permits(node, context.Client.Profiles, AclVerb.List, AclReach.Protected);
        }

        /// <summary>
        /// Writes the parts of a group that `read` shows: those a listing shows, and its notes.
        /// </summary>
        private static void Describe(JsonWriter json, VaultGroup group)
        {
            Summarize(json, group);
            json.Text("notes", group.Notes);
        }

        /// <summary>
        /// Writes the parts of a group that `list` shows: where it is and what it is called.
        /// </summary>
        /// <remarks>
        /// Never the notes. They are free text an operator wrote, which is what `read` is for, and a
        /// listing that carried them would hand a client holding `list` alone what the same client
        /// is refused by reading the group.
        /// </remarks>
        private static void Summarize(JsonWriter json, VaultGroup group)
        {
            json.Text("uuid", group.Uuid);
            json.Text("name", group.Name);
            json.Text("parent", group.Parent);
            json.Text("created", Moments.Wire(group.Created));
            json.Text("modified", Moments.Wire(group.Modified));
        }

        /// <summary>
        /// The condition the request's `If-Match` sets, or null when the request carried none.
        /// </summary>
        /// <remarks>
        /// Left by the router, and only for an operation the document declares `If-Match` on, so a
        /// handler cannot ask a condition of a route the document declares without one.
        /// </remarks>
        private static VaultPrecondition Precondition(IGateContext context)
        {
            object found;
            return context.Items.TryGetValue(SpecRouter.PreconditionItem, out found)
                ? found as VaultPrecondition
                : null;
        }

        /// <summary>Whether this caller may be handed a group's tag and have its `If-Match` asked.</summary>
        /// <remarks>
        /// **A caller holding `read` on the group**, `API.md` §410. A tag is a digest of what its
        /// holder is served, and a tag covering a part its holder may not read lets that holder
        /// test guesses at the part: it writes a guess where it may write, and the tag that
        /// comes back, or the `412` that does not, tells it whether the node now holds what it
        /// held when the tag was taken. A group's tag covers what `read` serves and a group has
        /// no switches to scope it by, so `read` is the whole question, the same question a
        /// change to the group asks through <see cref="Sight"/>. An entry's tag needs no such
        /// question here: its view has no tag for a sight that does not read.
        /// </remarks>
        private static bool MayTag(IGateContext context, VaultGroup group)
        {
            return group != null && Sight(context, new VaultFound(group)).Reads;
        }

        /// <summary>
        /// Whether a read is refused because its `If-Match` no longer matches the node, answered
        /// here when it is.
        /// </summary>
        /// <remarks>
        /// **A read on a route declaring `If-Match` asks too**, and a client naming a tag on a read
        /// is asking to be told that what it holds is current. Asked of the tag the read was taken
        /// with, which is the tag it would be answered with, and null, which a caller that may not
        /// be handed one has, matches nothing. The routes that declare no `If-Match` never read
        /// the header, `API.md` §410.
        ///
        /// **Logged as a change's `412` is**, at `Warn` and with the reason the vault gives a
        /// change's, a caller handed no tag named as such: a client refused on its reads over and
        /// over showed nowhere, while the same refusals on its writes were each a line.
        /// </remarks>
        private static bool PreconditionFails(IGateContext context, string tag)
        {
            var asked = Precondition(context);
            if (tag == null && asked != null)
            {
                // A caller handed no tag, whose condition nothing meets, named as
                // `VaultAsking.Tagging` names a change's.
                asked = VaultPrecondition.Withheld();
            }

            if (!VaultPrecondition.Fails(asked, tag))
            {
                return false;
            }

            // Logged as a change's is, at the level and with the reason the vault gives a
            // change's, since a client refused over and over on its reads is as worth finding.
            ServedDatabase.LogOf(context).Warn(
                "a read was refused, its precondition failing: " + asked.Refusal);
            PreconditionFailed(context);
            return true;
        }

        /// <summary>Answers a request whose condition does not hold.</summary>
        private static void PreconditionFailed(IGateContext context)
        {
            context.Respond(412, HttpResponse.ErrorBody(PreconditionFailedError));
        }

        /// <summary>The word a `412` carries.</summary>
        public const string PreconditionFailedError = "precondition failed";

        /// <summary>A tag as `ETag` writes it: strong, and in quotes, as RFC 9110 section 8.8.3 spells one.</summary>
        /// <remarks>
        /// Strong because the tag is a digest of everything its caller may read of the node
        /// rather than a guess at whether two versions are close enough, and because `If-Match`
        /// compares strongly, so a weak tag could never be handed back and matched. A caller has
        /// the same tag on every route the node answers for, since the tag is of what that
        /// caller may read of the node and not of what a route serves: an entry's fields and
        /// attachments are the entry's.
        /// </remarks>
        private static string Quoted(string tag)
        {
            return "\"" + tag + "\"";
        }

        /// <summary>The `ETag` a read about a node carries, or null when it carries none.</summary>
        private static WebHeaderCollection Tagged(string tag)
        {
            if (tag == null)
            {
                return null;
            }

            return new WebHeaderCollection { { "ETag", Quoted(tag) } };
        }

        /// <summary>
        /// Whether the picture of an icon was stored under the name the request gave it, where it
        /// gave one, so that a client is not left to find the name missing at its next read.
        /// </summary>
        private static void NameStored(JsonWriter json, VaultWrite write)
        {
            if (write.IconNameStored.HasValue)
            {
                json.Flag("iconNameStored", write.IconNameStored.Value);
            }
        }

        /// <summary>Answers a change with the result of its write.</summary>
        /// <remarks>
        /// A refusal because nothing is there is the same 404 as a node the rules refuse, so a
        /// client cannot tell a name it may not use from one that is not taken. **A change the
        /// rules refuse inside its own turn is that 404 too**, a protected value its caller may not
        /// set among them: a client that may reach nothing must not be able to map the database by
        /// noticing which refusals differ. It costs an honest caller a clearer message, and the
        /// message it would have wanted is on the tab of whoever wrote the rule.
        ///
        /// **A part the entry does not carry is answered as that part**, `no field` or
        /// `no attachment`, since the caller reached the entry, and on the routes naming a string
        /// a protected value the caller may not set or take away is that absence as well, so that
        /// the two refusals beside each other do not differ either.
        ///
        /// **A change whose caller the database stopped admitting while it waited is answered
        /// before this**, inside the change's turn and as that caller's next request is, which
        /// <see cref="DecidedInside"/> describes. The refusal still arrives here, and its `404`
        /// is a second answer on a request whose first stands.
        ///
        /// **The tag is the vault's answer and nothing here asks about it again.** Whether this
        /// caller may be handed the tag the change left was asked inside the change's turn, of
        /// the node as the change left it, <see cref="VaultAsking.Tagging"/>.
        ///
        /// **The tag goes in the body, as `etag`, and not in an `ETag` header.** RFC 9110 section
        /// 9.3.4 makes an `ETag` on the answer to a `PUT` mean the representation the request sent
        /// was stored as it was, and on a `POST` or a `DELETE` it names no representation the
        /// request had, while every tag here is the tag of the caller's view of the whole node
        /// the change left. Written
        /// as `ETag` would write it, quotes and all, so that it goes back as `If-Match` unchanged.
        /// </remarks>
        private static void Answer(IGateContext context, VaultWrite write)
        {
            if (write == null)
            {
                // A broken `IVault` rather than a route outcome: nothing here returns null from a
                // write, and a client cannot provoke it. It shares the status a write route
                // declares and not its meaning, which is why the body reads `internal error`
                // rather than `not saved`. Answering rather than throwing keeps the connection
                // thread's own catch-all for what it is for, which is an exception nobody
                // predicted.
                context.Respond(500, HttpResponse.ErrorBody("internal error"));
                return;
            }

            if (write.Ok)
            {
                // The node's tag as the change left it, where there is one: a client that writes
                // again can name it without reading in between.
                var tag = write.Tag;
                var json = new JsonWriter();

                if (write.Uuid == null)
                {
                    json.Flag("ok", true);
                    if (tag != null)
                    {
                        json.Text("etag", Quoted(tag));
                    }

                    NameStored(json, write);
                    context.Respond(200, json.Done());
                    return;
                }

                json.Text("uuid", write.Uuid);
                if (tag != null)
                {
                    json.Text("etag", Quoted(tag));
                }

                NameStored(json, write);
                context.Respond(Created, json.Done());
                return;
            }

            if (write.IsPreconditionFailed)
            {
                // Not retried and not a conflict: the node is there and holds something other
                // than what the request was written against, and only reading it again shows what.
                PreconditionFailed(context);
                return;
            }

            if (write.Word != null)
            {
                // The change would leave the database's recycle bin with no record in a store
                // that takes none, for want of room or because it is held back, `STORE.md` §619:
                // taken back, and answered the store's word as a client's write into the store is,
                // §656.
                context.Respond(503, HttpResponse.ErrorBody(write.Word));
                return;
            }

            if (write.IsBusy)
            {
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                return;
            }

            if (write.IsUnsaved)
            {
                // The change was made and is not on the disk. Answered as this plugin's own
                // failure, because it is one: every other refusal here is the rules or the caller,
                // and reporting it as `404` told a client its request had nowhere to go while the
                // database held the change. A retry then made a second one.
                context.Respond(500, HttpResponse.ErrorBody("not saved"));
                return;
            }

            if (write.IsUnverified)
            {
                // The change was made and saved, and the file KeePass hashed back afterwards is
                // not the one it wrote. Told apart from `not saved` because the two mean opposite
                // things about what is left behind: that one has been taken back out, and this
                // one has not, because nothing knows whether the file holds it. A client that
                // treated them alike would retry over a write that may already be there.
                context.Respond(500, HttpResponse.ErrorBody("not verified"));
                return;
            }

            if (write.IsFailed)
            {
                // Nothing was changed: the database closed under the request, KeePass answered
                // the attempt with an error, or the vault was handed a name the routing table
                // never lets through. Answered as this plugin's own failure for the reason the one
                // above is, and it was the same defect: a caller was told its request had nowhere
                // to go, which is what an absent node and a refused one are told, so an operator
                // was sent to look at rules and identifiers over a database that had simply gone.
                //
                // **A database that locked or closed while the request waited is `503 locked`**,
                // as the router answers a read that finds it locked. The handler reads nothing
                // before the write does, so the write is where a lock landing behind the router
                // is found, and a client told `500` there would report a defect where the
                // request only has to be sent again once the database is open.
                if (!ServedDatabase.TryAnswerLocked(context))
                {
                    context.Respond(500, HttpResponse.ErrorBody("internal error"));
                }

                return;
            }

            if (write.IsConflict)
            {
                // A word of its own for an identifier held already, because a client sending again
                // a create it never saw answered is asking exactly whether an earlier try landed,
                // and any other conflict tells it the body can never be made. Another word for an
                // icon that is not there, which is no name taken.
                context.Respond(409, HttpResponse.ErrorBody(
                    write.IsAlreadyCreated ? AlreadyCreatedError : write.IsNoIcon ? NoIconError : "conflict"));
                return;
            }

            if (write.Lacking.HasValue)
            {
                Lacking(context, write.Lacking.Value);
                return;
            }

            Unreachable(context);
        }
    }
}
