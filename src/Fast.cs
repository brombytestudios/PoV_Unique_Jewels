// Gebundene Zugriffe auf PoV fuer die Werte-Rechnung (seit 1.0.3).
// 1.0.2 las in Radius.ModsIn je Zeile von Weg R alle Knoten des Baums per Reflection (FieldInfo.GetValue, Enum.ToString und
// MethodInfo.Invoke je Knoten): offline rund 5 ms und 1,1 MB je Zeile und Werte-Rechnung. Hier werden dieselben Felder und
// Methoden einmal als Delegaten gebunden (DynamicMethod). Gelesen und gerufen wird genau dasselbe wie vorher, nur ohne den
// Umweg; die Namen der Enum-Werte kommen aus einem Speicher, der sie beim ersten Mal mit Enum.ToString fuellt.
// Jede Gruppe prueft sich beim Binden gegen die Reflection (Probe). Laesst sich etwas nicht binden oder weicht die Probe ab,
// laeuft diese Gruppe weiter ueber Reflection wie in 1.0.2; State nennt den Grund.
// Reference = true schaltet alles auf den Weg von 1.0.2 (Vergleich im Offline-Test und in sfu_selftest).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using UnityEngine;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class Fast
    {
        internal static bool Reference;
        internal static string State = "nicht gebunden";

        static bool scanBound, loopBound, modBound, pushBound, rowsBound;
        static int stampRefs = -1, stampLook = -1;

        // Knoten und Zone
        static Func<object, long> cNodeSize;
        static Func<object, object, bool> cInside;
        static Func<object, string> cNodeId;
        static Func<object, bool> cNodeBroken;
        static Func<object, object> cNodeMods;
        // Die ganze Schleife ueber Tree.Nodes: (Dictionary, Zone, Maske der uebersprungenen Groessen, Ziel) -> Knoten im Radius
        static Action<object, object, long, List<object>> cLoop;
        static long skipMask;
        // Mod (geboxt)
        static Func<object, long> cModKey, cModForm;
        static Func<object, float> cModValue;
        static Func<object, Array> cModGates, cModOvers;
        static Func<Array, int, long> cSubjectAt;
        // StatSet.AddAll(new Mod[] { mod }), Progress.TreeRows, Progress.Boosted
        static Action<object, object> cPush;
        static Func<IList> cNewModList;
        static Func<object, IEnumerable> cTreeRows;
        static Func<object, object, float, IEnumerable> cBoosted;

        internal sealed class SizeInfo { public string Name; public bool Skip; public bool Notable; }
        static readonly string[] SkipSizes = { "Root", "Mastery", "Socket", "Portal", "Starter" };
        static readonly Dictionary<long, SizeInfo> sizes = new Dictionary<long, SizeInfo>();
        static readonly SizeInfo[] smallSizes = new SizeInfo[64];   // die ueblichen kleinen Enum-Werte ohne Dictionary

        // Namen von Enum-Werten: beim ersten Mal Enum.ToString, danach aus dem Speicher (derselbe Text)
        sealed class Names
        {
            readonly Type type;
            readonly Dictionary<long, string> map = new Dictionary<long, string>();
            internal Names(Type t) { type = t; }
            internal string Of(long v)
            {
                string s;
                if (!map.TryGetValue(v, out s)) { s = Enum.ToObject(type, v).ToString(); map[v] = s; }
                return s;
            }
        }
        static Names statNames, formNames, subjectNames, sizeNames;

        // Enum.Parse und Enum.IsDefined: Ergebnis je (Typ, Name) merken. Der geboxte Wert wird nur gelesen (Invoke, SetValue
        // und Array.SetValue kopieren ihn). Nur Erfolge werden gemerkt: ein unbekannter Name wirft jedes Mal wie bisher.
        static readonly Dictionary<Type, Dictionary<string, object>> parsed = new Dictionary<Type, Dictionary<string, object>>();
        static readonly Dictionary<Type, Dictionary<string, bool>> defined = new Dictionary<Type, Dictionary<string, bool>>();

        internal static object Parse(Type enumType, string name)
        {
            if (Reference) return Enum.Parse(enumType, name);
            Dictionary<string, object> d;
            if (!parsed.TryGetValue(enumType, out d)) parsed[enumType] = d = new Dictionary<string, object>();
            object v;
            if (name == null || !d.TryGetValue(name, out v)) { v = Enum.Parse(enumType, name); d[name] = v; }
            return v;
        }

        internal static bool IsDefined(Type enumType, string name)
        {
            if (Reference) return Enum.IsDefined(enumType, name);
            Dictionary<string, bool> d;
            if (!defined.TryGetValue(enumType, out d)) defined[enumType] = d = new Dictionary<string, bool>();
            bool v;
            if (name == null || !d.TryGetValue(name, out v)) { v = Enum.IsDefined(enumType, name); d[name] = v; }
            return v;
        }

        // ------------------------------------------------------------------ Schalter fuer die Aufrufer
        internal static bool Scan { get { Ensure(); return scanBound && !Reference; } }
        internal static bool Loop { get { Ensure(); return scanBound && loopBound && !Reference; } }
        internal static bool Mods { get { Ensure(); return modBound && !Reference; } }
        internal static bool Push { get { Ensure(); return pushBound && !Reference; } }
        internal static bool Rows { get { Ensure(); return rowsBound && !Reference; } }
        internal static bool Memo { get { return !Reference; } }

        // Bindet neu, sobald PovRefs oder Lookups neu aufgeloest wurden (im Spiel einmal beim Start)
        internal static void Ensure()
        {
            if (stampRefs == PovRefs.Stamp && stampLook == Lookups.Stamp) return;
            stampRefs = PovRefs.Stamp; stampLook = Lookups.Stamp;
            Bind();
        }

        // ------------------------------------------------------------------ Zugriffe (nur rufen, wenn der Schalter an ist)
        internal static SizeInfo SizeOf(object node)
        {
            long v = cNodeSize(node);
            SizeInfo si;
            if (v >= 0 && v < smallSizes.Length)
            {
                si = smallSizes[v];
                if (si == null) smallSizes[v] = si = MakeSize(sizeNames.Of(v));
                return si;
            }
            if (!sizes.TryGetValue(v, out si)) { si = MakeSize(sizeNames.Of(v)); sizes[v] = si; }
            return si;
        }

        internal static SizeInfo MakeSize(string name)
        {
            return new SizeInfo { Name = name, Skip = Array.IndexOf(SkipSizes, name) >= 0, Notable = name == "Notable" };
        }

        internal static bool Inside(object node, object zone) { return cInside(node, zone); }

        // Alle Knoten aus PoVs Tree.Nodes, die nicht null sind, deren Groesse nicht uebersprungen wird und die in der Zone
        // liegen (PoVs Jewels.Inside), in der Reihenfolge des Dictionary. Groessen ausserhalb der Maske (Enum-Wert unter 0
        // oder ab 64) werden hier nicht aussortiert: der Aufrufer prueft die Groesse jedes gelieferten Knotens noch einmal.
        internal static void CollectInside(object nodes, object zone, List<object> into) { cLoop(nodes, zone, skipMask, into); }
        internal static string NodeId(object node) { return cNodeId(node); }
        internal static bool HasBroken { get { return cNodeBroken != null; } }
        internal static bool NodeBroken(object node) { return cNodeBroken(node); }
        internal static object NodeMods(object node) { return cNodeMods(node); }

        internal static string KeyName(object mod) { return statNames.Of(cModKey(mod)); }
        internal static string FormName(object mod) { return formNames.Of(cModForm(mod)); }
        internal static float Value(object mod) { return cModValue(mod); }
        internal static Array Gates(object mod) { return cModGates(mod); }
        internal static Array Overs(object mod) { return cModOvers(mod); }
        internal static string SubjectName(Array overs, int i) { return subjectNames.Of(cSubjectAt(overs, i)); }

        internal static void PushMod(object stats, object boxedMod) { cPush(stats, boxedMod); }
        internal static IList NewModList() { return cNewModList(); }
        internal static bool HasTreeRows { get { return cTreeRows != null; } }
        internal static IEnumerable TreeRows(object typedList) { return cTreeRows(typedList); }
        internal static bool HasBoosted { get { return cBoosted != null; } }
        internal static IEnumerable Boosted(object node, object mods, float boost) { return cBoosted(node, mods, boost); }

        // ------------------------------------------------------------------ Binden
        static void Bind()
        {
            scanBound = loopBound = modBound = pushBound = rowsBound = false;
            cNodeBroken = null; cTreeRows = null; cBoosted = null; cLoop = null;
            sizes.Clear(); Array.Clear(smallSizes, 0, smallSizes.Length); parsed.Clear(); defined.Clear();
            unexpected = false;
            string scan = Try(BindScan);
            scanBound = scan == null;
            string loop = scanBound ? Try(BindLoop) : "ohne Knoten-Felder";
            string mods = Try(BindMods), push = Try(BindPush), rows = Try(BindRows);
            loopBound = loop == null; modBound = mods == null; pushBound = push == null; rowsBound = rows == null;
            State = "Gebundene Zugriffe: Knoten-Felder " + Word(scan) + ", Knoten-Schleife " + Word(loop) + ", Mod-Felder " + Word(mods) +
                    ", Uebergabe an PoV " + Word(push) + ", Knotenzeilen " + Word(rows);
            // Fehlt eine PoV-Stelle, steht das schon in der Meldung von PovRefs/Lookups. Scheitert aber das Binden selbst
            // oder weicht eine Probe ab, soll das im Log auffallen: der Teil rechnet dann richtig, aber langsam wie 1.0.2.
            if (unexpected) PoVUniqueJewelsPlugin.WarnOnce("fast:" + State, State + " - der betroffene Teil laeuft ueber Reflection wie 1.0.2.");
            else PoVUniqueJewelsPlugin.Note(State);
        }

        static bool unexpected;

        static string Word(string why) { return why == null ? "an" : "aus (" + why + ")"; }

        static string Try(Action a)
        {
            try { a(); return null; }
            catch (Exception e)
            {
                while (e.InnerException != null) e = e.InnerException;
                if (!(e is MissingMemberException)) unexpected = true;
                return e.GetType().Name + ": " + e.Message;
            }
        }

        static void Need(object o, string what) { if (o == null) throw new MissingMemberException(what + " fehlt"); }
        static void Same(bool ok, string what) { if (!ok) throw new InvalidOperationException("Probe weicht ab: " + what); }

        static void BindScan()
        {
            Need(PovRefs.tNode, "Node"); Need(PovRefs.tZone, "Zone"); Need(PovRefs.fNodeSize, "Node.Size"); Need(PovRefs.fNodePos, "Node.Pos");
            Need(PovRefs.fNodeId, "Node.Id"); Need(PovRefs.fNodeMods, "Node.Mods"); Need(PovRefs.mInside, "Jewels.Inside");
            Type tNode = PovRefs.tNode, tZone = PovRefs.tZone;
            if (tNode.IsValueType || !tZone.IsValueType) throw new NotSupportedException("Node/Zone anders als erwartet");
            if (!PovRefs.fNodeSize.FieldType.IsEnum || PovRefs.fNodePos.FieldType != typeof(Vector2) || !PovRefs.mInside.IsStatic)
                throw new NotSupportedException("Node.Size/Node.Pos/Jewels.Inside anders als erwartet");
            Func<object, long> size = GetLong("NodeSize", tNode, PovRefs.fNodeSize);
            Func<object, string> id = Get<string>("NodeId", tNode, PovRefs.fNodeId);
            Func<object, object> mods = Get<object>("NodeMods", tNode, PovRefs.fNodeMods);
            Func<object, bool> broken = null;
            if (Lookups.NodeBroken != null) broken = Get<bool>("NodeBroken", tNode, Lookups.NodeBroken);
            MethodInfo inside = PovRefs.mInside;
            FieldInfo fPos = PovRefs.fNodePos;
            Func<object, object, bool> ins = (Func<object, object, bool>)Emit("Inside", typeof(Func<object, object, bool>), typeof(bool),
                new[] { typeof(object), typeof(object) }, il =>
                {
                    il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tNode); il.Emit(OpCodes.Ldfld, fPos);
                    il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Unbox_Any, tZone);
                    il.Emit(OpCodes.Call, inside);
                    il.Emit(OpCodes.Ret);
                });
            Names names = new Names(PovRefs.fNodeSize.FieldType);

            // Probe: ein leerer Knoten und eine Zone von Hand, gebunden gegen Reflection
            object node = FormatterServices.GetUninitializedObject(tNode);
            Array sizeValues = Enum.GetValues(PovRefs.fNodeSize.FieldType);
            object zone = Activator.CreateInstance(tZone);
            FieldInfo zc = tZone.GetField("Center"), zr = tZone.GetField("Radius");
            Need(zc, "Zone.Center"); Need(zr, "Zone.Radius");
            PovRefs.fNodeId.SetValue(node, "sfu-probe");
            float[] radius = { 10f, 2f, 5f };
            for (int i = 0; i < sizeValues.Length; i++)
            {
                PovRefs.fNodeSize.SetValue(node, sizeValues.GetValue(i));
                PovRefs.fNodePos.SetValue(node, new Vector2(3f + i, 4f));
                zc.SetValue(zone, new Vector2(i, 0f));
                zr.SetValue(zone, radius[i % radius.Length]);
                Same(names.Of(size(node)) == PovRefs.fNodeSize.GetValue(node).ToString(), "Node.Size");
                Vector2 pos = (Vector2)PovRefs.fNodePos.GetValue(node);
                Same(ins(node, zone) == (bool)inside.Invoke(null, new[] { (object)pos, zone }), "Jewels.Inside");
            }
            Same(id(node) == (string)PovRefs.fNodeId.GetValue(node), "Node.Id");
            Same(ReferenceEquals(mods(node), PovRefs.fNodeMods.GetValue(node)), "Node.Mods");
            if (broken != null)
            {
                Same(broken(node) == (bool)Lookups.NodeBroken.GetValue(node), "Node.Broken");
                Lookups.NodeBroken.SetValue(node, true);
                Same(broken(node), "Node.Broken gesetzt");
            }
            cNodeSize = size; cNodeId = id; cNodeMods = mods; cNodeBroken = broken; cInside = ins; sizeNames = names;
        }

        // Nach BindScan: die Schleife ueber Dictionary<string, Node>.Values als ein Aufruf
        static void BindLoop()
        {
            Need(PovRefs.fTreeNodes, "Tree.Nodes");
            Type tNode = PovRefs.tNode, tZone = PovRefs.tZone, tSize = PovRefs.fNodeSize.FieldType;
            Type tDict = typeof(Dictionary<,>).MakeGenericType(typeof(string), tNode);
            if (PovRefs.fTreeNodes.FieldType != tDict) throw new NotSupportedException("Tree.Nodes ist kein Dictionary<string, Node>");
            if (Enum.GetUnderlyingType(tSize) != typeof(int)) throw new NotSupportedException("NodeSize ist kein int");
            MethodInfo getValues = tDict.GetProperty("Values").GetGetMethod();
            Type tValues = getValues.ReturnType;
            MethodInfo getEnum = tValues.GetMethod("GetEnumerator", Type.EmptyTypes);
            Need(getEnum, "ValueCollection.GetEnumerator");
            Type tEnum = getEnum.ReturnType;
            MethodInfo moveNext = tEnum.GetMethod("MoveNext", Type.EmptyTypes);
            PropertyInfo current = tEnum.GetProperty("Current");
            MethodInfo getCurrent = current != null ? current.GetGetMethod() : null;
            MethodInfo add = typeof(List<object>).GetMethod("Add", new[] { typeof(object) });
            Need(moveNext, "Enumerator.MoveNext"); Need(getCurrent, "Enumerator.Current"); Need(add, "List.Add");
            if (!tEnum.IsValueType || getCurrent.ReturnType != tNode) throw new NotSupportedException("Enumerator anders als erwartet");
            FieldInfo fSize = PovRefs.fNodeSize, fPos = PovRefs.fNodePos;
            MethodInfo inside = PovRefs.mInside;
            Action<object, object, long, List<object>> loop = (Action<object, object, long, List<object>>)Emit("Collect",
                typeof(Action<object, object, long, List<object>>), typeof(void),
                new[] { typeof(object), typeof(object), typeof(long), typeof(List<object>) }, il =>
                {
                    LocalBuilder e = il.DeclareLocal(tEnum), n = il.DeclareLocal(tNode), size = il.DeclareLocal(typeof(int)), z = il.DeclareLocal(tZone);
                    Label next = il.DefineLabel(), body = il.DefineLabel(), check = il.DefineLabel();
                    il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Unbox_Any, tZone); il.Emit(OpCodes.Stloc, z);
                    il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tDict); il.Emit(OpCodes.Callvirt, getValues);
                    il.Emit(OpCodes.Callvirt, getEnum); il.Emit(OpCodes.Stloc, e);
                    il.Emit(OpCodes.Br, next);
                    il.MarkLabel(body);
                    il.Emit(OpCodes.Ldloca, e); il.Emit(OpCodes.Call, getCurrent); il.Emit(OpCodes.Stloc, n);
                    il.Emit(OpCodes.Ldloc, n); il.Emit(OpCodes.Brfalse, next);                      // null: weiter
                    il.Emit(OpCodes.Ldloc, n); il.Emit(OpCodes.Ldfld, fSize); il.Emit(OpCodes.Stloc, size);
                    il.Emit(OpCodes.Ldloc, size); il.Emit(OpCodes.Ldc_I4, 64); il.Emit(OpCodes.Bge_Un, check);   // ausserhalb der Maske: nicht aussortieren
                    il.Emit(OpCodes.Ldarg_2); il.Emit(OpCodes.Ldloc, size); il.Emit(OpCodes.Shr);
                    il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Conv_I8); il.Emit(OpCodes.And);
                    il.Emit(OpCodes.Brtrue, next);                                                  // uebersprungene Groesse: weiter
                    il.MarkLabel(check);
                    il.Emit(OpCodes.Ldloc, n); il.Emit(OpCodes.Ldfld, fPos); il.Emit(OpCodes.Ldloc, z); il.Emit(OpCodes.Call, inside);
                    il.Emit(OpCodes.Brfalse, next);                                                 // nicht in der Zone: weiter
                    il.Emit(OpCodes.Ldarg_3); il.Emit(OpCodes.Ldloc, n); il.Emit(OpCodes.Callvirt, add);
                    il.MarkLabel(next);
                    il.Emit(OpCodes.Ldloca, e); il.Emit(OpCodes.Call, moveNext); il.Emit(OpCodes.Brtrue, body);
                    il.Emit(OpCodes.Ret);
                });
            long mask = 0;
            foreach (object v in Enum.GetValues(tSize))
            {
                long l = Convert.ToInt64(v);
                if (l >= 0 && l < 64 && MakeSize(sizeNames.Of(l)).Skip) mask |= 1L << (int)l;
            }

            // Probe: ein kleines Dictionary mit jeder Groesse innerhalb und ausserhalb einer Zone und einem leeren Eintrag;
            // die Schleife muss dieselben Knoten in derselben Reihenfolge liefern wie die Pruefung je Knoten per Reflection
            IDictionary dict = (IDictionary)Activator.CreateInstance(tDict);
            object zone = Activator.CreateInstance(tZone);
            tZone.GetField("Center").SetValue(zone, new Vector2(100f, -50f));
            tZone.GetField("Radius").SetValue(zone, 30f);
            Array sizeValues = Enum.GetValues(tSize);
            int k = 0;
            for (int round = 0; round < 3; round++)
                foreach (object sv in sizeValues)
                {
                    object node = FormatterServices.GetUninitializedObject(tNode);
                    fSize.SetValue(node, sv);
                    fPos.SetValue(node, round == 0 ? new Vector2(110f, -40f) : round == 1 ? new Vector2(100f, -20f) : new Vector2(160f, -50f));
                    dict["p" + (k++)] = node;
                    if (k == 5) dict["leer"] = null;
                }
            List<object> got = new List<object>(), want = new List<object>();
            loop(dict, zone, mask, got);
            foreach (object node in dict.Values)
            {
                if (node == null) continue;
                if (MakeSize(fSize.GetValue(node).ToString()).Skip) continue;
                Vector2 pos = (Vector2)fPos.GetValue(node);
                if (!(bool)inside.Invoke(null, new[] { (object)pos, zone })) continue;
                want.Add(node);
            }
            Same(got.Count == want.Count && want.Count > 0, "Knoten-Schleife (" + got.Count + " statt " + want.Count + ")");
            for (int i = 0; i < want.Count; i++) Same(ReferenceEquals(got[i], want[i]), "Knoten-Schleife, Reihenfolge");
            cLoop = loop; skipMask = mask;
        }

        static void BindMods()
        {
            Need(PovRefs.tMod, "Mod"); Need(PovRefs.tStat, "Stat"); Need(PovRefs.tForm, "Form"); Need(PovRefs.tSubject, "Subject");
            Need(PovRefs.fModForm, "Mod.Form"); Need(PovRefs.fModOvers, "Mod.Overs");
            Type tMod = PovRefs.tMod;
            FieldInfo fKey = tMod.GetField("Key"), fValue = tMod.GetField("Value"), fGates = tMod.GetField("Gates");
            Need(fKey, "Mod.Key"); Need(fValue, "Mod.Value"); Need(fGates, "Mod.Gates");
            Type tSubjects = PovRefs.tSubject.MakeArrayType();
            if (!tMod.IsValueType || fKey.FieldType != PovRefs.tStat || PovRefs.fModForm.FieldType != PovRefs.tForm || fValue.FieldType != typeof(float) ||
                PovRefs.fModOvers.FieldType != tSubjects || !fGates.FieldType.IsArray)
                throw new NotSupportedException("Mod anders als erwartet");
            Func<object, long> key = GetLong("ModKey", tMod, fKey), form = GetLong("ModForm", tMod, PovRefs.fModForm);
            Func<object, float> value = Get<float>("ModValue", tMod, fValue);
            Func<object, Array> gates = Get<Array>("ModGates", tMod, fGates), overs = Get<Array>("ModOvers", tMod, PovRefs.fModOvers);
            Type tSubject = PovRefs.tSubject;
            Func<Array, int, long> at = (Func<Array, int, long>)Emit("SubjectAt", typeof(Func<Array, int, long>), typeof(long),
                new[] { typeof(Array), typeof(int) }, il =>
                {
                    il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tSubjects);
                    il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldelem, tSubject);
                    il.Emit(Unsigned(Enum.GetUnderlyingType(tSubject)) ? OpCodes.Conv_U8 : OpCodes.Conv_I8);
                    il.Emit(OpCodes.Ret);
                });
            Names sn = new Names(PovRefs.tStat), fn = new Names(PovRefs.tForm), un = new Names(tSubject);

            // Probe: Mods mit verschiedenen Werten, gebunden gegen Reflection
            Array stats = Enum.GetValues(PovRefs.tStat), forms = Enum.GetValues(PovRefs.tForm), subjects = Enum.GetValues(tSubject);
            for (int i = 0; i < 6; i++)
            {
                object mod = Activator.CreateInstance(tMod);
                fKey.SetValue(mod, stats.GetValue((i * 131 + 1) % stats.Length));
                PovRefs.fModForm.SetValue(mod, forms.GetValue(i % forms.Length));
                fValue.SetValue(mod, 1.25f * i - 0.3f);
                Array o = null;
                if (i % 3 != 0)
                {
                    o = Array.CreateInstance(tSubject, i % 3);
                    for (int k = 0; k < o.Length; k++) o.SetValue(subjects.GetValue((i * 37 + k * 11) % subjects.Length), k);
                    PovRefs.fModOvers.SetValue(mod, o);
                }
                if (i % 2 == 1) fGates.SetValue(mod, Array.CreateInstance(fGates.FieldType.GetElementType(), i % 4 == 1 ? 0 : 1));
                Same(sn.Of(key(mod)) == fKey.GetValue(mod).ToString(), "Mod.Key");
                Same(fn.Of(form(mod)) == PovRefs.fModForm.GetValue(mod).ToString(), "Mod.Form");
                Same(value(mod).Equals((float)fValue.GetValue(mod)), "Mod.Value");
                Same(ReferenceEquals(gates(mod), fGates.GetValue(mod)), "Mod.Gates");
                Same(ReferenceEquals(overs(mod), PovRefs.fModOvers.GetValue(mod)), "Mod.Overs");
                if (o != null)
                    for (int k = 0; k < o.Length; k++) Same(un.Of(at(o, k)) == o.GetValue(k).ToString(), "Subject");
            }
            cModKey = key; cModForm = form; cModValue = value; cModGates = gates; cModOvers = overs; cSubjectAt = at;
            statNames = sn; formNames = fn; subjectNames = un;
        }

        static void BindPush()
        {
            Need(PovRefs.tMod, "Mod"); Need(PovRefs.tStatSet, "StatSet"); Need(PovRefs.mAddAllMods, "StatSet.AddAll");
            Type tMod = PovRefs.tMod, tStatSet = PovRefs.tStatSet;
            MethodInfo addAll = PovRefs.mAddAllMods;
            if (addAll.IsStatic || tStatSet.IsValueType) throw new NotSupportedException("StatSet.AddAll anders als erwartet");
            Action<object, object> push = (Action<object, object>)Emit("Push", typeof(Action<object, object>), typeof(void),
                new[] { typeof(object), typeof(object) }, il =>
                {
                    il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tStatSet);
                    il.Emit(OpCodes.Ldc_I4_1); il.Emit(OpCodes.Newarr, tMod);
                    il.Emit(OpCodes.Dup); il.Emit(OpCodes.Ldc_I4_0);
                    il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Unbox_Any, tMod);
                    il.Emit(OpCodes.Stelem, tMod);
                    il.Emit(addAll.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, addAll);
                    if (addAll.ReturnType != typeof(void)) il.Emit(OpCodes.Pop);
                    il.Emit(OpCodes.Ret);
                });
            // Probe: in zwei frische StatSets denselben Mod, einmal gebunden und einmal per Reflection; beide muessen danach
            // dieselbe Summe fuer die Stat des Mods liefern (laesst sich die Summe nicht lesen, genuegt der Aufruf ohne Ausnahme)
            object a = Activator.CreateInstance(tStatSet, true), b = Activator.CreateInstance(tStatSet, true);
            object mod = Activator.CreateInstance(tMod);
            FieldInfo fValue = tMod.GetField("Value");
            if (fValue != null) fValue.SetValue(mod, 0.5f);
            push(a, mod);
            Array arr = Array.CreateInstance(tMod, 1);
            arr.SetValue(mod, 0);
            addAll.Invoke(b, new object[] { arr });
            MethodInfo sum = PovRefs.tStat != null ? tStatSet.GetMethod("Sum", new[] { PovRefs.tStat }) : null;
            FieldInfo fKey = tMod.GetField("Key");
            if (sum != null && fKey != null)
            {
                object stat = fKey.GetValue(mod);
                Same(((float)sum.Invoke(a, new[] { stat })).Equals((float)sum.Invoke(b, new[] { stat })), "StatSet.AddAll");
            }
            cPush = push;
        }

        static void BindRows()
        {
            Need(PovRefs.tMod, "Mod"); Need(PovRefs.tNode, "Node");
            Type tMod = PovRefs.tMod, tNode = PovRefs.tNode;
            Type tList = typeof(List<>).MakeGenericType(tMod), tSeq = typeof(IEnumerable<>).MakeGenericType(tMod);
            ConstructorInfo ctor = tList.GetConstructor(Type.EmptyTypes);
            Need(ctor, "List<Mod>()");
            Func<IList> newList = (Func<IList>)Emit("NewModList", typeof(Func<IList>), typeof(IList), Type.EmptyTypes, il =>
            {
                il.Emit(OpCodes.Newobj, ctor);
                il.Emit(OpCodes.Ret);
            });
            Same(newList().GetType() == tList, "List<Mod>");
            Func<object, IEnumerable> rows = null;
            MethodInfo tr = Lookups.TreeRows;
            if (tr != null)
            {
                ParameterInfo[] p = tr.GetParameters();
                if (!tr.IsStatic || p.Length != 1 || p[0].ParameterType != tSeq || !typeof(IEnumerable).IsAssignableFrom(tr.ReturnType))
                    throw new NotSupportedException("Progress.TreeRows anders als erwartet");
                rows = (Func<object, IEnumerable>)Emit("TreeRows", typeof(Func<object, IEnumerable>), typeof(IEnumerable), new[] { typeof(object) }, il =>
                {
                    il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tSeq);
                    il.Emit(OpCodes.Call, tr);
                    il.Emit(OpCodes.Ret);
                });
            }
            Func<object, object, float, IEnumerable> boosted = null;
            MethodInfo bo = Lookups.Boosted;
            if (bo != null)
            {
                ParameterInfo[] p = bo.GetParameters();
                if (!bo.IsStatic || p.Length != 3 || p[0].ParameterType != tNode || p[1].ParameterType != tSeq || p[2].ParameterType != typeof(float) ||
                    !typeof(IEnumerable).IsAssignableFrom(bo.ReturnType))
                    throw new NotSupportedException("Progress.Boosted anders als erwartet");
                boosted = (Func<object, object, float, IEnumerable>)Emit("Boosted", typeof(Func<object, object, float, IEnumerable>), typeof(IEnumerable),
                    new[] { typeof(object), typeof(object), typeof(float) }, il =>
                    {
                        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, tNode);
                        il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Castclass, tSeq);
                        il.Emit(OpCodes.Ldarg_2);
                        il.Emit(OpCodes.Call, bo);
                        il.Emit(OpCodes.Ret);
                    });
            }
            cNewModList = newList; cTreeRows = rows; cBoosted = boosted;
        }

        // ------------------------------------------------------------------ IL
        static Delegate Emit(string name, Type delegateType, Type ret, Type[] args, Action<ILGenerator> body)
        {
            DynamicMethod dm = new DynamicMethod("SFU_" + name, ret, args, typeof(Fast).Module, true);
            body(dm.GetILGenerator());
            return dm.CreateDelegate(delegateType);
        }

        static bool Unsigned(Type t)
        {
            return t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(byte) || t == typeof(char);
        }

        static void LoadField(ILGenerator il, Type owner, FieldInfo f)
        {
            if (f.IsStatic || !f.DeclaringType.IsAssignableFrom(owner)) throw new NotSupportedException("Feld " + f.Name + " passt nicht zu " + owner.Name);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(owner.IsValueType ? OpCodes.Unbox : OpCodes.Castclass, owner);
            il.Emit(OpCodes.Ldfld, f);
        }

        // Enum- oder Ganzzahl-Feld als long
        static Func<object, long> GetLong(string name, Type owner, FieldInfo f)
        {
            Type u = f.FieldType.IsEnum ? Enum.GetUnderlyingType(f.FieldType) : f.FieldType;
            if (!u.IsPrimitive || u == typeof(float) || u == typeof(double) || u == typeof(bool))
                throw new NotSupportedException("Feld " + f.Name + " ist keine Ganzzahl");
            return (Func<object, long>)Emit(name, typeof(Func<object, long>), typeof(long), new[] { typeof(object) }, il =>
            {
                LoadField(il, owner, f);
                il.Emit(Unsigned(u) ? OpCodes.Conv_U8 : OpCodes.Conv_I8);
                il.Emit(OpCodes.Ret);
            });
        }

        // Feld mit genau dem Typ T, oder ein Verweis-Feld als Basistyp T (object, Array)
        static Func<object, T> Get<T>(string name, Type owner, FieldInfo f)
        {
            bool exact = f.FieldType == typeof(T);
            bool upcast = !f.FieldType.IsValueType && !typeof(T).IsValueType && typeof(T).IsAssignableFrom(f.FieldType);
            if (!exact && !upcast) throw new NotSupportedException("Feld " + f.Name + " ist kein " + typeof(T).Name);
            return (Func<object, T>)Emit(name, typeof(Func<object, T>), typeof(T), new[] { typeof(object) }, il =>
            {
                LoadField(il, owner, f);
                il.Emit(OpCodes.Ret);
            });
        }
    }
}
