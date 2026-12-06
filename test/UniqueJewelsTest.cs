// Offline-Pruefung von PoV Unique Jewels unter .NET Framework statt Unity-Mono (Muster: PoVClusterJewels\test\TreeTest7.cs).
// Laedt PoV (7.0.2 oder 7.2.1), optional PoV Cluster Jewels, dann unsere DLL, und ruft die Plugin-Teile per Reflection auf.
// Bau und Aufruf: test\Run-Test.ps1 (x64, .NET Framework 4).
// Aufruf: UniqueJewelsTest.exe "<dirs;...>" <PathOfValheiman.dll> <PoVUniqueJewels.dll> [<PoVClusterJewels.dll>|-] [<Filter,...>]
// Ergebnis je Test: "  ok", "  FAIL" oder "  SKIP <Grund>" (SKIP heisst: offline nicht pruefbar, gehoert in den Spiel-Selbsttest).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Logging;

static partial class UniqueJewelsTest
{
    static string[] dirs;
    static Assembly pov, our, cluster;
    static readonly List<string> errors = new List<string>();
    static readonly List<string> skips = new List<string>();
    static readonly List<string> warnings = new List<string>();
    const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static int Main(string[] a)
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
        try
        {
            pov = Assembly.LoadFrom(a[1]);
            if (a.Length > 3 && a[3] != "-") cluster = Assembly.LoadFrom(a[3]);
            our = Assembly.LoadFrom(a[2]);
            string[] filter = a.Length > 4 ? a[4].Split(',') : new[] { "*" };
            SetupLogs();
            int ran = 0;
            foreach (MethodInfo m in typeof(UniqueJewelsTest).GetMethods(S))
            {
                if (!m.Name.StartsWith("T_")) continue;
                string name = m.Name.Substring(2);
                if (!Matches(filter, name)) continue;
                ran++;
                System.Console.WriteLine("== " + name);
                try { m.Invoke(null, null); }
                catch (TargetInvocationException e) { Fail(name + ": Ausnahme " + Inner(e)); System.Console.WriteLine("    STACK " + Deepest(e).StackTrace); }
                catch (Exception e) { Fail(name + ": Ausnahme " + Inner(e)); }
            }
            System.Console.WriteLine("ERGEBNIS: " + ran + " Tests, " + errors.Count + " FAIL, " + skips.Count + " SKIP, " +
                                     warnings.Count + " Warnungen im Log");
            foreach (string e in errors) System.Console.WriteLine("FAIL " + e);
            foreach (string s in skips) System.Console.WriteLine("SKIP " + s);
            return errors.Count == 0 && ran > 0 ? 0 : 1;
        }
        catch (Exception e) { System.Console.WriteLine("FEHLER " + e); return 2; }
    }

    static bool Matches(string[] filter, string name)
    {
        foreach (string f in filter)
        {
            string rx = "^" + Regex.Escape(f.Trim()).Replace("\\*", ".*") + "$";
            if (Regex.IsMatch(name, rx)) return true;
        }
        return false;
    }

    static Exception Deepest(Exception e) { while (e.InnerException != null) e = e.InnerException; return e; }

    static string Inner(Exception e)
    {
        while (e.InnerException != null) e = e.InnerException;
        return e.GetType().Name + ": " + e.Message;
    }

    static void Check(bool ok, string what)
    {
        System.Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
        if (!ok) errors.Add(what);
    }

    static void Fail(string what) { Check(false, what); }

    static void Skip(string what, string why)
    {
        System.Console.WriteLine("  SKIP " + what + ": " + why);
        skips.Add(what + ": " + why);
    }

    static void SetupLogs()
    {
        ManualLogSource src = new ManualLogSource("SFU");
        src.LogEvent += (s, e) =>
        {
            System.Console.WriteLine("    [" + e.Level + "] " + e.Data);
            if (e.Level == LogLevel.Warning || e.Level == LogLevel.Error) warnings.Add(e.Data.ToString());
        };
        Type plug = our.GetType("Senfdeckel.PoVUniqueJewels.PoVUniqueJewelsPlugin", true);
        plug.GetField("Log", S).SetValue(null, src);
        Type povPlugin = pov.GetType("PassiveTree.Plugin", false);
        FieldInfo povLog = povPlugin != null ? povPlugin.GetField("Log", S) : null;
        if (povLog != null) povLog.SetValue(null, new ManualLogSource("PoV"));
    }

    static Type Our(string name) { return our.GetType("Senfdeckel.PoVUniqueJewels." + name, true); }

    static object Call(Type t, string method, params object[] args)
    {
        MethodInfo m = t.GetMethod(method, S);
        if (m == null) throw new MissingMethodException(t.Name + "." + method);
        return m.Invoke(null, args);
    }

    // ------------------------------------------------------------------ Task 1

    static void T_RefsResolve()
    {
        List<string> missing = new List<string>();
        bool ok = (bool)Call(Our("PovRefs"), "Resolve", missing);
        Check(ok, "PovRefs.Resolve == true");
        Check(missing.Count == 0, "keine fehlenden PoV-Member" + (missing.Count > 0 ? ": " + string.Join(", ", missing.ToArray()) : ""));
        object v = Call(Our("PovRefs"), "PovVersion");
        Check(v != null && ((System.Version)v).Major >= 7, "PoV-Version >= 7 (" + v + ")");
    }
}
