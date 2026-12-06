// Weg E: reine Logik fuer Stapel, Ledger und Anteile (ohne Valheim-Typen, offline testbar) und Voelva's Bane als PoV-Regel
// mit Ereignis-Gate. Die Hooks, die diese Logik im Spiel ausloesen, stehen in JewelEvents.cs.
using System;
using System.Collections.Generic;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    // Spring Bud (grow): +1 je Sekunde bis Max, Treffer -> 0. Wounded Bud (!grow): Treffer -> voll (Max), -1 je Sekunde.
    internal sealed class SproutStacks
    {
        public int Stacks;
        public int Max;
        readonly bool grow;
        float acc;

        public SproutStacks(int max, bool grow) { Max = max; this.grow = grow; }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (grow)
            {
                if (Stacks >= Max) { Stacks = Max; acc = 0f; return; }
                acc += dt;
                while (acc >= 1f) { acc -= 1f; if (Stacks < Max) Stacks++; }
                return;
            }
            if (Stacks <= 0) { Stacks = 0; acc = 0f; return; }
            acc += dt;
            while (acc >= 1f && Stacks > 0) { acc -= 1f; Stacks--; }
            if (Stacks == 0) acc = 0f;
        }

        public void OnHit()
        {
            acc = 0f;
            Stacks = grow ? 0 : Math.Max(0, Max);
        }

        public void Reset() { Stacks = 0; acc = 0f; }

        // Anteil des max. Lebens je Sekunde: 0,5 % je Sprosse
        internal static float RegenShare(int stacks) { return Math.Max(0, stacks) * 0.005f; }
    }

    // Draugr's Bargain: Lebensverlust aus Treffern wird reserviert und erst nach delay Sekunden ohne neuen Treffer faellig.
    // Reserviert wird hoechstens das Leben vor dem Treffer (abzueglich schon Reserviertem); der Rest wirkt sofort. So macht
    // Dauerbeschuss nicht unsterblich.
    internal sealed class DraugrLedger
    {
        public float Reserved;
        public float LastHit;
        public readonly float Delay;

        public DraugrLedger(float delay) { Delay = delay; }

        // Gibt zurueck, was nicht reserviert wird und sofort wirkt
        public float Reserve(float amount, float now, float lifeBefore)
        {
            if (!(amount > 0f)) return 0f;
            LastHit = now;
            float room = Math.Max(0f, lifeBefore - Reserved);
            float taken = Math.Min(amount, room);
            Reserved += taken;
            return amount - taken;
        }

        public float Due(float now)
        {
            if (Reserved <= 0f || now - LastHit < Delay - 1e-4f) return 0f;
            float d = Reserved;
            Reserved = 0f;
            return d;
        }

        public void Reset() { Reserved = 0f; }
    }

    // Anteile beim Kill als Bruchteil des jeweiligen Maximums: { Leben, Rune Shield, Eitr }
    internal static class KillShares
    {
        internal static float[] Of(string affixId, float v)
        {
            switch (affixId)
            {
                case "sfu.kill-blood-offering": return new[] { -0.01f, -0.01f, v / 100f };
                case "sfu.kill-blood-tithe": return new[] { v / 100f, v / 100f, 0f };
            }
            return null;
        }
    }

    // Scarred Hide: pct % des Schadens eines Treffers, der dich taumeln laesst, als Leben zurueck
    internal static class ScarredHide
    {
        internal static float Recover(float damage, float pct, bool staggered)
        {
            if (!staggered || !(damage > 0f) || !(pct > 0f)) return 0f;
            return damage * pct / 100f;
        }
    }

    internal static class SpecialE
    {
        static bool bound;
        static System.Reflection.MethodInfo mGateOn;
        static Type tTrigger;
        static System.Reflection.FieldInfo fModGates;

        internal static void BindAll()
        {
            if (bound) return;
            bound = true;
            // Voelva's Bane: nach dem Kill eines verfluchten Gegners v Sekunden +100 % Resistenz gegen Elementar-Zustaende.
            // PoV wertet das Gate (After Kill, Fenster v, Over VsCursed) live ueber seine Ereignis-Zeiten aus.
            SpecialAffixes.Bind("sfu.curse-kill-immunity", (c, v, r) =>
            {
                Resolve();
                object mod = PovRefs.mModOver.Invoke(null, new object[] { EffectContext.StatOf("AilmentResistPct"), 1f,
                                                                        EffectContext.SubjectsOf(new[] { "Burning", "Chill", "Shock" }) });
                PovRefs.fModForm.SetValue(mod, Enum.Parse(PovRefs.tForm, "Flat"));
                object gate = mGateOn.Invoke(null, new object[] { Enum.Parse(tTrigger, "Kill"), v, Enum.Parse(PovRefs.tSubject, "VsCursed") });
                Array gates = Array.CreateInstance(gate.GetType(), 1);
                gates.SetValue(gate, 0);
                fModGates.SetValue(mod, gates);
                c.PushMod(mod);
            });
        }

        static void Resolve()
        {
            if (mGateOn != null) return;
            Type tGate = AccessTools.TypeByName("PassiveTree.Gate");
            tTrigger = AccessTools.TypeByName("PassiveTree.Trigger");
            fModGates = AccessTools.Field(PovRefs.tMod, "Gates");
            mGateOn = tGate != null ? AccessTools.Method(tGate, "On") : null;
            if (mGateOn == null || tTrigger == null || fModGates == null)
                throw new InvalidOperationException("PoVs Gate.On, Trigger oder Mod.Gates fehlt");
        }
    }
}
