// Weg R: Werte im Radius des Juwels. Grundlage sind die Mods der Knoten in der Zone (PoVs Tree.Nodes, Jewels.Inside),
// verstaerkt wie bei PoV (Progress.Boosted mit Jewels.BoostOf). Umwandlungen heben den Knotenwert mit einem negierten Mod
// auf und schreiben ihn umgewandelt neu. Jeder Knoten-Mod wird je Neuberechnung nur einmal umgewandelt, jedes Notable nur von
// einem Juwel ersetzt (BeginPass). Knoten wie PoVs AddNodeStats: zerbrochene und stumme fehlen, gewaehrte zaehlen als zugeteilt.
// Seit 1.0.3: der Durchlauf ueber alle Knoten nutzt gebundene Zugriffe (Fast.cs) statt Reflection je Knoten, und die
// Knoten-Mods einer Zone werden je Werte-Rechnung nur einmal gesammelt (Merker von BeginPass bis EndPass). Ueber mehrere
// Werte-Rechnungen wird nichts gemerkt: PoV aendert Groesse und Lage von Knoten an Ort und Stelle (NornOracle.Convert,
// JewelReveal.BecomeRift, TreeRemote.MoveInPlace), und die Vorschau im Baum rechnet mit anderen zugeteilten Knoten.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class Radius
    {
        // Nur fuer den Offline-Test: feste Verstaerkung, zugeteilte Knoten und PoVs Flaechen ohne PoVs Progress.
        internal static Func<object, object, float> BoostOverride = null;
        internal static Func<object, HashSet<string>> AllocatedOverride = null;
        internal static Func<object, object[]> AreaOverride = null;   // { HashSet granted, HashSet muted }
        static readonly HashSet<string> done = new HashSet<string>();
        static readonly HashSet<string> claimedNotables = new HashSet<string>();
        static FieldInfo fKey, fValue, fGates, fForm, fOvers;
        static readonly string[] Skip = { "Root", "Mastery", "Socket", "Portal", "Starter" };

        // Stand je Neuberechnung (wie PoVs RecomputeStats): zugeteilte Knoten, stumm geschaltete, Verstaerkungen
        static object passProgress;
        static HashSet<string> passAlloc, passMuted;
        static Dictionary<string, float> passBoosts;

        // Merker je Werte-Rechnung: Zone (das geboxte Objekt dieses Juwels) -> ihre Knoten-Mods. Die Liste wird nur gelesen.
        static bool passOpen;
        static readonly List<object> memoZones = new List<object>();
        static readonly List<List<NodeMod>> memoMods = new List<List<NodeMod>>();

        internal static void BeginPass()
        {
            done.Clear(); claimedNotables.Clear(); passProgress = null;
            memoZones.Clear(); memoMods.Clear(); passOpen = true;
        }

        // Ende der Werte-Rechnung: danach merkt sich ModsIn nichts mehr, bis die naechste beginnt
        internal static void EndPass() { memoZones.Clear(); memoMods.Clear(); passOpen = false; }

        internal sealed class NodeMod
        {
            public string Key;      // Knoten-Id # Index
            public object Mod;      // geboxter PoV-Mod (verstaerkt, durch TreeRows)
            public bool Allocated;
            public bool Notable;
            public string NodeId;
        }

        static void Init()
        {
            if (fKey != null) return;
            fKey = PovRefs.tMod.GetField("Key");
            fValue = PovRefs.tMod.GetField("Value");
            fGates = PovRefs.tMod.GetField("Gates");
            fForm = PovRefs.fModForm;
            fOvers = PovRefs.fModOvers;
        }

        internal static string KeyName(object mod) { if (Fast.Mods) return Fast.KeyName(mod); Init(); return fKey.GetValue(mod).ToString(); }
        internal static float ValueOf(object mod) { if (Fast.Mods) return Fast.Value(mod); Init(); return (float)fValue.GetValue(mod); }
        internal static string FormOf(object mod) { if (Fast.Mods) return Fast.FormName(mod); Init(); return fForm.GetValue(mod).ToString(); }

        internal static bool Unconditional(object mod)
        {
            Array g;
            if (Fast.Mods) g = Fast.Gates(mod);
            else { Init(); g = (Array)fGates.GetValue(mod); }
            return g == null || g.Length == 0;
        }

        internal static string[] OversOf(object mod)
        {
            if (Fast.Mods)
            {
                Array a = Fast.Overs(mod);
                if (a == null) return new string[0];
                string[] t = new string[a.Length];
                for (int i = 0; i < a.Length; i++) t[i] = Fast.SubjectName(a, i);
                return t;
            }
            Init();
            Array o = (Array)fOvers.GetValue(mod);
            if (o == null) return new string[0];
            string[] s = new string[o.Length];
            for (int i = 0; i < o.Length; i++) s[i] = o.GetValue(i).ToString();
            return s;
        }

        // Zahl der Subjects, wie OversOf(mod).Length, ohne die Namen zu bilden
        static int OversCount(object mod)
        {
            Array o;
            if (Fast.Mods) o = Fast.Overs(mod);
            else { Init(); o = (Array)fOvers.GetValue(mod); }
            return o == null ? 0 : o.Length;
        }

        // Einmal je Neuberechnung und Fortschritt: wie PoVs RecomputeStats
        static void Prepare(EffectContext c)
        {
            if (passProgress != null && ReferenceEquals(passProgress, c.Progress)) return;
            memoZones.Clear(); memoMods.Clear();   // anderer Fortschritt, andere zugeteilte Knoten: nichts Gemerktes gilt weiter
            passProgress = c.Progress;
            passAlloc = new HashSet<string>();
            passMuted = new HashSet<string>();
            passBoosts = null;
            if (AllocatedOverride != null) passAlloc.UnionWith(AllocatedOverride(c.Progress));
            else
            {
                HashSet<string> a = PovRefs.fProgressAllocated.GetValue(c.Progress) as HashSet<string>;
                if (a != null) passAlloc.UnionWith(a);
                if (Lookups.Ok(Lookups.FreeByAffix, "Weg R fuer frei zugeteilte Knoten"))
                {
                    HashSet<string> f = Lookups.FreeByAffix.GetValue(c.Progress) as HashSet<string>;
                    if (f != null) passAlloc.UnionWith(f);
                }
            }
            List<string> boostBase = new List<string>(passAlloc);   // PoV: Allocated + FreeByAffix
            object[] areas = AreaOverride != null ? AreaOverride(c.Progress) : RealAreas(c.Progress);
            if (areas != null)
            {
                HashSet<string> granted = areas[0] as HashSet<string>, muted = areas[1] as HashSet<string>;
                if (granted != null) passAlloc.UnionWith(granted);   // gewaehrte Knoten gibt PoV wie zugeteilte aus
                if (muted != null) passMuted.UnionWith(muted);
            }
            if (BoostOverride == null) passBoosts = RealBoosts(c.Progress, boostBase);
        }

        static object[] RealAreas(object progress)
        {
            if (!Lookups.Ok(Lookups.Areas, "Weg R fuer stumme und gewaehrte Knoten") || Lookups.AreaGranted == null || Lookups.AreaMuted == null)
                return null;
            try
            {
                object fx = Lookups.Areas.Invoke(null, new[] { progress });
                return fx == null ? null : new[] { Lookups.AreaGranted.GetValue(fx), Lookups.AreaMuted.GetValue(fx) };
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("areas", "GemEffects.Areas: " + Unwrap(e).Message); return null; }
        }

        // PoV: NodeBoosts, dann JotunHeir.WithSmallBoost und NornOracle.WithPortalBoost ueber Allocated + FreeByAffix
        static Dictionary<string, float> RealBoosts(object progress, List<string> allocated)
        {
            if (Lookups.NodeBoosts == null || Lookups.WithSmallBoost == null || Lookups.WithPortalBoost == null || Lookups.ProgressPlayer == null)
            {
                Lookups.Ok(null, "Weg R mit allen Knoten-Verstaerkungen (nur Juwel-Verstaerkung)");
                return null;
            }
            try
            {
                object d = Lookups.NodeBoosts.Invoke(null, new[] { progress });
                object player = Lookups.ProgressPlayer.GetValue(progress);
                d = Lookups.WithSmallBoost.Invoke(null, new[] { d, player, (object)allocated });
                d = Lookups.WithPortalBoost.Invoke(null, new[] { d, player, progress, (object)allocated });
                return d as Dictionary<string, float>;
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("boosts", "Knoten-Verstaerkung: " + Unwrap(e).Message); return null; }
        }

        // Alle Mods der Knoten in der Zone (ohne Wurzel, Meisterung, Sockel, Portal, Start), wie PoVs AddNodeStats:
        // zerbrochene und stumm geschaltete Knoten fehlen, Werte verstaerkt und durch TreeRows
        internal static List<NodeMod> ModsIn(EffectContext c)
        {
            Init();
            if (c.Zone == null || c.Progress == null) return new List<NodeMod>();
            IDictionary nodes = PovRefs.fTreeNodes.GetValue(null) as IDictionary;
            if (nodes == null) return new List<NodeMod>();
            Prepare(c);
            bool memo = passOpen && Fast.Memo;
            if (memo)
                for (int i = 0; i < memoZones.Count; i++)
                    if (ReferenceEquals(memoZones[i], c.Zone)) return memoMods[i];
            List<NodeMod> list = Collect(c, nodes);
            if (memo) { memoZones.Add(c.Zone); memoMods.Add(list); }
            return list;
        }

        // Ein Durchlauf ueber alle Knoten des Baums. Reihenfolge und Pruefungen wie in 1.0.2; mit gebundenen Zugriffen
        // (fast) ohne Reflection je Knoten, sonst genau der Weg von 1.0.2.
        static List<NodeMod> Collect(EffectContext c, IDictionary nodes)
        {
            List<NodeMod> list = new List<NodeMod>();
            bool fast = Fast.Scan;
            if (fast && Fast.Loop)
            {
                // Ein gebundener Aufruf prueft alle Knoten (null, Groesse, Jewels.Inside) und liefert die im Radius
                List<object> inZone = new List<object>();
                Fast.CollectInside(nodes, c.Zone, inZone);
                foreach (object node in inZone) Visit(list, c, node, true, true);
                return list;
            }
            foreach (object node in nodes.Values)
            {
                if (node == null) continue;
                Visit(list, c, node, fast, false);
            }
            return list;
        }

        // Ein Knoten: Groesse, Zone (ausser insideKnown), stumm, zerbrochen, zugeteilt, Verstaerkung, Zeilen
        static void Visit(List<NodeMod> list, EffectContext c, object node, bool fast, bool insideKnown)
        {
            string id;
            bool notable;
            if (fast)
            {
                Fast.SizeInfo si = Fast.SizeOf(node);
                if (si.Skip) return;
                if (!insideKnown && !Fast.Inside(node, c.Zone)) return;
                id = Fast.NodeId(node);
                notable = si.Notable;
            }
            else
            {
                string size = PovRefs.fNodeSize.GetValue(node).ToString();
                if (Array.IndexOf(Skip, size) >= 0) return;
                Vector2 pos = (Vector2)PovRefs.fNodePos.GetValue(node);
                if (!(bool)PovRefs.mInside.Invoke(null, new[] { (object)pos, c.Zone })) return;
                id = (string)PovRefs.fNodeId.GetValue(node);
                notable = size == "Notable";
            }
            if (passMuted.Contains(id)) return;
            if (Lookups.NodeBroken != null && (fast && Fast.HasBroken ? Fast.NodeBroken(node) : (bool)Lookups.NodeBroken.GetValue(node))) return;
            bool allocated = passAlloc.Contains(id);
            float boost;
            if (BoostOverride != null) boost = BoostOverride(c.Progress, node);
            else if (passBoosts != null) { if (!passBoosts.TryGetValue(id, out boost)) boost = 0f; }
            else boost = Boost(c.Progress, node);
            IEnumerable mods = (fast ? Fast.NodeMods(node) : PovRefs.fNodeMods.GetValue(node)) as IEnumerable;
            if (mods == null) return;
            List<object> final = Rows(BoostedMods(node, mods, boost));
            for (int i = 0; i < final.Count; i++)
                list.Add(new NodeMod { Key = id + "#" + i, Mod = final[i], Allocated = allocated, Notable = notable, NodeId = id });
        }

        // Fuer sfu_selftest: die Knoten-Mods einer Zone als Text (Kommazahlen als Bitmuster), ueber die gebundenen Zugriffe
        // (reference = false) oder ueber Reflection wie 1.0.2 (reference = true). Liest nur.
        internal static string Describe(object progress, object zone, bool reference, out int count)
        {
            bool was = Fast.Reference;
            Fast.Reference = reference;
            try
            {
                BeginPass();
                List<NodeMod> mods = ModsIn(new EffectContext(null, progress, null, zone, null));
                count = mods.Count;
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (NodeMod m in mods)
                    sb.Append(m.Key).Append('|').Append(m.NodeId).Append('|').Append(m.Allocated ? 'a' : '-').Append(m.Notable ? 'n' : '-').Append('|')
                      .Append(KeyName(m.Mod)).Append('|').Append(FormOf(m.Mod)).Append('|')
                      .Append(BitConverter.ToInt32(BitConverter.GetBytes(ValueOf(m.Mod)), 0).ToString("X8")).Append('|')
                      .Append(Unconditional(m.Mod) ? 'u' : 'g').Append('|').Append(string.Join(",", OversOf(m.Mod))).Append('\n');
                return sb.ToString();
            }
            finally { EndPass(); Fast.Reference = was; }
        }

        // Verstaerkte Knoten-Mods wie bei PoV: Progress.Boosted rechnet Wert * (1 + boost) fuer die Mods, die
        // JewelStrongMods.Allowed zulaesst; boost 0 = keine. Laeuft Boosted nicht, alle Werte mal (1 + boost) und einmal warnen.
        static List<object> BoostedMods(object node, IEnumerable mods, float boost)
        {
            List<object> list = new List<object>();
            if (Math.Abs(boost) > 1e-6 && Lookups.Ok(Lookups.Boosted, "Progress.Boosted (Weg R verstaerkt selbst)"))
            {
                try
                {
                    IEnumerable boosted = Fast.Rows && Fast.HasBoosted ? Fast.Boosted(node, mods, boost)
                                                                      : (IEnumerable)Lookups.Boosted.Invoke(null, new object[] { node, mods, boost });
                    foreach (object m in boosted) list.Add(m);
                    return list;
                }
                catch (Exception e)
                {
                    list.Clear();
                    PoVUniqueJewelsPlugin.WarnOnce("boosted", "Progress.Boosted nicht nutzbar, verstaerke selbst: " + Unwrap(e).Message);
                }
            }
            foreach (object m in mods)
            {
                object b = Clone(m);
                if (Math.Abs(boost) > 1e-6) fValue.SetValue(b, ValueOf(m) * (1f + boost));
                list.Add(b);
            }
            return list;
        }

        // PoVs TreeRows (z. B. TreeElemental.Rechip) wie in AddNodeStats; laeuft es nicht, die Werte unveraendert
        static List<object> Rows(List<object> mods)
        {
            if (Lookups.TreeRows == null) return mods;
            try
            {
                bool fast = Fast.Rows && Fast.HasTreeRows;
                IList typed = fast ? Fast.NewModList() : (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(PovRefs.tMod));
                foreach (object m in mods) typed.Add(m);
                List<object> rows = new List<object>();
                foreach (object m in fast ? Fast.TreeRows(typed) : (IEnumerable)Lookups.TreeRows.Invoke(null, new object[] { typed })) rows.Add(m);
                return rows;
            }
            catch (Exception e)
            {
                PoVUniqueJewelsPlugin.WarnOnce("treerows", "Progress.TreeRows nicht nutzbar, Knotenwerte ohne: " + Unwrap(e).Message);
                return mods;
            }
        }

        static float Boost(object progress, object node)
        {
            try { return (float)PovRefs.mBoostOf.Invoke(null, new[] { progress, node }); }
            catch (Exception) { return 0f; }
        }

        static Exception Unwrap(Exception e) { while (e.InnerException != null) e = e.InnerException; return e; }

        // Noch nicht umgewandelt? Dann als umgewandelt merken.
        internal static bool Take(NodeMod m) { return done.Add(m.Key); }

        // Notable je Neuberechnung nur einem Juwel zuordnen (sonst doppelte Ersatz-Gutschrift)
        internal static bool ClaimNotable(string nodeId) { return claimedNotables.Add(nodeId); }

        internal static object Clone(object mod) { return RuntimeHelpers.GetObjectValue(mod); }

        internal static void Negate(EffectContext c, object mod)
        {
            object n = Clone(mod);
            fValue.SetValue(n, -ValueOf(mod));
            c.PushMod(n);
        }

        // Umgewandelter Mod, oder null, wenn Ziel-Stat oder Ziel-Subject in dieser PoV-Version fehlen
        internal static object Converted(object mod, string newKey, float factor, string[] newOvers)
        {
            Init();
            object n = Clone(mod);
            if (newKey != null)
            {
                string name = PovRefs.StatName(newKey);
                if (!Fast.IsDefined(PovRefs.tStat, name))
                {
                    PoVUniqueJewelsPlugin.WarnOnce("stat:" + newKey, "Stat " + newKey + " fehlt in dieser PoV-Version: Knotenwerte dafuer bleiben unveraendert.");
                    return null;
                }
                fKey.SetValue(n, Fast.Parse(PovRefs.tStat, name));
            }
            if (newOvers != null)
            {
                foreach (string s in newOvers)
                    if (!Fast.IsDefined(PovRefs.tSubject, s))
                    {
                        PoVUniqueJewelsPlugin.WarnOnce("subject:" + s, "Subject " + s + " fehlt in dieser PoV-Version: Knotenwerte dafuer bleiben unveraendert.");
                        return null;
                    }
                fOvers.SetValue(n, EffectContext.SubjectsOf(newOvers));
            }
            fValue.SetValue(n, ValueOf(mod) * factor);
            return n;
        }

        // Knoten-Mod aufheben und umgewandelt neu schreiben; erst pruefen, dann aufheben (nichts geht verloren)
        internal static bool Replace(EffectContext c, NodeMod m, string newKey, float factor, string[] newOvers)
        {
            object conv = Converted(m.Mod, newKey, factor, newOvers);
            if (conv == null || !Take(m)) return false;
            Negate(c, m.Mod);
            c.PushMod(conv);
            return true;
        }

        // Punkte eines Attributs (Grundwert) auf Knoten im Radius
        internal static bool IsAttr(object mod, string attr)
        {
            string f = FormOf(mod);
            return KeyName(mod) == PovRefs.StatName(attr) && Unconditional(mod) && OversCount(mod) == 0 && (f == "Native" || f == "Flat");
        }

        internal static float AttrSum(EffectContext c, string attr, bool allocated, bool consume)
        {
            float sum = 0f;
            foreach (NodeMod m in ModsIn(c))
            {
                if (m.Allocated != allocated || !IsAttr(m.Mod, attr)) continue;
                if (consume)
                {
                    if (!Take(m)) continue;
                    Negate(c, m.Mod);
                }
                sum += ValueOf(m.Mod);
            }
            return sum;
        }
    }
    internal static class SpecialR
    {
        static bool bound;
        static readonly string[] Attr = { "AttrStrength", "AttrDexterity", "AttrIntelligence" };
        static readonly string[] AttrKey = { "str", "dex", "int" };
        static readonly string[] RegenOf = { "HealthRegenPct", "MoveSpeedPct", "EitrRegenPct" };
        static readonly string[] PhysicalGroup = { "Physical", "Blunt", "Slashing", "Piercing" };
        static readonly string[] OtherDamage = { "Physical", "Blunt", "Slashing", "Piercing", "Frost", "Lightning", "Poison", "Spirit" };
        static readonly string[] MeleeSubjects = { "Melee", "Swords", "Knives", "Clubs", "Polearms", "Spears", "Axes", "Fists" };
        static readonly Regex MeleeWeaponStat = new Regex("^(Dmg|Spd|CritChance|CritDamage|StunChance|Stagger|Cost)_(Swords|Knives|Clubs|Polearms|Spears|Axes|Unarmed)$");

        internal static void BindAll()
        {
            if (bound) return;
            bound = true;
            for (int i = 0; i < 3; i++)
            {
                int a = i;
                SpecialAffixes.Bind("sfu.quench-" + AttrKey[a], (c, v, r) =>
                {
                    float t = Radius.AttrSum(c, Attr[a], true, true);
                    if (t != 0f) c.Add(RegenOf[a], t / 10f * v / 100f, "Inc");
                });
                SpecialAffixes.Bind("sfu.ascend-" + AttrKey[a], (c, v, r) =>
                {
                    float t = Radius.AttrSum(c, Attr[a], true, true);
                    float u = Radius.AttrSum(c, Attr[a], false, false);
                    float regen = t / 10f * v / 100f - u / 10f * 0.02f;
                    if (regen != 0f) c.Add(RegenOf[a], regen, "Inc");
                    if (u == 0f) return;
                    if (a == 0) c.Add("CritDamagePct", u / 10f * 0.05f, "Flat");
                    else if (a == 2) c.Add("AilmentDamagePct", u / 10f * 0.03f, "Inc");
                    else c.Add("AccuracyPct", u / 10f * 0.05f, "Inc");
                });
                for (int j = 0; j < 3; j++)
                {
                    if (i == j) continue;
                    int b = j;
                    SpecialAffixes.Bind("sfu.attr-" + AttrKey[a] + "-to-" + AttrKey[b], (c, v, r) =>
                    {
                        foreach (Radius.NodeMod m in Radius.ModsIn(c))
                        {
                            if (!m.Allocated || !Radius.IsAttr(m.Mod, Attr[a])) continue;
                            Radius.Replace(c, m, Attr[b], 1f, null);
                        }
                    });
                }
            }
            BindPct("sfu.shield-to-armour", "ShieldPct", "ArmorPct");
            BindPct("sfu.life-to-shield", "MaxHealthPct", "ShieldPct");
            BindPct("sfu.life-to-eitr", "MaxHealthPct", "MaxEitrPct");
            SpecialAffixes.Bind("sfu.swap-phys-frost", (c, v, r) => MoveSubjects(c, s =>
                Array.IndexOf(PhysicalGroup, s) >= 0 ? "Frost" : s == "Frost" ? "Physical" : null));
            SpecialAffixes.Bind("sfu.all-to-fire", (c, v, r) => MoveSubjects(c, s => Array.IndexOf(OtherDamage, s) >= 0 ? "Fire" : null));
            SpecialAffixes.Bind("sfu.melee-to-bow", (c, v, r) =>
            {
                foreach (Radius.NodeMod m in Radius.ModsIn(c))
                {
                    if (!m.Allocated) continue;
                    string key = Radius.KeyName(m.Mod);
                    Match w = MeleeWeaponStat.Match(key);
                    string[] overs = Radius.OversOf(m.Mod);
                    bool meleeSubject = false;
                    foreach (string s in overs) if (Array.IndexOf(MeleeSubjects, s) >= 0) meleeSubject = true;
                    if (!w.Success && !meleeSubject) continue;
                    Radius.Replace(c, m, w.Success ? w.Groups[1].Value + "_Bows" : null, 1f, meleeSubject ? MapOvers(overs, s =>
                        Array.IndexOf(MeleeSubjects, s) >= 0 ? "Bows" : null) : null);
                }
            });
            BindNotables("sfu.fevered-notables", c => { c.Add("EitrCostPct", 0.10f, "Inc"); c.Add("DamagePct", 0.20f, "Inc", "Spell"); });
            BindNotables("sfu.shieldwall-notables", c => c.Add("DamageTakenPct", 0.20f, "Inc", "Minion"));
            BindNotables("sfu.hastening-notables", c => c.Add("MaxHealthPct", -0.25f, "Inc", "Minion"));
            SpecialAffixes.Bind("sfu.life-per-int", (c, v, r) =>
            {
                float t = Radius.AttrSum(c, "AttrIntelligence", true, false);
                float life = Mathf.Floor(t / Mathf.Max(1f, v));
                if (life > 0f) c.Add("MaxHealthFlat", life, "Native");
            });
            SpecialAffixes.Bind("sfu.lightning-per-dex", (c, v, r) =>
            {
                float t = Radius.AttrSum(c, "AttrDexterity", true, false);
                if (t > 0f) c.Add("GainAsExtra", t / 10f * v / 100f, "Native", "Physical", "Lightning");
            });
            SpecialAffixes.Bind("sfu.dexint-count-as-str", (c, v, r) =>
            {
                float t = Radius.AttrSum(c, "AttrDexterity", true, false) + Radius.AttrSum(c, "AttrIntelligence", true, false);
                if (t > 0f) c.Add("AttrStrength", t, "Native");
            });
        }

        // Prozent-Werte (Form Inc) einer Stat im Radius zu einer anderen, Faktor = Wurf / 100
        static void BindPct(string id, string from, string to)
        {
            SpecialAffixes.Bind(id, (c, v, r) =>
            {
                foreach (Radius.NodeMod m in Radius.ModsIn(c))
                {
                    if (!m.Allocated || Radius.KeyName(m.Mod) != from || Radius.FormOf(m.Mod) != "Inc") continue;
                    Radius.Replace(c, m, to, v / 100f, null);
                }
            });
        }

        // Schadens-Erhoehungen (DamagePct) mit passenden Subjects auf andere Subjects umlegen
        static void MoveSubjects(EffectContext c, Func<string, string> map)
        {
            foreach (Radius.NodeMod m in Radius.ModsIn(c))
            {
                if (!m.Allocated || Radius.KeyName(m.Mod) != "DamagePct") continue;
                string[] overs = Radius.OversOf(m.Mod);
                bool hit = false;
                foreach (string s in overs) if (map(s) != null) hit = true;
                if (!hit) continue;
                Radius.Replace(c, m, null, 1f, MapOvers(overs, map));
            }
        }

        static string[] MapOvers(string[] overs, Func<string, string> map)
        {
            List<string> l = new List<string>();
            foreach (string s in overs)
            {
                string t = map(s) ?? s;
                if (!l.Contains(t)) l.Add(t);
            }
            return l.ToArray();
        }

        // Zugeteilte Notables im Radius: Werte aufheben (ausser "More", das sich nicht abziehen laesst), dafuer grant je Notable
        static void BindNotables(string id, Action<EffectContext> grant)
        {
            SpecialAffixes.Bind(id, (c, v, r) =>
            {
                // Nur Notables, die dieses Juwel in dieser Neuberechnung als erstes beansprucht (keine doppelte Gutschrift)
                HashSet<string> mine = new HashSet<string>(), others = new HashSet<string>();
                foreach (Radius.NodeMod m in Radius.ModsIn(c))
                {
                    if (!m.Allocated || !m.Notable || others.Contains(m.NodeId)) continue;
                    if (!mine.Contains(m.NodeId))
                    {
                        if (Radius.ClaimNotable(m.NodeId)) mine.Add(m.NodeId);
                        else { others.Add(m.NodeId); continue; }
                    }
                    if (Radius.FormOf(m.Mod) == "More" || !Radius.Take(m)) continue;
                    Radius.Negate(c, m.Mod);
                }
                for (int i = 0; i < mine.Count; i++) grant(c);
            });
        }
    }
}
