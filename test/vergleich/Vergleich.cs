// Vergleich zweier Staende von PoV Unique Jewels (Weg R und die Helfer, die PoV-Mods schreiben), ohne Spiel.
// Ein Prozess laedt genau EINE PoVUniqueJewels.dll und schreibt fuer feste und zufaellige (fester Startwert) Faelle
//   - jeden Mod, den die Mod an PoVs StatSet.AddAll uebergibt, in der Reihenfolge der Uebergabe, und
//   - den Inhalt des StatSets danach,
// mit allen Kommazahlen als Bitmuster. Zwei Staende rechnen gleich, wenn ihre Dateien Byte fuer Byte gleich sind
// (Run-Vergleich.ps1 vergleicht die SHA256). Modus "bench" misst stattdessen die Zeit je Werte-Rechnung.
// Aufruf: Vergleich.exe "<dirs;...>" <PathOfValheiman.dll> <PoVUniqueJewels.dll> dump|bench <Ausgabedatei> [auto|referenz]
//   referenz: nur ab 1.0.3 - schaltet Fast.Reference ein (Reflection wie 1.0.2, ohne Merker).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

static class Vergleich
{
    const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static string[] dirs;
    static Assembly pov, our;
    static readonly StringBuilder outp = new StringBuilder();
    static readonly List<string> logLines = new List<string>();
    static bool logPush;
    static int pushCount;

    static Type tMod, tStat, tForm, tSubject, tCondition, tNodeSize, tBranch, tNode, tZone, tStatSet, tTree, tModList, tRadius, tCtx;
    static MethodInfo mOver, mWhen, mAddNode, mFind, mBeginPass, mModsIn;
    static ConstructorInfo ctxCtor;
    static FieldInfo fApply, fNodeSize, fNodePos, fNodeBroken, fNodeId;
    static IDictionary treeNodes;
    static object condValue;
    static readonly object progress = new object();   // PoVs Progress laesst sich offline nicht anlegen: Platzhalter + Overrides

    static readonly string[] AttrKey = { "str", "dex", "int" };
    static readonly List<string> AffixIds = new List<string>();
    static readonly Dictionary<string, Delegate> applyOf = new Dictionary<string, Delegate>();
    static readonly Dictionary<string, int> usedCount = new Dictionary<string, int>(), pushesBy = new Dictionary<string, int>();

    static int Main(string[] a)
    {
        try
        {
            dirs = a[0].Split(';');
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string n = new AssemblyName(e.Name).Name + ".dll";
                foreach (string d in dirs)
                {
                    string p = Path.Combine(d, n);
                    if (File.Exists(p)) return Assembly.LoadFrom(p);
                }
                return null;
            };
            pov = Assembly.LoadFrom(a[1]);
            our = Assembly.LoadFrom(a[2]);
            string mode = a[3], outFile = a[4], variant = a.Length > 5 ? a[5] : "auto";
            Setup(variant);
            if (mode == "dump") Dump();
            else if (mode == "bench") Bench();
            else throw new Exception("Modus " + mode);
            File.WriteAllText(outFile, outp.ToString(), new UTF8Encoding(false));
            return 0;
        }
        catch (Exception e)
        {
            Exception x = e;
            while (x.InnerException != null) x = x.InnerException;
            Console.WriteLine("FEHLER " + x.GetType().Name + ": " + x.Message);
            Console.WriteLine(e);
            return 2;
        }
    }

    static Type Our(string n) { return our.GetType("Senfdeckel.PoVUniqueJewels." + n, true); }
    static Type PT(string n) { return pov.GetType("PassiveTree." + n, true); }
    static void Line(string s) { outp.Append(s).Append('\n'); }

    static object Call(Type t, string method, params object[] args)
    {
        MethodInfo m = t.GetMethod(method, S);
        if (m == null) throw new MissingMethodException(t.Name + "." + method);
        return m.Invoke(null, args);
    }

    static string stateLine = "";

    static void Setup(string variant)
    {
        ManualLogSource src = new ManualLogSource("SFU");
        // In die Vergleichsdatei kommen nur Warnungen und Fehler der Mod (sie gehoeren zum Verhalten). Info-Zeilen wie die
        // Meldung "Gebundene Zugriffe: ..." gibt es erst seit 1.0.3; sie stehen nur im Protokoll des Laufs.
        src.LogEvent += (s, e) =>
        {
            if (e.Level == LogLevel.Warning || e.Level == LogLevel.Error || e.Level == LogLevel.Fatal) logLines.Add("[" + e.Level + "] " + e.Data);
            else Console.WriteLine("  Log [" + e.Level + "] " + e.Data);
        };
        Our("PoVUniqueJewelsPlugin").GetField("Log", S).SetValue(null, src);
        Type povPlugin = pov.GetType("PassiveTree.Plugin", false);
        FieldInfo povLog = povPlugin != null ? povPlugin.GetField("Log", S) : null;
        if (povLog != null) povLog.SetValue(null, new ManualLogSource("PoV"));

        List<string> missing = new List<string>();
        Call(Our("PovRefs"), "Resolve", missing);
        Call(Our("Lookups"), "Resolve");
        Call(Our("SpecialR"), "BindAll");

        Type fast = our.GetType("Senfdeckel.PoVUniqueJewels.Fast", false);
        if (variant == "referenz")
        {
            if (fast == null) throw new Exception("Dieser Stand hat keinen Schalter Fast.Reference (vor 1.0.3).");
            fast.GetField("Reference", S).SetValue(null, true);
        }

        tMod = PT("Mod"); tStat = PT("Stat"); tForm = PT("Form"); tSubject = PT("Subject"); tCondition = PT("Condition");
        tNodeSize = PT("NodeSize"); tBranch = PT("Branch"); tNode = PT("Node"); tZone = PT("Jewels+Zone"); tStatSet = PT("StatSet");
        tTree = PT("Tree");
        tModList = typeof(List<>).MakeGenericType(tMod);
        mOver = tMod.GetMethod("Over_", S);
        mWhen = tMod.GetMethod("When", S, null, new[] { tStat, typeof(float), tCondition, typeof(float) }, null);
        foreach (MethodInfo m in tTree.GetMethods(S))
            if (m.Name == "AddNode" && m.GetParameters().Length == 6 && m.GetParameters()[5].ParameterType == tModList) mAddNode = m;
        if (mOver == null || mWhen == null || mAddNode == null) throw new Exception("PoV-Stellen fuer den Testbaum fehlen");
        treeNodes = (IDictionary)tTree.GetField("Nodes", S).GetValue(null);
        fNodeSize = tNode.GetField("Size"); fNodePos = tNode.GetField("Pos"); fNodeBroken = tNode.GetField("Broken"); fNodeId = tNode.GetField("Id");
        Array conds = Enum.GetValues(tCondition);
        condValue = conds.GetValue(conds.Length > 1 ? 1 : 0);

        tRadius = Our("Radius");
        tCtx = Our("EffectContext");
        mBeginPass = tRadius.GetMethod("BeginPass", S);
        mModsIn = tRadius.GetMethod("ModsIn", S);
        ctxCtor = tCtx.GetConstructors(I)[0];
        mFind = Our("SpecialAffixes").GetMethod("Find", S);
        fApply = Our("SpecialAffix").GetField("Apply", I);

        foreach (string k in AttrKey) { AffixIds.Add("sfu.quench-" + k); AffixIds.Add("sfu.ascend-" + k); }
        foreach (string x in AttrKey) foreach (string y in AttrKey) if (x != y) AffixIds.Add("sfu.attr-" + x + "-to-" + y);
        AffixIds.AddRange(new[] { "sfu.shield-to-armour", "sfu.life-to-shield", "sfu.life-to-eitr", "sfu.swap-phys-frost", "sfu.all-to-fire",
            "sfu.melee-to-bow", "sfu.fevered-notables", "sfu.shieldwall-notables", "sfu.hastening-notables", "sfu.life-per-int",
            "sfu.lightning-per-dex", "sfu.dexint-count-as-str" });
        foreach (string id in AffixIds)
        {
            object af = mFind.Invoke(null, new object[] { id });
            Delegate d = af != null ? fApply.GetValue(af) as Delegate : null;
            if (d == null) throw new Exception("Affix ohne Wirkung: " + id);
            applyOf[id] = d;
        }

        string st = "";
        if (fast != null)
        {
            MethodInfo ens = fast.GetMethod("Ensure", S);
            if (ens != null) ens.Invoke(null, null);
            FieldInfo fs = fast.GetField("State", S);
            if (fs != null) st = " | " + fs.GetValue(null);
        }
        stateLine = "Stand " + our.GetName().Name + " " + Our("PoVUniqueJewelsPlugin").GetField("PluginVersion").GetValue(null) + ", Variante " + variant + st +
                    ", PoV " + (povPlugin != null && povPlugin.GetField("VERSION", S) != null ? povPlugin.GetField("VERSION", S).GetValue(null) : "?") +
                    (missing.Count > 0 ? ", fehlend: " + string.Join(", ", missing.ToArray()) : "");
        Console.WriteLine(stateLine);
    }

    // ------------------------------------------------------------------ Werte als Text (Kommazahlen als Bitmuster)

    sealed class RefCmp : IEqualityComparer<object>
    {
        bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); }
        int IEqualityComparer<object>.GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
    }

    static string D(object o) { StringBuilder sb = new StringBuilder(); D(sb, o, 0, new HashSet<object>(new RefCmp())); return sb.ToString(); }

    static void D(StringBuilder sb, object o, int depth, HashSet<object> seen)
    {
        if (o == null) { sb.Append("null"); return; }
        Type t = o.GetType();
        if (o is string) { sb.Append('"').Append((string)o).Append('"'); return; }
        if (o is float) { sb.Append('f').Append(BitConverter.ToInt32(BitConverter.GetBytes((float)o), 0).ToString("X8")); return; }
        if (o is double) { sb.Append('d').Append(BitConverter.DoubleToInt64Bits((double)o).ToString("X16")); return; }
        if (t.IsEnum) { sb.Append(o.ToString()).Append('#').Append(Convert.ToInt64(o).ToString(CultureInfo.InvariantCulture)); return; }
        if (t.IsPrimitive) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
        if (o is Delegate || o is Type || o is MemberInfo) { sb.Append('<').Append(t.Name).Append('>'); return; }
        if (depth > 10) { sb.Append("<tief>"); return; }
        if (!t.IsValueType && !seen.Add(o)) { sb.Append("<nochmal>"); return; }
        IDictionary dict = o as IDictionary;
        if (dict != null)
        {
            sb.Append('{');
            foreach (DictionaryEntry e in dict) { D(sb, e.Key, depth + 1, seen); sb.Append('='); D(sb, e.Value, depth + 1, seen); sb.Append(';'); }
            sb.Append('}');
            return;
        }
        IEnumerable en = o as IEnumerable;
        if (en != null)
        {
            sb.Append('[');
            foreach (object x in en) { D(sb, x, depth + 1, seen); sb.Append(','); }
            sb.Append(']');
            return;
        }
        sb.Append(t.Name).Append('(');
        for (Type b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
            foreach (FieldInfo f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            { sb.Append(f.Name).Append('='); D(sb, f.GetValue(o), depth + 1, seen); sb.Append(';'); }
        sb.Append(')');
    }

    // Jeder Mod, den die Mod an PoV uebergibt (Prefix auf StatSet.AddAll(IEnumerable<Mod>))
    static void AddAllPrefix(object __0)
    {
        IEnumerable mods = __0 as IEnumerable;
        if (mods == null) return;
        foreach (object m in mods)
        {
            pushCount++;
            if (logPush) outp.Append("  push ").Append(D(m)).Append('\n');
        }
    }

    static bool PatchAddAll()
    {
        try
        {
            MethodInfo addAll = tStatSet.GetMethod("AddAll", I, null, new[] { typeof(IEnumerable<>).MakeGenericType(tMod) }, null);
            new Harmony("sfu.vergleich").Patch(addAll, new HarmonyMethod(typeof(Vergleich).GetMethod("AddAllPrefix", S)));
            return true;
        }
        catch (Exception e) { Console.WriteLine("Hinweis: StatSet.AddAll nicht mitgeschrieben (" + e.GetType().Name + ": " + e.Message + ")"); return false; }
    }

    // ------------------------------------------------------------------ Testbaum

    static readonly string[][] Alias = { new[] { "AttrStrength", "AttrMight" }, new[] { "AttrDexterity", "AttrFinesse" }, new[] { "AttrIntelligence", "AttrSpirit" } };

    static string StatName(string n)
    {
        if (Enum.IsDefined(tStat, n)) return n;
        foreach (string[] al in Alias) if (al[0] == n && Enum.IsDefined(tStat, al[1])) return al[1];
        return null;
    }

    static Array Subjects(string[] names)
    {
        List<object> l = new List<object>();
        foreach (string n in names) if (Enum.IsDefined(tSubject, n)) l.Add(Enum.Parse(tSubject, n));
        Array a = Array.CreateInstance(tSubject, l.Count);
        for (int i = 0; i < l.Count; i++) a.SetValue(l[i], i);
        return a;
    }

    // gate 0 = ohne Bedingung, 1 = mit Bedingung; overs 0 = wie uebergeben, 1 = Overs ausdruecklich null
    static object MakeMod(string stat, float v, string form, string[] subj, bool gated, bool nullOvers)
    {
        string sn = StatName(stat);
        if (sn == null || !Enum.IsDefined(tForm, form)) return null;
        object st = Enum.Parse(tStat, sn);
        object m;
        if (gated)
        {
            m = mWhen.Invoke(null, new object[] { st, v, condValue, 0.5f });
            if (subj.Length > 0) tMod.GetField("Overs").SetValue(m, Subjects(subj));
        }
        else m = mOver.Invoke(null, new object[] { st, v, Subjects(subj) });
        tMod.GetField("Form").SetValue(m, Enum.Parse(tForm, form));
        if (nullOvers) tMod.GetField("Overs").SetValue(m, null);
        return m;
    }

    static readonly string[] Attrs = { "AttrStrength", "AttrDexterity", "AttrIntelligence" };
    static readonly string[] DmgSubjects = { "Physical", "Blunt", "Slashing", "Piercing", "Frost", "Lightning", "Poison", "Spirit", "Fire", "Melee",
                                             "Swords", "Knives", "Clubs", "Polearms", "Spears", "Axes", "Fists", "Bows", "Spell", "Minion" };
    static readonly string[] WeaponStats = { "Dmg_Swords", "Dmg_Knives", "Dmg_Clubs", "Dmg_Polearms", "Dmg_Spears", "Dmg_Axes", "Dmg_Unarmed", "Dmg_Bows",
                                             "Spd_Swords", "Spd_Axes", "CritChance_Knives", "CritDamage_Clubs", "StunChance_Clubs", "Stagger_Polearms", "Cost_Spears" };
    static readonly string[] PctStats = { "MaxHealthPct", "ShieldPct", "MaxEitrPct", "ArmorPct", "HealthRegenPct", "MoveSpeedPct", "EitrRegenPct", "EitrCostPct" };

    static object RandomMod(System.Random r)
    {
        for (int tries = 0; tries < 20; tries++)
        {
            object m = null;
            int k = r.Next(100);
            if (k < 34)
            {
                string form = r.Next(10) < 6 ? "Native" : r.Next(2) == 0 ? "Flat" : "Inc";
                int special = r.Next(20);   // 0 = mit Bedingung, 1 = mit Subject, 2 = Overs null
                m = MakeMod(Attrs[r.Next(3)], r.Next(1, 25), form, special == 1 ? new[] { DmgSubjects[r.Next(DmgSubjects.Length)] } : new string[0],
                            special == 0, special == 2);
            }
            else if (k < 54)
                m = MakeMod(PctStats[r.Next(PctStats.Length)], r.Next(1, 40) / 100f, r.Next(10) < 8 ? "Inc" : r.Next(2) == 0 ? "Flat" : "More",
                            new string[0], r.Next(15) == 0, r.Next(15) == 0);
            else if (k < 78)
            {
                int n = 1 + (r.Next(4) == 0 ? 1 : 0);
                string[] subj = new string[n];
                for (int i = 0; i < n; i++) subj[i] = DmgSubjects[r.Next(DmgSubjects.Length)];
                m = MakeMod("DamagePct", r.Next(1, 30) / 100f, r.Next(10) < 8 ? "Inc" : "More", subj, r.Next(15) == 0, false);
            }
            else if (k < 92)
                m = MakeMod(WeaponStats[r.Next(WeaponStats.Length)], r.Next(1, 30) / 100f, r.Next(10) < 8 ? "Inc" : "Native",
                            r.Next(6) == 0 ? new[] { DmgSubjects[r.Next(DmgSubjects.Length)] } : new string[0], false, false);
            else
                m = MakeMod(r.Next(2) == 0 ? "MaxHealthFlat" : "MaxEitrFlat", r.Next(1, 40), r.Next(4) == 0 ? "More" : "Native", new string[0], false, false);
            if (m != null) return m;
        }
        return MakeMod("MaxHealthPct", 0.05f, "Inc", new string[0], false, false);
    }

    static string RandomSize(System.Random r, string[] sizes)
    {
        int k = r.Next(100);
        string want = k < 58 ? "Small" : k < 74 ? "Notable" : k < 78 ? "Keystone" : k < 88 ? "Travel" : k < 90 ? "Cross" : sizes[r.Next(sizes.Length)];
        return Array.IndexOf(sizes, want) >= 0 ? want : sizes[r.Next(sizes.Length)];
    }

    static int nodeSerial;

    static object AddNode(System.Random r, float half, string[] sizes)
    {
        string id = "n" + (nodeSerial++).ToString(CultureInfo.InvariantCulture);
        IList mods = (IList)Activator.CreateInstance(tModList);
        int count = r.Next(10) == 0 ? 0 : 1 + r.Next(3);
        for (int i = 0; i < count; i++) mods.Add(RandomMod(r));
        Vector2 pos = new Vector2((float)(r.NextDouble() * 2 - 1) * half, (float)(r.NextDouble() * 2 - 1) * half);
        object node = mAddNode.Invoke(null, new object[] { id, id, Enum.Parse(tNodeSize, RandomSize(r, sizes)), Enum.Parse(tBranch, "Core"), pos, mods });
        if (!treeNodes.Contains(id)) treeNodes[id] = node;
        return node;
    }

    sealed class Jewel
    {
        public string Socket; public Vector2 Center; public float Radius; public bool NoZone;
        public List<string> Ids = new List<string>(); public List<float> Values = new List<float>();
    }

    static float RollFor(System.Random r, string id)
    {
        if (id.StartsWith("sfu.quench") || id.StartsWith("sfu.ascend")) return r.Next(1, 6);
        if (id == "sfu.shield-to-armour" || id == "sfu.life-to-shield" || id == "sfu.life-to-eitr") return r.Next(5, 21) * 10;
        if (id == "sfu.life-per-int") return r.Next(0, 6);
        if (id == "sfu.lightning-per-dex") return r.Next(1, 4);
        return 1f;
    }

    static object ZoneBox(Jewel j)
    {
        if (j.NoZone) return null;
        object zone = Activator.CreateInstance(tZone);
        tZone.GetField("Center").SetValue(zone, j.Center);
        tZone.GetField("Radius").SetValue(zone, j.Radius);
        tZone.GetField("Inner").SetValue(zone, 0f);
        tZone.GetField("Socket").SetValue(zone, j.Socket);
        return zone;
    }

    // Eine Werte-Rechnung wie Effects.Apply: ein BeginPass, ein StatSet, je Juwel eine Zone, je Zeile ein Kontext
    static object RunPass(List<Jewel> jewels, HashSet<string> alloc, object[] areas, Func<object, object, float> boost, bool count)
    {
        tRadius.GetField("AllocatedOverride", S).SetValue(null, (Func<object, HashSet<string>>)(p => alloc));
        tRadius.GetField("AreaOverride", S).SetValue(null, (Func<object, object[]>)(p => areas));
        tRadius.GetField("BoostOverride", S).SetValue(null, boost);
        mBeginPass.Invoke(null, null);
        object st = Activator.CreateInstance(tStatSet, true);
        foreach (Jewel j in jewels)
        {
            object zone = ZoneBox(j);
            for (int i = 0; i < j.Ids.Count; i++)
            {
                object ctx = ctxCtor.Invoke(new object[] { st, progress, null, zone, j.Socket });
                int before = pushCount;
                try { applyOf[j.Ids[i]].DynamicInvoke(ctx, j.Values[i], null); }
                catch (Exception e)
                {
                    Exception x = e;
                    while (x.InnerException != null) x = x.InnerException;
                    Line("  AUSNAHME " + j.Ids[i] + ": " + x.GetType().Name);
                }
                if (count)
                {
                    int c; usedCount.TryGetValue(j.Ids[i], out c); usedCount[j.Ids[i]] = c + 1;
                    pushesBy.TryGetValue(j.Ids[i], out c); pushesBy[j.Ids[i]] = c + (pushCount - before);
                }
            }
        }
        return st;
    }

    // ------------------------------------------------------------------ dump

    static void Dump()
    {
        logPush = PatchAddAll();
        Line("# Vergleich PoV Unique Jewels (Weg R), mitgeschriebene Uebergaben: " + (logPush ? "ja" : "nein"));
        string[] sizes = Enum.GetNames(tNodeSize);
        for (int seed = 1; seed <= 60; seed++) Scenario(seed, seed % 6 == 0 ? 1200 : 220 + seed * 9, sizes);
        Scenario(9001, 4343, sizes);
        Scenario(9002, 4343, sizes);
        Direct();
        Line("# Log der Mod");
        foreach (string l in logLines) Line(l);
        int unused = 0;
        foreach (string id in AffixIds)
        {
            int u, p;
            usedCount.TryGetValue(id, out u); pushesBy.TryGetValue(id, out p);
            if (p == 0) unused++;
            Console.WriteLine("  Abdeckung " + id + ": " + u + " Anwendungen, " + p + " Uebergaben an PoV");
        }
        Console.WriteLine("ABDECKUNG: " + AffixIds.Count + " Zeilen von Weg R, davon ohne Uebergabe an PoV: " + unused + "; Uebergaben gesamt " + pushCount +
                          "; Logzeilen der Mod " + logLines.Count);
    }

    static void Scenario(int seed, int nodeCount, string[] sizes)
    {
        System.Random r = new System.Random(seed);
        treeNodes.Clear();
        float half = (float)Math.Sqrt(nodeCount * 8000.0) / 2f;
        List<object> nodes = new List<object>();
        for (int i = 0; i < nodeCount; i++) nodes.Add(AddNode(r, half, sizes));
        HashSet<string> alloc = new HashSet<string>(), granted = new HashSet<string>(), muted = new HashSet<string>();
        Dictionary<string, float> boostOf = new Dictionary<string, float>();
        foreach (object n in nodes)
        {
            string id = (string)fNodeId.GetValue(n);
            if (r.Next(100) < 38) alloc.Add(id);
            if (r.Next(100) < 4) granted.Add(id);
            if (r.Next(100) < 4) muted.Add(id);
            if (fNodeBroken != null && r.Next(100) < 3) fNodeBroken.SetValue(n, true);
            int b = r.Next(10);
            boostOf[id] = b < 6 ? 0f : b < 8 ? 0.25f : b < 9 ? 0.5f : -0.1f;
        }
        List<Jewel> jewels = new List<Jewel>();
        int jc = 1 + r.Next(4);
        for (int i = 0; i < jc; i++)
        {
            Jewel j = new Jewel { Socket = "sock" + i };
            if (i > 0 && r.Next(10) < 4) { j.Center = jewels[i - 1].Center; j.Radius = jewels[i - 1].Radius * (0.6f + r.Next(8) / 10f); }
            else { j.Center = new Vector2((float)(r.NextDouble() - 0.5) * half, (float)(r.NextDouble() - 0.5) * half); j.Radius = 250 + r.Next(450); }
            j.NoZone = r.Next(25) == 0;
            int ac = 1 + r.Next(3);
            for (int k = 0; k < ac; k++)
            {
                string id = AffixIds[r.Next(AffixIds.Count)];
                j.Ids.Add(id); j.Values.Add(RollFor(r, id));
            }
            jewels.Add(j);
        }
        Func<object, object, float> boost = (p, n) => { float v; return boostOf.TryGetValue((string)fNodeId.GetValue(n), out v) ? v : 0f; };
        for (int pass = 0; pass < 4; pass++)
        {
            object[] areas = new object[] { granted, muted };
            Func<object, object, float> bf = boost;
            if (pass == 1)
            {
                // PoV aendert Knoten an Ort und Stelle (NornOracle.Convert, TreeRemote.MoveInPlace, Tree.Reapply): das muss ankommen
                foreach (object n in nodes)
                {
                    int k = r.Next(100);
                    string id = (string)fNodeId.GetValue(n);
                    if (k < 6) fNodeSize.SetValue(n, Enum.Parse(tNodeSize, RandomSize(r, sizes)));
                    else if (k < 12) fNodePos.SetValue(n, new Vector2((float)(r.NextDouble() * 2 - 1) * half, (float)(r.NextDouble() * 2 - 1) * half));
                    else if (k < 15 && fNodeBroken != null) fNodeBroken.SetValue(n, !(bool)fNodeBroken.GetValue(n));
                    else if (k < 25) { if (!alloc.Remove(id)) alloc.Add(id); }
                    else if (k < 27) treeNodes.Remove(id);
                }
                for (int i = 0; i < nodeCount / 40; i++) nodes.Add(AddNode(r, half, sizes));
                jewels[0].Center = jewels[0].Center + new Vector2(60f, -45f);
            }
            if (pass == 2) { areas = null; bf = (p, n) => 0.5f; }
            if (pass == 3)
            {
                // ohne BoostOverride: Weg ueber Jewels.BoostOf (offline ohne PoVs Fortschritt: 0); nur wenige Knoten, weil je Knoten eine Ausnahme faellt
                bf = null;
                foreach (Jewel j in jewels) j.Radius = Math.Min(j.Radius, 90f);
            }
            Line("== Startwert " + seed + ", Knoten " + treeNodes.Count + ", Lauf " + pass + ", Juwelen " + jewels.Count);
            object st = RunPass(jewels, alloc, areas, bf, true);
            Line("  stat " + D(st));
        }
    }

    // Die Helfer von EffectContext direkt (sie bedienen auch die Wege S und E)
    static void Direct()
    {
        Line("== EffectContext.Add / AddWhen / PushMod direkt");
        object st = Activator.CreateInstance(tStatSet, true);
        object ctx = ctxCtor.Invoke(new object[] { st, null, null, null, null });
        MethodInfo add = tCtx.GetMethod("Add", I), addWhen = tCtx.GetMethod("AddWhen", I), push = tCtx.GetMethod("PushMod", I);
        string[] forms = Enum.GetNames(tForm);
        string[] conds = Enum.GetNames(tCondition);
        System.Random r = new System.Random(4711);
        string[] stats = { "HealthRegenPct", "MoveSpeedPct", "EitrRegenPct", "CritDamagePct", "AilmentDamagePct", "AccuracyPct", "EitrCostPct", "DamagePct",
                           "DamageTakenPct", "MaxHealthPct", "MaxHealthFlat", "GainAsExtra", "AttrStrength", "AttrDexterity", "AttrIntelligence", "ArmorPct" };
        for (int i = 0; i < 400; i++)
        {
            string stat = stats[r.Next(stats.Length)];
            if (StatName(stat) == null) continue;
            string form = forms[r.Next(forms.Length)];
            int sc = r.Next(4) == 0 ? 1 + r.Next(2) : 0;
            string[] subj = new string[sc];
            for (int k = 0; k < sc; k++) { subj[k] = DmgSubjects[r.Next(DmgSubjects.Length)]; if (!Enum.IsDefined(tSubject, subj[k])) subj[k] = "Fire"; }
            float v = r.Next(-50, 200) / 100f;
            try
            {
                if (r.Next(3) == 0) addWhen.Invoke(ctx, new object[] { stat, v, form, conds[r.Next(conds.Length)], r.Next(0, 10) / 10f, subj });
                else add.Invoke(ctx, new object[] { stat, v, form, subj });
            }
            catch (TargetInvocationException e) { Line("  AUSNAHME direkt " + stat + ": " + e.InnerException.GetType().Name); }
        }
        object mod = MakeMod("MaxHealthPct", 0.07f, "Inc", new string[0], false, false);
        push.Invoke(ctx, new[] { mod });
        // unbekannte Namen muessen wie bisher scheitern
        foreach (string[] bad in new[] { new[] { "GibtEsNicht", "Inc" }, new[] { "MaxHealthPct", "KeineForm" } })
        {
            try { add.Invoke(ctx, new object[] { bad[0], 1f, bad[1], new string[0] }); Line("  unbekannt " + bad[0] + "/" + bad[1] + ": angenommen"); }
            catch (TargetInvocationException e) { Line("  unbekannt " + bad[0] + "/" + bad[1] + ": " + e.InnerException.GetType().Name); }
        }
        Line("  stat " + D(st));
    }

    // ------------------------------------------------------------------ bench

    static void Bench()
    {
        string[] sizes = Enum.GetNames(tNodeSize);
        System.Random r = new System.Random(777);
        treeNodes.Clear();
        const int nodeCount = 4343;   // Knotenzahl des Baums von PoV 7.2.1 im Spiel
        float half = (float)Math.Sqrt(nodeCount * 8000.0) / 2f;
        List<object> nodes = new List<object>();
        for (int i = 0; i < nodeCount; i++) nodes.Add(AddNode(r, half, sizes));
        object[] areas = new object[] { new HashSet<string>(), new HashSet<string>() };
        Func<object, object, float> boost = (p, n) => 0f;

        Jewel[] z = new Jewel[5];
        for (int i = 0; i < 5; i++)
            z[i] = new Jewel { Socket = "sock" + i, Center = new Vector2((i - 2) * 700f, (i % 2) * 500f), Radius = 420f };
        // Zugeteilt wie bei einem ausgebauten Charakter: wenige Hundert Knoten, davon viele um die Juwelen
        HashSet<string> alloc = new HashSet<string>();
        int inside = 0;
        foreach (object n in nodes)
        {
            Vector2 pos = (Vector2)fNodePos.GetValue(n);
            bool near = false;
            foreach (Jewel j in z) if ((pos - j.Center).sqrMagnitude <= j.Radius * j.Radius) near = true;
            if ((pos - z[2].Center).sqrMagnitude <= z[2].Radius * z[2].Radius) inside++;
            if (r.Next(100) < (near ? 45 : 2)) alloc.Add((string)fNodeId.GetValue(n));
        }
        Line(stateLine);
        Line("Baum: " + treeNodes.Count + " Knoten, im Radius des mittleren Juwels " + inside + " Knoten, zugeteilt " + alloc.Count);
        Line("Zeiten unter .NET Framework x64 (nicht Unity-Mono): nur das Verhaeltnis zwischen den Staenden zaehlt.");

        Measure("1 Juwel, 1 Zeile (Staerke zu Intelligenz)", J(z[2], "sfu.attr-str-to-int", 1), alloc, areas, boost);
        Measure("1 Juwel, 1 Zeile mit 2 Durchlaeufen (ascend-str)", J(z[2], "sfu.ascend-str", 3), alloc, areas, boost);
        Measure("1 Juwel, 1 Zeile (Notables ersetzen)", J(z[2], "sfu.fevered-notables", 1), alloc, areas, boost);
        Measure("3 Juwelen, je 1 Zeile", Js(J1(z[0], "sfu.attr-str-to-int", 1), J1(z[2], "sfu.all-to-fire", 1), J1(z[4], "sfu.life-to-eitr", 150)), alloc, areas, boost);
        Measure("5 Juwelen, zusammen 8 Zeilen", Js(
            J1(z[0], "sfu.attr-str-to-int", 1, "sfu.quench-dex", 2), J1(z[1], "sfu.ascend-str", 3), J1(z[2], "sfu.all-to-fire", 1, "sfu.melee-to-bow", 1),
            J1(z[3], "sfu.fevered-notables", 1), J1(z[4], "sfu.dexint-count-as-str", 1, "sfu.life-to-shield", 100)), alloc, areas, boost);
        // Aufteilung: nur das Sammeln der Knoten-Mods (Radius.ModsIn, je Runde ein BeginPass), einmal mit und einmal ohne Knoten im Radius
        MeasureModsIn("nur Knoten-Mods sammeln, " + inside + " Knoten im Radius", z[2], alloc, areas, boost);
        MeasureModsIn("nur Durchlauf ueber alle Knoten, kein Knoten im Radius", new Jewel { Socket = "weit", Center = new Vector2(half * 9f, half * 9f), Radius = 10f },
                      alloc, areas, boost);
        Console.Write(outp.ToString());
    }

    static void MeasureModsIn(string name, Jewel j, HashSet<string> alloc, object[] areas, Func<object, object, float> boost)
    {
        tRadius.GetField("AllocatedOverride", S).SetValue(null, (Func<object, HashSet<string>>)(p => alloc));
        tRadius.GetField("AreaOverride", S).SetValue(null, (Func<object, object[]>)(p => areas));
        tRadius.GetField("BoostOverride", S).SetValue(null, boost);
        object zone = ZoneBox(j);
        object ctx = ctxCtor.Invoke(new object[] { null, progress, null, zone, j.Socket });
        object[] args = { ctx };
        int found = 0;
        for (int i = 0; i < 30; i++) { mBeginPass.Invoke(null, null); found = ((ICollection)mModsIn.Invoke(null, args)).Count; }
        const int rounds = 300;
        double best = double.MaxValue;
        for (int rep = 0; rep < 3; rep++)
        {
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < rounds; i++) { mBeginPass.Invoke(null, null); mModsIn.Invoke(null, args); }
            sw.Stop();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds * 1000.0 / rounds);
        }
        Line(string.Format(CultureInfo.InvariantCulture, "MESSUNG {0}: {1:0.0} us je Aufruf, {2} Knoten-Mods", name, best, found));
    }

    static Jewel J1(Jewel zone, params object[] idsAndValues)
    {
        Jewel j = new Jewel { Socket = zone.Socket, Center = zone.Center, Radius = zone.Radius };
        for (int i = 0; i < idsAndValues.Length; i += 2) { j.Ids.Add((string)idsAndValues[i]); j.Values.Add(Convert.ToSingle(idsAndValues[i + 1])); }
        return j;
    }

    static List<Jewel> J(Jewel zone, string id, float v) { return Js(J1(zone, id, v)); }
    static List<Jewel> Js(params Jewel[] js) { return new List<Jewel>(js); }

    static void Measure(string name, List<Jewel> jewels, HashSet<string> alloc, object[] areas, Func<object, object, float> boost)
    {
        for (int i = 0; i < 30; i++) RunPass(jewels, alloc, areas, boost, false);
        AppDomain.MonitoringIsEnabled = true;
        // Runden so waehlen, dass etwa 1,5 s gemessen werden
        Stopwatch probe = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) RunPass(jewels, alloc, areas, boost, false);
        probe.Stop();
        int rounds = (int)Math.Max(20, Math.Min(4000, 1500.0 / Math.Max(0.001, probe.Elapsed.TotalMilliseconds / 5)));
        double best = double.MaxValue, sum = 0;
        long allocBefore = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
        for (int rep = 0; rep < 3; rep++)
        {
            GC.Collect();
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < rounds / 3 + 1; i++) RunPass(jewels, alloc, areas, boost, false);
            sw.Stop();
            double per = sw.Elapsed.TotalMilliseconds * 1000.0 / (rounds / 3 + 1);
            sum += per;
            if (per < best) best = per;
        }
        long bytes = (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - allocBefore) / (3 * (rounds / 3 + 1));
        Line(string.Format(CultureInfo.InvariantCulture, "MESSUNG {0}: {1:0.0} us je Werte-Rechnung (bester von 3 Bloecken; Mittel {2:0.0}), {3:0.0} KB neu belegt",
                           name, best, sum / 3, bytes / 1024.0));
    }
}
