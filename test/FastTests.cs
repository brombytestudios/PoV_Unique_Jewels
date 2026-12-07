// 1.0.3: gebundene Zugriffe (Fast.cs), Merker je Werte-Rechnung (Radius.BeginPass/EndPass) und Sockets.
// Dass die Werte gleich bleiben wie in 1.0.2, prueft test\vergleich\Run-Vergleich.ps1 (eigener Prozess je Stand).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

static partial class UniqueJewelsTest
{
    static string FastState()
    {
        Type f = Our("Fast");
        Call(f, "Ensure");
        return (string)f.GetField("State", S).GetValue(null);
    }

    // Alle fuenf Gruppen lassen sich gegen diese PoV-Version binden, und jede Probe gegen die Reflection stimmt
    static void T_FastBindsAll()
    {
        EnsureRegistered();
        string st = FastState();
        Check(st.StartsWith("Gebundene Zugriffe:") && !st.Contains("aus"), "alle Gruppen gebunden: " + st);
        foreach (string prop in new[] { "Scan", "Loop", "Mods", "Push", "Rows" })
            Check((bool)Our("Fast").GetProperty(prop, S).GetValue(null, null), "Fast." + prop + " an");
    }

    // Fehlt eine PoV-Stelle, bleibt nur die betroffene Gruppe aus (ohne Ausnahme, ohne Warnung); nach dem naechsten Resolve
    // wird neu gebunden
    static void T_FastFallbackWhenMissing()
    {
        EnsureRegistered();
        Type pr = Our("PovRefs");
        HashSet<string> pretend = (HashSet<string>)pr.GetField("Pretend", S).GetValue(null);
        int warnBefore = warnings.Count;
        pretend.Add("Jewels.Inside(2)");
        try
        {
            Call(pr, "Resolve", new List<string>());
            string st = FastState();
            Check(st.Contains("Knoten-Felder aus (MissingMemberException") && st.Contains("Knoten-Schleife aus"), "Knoten-Gruppen aus: " + st);
            Check(st.Contains("Mod-Felder an") && st.Contains("Uebergabe an PoV an"), "die anderen Gruppen bleiben an");
            Check(!(bool)Our("Fast").GetProperty("Scan", S).GetValue(null, null), "Fast.Scan aus");
            Check(warnings.Count == warnBefore, "eine fehlende PoV-Stelle gibt hier keine zusaetzliche Warnung");
        }
        finally
        {
            pretend.Clear();
            Call(pr, "Resolve", new List<string>());
        }
        string again = FastState();
        Check(!again.Contains("aus"), "nach dem naechsten Resolve wieder alles gebunden: " + again);
    }

    static object MemoCtx(object zone)
    {
        return Activator.CreateInstance(Our("EffectContext"), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null,
                                        new object[] { NewStatSet(), fakeProgress, null, zone, "test-socket" }, null);
    }

    static object MemoZone(float radius)
    {
        object zone = Activator.CreateInstance(PT("Jewels+Zone"));
        PT("Jewels+Zone").GetField("Center").SetValue(zone, Vector2.zero);
        PT("Jewels+Zone").GetField("Radius").SetValue(zone, radius);
        PT("Jewels+Zone").GetField("Socket").SetValue(zone, "test-socket");
        return zone;
    }

    // Der Merker gilt nur innerhalb einer Werte-Rechnung und nur fuer dasselbe Zonen-Objekt
    static void T_MemoOnlyWithinPass()
    {
        RunR(0f, With(A("sfu.quench-str", 2), StrNodes()));   // Baum mit n1..n4, Overrides, BeginPass
        Type r = Our("Radius");
        object zone = MemoZone(500f);
        object ctx = MemoCtx(zone);
        Call(r, "BeginPass");
        IList a = (IList)Call(r, "ModsIn", ctx), b = (IList)Call(r, "ModsIn", ctx);
        Check(ReferenceEquals(a, b) && a.Count == 3, "zweiter Aufruf in derselben Werte-Rechnung: dieselbe Liste (" + a.Count + " Knoten-Mods)");
        IList other = (IList)Call(r, "ModsIn", MemoCtx(MemoZone(500f)));
        Check(!ReferenceEquals(a, other) && other.Count == 3, "anderes Zonen-Objekt: eigener Durchlauf");

        // PoV aendert Knoten an Ort und Stelle (NornOracle.Convert macht aus einem Knoten ein Portal): in der naechsten
        // Werte-Rechnung muss das ankommen
        IDictionary nodes = (IDictionary)PT("Tree").GetField("Nodes", S).GetValue(null);
        PT("Node").GetField("Size").SetValue(nodes["n1"], Enum.Parse(PT("NodeSize"), "Portal"));
        PT("Node").GetField("Pos").SetValue(nodes["n3"], new Vector2(50f, 0f));   // n3 lag ausserhalb
        Call(r, "BeginPass");
        IList c = (IList)Call(r, "ModsIn", ctx);
        List<string> ids = new List<string>();
        foreach (object m in c) ids.Add((string)m.GetType().GetField("NodeId").GetValue(m));
        Check(!ReferenceEquals(a, c) && string.Join(",", ids.ToArray()) == "n2,n3,n4", "nach BeginPass neu gesammelt: " + string.Join(",", ids.ToArray()));

        Call(r, "EndPass");
        IList d = (IList)Call(r, "ModsIn", ctx), e = (IList)Call(r, "ModsIn", ctx);
        Check(!ReferenceEquals(d, e) && d.Count == e.Count, "nach EndPass merkt sich ModsIn nichts");
    }

    // Referenz-Schalter: Reflection wie 1.0.2, ohne Merker, mit demselben Ergebnis
    static void T_FastReferenceSame()
    {
        RunR(0.5f, With(A("sfu.attr-str-to-int", 1), StrNodes()));
        Type r = Our("Radius");
        object zone = MemoZone(500f);
        object[] argsFast = { fakeProgress, zone, false, 0 }, argsRef = { fakeProgress, zone, true, 0 };
        MethodInfo describe = r.GetMethod("Describe", S);
        string f = (string)describe.Invoke(null, argsFast), g = (string)describe.Invoke(null, argsRef);
        Check(f == g && (int)argsFast[3] == 3 && f.Contains("|a-|AttrStrength|Native|") || f == g && f.Contains("|a-|AttrMight|Native|"),
              "gebunden = Referenz (" + argsFast[3] + " Knoten-Mods)");
        Check(!(bool)Our("Fast").GetField("Reference", S).GetValue(null), "Referenz-Schalter danach wieder aus");
        Our("Fast").GetField("Reference", S).SetValue(null, true);
        try
        {
            Call(r, "BeginPass");
            object ctx = MemoCtx(zone);
            Check(!ReferenceEquals(Call(r, "ModsIn", ctx), Call(r, "ModsIn", ctx)), "im Referenz-Modus kein Merker");
        }
        finally { Our("Fast").GetField("Reference", S).SetValue(null, false); Call(r, "EndPass"); }
    }

    // Sockets liest die zwei Felder von PoVs Tupel (Sockel, Juwel)
    static void T_SocketsTuple()
    {
        Type vt = Type.GetType("System.ValueTuple`2");
        if (vt == null) { Skip("Sockets-Tupel", "System.ValueTuple`2 in dieser Laufzeit nicht da"); return; }
        object gem = new object();
        object entry = Activator.CreateInstance(vt.MakeGenericType(typeof(string), typeof(object)), "sockel-7", gem);
        Type s = Our("Sockets");
        Check((string)Call(s, "SocketOf", entry) == "sockel-7" && ReferenceEquals(Call(s, "GemOf", entry), gem), "Sockel und Juwel aus dem Tupel");
        object entry2 = Activator.CreateInstance(vt.MakeGenericType(typeof(string), typeof(string)), "s2", "g2");
        Check((string)Call(s, "SocketOf", entry2) == "s2" && (string)Call(s, "GemOf", entry2) == "g2", "anderer Tupel-Typ wird neu gebunden");
    }
}
