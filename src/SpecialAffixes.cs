// Eigene Affixe "sfu.*" der Wege S (Wert mit Bedingung/Zaehlung), R (Radius) und E (Ereignis). Text fuer PoVs Tooltip
// ({0} = gewuerfelter Wert); die Wirkung haengen Task 5-8 ueber Apply bzw. eigene Hooks an.
using System;
using System.Collections.Generic;

namespace Senfdeckel.PoVUniqueJewels
{
    internal enum Route { S, R, E }

    internal sealed class SpecialAffix
    {
        public string Id, Text;
        public bool Whole;
        public Route Route;
        public Action<EffectContext, float, string> Apply;   // null bei Weg E (eigene Hooks)
    }

    internal static class SpecialAffixes
    {
        internal static readonly List<SpecialAffix> All = new List<SpecialAffix>();
        static readonly Dictionary<string, SpecialAffix> byId = new Dictionary<string, SpecialAffix>();

        internal static SpecialAffix Find(string id)
        {
            SpecialAffix a;
            return id != null && byId.TryGetValue(id, out a) ? a : null;
        }

        internal static SpecialAffix Add(string id, Route route, string text, bool whole)
        {
            SpecialAffix a = new SpecialAffix { Id = id, Route = route, Text = text, Whole = whole };
            All.Add(a);
            byId[id] = a;
            return a;
        }

        // Wirkung nachtragen (Task 5-8)
        internal static void Bind(string id, Action<EffectContext, float, string> apply)
        {
            SpecialAffix a = Find(id);
            if (a == null) throw new ArgumentException("unbekanntes Affix " + id);
            a.Apply = apply;
        }

        static readonly string[] AttrName = { "Strength", "Dexterity", "Intelligence" };
        static readonly string[] AttrKey = { "str", "dex", "int" };

        static SpecialAffixes()
        {
            Add("sfu.melee-to-bow", Route.R, "Melee modifiers on Allocated Passives in Radius apply to Bows instead", true);
            Add("sfu.curse-kill-immunity", Route.E, "Killing a Cursed enemy grants +100% Elemental Ailment Resistance for {0} seconds", true);
            Add("sfu.stagger-hit-recover", Route.E, "{0}% of Damage taken from Hits that Stagger you is Recovered as Life", true);
            Add("sfu.reserved-life-loss", Route.E, "Life lost to Hits is Reserved and only lost after {0} seconds without taking Damage to Life", true);
            Add("sfu.res-cap-highest", Route.S, "Elemental Resistances are capped by your highest Maximum Elemental Resistance, lowered by {0}%", true);
            Add("sfu.quench-str", Route.R, "-1 Strength per 1 Strength on Allocated Passives in Radius; {0}% increased Life Regeneration per 10 Strength there", true);
            Add("sfu.quench-int", Route.R, "-1 Intelligence per 1 Intelligence on Allocated Passives in Radius; {0}% increased Eitr Regeneration per 10 Intelligence there", true);
            Add("sfu.quench-dex", Route.R, "-1 Dexterity per 1 Dexterity on Allocated Passives in Radius; {0}% increased Movement Speed per 10 Dexterity there", true);
            Add("sfu.ascend-str", Route.R, "-1 Strength per 1 Strength on Allocated Passives in Radius; {0}% increased Life Regeneration per 10 Strength there, 2% reduced per 10 on Unallocated Passives; +5% Critical Damage per 10 Strength on Unallocated Passives in Radius", true);
            Add("sfu.ascend-int", Route.R, "-1 Intelligence per 1 Intelligence on Allocated Passives in Radius; {0}% increased Eitr Regeneration per 10 Intelligence there, 2% reduced per 10 on Unallocated Passives; 3% increased Ailment Damage per 10 Intelligence on Unallocated Passives in Radius", true);
            Add("sfu.ascend-dex", Route.R, "-1 Dexterity per 1 Dexterity on Allocated Passives in Radius; {0}% increased Movement Speed per 10 Dexterity there, 2% reduced per 10 on Unallocated Passives; 5% increased Accuracy per 10 Dexterity on Unallocated Passives in Radius", true);
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                    if (a != b)
                        Add("sfu.attr-" + AttrKey[a] + "-to-" + AttrKey[b], Route.R,
                            AttrName[a] + " from Passives in Radius is Transformed to " + AttrName[b], true);
            Add("sfu.shield-to-armour", Route.R, "Increases and Reductions to Rune Shield in Radius apply to Armour at {0}% of their value", true);
            Add("sfu.life-to-shield", Route.R, "Increases and Reductions to maximum Life in Radius apply to Rune Shield at {0}% of their value", true);
            Add("sfu.life-to-eitr", Route.R, "Increases and Reductions to maximum Life in Radius apply to maximum Eitr at {0}% of their value", true);
            Add("sfu.fevered-notables", Route.R, "Notable Passives in Radius instead grant 10% increased Eitr Cost and 20% increased Spell Damage", true);
            Add("sfu.shieldwall-notables", Route.R, "Notable Passives in Radius instead grant: Minions take 20% increased Damage", true);
            Add("sfu.hastening-notables", Route.R, "Notable Passives in Radius instead grant: Minions have 25% reduced maximum Life", true);
            Add("sfu.per-magic-item", Route.S, "{0}% increased Damage for each Magic Item equipped", true);
            Add("sfu.per-curse-on-you", Route.S, "{0}% increased Damage for each Curse or Elemental Ailment on you", true);
            Add("sfu.life-per-int", Route.R, "+1 to maximum Life per {0} Intelligence on Allocated Passives in Radius", true);
            Add("sfu.kill-blood-offering", Route.E, "On Kill: lose 1% of Life and Rune Shield and recover {0}% of Eitr", true);
            Add("sfu.full-shield-damage-taken", Route.S, "{0}% increased Damage taken while your Rune Shield is full", true);
            Add("sfu.swap-phys-frost", Route.R, "Increases and Reductions to Physical Damage in Radius apply to Frost Damage, and those to Frost Damage apply to Physical Damage", true);
            Add("sfu.all-to-fire", Route.R, "Increases and Reductions to other Damage Types in Radius apply to Fire Damage", true);
            Add("sfu.minion-block-heal", Route.E, "Minions Recover {0}% of their Life when they Block", true);
            Add("sfu.fragile-sprout", Route.E, "Gain a Fragile Sprout every second, up to {0}; 0.5% of Life Regenerated per second per Sprout; lose all Sprouts when Hit", true);
            Add("sfu.wounded-sprout", Route.E, "Gain {0} Fragile Sprouts when Hit, lose one every second; 0.5% of Life Regenerated per second per Sprout", true);
            Add("sfu.haste-while-burning", Route.S, "{0}% increased Movement, Attack and Cast Speed while Burning", true);
            Add("sfu.haste-while-chilled", Route.S, "{0}% increased Movement, Attack and Cast Speed while Chilled", true);
            Add("sfu.fire-per-buff", Route.S, "{0}% increased Fire Damage per Buff on you, up to 10 Buffs", true);
            Add("sfu.dexint-count-as-str", Route.R, "Dexterity and Intelligence on Allocated Passives in Radius also count as Strength", true);
            Add("sfu.kill-blood-tithe", Route.E, "On Kill: recover {0}% of Life and Rune Shield", true);
            Add("sfu.lightning-per-dex", Route.R, "Attacks gain {0}% of Physical Damage as extra Lightning per 10 Dexterity on Allocated Passives in Radius", true);
            foreach (EyeLine l in Auras.Lines) Add(l.Id, Route.S, l.Text, true);
        }
    }
}
