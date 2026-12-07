// Task 4: Wirkungszeilen ueber PoVs UniqueItems.ReadLine einspeisen, eigene Affixe sfu.* in LootAffixes anmelden.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

static partial class UniqueJewelsTest
{
    static bool linesReady;
    static int catalogPovJewels;
    static string catalogText;

    static IDictionary UniqueDefs()
    {
        return (IDictionary)pov.GetType("PassiveTree.Loot.UniqueItems", true).GetField("defs", S).GetValue(null);
    }

    // PoVs eingebetteten Lootkatalog lesen und UniqueItems.Read damit aufrufen (wie PoV beim Start), mit unserem Postfix.
    static void EnsureLines()
    {
        if (linesReady) return;
        EnsureRegistered();
        Type ul = Our("UniqueLines");
        Call(ul, "RegisterAffixes");
        Call(ul, "Patch", testHarmony);
        string text = null;
        foreach (string res in pov.GetManifestResourceNames())
        {
            if (!res.StartsWith("PassiveTree.loot.catalog.json")) continue;
            using (Stream st = pov.GetManifestResourceStream(res))
            {
                Stream s = res.EndsWith(".gz") ? (Stream)new System.IO.Compression.GZipStream(st, System.IO.Compression.CompressionMode.Decompress) : st;
                using (StreamReader rd = new StreamReader(s, System.Text.Encoding.UTF8)) text = rd.ReadToEnd();
            }
        }
        if (text == null) throw new Exception("PoV-Katalog-Ressource fehlt");
        catalogText = text;
        object cat = pov.GetType("PassiveTree.MiniJson", true).GetMethod("Parse", S).Invoke(null, new object[] { text });
        foreach (object u in (IList)((IDictionary)cat)["uniqueItems"])
            if (((string)((IDictionary)u)["id"]).StartsWith("PT_Jewel_")) catalogPovJewels++;
        List<string> problems = new List<string>();
        pov.GetType("PassiveTree.Loot.UniqueItems", true).GetMethod("Read", S).Invoke(null, new object[] { cat, problems });
        foreach (string p in problems) if (p.Contains("SF unique")) System.Console.WriteLine("    Problem: " + p);
        linesReady = true;
    }

    static void T_AffixesRegistered()
    {
        EnsureLines();
        IList all = (IList)Our("SpecialAffixes").GetField("All", S).GetValue(null);
        MethodInfo find = pov.GetType("PassiveTree.LootAffixes", true).GetMethod("Find", S);
        int missing = 0;
        foreach (object a in all)
        {
            string id = (string)Get(a, "Id");
            if (find.Invoke(null, new object[] { id }) == null) { Fail("LootAffixes kennt " + id); missing++; }
        }
        Check(all.Count >= 50 && missing == 0, "alle " + all.Count + " eigenen Affixe in LootAffixes");
        // Jede in JewelDefs benutzte sfu.*-Id ist definiert.
        HashSet<string> defined = new HashSet<string>();
        foreach (object a in all) defined.Add((string)Get(a, "Id"));
        foreach (object d in OurDefs())
            foreach (Match m in Regex.Matches((string)Get(d, "LinesJson"), "\"(sfu\\.[a-z0-9\\-]+)\""))
                if (!defined.Contains(m.Groups[1].Value)) Fail("Affix definiert: " + m.Groups[1].Value);
    }

    static void T_AllDefsInjected()
    {
        EnsureLines();
        IDictionary defs = UniqueDefs();
        int ours = 0;
        foreach (object d in OurDefs()) if (defs.Contains((string)Get(d, "Id"))) ours++;
        Check(ours == 67, "alle 67 eigenen Definitionen in UniqueItems.defs (" + ours + ")");
        int povJewels = 0;
        foreach (object k in defs.Keys) if (((string)k).StartsWith("PT_Jewel_")) povJewels++;
        Check(povJewels == catalogPovJewels && povJewels > 0, "PoVs Juwel-Definitionen aus dem Katalog alle da (" + povJewels + "/" + catalogPovJewels + ")");
        bool rejectedLog = false;
        foreach (string w in warnings) if (w.Contains("verworfen")) rejectedLog = true;
        Check(!rejectedLog, "keine eigene Definition verworfen");
    }

    static int ExpectedRolls(string json, int level)
    {
        int n = 0;
        object o = pov.GetType("PassiveTree.MiniJson", true).GetMethod("Parse", S).Invoke(null, new object[] { json });
        foreach (object x in (IList)o)
        {
            IDictionary line = (IDictionary)x;
            int c = line.Contains("count") ? Convert.ToInt32(line["count"]) : 1;
            if (line.Contains("lateLevel") && Convert.ToInt32(line["lateLevel"]) <= level) c = Convert.ToInt32(line["lateCount"]);
            n += c;
        }
        return n;
    }

    static void T_RollEach()
    {
        EnsureOfflineRolls();   // PoVs Wuerfler mit Test-Zufall (RollTests.cs)
        IDictionary defs = UniqueDefs();
        MethodInfo roll = pov.GetType("PassiveTree.Loot.UniqueItems", true).GetMethod("Roll", S);
        int bad = 0;
        foreach (object d in OurDefs())
        {
            object def = defs[(string)Get(d, "Id")];
            if (def == null) { bad++; continue; }
            IList late = (IList)roll.Invoke(null, new object[] { def, 200 });
            int wantLate = ExpectedRolls((string)Get(d, "LinesJson"), 200);
            if (late.Count != wantLate) { Fail("Wurf " + Get(d, "Name") + " Stufe 200: " + late.Count + " Zeilen statt " + wantLate); bad++; }
            if (StaleOffline(def, late)) { Fail("Wurf " + Get(d, "Name") + " Stufe 200: PoV haelt ihn fuer veraltet (Stale)"); bad++; }
            IList rolled = (IList)roll.Invoke(null, new object[] { def, 100 });
            int want = ExpectedRolls((string)Get(d, "LinesJson"), 100);
            if (rolled.Count != want) { Fail("Wurf " + Get(d, "Name") + ": " + rolled.Count + " Zeilen statt " + want); bad++; continue; }
            if (StaleOffline(def, rolled)) { Fail("Wurf " + Get(d, "Name") + ": PoV haelt ihn fuer veraltet (Stale)"); bad++; }
            // Werte eigener Affixe liegen im Bereich der Zeile.
            foreach (object r in rolled)
            {
                string id = (string)r.GetType().GetField("Id", I).GetValue(r);
                float v = (float)r.GetType().GetField("Value", I).GetValue(r);
                Match m = Regex.Match((string)Get(d, "LinesJson"), "\"affix\":\"" + Regex.Escape(id) + "\",\"min\":([-0-9.]+),\"max\":([-0-9.]+)");
                if (!m.Success) continue;
                float lo = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                float hi = float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (v < lo - 1e-4 || v > hi + 1e-4) { Fail("Wert " + id + " = " + v + " ausserhalb " + lo + ".." + hi); bad++; }
            }
        }
        Check(bad == 0, "alle 67 Juwelen wuerfeln die erwartete Zeilenzahl mit gueltigen Werten");
        // Heimdall's Eye: zwei verschiedene Aura-Zeilen
        object eye = defs["SF_UniqueJewel_HeimdallsEye"];
        int dupe = 0;
        for (int i = 0; i < 200; i++)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (object r in (IList)roll.Invoke(null, new object[] { eye, 100 }))
            {
                string id = (string)r.GetType().GetField("Id", I).GetValue(r);
                if (id.StartsWith("sfu.eye-") && !seen.Add(id)) dupe++;
            }
        }
        Check(dupe == 0, "Heimdall's Eye: in 200 Wuerfen nie dieselbe Aura-Zeile doppelt (" + dupe + ")");
    }

    static void T_BadStatOnlyDropsOne()
    {
        EnsureLines();
        Type tDef = Our("JewelDef");
        object bad = Activator.CreateInstance(tDef, true);
        tDef.GetField("Key").SetValue(bad, "Kaputt");
        tDef.GetField("Name").SetValue(bad, "Kaputt");
        tDef.GetField("LinesJson").SetValue(bad, "[{\"affix\":\"unique.stat\",\"pool\":[{\"stat\":\"GibtsNicht\",\"form\":\"Inc\",\"min\":1,\"max\":1}]}]");
        IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(tDef));
        list.Add(bad);
        foreach (object d in OurDefs()) list.Add(d);
        int n = (int)Call(Our("UniqueLines"), "InjectDefs", list, new List<string>());
        Check(n == 67, "67 angenommen, die kaputte verworfen (" + n + ")");
        Check(!UniqueDefs().Contains("SF_UniqueJewel_Kaputt"), "kaputte Definition fehlt in UniqueItems.defs");
        bool warned = false;
        foreach (string w in warnings) if (w.Contains("Kaputt")) warned = true;
        Check(warned, "Warnung im Log nennt das verworfene Juwel");
    }
}
