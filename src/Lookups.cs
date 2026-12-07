// PoV-Stellen, die einzelne Wirkungen brauchen (nicht der Kern in PovRefs). Beim Start einmal aufgeloest; was fehlt, steht
// in Missing und wird gemeldet (Plugin.Awake, sfu_selftest), statt dass eine Wirkung still 0 liefert. Was sich offline nicht
// laden laesst (Valheim-Typen in Signaturen), steht in Unloadable.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class Lookups
    {
        internal static readonly List<string> Missing = new List<string>();
        internal static readonly List<string> Unloadable = new List<string>();

        // Weg S
        internal static MethodInfo RarityOf, ElementalAilments, Chill, ResistCap;
        // Weg E und Anzeige
        internal static MethodInfo EventGainsFire, ShieldMax, ShieldFeed, ShieldSpend, MinionIs, StatusShow, StatusHide, GateOn;
        internal static Type Trigger;
        internal static FieldInfo ModGates;
        // Neuberechnung
        internal static MethodInfo ProgressCurrent, RecomputeStats;
        // Weg R wie PoVs RecomputeStats/AddNodeStats
        internal static MethodInfo Boosted, TreeRows, NodeBoosts, WithSmallBoost, WithPortalBoost, Areas;
        internal static FieldInfo AreaGranted, AreaMuted, FreeByAffix, ProgressPlayer, NodeBroken;
        // Heimdall's Eye
        internal static MethodInfo GemAurasHas, GemCatalogFind;
        internal static FieldInfo GemAurasHeld, HeldUntil;

        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        // Zaehlt jedes Resolve: Fast bindet seine Zugriffe neu, wenn sich der Stempel aendert
        internal static int Stamp;

        internal static void Resolve()
        {
            Missing.Clear();
            Unloadable.Clear();
            Stamp++;
            RarityOf = Method("Valheiman.Api.Items", "RarityOf", 1);
            ElementalAilments = Method("PassiveTree.DamageNet", "ElementalAilments", 1);
            Chill = Method("PassiveTree.Gems.SpellGems", "Chill", 1);
            ResistCap = Method("PassiveTree.Resistances", "Cap", 2);
            EventGainsFire = Method("PassiveTree.EventGains", "Fire", 2);
            ShieldMax = Getter("PassiveTree.EnergyShield", "Max");
            ShieldFeed = Method("PassiveTree.EnergyShield", "Feed", 1);
            ShieldSpend = Method("PassiveTree.EnergyShield", "Spend", 1);
            MinionIs = Method("PassiveTree.Minions", "Is", 1);
            StatusShow = Method("PassiveTree.TimedStatus", "Show", -1);
            StatusHide = Method("PassiveTree.TimedStatus", "Hide", 1);
            GateOn = Method("PassiveTree.Gate", "On", 3);
            Trigger = TypeOf("PassiveTree.Trigger");
            ModGates = Field("PassiveTree.Mod", "Gates");
            ProgressCurrent = Getter("PassiveTree.Progress", "Current");
            RecomputeStats = Method("PassiveTree.Progress", "RecomputeStats", 0);
            Boosted = Method("PassiveTree.Progress", "Boosted", 3);
            TreeRows = Method("PassiveTree.Progress", "TreeRows", 1);
            NodeBoosts = Method("PassiveTree.Jewels", "NodeBoosts", 1);
            WithSmallBoost = Method("PassiveTree.JotunHeir", "WithSmallBoost", 3);
            WithPortalBoost = Method("PassiveTree.NornOracle", "WithPortalBoost", 4);
            Areas = Method("PassiveTree.GemEffects", "Areas", 1);
            AreaGranted = Field("PassiveTree.GemEffects+AreaFx", "Granted");
            AreaMuted = Field("PassiveTree.GemEffects+AreaFx", "Muted");
            FreeByAffix = Field("PassiveTree.Progress", "FreeByAffix");
            ProgressPlayer = Field("PassiveTree.Progress", "player");
            NodeBroken = Field("PassiveTree.Node", "Broken");
            GemAurasHas = Method("PassiveTree.Gems.GemAuras", "Has", 1);
            GemCatalogFind = Method("PassiveTree.Gems.GemCatalog", "Find", 1);
            GemAurasHeld = Field("PassiveTree.Gems.GemAuras", "held");
            HeldUntil = Field("PassiveTree.Gems.GemAuras+Held", "Until");
            Stamp++;
        }

        static Type TypeOf(string name)
        {
            Type t = AccessTools.TypeByName(name);
            if (t == null) Missing.Add(name);
            return t;
        }

        // Methode nach Name und Parameterzahl (-1 = beliebig); genau eine muss passen, sonst gilt sie als fehlend
        static MethodInfo Method(string type, string name, int args)
        {
            string what = type + "." + name;
            Type t = AccessTools.TypeByName(type);
            if (t == null) { Missing.Add(what); return null; }
            MethodInfo found = null;
            int count = 0;
            foreach (MethodInfo m in t.GetMethods(All))
            {
                if (m.Name != name) continue;
                try
                {
                    if (args >= 0 && m.GetParameters().Length != args) continue;
                }
                catch (Exception e) { Unloadable.Add(what + " (" + e.GetType().Name + ")"); return null; }
                found = m; count++;
            }
            if (found == null) { Missing.Add(what); return null; }
            if (count != 1) { Missing.Add(what + " (mehrdeutig: " + count + ")"); return null; }
            return found;
        }

        static MethodInfo Getter(string type, string name)
        {
            Type t = AccessTools.TypeByName(type);
            MethodInfo m = t != null ? AccessTools.PropertyGetter(t, name) : null;
            if (m == null) Missing.Add(type + "." + name);
            return m;
        }

        static FieldInfo Field(string type, string name)
        {
            Type t = AccessTools.TypeByName(type);
            FieldInfo f = t != null ? t.GetField(name, All) : null;
            if (f == null) Missing.Add(type + "." + name);
            return f;
        }

        // An der Stelle, an der eine fehlende Methode gebraucht wird: einmal warnen
        internal static bool Ok(object member, string what)
        {
            if (member != null) return true;
            PoVUniqueJewelsPlugin.WarnOnce("lookup:" + what, "PoV-Stelle fehlt, " + what + " bleibt ohne Wirkung.");
            return false;
        }
    }
}
