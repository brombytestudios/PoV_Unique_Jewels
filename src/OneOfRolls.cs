// Auswahl-Zeilen ("oneOf"), aus denen mehr als eine Zeile kommen soll (Heimdall's Eye: 2, ab Gegenstandsstufe 150 3
// verschiedene Aura-Zeilen). PoV 7.0.2 und 7.2.1 wuerfeln aus einer oneOf-Zeile genau EINE Alternative (UniqueItems.Roll:
// Weighted(line.OneOf), dann RollLine(Alternative)); count, distinct, lateLevel und lateCount der aeusseren Zeile liest
// ReadLine zwar ein, Roll benutzt sie aber nicht (sie gelten bei PoV nur fuer Pool- und Ref-Zeilen). Bis 1.0.0 trug das
// Juwel deshalb im Spiel immer nur eine Aura-Zeile (Befund 06.12.2026, Spiel-Selbsttest "200 falsch").
// Dieser Postfix an UniqueItems.Roll wuerfelt fuer eigene Juwelen die fehlenden Alternativen nach, mit PoVs eigenem
// RollLine (Werte also wie bei PoV). Er laeuft bei jedem Wurf: neues Juwel (LootAffixes.EnsureRolled) und kompletter
// Neuwurf eines veralteten (RerollValues).
// Damit PoV den Wurf danach nicht fuer veraltet haelt (UniqueItems.Stale laesst je oneOf-Zeile hoechstens
// max(Count, LateCount) ihrer Alternativen zu), tragen die Alternativen "lateCount" ohne "lateLevel" (JewelDefs.OneOf):
// ohne lateLevel wuerfelt PoV eine Alternative weiter genau einmal (Line.CountAt), nur die Obergrenze in Stale steigt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class OneOfRolls
    {
        // Nur fuer den Offline-Test: statt UnityEngine.Random.Range bzw. PoVs UniqueItems.RollLine (beide brauchen Unity).
        internal static Func<float, float, float> RangeOverride = null;
        internal static Func<object, IList, int, bool> RollLineOverride = null;

        internal static void Patch(Harmony h)
        {
            h.Patch(PovRefs.mRoll, null, new HarmonyMethod(typeof(OneOfRolls), "RollPostfix"));
        }

        // UniqueItems.Roll(Def def, int level) -> List<Rolled> (null, wenn eine Zeile nicht wuerfelbar war)
        static void RollPostfix(object __0, int __1, object __result)
        {
            try { Complete(__0, __1, __result as IList); }
            catch (Exception e)
            {
                while (e.InnerException != null) e = e.InnerException;
                PoVUniqueJewelsPlugin.WarnOnce("oneof", "Auswahl-Zeilen nicht vervollstaendigt: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Ergaenzt rolled um die fehlenden Alternativen jeder oneOf-Zeile der Definition (nur eigene Juwelen).
        // Rueckgabe: Zahl der ergaenzten Zeilen.
        internal static int Complete(object def, int level, IList rolled)
        {
            if (def == null || rolled == null) return 0;
            if (!KindRegistry.IsOwn((string)PovRefs.fUDefId.GetValue(def))) return 0;
            int added = 0;
            foreach (object line in (IList)PovRefs.fUDefLines.GetValue(def))
            {
                IList alts = PovRefs.fLineOneOf.GetValue(line) as IList;
                if (alts == null || alts.Count == 0) continue;
                int want = (int)PovRefs.mLineCountAt.Invoke(line, new object[] { level });   // count bzw. ab lateLevel lateCount
                if (want <= 1) continue;
                bool distinct = (bool)PovRefs.fLineDistinct.GetValue(line);
                List<object> left = new List<object>();
                int have = 0;
                foreach (object alt in alts)
                {
                    int n = CountOf(rolled, (string)PovRefs.fLineAffix.GetValue(alt));
                    have += n;
                    if (n == 0 || !distinct) left.Add(alt);
                }
                while (have < want && left.Count > 0)
                {
                    object pick = Weighted(left);
                    if (distinct) left.Remove(pick);
                    int before = rolled.Count;
                    if (!RollLine(pick, rolled, level) || rolled.Count == before) { left.Remove(pick); continue; }
                    have += rolled.Count - before;
                    added += rolled.Count - before;
                }
            }
            return added;
        }

        static int CountOf(IList rolled, string affix)
        {
            int n = 0;
            foreach (object r in rolled) if ((string)PovRefs.fRolledId.GetValue(r) == affix) n++;
            return n;
        }

        // Wie PoVs UniqueItems.Weighted: Gewichte (mindestens 0) summieren, Zufall in 0..Summe, erster Eintrag unter 0.
        static object Weighted(List<object> list)
        {
            float total = 0f;
            foreach (object o in list) total += Math.Max(0f, (float)PovRefs.fLineWeight.GetValue(o));
            if (total <= 0f) return list[0];
            float r = RangeOverride != null ? RangeOverride(0f, total) : UnityRange(0f, total);
            foreach (object o in list)
            {
                r -= Math.Max(0f, (float)PovRefs.fLineWeight.GetValue(o));
                if (r < 0f) return o;
            }
            return list[list.Count - 1];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static float UnityRange(float min, float max) { return UnityEngine.Random.Range(min, max); }

        static bool RollLine(object alt, IList rolled, int level)
        {
            if (RollLineOverride != null) return RollLineOverride(alt, rolled, level);
            return (bool)PovRefs.mRollLine.Invoke(null, new object[] { alt, rolled, level });
        }
    }
}
