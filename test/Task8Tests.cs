// Task 8: Weg E - Ereignisse und Stapel. Die Logik (Stapel, Ledger, Anteile) liegt in reinen Klassen ohne Valheim-Typen;
// die Hooks (Character.ApplyDamage, Character.Stagger, Humanoid.BlockAttack, PoVs EventGains.Fire) prueft der
// Cecil-Abgleich und der Spiel-Selbsttest. Voelva's Bane ist eine PoV-Regel mit Ereignis-Gate (nach Kill, 4 s, VsCursed).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

static partial class UniqueJewelsTest
{
    static object NewOur(string type, params object[] args)
    {
        return Activator.CreateInstance(Our(type), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, args, null);
    }

    static object Inv(object o, string method, params object[] args)
    {
        MethodInfo m = o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (m == null) throw new Exception("Methode fehlt: " + o.GetType().Name + "." + method);
        return m.Invoke(o, args);
    }

    static int Stacks(object o) { return (int)Get(o, "Stacks"); }

    static void T_BudStacks()
    {
        EnsureRegistered();
        object spring = NewOur("SproutStacks", 10, true);
        for (int i = 0; i < 12; i++) Inv(spring, "Tick", 1f);
        Check(Stacks(spring) == 10, "Spring Bud: +1 je Sekunde bis 10 (" + Stacks(spring) + ")");
        Inv(spring, "Tick", 0.5f);
        Inv(spring, "OnHit");
        Check(Stacks(spring) == 0, "Spring Bud: Treffer -> 0 (" + Stacks(spring) + ")");
        Inv(spring, "Tick", 0.6f);
        Check(Stacks(spring) == 0, "Spring Bud: angefangene Sekunde vor dem Treffer zaehlt nicht (" + Stacks(spring) + ")");
        Inv(spring, "Tick", 0.4f);
        Check(Stacks(spring) == 1, "Spring Bud: nach 1 s wieder 1 (" + Stacks(spring) + ")");

        // Entwurf: Stapel bis 5; wirst du getroffen, sofort voll; -1 je Sekunde
        object wounded = NewOur("SproutStacks", 5, false);
        Inv(wounded, "OnHit");
        Check(Stacks(wounded) == 5, "Wounded Bud: Treffer -> voll (5) (" + Stacks(wounded) + ")");
        Inv(wounded, "Tick", 1f);
        Check(Stacks(wounded) == 4, "Wounded Bud: -1 je Sekunde (" + Stacks(wounded) + ")");
        Inv(wounded, "OnHit");
        Inv(wounded, "OnHit");
        Check(Stacks(wounded) == 5, "Wounded Bud: weitere Treffer fuellen nur auf, hoechstens 5 (" + Stacks(wounded) + ")");
        Inv(wounded, "Tick", 15f);
        Check(Stacks(wounded) == 0, "Wounded Bud: nie unter 0 (" + Stacks(wounded) + ")");
        Inv(wounded, "Tick", 2.5f);
        Inv(wounded, "OnHit");
        Check(Stacks(wounded) == 5, "Wounded Bud: aus 0 ein Treffer -> sofort 5 (" + Stacks(wounded) + ")");

        float per = (float)Call(Our("SproutStacks"), "RegenShare", 4);
        Check(Math.Abs(per - 0.02f) < 1e-6, "4 Sprossen: 2 % des max. Lebens je Sekunde (" + per + ")");
    }

    static void T_DraugrLedger()
    {
        EnsureRegistered();
        object l = NewOur("DraugrLedger", 2f);
        Inv(l, "Reserve", 100f, 0f, 1000f);
        Check(Math.Abs((float)Get(l, "Reserved") - 100f) < 1e-4, "100 Schaden reserviert");
        Check((float)Inv(l, "Due", 1.9f) == 0f, "vor 2 s nichts faellig");
        Inv(l, "Reserve", 10f, 1.5f, 1000f);
        Check((float)Inv(l, "Due", 3.4f) == 0f, "neuer Treffer verlaengert die Frist");
        float due = (float)Inv(l, "Due", 3.5f);
        Check(Math.Abs(due - 110f) < 1e-4 && (float)Get(l, "Reserved") == 0f, "2 s ohne Lebensschaden: 110 faellig (" + due + ")");
        Check((float)Inv(l, "Due", 9f) == 0f, "danach nichts mehr faellig");
        Inv(l, "Reserve", 0f, 10f, 1000f);
        Inv(l, "Reserve", -5f, 10f, 1000f);
        Check((float)Get(l, "Reserved") == 0f, "0 und negative Betraege werden ignoriert");
    }

    static void T_OnKillShares()
    {
        EnsureRegistered();
        float[] off = (float[])Call(Our("KillShares"), "Of", "sfu.kill-blood-offering", 2f);
        Check(Near(off[0], -0.01f) && Near(off[1], -0.01f) && Near(off[2], 0.02f),
              "Blood Offering: Leben -1 %, Rune Shield -1 %, Eitr +2 % (" + string.Join(",", Array.ConvertAll(off, x => x.ToString())) + ")");
        float[] tithe = (float[])Call(Our("KillShares"), "Of", "sfu.kill-blood-tithe", 1f);
        Check(Near(tithe[0], 0.01f) && Near(tithe[1], 0.01f) && tithe[2] == 0f,
              "Blood Tithe: Leben +1 %, Rune Shield +1 % (" + string.Join(",", Array.ConvertAll(tithe, x => x.ToString())) + ")");
        float[] none = (float[])Call(Our("KillShares"), "Of", "sfu.quench-str", 1f);
        Check(none == null, "andere Zeilen: keine Kill-Anteile");
    }

    static void T_ScarredHide()
    {
        EnsureRegistered();
        float yes = (float)Call(Our("ScarredHide"), "Recover", 80f, 25f, true);
        float no = (float)Call(Our("ScarredHide"), "Recover", 80f, 25f, false);
        float zero = (float)Call(Our("ScarredHide"), "Recover", -10f, 25f, true);
        Check(Near(yes, 20f) && no == 0f && zero == 0f, "25 % von 80 = 20 Leben, nur bei Taumel-Treffern (" + yes + "/" + no + "/" + zero + ")");
    }

    static void T_EventValues()
    {
        EnsureRegistered();
        var rolls = new List<KeyValuePair<string, float>> {
            new KeyValuePair<string, float>("sfu.kill-blood-tithe", 1f), new KeyValuePair<string, float>("sfu.kill-blood-tithe", 1f),
            new KeyValuePair<string, float>("sfu.fragile-sprout", 10f), new KeyValuePair<string, float>("sfu.quench-str", 2f) };
        IDictionary sums = (IDictionary)Call(Our("JewelEvents"), "Sum", rolls);
        Check(sums.Count == 2 && Near((float)sums["sfu.kill-blood-tithe"], 2f) && Near((float)sums["sfu.fragile-sprout"], 10f),
              "Werte je E-Zeile ueber alle gesockelten Juwelen summiert, andere Wege nicht (" + sums.Count + ")");
    }

    static void T_VolvasBane()
    {
        EnsureRegistered();
        Call(Our("SpecialE"), "BindAll");
        object st = NewStatSet();
        ApplyAffix("sfu.curse-kill-immunity", 4f, NewCtx(st));
        int found = 0;
        foreach (object m in (IEnumerable)PT("StatSet").GetProperty("Rules", I).GetValue(st, null))
        {
            Type mt = m.GetType();
            Array gates = (Array)mt.GetField("Gates").GetValue(m);
            if (gates == null || gates.Length != 1) continue;
            object g = gates.GetValue(0);
            Type gt = g.GetType();
            string after = gt.GetField("After").GetValue(g).ToString();
            float window = (float)gt.GetField("Threshold").GetValue(g);
            string over = gt.GetField("Over").GetValue(g).ToString();
            string key = mt.GetField("Key").GetValue(m).ToString();
            float v = (float)mt.GetField("Value").GetValue(m);
            if (key == "AilmentResistPct" && Near(v, 1f) && after == "Kill" && Near(window, 4f) && over == "VsCursed") found++;
        }
        Check(found == 1, "Regel: +100 % Resistenz gegen Elementar-Zustaende fuer 4 s nach Kill eines verfluchten Gegners (" + found + ")");
        object a = Call(Our("SpecialAffixes"), "Find", "sfu.curse-kill-immunity");
        Check(((string)Get(a, "Text")).Contains("Ailment"), "Text nennt Elementar-Zustaende statt Fluch-Immunitaet");
    }

    static void T_EAffixesBound()
    {
        EnsureRegistered();
        Call(Our("SpecialE"), "BindAll");
        int bad = 0;
        foreach (object a in (IEnumerable)Our("SpecialAffixes").GetField("All", S).GetValue(null))
        {
            if (Get(a, "Route").ToString() != "E") continue;
            string id = (string)Get(a, "Id");
            bool known = (bool)Call(Our("JewelEvents"), "Handles", id);
            if (!known) { bad++; Fail("E-Zeile ohne Behandlung: " + id); }
        }
        Check(bad == 0, "alle E-Zeilen haben eine Behandlung");
    }
}
