// Spiel-Selbsttest und Testbefehle. sfu_selftest (auch automatisch einmal ~5 s nach dem ersten Spawn) wiederholt im Spiel,
// was offline mit SKIP endete: Wuerfe aller Juwelen (UnityEngine.Random), Heimdall's Eye ohne doppelte Zeilen, PoVs
// Gem-Katalog fuer die Aura-Ids, das Erzeugen jedes Juwels ueber Valheiman.Api.Loot.Make (Weg der Boss-Drops), die
// Harmony-Patches, das Zusammenspiel mit Cluster Jewels und die Abfragen von Weg S/E am lebenden Spieler.
// Ergebnis im Log: "[SFU selftest] n ok, m fehlgeschlagen". sfu_give <Key|all> [Stufe] nur mit devcommands.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class SelfTest
    {
        static int ok, failed;
        static readonly List<string> report = new List<string>();
        static bool autoDone;
        static float firstSeen = -1f;

        internal static void Patch(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(Terminal), "InitTerminal"), null, new HarmonyMethod(typeof(SelfTest), "TerminalPostfix"));
        }

        static void TerminalPostfix()
        {
            new Terminal.ConsoleCommand("sfu_selftest", "- PoV Unique Jewels: Selbsttest im Spiel (Ergebnis im Log)",
                new Terminal.ConsoleEvent(args => { Run(true); if (args.Context != null) args.Context.AddString(Summary()); }),
                false, false, false, false, false, false, null, false, false, false);
            new Terminal.ConsoleCommand("sfu_give", "[Key|all] [Stufe] - PoV Unique Jewels zum Testen",
                new Terminal.ConsoleEvent(GiveCommand), true, false, false, false, false, false, null, false, false, false);
        }

        // Plugin.Update: einmal ~5 s nach dem ersten Spawn des lokalen Spielers
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Tick(float now)
        {
            if (autoDone) return;
            if (Player.m_localPlayer == null) { firstSeen = -1f; return; }
            if (firstSeen < 0f) { firstSeen = now; return; }
            if (now - firstSeen < 5f) return;
            autoDone = true;
            Run(false);
        }

        static string Summary() { return "[SFU selftest] " + ok + " ok, " + failed + " fehlgeschlagen"; }

        static void Check(bool cond, string what)
        {
            if (cond) ok++;
            else { failed++; report.Add("FAIL " + what); }
        }

        // full: vom Befehl sfu_selftest (vergleicht die gebundenen Zugriffe in bis zu 40 Zonen); der Lauf nach dem Spawn nimmt eine
        internal static void Run(bool full)
        {
            ok = 0; failed = 0; report.Clear();
            Step("Wuerfe", Rolls);
            Step("Heimdall's Eye", EyeRolls);
            Step("Aura-Gems", AuraIds);
            Step("Loot.Make", MakeAll);
            Step("Harmony", Patches);
            Step("PoV-Stellen", Lookup);
            Step("Juwel-Arten", Kinds);
            Step("Spieler", LivePlayer);
            Step("Gebundene Zugriffe", () => FastPath(full ? 40 : 1));
            foreach (string r in report) PoVUniqueJewelsPlugin.Log.LogWarning("[SFU selftest] " + r);
            if (failed > 0) PoVUniqueJewelsPlugin.Log.LogWarning(Summary());
            else PoVUniqueJewelsPlugin.Note(Summary());
        }

        static void Step(string name, Action a)
        {
            try { a(); }
            catch (Exception e)
            {
                while (e.InnerException != null) e = e.InnerException;
                failed++; report.Add("FAIL " + name + ": " + e.GetType().Name + ": " + e.Message);
            }
        }

        static MethodInfo mFind, mRoll;

        static IList Roll(JewelDef d, int level)
        {
            if (mFind == null) { mFind = AccessTools.Method(PovRefs.tUniqueItems, "Find", new[] { typeof(string) }); mRoll = PovRefs.mRoll; }
            object def = mFind.Invoke(null, new object[] { d.Id });
            if (def == null) return null;
            return mRoll.Invoke(null, new object[] { def, level }) as IList;
        }

        // Jedes Juwel wuerfeln: Zeilen da, eigene Werte im Bereich der Zeile
        static void Rolls()
        {
            int bad = 0;
            foreach (JewelDef d in JewelDefs.All)
            {
                if (KindRegistry.Disabled.Contains(d.Key)) continue;
                IList rolled = Roll(d, 100);
                if (rolled == null || rolled.Count == 0) { bad++; report.Add("FAIL Wurf " + d.Name + ": keine Zeilen"); continue; }
                foreach (object r in rolled)
                {
                    string id = (string)PovRefs.fRolledId.GetValue(r);
                    float v = (float)PovRefs.fRolledValue.GetValue(r);
                    Match m = Regex.Match(d.LinesJson, "\"affix\":\"" + Regex.Escape(id) + "\",\"min\":([-0-9.]+),\"max\":([-0-9.]+)");
                    if (!m.Success) continue;
                    float lo = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    float hi = float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                    if (v < Math.Min(lo, hi) - 1e-3f || v > Math.Max(lo, hi) + 1e-3f) { bad++; report.Add("FAIL Wurf " + d.Name + ": " + id + " = " + v); }
                }
            }
            Check(bad == 0, "alle Juwelen wuerfeln, Werte im Bereich");
        }

        static void EyeRolls()
        {
            JewelDef eye = JewelDefs.Find("SF_UniqueJewel_HeimdallsEye");
            int dup = 0, wrong = 0;
            for (int n = 0; n < 200; n++)
            {
                int level = n % 2 == 0 ? 100 : 200;
                HashSet<string> seen = new HashSet<string>();
                int eyes = 0;
                foreach (object r in Roll(eye, level))
                {
                    string id = (string)PovRefs.fRolledId.GetValue(r);
                    // Eine Zeile ist Affix + Ref: die drei festen Zeilen (Leben, Eitr, Rune Shield) heissen alle "unique.stat"
                    // und unterscheiden sich nur im Ref. Bis 1.0.0 zaehlte dieser Schritt nur das Affix (falscher Alarm "400").
                    if (!seen.Add(id + "|" + (string)PovRefs.fRolledRef.GetValue(r))) dup++;
                    if (id.StartsWith("sfu.eye-")) eyes++;
                }
                if (eyes != (level >= 150 ? 3 : 2)) wrong++;
            }
            Check(dup == 0, "Heimdall's Eye: 200 Wuerfe ohne doppelte Zeile (" + dup + ")");
            Check(wrong == 0, "Heimdall's Eye: 2 Aura-Zeilen, ab Stufe 150 3 (" + wrong + " falsch)");
        }

        static void AuraIds()
        {
            MethodInfo find = AccessTools.Method("PassiveTree.Gems.GemCatalog:Find", new[] { typeof(string) });
            int known = 0;
            foreach (string id in Auras.Ids) if (find != null && find.Invoke(null, new object[] { id }) != null) known++;
            Check(known == Auras.Ids.Length, "PoVs Gem-Katalog kennt alle " + Auras.Ids.Length + " Auren (" + known + ")");
            bool any = false;
            foreach (string id in Auras.Ids) any |= Auras.Active(id);   // darf nicht werfen; Ergebnis nur Diagnose
            report.Add("Info: aktive Aura gefunden: " + any);
        }

        static MethodInfo mMake, mGemOf;
        static Type tSpec;

        static object Make(JewelDef d, int level, out string why)
        {
            if (mMake == null)
            {
                tSpec = AccessTools.TypeByName("Valheiman.Api.ItemSpec");
                mMake = AccessTools.Method("Valheiman.Api.Loot:Make", new[] { tSpec, typeof(string).MakeByRefType() });
                mGemOf = AccessTools.Method(PovRefs.tGem, "Of");
            }
            object spec = Activator.CreateInstance(tSpec);
            tSpec.GetField("Item").SetValue(spec, d.Id);
            tSpec.GetField("Level").SetValue(spec, level);
            object[] args = { spec, null };
            object item = mMake.Invoke(null, args);
            why = args[1] as string;
            return item;
        }

        // Jedes Juwel ueber PoVs Loot-API erzeugen (wie ein Drop aus der Boss-Tabelle) und als eigenes Juwel erkennen
        static void MakeAll()
        {
            int bad = 0;
            foreach (JewelDef d in JewelDefs.All)
            {
                string why;
                object item = Make(d, 100, out why);
                object gem = item != null && mGemOf != null ? mGemOf.Invoke(null, new[] { item }) : null;
                object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                string kid = kind != null ? (string)PovRefs.fKindId.GetValue(kind) : null;
                if (kid != d.Id) { bad++; report.Add("FAIL Loot.Make " + d.Id + ": " + (item == null ? "kein Gegenstand (" + why + ")" : "Art " + kid)); }
            }
            Check(bad == 0, "Loot.Make erzeugt alle Juwelen als eigene Art");
        }

        static void Patches()
        {
            // dieselben Verweise wie beim Patchen
            MethodBase[] targets = {
                PovRefs.mRead, PovRefs.mAddStats, PovRefs.mRoll,
                AccessTools.Method("PassiveTree.Resistances:Cap", new[] { PovRefs.tStatSet, PovRefs.tSubject }),
                AccessTools.Method("PassiveTree.EventGains:Fire"),
                AccessTools.Method(typeof(Character), "ApplyDamage"), AccessTools.Method(typeof(Character), "Stagger"),
                AccessTools.Method(typeof(Humanoid), "BlockAttack"), AccessTools.Method(typeof(Terminal), "InitTerminal") };
            int bad = 0;
            for (int i = 0; i < targets.Length; i++)
                if (!OurPatch(targets[i])) { bad++; report.Add("FAIL Patch fehlt: " + (targets[i] != null ? targets[i].DeclaringType.Name + "." + targets[i].Name : "Ziel " + i + " nicht gefunden")); }
            Check(bad == 0, "alle Harmony-Patches gesetzt");
        }

        static bool OurPatch(MethodBase m)
        {
            if (m == null) return false;
            Patches p = Harmony.GetPatchInfo(m);
            if (p == null) return false;
            foreach (string owner in p.Owners) if (owner == PoVUniqueJewelsPlugin.PluginGuid) return true;
            return false;
        }

        // Jewels.All: alle 67 eigenen Arten genau einmal, Cluster Jewels (falls da) daneben vollstaendig
        // Alle PoV-Stellen da (Gruppen von PovRefs und die bei Bedarf nachgeschlagenen); offline nicht ladbare erst hier pruefbar
        static void Lookup()
        {
            foreach (string g in new[] { "kern", "werte", "radius", "auswahl" })
                Check(PovRefs.Has(g), "PoV-Gruppe " + g + " vollstaendig" + (PovRefs.Has(g) ? "" : ": " + string.Join(", ", PovRefs.MissingIn(g).ToArray())));
            Check(Lookups.Missing.Count == 0, "nachgeschlagene PoV-Stellen vorhanden" + (Lookups.Missing.Count == 0 ? "" : ": " + string.Join(", ", Lookups.Missing.ToArray())));
            Check(Lookups.Unloadable.Count == 0, "nachgeschlagene PoV-Stellen ladbar" + (Lookups.Unloadable.Count == 0 ? "" : ": " + string.Join(", ", Lookups.Unloadable.ToArray())));
        }

        static void Kinds()
        {
            Array all = (Array)PovRefs.fAll.GetValue(null);
            Dictionary<string, int> count = new Dictionary<string, int>();
            int cluster = 0;
            foreach (object k in all)
            {
                string id = (string)PovRefs.fKindId.GetValue(k);
                int c; count.TryGetValue(id, out c); count[id] = c + 1;
                if (id.StartsWith("SF_ClusterJewel_")) cluster++;
            }
            int own = 0, dupl = 0;
            foreach (KeyValuePair<string, int> kv in count) { if (kv.Value > 1) dupl++; if (KindRegistry.IsOwn(kv.Key)) own++; }
            Check(own == JewelDefs.All.Length && dupl == 0, "Juwel-Arten: " + own + " eigene, " + dupl + " doppelt, " + cluster + " Cluster");
            bool clusterLoaded = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(PoVUniqueJewelsPlugin.ClusterGuid);
            if (clusterLoaded) Check(cluster > 0, "Cluster Jewels geladen und seine Arten vorhanden (" + cluster + ")");
        }

        // Abfragen am lebenden Spieler (Zaehlungen fuer Weg S, Werte fuer Weg E) duerfen nicht werfen
        static void LivePlayer()
        {
            Player p = Player.m_localPlayer;
            if (p == null) { report.Add("Info: kein Spieler, Spieler-Pruefungen ausgelassen"); return; }
            foreach (string what in new[] { "magic-items", "buffs", "ailments-on-you", "chilled" })
                report.Add("Info: Zaehlung " + what + " = " + SpecialS.CountFor(p, what));
            JewelEvents.Refresh();
            int socketed = 0;
            IList s = PovRefs.mSocketed.Invoke(null, new[] { AccessTools.PropertyGetter(PovRefs.tProgress, "Current").Invoke(null, null) }) as IList;
            if (s != null)
                foreach (object entry in s)
                {
                    object gem = entry.GetType().GetField("Item2").GetValue(entry);
                    object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                    if (kind != null && KindRegistry.IsOwn((string)PovRefs.fKindId.GetValue(kind))) socketed++;
                }
            report.Add("Info: gesockelte eigene Juwelen: " + socketed);
            Check(true, "Spieler-Abfragen ohne Ausnahme");
        }

        // Seit 1.0.3: die Knoten-Mods im Radius einmal ueber die gebundenen Zugriffe und einmal ueber Reflection wie 1.0.2
        // sammeln und vergleichen (am Baum und Fortschritt dieses Spielers), dazu die Zeit je Zone. Zonen: die der
        // gesockelten Radius-Juwelen (auch PoVs eigene), aufgefuellt mit Zonen von Hand um Sockel-Knoten, damit der
        // Vergleich auch ohne gesockeltes Juwel laeuft. Liest nur. Weicht je eine Zone ab, schaltet die Mod fuer diese Sitzung
        // auf den Weg von 1.0.2 (Fast.Reference): die Werte bleiben dann richtig, nur langsamer.
        static void FastPath(int limit)
        {
            Fast.Ensure();
            report.Add("Info: " + Fast.State);
            if (!PoVUniqueJewelsPlugin.Values || !PovRefs.Has("radius")) { report.Add("Info: Weg R aus, Vergleich der Zugriffe ausgelassen"); return; }
            object pr = Lookups.ProgressCurrent != null ? Lookups.ProgressCurrent.Invoke(null, null) : null;
            if (pr == null || Player.m_localPlayer == null) { report.Add("Info: kein Spieler, Vergleich der Zugriffe ausgelassen"); return; }
            List<object> zones = new List<object>();
            IList real = PovRefs.mZones.Invoke(null, new[] { pr, (object)false }) as IList;
            if (real != null) foreach (object z in real) { if (zones.Count < limit) zones.Add(z); }
            int fromJewels = zones.Count;
            IDictionary nodes = PovRefs.fTreeNodes.GetValue(null) as IDictionary;
            FieldInfo zc = PovRefs.tZone.GetField("Center"), zr = PovRefs.tZone.GetField("Radius");
            if (nodes != null && zc != null && zr != null && zones.Count < limit)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                List<object> socketNodes = new List<object>();
                foreach (object node in nodes.Values)
                {
                    if (node == null) continue;
                    UnityEngine.Vector2 pos = (UnityEngine.Vector2)PovRefs.fNodePos.GetValue(node);
                    minX = Math.Min(minX, pos.x); maxX = Math.Max(maxX, pos.x); minY = Math.Min(minY, pos.y); maxY = Math.Max(maxY, pos.y);
                    if (PovRefs.fNodeSize.GetValue(node).ToString() == "Socket") socketNodes.Add(node);
                }
                float radius = 0.06f * (float)Math.Sqrt((maxX - minX) * (maxX - minX) + (maxY - minY) * (maxY - minY));
                int step = Math.Max(1, socketNodes.Count / Math.Max(1, limit - zones.Count));
                for (int i = 0; i < socketNodes.Count && zones.Count < limit; i += step)
                {
                    object zone = Activator.CreateInstance(PovRefs.tZone);
                    zc.SetValue(zone, PovRefs.fNodePos.GetValue(socketNodes[i]));
                    zr.SetValue(zone, radius);
                    PovRefs.fZoneSocket.SetValue(zone, PovRefs.fNodeId.GetValue(socketNodes[i]));
                    zones.Add(zone);
                }
            }
            int bad = 0, mods = 0;
            System.Diagnostics.Stopwatch fast = new System.Diagnostics.Stopwatch(), slow = new System.Diagnostics.Stopwatch();
            foreach (object zone in zones)
            {
                int n, m;
                Radius.Describe(pr, zone, false, out n);   // einmal vorab: der erste Aufruf traegt das Uebersetzen der Delegaten
                fast.Start(); string a = Radius.Describe(pr, zone, false, out n); fast.Stop();
                slow.Start(); string b = Radius.Describe(pr, zone, true, out m); slow.Stop();
                mods += n;
                if (a != b)
                {
                    bad++;
                    if (bad <= 3) report.Add("FAIL Zone " + PovRefs.fZoneSocket.GetValue(zone) + ": gebunden " + n + " Knoten-Mods, Reflection " + m);
                }
            }
            if (zones.Count == 0) { report.Add("Info: keine Zone zum Vergleichen gefunden"); return; }
            report.Add("Info: Knoten-Mods im Radius je Zone: gebunden " + (fast.Elapsed.TotalMilliseconds / zones.Count).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                       " ms, Reflection wie 1.0.2 " + (slow.Elapsed.TotalMilliseconds / zones.Count).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms (" +
                       (nodes != null ? nodes.Count : 0) + " Knoten im Baum)");
            if (bad > 0)
            {
                Fast.Reference = true;
                report.Add("FAIL Gebundene Zugriffe weichen ab: fuer diese Sitzung abgeschaltet, die Werte-Rechnung laeuft wie in 1.0.2");
            }
            Check(bad == 0, "Gebundene Zugriffe = Reflection in " + zones.Count + " Zonen (" + fromJewels + " von gesockelten Juwelen), " + mods +
                            " Knoten-Mods; abweichend " + bad);
        }

        // ------------------------------------------------------------------ sfu_give
        // Wie viele von wanted Juwelen bei free freien Plaetzen gegeben werden (jedes Juwel belegt einen Platz)
        internal static int FitCount(int wanted, int free)
        {
            return Math.Max(0, Math.Min(wanted, free));
        }

        static void GiveCommand(Terminal.ConsoleEventArgs args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            string want = args.Args.Length > 1 ? args.Args[1] : "all";
            int level = 100;
            if (args.Args.Length > 2 && (!int.TryParse(args.Args[2], out level) || level < 1)) level = 100;
            List<object> items = new List<object>();
            List<string> fails = new List<string>();
            foreach (JewelDef d in JewelDefs.All)
            {
                if (want != "all" && !string.Equals(want, d.Key, StringComparison.OrdinalIgnoreCase)) continue;
                string why;
                object item = Make(d, level, out why);
                if (item != null) items.Add(item); else fails.Add(d.Key + " (" + why + ")");
            }
            // Nie auf den Boden: PoVs Loot.Give legt bei vollem Inventar den Rest vor den Spieler (ItemDrop.DropItem). Deshalb
            // nur so viele, wie Plaetze frei sind, einzeln und mit Pruefung direkt vor jedem Geben.
            int given = 0;
            int fit = FitCount(items.Count, p.GetInventory().GetEmptySlots());
            if (fit > 0)
            {
                MethodInfo give = AccessTools.Method("Valheiman.Api.Loot:Give");
                for (int i = 0; i < fit && p.GetInventory().GetEmptySlots() > 0; i++)
                {
                    Array one = Array.CreateInstance(items[i].GetType(), 1);
                    one.SetValue(items[i], 0);
                    give.Invoke(null, new object[] { p, one });
                    given++;
                }
            }
            int noRoom = items.Count - given;
            string msg = "PoV Unique Jewels: " + given + " gegeben" +
                         (noRoom > 0 ? ", " + noRoom + " nicht gegeben (kein Platz im Inventar, nichts faellt auf den Boden)" : "") +
                         (fails.Count > 0 ? ", fehlgeschlagen: " + string.Join(", ", fails.ToArray()) : "");
            PoVUniqueJewelsPlugin.Note(msg);
            if (args.Context != null) args.Context.AddString(msg);
        }
    }
}
