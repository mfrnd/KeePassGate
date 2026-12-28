using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The question an operation declaring `any` asks: what each profile may do at a node.
    /// </summary>
    /// <remarks>
    /// Every tree here is invented, and so is every profile name on it, as in the resolver's own
    /// tests: a node's rules name profiles and nothing else.
    /// </remarks>
    [TestFixture]
    public sealed class AclDecideAnyTests
    {
        private static readonly string[] Reader = { "reader" };

        [Test]
        public void Each_profile_is_answered_with_what_its_nearest_rule_grants()
        {
            var entry = TestNode.Root("root")
                .Holding(Rules.Node(false, ("reader", "RLP"), ("editor", "CU")))
                .Child("an entry");

            var decision = AclResolver.DecideAny(entry, new[] { "reader", "editor" });

            Assert.That(decision.Permitted, Is.True);
            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader .R...L.P", "editor C.U....." }),
                "one member per profile, in the order the profiles were given");
            Assert.That(decision.DecidedAt, Is.EqualTo("root"));
        }

        [Test]
        public void One_profile_s_switch_never_completes_another_s_verb()
        {
            // The case one mask per profile exists for. `R` from one rule and `P` from another do
            // not add up to `read` with `protected`, because `P` reaches only the verbs of its own
            // rule, and a union of the two masks would claim that they do.
            var entry = TestNode.Root("root")
                .Holding(Rules.Node(false, ("reader", "R"), ("auditor", "LP")))
                .Child("an entry");
            var both = new[] { "reader", "auditor" };

            var decision = AclResolver.DecideAny(entry, both);

            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader .R......", "auditor .....L.P" }));
            Assert.That(AclResolver.Permits(entry, both, AclVerb.Read, AclReach.Protected), Is.False,
                "and the question of `read` with `protected` agrees");
        }

        [Test]
        public void The_first_grant_or_else_the_first_refusal_is_the_one_reported()
        {
            var below = TestNode.Root("root").Granting("reader", AclVerb.Read)
                .Child("below").Holding(Rules.Stored(("editor", "row:CU"), ("lost", null)));

            Assert.That(AclResolver.DecideAny(below, new[] { "lost", "reader", "editor" }).DecidedAt, Is.EqualTo("root"));
            Assert.That(AclResolver.DecideAny(below, new[] { "lost", "nobody" }).Reason, Is.EqualTo("a rule here was lost"));
            Assert.That(AclResolver.DecideAny(below, new[] { "nobody", "lost" }).Reason, Is.EqualTo("no rule anywhere grants it"));
        }

        [Test]
        public void Two_profiles_granted_the_same_verb_keep_their_own_switches()
        {
            // Both may read; only the auditor's rule covers protected values too. A switch decided
            // over every profile's rules would give the reader's mask a `P` its own rule does not
            // hold, which the case above cannot see, since there the two share no verb.
            var entry = TestNode.Root("root")
                .Holding(Rules.Node(false, ("reader", "RA"), ("auditor", "RP")))
                .Child("an entry");

            var decision = AclResolver.DecideAny(entry, new[] { "reader", "auditor" });

            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader .R....A.", "auditor .R.....P" }));
        }

        [Test]
        public void The_letters_reported_agree_with_the_answer_to_each_question_asked_alone()
        {
            // Through the same walk, so a letter is a question an operation would be permitted and
            // a dot one it would be refused, for every verb, both switches, and every shape of
            // tree the rules have an answer for.
            var root = TestNode.Root("root").Holding(
                Rules.Node(false, ("reader", "RLA"), ("editor", "CUP"), ("cleaner", "SDAP")));
            var nearer = root.Child("nearer").Holding(Rules.Node(false, ("reader", "LP"), ("editor", "")));
            var sealedGroup = root.Child("sealed").Sealing("cleaner", AclVerb.Read, AclVerb.Attachments);
            var broken = root.Child("broken").Holding(Rules.Stored((null, "sw:inherit reader=AL")));
            var switchesOnly = root.Child("switches").Holding(Rules.Node(false, ("reader", "AP")));
            var cut = root.Child("cut").Holding(Rules.Stored(
                ("reader", "off:RA"), ("cleaner", "row:SDA"), ("cleaner", "row:SAP"), (null, "sw:inherit editor=CP reader=RLA")));
            var lost = root.Child("lost").Holding(Rules.Stored(("reader", null), ("editor", "off:CUP")));

            var nodes = new IAclNode[]
            {
                root, root.Child("an entry"), nearer, nearer.Child("an entry"), sealedGroup.Child("an entry"),
                broken.Child("an entry"), switchesOnly, switchesOnly.Child("an entry"), cut, cut.Child("an entry"),
                lost.Child("an entry"),
            };
            var profiles = new[] { "reader", "editor", "cleaner", "nobody" };

            foreach (var node in nodes)
            {
                var masks = AclResolver.DecideAny(node, profiles).Grants
                    .ToDictionary(grant => grant.Key, grant => VerbMask.Of(grant.Value));

                foreach (var profile in profiles)
                {
                    var one = new[] { profile };
                    var where = node.Name + ", " + profile + ": " + masks[profile];

                    foreach (var verb in new[]
                    {
                        AclVerb.Create, AclVerb.Read, AclVerb.Update, AclVerb.Strip, AclVerb.Delete, AclVerb.List,
                    })
                    {
                        Assert.That(
                            masks[profile].IndexOf(VerbMask.LetterOf(verb)) >= 0,
                            Is.EqualTo(AclResolver.Permits(node, one, verb, AclReach.Fields)),
                            where + ", " + AclVerbs.Write(verb));
                    }

                    foreach (var scope in new[] { AclVerb.Attachments, AclVerb.Protected })
                    {
                        var reach = scope == AclVerb.Attachments ? AclReach.Attachments : AclReach.Protected;
                        var reaches = new[] { AclVerb.Create, AclVerb.Read, AclVerb.Update, AclVerb.List }
                            .Any(verb => AclResolver.Permits(node, one, verb, reach));

                        Assert.That(masks[profile].IndexOf(VerbMask.LetterOf(scope)) >= 0, Is.EqualTo(reaches),
                            where + ", " + AclVerbs.Write(scope));
                    }
                }
            }
        }

        [Test]
        public void A_profile_granted_nothing_there_is_answered_as_nothing()
        {
            // Eight dots rather than left out, so the answer names every profile the rules were
            // asked about. One profile granting something is enough for the whole question.
            var entry = TestNode.Root("root").Holding(Rules.Node(false, ("reader", "R"), ("editor", ""))).Child("an entry");

            var decision = AclResolver.DecideAny(entry, new[] { "editor", "reader" });

            Assert.That(decision.Permitted, Is.True);
            Assert.That(Masks(decision), Is.EqualTo(new[] { "editor ........", "reader .R......" }));
        }

        [Test]
        public void The_node_is_asked_alone_as_the_tab_shows_its_rule()
        {
            // The answer is what the rules grant at the node, not what would succeed there: a
            // `delete` the group above refuses is still reported, though removing the node asks
            // that group too, and so is a `strip` on a group, though no operation strips a group.
            var group = TestNode.Root("root").Child("group").Holding(Rules.Node(false, ("cleaner", "S")));
            var entry = group.Child("an entry").Holding(Rules.Node(false, ("cleaner", "D")));

            var atGroup = AclResolver.DecideAny(group, new[] { "cleaner" });
            var atEntry = AclResolver.DecideAny(entry, new[] { "cleaner" });

            Assert.That(atGroup.Permitted, Is.True);
            Assert.That(Masks(atGroup), Is.EqualTo(new[] { "cleaner ...S...." }));
            Assert.That(atEntry.Permitted, Is.True);
            Assert.That(Masks(atEntry), Is.EqualTo(new[] { "cleaner ....D..." }));
        }

        [Test]
        public void Nothing_granted_to_any_profile_is_refused_with_the_first_reason()
        {
            var decision = AclResolver.DecideAny(TestNode.Root("root").Child("an entry"), Reader);

            Assert.That(decision.Permitted, Is.False);
            Assert.That(decision.Reason, Is.EqualTo("no rule anywhere grants it"));
            Assert.That(decision.DecidedAt, Is.Null);
            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader ........" }));
        }

        [Test]
        public void A_seal_refuses_where_it_stands()
        {
            var root = TestNode.Root("root").Granting("reader", AclVerb.Read);
            var sealedGroup = root.Child("sealed").Sealing("editor", AclVerb.Update);

            var decision = AclResolver.DecideAny(sealedGroup.Child("an entry"), Reader);

            Assert.That(decision.Permitted, Is.False);
            Assert.That(decision.Reason, Is.EqualTo("a rule here refuses anything it does not name"));
            Assert.That(decision.DecidedAt, Is.EqualTo("sealed"));
        }

        [Test]
        public void A_rule_that_will_not_read_refuses_every_verb_where_it_is_found()
        {
            var root = TestNode.Root("root").Granting("reader", AclVerb.Read);
            var broken = root.Child("broken").Holding(Rules.Stored(("reader", "row:RR")));

            var decision = AclResolver.DecideAny(broken.Child("an entry"), Reader);

            Assert.That(decision.Permitted, Is.False);
            Assert.That(decision.Reason, Is.EqualTo("a rule here could not be read"));
            Assert.That(decision.DecidedAt, Is.EqualTo("broken"));
            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader ........" }));
        }

        [Test]
        public void A_profile_cut_on_the_way_is_answered_with_the_letters_left()
        {
            // The same walk, so a limit below the rule that grants shows in the mask, and a
            // switch is shown only where it stands beside a verb it reached through every cut.
            var root = TestNode.Root("root").Holding(Rules.Node(false, ("reader", "RULA")));
            var group = root.Child("group").Holding(Rules.Stored(("reader", "off:RLA"), (null, "sw:inherit reader=UL")));

            var decision = AclResolver.DecideAny(group.Child("an entry"), Reader);

            Assert.That(decision.Permitted, Is.True);
            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader .....L.." }));
            Assert.That(decision.DecidedAt, Is.EqualTo("root"));
        }

        [Test]
        public void A_switch_beside_no_verb_it_qualifies_is_not_shown()
        {
            // A removal takes attachments and protected values without asking, so a switch beside
            // `strip` alone reaches nothing further, and a switch beside no verb grants nothing.
            var stripping = TestNode.Root("root").Granting("reader", AclVerb.Strip, AclVerb.Attachments)
                .Child("an entry");
            var scopeOnly = TestNode.Root("root").Granting("reader", AclVerb.Attachments).Child("an entry");

            Assert.That(Masks(AclResolver.DecideAny(stripping, Reader)), Is.EqualTo(new[] { "reader ...S...." }));

            var decision = AclResolver.DecideAny(scopeOnly, Reader);
            Assert.That(decision.Permitted, Is.False, "a scope over no verbs grants nothing");
            Assert.That(Masks(decision), Is.EqualTo(new[] { "reader ........" }));
        }

        [Test]
        public void Removals_allowed_at_a_node_are_shown_where_the_node_itself_cannot_be_removed()
        {
            // `D` is what the rule at the node grants, as the tab shows it. The root cannot be
            // removed, since nothing above it allows that, and what is inside it can.
            var root = TestNode.Root("root").Granting("reader", AclVerb.Delete);

            Assert.That(Masks(AclResolver.DecideAny(root, Reader)), Is.EqualTo(new[] { "reader ....D..." }));
        }

        [Test]
        public void A_permitted_answer_names_a_rule_that_grants_something()
        {
            // The first grant found, so the node a line in the audit names holds a rule that does
            // grant. The first refusal would send the operator to a rule that refused the profile
            // asked about first.
            var root = TestNode.Root("root").Granting("editor", AclVerb.Update);
            var group = root.Child("a group").Holding(Rules.Node(false, ("reader", "")));

            var decision = AclResolver.DecideAny(group.Child("an entry"), new[] { "reader", "editor" });

            Assert.That(decision.Permitted, Is.True);
            Assert.That(decision.DecidedAt, Is.EqualTo("root"));
            Assert.That(decision.Reason, Is.EqualTo("a rule here grants it"));
        }

        [Test]
        public void A_node_that_is_not_there_is_nothing_to_decide_about()
        {
            var decision = AclResolver.DecideAny(null, Reader);

            Assert.That(decision.Permitted, Is.False);
            Assert.That(decision.Reason, Is.EqualTo("there is nothing to decide about"));
            Assert.That(decision.Grants, Is.Null, "no node, so nothing anybody holds there");
            Assert.That(decision.Sealed, Is.False, "and no node to be sealed");
        }

        /// <summary>
        /// Every shape the store can leave a node's switch in, each beside a rule for the profile
        /// asked about, so that the question is answered and the seal is what is compared.
        /// </summary>
        private static IEnumerable<TestCaseData> Switches()
        {
            yield return new TestCaseData(Rules.Node(false, ("reader", "R")), false).SetName("{m}(no version of the box)");
            yield return new TestCaseData(Rules.Node(true, ("reader", "R")), true).SetName("{m}(the box ticked)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), (null, "sw:inherit editor=RL")), false)
                .SetName("{m}(the box cleared by a press)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), (null, "sw:inherit")), false)
                .SetName("{m}(the box cleared with nothing arriving)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), (null, "sw:deny"), (null, "sw:inherit")), true)
                .SetName("{m}(the third mark)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), (null, null)), true)
                .SetName("{m}(a setting lost)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), (null, "sw:refuse")), true)
                .SetName("{m}(a setting out of form)");
            yield return new TestCaseData(Rules.Stored(("reader", "row:R"), ("editor", null)), false)
                .SetName("{m}(a row lost beside no version of the box)");
        }

        [TestCaseSource(nameof(Switches))]
        public void The_node_is_answered_sealed_where_the_tab_shows_its_box_refusing(NodeRule rule, bool refuses)
        {
            // Against what the KPG tab shows on the node, read off the editor's own sheet, and
            // against the case as written down, so that the gate and the editor coming to disagree
            // fails here rather than passing on whichever of them moved: ticked, the third mark
            // and a lost setting all refuse, and only a box cleared does not.
            var shown = GrantSheet.Of(rule, null, null, null).Box;

            var decision = AclResolver.DecideAny(TestNode.Root("root").Child("a group").Holding(rule), Reader);

            Assert.That(decision.Permitted, Is.True, "the question is answered, so the seal goes out with it");
            Assert.That(decision.Sealed, Is.EqualTo(shown != GrantBox.Cleared), "the tab shows " + shown);
            Assert.That(decision.Sealed, Is.EqualTo(refuses));
        }

        [Test]
        public void Sealed_is_the_node_s_own_box_and_not_a_box_above_it()
        {
            // A group refusing what it does not name keeps everything below it from a grant above,
            // and its box shows only on the group. Each node under it answers for its own rules.
            var root = TestNode.Root("root").Granting("reader", AclVerb.Read);
            var group = root.Child("sealed").Sealing("reader", AclVerb.Read, AclVerb.List);
            var entry = group.Child("an entry");
            var sealedEntry = group.Child("a sealed entry").Sealing("reader", AclVerb.Read);

            Assert.That(AclResolver.DecideAny(root, Reader).Sealed, Is.False, "the root is answered for its own box");
            Assert.That(AclResolver.DecideAny(group, Reader).Sealed, Is.True);
            Assert.That(AclResolver.DecideAny(entry, Reader).Sealed, Is.False, "the group's box is not the entry's");
            Assert.That(AclResolver.DecideAny(sealedEntry, Reader).Sealed, Is.True, "and an entry's own box is");
            Assert.That(Masks(AclResolver.DecideAny(entry, Reader)), Is.EqualTo(new[] { "reader .R...L.." }),
                "the masks are unchanged by it");
        }

        [Test]
        public void Sealed_means_a_profile_the_node_does_not_name_gets_nothing_there()
        {
            // A program relies on the answer for this: under a node reported as sealed, a grant
            // made above to a profile the node does not name reaches nothing. Under a node reported
            // as not sealed, with no rule between, the grant reaches down.
            foreach (var refuses in new[] { true, false })
            {
                var root = TestNode.Root("root").Holding(Rules.Node(false, ("reader", "R"), ("stranger", "CRUDL")));
                var group = root.Child("a group").Holding(Rules.Node(refuses, ("reader", "RL")));

                var decision = AclResolver.DecideAny(group.Child("an entry"), new[] { "reader", "stranger" });
                var atGroup = AclResolver.DecideAny(group, new[] { "reader", "stranger" });

                Assert.That(atGroup.Sealed, Is.EqualTo(refuses));
                Assert.That(Masks(decision), Is.EqualTo(new[]
                {
                    "reader .R...L..", refuses ? "stranger ........" : "stranger CRU.DL..",
                }));
            }
        }

        [Test]
        public void A_client_holding_no_profiles_is_refused()
        {
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");

            Assert.That(AclResolver.DecideAny(entry, Array.Empty<string>()).Permitted, Is.False);
            Assert.That(AclResolver.DecideAny(entry, null).Reason, Is.EqualTo("the client holds no profiles"));
        }

        [Test]
        public void A_profile_named_twice_is_answered_once()
        {
            // Each profile is a member of the answer, and a member named twice is not JSON anybody
            // can read back.
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");

            Assert.That(Masks(AclResolver.DecideAny(entry, new[] { "reader", "reader" })),
                Is.EqualTo(new[] { "reader .R......" }));
        }

        [Test]
        public void No_rule_can_hold_the_question_itself()
        {
            // Asked one verb at a time, `any` is not something a rule grants, so nothing that asks
            // the single question can be permitted by it.
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");

            Assert.That(AclResolver.Permits(entry, Reader, AclVerb.Any), Is.False);
        }

        private static IEnumerable<string> Masks(AclDecision decision)
        {
            return decision.Grants.Select(grant => grant.Key + " " + VerbMask.Of(grant.Value));
        }
    }
}
