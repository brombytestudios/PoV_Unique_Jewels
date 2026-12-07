// Task 9: Boss-Tabellen ueber Valheiman.Api.Loot.AddTable (Id braucht einen Punkt). Je Boss eine Tabelle sfu.boss-<prefab> mit den Juwelen des
// Bosses (Gewicht 1), 1 Versuch, Chance aus der Config (0,04 fuer Eikthyr, gd_king, Bonemass, sonst 0,03; 0 = keine Tabelle).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

static partial class UniqueJewelsTest
{
    static Type LootApi() { return pov.GetType("Valheiman.Api.Loot", true); }

    // Ueber die API angelegte Tabellen (Loot.Tables liefert nur Ids; die Tabellen stehen in PoVs LootExt.Tables)
    static List<object> LootTables()
    {
        List<object> l = new List<object>();
        IDictionary d = (IDictionary)pov.GetType("PassiveTree.Loot.LootExt", true).GetField("Tables", S).GetValue(null);
        foreach (object t in d.Values) l.Add(t);
        return l;
    }

    // PoVs eigene Katalog-Tabellen (LootCatalog.Tables), alle Felder als Text
    static List<string> CatalogTableSigs()
    {
        List<string> r = new List<string>();
        IList tables = (IList)pov.GetType("PassiveTree.Loot.LootCatalog", true).GetField("Tables", S).GetValue(null);
        if (tables == null) return r;
        foreach (object t in tables)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (FieldInfo f in t.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object v = f.GetValue(t);
                b.Append(f.Name).Append('=');
                if (v is IEnumerable && !(v is string)) { foreach (object x in (IEnumerable)v) b.Append(Dump(x)).Append(','); }
                else b.Append(v);
                b.Append(';');
            }
            r.Add(b.ToString());
        }
        return r;
    }

    static string Dump(object x)
    {
        if (x == null) return "null";
        Type t = x.GetType();
        if (t.IsPrimitive || x is string || t.IsEnum) return x.ToString();
        System.Text.StringBuilder b = new System.Text.StringBuilder("{");
        foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) b.Append(f.Name).Append(':').Append(f.GetValue(x)).Append(' ');
        return b.Append('}').ToString();
    }

    static string TableSig(object t)
    {
        List<string> e = new List<string>();
        foreach (object x in (IEnumerable)Get(t, "Entries")) e.Add(Get(x, "Item") + "/" + Get(x, "Weight"));
        List<string> c = new List<string>();
        IEnumerable cr = Get(t, "Creatures") as IEnumerable;
        if (cr != null) foreach (object x in cr) c.Add((string)x);
        return Get(t, "Id") + "|" + Get(t, "Attempts") + "|" + Get(t, "Chance") + "|" + string.Join(",", c.ToArray()) + "|" + string.Join(",", e.ToArray());
    }

    static Dictionary<string, object> OurTables()
    {
        Dictionary<string, object> d = new Dictionary<string, object>();
        foreach (object t in LootTables()) { string id = (string)Get(t, "Id"); if (id.StartsWith("sfu.boss-")) d[id] = t; }
        return d;
    }

    static void T_BossTablesRegistered()
    {
        EnsureLines();
        int n = (int)Call(Our("BossTables"), "Register");
        Dictionary<string, object> ours = OurTables();
        Check(n == 10 && ours.Count == 10, "10 Boss-Tabellen (" + n + "/" + ours.Count + ")");
        object morgrim;
        Check(ours.TryGetValue("sfu.boss-PT_Morgrim", out morgrim) && ((IList)Get(morgrim, "Entries")).Count == 6, "Morgrim: 6 Eintraege");
        int bad = 0, scaled = 0;
        foreach (KeyValuePair<string, object> kv in ours)
        {
            // PoVs LootTable hat QuantityAttempts und RarityChance als Voreinstellung AN: dann gilt Versuche x Menge des Kills
            // und Chance x (1 + Seltenheit). Der Entwurf sagt "Chance pro Kill" (Config BossChance), also beide aus.
            if ((bool)Get(kv.Value, "QuantityAttempts") || (bool)Get(kv.Value, "RarityChance")) scaled++;
            string prefab = kv.Key.Substring("sfu.boss-".Length);
            float want = prefab == "Eikthyr" || prefab == "gd_king" || prefab == "Bonemass" ? 0.04f : 0.03f;
            float chance = (float)Get(kv.Value, "Chance");
            float attempts = (float)Get(kv.Value, "Attempts");
            List<string> cr = new List<string>();
            foreach (object x in (IEnumerable)Get(kv.Value, "Creatures")) cr.Add((string)x);
            if (!Near(chance, want) || !Near(attempts, 1f) || cr.Count != 1 || cr[0] != prefab) { bad++; Fail("Tabelle " + TableSig(kv.Value)); }
            foreach (object e in (IEnumerable)Get(kv.Value, "Entries"))
            {
                object def = Call(Our("JewelDefs"), "Find", (string)Get(e, "Item"));
                if (def == null || (string)Get(def, "Boss") != prefab || !Near((float)Get(e, "Weight"), 1f)) { bad++; Fail("Eintrag " + Get(e, "Item") + " in " + kv.Key); }
            }
        }
        Check(bad == 0, "Chancen 0,04 (Eikthyr, gd_king, Bonemass) bzw. 0,03, 1 Versuch, nur Juwelen dieses Bosses, Gewicht 1");
        Check(scaled == 0, "Chance pro Kill wie in der Config: Menge und Seltenheit des Kills aendern Versuche und Chance nicht (" + scaled + " von " + ours.Count + " Tabellen skalieren)");
        int defsWithBoss = 0;
        foreach (object d in OurDefs()) if (Get(d, "Boss") != null) defsWithBoss++;
        int entries = 0;
        foreach (object t in ours.Values) entries += ((IList)Get(t, "Entries")).Count;
        Check(entries == defsWithBoss, "jedes Juwel mit Boss steht in genau einer Tabelle (" + entries + "/" + defsWithBoss + ")");
    }

    static void T_PoVTablesUntouched()
    {
        EnsureLines();
        List<string> catBefore = null;
        try
        {
            if (CatalogTableSigs().Count == 0)
                pov.GetType("PassiveTree.Loot.LootCatalog", true).GetMethod("Parse", S).Invoke(null, new object[] { catalogText });
            catBefore = CatalogTableSigs();
        }
        catch (Exception e)
        {
            Skip("PoVs Katalog-Tabellen", "LootCatalog offline nicht ladbar (" + Inner(e) + "); per Cecil: AddTable/RemoveTable schreiben nur LootExt.Tables, LootCatalog.Tables nur LootCatalog.Parse");
        }
        List<string> before = new List<string>();
        foreach (object t in LootTables()) if (!((string)Get(t, "Id")).StartsWith("sfu.")) before.Add(TableSig(t));
        Call(Our("BossTables"), "Register");
        Call(Our("BossTables"), "Register");
        List<string> after = new List<string>();
        foreach (object t in LootTables()) if (!((string)Get(t, "Id")).StartsWith("sfu.")) after.Add(TableSig(t));
        before.Sort(); after.Sort();
        Check(string.Join("\n", before.ToArray()) == string.Join("\n", after.ToArray()), "fremde API-Tabellen unveraendert (" + before.Count + ")");
        if (catBefore != null)
        {
            List<string> catAfter = CatalogTableSigs();
            Check(string.Join("\n", catBefore.ToArray()) == string.Join("\n", catAfter.ToArray()), "PoVs Katalog-Tabellen unveraendert (" + catBefore.Count + ")");
        }
        Check(OurTables().Count == 10, "zweimal Register: weiter 10 eigene Tabellen");
    }

    static void T_BossChanceZero()
    {
        EnsureLines();
        IDictionary chances = (IDictionary)Our("BossTables").GetField("Chances", S).GetValue(null);
        object old = chances["Eikthyr"];
        chances["Eikthyr"] = 0f;
        try
        {
            int n = (int)Call(Our("BossTables"), "Register");
            Check(n == 9 && !OurTables().ContainsKey("sfu.boss-Eikthyr"), "Chance 0: keine Tabelle fuer Eikthyr (" + n + ")");
        }
        finally { chances["Eikthyr"] = old; Call(Our("BossTables"), "Register"); }
        Check(OurTables().ContainsKey("sfu.boss-Eikthyr"), "Chance zurueck: Tabelle wieder da");
    }

    static void T_BossDisabledJewel()
    {
        EnsureLines();
        ICollection<string> disabled = (ICollection<string>)Our("KindRegistry").GetField("Disabled", S).GetValue(null);
        disabled.Add("QuenchedSinew");
        try
        {
            Call(Our("BossTables"), "Register");
            object t;
            Check(OurTables().TryGetValue("sfu.boss-Eikthyr", out t) && ((IList)Get(t, "Entries")).Count == 2,
                  "abgeschaltetes Juwel faellt nicht vom Boss (Eikthyr 2 Eintraege)");
        }
        finally { disabled.Remove("QuenchedSinew"); Call(Our("BossTables"), "Register"); }
    }
}
