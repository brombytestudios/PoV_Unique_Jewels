// Postfix auf PoVs GemEffects.AddStats(StatSet, Progress): fuer jedes gesockelte eigene Juwel die Zeilen der Wege S und R
// anwenden (SpecialAffix.Apply). Dazu der Kontext mit Helfern, die PoV-Mods bauen und ins StatSet schreiben.
using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal sealed class EffectContext
    {
        public object Stats;      // PassiveTree.StatSet
        public object Progress;   // PassiveTree.Progress
        public object Gem;        // PassiveTree.Jewels.Gem
        public object Zone;       // PassiveTree.Jewels.Zone (geboxt) oder null
        public string GemSocket;

        public EffectContext(object stats, object progress, object gem, object zone, string socket)
        {
            Stats = stats; Progress = progress; Gem = gem; Zone = zone; GemSocket = socket;
        }

        internal Player Owner
        {
            get
            {
                if (Progress == null) return null;
                System.Reflection.PropertyInfo p = PovRefs.tProgress.GetProperty("Owner");
                return p != null ? p.GetValue(Progress, null) as Player : null;
            }
        }

        // Unbedingter Wert (mit Subjects als PoV-Regel ohne Bedingung)
        internal void Add(string stat, float value, string form, params string[] subjects)
        {
            object mod = PovRefs.mModOver.Invoke(null, new object[] { StatOf(stat), value, SubjectsOf(subjects) });
            PovRefs.fModForm.SetValue(mod, Enum.Parse(PovRefs.tForm, form));
            Push(mod);
        }

        // Wert mit Bedingung (PoV wertet sie live aus)
        internal void AddWhen(string stat, float value, string form, string condition, float threshold, params string[] subjects)
        {
            object mod = PovRefs.mModWhen.Invoke(null, new object[] { StatOf(stat), value, Enum.Parse(PovRefs.tCondition, condition), threshold });
            PovRefs.fModForm.SetValue(mod, Enum.Parse(PovRefs.tForm, form));
            if (subjects.Length > 0) PovRefs.fModOvers.SetValue(mod, SubjectsOf(subjects));
            Push(mod);
        }

        internal void PushMod(object boxedMod) { Push(boxedMod); }

        void Push(object boxedMod)
        {
            Array arr = Array.CreateInstance(PovRefs.tMod, 1);
            arr.SetValue(boxedMod, 0);
            PovRefs.mAddAllMods.Invoke(Stats, new object[] { arr });
        }

        internal static object StatOf(string stat) { return Enum.Parse(PovRefs.tStat, PovRefs.StatName(stat)); }

        internal static Array SubjectsOf(string[] subjects)
        {
            Array a = Array.CreateInstance(PovRefs.tSubject, subjects.Length);
            for (int i = 0; i < subjects.Length; i++) a.SetValue(Enum.Parse(PovRefs.tSubject, subjects[i]), i);
            return a;
        }
    }

    internal static class Effects
    {
        internal static void Patch(Harmony h)
        {
            h.Patch(PovRefs.mAddStats, null, new HarmonyMethod(typeof(Effects), "AddStatsPostfix"));
        }

        // Eine Ausnahme hier darf PoVs RecomputeStats nicht abbrechen (das StatSet ist schon geleert): alles abgefangen.
        static void AddStatsPostfix(object __0, object __1)
        {
            if (__0 == null) return;
            SpecialS.Forget(__0);   // PoV berechnet dasselbe StatSet neu: Ymir's-Blood-Markierung nur, wenn das Juwel noch steckt
            if (__1 == null) return;
            try { Apply(__0, __1); }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("addstats", "Juwel-Werte nicht berechnet: " + e); }
        }

        static void Apply(object __0, object __1)
        {
            IList socketed;
            try { socketed = PovRefs.mSocketed.Invoke(null, new[] { __1 }) as IList; }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("socketed", "Jewels.Socketed nicht lesbar: " + e.Message); return; }
            if (socketed == null) return;
            Radius.BeginPass();   // jeder Knoten-Mod wird je Neuberechnung hoechstens einmal umgewandelt
            IList zones = null;
            foreach (object entry in socketed)
            {
                string socket = (string)entry.GetType().GetField("Item1").GetValue(entry);
                object gem = entry.GetType().GetField("Item2").GetValue(entry);
                object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                if (kind == null || !KindRegistry.IsOwn((string)PovRefs.fKindId.GetValue(kind))) continue;
                IList rolled = PovRefs.mGemAffixes.Invoke(gem, null) as IList;
                if (rolled == null) continue;
                object zone = null;
                foreach (object r in rolled)
                {
                    string id = (string)PovRefs.fRolledId.GetValue(r);
                    SpecialAffix a = SpecialAffixes.Find(id);
                    if (a == null || a.Apply == null) continue;
                    if (a.Route == Route.R && zone == null)
                    {
                        if (zones == null) zones = PovRefs.mZones.Invoke(null, new[] { __1, (object)false }) as IList;
                        zone = ZoneOf(zones, socket);
                    }
                    try
                    {
                        a.Apply(new EffectContext(__0, __1, gem, zone, socket), (float)PovRefs.fRolledValue.GetValue(r),
                                (string)PovRefs.fRolledRef.GetValue(r));
                    }
                    catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("apply:" + id, "Wirkung " + id + " fehlgeschlagen: " + e); }
                }
            }
        }

        // ------------------------------------------------------------------ LiveWatch
        // Werte, die vom Spielerzustand abhaengen (Kaelte, Buffs, Zustaende, magische Teile, aktive Auren), schreibt der
        // Postfix nur beim Neuberechnen. Alle 0,5 s pruefen, ob sich dieser Zustand geaendert hat, und dann PoVs
        // Progress.RecomputeStats anstossen. Nur fuer den lokalen Spieler und nur mit passend gesockelten Juwelen.
        // Je Affix-Id ein Zustandsteil oder null (ohne Player-Parameter: der Offline-Test kann Valheims Player nicht laden).
        internal static readonly List<Func<string, string>> LiveParts = new List<Func<string, string>>();
        static float nextTick;
        static string lastSignature;

        internal static void Tick(float now)
        {
            if (now < nextTick) return;
            nextTick = now + 0.5f;
            try
            {
                if (!Lookups.Ok(Lookups.ProgressCurrent, "Zustandsabhaengige Juwel-Werte (Progress.Current)") ||
                    !Lookups.Ok(Lookups.RecomputeStats, "Zustandsabhaengige Juwel-Werte (Progress.RecomputeStats)")) return;
                object pr = Lookups.ProgressCurrent.Invoke(null, null);
                Player p = Player.m_localPlayer;
                if (pr == null || p == null) { lastSignature = null; return; }
                string sig = Signature(pr, p);
                if (sig == null) { lastSignature = null; return; }
                if (lastSignature != null && sig != lastSignature) Lookups.RecomputeStats.Invoke(pr, null);
                lastSignature = sig;
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("tick", "LiveWatch: " + e.Message); }
        }

        static string Signature(object pr, Player p)
        {
            IList socketed = PovRefs.mSocketed.Invoke(null, new[] { pr }) as IList;
            if (socketed == null) return null;
            System.Text.StringBuilder sb = null;
            foreach (object entry in socketed)
            {
                object gem = entry.GetType().GetField("Item2").GetValue(entry);
                object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                if (kind == null || !KindRegistry.IsOwn((string)PovRefs.fKindId.GetValue(kind))) continue;
                IList rolled = PovRefs.mGemAffixes.Invoke(gem, null) as IList;
                if (rolled == null) continue;
                foreach (object r in rolled)
                {
                    string id = (string)PovRefs.fRolledId.GetValue(r);
                    string what;
                    if (SpecialS.CounterOf.TryGetValue(id, out what))
                    {
                        if (sb == null) sb = new System.Text.StringBuilder();
                        sb.Append(what).Append('=').Append(SpecialS.CountFor(p, what)).Append(';');
                    }
                    foreach (Func<string, string> part in LiveParts)
                    {
                        string s = part(id);
                        if (s == null) continue;
                        if (sb == null) sb = new System.Text.StringBuilder();
                        sb.Append(s).Append(';');
                    }
                }
            }
            return sb != null ? sb.ToString() : null;
        }

        static object ZoneOf(IList zones, string socket)
        {
            if (zones == null) return null;
            foreach (object z in zones)
                if ((string)PovRefs.fZoneSocket.GetValue(z) == socket) return z;
            return null;
        }
    }
}
