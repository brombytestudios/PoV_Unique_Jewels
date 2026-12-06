// Heimdall's Eye: Zeilen, die nur wirken, solange eine bestimmte PoV-Aura auf dich wirkt. Eine Aura wirkt, wenn du sie
// selbst traegst (GemAuras.Has) oder ihr Buff auf dir liegt (GemAuras.held, Schluessel "<SpielerId>:<GemId>"; dort landen
// auch die eigenen Aura-Buffs). Bei einem Wechsel stoesst LiveWatch PoVs Neuberechnung an.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal sealed class EyeLine
    {
        public string Key, GemId, AuraName, Stat, Form, Text;
        public int N;
        public float Sign, Min, Max;
        public string[] Subjects;
        public string Id { get { return "sfu.eye-" + Key + "-" + N; } }
    }

    internal static class Auras
    {
        // Kurzname (Affix-Id), PoV-Gem-Id, Anzeigename
        static readonly string[,] Table = {
            { "runeveil", "rune-aura", "Rune Veil" }, { "plague", "poison-aura", "Plague Breath" },
            { "hearth", "renewal-aura", "Warm Hearth" }, { "steadfast", "endurance-aura", "Steadfast Circle" },
            { "gifts", "activate-aura", "Circle of Gifts" }, { "crown", "activate-air-aura", "Storm Crown" },
            { "retort", "effect-retort", "Answering Heat" }, { "rain", "effect-rain", "Rain Underfoot" },
            { "malice", "aura-curses", "Circle of Malice" } };

        internal static readonly string[] Ids;
        internal static readonly List<EyeLine> Lines = new List<EyeLine>();

        // Nur fuer den Offline-Test (GemAuras ist dort nicht ladbar): statt GemAuras.Has bzw. GemAuras.held.
        internal static Func<string, bool> HasOverride = null;
        internal static Func<string, bool> HeldOverride = null;

        static Auras()
        {
            Ids = new string[Table.GetLength(0)];
            for (int i = 0; i < Ids.Length; i++) Ids[i] = Table[i, 1];
            // Je Aura drei Zeilen auf PoV-Niveau (Werte in ganzen Prozent, Wirkung v/100).
            L("runeveil", "ShieldPct", "Inc", 1, 10, 15, "{0}% increased maximum Rune Shield");
            L("runeveil", "ShieldRegenPct", "Inc", 1, 15, 25, "{0}% increased Rune Shield recharge rate");
            L("runeveil", "ShieldDelayPct", "Inc", -1, 15, 25, "{0}% faster start of Rune Shield recharge");
            L("plague", "DamagePct", "Inc", 1, 15, 25, "{0}% increased Poison Damage", "Poison");
            L("plague", "PoisonResistPct", "Native", 1, 15, 25, "+{0}% Poison Resistance");
            L("plague", "AilmentDurationPct", "Inc", 1, 10, 15, "{0}% increased Duration of Ailments you inflict");
            L("hearth", "HealthRegenPct", "Inc", 1, 20, 30, "{0}% increased Health Regeneration rate");
            L("hearth", "StaminaRegenPct", "Inc", 1, 15, 20, "{0}% increased Stamina Regeneration rate");
            L("hearth", "FrostResistPct", "Native", 1, 15, 20, "+{0}% Frost Resistance");
            L("steadfast", "BlockPowerPct", "Inc", 1, 10, 15, "{0}% increased Block Power");
            L("steadfast", "StaggerResistPct", "Inc", 1, 15, 20, "{0}% increased Stagger Resistance");
            L("steadfast", "DamageTakenPct", "Inc", -1, 3, 5, "{0}% reduced Damage taken");
            L("gifts", "BuffDurationPct", "Inc", 1, 10, 20, "{0}% increased Buff Duration");
            L("gifts", "ReservationEfficiencyPct", "Inc", 1, 5, 8, "{0}% increased Reservation Efficiency");
            L("gifts", "MaxEitrPct", "Inc", 1, 6, 10, "{0}% increased maximum Eitr");
            L("crown", "DamagePct", "Inc", 1, 15, 25, "{0}% increased Lightning Damage", "Lightning");
            L("crown", "LightningResistPct", "Native", 1, 15, 20, "+{0}% Lightning Resistance");
            L("crown", "MoveSpeedPct", "Inc", 1, 4, 6, "{0}% increased Movement Speed");
            L("retort", "DamagePct", "Inc", 1, 15, 25, "{0}% increased Fire Damage", "Fire");
            L("retort", "FireResistPct", "Native", 1, 15, 20, "+{0}% Fire Resistance");
            L("retort", "AilmentDamagePct", "Inc", 1, 15, 20, "{0}% increased Burning Damage", "Burning");
            L("rain", "DamagePct", "Inc", 1, 15, 25, "{0}% increased Frost Damage", "Frost");
            L("rain", "WetEffectPct", "Inc", 1, 15, 25, "{0}% increased effect of Wet");
            L("rain", "EitrRegenPct", "Inc", 1, 15, 20, "{0}% increased Eitr Regeneration rate");
            L("malice", "AilmentEffectPct", "Inc", 1, 8, 12, "{0}% increased effect of Ailments you inflict");
            L("malice", "CritChance", "Inc", 1, 15, 25, "{0}% increased Critical Strike Chance");
            L("malice", "DamagePct", "Inc", 1, 8, 12, "{0}% increased Damage");
        }

        static void L(string key, string stat, string form, float sign, float min, float max, string text, params string[] subj)
        {
            int row = -1;
            for (int i = 0; i < Table.GetLength(0); i++) if (Table[i, 0] == key) row = i;
            int n = 1;
            foreach (EyeLine e in Lines) if (e.Key == key) n++;
            Lines.Add(new EyeLine
            {
                Key = key, GemId = Table[row, 1], AuraName = Table[row, 2], Stat = stat, Form = form, Sign = sign, Min = min,
                Max = max, N = n, Subjects = subj, Text = text + " while affected by " + Table[row, 2]
            });
        }

        internal static EyeLine Find(string affixId)
        {
            if (affixId == null || !affixId.StartsWith("sfu.eye-")) return null;
            foreach (EyeLine e in Lines) if (e.Id == affixId) return e;
            return null;
        }

        static MethodInfo mHas;
        static FieldInfo fHeld, fUntil;
        static bool resolved;

        static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            mHas = AccessTools.Method("PassiveTree.Gems.GemAuras:Has", new[] { typeof(string) });
            Type ga = AccessTools.TypeByName("PassiveTree.Gems.GemAuras");
            if (ga != null) fHeld = AccessTools.Field(ga, "held");
            Type held = ga != null ? ga.GetNestedType("Held", BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (held != null) fUntil = AccessTools.Field(held, "Until");
            if (mHas == null) PoVUniqueJewelsPlugin.WarnOnce("aura-has", "GemAuras.Has fehlt: Heimdall's Eye sieht keine eigenen Auren.");
            if (fHeld == null || fUntil == null) PoVUniqueJewelsPlugin.WarnOnce("aura-held", "GemAuras.held fehlt: Heimdall's Eye sieht keine Aura-Buffs.");
        }

        // Wirkt die Aura gemGemId gerade auf den lokalen Spieler?
        internal static bool Active(string gemId)
        {
            if (HasOverride != null) { if (HasOverride(gemId)) return true; }
            else
            {
                Resolve();
                try { if (mHas != null && (bool)mHas.Invoke(null, new object[] { gemId })) return true; }
                catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("aura-has-call", "GemAuras.Has: " + Unwrap(e).Message); }
            }
            if (HeldOverride != null) return HeldOverride(gemId);
            Resolve();
            return Held(gemId);
        }

        // Wie PoVs GemAuras.AddStats: ein Buff gilt bis 0,6 s nach Until.
        static bool Held(string gemId)
        {
            if (fHeld == null || fUntil == null) return false;
            try
            {
                IDictionary held = fHeld.GetValue(null) as IDictionary;
                if (held == null || held.Count == 0) return false;
                float now = UnityEngine.Time.time;
                string tail = ":" + gemId;
                foreach (DictionaryEntry e in held)
                {
                    string k = e.Key as string;
                    if (k == null || !k.EndsWith(tail, StringComparison.Ordinal) || e.Value == null) continue;
                    if ((float)fUntil.GetValue(e.Value) + 0.6f >= now) return true;
                }
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("aura-held-call", "GemAuras.held: " + Unwrap(e).Message); }
            return false;
        }

        static Exception Unwrap(Exception e) { while (e.InnerException != null) e = e.InnerException; return e; }
    }

    internal static class SpecialAura
    {
        static bool bound;

        internal static void BindAll()
        {
            if (bound) return;
            bound = true;
            foreach (EyeLine line in Auras.Lines)
            {
                EyeLine l = line;
                SpecialAffixes.Bind(l.Id, (c, v, r) =>
                {
                    if (!Auras.Active(l.GemId)) return;
                    c.Add(l.Stat, l.Sign * v / 100f, l.Form, l.Subjects);
                });
            }
            // LiveWatch: Zustand der Aura jeder gesockelten Eye-Zeile
            Effects.LiveParts.Add(id =>
            {
                EyeLine l = Auras.Find(id);
                return l == null ? null : "eye:" + l.GemId + "=" + (Auras.Active(l.GemId) ? "1" : "0");
            });
        }
    }
}
