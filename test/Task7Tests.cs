// Task 7: Auren - Heimdall's Eye (Zeilen nur, solange die Aura wirkt) und Bifrost Gleam (Weg N, alle Auren).
// Ob eine Aura wirkt, kommt im Spiel aus PoVs GemAuras.Has (eigene Aura) und GemAuras.held (Buff auf dir). Im Test ersetzt
// Auras.HasOverride GemAuras.Has und Auras.HeldOverride den Blick in held (GemAuras ist offline nicht ladbar).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

static partial class UniqueJewelsTest
{
    static readonly HashSet<string> activeAuras = new HashSet<string>();

    // GemAuras laesst sich offline nicht laden (Default-Interface-Methoden in Valheim-Typen), also auch nicht patchen:
    // Auras.HasOverride steht fuer GemAuras.Has, Auras.HeldOverride fuer den Blick in GemAuras.held.
    static void EnsureAuraStub()
    {
        EnsureRegistered();
        Call(Our("SpecialAura"), "BindAll");
        Our("Auras").GetField("HasOverride", S).SetValue(null, (Func<string, bool>)(id => activeAuras.Contains(id)));
        Our("Auras").GetField("HeldOverride", S).SetValue(null, (Func<string, bool>)(id => false));
    }

    static readonly string[] AuraGemIds = { "rune-aura", "poison-aura", "renewal-aura", "endurance-aura", "activate-aura",
                                            "activate-air-aura", "effect-retort", "effect-rain", "aura-curses" };

    static List<string> EyeIds()
    {
        List<string> ids = new List<string>();
        foreach (object a in (IEnumerable)Our("SpecialAffixes").GetField("All", S).GetValue(null))
        {
            string id = (string)Get(a, "Id");
            if (id.StartsWith("sfu.eye-")) ids.Add(id);
        }
        return ids;
    }

    static void T_AuraIdsKnown()
    {
        EnsureAuraStub();
        string[] ids = (string[])Our("Auras").GetField("Ids", S).GetValue(null);
        Check(ids.Length == 9 && new HashSet<string>(ids).SetEquals(AuraGemIds), "9 PoV-Aura-Gems (" + string.Join(",", ids) + ")");
        MethodInfo find = pov.GetType("PassiveTree.Gems.GemCatalog", true).GetMethod("Find", S, null, new[] { typeof(string) }, null);
        try
        {
            int known = 0;
            foreach (string id in ids) if (find.Invoke(null, new object[] { id }) != null) known++;
            Check(known == 9, "GemCatalog kennt alle 9 (" + known + ")");
        }
        catch (Exception e) { Skip("GemCatalog.Find", "offline nicht lauffaehig (" + Inner(e) + "); Ids stehen als Literale im PoV-Code (Cecil)"); }
    }

    static void T_EyeTexts()
    {
        EnsureAuraStub();
        List<string> ids = EyeIds();
        Check(ids.Count == 27, "27 Eye-Zeilen, 3 je Aura (" + ids.Count + ")");
        int bad = 0;
        foreach (string id in ids)
        {
            object a = Call(Our("SpecialAffixes"), "Find", id);
            string text = (string)Get(a, "Text");
            if (text.StartsWith("Eye of") || !text.Contains("{0}") || !text.Contains("while affected by ")) { bad++; Fail("Text " + id + ": " + text); }
            if (Get(a, "Apply") == null) { bad++; Fail("ohne Wirkung: " + id); }
        }
        Check(bad == 0, "alle Eye-Zeilen mit echtem Text und Wirkung");
    }

    static void T_EyeAllApply()
    {
        EnsureAuraStub();
        activeAuras.Clear();
        foreach (string g in AuraGemIds) activeAuras.Add(g);
        int bad = 0;
        foreach (string id in EyeIds())
        {
            object st = NewStatSet();
            try { ApplyAffix(id, 10f, NewCtx(st)); }
            catch (Exception e) { bad++; Fail(id + ": " + Inner(e)); continue; }
            // StatSet.Mentions sieht Werte, Regeln und Inc-Anteile (z. B. CritChance Inc, das Sum nicht zeigt)
            bool any = RulesOf(st).Count > 0;
            MethodInfo mentions = PT("StatSet").GetMethod("Mentions", new[] { PT("Stat") });
            foreach (object s in Enum.GetValues(PT("Stat"))) { if (any) break; if ((bool)mentions.Invoke(st, new[] { s })) any = true; }
            if (!any) { bad++; Fail(id + ": kein Wert bei aktiver Aura"); }
        }
        activeAuras.Clear();
        Check(bad == 0, "alle 27 Eye-Zeilen wirken bei aktiver Aura (Stats in dieser PoV-Version vorhanden)");
        object empty = NewStatSet();
        int mentioned = 0;
        MethodInfo m0 = PT("StatSet").GetMethod("Mentions", new[] { PT("Stat") });
        foreach (object s in Enum.GetValues(PT("Stat"))) if ((bool)m0.Invoke(empty, new[] { s })) mentioned++;
        Check(mentioned == 0, "Gegenprobe: leeres StatSet erwaehnt keinen Stat (" + mentioned + ")");
    }

    static void T_EyeInactive()
    {
        EnsureAuraStub();
        activeAuras.Clear();
        object st = NewStatSet();
        object ctx = NewCtx(st);
        foreach (string id in EyeIds()) ApplyAffix(id, 20f, ctx);
        Check(RulesOf(st).Count == 0 && SumOf(st, "HealthRegenPct") == 0f && SumOf(st, "BlockPowerPct") == 0f,
              "keine Aura aktiv: keine Eye-Werte (" + string.Join(" ", RulesOf(st).ToArray()) + ")");
        object def = Call(Our("JewelDefs"), "Find", "SF_UniqueJewel_HeimdallsEye");
        string json = (string)Get(def, "LinesJson");
        Check(json.Contains("\"MaxHealthPct\"") && json.Contains("\"MaxEitrPct\"") && json.Contains("\"ShieldPct\""),
              "Leben, Eitr und Rune Shield als feste Zeilen");
    }

    static void T_EyeActive()
    {
        EnsureAuraStub();
        activeAuras.Clear();
        activeAuras.Add("renewal-aura");
        object st = NewStatSet();
        object ctx = NewCtx(st);
        ApplyAffix("sfu.eye-hearth-1", 25f, ctx);
        ApplyAffix("sfu.eye-plague-1", 20f, ctx);
        float regen = SumOf(st, "HealthRegenPct");
        Check(Math.Abs(regen - 0.25f) < 1e-4, "Warm Hearth aktiv: +25 % Lebensregeneration (" + regen + ")");
        Check(RulesOf(st).Count == 0, "Plague Breath nicht aktiv: keine Gift-Regel (" + string.Join(" ", RulesOf(st).ToArray()) + ")");
        activeAuras.Add("poison-aura");
        st = NewStatSet();
        ApplyAffix("sfu.eye-plague-1", 20f, NewCtx(st));
        Check(RulesOf(st).Count == 1 && RulesOf(st)[0].StartsWith("DamagePct=0.2"), "Plague Breath aktiv: +20 % Giftschaden (" +
              string.Join(" ", RulesOf(st).ToArray()) + ")");
        activeAuras.Clear();
    }

    static void T_EyeHeldCounts()
    {
        EnsureAuraStub();
        activeAuras.Clear();
        Our("Auras").GetField("HeldOverride", S).SetValue(null, (Func<string, bool>)(id => id == "endurance-aura"));
        object st = NewStatSet();
        ApplyAffix("sfu.eye-steadfast-1", 12f, NewCtx(st));
        Check(Math.Abs(SumOf(st, "BlockPowerPct") - 0.12f) < 1e-4, "Aura eines Verbuendeten (held) zaehlt (" + SumOf(st, "BlockPowerPct") + ")");
        Our("Auras").GetField("HeldOverride", S).SetValue(null, (Func<string, bool>)(id => false));
    }

    static void T_EyeLiveWatch()
    {
        EnsureAuraStub();
        activeAuras.Clear();
        IList parts = (IList)Our("Effects").GetField("LiveParts", S).GetValue(null);
        Func<string> sig = () =>
        {
            string s = "";
            foreach (Delegate p in parts) { object r = p.DynamicInvoke("sfu.eye-crown-2"); if (r != null) s += r; }
            return s;
        };
        string off = sig();
        activeAuras.Add("activate-air-aura");
        string on = sig();
        activeAuras.Clear();
        Check(off.Length > 0 && off != on, "LiveWatch sieht den Aura-Wechsel (" + off + " -> " + on + ")");
        string other = "";
        foreach (Delegate p in parts) { object r = p.DynamicInvoke("sfu.quench-str"); if (r != null) other += r; }
        Check(other.Length == 0, "fremde Zeilen ohne Aura-Teil");
    }

    static void T_EyeRollsDistinct()
    {
        EnsureAuraStub();
        object def = Call(Our("JewelDefs"), "Find", "SF_UniqueJewel_HeimdallsEye");
        string json = (string)Get(def, "LinesJson");
        Match m = Regex.Match(json, "\\{\"oneOf\":\\[(.*)\\],\"count\":(\\d+),\"distinct\":true,\"lateLevel\":(\\d+),\"lateCount\":(\\d+)\\}");
        Check(m.Success, "oneOf mit distinct, count und lateCount");
        if (!m.Success) return;
        MatchCollection ids = Regex.Matches(m.Groups[1].Value, "\"affix\":\"(sfu\\.eye-[a-z]+-\\d)\"");
        HashSet<string> set = new HashSet<string>();
        foreach (Match i in ids) set.Add(i.Groups[1].Value);
        Check(ids.Count == 27 && set.Count == 27, "27 verschiedene Eye-Zeilen im Pool (" + ids.Count + "/" + set.Count + ")");
        Check(m.Groups[2].Value == "2" && m.Groups[4].Value == "3", "2 Zeilen, ab Stufe " + m.Groups[3].Value + " 3 Zeilen");
        try { UnityEngine.Random.Range(0, 2); }
        catch (Exception e)
        {
            Skip("EyeRollsDistinct (200 Wuerfe)", "PoVs Wurf nutzt UnityEngine.Random, offline nicht lauffaehig (" + Inner(e) + "); im Spiel-Selbsttest");
            return;
        }
        IDictionary defs = UniqueDefs();
        MethodInfo roll = pov.GetType("PassiveTree.Loot.UniqueItems", true).GetMethod("Roll", S);
        int dup = 0;
        for (int n = 0; n < 200; n++)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (object r in (IList)roll.Invoke(null, new object[] { defs[(string)Get(def, "Id")], 100 }))
                if (!seen.Add((string)r.GetType().GetField("Id", I).GetValue(r))) dup++;
        }
        Check(dup == 0, "200 Wuerfe ohne doppelte Zeile (" + dup + ")");
    }

    static void T_BifrostGleam()
    {
        EnsureAuraStub();
        object def = Call(Our("JewelDefs"), "Find", "SF_UniqueJewel_BifrostGleam");
        string json = (string)Get(def, "LinesJson");
        Check(json.Contains("\"AuraEffectPct\"") && !json.Contains("\"sfu."),
              "Bifrost Gleam: nur AuraEffectPct fuer alle Auren (PoV kennt keine Aura-Subjects; Abweichung in der Doku)");
    }
}
