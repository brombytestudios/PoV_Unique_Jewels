// Weg E im Spiel: Werte der gesockelten Juwelen (alle 0,5 s aus Progress.Current), Hooks fuer Kill (PoVs EventGains.Fire),
// Treffer und Taumeln (Character.ApplyDamage, Character.Stagger), Diener-Block (Humanoid.BlockAttack) und der Takt fuer
// Sprossen und Draugr's Bargain. Nur fuer den lokalen Spieler. Die Logik selbst steht in SpecialE.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class JewelEvents
    {
        const string Offering = "sfu.kill-blood-offering", Tithe = "sfu.kill-blood-tithe", Scarred = "sfu.stagger-hit-recover",
                     Draugr = "sfu.reserved-life-loss", MinionBlock = "sfu.minion-block-heal", Spring = "sfu.fragile-sprout",
                     Wounded = "sfu.wounded-sprout", Volva = "sfu.curse-kill-immunity";

        static readonly HashSet<string> Ids = new HashSet<string> { Offering, Tithe, Scarred, Draugr, MinionBlock, Spring, Wounded, Volva };

        internal static bool Handles(string id) { return Ids.Contains(id); }

        // Summe der Wuerfe je E-Zeile (mehrere gesockelte Juwelen mit derselben Zeile addieren sich)
        internal static Dictionary<string, float> Sum(IEnumerable<KeyValuePair<string, float>> rolls)
        {
            Dictionary<string, float> d = new Dictionary<string, float>();
            foreach (KeyValuePair<string, float> r in rolls)
            {
                if (!Ids.Contains(r.Key)) continue;
                float v;
                d.TryGetValue(r.Key, out v);
                d[r.Key] = v + r.Value;
            }
            return d;
        }

        static Dictionary<string, float> values = new Dictionary<string, float>();

        // Config Debug/LogTriggers: je Ausloesung eine Logzeile (Spieltest-Nachweis)
        internal static bool LogTriggers;

        static void Trace(string what) { if (LogTriggers) PoVUniqueJewelsPlugin.Note("[SFU trigger] " + what); }

        internal static float Value(string id)
        {
            float v;
            return values.TryGetValue(id, out v) ? v : 0f;
        }

        // Werte aus den gesockelten eigenen Juwelen des lokalen Fortschritts
        internal static void Refresh()
        {
            object pr = Lookups.Ok(Lookups.ProgressCurrent, "Weg E (Progress.Current)") ? Lookups.ProgressCurrent.Invoke(null, null) : null;
            if (pr == null) { values = new Dictionary<string, float>(); return; }
            List<KeyValuePair<string, float>> rolls = new List<KeyValuePair<string, float>>();
            IList socketed = PovRefs.mSocketed.Invoke(null, new[] { pr }) as IList;
            if (socketed != null)
                foreach (object entry in socketed)
                {
                    object gem = entry.GetType().GetField("Item2").GetValue(entry);
                    object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                    if (kind == null || !KindRegistry.IsOwn((string)PovRefs.fKindId.GetValue(kind))) continue;
                    IList rolled = PovRefs.mGemAffixes.Invoke(gem, null) as IList;
                    if (rolled == null) continue;
                    foreach (object r in rolled)
                        rolls.Add(new KeyValuePair<string, float>((string)PovRefs.fRolledId.GetValue(r), (float)PovRefs.fRolledValue.GetValue(r)));
                }
            values = Sum(rolls);
        }

        // ------------------------------------------------------------------ Zustand
        static readonly SproutStacks springStacks = new SproutStacks(10, true);
        static readonly SproutStacks woundedStacks = new SproutStacks(5, false);
        static readonly DraugrLedger ledger = new DraugrLedger(2f);
        static float nextRefresh, regenAcc;
        static bool inHit, hitCounts, staggeredDuring;
        static float hpBefore;

        // ------------------------------------------------------------------ Hooks
        internal static void Patch(Harmony h)
        {
            if (Lookups.Ok(Lookups.EventGainsFire, "Blood Offering und Blood Tithe (EventGains.Fire)"))
                h.Patch(Lookups.EventGainsFire, null, new HarmonyMethod(typeof(JewelEvents), "FirePostfix"));
            HookValheim(h);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HookValheim(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(Character), "ApplyDamage"), new HarmonyMethod(typeof(JewelEvents), "DamagePrefix"),
                    new HarmonyMethod(typeof(JewelEvents), "DamagePostfix"));
            h.Patch(AccessTools.Method(typeof(Character), "Stagger"), null, new HarmonyMethod(typeof(JewelEvents), "StaggerPostfix"));
            h.Patch(AccessTools.Method(typeof(Humanoid), "BlockAttack"), null, new HarmonyMethod(typeof(JewelEvents), "BlockPostfix"));
        }

        // PoVs EventGains.Fire(Trigger, StatSet): Kill kommt aus XpSources.Award (Kill-Gutschrift des lokalen Spielers)
        static void FirePostfix(object __0)
        {
            try
            {
                if (__0 == null || __0.ToString() != "Kill") return;
                float[] sum = null;
                foreach (string id in new[] { Offering, Tithe })
                {
                    float v = Value(id);
                    if (v <= 0f) continue;
                    float[] s = KillShares.Of(id, v);
                    if (sum == null) sum = new float[3];
                    for (int i = 0; i < 3; i++) sum[i] += s[i];
                }
                if (sum != null)
                {
                    ApplyShares(sum);
                    Trace("Kill: Leben " + sum[0] + ", Rune Shield " + sum[1] + ", Eitr " + sum[2] + " (Anteile vom Maximum)");
                }
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("ev-kill", "Kill-Wirkung: " + e.Message); }
        }

        static void ApplyShares(float[] s)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead()) return;
            if (s[0] > 0f) p.Heal(p.GetMaxHealth() * s[0], true);
            else if (s[0] < 0f) p.SetHealth(Math.Max(1f, p.GetHealth() + p.GetMaxHealth() * s[0]));   // der Kill-Preis toetet nie
            if (s[2] != 0f) p.AddEitr(p.GetMaxEitr() * s[2]);
            if (s[1] != 0f) Shield(s[1]);
        }

        static void Shield(float share)
        {
            MethodInfo m = share > 0f ? Lookups.ShieldFeed : Lookups.ShieldSpend;
            if (!Lookups.Ok(Lookups.ShieldMax, "Rune-Shield-Anteil beim Kill (EnergyShield.Max)") ||
                !Lookups.Ok(m, "Rune-Shield-Anteil beim Kill (EnergyShield." + (share > 0f ? "Feed" : "Spend") + ")")) return;
            float amount = (float)Lookups.ShieldMax.Invoke(null, null) * Math.Abs(share);
            if (amount > 0f) m.Invoke(null, new object[] { amount });
        }

        static void DamagePrefix(Character __instance, HitData hit)
        {
            inHit = false;
            if (__instance == null || __instance != Player.m_localPlayer || __instance.IsDead() || hit == null) return;
            inHit = true;
            staggeredDuring = false;
            hitCounts = hit.m_hitType == HitData.HitType.EnemyHit || hit.m_hitType == HitData.HitType.PlayerHit;
            hpBefore = __instance.GetHealth();
        }

        static void StaggerPostfix(Character __instance)
        {
            if (inHit && __instance == Player.m_localPlayer) staggeredDuring = true;
        }

        static void DamagePostfix(Character __instance)
        {
            if (!inHit || __instance != Player.m_localPlayer) return;
            inHit = false;
            if (!hitCounts) return;
            try
            {
                float lost = hpBefore - __instance.GetHealth();
                if (Value(Spring) > 0f) springStacks.OnHit();
                float wv = Value(Wounded);
                if (wv > 0f) { woundedStacks.Max = (int)Math.Round(wv); woundedStacks.OnHit(); }
                float heal = ScarredHide.Recover(lost, Value(Scarred), staggeredDuring);
                if (Value(Draugr) > 0f && lost > 0f)
                {
                    // Reservierten Teil zurueckgeben, bevor Valheim im naechsten FixedUpdate den Tod prueft; spaeter faellig.
                    // Reserviert wird hoechstens das Leben vor dem Treffer; der Rest wirkt sofort.
                    float excess = ledger.Reserve(lost, UnityEngine.Time.time, hpBefore);
                    float taken = lost - excess;
                    if (taken > 0f) __instance.SetHealth(__instance.GetHealth() + taken);
                    SaveDebt((Player)__instance);
                    Trace("Draugr: " + taken + " Leben reserviert, " + excess + " sofort, offen " + ledger.Reserved);
                }
                if (heal > 0f) { __instance.Heal(heal, true); Trace("Taumel-Treffer: " + lost + " Schaden, " + heal + " Leben zurueck"); }
                if (springStacks.Stacks + woundedStacks.Stacks > 0 || wv > 0f) Trace("Treffer: Sprossen Spring " + springStacks.Stacks + ", Wounded " + woundedStacks.Stacks);
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("ev-hit", "Treffer-Wirkung: " + e.Message); }
        }

        static MethodInfo mMinionIs;
        static bool minionLookupDone;

        // Diener des lokalen Spielers (PoVs Minions.Is, von diesem Client gesteuert) heilen sich beim Blocken
        static void BlockPostfix(Humanoid __instance, bool __result)
        {
            if (!__result || __instance == null || __instance is Player) return;
            float v = Value(MinionBlock);
            if (v <= 0f) return;
            try
            {
                if (!minionLookupDone) { mMinionIs = AccessTools.Method("PassiveTree.Minions:Is", new[] { typeof(UnityEngine.Component) }); minionLookupDone = true; }
                if (!Lookups.Ok(mMinionIs, "Diener-Block (Minions.Is)")) return;
                if (!(bool)mMinionIs.Invoke(null, new object[] { __instance }) || !__instance.IsOwner()) return;
                __instance.Heal(__instance.GetMaxHealth() * v / 100f, true);
                Trace("Diener-Block: " + __instance.m_name + " heilt " + v + " %");
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("ev-block", "Diener-Block: " + e.Message); }
        }

        // ------------------------------------------------------------------ Takt (Plugin.Update)
        internal static void Update(float dt, float now)
        {
            try
            {
                if (now >= nextRefresh) { nextRefresh = now + 0.5f; Refresh(); }
                TickPlayer(dt, now);
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("ev-tick", "Weg-E-Takt: " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TickPlayer(float dt, float now)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead())
            {
                if (p != null && ledger.Reserved > 0f) { ledger.Reset(); SaveDebt(p); }   // Tod tilgt die Schuld
                springStacks.Reset(); woundedStacks.Reset(); ledger.Reset(); regenAcc = 0f;
                debtOwner = null;
                Status("sfu-sprouts", null, 0); Status("sfu-draugr", null, 0);
                return;
            }
            if (!ReferenceEquals(p, debtOwner)) { debtOwner = p; LoadDebt(p, now); }   // offene Schuld ueberdauert Ausloggen
            float sv = Value(Spring);
            if (sv > 0f) { springStacks.Max = (int)Math.Round(sv); springStacks.Tick(dt); } else springStacks.Reset();
            woundedStacks.Tick(dt);
            int stacks = springStacks.Stacks + woundedStacks.Stacks;
            regenAcc += dt;
            while (regenAcc >= 1f)
            {
                regenAcc -= 1f;
                if (stacks > 0) p.Heal(p.GetMaxHealth() * SproutStacks.RegenShare(stacks), false);
            }
            Status("sfu-sprouts", "Fragile Sprouts", stacks);
            float due = ledger.Due(now);
            if (due > 0f)
            {
                p.SetHealth(p.GetHealth() - due);   // Valheim prueft den Tod im naechsten FixedUpdate
                SaveDebt(p);
                Trace("Draugr: " + due + " Leben jetzt verloren");
            }
            Status("sfu-draugr", "Draugr's Bargain", (int)Math.Ceiling(ledger.Reserved));
        }

        // Offene Draugr-Schuld im Charakter (Player.m_customData, mit dem Profil gespeichert): Ausloggen tilgt sie nicht.
        const string DebtKey = "sfu.draugr";
        static Player debtOwner;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SaveDebt(Player p)
        {
            if (p == null || p.m_customData == null) return;
            if (ledger.Reserved > 0f) p.m_customData[DebtKey] = ledger.Reserved.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            else p.m_customData.Remove(DebtKey);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void LoadDebt(Player p, float now)
        {
            ledger.Reset();
            string s;
            float v;
            if (p.m_customData == null || !p.m_customData.TryGetValue(DebtKey, out s)) return;
            if (!float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || !(v > 0f)) return;
            ledger.Reserved = v;
            ledger.LastHit = now;   // nach dem Einloggen noch einmal die volle Frist
            Trace("Draugr: offene Schuld " + v + " aus dem Charakter geladen");
        }

        // Anzeige ueber PoVs TimedStatus (7.0.2 ohne, 7.2.1 mit wiki-Parameter)
        static readonly Dictionary<string, int> shown = new Dictionary<string, int>();

        static void Status(string key, string name, int count)
        {
            int last;
            shown.TryGetValue(key, out last);
            if (last == count) return;
            shown[key] = count;
            try
            {
                MethodInfo mShow = Lookups.StatusShow, mHide = Lookups.StatusHide;
                if (count <= 0) { if (Lookups.Ok(mHide, "Statusanzeige (TimedStatus.Hide)")) mHide.Invoke(null, new object[] { key }); return; }
                if (!Lookups.Ok(mShow, "Statusanzeige (TimedStatus.Show)")) return;
                bool harmful = key == "sfu-draugr";
                string tip = harmful ? "Life lost to hits is still to come." : "Each sprout regenerates 0.5% of life per second.";
                object[] args = new object[mShow.GetParameters().Length];
                object[] head = { key, name, tip, "jewel:sfu", 3600f, harmful, count.ToString(), true, false };
                for (int i = 0; i < args.Length; i++) args[i] = i < head.Length ? head[i] : null;
                mShow.Invoke(null, args);
            }
            catch (Exception e) { PoVUniqueJewelsPlugin.WarnOnce("ev-status", "Statusanzeige: " + e.Message); }
        }
    }
}
