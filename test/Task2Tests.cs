// Task 2: die 67 Juwel-Definitionen (Abgleich mit Docs\PoV-Unique-Jewels-Entwurf.md, Abschnitt 5).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

static partial class UniqueJewelsTest
{
    sealed class DocRow { public string Name, Tier, Boss, K, Art; }

    static string RootDir()
    {
        return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\.."));
    }

    static List<DocRow> DesignRows()
    {
        List<DocRow> rows = new List<DocRow>();
        string doc = Path.Combine(RootDir(), @"Docs\PoV-Unique-Jewels-Entwurf.md");
        foreach (string line in File.ReadAllLines(doc))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(line, @"^\| \d+ \|")) continue;
            string[] c = line.Split('|');
            rows.Add(new DocRow { Name = c[2].Trim(), Art = c[4].Trim(), K = c[5].Trim(), Tier = c[8].Trim(), Boss = c[9].Trim() });
        }
        return rows;
    }

    static IList OurDefs()
    {
        return (IList)Our("JewelDefs").GetField("All", S).GetValue(null);
    }

    static object Get(object o, string member)
    {
        Type t = o.GetType();
        FieldInfo f = t.GetField(member, I);
        if (f != null) return f.GetValue(o);
        PropertyInfo p = t.GetProperty(member, I);
        if (p != null) return p.GetValue(o, null);
        throw new MissingMemberException(t.Name, member);
    }

    static void T_DefsComplete()
    {
        IList defs = OurDefs();
        Check(defs.Count == 67, "67 Definitionen (" + defs.Count + ")");
        HashSet<string> ids = new HashSet<string>(), names = new HashSet<string>();
        foreach (object d in defs)
        {
            string id = (string)Get(d, "Id");
            Check(ids.Add(id), "Id eindeutig: " + id);
            Check(id.StartsWith("SF_UniqueJewel_"), "Id-Praefix: " + id);
            names.Add((string)Get(d, "Name"));
        }
        List<DocRow> rows = DesignRows();
        Check(rows.Count == 67, "Entwurf hat 67 Zeilen (" + rows.Count + ")");
        foreach (DocRow r in rows) Check(names.Contains(r.Name), "Name aus dem Entwurf vorhanden: " + r.Name);
        foreach (object d in defs)
        {
            DocRow r = rows.Find(x => x.Name == (string)Get(d, "Name"));
            if (r == null) continue;
            int radius = (int)Get(d, "Radius");
            string art = radius < 0 ? "–" : "SML".Substring(radius, 1);
            if (art != r.Art) Fail("Radius wie Entwurf: " + r.Name + " " + art + " statt " + r.Art);
            if ((bool)Get(d, "Corrupt") != (r.K == "K")) Fail("Korrumpiert wie Entwurf: " + r.Name);
            if (((char)Get(d, "Tier")).ToString() != r.Tier) Fail("Stufe wie Entwurf: " + r.Name);
            string boss = (string)Get(d, "Boss") ?? "";
            if (boss != r.Boss) Fail("Boss wie Entwurf: " + r.Name + " '" + boss + "' statt '" + r.Boss + "'");
        }
    }

    static void T_DefsTiers()
    {
        Dictionary<char, int> n = new Dictionary<char, int> { { 'e', 0 }, { 'm', 0 }, { 's', 0 }, { 'b', 0 } };
        foreach (object d in OurDefs()) n[(char)Get(d, "Tier")]++;
        Check(n['e'] == 26 && n['m'] == 20 && n['s'] == 14 && n['b'] == 7,
              "Stufen e/m/s/b = 26/20/14/7 (" + n['e'] + "/" + n['m'] + "/" + n['s'] + "/" + n['b'] + ")");
    }

    static void T_DefsBosses()
    {
        Dictionary<string, int> n = new Dictionary<string, int>();
        int total = 0;
        foreach (object d in OurDefs())
        {
            string b = (string)Get(d, "Boss");
            if (string.IsNullOrEmpty(b)) continue;
            total++;
            n[b] = (n.ContainsKey(b) ? n[b] : 0) + 1;
        }
        Check(total == 21, "21 Juwelen mit Boss (" + total + ")");
        Dictionary<string, int> want = new Dictionary<string, int> {
            { "PT_Morgrim", 6 }, { "Eikthyr", 3 }, { "gd_king", 3 }, { "PT_MistMother", 3 }, { "Bonemass", 1 },
            { "SeekerQueen", 1 }, { "GoblinKing", 1 }, { "Dragon", 1 }, { "Fader", 1 }, { "PT_Rungard", 1 } };
        foreach (KeyValuePair<string, int> w in want)
            Check(n.ContainsKey(w.Key) && n[w.Key] == w.Value, "Boss " + w.Key + ": " + w.Value);
        Check(n.Count == want.Count, "10 Bosse (" + n.Count + ")");
    }

    static void T_PoolWeightSum()
    {
        Type t = Our("JewelDefs");
        MethodInfo pw = t.GetMethod("PoolWeight", S);
        double sum = 0;
        foreach (object d in OurDefs()) sum += (float)pw.Invoke(null, new object[] { d, 200f });
        Check(Math.Abs(sum - 200) < 0.01, "Summe Pool-Gewicht = 200 (" + sum + ")");
        Check((int)Call(t, "MinLevel", 'b') == 97 && (int)Call(t, "MinLevel", 'e') == 20 &&
              (int)Call(t, "MinLevel", 'm') == 43 && (int)Call(t, "MinLevel", 's') == 77, "Mindest-Quellstufen 20/43/77/97");
        Check(Math.Abs((float)Call(t, "TierWeight", 'e') - 2f) < 1e-6 && Math.Abs((float)Call(t, "TierWeight", 'b') - 0.5f) < 1e-6,
              "Stufengewichte e 2,0 / b 0,5");
    }

    static void T_LinesParse()
    {
        Call(Our("PovRefs"), "Resolve", new List<string>());
        MethodInfo parse = pov.GetType("PassiveTree.MiniJson", true).GetMethod("Parse", S);
        foreach (object d in OurDefs())
        {
            string json = (string)Get(d, "LinesJson");
            object o = null;
            try { o = parse.Invoke(null, new object[] { json }); }
            catch (Exception e) { Fail("JSON lesbar: " + Get(d, "Name") + ": " + Inner(e)); continue; }
            IList l = o as IList;
            if (l == null || l.Count == 0) Fail("JSON ist nicht leere Liste: " + Get(d, "Name") + ": " + json);
        }
        Check(true, "alle LinesJson geprueft");
    }
}
