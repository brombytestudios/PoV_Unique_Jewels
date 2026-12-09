// Wuerfe offline (06.12.2026). Befund aus dem ersten Lauf im Spiel: der Selbsttest meldete fuer Heimdall's Eye
// "200 Wuerfe ohne doppelte Zeile (400)" und "2 Aura-Zeilen, ab Stufe 150 3 (200 falsch)".
// PoVs UniqueItems.Roll und RollLine laufen hier unveraendert bis auf den Zufall: ein Transpiler (nur in diesem Testprozess)
// lenkt UnityEngine.Random.Range auf System.Random um und ersetzt die generische Hilfsmethode Weighted<T> (gewichtete
// Auswahl) durch eine gleich arbeitende Fassung des Tests. Damit ist offline pruefbar, was PoV aus "oneOf", "count",
// "distinct", "lateLevel" und "lateCount" wirklich wuerfelt und ob es den Wurf danach fuer veraltet haelt (Stale).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static partial class UniqueJewelsTest
{
    static bool rollsReady;
    static int rollSwaps;
    static readonly System.Random rollRng = new System.Random(20261206);

    public static float RngRange(float a, float b) { return a + (float)rollRng.NextDouble() * (b - a); }

    public static int RngRangeInt(int a, int b) { return b > a ? rollRng.Next(a, b) : a; }

    // 08.12.2026 (PoV 7.4.0): RollLine ruft zusaetzlich UnityEngine.Random.value.
    public static float RngValue() { return (float)rollRng.NextDouble(); }

    // Wie PoVs UniqueItems.Weighted<T> (IL gelesen, 7.0.2 und 7.2.1 gleich): Summe der Gewichte (je mindestens 0), Zufall in
    // 0..Summe, der erste Eintrag, bei dem der Rest unter 0 faellt, sonst der letzte; bei Summe 0 der erste.
    // 08.12.2026: seit PoV 7.4.0 hat Weighted<T> einen dritten Parameter (System.Random rng; null = UnityEngine.Random).
    // Die beiden Ersetzungen unten nehmen ihn vor dem Aufruf vom Stapel; der Zufall kommt weiter aus rollRng.
    public static object RngWeighted(IList list, Delegate weight)
    {
        float total = 0f;
        foreach (object o in list) total += Math.Max(0f, (float)weight.DynamicInvoke(o));
        if (total <= 0f) return list.Count > 0 ? list[0] : null;
        float r = RngRange(0f, total);
        foreach (object o in list)
        {
            r -= Math.Max(0f, (float)weight.DynamicInvoke(o));
            if (r < 0f) return o;
        }
        return list[list.Count - 1];
    }

    // PoVs RollLine ruft UnityEngine.Random.Range direkt; unter .NET Framework laesst sich die Methode deshalb weder
    // ausfuehren noch per Harmony patchen (schon das Kompilieren wirft). Hier eine Kopie ihres IL (MonoMod), in der nur
    // der Zufall und Weighted<T> ersetzt sind.
    static MethodInfo CopyWithTestRandom(MethodBase original)
    {
        MethodInfo rf = typeof(UniqueJewelsTest).GetMethod("RngRange", S);
        MethodInfo ri = typeof(UniqueJewelsTest).GetMethod("RngRangeInt", S);
        MethodInfo rw = typeof(UniqueJewelsTest).GetMethod("RngWeighted", S);
        using (MonoMod.Utils.DynamicMethodDefinition dmd = new MonoMod.Utils.DynamicMethodDefinition(original))
        {
            Mono.Cecil.Cil.ILProcessor il = dmd.GetILProcessor();
            Mono.Cecil.ModuleDefinition module = dmd.Definition.Module;
            foreach (Mono.Cecil.Cil.Instruction ins in new List<Mono.Cecil.Cil.Instruction>(dmd.Definition.Body.Instructions))
            {
                Mono.Cecil.MethodReference mr = ins.Operand as Mono.Cecil.MethodReference;
                if (mr == null) continue;
                if (mr.DeclaringType.FullName == "UnityEngine.Random" && mr.Name == "Range")
                {
                    ins.Operand = module.ImportReference(mr.ReturnType.FullName == "System.Int32" ? ri : rf);
                    rollSwaps++;
                }
                else if (mr.DeclaringType.FullName == "UnityEngine.Random" && mr.Name == "get_value")
                {
                    ins.Operand = module.ImportReference(typeof(UniqueJewelsTest).GetMethod("RngValue", S));   // ab PoV 7.4.0
                    rollSwaps++;
                }
                else if (mr.Name == "Weighted" && mr is Mono.Cecil.GenericInstanceMethod)
                {
                    Mono.Cecil.TypeReference t = ((Mono.Cecil.GenericInstanceMethod)mr).GenericArguments[0];
                    Mono.Cecil.Cil.Instruction call = ins;
                    if (mr.Parameters.Count == 3)
                    {
                        // ab PoV 7.4.0: rng vom Stapel. Die alte Anweisung wird zum Pop (Spruenge auf sie bleiben richtig),
                        // der Aufruf der Testfassung folgt als neue Anweisung.
                        call = il.Create(Mono.Cecil.Cil.OpCodes.Call, module.ImportReference(rw));
                        ins.OpCode = Mono.Cecil.Cil.OpCodes.Pop;
                        ins.Operand = null;
                        il.InsertAfter(ins, call);
                    }
                    else
                    {
                        ins.OpCode = Mono.Cecil.Cil.OpCodes.Call;
                        ins.Operand = module.ImportReference(rw);
                    }
                    il.InsertAfter(call, il.Create(Mono.Cecil.Cil.OpCodes.Castclass, t));
                    rollSwaps++;
                }
            }
            return dmd.Generate();
        }
    }

    static MethodInfo rollLineCopy;

    // steht im Test fuer PoVs UniqueItems.RollLine(Line, List<Rolled>, int)
    public static bool RollLineOffline(object line, object rolled, int level)
    {
        return (bool)rollLineCopy.Invoke(null, new object[] { line, rolled, level });
    }

    // PoVs Roll selbst bleibt (per Harmony gepatcht wie im Spiel, damit auch der Postfix der Mod daran haengt); nur seine
    // Aufrufe von Weighted<Line> und RollLine gehen an die Fassungen oben.
    static IEnumerable<CodeInstruction> RollTranspiler(IEnumerable<CodeInstruction> ins)
    {
        MethodInfo rw = typeof(UniqueJewelsTest).GetMethod("RngWeighted", S);
        MethodInfo rl = typeof(UniqueJewelsTest).GetMethod("RollLineOffline", S);
        foreach (CodeInstruction c in ins)
        {
            MethodInfo m = c.operand as MethodInfo;
            if (m != null && m.Name == "Weighted" && m.IsGenericMethod)
            {
                Type t = m.GetGenericArguments()[0];
                if (m.GetParameters().Length == 3)
                {
                    // ab PoV 7.4.0: rng vom Stapel; Sprungmarken des Aufrufs wandern auf das Pop.
                    CodeInstruction pop = new CodeInstruction(OpCodes.Pop);
                    pop.labels.AddRange(c.labels);
                    c.labels.Clear();
                    yield return pop;
                }
                c.opcode = OpCodes.Call;
                c.operand = rw;
                rollSwaps++;
                yield return c;
                yield return new CodeInstruction(OpCodes.Castclass, t);
                continue;
            }
            if (m != null && m.Name == "RollLine")
            {
                c.operand = rl;
                rollSwaps++;
            }
            yield return c;
        }
    }

    static Type UItems() { return pov.GetType("PassiveTree.Loot.UniqueItems", true); }

    // PoVs Wuerfler offline lauffaehig machen; ab Mod 1.0.1 dazu den Roll-Postfix der Mod (OneOfRolls) setzen.
    static void EnsureOfflineRolls()
    {
        if (rollsReady) return;
        EnsureLines();
        rollLineCopy = CopyWithTestRandom(UItems().GetMethod("RollLine", S));
        testHarmony.Patch(UItems().GetMethod("Roll", S), null, null,
                          new HarmonyMethod(typeof(UniqueJewelsTest).GetMethod("RollTranspiler", S)));
        Type oo = our.GetType("Senfdeckel.PoVUniqueJewels.OneOfRolls", false);
        if (oo != null)
        {
            oo.GetField("RangeOverride", S).SetValue(null, (Func<float, float, float>)RngRange);
            oo.GetField("RollLineOverride", S).SetValue(null, (Func<object, IList, int, bool>)RollLineOffline);
            Call(oo, "Patch", testHarmony);
        }
        rollsReady = true;
    }

    static IList RollOffline(object def, int level)
    {
        MethodInfo roll = UItems().GetMethod("Roll", S);
        return (IList)roll.Invoke(null, new object[] { def, level });
    }

    public static object FindDefOffline(string id) { return UniqueDefs()[id]; }

    static string RId(object r) { return (string)r.GetType().GetField("Id", I).GetValue(r); }
    static string RRef(object r) { return (string)r.GetType().GetField("Ref", I).GetValue(r); }
    static float RValue(object r) { return (float)r.GetType().GetField("Value", I).GetValue(r); }

    static bool StaleOffline(object def, IList rolled)
    {
        return (bool)UItems().GetMethod("Stale", S).Invoke(null, new object[] { def, rolled });
    }

    // Der Schritt "Heimdall's Eye" des Spiel-Selbsttests (SelfTest.EyeRolls) selbst, mit PoVs Wuerfler.
    static void T_SelfTestEyeRolls()
    {
        EnsureOfflineRolls();
        Check(rollSwaps >= 7, "PoVs Roll/RollLine auf den Test-Zufall umgelenkt (" + rollSwaps + " Stellen)");
        Type st = Our("SelfTest");
        // Im Spiel holt der Selbsttest die Definition ueber UniqueItems.Find; das ruft LootCatalog.Ensure und ist offline nicht
        // ladbar. Hier dieselbe Definition direkt aus UniqueItems.defs.
        st.GetField("mFind", S).SetValue(null, typeof(UniqueJewelsTest).GetMethod("FindDefOffline", S));
        st.GetField("mRoll", S).SetValue(null, UItems().GetMethod("Roll", S));
        st.GetField("ok", S).SetValue(null, 0);
        st.GetField("failed", S).SetValue(null, 0);
        IList report = (IList)st.GetField("report", S).GetValue(null);
        report.Clear();
        st.GetMethod("EyeRolls", S).Invoke(null, null);
        int ok = (int)st.GetField("ok", S).GetValue(null), failed = (int)st.GetField("failed", S).GetValue(null);
        List<string> lines = new List<string>();
        foreach (object r in report) lines.Add((string)r);
        report.Clear();
        Check(failed == 0 && ok >= 2, "Spiel-Selbsttest, Schritt Heimdall's Eye: " + ok + " ok, " + failed + " fehlgeschlagen" +
              (lines.Count > 0 ? " - " + string.Join(" | ", lines.ToArray()) : ""));
    }

    // Was PoV fuer Heimdall's Eye wuerfelt: drei feste Zeilen und 2 (ab Stufe 150: 3) verschiedene Aura-Zeilen.
    static void T_EyeRollCounts()
    {
        EnsureOfflineRolls();
        EnsureAuraStub();
        object def = UniqueDefs()["SF_UniqueJewel_HeimdallsEye"];
        MethodInfo tryRange = UItems().GetMethod("TryRange", S);
        int[] levels = { 1, 100, 149, 150, 200 };
        int rolls = 0, wrong = 0, dupEye = 0, fixedBad = 0, stale = 0, rangeBad = 0;
        SortedDictionary<string, int> seenCounts = new SortedDictionary<string, int>();
        HashSet<string> seenIds = new HashSet<string>();
        foreach (int level in levels)
            for (int n = 0; n < 120; n++)
            {
                rolls++;
                IList rolled = RollOffline(def, level);
                HashSet<string> eyes = new HashSet<string>(), fixedRefs = new HashSet<string>();
                int eyeCount = 0, fixedCount = 0;
                foreach (object r in rolled)
                {
                    string id = RId(r);
                    if (id == "unique.stat") { fixedCount++; fixedRefs.Add(RRef(r)); continue; }
                    if (!id.StartsWith("sfu.eye-")) { fixedBad++; continue; }
                    eyeCount++;
                    if (!eyes.Add(id)) dupEye++;
                    seenIds.Add(id);
                    object line = Call(Our("Auras"), "Find", id);
                    float lo = (float)Get(line, "Min"), hi = (float)Get(line, "Max"), v = RValue(r);
                    object[] args = { def, r, 0f, 0f };
                    bool known = (bool)tryRange.Invoke(null, args);
                    if (!known || (float)args[2] != lo || (float)args[3] != hi || v < lo || v > hi || v != (float)Math.Floor(v)) rangeBad++;
                }
                string key = "Stufe " + (level >= 150 ? ">=150" : "<150") + ": " + eyeCount;
                int c; seenCounts.TryGetValue(key, out c); seenCounts[key] = c + 1;
                if (eyeCount != (level >= 150 ? 3 : 2)) wrong++;
                if (fixedCount != 3 || fixedRefs.Count != 3) fixedBad++;
                if (StaleOffline(def, rolled)) stale++;
            }
        List<string> hist = new List<string>();
        foreach (KeyValuePair<string, int> kv in seenCounts) hist.Add(kv.Key + " Aura-Zeilen x" + kv.Value);
        Check(wrong == 0, "Heimdall's Eye: 2 Aura-Zeilen, ab Stufe 150 3 (" + wrong + " von " + rolls + " Wuerfen falsch; " +
              string.Join(", ", hist.ToArray()) + ")");
        Check(dupEye == 0, "keine Aura-Zeile doppelt in einem Wurf (" + dupEye + ")");
        Check(fixedBad == 0, "Leben, Eitr und Rune Shield je einmal: drei unique.stat-Zeilen mit verschiedenem Ref (" + fixedBad + " falsch)");
        Check(rangeBad == 0, "Aura-Werte ganzzahlig im Bereich der Zeile, PoV findet die Zeile (TryRange) (" + rangeBad + " falsch)");
        Check(stale == 0, "PoV haelt keinen Wurf fuer veraltet (UniqueItems.Stale) (" + stale + ")");
        Check(seenIds.Count == 27, "alle 27 Aura-Zeilen kommen in " + rolls + " Wuerfen vor (" + seenIds.Count + ")");
        // Gegenprobe: Stale schlaegt an, wenn mehr Zeilen da sind, als die Definition hoechstens gibt.
        IList big = RollOffline(def, 200);
        object extra = big[0];
        while (big.Count < 7) big.Add(extra);
        Check(StaleOffline(def, big), "Gegenprobe: ein Wurf mit 7 Zeilen gilt bei PoV als veraltet");
        // Gegenprobe zu "lateCount" an den Alternativen (JewelDefs.OneOf): ohne es haelt PoV 5 oder 6 Zeilen fuer veraltet.
        Type tLine = pov.GetType("PassiveTree.Loot.UniqueItems+Line", true);
        FieldInfo fOneOf = tLine.GetField("OneOf", I), fLate = tLine.GetField("LateCount", I);
        IList alts = null;
        foreach (object line in (IList)def.GetType().GetField("Lines", I).GetValue(def))
            if (((IList)fOneOf.GetValue(line)).Count > 0) alts = (IList)fOneOf.GetValue(line);
        Check(alts != null && alts.Count == 27, "Definition bei PoV: eine oneOf-Zeile mit 27 Alternativen");
        if (alts == null) return;
        IList five = RollOffline(def, 100), six = RollOffline(def, 200);
        List<int> keep = new List<int>();
        foreach (object a in alts) { keep.Add((int)fLate.GetValue(a)); fLate.SetValue(a, 0); }
        bool staleWithout;
        try { staleWithout = StaleOffline(def, five) && StaleOffline(def, six); }
        finally { for (int i = 0; i < alts.Count; i++) fLate.SetValue(alts[i], keep[i]); }
        Check(staleWithout && !StaleOffline(def, five) && !StaleOffline(def, six),
              "Gegenprobe: ohne lateCount an den Alternativen waeren 5 und 6 Zeilen bei PoV veraltet, mit ihm nicht");
    }

    // Fehlt PoVs RollLine o. ae., faellt nur die Gruppe "auswahl" aus (Heimdall's Eye dann mit einer Aura-Zeile wie bei PoV).
    static void T_RefsGroupAuswahl()
    {
        Type pr = Our("PovRefs");
        HashSet<string> pretend = (HashSet<string>)pr.GetField("Pretend", S).GetValue(null);
        pretend.Add("UniqueItems.RollLine(3)");
        try
        {
            List<string> missing = new List<string>();
            bool core = (bool)Call(pr, "Resolve", missing);
            Check(core && (bool)Call(pr, "Has", "werte") && (bool)Call(pr, "Has", "radius") && !(bool)Call(pr, "Has", "auswahl"),
                  "nur Gruppe auswahl faellt aus (" + string.Join(", ", missing.ToArray()) + ")");
        }
        finally
        {
            pretend.Clear();
            Call(pr, "Resolve", new List<string>());
        }
        Check((bool)Call(pr, "Has", "auswahl"), "danach wieder alles aufgeloest");
    }

    // Der Postfix fasst nur eigene Juwelen an: PoVs eigenes Juwel mit oneOf bleibt bei seiner einen Zeile.
    static void T_PovOneOfUntouched()
    {
        EnsureOfflineRolls();
        object def = UniqueDefs()["PT_Jewel_HeartOfElderRunes"];
        if (def == null) { Skip("PovOneOfUntouched", "PT_Jewel_HeartOfElderRunes gibt es in dieser PoV-Version nicht"); return; }
        int bad = 0;
        for (int n = 0; n < 100; n++)
        {
            IList rolled = RollOffline(def, n % 2 == 0 ? 100 : 200);
            if (rolled == null || rolled.Count != 1 || StaleOffline(def, rolled)) bad++;
        }
        Check(bad == 0, "PT_Jewel_HeartOfElderRunes: 100 Wuerfe mit genau einer Zeile (" + bad + " falsch)");
    }

    // Divine Orb (UniqueItems.RerollValues): wuerfelt nur die Werte neu, die Aura-Zeilen bleiben dieselben.
    static void T_EyeRerollKeepsLines()
    {
        EnsureOfflineRolls();
        object def = UniqueDefs()["SF_UniqueJewel_HeimdallsEye"];
        MethodInfo reroll = null;
        foreach (MethodInfo m in UItems().GetMethods(S)) if (m.Name == "RerollValues") reroll = m;
        int bad = 0, changed = 0;
        foreach (int level in new[] { 100, 200 })
            for (int n = 0; n < 50; n++)
            {
                IList rolled = RollOffline(def, level);
                List<string> before = new List<string>();
                foreach (object r in rolled) before.Add(RId(r) + "|" + RRef(r));
                before.Sort(StringComparer.Ordinal);
                if ((bool)reroll.Invoke(null, new object[] { def, rolled, new System.Random(n + level), level })) changed++;
                List<string> after = new List<string>();
                foreach (object r in rolled) after.Add(RId(r) + "|" + RRef(r));
                after.Sort(StringComparer.Ordinal);
                if (string.Join(";", before.ToArray()) != string.Join(";", after.ToArray())) bad++;
                if (after.Count != (level >= 150 ? 6 : 5)) bad++;
            }
        Check(bad == 0, "Werte neu wuerfeln laesst die 5 bzw. 6 Zeilen von Heimdall's Eye stehen (" + bad + " falsch)");
        Check(changed > 0, "RerollValues hat Werte neu gewuerfelt (" + changed + " von 100)");
    }

    // Die anderen Juwelen mit Auswahl: Weight of Dread (2 verschiedene aus 3, PoV-eigener Pool) und Skald's Devotion (1 aus 11).
    static void T_PoolRollsDistinct()
    {
        EnsureOfflineRolls();
        object dread = UniqueDefs()["SF_UniqueJewel_WeightofDread"];
        object skald = UniqueDefs()["SF_UniqueJewel_SkaldsDevotion"];
        Check(dread != null && skald != null, "Weight of Dread und Skald's Devotion eingespeist");
        if (dread == null || skald == null) return;
        int bad = 0;
        HashSet<string> dreadRefs = new HashSet<string>(), skaldRefs = new HashSet<string>();
        for (int n = 0; n < 300; n++)
        {
            IList rolled = RollOffline(dread, n % 2 == 0 ? 100 : 200);
            HashSet<string> refs = new HashSet<string>();
            foreach (object r in rolled) { refs.Add(RRef(r)); dreadRefs.Add(RRef(r)); }
            if (rolled.Count != 3 || refs.Count != 3 || StaleOffline(dread, rolled)) bad++;
            rolled = RollOffline(skald, n % 2 == 0 ? 100 : 200);
            if (rolled.Count != 1 || StaleOffline(skald, rolled)) bad++;
            foreach (object r in rolled) skaldRefs.Add(RRef(r));
        }
        Check(bad == 0, "Weight of Dread: feste Zeile + 2 verschiedene aus dem Pool; Skald's Devotion: 1 Zeile (" + bad + " falsch)");
        Check(dreadRefs.Count == 4 && skaldRefs.Count == 11, "alle Pool-Eintraege kommen vor (Dread " + dreadRefs.Count + "/4, Skald " + skaldRefs.Count + "/11)");
    }
}
