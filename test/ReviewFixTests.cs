// Befunde aus dem Gesamt-Review (06.12.2026): je Befund ein Test, der vor der Behebung fehlschlug.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

static partial class UniqueJewelsTest
{
    // Kritisch 2: Uniques sind wie bei PoV "Limited to 1" (Kind.Limit -1 -> LimitOf 1), nicht unbegrenzt (0)
    static void T_UniqueLimitOne()
    {
        EnsureRegistered();
        int bad = 0;
        foreach (object d in OurDefs())
        {
            object k = KindById((string)Get(d, "Id"));
            Type kt = k.GetType();
            int limit = (int)kt.GetField("Limit", I).GetValue(k);
            PropertyInfo lo = kt.GetProperty("LimitOf", I);
            int of = lo != null ? (int)lo.GetValue(k, null) : -99;
            if (limit != -1 || of != 1) { bad++; if (bad < 4) Fail(Get(d, "Name") + ": Limit " + limit + ", LimitOf " + of); }
        }
        Check(bad == 0, "alle 67 Juwelen hoechstens einmal sockelbar (LimitOf 1)");
    }

    // Kritisch 1: Draugr reserviert hoechstens das noch nicht reservierte Leben; der Rest wirkt sofort
    static void T_DraugrCapped()
    {
        EnsureRegistered();
        object l = NewOur("DraugrLedger", 2f);
        float e1 = (float)Inv(l, "Reserve", 80f, 0f, 100f);
        Check(e1 == 0f && Near((float)Get(l, "Reserved"), 80f), "80 von 100 Leben reserviert, nichts sofort (" + e1 + ")");
        float e2 = (float)Inv(l, "Reserve", 50f, 1f, 100f);
        Check(Near(e2, 30f) && Near((float)Get(l, "Reserved"), 100f), "naechster Treffer 50: 20 reserviert, 30 sofort (" + e2 + ")");
        float e3 = (float)Inv(l, "Reserve", 40f, 1.5f, 100f);
        Check(Near(e3, 40f) && Near((float)Get(l, "Reserved"), 100f), "Reserve voll: ganzer Treffer sofort (" + e3 + ")");
        Check(Near((float)Inv(l, "Due", 3.5f), 100f), "nach 2 s ohne Treffer: 100 faellig");
    }

    // Wichtig 3: Ymir's Blood endet, wenn PoV dasselbe StatSet neu berechnet (AddStats-Postfix beginnt ohne Markierung)
    static bool capPatched;
    static void T_YmirClearedOnRecompute()
    {
        EnsureRegistered();
        if (!capPatched) { Call(Our("SpecialS"), "Patch", testHarmony); capPatched = true; }
        MethodInfo cap = PT("Resistances").GetMethod("Cap", new[] { PT("StatSet"), PT("Subject") });
        object frost = Enum.Parse(PT("Subject"), "Frost");
        object st = NewStatSet();
        float before = (float)cap.Invoke(null, new[] { st, frost });
        ApplyAffix("sfu.res-cap-highest", 5, NewCtx(st));
        Check(Math.Abs((float)cap.Invoke(null, new[] { st, frost }) - before) > 1e-4, "Ausgang: Ymir senkt die Obergrenze");
        Our("Effects").GetMethod("AddStatsPostfix", S).Invoke(null, new object[] { st, null });
        float after = (float)cap.Invoke(null, new[] { st, frost });
        Check(Math.Abs(after - before) < 1e-4, "nach Neuberechnung ohne Juwel: Obergrenze wieder normal (" + after + " / " + before + ")");
    }

    // Wichtig 4: Gibt es die Ziel-Stat nicht (Spd_Bows), bleibt der Knotenwert stehen, und die uebrigen Knoten laufen weiter
    static void T_MissingTargetKeepsNode()
    {
        object st = RunR(0f, A("sfu.melee-to-bow", 1f),
                         N("ns", 100, "Small", true, TM("Spd_Swords", 0.10f, "Inc")),
                         N("nd", 150, "Small", true, TM("Dmg_Swords", 0.20f, "Inc")));
        Check(Near(SumS(st, "Spd_Swords"), 0f), "Spd_Swords nicht aufgehoben (" + SumS(st, "Spd_Swords") + ")");
        Check(Near(SumS(st, "Dmg_Swords"), -0.20f) && Near(SumS(st, "Dmg_Bows"), 0.20f),
              "Dmg_Swords weiter zu Dmg_Bows (" + SumS(st, "Dmg_Swords") + " / " + SumS(st, "Dmg_Bows") + ")");
    }

    // Wichtig 6: Ein Notable wird je Neuberechnung nur von einem Juwel ersetzt (keine zweite Gutschrift)
    static void T_NotableClaimedOnce()
    {
        object nb = N("nb", 150, "Notable", true, TM("AttrStrength", 5, "Native"));
        object st = RunR(0f, A("sfu.fevered-notables", 1f), A("sfu.fevered-notables", 1f), A("sfu.shieldwall-notables", 1f), nb);
        Check(Near(SumS(st, "AttrStrength"), -5f), "Notable-Wert einmal aufgehoben (" + SumS(st, "AttrStrength") + ")");
        Check(Near(SumS(st, "EitrCostPct"), 0.10f), "Ersatz nur einmal gewaehrt (" + SumS(st, "EitrCostPct") + ")");
        Check(Near(RuleSum(st, "DamageTakenPct", "Minion"), 0f), "zweites Juwel gewaehrt fuer denselben Notable nichts");
    }

    // Wichtig 5: wie PoVs AddNodeStats: stumm geschaltete und zerbrochene Knoten zaehlen nicht, gewaehrte zaehlen als zugeteilt
    static void T_MutedBrokenGranted()
    {
        rGranted.Clear(); rMuted.Clear();
        try
        {
            rMuted.Add("n2"); rGranted.Add("n4");
            object st = RunR(0f, With(A("sfu.quench-str", 2f), StrNodes()));
            Check(Near(SumS(st, "AttrStrength"), -22f), "n2 stumm (fehlt), n4 gewaehrt (zaehlt): -22 (" + SumS(st, "AttrStrength") + ")");
            rMuted.Clear(); rGranted.Clear();
            TNode[] nodes = StrNodes();
            nodes[0].Broken = true;   // n1 (+12) zerbrochen
            st = RunR(0f, With(A("sfu.quench-str", 2f), nodes));
            Check(Near(SumS(st, "AttrStrength"), -8f), "zerbrochener Knoten zaehlt nicht: -8 (" + SumS(st, "AttrStrength") + ")");
        }
        finally { rGranted.Clear(); rMuted.Clear(); }
    }

    // Wichtig 7: fehlt ein PoV-Member ausserhalb des Kerns, bleiben Arten und Zeilen; nur der betroffene Weg faellt aus
    static void T_RefsGroups()
    {
        Type pr = Our("PovRefs");
        HashSet<string> pretend = (HashSet<string>)pr.GetField("Pretend", S).GetValue(null);
        pretend.Add("Jewels.Zones(2)");
        try
        {
            List<string> missing = new List<string>();
            bool core = (bool)Call(pr, "Resolve", missing);
            Check(core, "Kern vollstaendig, obwohl Jewels.Zones fehlt");
            Check(!(bool)Call(pr, "Has", "radius") && (bool)Call(pr, "Has", "werte"), "nur Gruppe radius faellt aus");
        }
        finally
        {
            pretend.Clear();
            Call(pr, "Resolve", new List<string>());
        }
        Check((bool)Call(pr, "Has", "radius") && (bool)Call(pr, "Has", "werte"), "danach wieder alles aufgeloest");
    }

    // Wichtig 8: alle Stellen, die PoV nur bei Bedarf nachschlaegt, sind zentral aufgeloest und vorhanden
    static void T_LookupsResolve()
    {
        EnsureRegistered();
        Type lk = Our("Lookups");
        Call(lk, "Resolve");
        IList missing = (IList)lk.GetField("Missing", S).GetValue(null);
        IList unloadable = (IList)lk.GetField("Unloadable", S).GetValue(null);
        string[] m = new string[missing.Count]; missing.CopyTo(m, 0);
        Check(missing.Count == 0, "alle nachgeschlagenen PoV-Stellen vorhanden" + (m.Length > 0 ? ": " + string.Join(", ", m) : ""));
        if (unloadable.Count > 0)
        {
            string[] u = new string[unloadable.Count]; unloadable.CopyTo(u, 0);
            Skip("Lookups (offline nicht ladbar)", string.Join(", ", u));
        }
    }

    // Bau T (06.12.2026): der Testbefehl sfu_give legt nie etwas auf den Boden. PoVs Loot.Give wirft bei vollem Inventar
    // den Rest vor den Spieler (ItemDrop.DropItem); deshalb gibt sfu_give hoechstens so viele Juwelen, wie Plaetze frei sind.
    static void T_GiveFitsFreeSlots()
    {
        Type st = Our("SelfTest");
        Check((int)Call(st, "FitCount", 67, 20) == 20, "67 gewuenscht, 20 Plaetze frei: 20 werden gegeben");
        Check((int)Call(st, "FitCount", 3, 0) == 0, "kein Platz frei: nichts wird gegeben");
        Check((int)Call(st, "FitCount", 2, 5) == 2, "genug Platz: alle werden gegeben");
        Check((int)Call(st, "FitCount", 5, -1) == 0, "negative Platzzahl: nichts wird gegeben");
    }
}
