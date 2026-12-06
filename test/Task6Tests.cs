// Task 6: Weg R - Umwandlungen und Werte im Radius. Kuenstlicher Baum ueber PoVs Tree.AddNode, Zone von Hand (Mitte 0,0,
// Radius 500), Platzhalter-Fortschritt mit Radius.AllocatedOverride, Verstaerkung ueber Radius.BoostOverride (wie PoV: 0 = keine, 0,5 = +50 %).
// Das StatSet enthaelt nur unsere Zusaetze: geprueft werden also die Differenzen zum Baum.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

static partial class UniqueJewelsTest
{
    sealed class TNode { public string Id; public float X; public string Size; public bool Alloc; public bool Broken; public object[] Mods; }

    // Fuer die Review-Tests: von PoVs Flaechen gewaehrte bzw. stumm geschaltete Knoten (GemEffects.Areas)
    static readonly HashSet<string> rGranted = new HashSet<string>(), rMuted = new HashSet<string>();

    static object TM(string stat, float value, string form, params string[] subj)
    {
        EnsureRegistered();   // PovRefs.StatName braucht die aufgeloesten Typen
        object st = Enum.Parse(PT("Stat"), (string)Call(Our("PovRefs"), "StatName", stat));
        object m = PT("Mod").GetMethod("Over_", S).Invoke(null, new object[] { st, value, MakeSubjects(subj) });
        PT("Mod").GetField("Form").SetValue(m, Enum.Parse(PT("Form"), form));
        return m;
    }

    static object fakeProgress;

    static object RunR(float boost, params object[] affixValuePairsThenNodes)
    {
        EnsureRegistered();
        Call(Our("SpecialR"), "BindAll");
        // Baum
        IDictionary nodes = (IDictionary)PT("Tree").GetField("Nodes", S).GetValue(null);
        nodes.Clear();
        Type tModList = typeof(List<>).MakeGenericType(PT("Mod"));
        MethodInfo add = null;
        foreach (MethodInfo m in PT("Tree").GetMethods(S))
            if (m.Name == "AddNode" && m.GetParameters().Length == 6 && m.GetParameters()[5].ParameterType == tModList) add = m;
        HashSet<string> alloc = new HashSet<string>();
        List<string[]> affixes = new List<string[]>();
        foreach (object o in affixValuePairsThenNodes)
        {
            TNode n = o as TNode;
            if (n == null) { affixes.Add((string[])o); continue; }
            IList mods = (IList)Activator.CreateInstance(tModList);
            foreach (object md in n.Mods) mods.Add(md);
            object node = add.Invoke(null, new object[] { n.Id, n.Id, Enum.Parse(PT("NodeSize"), n.Size), Enum.Parse(PT("Branch"), "Core"),
                                                          new Vector2(n.X, 0f), mods });
            if (!nodes.Contains(n.Id)) nodes[n.Id] = node;
            if (n.Broken) PT("Node").GetField("Broken").SetValue(node, true);
            if (n.Alloc) alloc.Add(n.Id);
        }
        // Fortschritt und Zone
        // PoVs Progress hat einen statischen Konstruktor, der offline nicht laeuft: Platzhalter plus AllocatedOverride.
        fakeProgress = new object();
        Our("Radius").GetField("AllocatedOverride", S).SetValue(null, (Func<object, HashSet<string>>)(p => alloc));
        Our("Radius").GetField("AreaOverride", S).SetValue(null, (Func<object, object[]>)(p => new object[] { rGranted, rMuted }));
        object zone = Activator.CreateInstance(PT("Jewels+Zone"));
        PT("Jewels+Zone").GetField("Center").SetValue(zone, Vector2.zero);
        PT("Jewels+Zone").GetField("Radius").SetValue(zone, 500f);
        PT("Jewels+Zone").GetField("Inner").SetValue(zone, 0f);
        PT("Jewels+Zone").GetField("Socket").SetValue(zone, "test-socket");
        Type r = Our("Radius");
        r.GetField("BoostOverride", S).SetValue(null, (Func<object, object, float>)((p, n) => boost));
        Call(r, "BeginPass");
        object st = NewStatSet();
        object ctx = Activator.CreateInstance(Our("EffectContext"), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                                              new object[] { st, fakeProgress, null, zone, "test-socket" }, null);
        foreach (string[] a in affixes) ApplyAffix(a[0], float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), ctx);
        return st;
    }

    static string[] A(string id, float v) { return new[] { id, v.ToString(System.Globalization.CultureInfo.InvariantCulture) }; }

    static TNode N(string id, float x, string size, bool alloc, params object[] mods) { return new TNode { Id = id, X = x, Size = size, Alloc = alloc, Mods = mods }; }

    static float SumS(object st, string stat) { return SumOf(st, (string)Call(Our("PovRefs"), "StatName", stat)); }

    // Summe der Regeln (Mods mit Subjects) fuer stat, die subject enthalten
    static float RuleSum(object st, string stat, string subject)
    {
        float sum = 0f;
        foreach (object m in (IEnumerable)PT("StatSet").GetProperty("Rules", I).GetValue(st, null))
        {
            Type mt = m.GetType();
            if (mt.GetField("Key").GetValue(m).ToString() != stat) continue;
            Array overs = (Array)mt.GetField("Overs").GetValue(m);
            bool has = false;
            if (overs != null) foreach (object o in overs) if (o.ToString() == subject) has = true;
            if (has) sum += (float)mt.GetField("Value").GetValue(m);
        }
        return sum;
    }

    static bool Near(float a, float b) { return Math.Abs(a - b) < 1e-4; }

    static TNode[] StrNodes()
    {
        return new[] {
            N("n1", 100, "Small", true, TM("AttrStrength", 12, "Native")),
            N("n2", 300, "Small", true, TM("AttrStrength", 8, "Native")),
            N("n3", 900, "Small", true, TM("AttrStrength", 10, "Native")),     // ausserhalb
            N("n4", 200, "Small", false, TM("AttrStrength", 10, "Native")) };  // nicht zugeteilt
    }

    static object[] With(string[] a, params TNode[] nodes)
    {
        List<object> l = new List<object> { a };
        foreach (TNode n in nodes) l.Add(n);
        return l.ToArray();
    }

    static void T_QuenchedSinew()
    {
        object st = RunR(0f, With(A("sfu.quench-str", 2), StrNodes()));
        Check(Near(SumS(st, "AttrStrength"), -20f), "-20 Staerke (" + SumS(st, "AttrStrength") + ")");
        Check(Near(SumS(st, "HealthRegenPct"), 0.04f), "+4 % Lebensregeneration (" + SumS(st, "HealthRegenPct") + ")");
    }

    static void T_AscendedSinew()
    {
        object st = RunR(0f, With(A("sfu.ascend-str", 3), StrNodes()));
        Check(Near(SumS(st, "AttrStrength"), -20f), "-20 Staerke");
        Check(Near(SumS(st, "HealthRegenPct"), 0.04f), "6 % - 2 % Lebensregeneration (" + SumS(st, "HealthRegenPct") + ")");
        Check(Near(SumS(st, "CritDamagePct"), 0.05f), "+5 % kritischer Schaden je 10 unzugeteilter Staerke (" + SumS(st, "CritDamagePct") + ")");
    }

    static void T_TrollsRiddle()
    {
        object st = RunR(0f, With(A("sfu.attr-str-to-int", 1), StrNodes()));
        Check(Near(SumS(st, "AttrStrength"), -20f) && Near(SumS(st, "AttrIntelligence"), 20f),
              "20 Staerke werden 20 Intelligenz (" + SumS(st, "AttrStrength") + " / " + SumS(st, "AttrIntelligence") + ")");
    }

    static void T_SeidrBlood()
    {
        object st = RunR(0f, With(A("sfu.life-to-eitr", 200), N("h", 150, "Small", true, TM("MaxHealthPct", 0.10f, "Inc"))));
        Check(Near(SumS(st, "MaxHealthPct"), -0.10f) && Near(SumS(st, "MaxEitrPct"), 0.20f),
              "10 % Leben -> 20 % Eitr (" + SumS(st, "MaxHealthPct") + " / " + SumS(st, "MaxEitrPct") + ")");
    }

    static void T_RunesIntoIron()
    {
        object st = RunR(0f, With(A("sfu.shield-to-armour", 200), N("s", 150, "Small", true, TM("ShieldPct", 0.08f, "Inc"))));
        Check(Near(SumS(st, "ShieldPct"), -0.08f) && Near(SumS(st, "ArmorPct"), 0.16f), "8 % Rune Shield -> 16 % Ruestung");
    }

    static void T_RuneWardedHeart()
    {
        object st = RunR(0f, With(A("sfu.life-to-shield", 100), N("h", 150, "Small", true, TM("MaxHealthPct", 0.05f, "Inc"))));
        Check(Near(SumS(st, "MaxHealthPct"), -0.05f) && Near(SumS(st, "ShieldPct"), 0.05f), "5 % Leben -> 5 % Rune Shield");
    }

    static void T_Rimesteel()
    {
        object st = RunR(0f, With(A("sfu.swap-phys-frost", 1),
            N("p", 150, "Small", true, TM("DamagePct", 0.10f, "Inc", "Physical")), N("f", 250, "Small", true, TM("DamagePct", 0.06f, "Inc", "Frost"))));
        Check(Near(RuleSum(st, "DamagePct", "Frost"), 0.10f - 0.06f) && Near(RuleSum(st, "DamagePct", "Physical"), 0.06f - 0.10f),
              "Physisch und Frost getauscht (Frost " + RuleSum(st, "DamagePct", "Frost") + ", Physisch " + RuleSum(st, "DamagePct", "Physical") + ")");
    }

    static void T_BornOfMuspel()
    {
        object st = RunR(0f, With(A("sfu.all-to-fire", 1),
            N("l", 150, "Small", true, TM("DamagePct", 0.10f, "Inc", "Lightning")), N("p", 250, "Small", true, TM("DamagePct", 0.05f, "Inc", "Poison"))));
        Check(Near(RuleSum(st, "DamagePct", "Fire"), 0.15f) && Near(RuleSum(st, "DamagePct", "Lightning"), -0.10f) &&
              Near(RuleSum(st, "DamagePct", "Poison"), -0.05f), "Blitz und Gift werden Feuer");
    }

    static void T_SkadisDraw()
    {
        object st = RunR(0f, With(A("sfu.melee-to-bow", 1),
            N("m", 150, "Small", true, TM("DamagePct", 0.10f, "Inc", "Melee")), N("w", 250, "Small", true, TM("Dmg_Swords", 0.05f, "Inc"))));
        Check(Near(RuleSum(st, "DamagePct", "Bows"), 0.10f) && Near(RuleSum(st, "DamagePct", "Melee"), -0.10f), "Nahkampf-Schaden -> Bogen");
        Check(Near(SumS(st, "Dmg_Bows"), 0.05f) && Near(SumS(st, "Dmg_Swords"), -0.05f), "Schwert-Schaden -> Bogen-Schaden");
    }

    static void T_FeveredRune()
    {
        object st = RunR(0f, With(A("sfu.fevered-notables", 1),
            N("no", 150, "Notable", true, TM("MaxHealthFlat", 20, "Native")), N("sm", 250, "Small", true, TM("AttrIntelligence", 5, "Native"))));
        Check(Near(SumS(st, "MaxHealthFlat"), -20f), "Notable-Wert aufgehoben");
        Check(Near(SumS(st, "AttrIntelligence"), 0f), "kleines Passiv unberuehrt");
        Check(Near(SumS(st, "EitrCostPct"), 0.10f) && Near(RuleSum(st, "DamagePct", "Spell"), 0.20f), "Ersatz: +10 % Eitr-Kosten, +20 % Zauberschaden");
    }

    static void T_ShieldwallOath()
    {
        object st = RunR(0f, With(A("sfu.shieldwall-notables", 1), N("no", 150, "Notable", true, TM("ArmorPct", 0.2f, "Inc"))));
        Check(Near(SumS(st, "ArmorPct"), -0.2f) && Near(RuleSum(st, "DamageTakenPct", "Minion"), 0.20f), "Notable -> Diener erleiden 20 % mehr Schaden");
    }

    static void T_HasteningOath()
    {
        object st = RunR(0f, With(A("sfu.hastening-notables", 1), N("no", 150, "Notable", true, TM("ArmorPct", 0.2f, "Inc"))));
        Check(Near(RuleSum(st, "MaxHealthPct", "Minion"), -0.25f), "Notable -> Diener 25 % weniger Leben");
    }

    static void T_HealersLore()
    {
        object st = RunR(0f, With(A("sfu.life-per-int", 3), N("i", 150, "Small", true, TM("AttrIntelligence", 9, "Native"))));
        Check(Near(SumS(st, "MaxHealthFlat"), 3f) && Near(SumS(st, "AttrIntelligence"), 0f), "+1 Leben je 3 Int, Int bleibt");
    }

    static void T_ThunderInTheVeins()
    {
        object st = RunR(0f, With(A("sfu.lightning-per-dex", 1), N("d", 150, "Small", true, TM("AttrDexterity", 20, "Native"))));
        Check(Near(RuleSum(st, "GainAsExtra", "Lightning"), 0.02f), "2 % als Blitz je 20 Dex (" + RuleSum(st, "GainAsExtra", "Lightning") + ")");
    }

    static void T_EveryArmAHammer()
    {
        object st = RunR(0f, With(A("sfu.dexint-count-as-str", 1),
            N("d", 150, "Small", true, TM("AttrDexterity", 6, "Native")), N("i", 250, "Small", true, TM("AttrIntelligence", 4, "Native"))));
        Check(Near(SumS(st, "AttrStrength"), 10f) && Near(SumS(st, "AttrDexterity"), 0f), "Dex und Int zaehlen zusaetzlich als 10 Staerke");
    }

    static void T_OverlappingTransforms()
    {
        List<object> args = new List<object> { A("sfu.attr-str-to-int", 1), A("sfu.attr-str-to-dex", 1) };
        foreach (TNode n in StrNodes()) args.Add(n);
        object st = RunR(0f, args.ToArray());
        float s = SumS(st, "AttrStrength"), i = SumS(st, "AttrIntelligence"), d = SumS(st, "AttrDexterity");
        Check(Near(s, -20f) && Near(i, 20f) && Near(d, 0f), "zweiter Umwandler findet nichts mehr (" + s + " / " + i + " / " + d + ")");
        Check(Near(s + i + d, 0f), "Summe der Attribute unveraendert");
    }

    static void T_BoostRespected()
    {
        object st = RunR(0.5f, With(A("sfu.attr-str-to-int", 1), StrNodes()));
        Check(Near(SumS(st, "AttrStrength"), -30f) && Near(SumS(st, "AttrIntelligence"), 30f),
              "verstaerkte Werte werden umgewandelt (" + SumS(st, "AttrStrength") + ")");
    }
}
