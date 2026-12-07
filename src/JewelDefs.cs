// Die 67 Juwelen aus Docs\PoV-Unique-Jewels-Entwurf.md, Abschnitt 5. Wirkungszeilen im Format von PoVs uniqueItems[].lines:
// Weg N = PoV-eigene Zeile (unique.stat, jewel.tear-small), Wege S/R/E = eigene Affixe "sfu.*" (SpecialAffixes.cs).
// Einheiten wie in PoVs Katalog: Inc/More als Anteil (0.10 = 10 %), Flat bei Prozent-Stats als Anteil, Native = Grundwert.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Senfdeckel.PoVUniqueJewels
{
    internal sealed class JewelDef
    {
        public string Key, Name, Flavor, Boss, LinesJson;
        public Color Tint;
        public int Radius;      // -1 = ohne, 0/1/2 = S/M/L (PoV Kind.FixedRadius)
        public bool Corrupt;
        public char Tier;       // e/m/s/b
        public string Id { get { return "SF_UniqueJewel_" + Key; } }
    }

    internal static class JewelDefs
    {
        const int None = -1, Sm = 0, Md = 1, Lg = 2;

        static readonly Color Str = new Color(1f, 0.45f, 0.35f), Dex = new Color(0.45f, 0.9f, 0.45f),
            Int = new Color(0.45f, 0.65f, 1f), Fire = new Color(1f, 0.5f, 0.15f), Frost = new Color(0.5f, 0.85f, 1f),
            Storm = new Color(1f, 0.92f, 0.35f), Minion = new Color(0.75f, 0.55f, 1f), Aura = new Color(1f, 0.82f, 0.4f),
            Guard = new Color(0.8f, 0.65f, 0.45f), Blood = new Color(0.85f, 0.15f, 0.2f), Rune = new Color(0.5f, 1f, 0.95f),
            Wild = new Color(0.85f, 0.85f, 0.9f);

        internal static float TierWeight(char t)
        {
            switch (t) { case 'e': return 2f; case 'm': return 1.5f; case 's': return 0.8f; case 'b': return 0.5f; }
            return 0f;
        }

        internal static int MinLevel(char t)
        {
            switch (t) { case 'e': return 20; case 'm': return 43; case 's': return 77; case 'b': return 97; }
            return 20;
        }

        // Anteil am Gesamtgewicht des Pools nach Stufengewicht (ohne abgeschaltete Juwelen: siehe KindRegistry).
        internal static float PoolWeight(JewelDef d, float total)
        {
            float sum = 0f;
            foreach (JewelDef x in All) sum += TierWeight(x.Tier);
            return sum <= 0f ? 0f : total * TierWeight(d.Tier) / sum;
        }

        internal static JewelDef Find(string id)
        {
            foreach (JewelDef d in All) if (d.Id == id) return d;
            return null;
        }

        // ------------------------------------------------------------------ JSON-Bausteine

        static string N(float v) { return v.ToString("0.#####", CultureInfo.InvariantCulture); }

        static string Q(string s) { return "\"" + s + "\""; }

        // Ein Pool-Eintrag {stat, form, subjects, min, max}
        internal static string E(string stat, string form, float min, float max, params string[] subj)
        {
            StringBuilder b = new StringBuilder("{\"stat\":" + Q(stat) + ",\"form\":" + Q(form));
            if (subj.Length > 0)
            {
                b.Append(",\"subjects\":[");
                for (int i = 0; i < subj.Length; i++) b.Append((i > 0 ? "," : "") + Q(subj[i]));
                b.Append("]");
            }
            b.Append(",\"min\":" + N(min) + ",\"max\":" + N(max) + "}");
            return b.ToString();
        }

        // unique.stat mit genau einem Eintrag
        static string U(string stat, string form, float min, float max, params string[] subj)
        {
            return "{\"affix\":\"unique.stat\",\"pool\":[" + E(stat, form, min, max, subj) + "]}";
        }

        // unique.stat mit Pool (gewuerfelt wird count Eintraege)
        static string UPool(int count, params string[] entries)
        {
            return "{\"affix\":\"unique.stat\"" + (count > 1 ? ",\"count\":" + count + ",\"distinct\":true" : "") +
                   ",\"pool\":[" + string.Join(",", entries) + "]}";
        }

        // jewel.tear-small: zugeteilte kleine Passive im Radius geben zusaetzlich
        static string TearSmall(params string[] entries)
        {
            return "{\"affix\":\"jewel.tear-small\",\"pool\":[" + string.Join(",", entries) + "]}";
        }

        // eigenes Affix sfu.*
        static string X(string id, float min, float max)
        {
            return "{\"affix\":" + Q(id) + ",\"min\":" + N(min) + ",\"max\":" + N(max) + "}";
        }

        // Auswahl aus eigenen Affixen (Heimdall's Eye): count verschiedene, ab lateLevel lateCount.
        // PoV selbst wuerfelt aus "oneOf" immer nur eine Alternative; die uebrigen wuerfelt OneOfRolls nach (dort die
        // Begruendung). Jede Alternative traegt "lateCount" OHNE "lateLevel": das aendert ihren Wurf nicht, hebt aber die
        // Obergrenze, bis zu der PoV den Wurf noch als aktuell ansieht (UniqueItems.Stale).
        static string OneOf(int count, int lateLevel, int lateCount, params string[] alternatives)
        {
            int most = Math.Max(count, lateLevel > 0 ? lateCount : 0);
            if (most > 1)
            {
                alternatives = (string[])alternatives.Clone();
                for (int i = 0; i < alternatives.Length; i++)
                    alternatives[i] = alternatives[i].Substring(0, alternatives[i].Length - 1) + ",\"lateCount\":" + most + "}";
            }
            return "{\"oneOf\":[" + string.Join(",", alternatives) + "],\"count\":" + count + ",\"distinct\":true" +
                   (lateLevel > 0 ? ",\"lateLevel\":" + lateLevel + ",\"lateCount\":" + lateCount : "") + "}";
        }

        static readonly string[] ElementalAilments = { "Burning", "Chill", "Shock" };

        static JewelDef D(string name, char tier, int radius, bool corrupt, string boss, Color tint, string flavor,
                          params string[] lines)
        {
            string key = name.Replace("ö", "o").Replace("ä", "a").Replace("ü", "u");
            StringBuilder k = new StringBuilder();
            foreach (char c in key) if (char.IsLetterOrDigit(c) && c < 128) k.Append(c);
            return new JewelDef
            {
                Key = k.ToString(), Name = name, Tier = tier, Radius = radius, Corrupt = corrupt, Boss = boss, Tint = tint,
                Flavor = flavor, LinesJson = "[" + string.Join(",", lines) + "]"
            };
        }

        // Heimdall's Eye: je PoV-Aura drei Zeilen (Tabelle und Wirkung in SpecialAura.cs)
        static string[] EyeLines()
        {
            List<string> l = new List<string>();
            foreach (EyeLine e in Auras.Lines) l.Add(X(e.Id, e.Min, e.Max));
            return l.ToArray();
        }

        static JewelDef[] Build()
        {
            const bool K = true, _ = false;
            return new[]
            {
                D("Skadi's Draw", 's', Md, _, "Bonemass", Dex, "The huntress never closes to the blade's length.",
                  X("sfu.melee-to-bow", 1, 1)),
                D("Song of Embers", 'e', None, _, null, Fire, "Sing to the fire, and it sings back softer.",
                  U("ResistancePct", "Flat", 0.10f, 0.15f, "Fire"), U("AilmentResistPct", "Flat", 0.15f, 0.25f, ElementalAilments)),
                D("Völva's Bane", 'm', None, _, null, Int, "The seeress's own words turn on those who curse.",
                  U("AttrIntelligence", "Native", 5, 15), X("sfu.curse-kill-immunity", 4, 4)),
                D("Thunder Cloak", 'e', None, _, null, Storm, "Wrapped in the storm, untouched by it.",
                  U("ResistancePct", "Flat", 0.10f, 0.15f, "Lightning"), U("AilmentResistPct", "Flat", 0.15f, 0.25f, ElementalAilments)),
                D("Unmoving Stone", 'e', None, _, null, Guard, "The fjord-stone does not stagger.",
                  U("StaggerRecoveryPct", "Native", 1f, 2f), U("BlockPowerPct", "Inc", 0.10f, 0.20f)),
                D("Scarred Hide", 'm', None, _, null, Blood, "Every blow that rocks you leaves something behind.",
                  X("sfu.stagger-hit-recover", 20, 30)),
                D("Draugr's Bargain", 'b', None, _, "SeekerQueen", Blood, "The dead pay their debts late, but they pay.",
                  U("ShieldPct", "More", -1f, -1f), U("MaxHealthPct", "More", 0.15f, 0.20f), X("sfu.reserved-life-loss", 2, 2)),
                D("Jarl's Guile", 'e', None, _, null, Dex, "A jarl's eye finds the gap in any shieldwall.",
                  U("AccuracyPct", "Inc", 0.15f, 0.20f), U("AttrDexterity", "Inc", 0.04f, 0.06f)),
                D("Jarl's Dominion", 'm', None, _, null, Wild, "All the hall answers to one seat.",
                  U("MaxHealthPct", "Inc", 0.04f, 0.04f), U("DefencesPct", "Native", 0.05f, 0.05f),
                  U("AttrStrength", "Inc", 0.03f, 0.05f), U("AttrDexterity", "Inc", 0.03f, 0.05f), U("AttrIntelligence", "Inc", 0.03f, 0.05f)),
                D("Jarl's Iron", 'e', None, _, null, Str, "The jarl's arm is the jarl's law.",
                  U("DamagePct", "Inc", 0.08f, 0.10f), U("AttrStrength", "Inc", 0.04f, 0.06f)),
                D("Jarl's Counsel", 'e', None, _, null, Int, "A word in the right ear cuts deeper than steel.",
                  U("CritChance", "Inc", 0.20f, 0.30f), U("AttrIntelligence", "Inc", 0.04f, 0.06f)),
                D("Ymir's Blood", 'b', None, _, "GoblinKing", Frost, "From the giant's blood came every sea, every flame, every storm.",
                  U("ResistancePct", "Flat", -0.80f, -0.70f, "Elemental"), X("sfu.res-cap-highest", 4, 6)),
                D("Brittle Guard", 'e', None, _, null, Guard, "Hold the shield high and forget what lies beneath.",
                  U("BlockPowerPct", "Inc", 0.10f, 0.15f), U("AilmentResistPct", "Flat", -0.10f, -0.10f, ElementalAilments)),
                D("Bifrost Gleam", 's', None, _, "Dragon", Aura, "Every colour of the bridge, poured into your will.",
                  U("AuraEffectPct", "Native", 0.10f, 0.15f)),
                D("Quenched Sinew", 'm', Md, _, "Eikthyr", Str, "Iron plunged in the stream comes out harder and quieter.",
                  X("sfu.quench-str", 2, 2)),
                D("Quenched Thought", 'm', Md, _, "Eikthyr", Int, "A cooled mind holds its edge.",
                  X("sfu.quench-int", 2, 2)),
                D("Quenched Stride", 'm', Md, _, "Eikthyr", Dex, "Swift feet, steady breath.",
                  X("sfu.quench-dex", 1, 1)),
                D("Weight of Dread", 'm', None, _, null, Int, "Fear has a weight, and it settles on your foes.",
                  U("ResistancePct", "Flat", 0.10f, 0.15f, "Elemental"),
                  UPool(2, E("EffectDurationPct", "Inc", 0.20f, 0.30f, "Curse"), E("AilmentEffectPct", "Inc", 0.10f, 0.15f, "Curse"),
                        E("DamagePct", "Inc", 0.05f, 0.08f, "VsCursed"))),
                D("Ascended Sinew", 's', Md, _, "gd_king", Str, "What the body gives up, the body becomes.",
                  X("sfu.ascend-str", 3, 3)),
                D("Ascended Thought", 's', Md, _, "gd_king", Int, "Thought freed of habit runs further.",
                  X("sfu.ascend-int", 3, 3)),
                D("Ascended Stride", 's', Md, _, "gd_king", Dex, "The path forgets the feet that walked it.",
                  X("sfu.ascend-dex", 3, 3)),
                D("Heimdall's Eye", 'b', None, _, "Fader", Aura, "The watchman sees the auras burn on every warrior.",
                  U("MaxHealthPct", "Inc", 0.04f, 0.06f), U("MaxEitrPct", "Inc", 0.04f, 0.06f), U("ShieldPct", "Inc", 0.04f, 0.06f),
                  OneOf(2, 150, 3, EyeLines())),
                D("Troll's Riddle", 's', Lg, K, "PT_Morgrim", Int, "The troll asked a question no fist could answer.",
                  U("AttrIntelligence", "Native", 16, 24), X("sfu.attr-str-to-int", 1, 1)),
                D("Fox's Scheme", 's', Lg, K, "PT_Morgrim", Dex, "The fox plans in the den and runs in the field.",
                  U("AttrDexterity", "Native", 16, 24), X("sfu.attr-int-to-dex", 1, 1)),
                D("Smith's Lesson", 's', Lg, K, "PT_Morgrim", Str, "Every rune you learned, the hammer teaches again.",
                  U("AttrStrength", "Native", 16, 24), X("sfu.attr-int-to-str", 1, 1)),
                D("Owl's Patience", 's', Lg, K, "PT_Morgrim", Int, "The owl waits until the mouse has finished running.",
                  U("AttrIntelligence", "Native", 16, 24), X("sfu.attr-dex-to-int", 1, 1)),
                D("River's Dance", 's', Lg, K, "PT_Morgrim", Dex, "The river does not push the stone. It goes around.",
                  U("AttrDexterity", "Native", 16, 24), X("sfu.attr-str-to-dex", 1, 1)),
                D("Boulder's Rest", 's', Lg, K, "PT_Morgrim", Str, "A boulder at rest is still a boulder.",
                  U("AttrStrength", "Native", 16, 24), X("sfu.attr-dex-to-str", 1, 1)),
                D("Runes into Iron", 'b', Lg, K, "PT_MistMother", Guard, "The ward forgot its runes and remembered being iron.",
                  U("ArmorPct", "Inc", 0.15f, 0.20f), X("sfu.shield-to-armour", 200, 200)),
                D("Rune-Warded Heart", 'b', Lg, K, "PT_MistMother", Rune, "The heart beats behind the runes now.",
                  U("ShieldPct", "Inc", 0.03f, 0.06f), X("sfu.life-to-shield", 100, 100)),
                D("Fevered Rune", 'm', Sm, K, null, Int, "Burn bright, burn costly.",
                  U("AttrIntelligence", "Native", 5, 10), X("sfu.fevered-notables", 1, 1)),
                D("Shieldwall Oath", 'm', Md, K, null, Minion, "Your dead stand shoulder to shoulder.",
                  U("DamagePct", "Inc", 0.35f, 0.45f, "Minion"), U("DamageTakenPct", "Inc", -0.12f, -0.10f, "Minion"),
                  X("sfu.shieldwall-notables", 1, 1)),
                D("Seidr Blood", 'b', Lg, K, "PT_MistMother", Int, "Blood becomes seidr, and seidr becomes power.",
                  U("MaxEitrPct", "Inc", 0.15f, 0.20f), X("sfu.life-to-eitr", 200, 200)),
                D("Dormant Seed", 'm', None, K, null, Wild, "Lesser things, gathered, wake something greater.",
                  X("sfu.per-magic-item", 8, 12)),
                D("Hastening Oath", 'm', Md, K, null, Minion, "Your dead do not tarry.",
                  U("AttackSpeedPct", "Inc", 0.12f, 0.16f, "Minion"), X("sfu.hastening-notables", 1, 1)),
                D("Bared Guard", 'e', None, K, null, Guard, "Every shield has a back.",
                  U("BlockPowerPct", "Inc", 0.10f, 0.15f), U("DamageTakenPct", "Inc", 0.08f, 0.12f)),
                D("Penitent's Scourge", 'm', None, K, null, Blood, "Each wound you carry sharpens the next blow.",
                  X("sfu.per-curse-on-you", 10, 20)),
                D("Barrow Dust", 'e', None, K, null, Minion, "Short is the second life, but fierce.",
                  U("EffectDurationPct", "Inc", -0.20f, -0.10f, "Minion"), U("DamagePct", "Inc", 0.08f, 0.12f, "Minion"),
                  U("AttackSpeedPct", "Inc", 0.07f, 0.10f, "Minion"), U("MoveSpeedPct", "Native", 0.03f, 0.05f, "Minion")),
                D("Healer's Lore", 'm', Md, _, null, Blood, "Know the body, and the body endures.",
                  U("MaxHealthPct", "Inc", 0.06f, 0.08f), X("sfu.life-per-int", 3, 3)),
                D("Fetch-Wraiths", 'e', None, _, null, Minion, "They walk ahead of you, and the road is never empty.",
                  U("MoveSpeedPct", "Native", 0.05f, 0.10f, "Minion"), U("DamageTakenPct", "Inc", -0.05f, -0.03f, "Minion")),
                D("Night-Stalker's Haste", 'm', None, _, null, Dex, "Gone before the torch turns.",
                  U("EitrRegenPct", "Inc", 0.10f, 0.10f), U("MoveSpeedPct", "Inc", 0.04f, 0.04f),
                  U("AttackSpeedPct", "Inc", 0.04f, 0.04f), U("CastSpeedPct", "Inc", 0.04f, 0.04f)),
                D("Blood Offering", 'e', None, K, null, Blood, "A drop for every death, and the gods drink.",
                  X("sfu.kill-blood-offering", 2, 2)),
                D("Ox Shoulders", 'e', None, _, null, Str, "Broad backs, short thoughts.",
                  U("AttrStrength", "Inc", 0.04f, 0.06f), U("AttrDexterity", "Inc", 0.04f, 0.06f),
                  U("AttrIntelligence", "Inc", -0.15f, -0.10f)),
                D("Thin Ice Ward", 'e', None, K, null, Rune, "The ward wakes quickly, and breaks just as quickly.",
                  U("ShieldDelayPct", "Native", -0.20f, -0.20f), X("sfu.full-shield-damage-taken", 10, 10)),
                D("Rimesteel", 's', Md, _, null, Frost, "Steel forged in the cold remembers it.",
                  X("sfu.swap-phys-frost", 1, 1)),
                D("Kindling", 'e', None, K, null, Fire, "Burn what you find, and find less.",
                  U("AilmentDamagePct", "Inc", 0.20f, 0.30f, "Burning"), U("ItemQuantityPct", "Native", -0.10f, -0.10f)),
                D("Raider's Thrift", 'e', None, _, null, Wild, "Waste nothing on the longship.",
                  U("EitrCostPct", "Inc", -0.03f, -0.03f), U("EffectDurationPct", "Inc", 0.04f, 0.04f),
                  U("ReservationEfficiencyPct", "Inc", 0.04f, 0.04f)),
                D("Raider's Endurance", 'e', None, _, null, Guard, "Long voyages, longer memories.",
                  U("AilmentResistPct", "Flat", 0.10f, 0.10f, ElementalAilments), U("MeadPowerPct", "Inc", 0.10f, 0.10f)),
                D("Raider's Rite", 'e', None, _, null, Aura, "The rite before the raid makes the raid.",
                  U("AilmentEffectPct", "Inc", 0.04f, 0.04f, "Curse"), U("MeadPowerPct", "Inc", 0.08f, 0.08f),
                  U("AuraEffectPct", "Native", 0.03f, 0.03f)),
                D("Born of Muspel", 's', Md, _, null, Fire, "In Muspelheim, everything is fire in the end.",
                  X("sfu.all-to-fire", 1, 1)),
                D("Ironbound Host", 'e', None, _, null, Minion, "Your dead wear iron, and the iron holds.",
                  U("MaxHealthPct", "Inc", 0.05f, 0.15f, "Minion"), X("sfu.minion-block-heal", 2, 2)),
                D("Spring Bud", 'm', None, _, null, Blood, "Tender growth, easily bruised.",
                  X("sfu.fragile-sprout", 10, 10)),
                D("Burning Haste", 'e', None, _, null, Fire, "Run, burning one, run.",
                  X("sfu.haste-while-burning", 10, 20)),
                D("Fire and Rime", 'e', None, _, null, Frost, "Where Muspel's sparks met Niflheim's ice, the world began.",
                  U("DamagePct", "Inc", 0.18f, 0.25f, "Fire"), U("DamagePct", "Inc", 0.18f, 0.25f, "Frost"),
                  U("AilmentBuildPct", "Inc", 0.05f, 0.05f, "Burning", "Chill")),
                D("Hearthfire Chant", 'm', None, _, null, Fire, "Every blessing feeds the flame.",
                  X("sfu.fire-per-buff", 2, 3)),
                D("Bare-Knuckle Saga", 'm', Md, _, null, Str, "Some sagas are written with the fist.",
                  U("RangePct", "Inc", 0.10f, 0.15f, "Fists"), TearSmall(E("Spd_Unarmed", "Inc", 0.01f, 0.01f))),
                D("Every Arm a Hammer", 's', Md, _, null, Str, "Whatever you strike with, strike like Thor.",
                  X("sfu.dexint-count-as-str", 1, 1)),
                D("Black Smoke", 'e', None, _, null, Fire, "The tar burns long after the flame is gone.",
                  U("DamagePct", "Inc", 0.10f, 0.15f, "Fire"), U("AilmentDamagePct", "Inc", 0.10f, 0.10f, "Burning")),
                D("Woodsman's Aim", 'm', None, _, null, Dex, "One arrow, two hares.",
                  U("ProjectilePierce", "Native", 1, 1), U("DamagePct", "Inc", 0.10f, 0.10f, "Projectile")),
                D("Blood Tithe", 'e', None, _, null, Blood, "The tithe is paid in blood, never in seidr.",
                  U("EitrRegenPct", "More", -1f, -1f), X("sfu.kill-blood-tithe", 1, 1)),
                D("Raider's Fury", 'e', None, _, null, Blood, "Rage is the cheapest fuel aboard.",
                  U("EffectDurationPct", "Inc", 0.04f, 0.04f), U("RageFlat", "Flat", 5, 5), U("EitrCostPct", "Inc", -0.05f, -0.05f)),
                D("Wounded Bud", 'm', None, _, null, Blood, "It grows fastest where it was cut.",
                  X("sfu.wounded-sprout", 5, 5)),
                D("Frozen Haste", 'e', None, _, null, Frost, "The cold bites, and you run from it.",
                  X("sfu.haste-while-chilled", 10, 20)),
                D("Thunder in the Veins", 'm', Md, _, null, Storm, "Quick hands carry the storm.",
                  U("GainAsExtra", "Native", 0.02f, 0.03f, "Physical", "Lightning"), X("sfu.lightning-per-dex", 1, 1)),
                D("Funeral Spark", 'e', None, _, null, Fire, "The pyre lights itself.",
                  U("DamagePct", "Inc", 0.10f, 0.15f, "Fire"), U("KillExplosionChance", "Native", 0.05f, 0.05f, "VsBurning")),
                D("Hersir's Reach", 'e', None, _, null, Str, "The hersir's spear is a pace longer than yours.",
                  U("DamagePct", "Inc", 0.10f, 0.10f, "Attack"), U("RangePct", "Inc", 0.05f, 0.05f, "Melee")),
                D("Skald's Devotion", 'b', None, _, "PT_Rungard", Aura, "The skald sings one saga, and sings it best.",
                  UPool(1, E("GemLevel", "Flat", 1, 2, "Fire"), E("GemLevel", "Flat", 1, 2, "Frost"), E("GemLevel", "Flat", 1, 2, "Lightning"),
                        E("GemLevel", "Flat", 1, 2, "Physical"), E("GemLevel", "Flat", 1, 2, "Poison"), E("GemLevel", "Flat", 1, 2, "Spirit"),
                        E("GemLevel", "Flat", 1, 2, "Minion"), E("GemLevel", "Flat", 1, 2, "Spell"), E("GemLevel", "Flat", 1, 2, "Attack"),
                        E("GemLevel", "Flat", 1, 2, "Projectile"), E("GemLevel", "Flat", 1, 2, "Area"))),
            };
        }

        // Zuletzt: alle anderen statischen Felder (Farben, Listen) werden vorher initialisiert (Textreihenfolge).
        internal static readonly JewelDef[] All = Build();
    }
}
