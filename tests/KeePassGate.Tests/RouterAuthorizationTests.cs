using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The router authorizing, which is what makes a rule mean something to a request.
    /// </summary>
    /// <remarks>
    /// The refusals are the subject. A permitted request is the handler's business. The router
    /// decides whether the handler runs at all, what a refused caller is told, and what a route
    /// that forgot about authorization costs.
    /// </remarks>
    [TestFixture]
    public sealed class RouterAuthorizationTests
    {
        /// <summary>
        /// The keys the authorities here are made over, minted once for the fixture: a test
        /// that writes into its database or sets what it answers takes an authority of its own
        /// over them, `Afresh`, and every other test only issues a certificate from them.
        /// </summary>
        private TestAuthority _minted;

        [OneTimeSetUp]
        public void MintTheAuthority()
        {
            _minted = TestAuthority.New();
        }

        [OneTimeTearDown]
        public void LetTheAuthorityGo()
        {
            _minted.Dispose();
        }

        private const string Document =
            "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
            "\"/entries/{uuid}\":{\"get\":{\"operationId\":\"readEntry\",\"x-kpg-verb\":\"read\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
            "\"head\":{\"operationId\":\"headEntry\",\"x-kpg-verb\":\"read\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}}}}";

        /// <summary>The same document with an operation that governs nothing, which is `none`.</summary>
        private const string Governs =
            "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
            "\"/gate/status\":{\"get\":{\"operationId\":\"getStatus\",\"x-kpg-verb\":\"none\"," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
            "\"head\":{\"operationId\":\"headStatus\",\"x-kpg-verb\":\"none\"," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}}}}";

        private RecordingAudit _audit;
        private RecordingGateLog _log;
        private List<string> _reached;
        private IAclNode _node;

        [SetUp]
        public void SetUp()
        {
            _audit = new RecordingAudit();
            _log = new RecordingGateLog();
            _reached = new List<string>();
            _node = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
        }

        [Test]
        public void A_client_the_rules_permit_reaches_the_handler()
        {
            var context = Ask(Paired("reader"));

            Assert.That(context.Status, Is.EqualTo(200));
            Assert.That(_reached, Is.EqualTo(new[] { "readEntry" }));
        }

        [Test]
        public void A_client_the_rules_refuse_never_reaches_it()
        {
            var context = Ask(Paired("nobody"));

            Assert.That(_reached, Is.Empty, "the handler did not run, so nothing was read to be discarded");
            Assert.That(context.Status, Is.EqualTo(404));
        }

        [Test]
        public void A_node_that_is_not_there_and_one_that_may_not_be_reached_answer_the_same()
        {
            // Telling them apart would let a client that may reach nothing map the database by
            // asking, one identifier at a time, which is exactly what `list` exists to withhold.
            var refused = Ask(Paired("nobody"));

            _node = null;
            var absent = Ask(Paired("reader"));

            Assert.That(absent.Status, Is.EqualTo(refused.Status));
            Assert.That(absent.Json, Is.EqualTo(refused.Json));
        }

        [Test]
        public void The_operator_is_told_the_difference_even_though_the_caller_is_not()
        {
            Ask(Paired("nobody"));

            _node = null;
            Ask(Paired("reader"));

            Assert.That(_audit.Entries.Count, Is.EqualTo(2));
            Assert.That(_audit.Entries[0].Node, Is.EqualTo("an entry"));
            Assert.That(_audit.Entries[0].Reason, Does.Contain("no rule anywhere grants it"));
            Assert.That(_audit.Entries[0].RemovedProfiles, Is.Null,
                "a client holding no removed profile is refused by the rules, and the line names no profile");
            Assert.That(_audit.Entries[1].Node, Is.Null);
            Assert.That(_audit.Entries[1].Reason, Does.Contain("nothing to decide"));
        }

        [TestCase("lost", "a rule here was lost", "a group")]
        [TestCase("out of form", "a rule here could not be read", "a group")]
        [TestCase("made apart", "rules here made apart do not all grant it", "a group")]
        [TestCase("limited", "a limit here does not let it through", "a group")]
        [TestCase("lost switch", "a rule here was lost", "a group")]
        [TestCase("refusing switch", "a rule here refuses anything it does not name", "a group")]
        public void A_refusal_the_store_s_rules_make_is_written_down_where_it_was_made_and_answered_as_an_absent_node(
            string how, string reason, string decidedAt)
        {
            // The operator is told the reason and the node the walk ended at, and the caller is
            // told what a node that is not there is answered with, whichever way the rules refused.
            var group = TestNode.Root("root").Granting("reader", AclVerb.Read, AclVerb.Update).Child("a group");
            switch (how)
            {
                case "lost":
                    group.Holding(Rules.Stored(("reader", null)));
                    break;
                case "out of form":
                    group.Holding(Rules.Stored(("reader", "row:UR")));
                    break;
                case "made apart":
                    group.Holding(Rules.Stored(("reader", "row:U"), ("reader", "row:R")));
                    break;
                case "limited":
                    group.Holding(Rules.Stored(("reader", "off:U")));
                    break;
                case "refusing switch":
                    group.Holding(Rules.Stored((null, "sw:deny")));
                    break;
                default:
                    group.Holding(Rules.Stored((null, null)));
                    break;
            }

            _node = group.Child("an entry");
            var refused = Ask(Paired("reader"));
            _node = null;
            var absent = Ask(Paired("reader"));

            Assert.That(_reached, Is.Empty);
            Assert.That(refused.Status, Is.EqualTo(404));
            Assert.That(refused.Json, Is.EqualTo(absent.Json));
            var line = _audit.Entries[0];
            Assert.That(line.Permitted, Is.False);
            Assert.That(line.Node, Is.EqualTo("an entry"));
            Assert.That(line.Reason, Is.EqualTo(reason));
            Assert.That(line.DecidedAt, Is.EqualTo(decidedAt));
        }

        [Test]
        public void A_certificate_this_authority_issued_and_refused_is_written_down_by_its_key()
        {
            // A revoked client still trying. It is answered what every caller without an
            // admission is answered, and the operator who revoked it can see it keep asking.
            ClientIdentity refused;
            using (var certificate = _minted.IssueClientToRead("agent-fictitious"))
            {
                refused = ClientIdentity.Refused("d1e2f3", certificate, "no admission of this certificate is in force");
            }

            var context = Ask(refused);

            Assert.That(context.Status, Is.EqualTo(401));
            Assert.That(_reached, Is.Empty);

            var recorded = _audit.Entries.Single();
            Assert.That(recorded.Permitted, Is.False);
            Assert.That(recorded.AdmissionKey, Is.EqualTo(refused.AdmissionKey));
            Assert.That(recorded.OperationId, Is.EqualTo("readEntry"));
            Assert.That(recorded.Node, Is.Null);
            Assert.That(recorded.Reason, Is.EqualTo("no admission of this certificate is in force"));
        }

        [Test]
        public void A_caller_that_proved_nothing_is_not_written_down()
        {
            // Nobody the operator issued, so a line would name nobody, and anybody who reaches the
            // port could grow the file with them.
            var context = Ask(ClientIdentity.Stranger("d1e2f3"));

            Assert.That(context.Status, Is.EqualTo(401));
            Assert.That(_audit.Entries, Is.Empty);
        }

        [Test]
        public void A_profile_taken_off_the_list_grants_nothing_while_its_rule_stays()
        {
            // The rule for `reader` is still on the node and the record still names it. The list
            // does not any more, so the client the router is handed holds nothing and the rule
            // answers about nobody.
            using (var authority = _minted.Afresh())
            using (var certificate = authority.IssueClientToRead("agent-fictitious", "reader"))
            {
                authority.Admit(certificate, "reader");
                Assume.That(Ask(ClientCredentials.For(certificate, authority, _log)).Status, Is.EqualTo(200));

                authority.Forget("reader");
                var removed = Ask(ClientCredentials.For(certificate, authority, _log));

                Assert.That(removed.Status, Is.EqualTo(404));
                Assert.That(_reached, Is.EqualTo(new[] { "readEntry" }), "the handler ran the first time only");
                Assert.That(_audit.Entries[_audit.Entries.Count - 1].Permitted, Is.False);
                Assert.That(_audit.Entries[_audit.Entries.Count - 1].Reason, Is.EqualTo(AccessCheck.ProfileRemoved),
                    "the line gives the removed profile as the reason, not the rules");
                Assert.That(_audit.Entries[_audit.Entries.Count - 1].RemovedProfiles, Is.EqualTo(new[] { "reader" }));
                Assert.That(_audit.Entries[0].RemovedProfiles, Is.Null, "and a permitted line names no profile");

                authority.KnownProfiles = new[] { "reader" };
                Assert.That(Ask(ClientCredentials.For(certificate, authority, _log)).Status, Is.EqualTo(200),
                    "and naming it again is the whole of the undo");
            }
        }

        [Test]
        public void Records_that_could_not_be_listed_leave_an_admitted_client_busy_rather_than_a_stranger()
        {
            // A stranger is told to pair, and this client is admitted: what failed was the
            // listing, for as long as a write on KeePass's thread took.
            using (var authority = _minted.Afresh())
            using (var certificate = authority.IssueClientToRead("agent-fictitious", "reader"))
            {
                authority.Admit(certificate, "reader");
                authority.AdmissionThrows = new VaultUnsettled("the admission records could not be listed");

                var identity = ClientCredentials.For(certificate, authority, _log);

                Assert.That(identity.IsPaired, Is.False);
                Assert.That(identity.UnavailableError, Is.EqualTo("busy"));

                authority.AdmissionThrows = null;
                Assert.That(ClientCredentials.For(certificate, authority, _log).IsPaired, Is.True);
            }
        }

        [Test]
        public void A_permitted_request_is_written_down_as_well_as_a_refused_one()
        {
            Ask(Paired("reader"));

            var recorded = _audit.Entries.Single();

            Assert.That(recorded.Permitted, Is.True);
            Assert.That(recorded.OperationId, Is.EqualTo("readEntry"));
        }

        [Test]
        public void The_rules_are_asked_before_the_body_is_read()
        {
            // The same ordering argument as the pairing guard. A body checked first would let a
            // caller that may reach nothing learn whether its body would have been accepted.
            var document =
                "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
                "\"/entries/{uuid}\":{\"post\":{\"operationId\":\"writeEntry\",\"x-kpg-verb\":\"update\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
                "\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{\"schema\":" +
                "{\"type\":\"object\",\"required\":[\"title\"],\"additionalProperties\":false," +
                "\"properties\":{\"title\":{\"type\":\"string\"}}}}}}," +
                "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"},\"500\":{\"description\":\"u\"}}}}}}";

            var router = Router(SpecDocument.Parse(document), "writeEntry");
            var context = Context("POST", "/entries/7b1c", Paired("nobody"), "{\"nonsense\":1}");

            router.Handle(context);

            Assert.That(context.Status, Is.EqualTo(404), "not 400: the body was never looked at");
        }

        [Test]
        public void An_operation_that_declares_a_verb_and_names_no_node_stops_the_plugin_loading()
        {
            // The whole arrangement, one level along from the verb itself. A route that nothing can
            // authorize would serve exactly as though everything were permitted.
            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", Nothing },
                    { "headEntry", Nothing },
                },
                null,
                new Dictionary<string, NodeSelector>(),
                new AccessCheck(_audit)));

            Assert.That(raised.Message, Does.Contain("nothing names the node it is about"));
        }

        [Test]
        public void An_operation_that_declares_a_verb_with_nothing_to_authorize_with_stops_it_too()
        {
            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", Nothing },
                    { "headEntry", Nothing },
                }));

            Assert.That(raised.Message, Does.Contain("nothing to authorize with"));
        }

        [Test]
        public void Naming_a_node_for_an_operation_that_governs_nothing_stops_it_as_well()
        {
            // A selector nothing consults reads as authorization that is happening and is not,
            // which is worse than none at all.
            var document = Document.Replace("\"read\"", "\"none\"");

            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", Nothing },
                    { "headEntry", Nothing },
                },
                null,
                new Dictionary<string, NodeSelector> { { "readEntry", context => _node } },
                new AccessCheck(_audit)));

            Assert.That(raised.Message, Does.Contain("nothing would ever ask about"));
        }

        [Test]
        public void A_head_asking_about_another_node_than_its_own_get_stops_it_as_well()
        {
            // A decision is made of three things, and this is the third. The document holds
            // the verb and the switch together and `Assert` holds the handler, so what is
            // left is the node: a head asking about another one would put this one's rule to
            // that one's existence.
            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", Nothing },
                    { "headEntry", Nothing },
                },
                null,
                new Dictionary<string, NodeSelector>
                {
                    { "readEntry", context => _node },
                    { "headEntry", context => _node },
                },
                new AccessCheck(_audit)));

            Assert.That(raised.Message, Does.Contain("asks about a different node"));
        }

        [Test]
        public void A_node_named_for_an_operation_nobody_declared_stops_it_as_well()
        {
            NodeSelector node = context => _node;

            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", Nothing },
                    { "headEntry", Nothing },
                },
                null,
                new Dictionary<string, NodeSelector>
                {
                    { "readEntry", node },
                    { "headEntry", node },
                    { "readEverything", node },
                },
                new AccessCheck(_audit)));

            Assert.That(raised.Message, Does.Contain("readEverything"));
        }

        [Test]
        public void An_operation_that_governs_nothing_is_never_written_down()
        {
            // The status route reads nothing and pairing is authorized by a person reading a
            // dialog, so there is no question to ask and nothing to record about one. An audit full
            // of "nothing to decide" would bury the lines that matter.
            //
            // Through this fixture's own router rather than the plugin's, because the plugin's is
            // built with an audit of its own: asserting that this one stayed empty while the router
            // wrote to another would be an assertion that cannot fail.
            OperationHandler status = answer => { _reached.Add("getStatus"); answer.Respond(200, "{}"); };

            var router = new SpecRouter(
                SpecDocument.Parse(Governs),
                new Dictionary<string, OperationHandler>
                {
                    { "getStatus", status },
                    { "headStatus", status },
                },
                null,

                // No node selector, because an operation that governs nothing may not name one:
                // the router refuses to be built that way, which is the assertion this leans on.
                new Dictionary<string, NodeSelector>(),
                new AccessCheck(_audit));
            var context = Context("GET", "/gate/status", Paired("reader"), null);

            router.Handle(context);

            Assert.That(context.Status, Is.EqualTo(200));
            Assert.That(_reached, Does.Contain("getStatus"), "the handler ran, so there was a request to record");
            Assert.That(_audit.Entries, Is.Empty);
        }

        [Test]
        public void A_database_that_moved_while_the_node_was_being_chosen_answers_busy()
        {
            // The selector reads the tree before any handler runs, so it meets the same moving
            // database a handler does. Answering that hop differently turned somebody typing in
            // KeePass into a 500 for whoever happened to be reading at the time.
            var context = Context("GET", "/entries/7b1c", Paired("reader"), null);

            Moving(whileChoosing: true, whileHandling: false).Handle(context);

            Assert.That(context.Status, Is.EqualTo(503));
            Assert.That(context.Json, Does.Contain("busy"));
            Assert.That(_reached, Is.Empty, "the node was never decided, so nothing was dispatched");
        }

        [Test]
        public void A_database_that_moved_while_the_handler_read_it_answers_busy_as_well()
        {
            // The hop the catch always covered, pinned beside the one it did not: what a client
            // is told must not depend on which read the tree happened to move under.
            var context = Context("GET", "/entries/7b1c", Paired("reader"), null);

            Moving(whileChoosing: false, whileHandling: true).Handle(context);

            Assert.That(context.Status, Is.EqualTo(503));
            Assert.That(context.Json, Does.Contain("busy"));
        }

        [Test]
        public void A_handler_that_fails_leaves_the_line_of_its_decision_behind()
        {
            // The rules permitted it and the operator is owed the line, whatever became of the
            // answer.
            var context = Context("GET", "/entries/7b1c", Paired("reader"), null);

            Assert.Throws<InvalidOperationException>(
                () => Moving(false, true, new InvalidOperationException("handler exploded")).Handle(context));

            Assert.That(_audit.Entries.Single().Permitted, Is.True);
        }

        [Test]
        public void Neither_of_them_is_counted_against_the_plugin_as_a_defect()
        {
            // Through a whole conversation, because the incident is recorded above the router:
            // `GateConversation` counts anything escaping as this plugin's own fault and answers
            // 500. A tree moving is somebody using KeePass, so the count has to stay where it was,
            // and the caller has to get the 503 `PyKeePassGate` reports as `GateBusy` rather than
            // the refusal every other status becomes there.
            var routers = new[]
            {
                Moving(whileChoosing: true, whileHandling: false),
                Moving(whileChoosing: false, whileHandling: true),
            };

            foreach (var moving in routers)
            {
                var incidents = new GateIncidents(_log);
                var stream = new ConversationStream("GET /entries/7b1c HTTP/1.1\r\nHost: gate\r\n\r\n");

                GateConversation.Serve(
                    stream, Paired("reader"), moving, new GateOptions(), _log, null, incidents);

                Assert.That(incidents.Count, Is.EqualTo(0), "nothing here is a defect in this plugin");
                Assert.That(stream.Status, Is.EqualTo(503));
                Assert.That(stream.Body, Does.Contain("busy"));
            }
        }

        /// <summary>
        /// The exception a read raises when KeePass's thread could not be held still for it.
        /// </summary>
        private static VaultUnsettled Unsettled()
        {
            return new VaultUnsettled("KeePass's thread could not be held still for a read");
        }

        /// <summary>
        /// A router over `readEntry` whose two reads of the tree can each be made to give up, so
        /// that a test can choose which hop meets a database that would not hold still.
        /// </summary>
        private SpecRouter Moving(bool whileChoosing, bool whileHandling, Exception handling = null)
        {
            OperationHandler handler = context =>
            {
                if (whileHandling)
                {
                    throw handling ?? Unsettled();
                }

                _reached.Add("readEntry");
                context.Respond(200, "{}");
            };

            NodeSelector node = context =>
            {
                if (whileChoosing)
                {
                    throw Unsettled();
                }

                return _node;
            };

            return new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler>
                {
                    { "readEntry", handler },
                    { "headEntry", handler },
                },
                null,
                new Dictionary<string, NodeSelector>
                {
                    { "readEntry", node },
                    { "headEntry", node },
                },
                new AccessCheck(_audit));
        }

        /// <summary>A route that changes an entry and a route that removes it.</summary>
        private const string Changing =
            "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
            "\"/entries/{uuid}\":{\"put\":{\"operationId\":\"updateEntry\",\"x-kpg-verb\":\"update\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{\"schema\":" +
            "{\"type\":\"object\",\"required\":[\"title\"],\"additionalProperties\":false," +
            "\"properties\":{\"title\":{\"type\":\"string\"}}}}}}," +
            "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"},\"500\":{\"description\":\"u\"}}}," +
            "\"delete\":{\"operationId\":\"deleteEntry\",\"x-kpg-verb\":\"delete\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"responses\":{\"200\":{\"description\":\"o\"},\"500\":{\"description\":\"u\"}}}}}}";

        [TestCase("editor", 200)]
        [TestCase("nobody", 404)]
        public void A_change_s_first_asking_takes_a_single_hold(string profile, int status)
        {
            // A lookup and a walk up the rules are each a hold of their own where nothing holds
            // KeePass's thread already, so a change asked about a step at a time would hold it
            // once for each step, with room between them for whatever the operator does next.
            var vault = new FakeVault();
            var walks = new List<string>();
            var entry = Walked(vault, walks, Tree().Child("a group").Child("an entry"));

            var context = Change(vault, entry, "PUT", Paired(profile));

            Assert.That(context.Status, Is.EqualTo(status), context.Json);
            Assert.That(walks, Is.EqualTo(new[] { "an entry" }));
            Assert.That(vault.HeldReads, Is.EqualTo(1), "the lookup and the walk are of a single hold");
            Assert.That(_audit.Entries.Single().Permitted, Is.EqualTo(status == 200));
        }

        [TestCase(false, 200, "root")]
        [TestCase(true, 404, "an entry")]
        public void A_removal_s_two_sides_are_asked_in_that_hold(bool narrowed, int status, string decidedAt)
        {
            // A removal asks the group the node leaves and the node itself, a walk from each, and
            // both walks are of the hold the node was found in. Narrowed, the node's own rule
            // refuses what the rule above it allows, so the second walk is the walk that answers.
            var vault = new FakeVault();
            var walks = new List<string>();
            var node = Tree().Child("a group").Child("an entry");
            if (narrowed)
            {
                node.Granting("editor", AclVerb.Read);
            }

            var context = Change(vault, Walked(vault, walks, node), "DELETE", Paired("editor"));

            Assert.That(context.Status, Is.EqualTo(status), context.Json);
            Assert.That(walks, Is.EqualTo(new[] { "a group", "an entry" }));
            Assert.That(vault.HeldReads, Is.EqualTo(1), "the lookup and both sides are of a single hold");

            var line = _audit.Entries.Single();
            Assert.That(line.Permitted, Is.EqualTo(status == 200));
            Assert.That(line.DecidedAt, Is.EqualTo(decidedAt));
        }

        [TestCase("editor")]
        [TestCase("nobody")]
        public void A_first_asking_whose_hold_did_not_last_answers_busy_with_its_line_kept(string profile)
        {
            // A decision made in a hold that KeePass's thread was let go under is no answer, a
            // refusal no more than a permission: the request is told to come again. It is still a
            // decision, so its line is written, as a read's is.
            var vault = new FakeVault { Lapses = true };
            var entry = Walked(vault, new List<string>(), Tree().Child("a group").Child("an entry"));

            var context = Change(vault, entry, "PUT", Paired(profile));

            Assert.That(context.Status, Is.EqualTo(503), context.Json);
            Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
            Assert.That(_reached, Is.Empty);

            var line = _audit.Entries.Single();
            Assert.That(line.OperationId, Is.EqualTo("updateEntry"));
            Assert.That(line.Permitted, Is.EqualTo(profile == "editor"));
            Assert.That(_log.Warnings.Single().Message, Does.StartWith("updateEntry was answered busy: "));
        }

        [Test]
        public void A_first_asking_whose_hold_cannot_be_taken_answers_busy_with_nothing_decided()
        {
            // The node is found and walked with no hold of its own, so the only hold refused is
            // the hold the router takes around the asking.
            var vault = new FakeVault { RefusesHolds = true };
            var entry = Tree().Child("a group").Child("an entry");

            var context = Change(vault, request => entry, "PUT", Paired("editor"));

            Assert.That(context.Status, Is.EqualTo(503), context.Json);
            Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
            Assert.That(_reached, Is.Empty);
            Assert.That(_audit.Entries, Is.Empty);
            Assert.That(_log.Warnings.Single().Message, Does.StartWith("updateEntry was answered busy: "));
        }

        /// <summary>A root granting `editor` the change and the removal both.</summary>
        private static TestNode Tree()
        {
            return TestNode.Root("root").Granting("editor", AclVerb.Update, AclVerb.Delete);
        }

        /// <summary>
        /// Asks for a change of the node given, through a router that finds it as the vault finds
        /// a node: in a hold of its own, unless it is asked inside a hold already.
        /// </summary>
        private GateContext Change(FakeVault vault, IAclNode node, string method, ClientIdentity client)
        {
            return Change(vault, request => vault.Held(() => node), method, client);
        }

        /// <summary>Asks for a change, through a router that finds its node as told.</summary>
        private GateContext Change(FakeVault vault, NodeSelector found, string method, ClientIdentity client)
        {
            OperationHandler handler = request =>
            {
                _reached.Add(request.Method);
                request.Respond(200, "{}");
            };

            var router = new SpecRouter(
                SpecDocument.Parse(Changing),
                new Dictionary<string, OperationHandler> { { "updateEntry", handler }, { "deleteEntry", handler } },
                null,
                new Dictionary<string, NodeSelector> { { "updateEntry", found }, { "deleteEntry", found } },
                new AccessCheck(_audit));

            var body = method == "PUT" ? "{\"title\":\"an invented title\"}" : null;
            var context = Context(method, "/entries/7b1c", client, body);
            new ServedDatabase(vault, null, _log).PutOn(context);

            router.Handle(context);
            return context;
        }

        /// <summary>The node given, and every node above it, walked as the vault's nodes are.</summary>
        private static IAclNode Walked(FakeVault vault, List<string> walks, TestNode node)
        {
            return new VaultNode(node, vault, walks);
        }

        /// <summary>
        /// A node of a tree that is not a database, whose walks are held as the vault holds a
        /// read, each noted by the name of the node it starts from.
        /// </summary>
        private sealed class VaultNode : IAclNode
        {
            private readonly TestNode _node;
            private readonly FakeVault _vault;
            private readonly List<string> _walks;

            public VaultNode(TestNode node, FakeVault vault, List<string> walks)
            {
                _node = node;
                _vault = vault;
                _walks = walks;
            }

            /// <summary>The rules of the node it walks for.</summary>
            public NodeRule Rule
            {
                get { return _node.Rule; }
            }

            public IAclNode Parent
            {
                get
                {
                    var parent = _node.Parent as TestNode;
                    return parent == null ? null : new VaultNode(parent, _vault, _walks);
                }
            }

            public string Name
            {
                get { return _node.Name; }
            }

            public T Held<T>(Func<T> walk)
            {
                _walks.Add(_node.Name);
                return _vault.Held(walk);
            }
        }

        /// <summary>A route asking what a client may do at an entry, which declares `any`.</summary>
        private const string Asking =
            "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
            "\"/entries/{uuid}/access\":{\"get\":{\"operationId\":\"getEntryAccess\",\"x-kpg-verb\":\"any\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
            "\"head\":{\"operationId\":\"headEntryAccess\",\"x-kpg-verb\":\"any\",\"parameters\":[{\"name\":\"uuid\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
            "\"responses\":{\"200\":{\"description\":\"o\"}}}}}}";

        [Test]
        public void A_question_about_every_verb_reaches_its_handler_with_what_each_profile_is_granted()
        {
            _node = TestNode.Root("root").Granting("reader", AclVerb.Read, AclVerb.List).Child("an entry");
            IReadOnlyList<KeyValuePair<string, AclGrant>> handed = null;

            var context = AskAbout(Paired("reader", "editor"), found => handed = found);

            Assert.That(context.Status, Is.EqualTo(200));
            Assert.That(
                handed.Select(grant => grant.Key + " " + VerbMask.Of(grant.Value)),
                Is.EqualTo(new[] { "reader .R...L..", "editor ........" }));
        }

        [Test]
        public void A_question_about_every_verb_no_profile_is_granted_anything_for_is_refused_as_absent()
        {
            var refused = AskAbout(Paired("nobody"), found => _reached.Add("getEntryAccess"));

            _node = null;
            var absent = AskAbout(Paired("reader"), found => _reached.Add("getEntryAccess"));

            Assert.That(_reached, Is.Empty, "neither reached the handler");
            Assert.That(refused.Status, Is.EqualTo(404));
            Assert.That(refused.Json, Is.EqualTo(absent.Json), "and the two get the same answer");
        }

        [Test]
        public void A_question_about_every_verb_is_written_down_as_a_decision_is()
        {
            AskAbout(Paired("reader"), found => { });
            AskAbout(Paired("nobody"), found => { });

            Assert.That(_audit.Entries.Select(line => line.OperationId),
                Is.EqualTo(new[] { "getEntryAccess", "getEntryAccess" }));
            Assert.That(_audit.Entries.Select(line => line.Permitted), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void A_question_about_one_verb_is_handed_no_grants()
        {
            // Only `any` answers with what a caller holds. A read answers with what the entry holds,
            // and a handler that found grants on it could mistake them for its own question's.
            object found = "nothing looked";
            object sealedFound = "nothing looked";
            OperationHandler handler = context =>
            {
                context.Items.TryGetValue(SpecRouter.GrantsItem, out found);
                context.Items.TryGetValue(SpecRouter.SealedItem, out sealedFound);
                context.Respond(200, "{}");
            };
            NodeSelector node = context => _node;

            var router = new SpecRouter(
                SpecDocument.Parse(Document),
                new Dictionary<string, OperationHandler> { { "readEntry", handler }, { "headEntry", handler } },
                null,
                new Dictionary<string, NodeSelector> { { "readEntry", node }, { "headEntry", node } },
                new AccessCheck(_audit));

            var asked = Context("GET", "/entries/7b1c", Paired("reader"), null);
            router.Handle(asked);

            Assert.That(asked.Status, Is.EqualTo(200));
            Assert.That(found, Is.Null);
            Assert.That(sealedFound, Is.Null, "nor whether the node is sealed");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_question_about_every_verb_reaches_its_handler_with_the_node_s_own_seal(bool refuses)
        {
            // Beside the grants and from the same decision: the node's own box, and not the box of
            // the group above it, which refuses here whichever way the node's own is set.
            var group = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("a group").Sealing("reader", AclVerb.Read);
            _node = group.Child("an entry").Holding(Rules.Node(refuses, ("reader", "L")));
            object handed = null;
            OperationHandler handler = request =>
            {
                request.Items.TryGetValue(SpecRouter.SealedItem, out handed);
                request.Respond(200, "{}");
            };
            NodeSelector node = request => _node;

            var router = new SpecRouter(
                SpecDocument.Parse(Asking),
                new Dictionary<string, OperationHandler> { { "getEntryAccess", handler }, { "headEntryAccess", handler } },
                null,
                new Dictionary<string, NodeSelector> { { "getEntryAccess", node }, { "headEntryAccess", node } },
                new AccessCheck(_audit));

            var context = Context("GET", "/entries/7b1c/access", Paired("reader"), null);
            router.Handle(context);

            Assert.That(context.Status, Is.EqualTo(200));
            Assert.That(handed, Is.EqualTo(refuses));
        }

        [Test]
        public void A_question_about_every_verb_with_no_node_stops_the_plugin_loading()
        {
            // The same as any verb: a question asked of the rules needs a node to ask it about.
            OperationHandler handler = context => context.Respond(200, "{}");

            var raised = Assert.Throws<InvalidOperationException>(() => new SpecRouter(
                SpecDocument.Parse(Asking),
                new Dictionary<string, OperationHandler>
                {
                    { "getEntryAccess", handler },
                    { "headEntryAccess", handler },
                },
                null,
                null,
                new AccessCheck(_audit)));

            Assert.That(raised.Message, Does.Contain("getEntryAccess declares any"));
        }

        /// <summary>
        /// Asks the `any` route about the entry under test, handing the handler what the router
        /// left for it.
        /// </summary>
        private GateContext AskAbout(ClientIdentity client, Action<IReadOnlyList<KeyValuePair<string, AclGrant>>> handed)
        {
            OperationHandler handler = request =>
            {
                object found;
                request.Items.TryGetValue(SpecRouter.GrantsItem, out found);
                handed(found as IReadOnlyList<KeyValuePair<string, AclGrant>>);
                request.Respond(200, "{}");
            };
            NodeSelector node = request => _node;

            var router = new SpecRouter(
                SpecDocument.Parse(Asking),
                new Dictionary<string, OperationHandler>
                {
                    { "getEntryAccess", handler },
                    { "headEntryAccess", handler },
                },
                null,
                new Dictionary<string, NodeSelector>
                {
                    { "getEntryAccess", node },
                    { "headEntryAccess", node },
                },
                new AccessCheck(_audit));

            var context = Context("GET", "/entries/7b1c/access", client, null);
            router.Handle(context);
            return context;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_frozen_store_is_answered_frozen_by_the_operations_through_which_a_client_writes_into_it_and_by_no_other(bool frozen)
        {
            // `STORE.md` §656, over every operation the routing document declares: the guard of
            // each, asked of a request that reached it, answers `503 frozen` for each operation
            // that section lists, and every other operation has no guard of the store's, so it
            // answers as over a store with room.
            using (var target = _minted.Afresh())
            using (var book = new KeePassGate.Pairing.InvitationBook(TimeSpan.FromMinutes(10), null, _log))
            {
                target.IsFrozen = frozen;
                var guards = GateOperations.Guards(
                    new KeePassGate.Pairing.PairingHandler(book, null, null, _log),
                    new KeePassGate.Pairing.RenewalHandler(FakeRenewalApproval.Approving(), new KeePassGate.Pairing.SessionRefusals(), null, _log));
                var connection = new KeePassGate.Pairing.PairingConnection(
                    book.Invite(target.DatabaseId), target, new byte[32], new byte[KeePassGate.Gate.SniName.NonceLength], "127.0.0.1:60001");
                var pairing = new[] { GateOperations.PairHello, GateOperations.PairRequest };

                var refused = new List<string>();
                foreach (var operation in GateOperations.Document.Operations)
                {
                    KeePassGate.Spec.OperationGuard guard;
                    if (!guards.TryGetValue(operation.OperationId, out guard))
                    {
                        continue;
                    }

                    var pairs = pairing.Contains(operation.OperationId);
                    var context = Context(operation.Method, "/", pairs ? ClientIdentity.Stranger(target.DatabaseId) : Paired("reader"), null);
                    if (pairs)
                    {
                        connection.PutOn(context);
                    }

                    new ServedDatabase(null, target).PutOn(context);
                    if (!guard(context))
                    {
                        refused.Add(operation.OperationId);
                        Assert.That(context.Status, Is.EqualTo(503), operation.OperationId);
                        Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("frozen")), operation.OperationId);
                    }
                }

                Assert.That(
                    refused,
                    frozen
                        ? Is.EquivalentTo(new[] { GateOperations.PairHello, GateOperations.PairRequest, GateOperations.RenewCertificate, GateOperations.RevokeCertificate })
                        : Is.Empty);
            }
        }

        [Test]
        public void A_write_into_the_store_on_a_request_with_no_database_served_is_refused()
        {
            // Every connection carries the database it is served from, so a request without one
            // is the plugin failing: the guard refuses it as the handlers behind it do, and never
            // answers it as a store with room.
            var context = Context("DELETE", "/gate/certificate", Paired("reader"), null);

            Assert.That(KeePassGate.Pipeline.FrozenStore.Writable(context), Is.False);
            Assert.That(context.Status, Is.EqualTo(500));
            Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("internal error")));
        }

        private GateContext Ask(ClientIdentity client)
        {
            var router = Router(SpecDocument.Parse(Document), "readEntry", "headEntry");
            var context = Context("GET", "/entries/7b1c", client, null);

            router.Handle(context);
            return context;
        }

        /// <summary>
        /// A router over the named operations, each reaching the same handler and asking about
        /// the same node. That is what a get and its head are: two declarations, one handler,
        /// and so one answer to which node a request there is about.
        /// </summary>
        private SpecRouter Router(SpecDocument document, params string[] operationIds)
        {
            // One handler and one selector across the lot, because what is passed here is an
            // operation and the head that answers for it, and the router refuses a pair that
            // reaches two of either. The name recorded is the first, which is the get: it is
            // the only one these tests ever ask for.
            var named = operationIds[0];
            OperationHandler handler = context => { _reached.Add(named); context.Respond(200, "{}"); };
            NodeSelector node = context => _node;

            var handlers = new Dictionary<string, OperationHandler>();
            var nodes = new Dictionary<string, NodeSelector>();

            foreach (var operationId in operationIds)
            {
                handlers.Add(operationId, handler);
                nodes.Add(operationId, node);
            }

            return new SpecRouter(document, handlers, null, nodes, new AccessCheck(_audit));
        }

        private static void Nothing(IGateContext context)
        {
        }

        private ClientIdentity Paired(params string[] profiles)
        {
            using (var certificate = _minted.IssueClientToRead("agent-fictitious"))
            {
                return ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), profiles);
            }
        }

        private static GateContext Context(string method, string path, ClientIdentity client, string body)
        {
            var text = body ?? string.Empty;
            var head = new HttpRequestHead(
                method,
                path,
                new Dictionary<string, string>(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                Bodies.LengthOf(text));

            return new GateContext(head, text, client);
        }
    }
}
