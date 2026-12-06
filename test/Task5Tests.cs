// Task 5: Weg S - Werte mit Bedingung, Zaehlung und Resistenz-Obergrenze. Geprueft wird die Wirkung der Apply-Funktionen
// auf ein frisches PoV-StatSet (die Socket-Schleife im Postfix braucht einen Spieler und gehoert in den Spiel-Selbsttest).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

static partial class UniqueJewelsTest
{
    static Type PT(string n) { return pov.GetType("PassiveTree." + n, true); }

    static object NewStatSet() { return Activator.CreateInstance(PT("StatSet"), true); }

    static object NewCtx(object stats)
    {
        Type c = Our("EffectContext");
        return Activator.CreateInstance(c, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                                        new object[] { stats, null, null, null, null }, null);
    }

    static void ApplyAffix(string id, float value, object ctx)
    {
        EnsureRegistered();
        Call(Our("SpecialS"), "BindAll");
        object a = Call(Our("SpecialAffixes"), "Find", id);
        if (a == null) throw new Exception("Affix fehlt: " + id);
        Delegate apply = (Delegate)Get(a, "Apply");
        if (apply == null) throw new Exception("Affix ohne Apply: " + id);
        apply.DynamicInvoke(ctx, value, null);
    }

    // Regeln (bedingte Mods) des StatSets als (Stat, Wert, erste Bedingung)
    static List<string> RulesOf(object stats)
    {
        List<string> r = new List<string>();
        foreach (object m in (IEnumerable)PT("StatSet").GetProperty("Rules", I).GetValue(stats, null))
        {
            Type mt = m.GetType();
            Array gates = (Array)mt.GetField("Gates").GetValue(m);
            string cond = gates != null && gates.Length > 0 ? gates.GetValue(0).GetType().GetField("When").GetValue(gates.GetValue(0)).ToString() : "-";
            r.Add(mt.GetField("Key").GetValue(m) + "=" + ((float)mt.GetField("Value").GetValue(m)).ToString("0.###",
                  System.Globalization.CultureInfo.InvariantCulture) + "@" + cond);
        }
        return r;
    }

    static float SumOf(object stats, string stat)
    {
        object s = Enum.Parse(PT("Stat"), stat);
        return (float)PT("StatSet").GetMethod("Sum", new[] { PT("Stat") }).Invoke(stats, new[] { s });
    }

    static void SetCounter(string what, int n)
    {
        IDictionary fake = (IDictionary)Our("SpecialS").GetField("FakeCounts", S).GetValue(null);
        fake[what] = n;
    }

    static void ClearCounters()
    {
        ((IDictionary)Our("SpecialS").GetField("FakeCounts", S).GetValue(null)).Clear();
    }

    static void T_BurningHaste()
    {
        object st = NewStatSet();
        ApplyAffix("sfu.haste-while-burning", 15, NewCtx(st));
        List<string> r = RulesOf(st);
        Check(r.Contains("MoveSpeedPct=0.15@Burning") && r.Contains("AttackSpeedPct=0.15@Burning") && r.Contains("CastSpeedPct=0.15@Burning"),
              "drei Regeln mit Bedingung Burning, Wert 0,15 (" + string.Join(", ", r.ToArray()) + ")");
    }

    static void T_ThinIceWard()
    {
        object st = NewStatSet();
        ApplyAffix("sfu.full-shield-damage-taken", 10, NewCtx(st));
        List<string> r = RulesOf(st);
        Check(r.Contains("DamageTakenPct=0.1@FullShield"), "Regel DamageTakenPct 0,1 bei FullShield (" + string.Join(", ", r.ToArray()) + ")");
    }

    static void T_DormantSeed()
    {
        object st = NewStatSet();
        SetCounter("magic-items", 0);
        ApplyAffix("sfu.per-magic-item", 10, NewCtx(st));
        Check(SumOf(st, "DamagePct") == 0f, "0 magische Teile: kein Schaden");
        st = NewStatSet();
        SetCounter("magic-items", 2);
        ApplyAffix("sfu.per-magic-item", 10, NewCtx(st));
        Check(Math.Abs(SumOf(st, "DamagePct") - 0.2f) < 1e-5, "2 magische Teile: 20 % (" + SumOf(st, "DamagePct") + ")");
        ClearCounters();
    }

    static void T_HearthfireChant()
    {
        object st = NewStatSet();
        SetCounter("buffs", 12);
        ApplyAffix("sfu.fire-per-buff", 3, NewCtx(st));
        // Mods mit Subject (Fire) landen bei PoV als Regel ohne Bedingung
        List<string> r = RulesOf(st);
        Check(r.Contains("DamagePct=0.3@-"), "12 Buffs, gedeckelt bei 10: 30 % Feuerschaden (" + string.Join(", ", r.ToArray()) + ")");
        ClearCounters();
    }

    static void T_PenitentsScourge()
    {
        object st = NewStatSet();
        SetCounter("ailments-on-you", 2);
        ApplyAffix("sfu.per-curse-on-you", 15, NewCtx(st));
        Check(Math.Abs(SumOf(st, "DamagePct") - 0.3f) < 1e-5, "2 Zustaende: 30 % (" + SumOf(st, "DamagePct") + ")");
        ClearCounters();
    }

    static void T_FrozenHaste()
    {
        object st = NewStatSet();
        SetCounter("chilled", 0);
        ApplyAffix("sfu.haste-while-chilled", 20, NewCtx(st));
        Check(SumOf(st, "MoveSpeedPct") == 0f, "nicht gekuehlt: kein Tempo");
        st = NewStatSet();
        SetCounter("chilled", 1);
        ApplyAffix("sfu.haste-while-chilled", 20, NewCtx(st));
        Check(Math.Abs(SumOf(st, "MoveSpeedPct") - 0.2f) < 1e-5 && Math.Abs(SumOf(st, "AttackSpeedPct") - 0.2f) < 1e-5 &&
              Math.Abs(SumOf(st, "CastSpeedPct") - 0.2f) < 1e-5, "gekuehlt: 20 % Lauf-, Angriffs- und Zaubertempo");
        ClearCounters();
    }

    static void T_YmirsBlood()
    {
        EnsureRegistered();
        Call(Our("SpecialS"), "Patch", testHarmony);
        MethodInfo cap = PT("Resistances").GetMethod("Cap", new[] { PT("StatSet"), PT("Subject") });
        object fire = Enum.Parse(PT("Subject"), "Fire"), frost = Enum.Parse(PT("Subject"), "Frost"), light = Enum.Parse(PT("Subject"), "Lightning");
        object st = NewStatSet();
        // +10 % maximale Feuerresistenz
        object m = PT("Mod").GetMethod("Over_", S).Invoke(null, new object[] { Enum.Parse(PT("Stat"), "ResistanceCap"), 0.10f,
            MakeSubjects("Fire") });
        PT("Mod").GetField("Form").SetValue(m, Enum.Parse(PT("Form"), "Flat"));
        Array arr = Array.CreateInstance(PT("Mod"), 1); arr.SetValue(m, 0);
        PT("StatSet").GetMethod("AddAll", new[] { typeof(IEnumerable<>).MakeGenericType(PT("Mod")) }).Invoke(st, new object[] { arr });
        float fireBefore = (float)cap.Invoke(null, new[] { st, fire }), frostBefore = (float)cap.Invoke(null, new[] { st, frost });
        Check(fireBefore > frostBefore, "Ausgang: Feuer-Obergrenze hoeher als Frost (" + fireBefore + " / " + frostBefore + ")");
        ApplyAffix("sfu.res-cap-highest", 5, NewCtx(st));
        float f = (float)cap.Invoke(null, new[] { st, fire }), c = (float)cap.Invoke(null, new[] { st, frost }), l = (float)cap.Invoke(null, new[] { st, light });
        float drop = fireBefore > 1.5f ? 5f : 0.05f;
        Check(Math.Abs(c - (fireBefore - drop)) < 1e-4 && Math.Abs(f - c) < 1e-4 && Math.Abs(l - c) < 1e-4,
              "alle drei Obergrenzen = hoechste minus 5 % (" + f + " / " + c + " / " + l + ")");
        object other = NewStatSet();
        Check(Math.Abs((float)cap.Invoke(null, new[] { other, frost }) - frostBefore) < 1e-4, "anderes StatSet unveraendert");
    }

    static Array MakeSubjects(params string[] names)
    {
        Array a = Array.CreateInstance(PT("Subject"), names.Length);
        for (int i = 0; i < names.Length; i++) a.SetValue(Enum.Parse(PT("Subject"), names[i]), i);
        return a;
    }
}
