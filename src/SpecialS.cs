// Weg S: Werte mit Bedingung (PoV wertet Burning/FullShield live aus), Werte je Zaehlung (magische Teile, Buffs, Zustaende,
// Kaelte; bei Aenderung stoesst LiveWatch eine Neuberechnung an) und Ymir's Blood ueber PoVs Resistances.Cap.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class SpecialS
    {
        // Nur fuer den Offline-Test: feste Zaehlwerte statt Spielerzustand.
        internal static readonly Dictionary<string, int> FakeCounts = new Dictionary<string, int>();

        static bool bound;

        internal static void BindAll()
        {
            if (bound) return;
            bound = true;
            SpecialAffixes.Bind("sfu.haste-while-burning", (c, v, r) =>
            {
                foreach (string s in Speeds) c.AddWhen(s, v / 100f, "Inc", "Burning", 0f);
            });
            SpecialAffixes.Bind("sfu.full-shield-damage-taken", (c, v, r) => c.AddWhen("DamageTakenPct", v / 100f, "Inc", "FullShield", 0f));
            SpecialAffixes.Bind("sfu.haste-while-chilled", (c, v, r) =>
            {
                if (Count(c, "chilled") <= 0) return;
                foreach (string s in Speeds) c.Add(s, v / 100f, "Inc");
            });
            SpecialAffixes.Bind("sfu.per-magic-item", (c, v, r) =>
            {
                int n = Count(c, "magic-items");
                if (n > 0) c.Add("DamagePct", n * v / 100f, "Inc");
            });
            SpecialAffixes.Bind("sfu.fire-per-buff", (c, v, r) =>
            {
                int n = Math.Min(10, Count(c, "buffs"));
                if (n > 0) c.Add("DamagePct", n * v / 100f, "Inc", "Fire");
            });
            SpecialAffixes.Bind("sfu.per-curse-on-you", (c, v, r) =>
            {
                int n = Count(c, "ailments-on-you");
                if (n > 0) c.Add("DamagePct", n * v / 100f, "Inc");
            });
            SpecialAffixes.Bind("sfu.res-cap-highest", (c, v, r) =>
            {
                capDrop.Remove(c.Stats);
                capDrop.Add(c.Stats, new Box { Value = v });
            });
        }

        static readonly string[] Speeds = { "MoveSpeedPct", "AttackSpeedPct", "CastSpeedPct" };

        // Welche Zaehlungen ein gesockeltes Affix braucht (LiveWatch beobachtet nur diese).
        internal static readonly Dictionary<string, string> CounterOf = new Dictionary<string, string> {
            { "sfu.haste-while-chilled", "chilled" }, { "sfu.per-magic-item", "magic-items" },
            { "sfu.fire-per-buff", "buffs" }, { "sfu.per-curse-on-you", "ailments-on-you" } };

        internal static int Count(EffectContext c, string what)
        {
            int n;
            if (FakeCounts.TryGetValue(what, out n)) return n;
            return c != null ? CountOwner(c, what) : 0;
        }

        // Eigene Methode: der Zugriff auf Player wird erst hier kompiliert (Offline-Test laedt Valheims Player nicht).
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int CountOwner(EffectContext c, string what) { return CountFor(c.Owner, what); }

        internal static int CountFor(Player p, string what)
        {
            if (p == null) return 0;
            try
            {
                switch (what)
                {
                    case "magic-items": return MagicItems(p);
                    case "buffs": return Buffs(p);
                    case "ailments-on-you": return Ailments(p);
                    case "chilled": return Chilled(p) ? 1 : 0;
                }
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("count:" + what, "Zaehlung " + what + " fehlgeschlagen: " + e.Message); }
            return 0;
        }

        static MethodInfo mRarityOf, mElementalAilments, mChill;

        static int MagicItems(Player p)
        {
            if (mRarityOf == null) mRarityOf = AccessTools.Method("Valheiman.Api.Items:RarityOf");
            if (!Lookups.Ok(mRarityOf, "Werte je magischem Teil (Items.RarityOf)")) return 0;
            int n = 0;
            foreach (ItemDrop.ItemData it in p.GetInventory().GetEquippedItems())
                if (Convert.ToInt32(mRarityOf.Invoke(null, new object[] { it })) == 1) n++;
            return n;
        }

        static readonly string[] NotBuffs = { "wet", "cold", "freez", "burn", "poison", "smoke", "encumber", "frost", "lightning",
                                              "spirit", "tar", "slime", "debuff", "curse", "chill", "shock", "bleed" };

        static int Buffs(Player p)
        {
            int n = 0;
            foreach (StatusEffect se in p.GetSEMan().GetStatusEffects())
            {
                string name = ((se.m_name ?? "") + " " + se.name).ToLowerInvariant();
                bool bad = false;
                foreach (string w in NotBuffs) if (name.Contains(w)) { bad = true; break; }
                if (!bad) n++;
            }
            return n;
        }

        static int Ailments(Player p)
        {
            if (mElementalAilments == null) mElementalAilments = AccessTools.Method("PassiveTree.DamageNet:ElementalAilments", new[] { typeof(Character) });
            return Lookups.Ok(mElementalAilments, "Werte je Elementar-Zustand (DamageNet.ElementalAilments)") ? (int)mElementalAilments.Invoke(null, new object[] { p }) : 0;
        }

        static bool Chilled(Player p)
        {
            if (mChill == null) mChill = AccessTools.Method("PassiveTree.Gems.SpellGems:Chill", new[] { typeof(Character) });
            return Lookups.Ok(mChill, "Werte bei Kaelte (SpellGems.Chill)") && (float)mChill.Invoke(null, new object[] { p }) > 0f;
        }

        // ------------------------------------------------------------------ Ymir's Blood: Resistances.Cap

        sealed class Box { public float Value; }
        static readonly ConditionalWeakTable<object, Box> capDrop = new ConditionalWeakTable<object, Box>();
        static bool inCap;

        // Zu Beginn jeder Neuberechnung: Markierung des StatSets loeschen (PoV verwendet Progress.Stats wieder)
        internal static void Forget(object stats) { if (stats != null) capDrop.Remove(stats); }
        static readonly string[] Elements = { "Fire", "Frost", "Lightning" };

        internal static void Patch(Harmony h)
        {
            MethodInfo cap = AccessTools.Method("PassiveTree.Resistances:Cap", new[] { PovRefs.tStatSet, PovRefs.tSubject });
            if (cap == null) { PoVUniqueJewelsPlugin.WarnOnce("cap", "Resistances.Cap fehlt: Ymir's Blood ohne Obergrenzen-Wirkung."); return; }
            h.Patch(cap, null, new HarmonyMethod(typeof(SpecialS), "CapPostfix"));
        }

        static void CapPostfix(object __0, object __1, ref float __result, MethodBase __originalMethod)
        {
            Box b;
            if (inCap || __0 == null || !capDrop.TryGetValue(__0, out b)) return;
            string t = __1.ToString();
            if (Array.IndexOf(Elements, t) < 0) return;
            inCap = true;
            try
            {
                float best = float.MinValue;
                foreach (string e in Elements)
                    best = Math.Max(best, (float)__originalMethod.Invoke(null, new[] { __0, Enum.Parse(PovRefs.tSubject, e) }));
                float drop = best > 1.5f ? b.Value : b.Value / 100f;
                __result = best - drop;
            }
            finally { inCap = false; }
        }
    }
}
