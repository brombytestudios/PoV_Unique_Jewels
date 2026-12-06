// Speist die Wirkungszeilen der 67 Juwelen in PoVs UniqueItems.defs ein: nach PoVs eigenem UniqueItems.Read (Postfix)
// laeuft jede Zeile durch PoVs UniqueItems.ReadLine. Eine Definition mit fehlerhafter Zeile wird verworfen (Warnung).
// Die eigenen Affixe sfu.* werden vorher als LootAffixes.Def angemeldet, damit ReadLine sie kennt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class UniqueLines
    {
        static bool affixesDone;

        internal static void Patch(Harmony h)
        {
            h.Patch(PovRefs.mRead, null, new HarmonyMethod(typeof(UniqueLines), "ReadPostfix"));
            IDictionary defs = PovRefs.fUDefs.GetValue(null) as IDictionary;
            if (defs != null && defs.Count > 0) ReadPostfix();   // PoV hatte schon gelesen
        }

        // Nach jedem Katalog-Laden: Wirkungen einspeisen, dann die Boss-Tabellen (sie nennen die eingespeisten Ids).
        static void ReadPostfix()
        {
            try { Inject(new List<string>()); }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("inject", "Juwel-Wirkungen nicht eingespeist: " + e); }
            try { BossTables.Register(); }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("boss", "Boss-Tabellen nicht angelegt: " + e); }
        }

        internal static int Inject(List<string> problems)
        {
            return InjectDefs(JewelDefs.All, problems);
        }

        internal static int InjectDefs(IList<JewelDef> list, List<string> problems)
        {
            RegisterAffixes();
            IDictionary defs = (IDictionary)PovRefs.fUDefs.GetValue(null);
            IDictionary history = PovRefs.tUniqueItems.GetField("history", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                                                       .GetValue(null) as IDictionary;
            int ok = 0;
            int[] route = new int[4];   // N, S, R, E
            List<string> rejected = new List<string>();
            foreach (JewelDef d in list)
            {
                List<string> mine = new List<string>();
                object def = Build(d, mine);
                if (def == null || mine.Count > 0)
                {
                    rejected.Add(d.Name);
                    PoVUniqueJewelsPlugin.WarnOnce("rejected:" + d.Id, "Juwel " + d.Name + " verworfen (ohne Wirkung): " +
                                                   string.Join("; ", mine.ToArray()));
                    problems.AddRange(mine);
                    if (defs.Contains(d.Id)) defs.Remove(d.Id);
                    continue;
                }
                defs[d.Id] = def;
                if (history != null) history[d.Id + "@1"] = def;
                ok++;
                CountRoutes(d, route);
            }
            PoVUniqueJewelsPlugin.Note("[SFU] Juwelen aktiv: " + ok + "/" + list.Count + " (N " + route[0] + ", S " + route[1] +
                                       ", R " + route[2] + ", E " + route[3] + ")" +
                                       (rejected.Count > 0 ? ", verworfen: " + string.Join(", ", rejected.ToArray()) : ""));
            return ok;
        }

        static object Build(JewelDef d, List<string> problems)
        {
            IList lines = PovRefs.mMiniParse.Invoke(null, new object[] { PovRefs.MapStatNames(d.LinesJson) }) as IList;
            if (lines == null || lines.Count == 0) { problems.Add("keine Zeilen"); return null; }
            object def = Activator.CreateInstance(PovRefs.tUDef, true);
            PovRefs.fUDefId.SetValue(def, d.Id);
            PovRefs.fUDefRevision.SetValue(def, 1);
            IList target = (IList)PovRefs.fUDefLines.GetValue(def);
            foreach (object o in lines)
            {
                int before = problems.Count;
                object line = PovRefs.mReadLine.Invoke(null, new object[] { o, "SF unique " + d.Name, problems });
                if (line == null && problems.Count == before) problems.Add("Zeile nicht lesbar");
                if (problems.Count > before) continue;
                target.Add(line);
            }
            return def;
        }

        static void CountRoutes(JewelDef d, int[] route)
        {
            bool n = d.LinesJson.Contains("\"unique.stat\"") || d.LinesJson.Contains("\"jewel.");
            if (n) route[0]++;
            bool s = false, r = false, e = false;
            foreach (Match m in Regex.Matches(d.LinesJson, "\"(sfu\\.[a-z0-9\\-]+)\""))
            {
                SpecialAffix a = SpecialAffixes.Find(m.Groups[1].Value);
                if (a == null) continue;
                if (a.Route == Route.S) s = true; else if (a.Route == Route.R) r = true; else e = true;
            }
            if (s) route[1]++;
            if (r) route[2]++;
            if (e) route[3]++;
        }

        // Eigene Affixe als LootAffixes.Def anmelden: Platz wie unique.stat, Text mit {0}, eine Stufe ueber den groessten
        // Bereich, in dem eine unserer Zeilen das Affix wuerfelt.
        internal static void RegisterAffixes()
        {
            if (affixesDone) return;
            Dictionary<string, float[]> range = new Dictionary<string, float[]>();
            Regex rx = new Regex("\"affix\":\"(sfu\\.[a-z0-9\\-]+)\",\"min\":([-0-9.]+),\"max\":([-0-9.]+)");
            foreach (JewelDef d in JewelDefs.All)
                foreach (Match m in rx.Matches(d.LinesJson))
                {
                    float lo = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    float hi = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    float[] r;
                    if (range.TryGetValue(m.Groups[1].Value, out r)) { r[0] = Math.Min(r[0], lo); r[1] = Math.Max(r[1], hi); }
                    else range[m.Groups[1].Value] = new[] { lo, hi };
                }
            object place = PovRefs.fADefPlace.GetValue(PovRefs.mAffixFind.Invoke(null, new object[] { "unique.stat" }));
            foreach (SpecialAffix a in SpecialAffixes.All)
            {
                if (PovRefs.mAffixFind.Invoke(null, new object[] { a.Id }) != null) continue;
                float[] r;
                if (!range.TryGetValue(a.Id, out r)) r = new[] { 1f, 1f };
                object tier = Activator.CreateInstance(PovRefs.tTier, true);
                PovRefs.fTierMin.SetValue(tier, r[0]);
                PovRefs.fTierMax.SetValue(tier, r[1]);
                PovRefs.fTierWeight.SetValue(tier, 1);
                Array tiers = Array.CreateInstance(PovRefs.tTier, 1);
                tiers.SetValue(tier, 0);
                object def = Activator.CreateInstance(PovRefs.tADef, true);
                PovRefs.fADefId.SetValue(def, a.Id);
                PovRefs.fADefPlace.SetValue(def, place);
                PovRefs.fADefText.SetValue(def, a.Text);
                PovRefs.fADefTiers.SetValue(def, tiers);
                PovRefs.fADefWhole.SetValue(def, a.Whole);
                PovRefs.fADefModRef.SetValue(def, false);
                PovRefs.mAffixAdd.Invoke(null, new object[] { def });
            }
            affixesDone = true;
        }
    }
}
