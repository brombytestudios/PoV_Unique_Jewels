// PoV Unique Jewels: 67 zusaetzliche Unique-Juwelen fuer Path of Valheiman 7.x (Entwurf: Docs\PoV-Unique-Jewels-Entwurf.md,
// Bauplan: Docs\PoV-Unique-Jewels-Bauplan.md). PoV wird nur zur Laufzeit per Reflection angesprochen.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(PovGuid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(ClusterGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class PoVUniqueJewelsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "senfdeckel.povuniquejewels";
        public const string PluginName = "PoV Unique Jewels";
        public const string PluginVersion = "1.0.3";
        public const string PovGuid = "treextr.pathofvalheiman";
        public const string ClusterGuid = "senfdeckel.povclusterjewels";

        internal static ManualLogSource Log;
        static readonly HashSet<string> warned = new HashSet<string>();

        internal static void WarnOnce(string key, string text)
        {
            if (!warned.Add(key)) return;
            if (Log != null) Log.LogWarning(text);
        }

        internal static void Note(string text)
        {
            if (Log != null) Log.LogInfo(text);
        }

        internal static bool Ready;
        internal static bool Values;   // Gruppe "werte" vollstaendig: eigene Wirkungen aktiv

        void Awake()
        {
            Log = Logger;
            List<string> missing = new List<string>();
            bool ok;
            try { ok = PovRefs.Resolve(missing); }
            catch (Exception e) { ok = false; missing.Add("Ausnahme: " + e.Message); }
            System.Version pov = PovRefs.PovVersion();
            if (!ok)
            {
                Log.LogWarning("Path of Valheiman " + pov + ": benoetigte Stellen fehlen, PoV Unique Jewels bleibt aus: " +
                               string.Join(", ", missing.ToArray()));
                return;
            }
            if (missing.Count > 0)
                Log.LogWarning("Path of Valheiman " + pov + ": Stellen fehlen, betroffene Wirkungen bleiben aus (die Juwelen bleiben): " +
                               string.Join(", ", missing.ToArray()));
            if (pov == null || pov.Major < 7)
            {
                Log.LogWarning("Path of Valheiman " + pov + " wird nicht unterstuetzt (ab 7.0). PoV Unique Jewels bleibt aus.");
                return;
            }
            Ready = true;
            Note("PoV Unique Jewels " + PluginVersion + " fuer Path of Valheiman " + pov);
            BindConfig();
            Harmony = new Harmony(PluginGuid);
            Start("Nachschlagen", () =>
            {
                Lookups.Resolve();
                if (Lookups.Missing.Count > 0)
                    Log.LogWarning("PoV-Stellen fehlen, betroffene Einzelwirkungen bleiben aus: " + string.Join(", ", Lookups.Missing.ToArray()));
            });
            Start("Juwel-Arten", () => KindRegistry.Register(Harmony, cfgTotalWeight.Value));
            Start("Wirkungszeilen", () => UniqueLines.Patch(Harmony));
            Values = PovRefs.Has("werte");
            if (Values)
            {
                Start("Weg S", () => { SpecialS.BindAll(); SpecialS.Patch(Harmony); });
                if (PovRefs.Has("radius")) Start("Weg R", () => SpecialR.BindAll());
                else Log.LogWarning("Weg R (Umwandlungen im Radius) bleibt aus: " + string.Join(", ", PovRefs.MissingIn("radius").ToArray()));
                Start("Heimdall's Eye", () => SpecialAura.BindAll());
                Start("Weg E", () => { SpecialE.BindAll(); JewelEvents.Patch(Harmony); });
                Start("Juwel-Werte", () => Effects.Patch(Harmony));
            }
            else Log.LogWarning("Eigene Wirkungen (Wege S, R, E, Heimdall's Eye) bleiben aus: " + string.Join(", ", PovRefs.MissingIn("werte").ToArray()));
            if (Values && PovRefs.Has("auswahl")) Start("Auswahl-Zeilen", () => OneOfRolls.Patch(Harmony));
            else if (Values)
                Log.LogWarning("Auswahl-Zeilen werden nicht ergaenzt (Heimdall's Eye traegt dann nur eine Aura-Zeile): " +
                               string.Join(", ", PovRefs.MissingIn("auswahl").ToArray()));
            Start("Selbsttest", () => SelfTest.Patch(Harmony));
        }

        void Update()
        {
            if (!Ready) return;
            if (Values)
            {
                // Die zwei Halbsekunden-Takte teilen sich innerhalb dieses Aufrufs ein Lesen der gesockelten Juwelen
                Sockets.BeginUpdate();
                try
                {
                    Effects.Tick(UnityEngine.Time.time);
                    JewelEvents.Update(UnityEngine.Time.deltaTime, UnityEngine.Time.time);
                }
                finally { Sockets.EndUpdate(); }
            }
            SelfTest.Tick(UnityEngine.Time.time);
        }

        internal static Harmony Harmony;
        internal static ConfigEntry<float> cfgTotalWeight;
        static readonly Dictionary<string, ConfigEntry<bool>> cfgEnable = new Dictionary<string, ConfigEntry<bool>>();

        void BindConfig()
        {
            cfgTotalWeight = Config.Bind("Drops", "TotalPoolWeight", 200f,
                "Gesamtgewicht aller Juwelen dieser Mod im allgemeinen Unique-Pool von PoV (ein gewoehnliches Unique hat 10, " +
                "PoVs Pool ohne Mods etwa 208). 0 = keine Pool-Drops.");
            foreach (JewelDef d in JewelDefs.All)
            {
                ConfigEntry<bool> e = Config.Bind("Drops", "Enable." + d.Key, true,
                    d.Name + " faellt (Pool und Boss). Aus: faellt nicht mehr, vorhandene Exemplare wirken weiter.");
                cfgEnable[d.Key] = e;
                if (!e.Value) KindRegistry.Disabled.Add(d.Key);
            }
            JewelEvents.LogTriggers = Config.Bind("Debug", "LogTriggers", false,
                "Je Ausloesung einer Ereignis-Wirkung (Kill, Treffer, Taumeln, Diener-Block, Draugr-Zahlung) eine Logzeile " +
                "[SFU trigger]. Fuer Spieltests einschalten.").Value;
            foreach (string boss in BossTables.Bosses())
            {
                ConfigEntry<float> c = Config.Bind("Drops", "BossChance." + boss, BossTables.ChanceOf(boss),
                    "Chance, dass " + boss + " eines seiner Juwelen dieser Mod fallen laesst (0 = keine Boss-Tabelle). " +
                    "Zum Vergleich: PoVs eigene Boss-Juwelen 0,04 bis 0,1.");
                BossTables.Chances[boss] = Math.Max(0f, c.Value);
            }
        }

        static void Start(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Log.LogError(what + " fehlgeschlagen: " + e); }
        }

        static void Start(string what, Func<int> a)
        {
            try { a(); }
            catch (Exception e) { Log.LogError(what + " fehlgeschlagen: " + e); }
        }
    }
}
