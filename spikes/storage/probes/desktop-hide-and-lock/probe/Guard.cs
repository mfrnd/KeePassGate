// The window guard's two in-process measurements, over KeePass 2.62 with no window shown:
//
//   guardnames <out>   every name in KeePass's main window, entry dialog and list dialog that a
//                      guard over the window reaches, read off the types by reflection, with the
//                      public members it rests on and the private ones it does not use
//   guardcost <out>    what telling a node of the store costs, in the form the product's API
//                      guard uses (a group by the prefix of its identifier, with every group above
//                      it; an entry by its parent and by the keyed tag at the start of its
//                      identifier, or by its identifier among the entries passing their check):
//                      over a selection of 1, 100 and 10,000 entries, and over a recycle bin of 0,
//                      1,000 and 100,000 entries, per call, the median of the repetitions
//
// The recognizer is written here as the product writes it (`StoreFormat.IsGroupIdentifier`,
// `StoreNodes.Holds`, `StoreReading.Holds` at the product's commit), and is not the product.
// Invented content only; nothing is saved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using KeePassLib;

static partial class Desk
{
    // ---------------------------------------------------------------- G8: names

    static void GuardNames(string outFile)
    {
        var kp = typeof(PwDatabase).Assembly;
        var lines = new List<string>();
        lines.Add("KeePass assembly " + kp.GetName().Version + " " + Path.GetFileName(kp.Location));
        var inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var wf = typeof(System.Windows.Forms.Control).Assembly;
        var tsItem = wf.GetType("System.Windows.Forms.ToolStripItem");
        var tStrip = wf.GetType("System.Windows.Forms.ToolStrip");
        var control = wf.GetType("System.Windows.Forms.Control");

        var mainForm = kp.GetType("KeePass.Forms.MainForm", true);
        lines.Add("");
        lines.Add("== KeePass.Forms.MainForm: fields of a menu, tool strip or control type, by name");
        foreach (var f in mainForm.GetFields(inst).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            var t = f.FieldType;
            string kind = tsItem.IsAssignableFrom(t) ? "item" : tStrip.IsAssignableFrom(t) ? "strip" : control.IsAssignableFrom(t) ? "control" : null;
            if (kind == null) continue;
            lines.Add(kind + " " + f.Name + " : " + t.FullName + (f.IsPrivate ? " private" : f.IsPublic ? " public" : " other"));
        }

        lines.Add("");
        lines.Add("== public members a guard rests on, whether each is present and its signature");
        Func<Type, string, string> member = (t, name) =>
        {
            var m = t.GetMember(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public);
            return t.FullName + "." + name + ": " + (m.Length == 0 ? "MISSING" : string.Join(" | ", m.Select(x => x.MemberType + " " + x)));
        };
        var gwm = kp.GetType("KeePass.UI.GlobalWindowManager", true);
        var pef = kp.GetType("KeePass.Forms.PwEntryForm", true);
        var lvf = kp.GetType("KeePass.Forms.ListViewForm", true);
        var groupForm = kp.GetType("KeePass.Forms.GroupForm", true);
        foreach (var s in new[] {
            member(gwm, "WindowAdded"), member(gwm, "WindowRemoved"),
            member(pef, "EntrySaving"), member(pef, "EntrySaved"), member(pef, "EntryRef"),
            member(pef, "MultipleValuesEntryContext"), member(pef, "EditModeEx"),
            member(mainForm, "UIStateUpdated"), member(mainForm, "DefaultEntryAction"),
            member(mainForm, "GetSelectedEntries"), member(mainForm, "GetSelectedGroup"),
            member(mainForm, "ActiveDatabase"), member(mainForm, "MainMenuStrip"),
            member(lvf, "ResultItem"), member(lvf, "InitEx") })
            lines.Add(s);

        lines.Add("");
        lines.Add("== private fields read, and not used by the guard as decided");
        foreach (var pair in new[] { Tuple.Create(pef, "m_pwEditMode"), Tuple.Create(groupForm, "m_pwGroup") })
        {
            var f = pair.Item1.GetField(pair.Item2, inst);
            lines.Add(pair.Item1.FullName + "." + pair.Item2 + ": " + (f == null ? "MISSING" : f.FieldType.FullName));
        }

        foreach (var t in new[] { pef, lvf })
        {
            lines.Add("");
            lines.Add("== " + t.FullName + ": public events, properties and methods declared");
            foreach (var m in t.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(x => x.MemberType == MemberTypes.Event || x.MemberType == MemberTypes.Property || x.MemberType == MemberTypes.Method)
                .Where(x => !(x is MethodInfo) || !((MethodInfo)x).IsSpecialName)
                .Select(x => x.MemberType + " " + x).OrderBy(x => x, StringComparer.Ordinal))
                lines.Add(m);
            lines.Add("== " + t.FullName + ": fields of a menu, tool strip or control type");
            foreach (var f in t.GetFields(inst).OrderBy(x => x.Name, StringComparer.Ordinal))
            {
                var ft = f.FieldType;
                string kind = tsItem.IsAssignableFrom(ft) ? "item" : tStrip.IsAssignableFrom(ft) ? "strip" : control.IsAssignableFrom(ft) ? "control" : null;
                if (kind != null) lines.Add(kind + " " + f.Name + " : " + ft.FullName);
            }
        }

        File.WriteAllLines(outFile, lines, new UTF8Encoding(false));
        Console.WriteLine("wrote " + outFile + " (" + lines.Count.ToString(Inv) + " lines)");
    }

    // ---------------------------------------------------------------- G7: cost

    static readonly byte[] GuardGroupPrefix = Encoding.ASCII.GetBytes("KPG/STOR");
    static readonly string[] GuardKinds = { "authority", "retired", "client", "revoked", "withdrawn", "profile", "removed", "version", "kept", "format", "head", "replaced" };

    sealed class GuardReading
    {
        public readonly HashSet<int> Tags = new HashSet<int>();
        public readonly HashSet<string> Passing = new HashSet<string>(StringComparer.Ordinal);
    }

    static bool GuardIsGroupIdentifier(byte[] id)
    {
        if (id == null || id.Length <= GuardGroupPrefix.Length) return false;
        for (int i = 0; i < GuardGroupPrefix.Length; i++) if (id[i] != GuardGroupPrefix[i]) return false;
        return true;
    }

    static bool GuardHoldsGroup(PwGroup g)
    {
        for (var c = g; c != null; c = c.ParentGroup) if (GuardIsGroupIdentifier(c.Uuid.UuidBytes)) return true;
        return false;
    }

    static string GuardHex(byte[] b)
    {
        var sb = new StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2", Inv));
        return sb.ToString();
    }

    static bool GuardHoldsEntry(GuardReading r, PwEntry e)
    {
        if (e == null) return false;
        if (GuardHoldsGroup(e.ParentGroup)) return true;
        var id = e.Uuid.UuidBytes;
        int tag = id.Length < 3 ? -1 : (id[0] << 16) | (id[1] << 8) | id[2];
        return r.Tags.Contains(tag) || r.Passing.Contains(GuardHex(id));
    }

    static byte[] GuardTag(byte[] key, string kind)
    {
        using (var h = new HMACSHA256(key))
        {
            var full = h.ComputeHash(Encoding.UTF8.GetBytes("tag\n" + kind));
            return new[] { full[0], full[1], full[2] };
        }
    }

    // A user's identifier that begins with no tag of the reading, drawn from a seeded generator so
    // that both runs build the same tree.
    static PwUuid GuardUserId(Random rnd, GuardReading r)
    {
        var b = new byte[16];
        while (true)
        {
            rnd.NextBytes(b);
            int tag = (b[0] << 16) | (b[1] << 8) | b[2];
            if (!r.Tags.Contains(tag) && !GuardIsGroupIdentifier(b)) return new PwUuid((byte[])b.Clone());
        }
    }

    static PwUuid GuardStoreId(Random rnd, byte[] tag)
    {
        var b = new byte[16];
        rnd.NextBytes(b);
        b[0] = tag[0]; b[1] = tag[1]; b[2] = tag[2];
        return new PwUuid(b);
    }

    static PwEntry GuardEntry(PwGroup g, PwUuid id, string title)
    {
        var e = new PwEntry(false, false) { Uuid = id };
        e.Strings.Set(PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, title));
        g.AddEntry(e, true, false);
        return e;
    }

    // Median microseconds per call of `call`, over `reps` repetitions after `warm`.
    static double GuardMedian(Func<bool> call, int warm, int reps, out bool answer)
    {
        answer = false;
        for (int i = 0; i < warm; i++) answer = call();
        var t = new double[reps];
        var sw = new Stopwatch();
        for (int i = 0; i < reps; i++)
        {
            sw.Restart();
            answer = call();
            sw.Stop();
            t[i] = sw.ElapsedTicks * 1e6 / Stopwatch.Frequency;
        }
        Array.Sort(t);
        return t[reps / 2];
    }

    static void GuardCost(string outFile)
    {
        var lines = new List<string>();
        lines.Add("machine processors " + Environment.ProcessorCount.ToString(Inv) + ", " + (Environment.Is64BitProcess ? "64" : "32") + "-bit process, Stopwatch " + Stopwatch.Frequency.ToString(Inv) + " Hz, high resolution " + Stopwatch.IsHighResolution);
        var rnd = new Random(20261202);

        // The reading: two store keys, as a file holding a second key has them, each with a tag
        // for every kind; and a passing set of 50 copies told by content.
        var reading = new GuardReading();
        var keys = new[] { Bytes(1, 32), Bytes(2, 32) };
        var tags = new List<byte[]>();
        foreach (var k in keys) foreach (var kind in GuardKinds) { var tg = GuardTag(k, kind); tags.Add(tg); reading.Tags.Add((tg[0] << 16) | (tg[1] << 8) | tg[2]); }
        lines.Add("reading: " + keys.Length.ToString(Inv) + " keys, " + reading.Tags.Count.ToString(Inv) + " tags, ");

        var pd = new PwDatabase();
        var root = new PwGroup(true, true, "Root", PwIcon.FolderOpen);
        pd.RootGroup = root;
        var storeGroup = new PwGroup(false, false) { Name = "KeePassGate" };
        var sgid = new byte[16];
        Array.Copy(GuardGroupPrefix, sgid, GuardGroupPrefix.Length);
        Array.Copy(Bytes(3, 8), 0, sgid, 8, 8);
        storeGroup.Uuid = new PwUuid(sgid);
        root.AddGroup(storeGroup, true, false);
        // A user's group four levels down, as a person's own tree has them.
        var user = root;
        for (int d = 1; d <= 4; d++) { var g = new PwGroup(false, false) { Name = "Level " + d.ToString(Inv) }; g.Uuid = GuardUserId(rnd, reading); user.AddGroup(g, true, false); user = g; }
        var bin = new PwGroup(false, false) { Name = "Recycle Bin" };
        bin.Uuid = GuardUserId(rnd, reading);
        root.AddGroup(bin, true, false);

        for (int i = 0; i < 50; i++) reading.Passing.Add(GuardHex(GuardUserId(rnd, reading).UuidBytes));
        lines[1] += reading.Passing.Count.ToString(Inv) + " passing copies";

        var userEntries = new List<PwEntry>();
        for (int i = 0; i < 10000; i++) userEntries.Add(GuardEntry(user, GuardUserId(rnd, reading), "User " + i.ToString(Inv)));
        var storeEntries = new List<PwEntry>();
        for (int i = 0; i < 10000; i++) storeEntries.Add(GuardEntry(storeGroup, GuardStoreId(rnd, tags[i % tags.Count]), "Store " + i.ToString(Inv)));
        // Store entries outside the plugin's group, as a move leaves them: told by the tag alone.
        var movedStore = new List<PwEntry>();
        for (int i = 0; i < 10000; i++) movedStore.Add(GuardEntry(user, GuardStoreId(rnd, tags[i % tags.Count]), "Moved " + i.ToString(Inv)));

        lines.Add("");
        lines.Add("G7a the recognizer over a selection (Any, as the guard asks): median microseconds per call, and per entry");
        lines.Add("selection | entries | answer | median us | ns per entry");
        foreach (var n in new[] { 1, 100, 10000 })
        {
            var cases = new[]
            {
                Tuple.Create("user entries, 4 levels down (none of the store: every entry asked)", userEntries.Take(n).ToArray()),
                Tuple.Create("store entries in the plugin's group (the first answers)", storeEntries.Take(n).ToArray()),
                Tuple.Create("user entries then one store entry last, outside the group", userEntries.Take(n - 1).Concat(movedStore.Take(1)).ToArray()),
            };
            foreach (var c in cases)
            {
                var sel = c.Item2;
                int reps = n >= 10000 ? 101 : 1001;
                bool answer;
                double us = GuardMedian(() => sel.Any(e => GuardHoldsEntry(reading, e)), 20, reps, out answer);
                lines.Add(c.Item1 + " | " + sel.Length.ToString(Inv) + " | " + answer + " | " + us.ToString("0.0", Inv) + " | " + (us * 1000 / sel.Length).ToString("0", Inv));
            }
        }

        lines.Add("");
        lines.Add("G7b the bin scan for Empty Recycle Bin (GetEntries(true) then Any): median microseconds per call");
        lines.Add("bin | entries | answer | median us | ns per entry");
        foreach (var n in new[] { 0, 1000, 100000 })
        {
            foreach (var last in new[] { false, true })
            {
                if (n == 0 && last) continue;
                bin.Entries.Clear();
                var brnd = new Random(n);
                for (int i = 0; i < (last ? n - 1 : n); i++) GuardEntry(bin, GuardUserId(brnd, reading), "Binned " + i.ToString(Inv));
                if (last) GuardEntry(bin, GuardStoreId(brnd, tags[0]), "Binned store");
                int reps = n >= 100000 ? 51 : 501;
                bool answer;
                double us = GuardMedian(() => bin.GetEntries(true).Any(e => GuardHoldsEntry(reading, e)), 5, reps, out answer);
                lines.Add((last ? "user entries, one store entry last" : "user entries only") + " | " + n.ToString(Inv) + " | " + answer + " | " + us.ToString("0.0", Inv) + " | " + (n == 0 ? "-" : (us * 1000 / n).ToString("0", Inv)));
            }
        }

        File.WriteAllLines(outFile, lines, new UTF8Encoding(false));
        foreach (var l in lines) Console.WriteLine(l);
    }
}
