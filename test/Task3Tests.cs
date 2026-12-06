// Task 3: Juwel-Arten anmelden, Pool-Gewichte, korrumpiert geboren, Vertraeglichkeit mit Cluster Jewels.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

static partial class UniqueJewelsTest
{
    static Array JewelsAll()
    {
        return (Array)pov.GetType("PassiveTree.Jewels", true).GetField("All", S).GetValue(null);
    }

    static string KindId(object kind) { return (string)kind.GetType().GetField("Id", I).GetValue(kind); }

    static object KindById(string id)
    {
        foreach (object k in JewelsAll()) if (k != null && KindId(k) == id) return k;
        return null;
    }

    static int povKindsBefore = -1, clusterKinds = 0;
    static Harmony testHarmony;

    // Wie im Spiel: erst (falls geladen) Cluster Jewels, dann unsere Mod. Nur einmal je Prozess.
    static void EnsureRegistered()
    {
        if (povKindsBefore >= 0) return;
        Call(Our("PovRefs"), "Resolve", new List<string>());
        Call(Our("Lookups"), "Resolve");   // wie Plugin.Awake: vor Arten und Wegen
        testHarmony = new Harmony("sfu.test");
        povKindsBefore = JewelsAll().Length;
        if (cluster != null)
        {
            try { RegisterClusterForReal(); }
            catch (Exception e)
            {
                // Cluster Jewels' eigene Anmeldung laeuft unter .NET Framework nicht (PoV-Typen mit Default-Interface-
                // Methoden). Dann wie Cluster das Array um 36 Arten SF_ClusterJewel_* vergroessern (gleiche Technik).
                Skip("Cluster-eigene Anmeldung", "offline nicht lauffaehig (" + Inner(e) + "), Array-Wachstum nachgebildet");
                EmulateCluster();
            }
        }
        Call(Our("KindRegistry"), "Register", testHarmony, 200f);
    }

    static void EmulateCluster()
    {
        Type tKind = pov.GetType("PassiveTree.Jewels+Kind", true);
        Type tRarity = pov.GetType("PassiveTree.ItemRarity", true);
        object unique = Activator.CreateInstance(typeof(Nullable<>).MakeGenericType(tRarity), Enum.ToObject(tRarity, 3));
        ConstructorInfo ctor = tKind.GetConstructor(I, null, new[] { typeof(string), typeof(string), typeof(UnityEngine.Color),
            typeof(Nullable<>).MakeGenericType(tRarity), typeof(string) }, null);
        Array old = JewelsAll();
        string[] sizes = { "Small", "Medium", "Large" };
        string[] themes = { "Fi", "Fr", "Li", "St", "Fl", "Bu", "Ve", "So", "Wa", "Ru", "Ff", "Ba" };
        Array grown = Array.CreateInstance(tKind, old.Length + 36);
        Array.Copy(old, grown, old.Length);
        int i = old.Length;
        foreach (string s in sizes)
            foreach (string t in themes)
            {
                object k = ctor.Invoke(new object[] { "root-seed", s + " Cluster Jewel (" + t + ")", UnityEngine.Color.white, unique, "" });
                tKind.GetField("Id", I).SetValue(k, "SF_ClusterJewel_" + s + t);
                grown.SetValue(k, i++);
            }
        pov.GetType("PassiveTree.Jewels", true).GetField("All", S).SetValue(null, grown);
        clusterKinds = 36;
    }

    static void RegisterClusterForReal()
    {
        {
            Type cp = cluster.GetType("Senfdeckel.PoVClusterJewels.PoVClusterJewelsPlugin", true);
            cp.GetField("log", S).SetValue(null, new ManualLogSource("Cluster"));
            string cfgPath = Path.Combine(Path.GetTempPath(), "sfu-test-cluster.cfg");
            if (File.Exists(cfgPath)) File.Delete(cfgPath);
            ConfigFile cfg = new ConfigFile(cfgPath, false);
            ConfigEntry<float>[] w = (ConfigEntry<float>[])cp.GetField("cfgWeight", S).GetValue(null);
            ConfigEntry<int>[] ml = (ConfigEntry<int>[])cp.GetField("cfgMinLevel", S).GetValue(null);
            for (int i = 0; i < 3; i++)
            {
                w[i] = cfg.Bind("Drops", "Weight " + i, 3f - i, "test");
                ml[i] = cfg.Bind("Drops", "MinLevel " + i, 20 + 25 * i, "test");
            }
            cp.GetMethod("BuildContent", S).Invoke(null, null);
            if (!(bool)cp.GetMethod("ResolveJewels", S).Invoke(null, null)) throw new Exception("Cluster: ResolveJewels false");
            int before = JewelsAll().Length;
            cp.GetMethod("RegisterKinds", S).Invoke(null, null);
            cp.GetMethod("RebuildAllReaders", S).Invoke(null, new object[] { new Harmony(cluster.GetName().Name) });
            clusterKinds = JewelsAll().Length - before;
        }
    }

    static void T_KindsRegistered()
    {
        EnsureRegistered();
        Array all = JewelsAll();
        Check(all.Length == povKindsBefore + clusterKinds + 67,
              "Jewels.All = " + povKindsBefore + " + " + clusterKinds + " + 67 (" + all.Length + ")");
        Type jd = Our("JewelDefs");
        int bad = 0;
        foreach (object d in OurDefs())
        {
            object k = KindById((string)Get(d, "Id"));
            if (k == null) { Fail("Art fehlt: " + Get(d, "Id")); bad++; continue; }
            Type kt = k.GetType();
            object rarity = kt.GetField("Rarity", I).GetValue(k);
            if (rarity == null || Convert.ToInt32(rarity) != 3) { Fail("Rarity 3: " + Get(d, "Name")); bad++; }
            if ((int)kt.GetField("FixedRadius", I).GetValue(k) != (int)Get(d, "Radius")) { Fail("FixedRadius: " + Get(d, "Name")); bad++; }
            float want = (float)jd.GetMethod("PoolWeight", S).Invoke(null, new object[] { d, 200f });
            if (Math.Abs((float)kt.GetField("GlobalWeight", I).GetValue(k) - want) > 1e-4) { Fail("GlobalWeight: " + Get(d, "Name")); bad++; }
            int ml = (int)jd.GetMethod("MinLevel", S).Invoke(null, new object[] { Get(d, "Tier") });
            if ((int)kt.GetField("GlobalMinLevel", I).GetValue(k) != ml) { Fail("GlobalMinLevel: " + Get(d, "Name")); bad++; }
        }
        Check(bad == 0, "alle 67 Arten mit Rarity, Radius, Gewicht und Stufe wie JewelDefs");
        Check((int)Call(Our("KindRegistry"), "Register", testHarmony, 200f) == 67 && JewelsAll().Length == all.Length,
              "zweiter Register-Aufruf haengt nichts doppelt an");
    }

    static void T_WithAndWithoutCluster()
    {
        EnsureRegistered();
        HashSet<string> ids = new HashSet<string>();
        int dup = 0;
        foreach (object k in JewelsAll()) if (k != null && !ids.Add(KindId(k))) dup++;
        Check(dup == 0, "keine doppelten Ids in Jewels.All");
        if (cluster != null) Check(clusterKinds == 36, "Cluster Jewels hat 36 Arten angemeldet (" + clusterKinds + ")");
        else Check(clusterKinds == 0, "ohne Cluster Jewels keine Cluster-Arten");
        // Ein Leser von Jewels.All in PoV (Jewels.Find) muss das letzte Array sehen.
        MethodInfo find = pov.GetType("PassiveTree.Jewels", true).GetMethod("Find", S, null, new[] { typeof(string) }, null);
        if (find == null) { Skip("Jewels.Find", "Methode fehlt"); return; }
        object found = find.Invoke(null, new object[] { "SF_UniqueJewel_SkadisDraw" });
        Check(found != null, "PoVs Jewels.Find findet SF_UniqueJewel_SkadisDraw");
    }

    static void T_ZeroWeightNoDrop()
    {
        EnsureRegistered();
        Type kr = Our("KindRegistry");
        Call(kr, "ApplyWeights", 0f);
        int nonzero = 0;
        foreach (object d in OurDefs())
        {
            object k = KindById((string)Get(d, "Id"));
            if (k != null && (float)k.GetType().GetField("GlobalWeight", I).GetValue(k) != 0f) nonzero++;
        }
        Check(nonzero == 0, "Gesamtgewicht 0: alle Gewichte 0");
        Check(KindById("SF_UniqueJewel_SkadisDraw") != null, "Arten bleiben in Jewels.All");
        Call(kr, "ApplyWeights", 200f);
    }

    static void T_DisabledOneRescales()
    {
        EnsureRegistered();
        Type kr = Our("KindRegistry");
        HashSet<string> disabled = (HashSet<string>)kr.GetField("Disabled", S).GetValue(null);
        disabled.Add("SkadisDraw");
        Call(kr, "ApplyWeights", 200f);
        double sum = 0;
        float skadi = -1;
        foreach (object d in OurDefs())
        {
            object k = KindById((string)Get(d, "Id"));
            float w = (float)k.GetType().GetField("GlobalWeight", I).GetValue(k);
            if ((string)Get(d, "Key") == "SkadisDraw") skadi = w; else sum += w;
        }
        Check(skadi == 0f, "abgeschaltetes Juwel hat Gewicht 0");
        Check(Math.Abs(sum - 200) < 0.01, "Summe der uebrigen = 200 (" + sum + ")");
        disabled.Remove("SkadisDraw");
        Call(kr, "ApplyWeights", 200f);
    }

    static void T_CorruptBorn()
    {
        EnsureRegistered();
        MethodInfo getBorn = pov.GetType("PassiveTree.ItemCorruption", true).GetProperty("Born", S).GetGetMethod(true);
        HashSet<string> born = (HashSet<string>)getBorn.Invoke(null, null);
        int own = 0, wantOwn = 0;
        foreach (object d in OurDefs())
        {
            bool c = (bool)Get(d, "Corrupt");
            if (c) wantOwn++;
            bool has = born.Contains((string)Get(d, "Id"));
            if (has) own++;
            if (has != c) Fail("korrumpiert geboren wie Definition: " + Get(d, "Name"));
        }
        Check(wantOwn == 19 && own == 19, "19 eigene Juwelen korrumpiert geboren (" + own + ")");
        Check(born.Contains("PT_Jewel_HeartOfFallenRunes") && born.Contains("PT_Jewel_TearOfTheMistMother") &&
              born.Contains("PT_Jewel_WombOfCorruption"), "PoVs drei bleiben drin");
    }

    static void T_UnknownKindStaysItem()
    {
        EnsureRegistered();
        MethodInfo parse = pov.GetType("PassiveTree.Jewels+Gem", true).GetMethod("Parse", S);
        object g = null;
        try { g = parse.Invoke(null, new object[] { "SF_UniqueJewel_Gibtsnicht|" }); }
        catch (Exception e) { Fail("Gem.Parse mit unbekannter Art wirft: " + Inner(e)); return; }
        object kind = g != null ? g.GetType().GetField("Kind", I).GetValue(g) : null;
        Check(true, "Gem.Parse mit unbekannter Art ohne Ausnahme (Ergebnis: " + (g == null ? "null" : "Gem, Kind " + (kind == null ? "null" : KindId(kind))) + ")");
    }
}
