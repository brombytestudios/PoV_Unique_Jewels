// Alle PoV-Typen und -Member, die PoV Unique Jewels braucht, an einer Stelle aufgeloest (Reflection, keine Referenz auf
// PathOfValheiman.dll). Fehlt etwas, bleibt die Mod aus und meldet die Liste.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class PovRefs
    {
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // Typen
        public static Type tJewels, tKind, tGem, tZone, tProgress, tTree, tNode, tPlugin;
        public static Type tUniqueItems, tUDef, tLootAffixes, tADef, tTier, tRolled, tLine;
        public static Type tGemEffects, tStatSet, tMod, tStat, tForm, tSubject, tCondition, tMiniJson;
        public static Type tItemCorruption, tItemRarity;

        // Felder
        public static FieldInfo fAll, fIcons, fKindId, fKindFixedRadius, fKindGlobalWeight, fKindGlobalMinLevel,
            fGemKind, fZoneSocket, fProgressAllocated, fTreeNodes, fNodeId, fNodeMods, fNodePos, fNodeSize, fModForm, fModOvers,
            fUDefs, fUDefId, fUDefRevision, fUDefLines, fRolledId, fRolledValue, fRolledRef,
            fADefId, fADefPlace, fADefText, fADefTiers, fADefWhole, fADefModRef, fTierMin, fTierMax, fTierWeight,
            fBorn, fPovVersion, fLineOneOf, fLineAffix, fLineWeight, fLineDistinct;

        // Methoden und Konstruktoren
        public static ConstructorInfo ctorKind;
        public static MethodInfo mReadLine, mRead, mRoll, mAffixAdd, mAffixFind, mAddStats, mAddAllMods, mModWhen, mModOver,
            mMiniParse, mSocketed, mZones, mInside, mBoostOf, mGemAffixes, mLineCountAt, mRollLine;

        // Gruppen: "kern" (Arten anmelden, Wirkungszeilen einspeisen) ist Pflicht. Fehlt etwas aus "werte" (eigene Wirkungen
        // der Wege S, R, E und Heimdall's Eye) oder "radius" (nur Weg R), faellt nur dieser Teil aus; die Juwelen bleiben,
        // ihre PoV-eigenen Zeilen wirken weiter. "auswahl": siehe unten in Resolve.
        static List<string> miss;
        static string group;
        static readonly Dictionary<string, List<string>> missingIn = new Dictionary<string, List<string>>();

        // Nur fuer den Offline-Test: diese Namen gelten als fehlend (Format wie in der Fehlerliste, z. B. "Jewels.Zones(2)").
        internal static readonly HashSet<string> Pretend = new HashSet<string>();

        // Zaehlt jedes Resolve: Fast bindet seine Zugriffe neu, wenn sich der Stempel aendert
        internal static int Stamp;

        internal static bool Has(string g)
        {
            List<string> l;
            return !missingIn.TryGetValue(g, out l) || l.Count == 0;
        }

        internal static List<string> MissingIn(string g)
        {
            List<string> l;
            return missingIn.TryGetValue(g, out l) ? l : new List<string>();
        }

        // true, wenn der Kern vollstaendig ist; missing enthaelt alles Fehlende mit Gruppe
        internal static bool Resolve(List<string> missing)
        {
            miss = missing;
            missingIn.Clear();
            Stamp++;

            group = "kern";
            tJewels = T("PassiveTree.Jewels");
            tKind = T("PassiveTree.Jewels+Kind");
            tGem = T("PassiveTree.Jewels+Gem");
            tPlugin = T("PassiveTree.Plugin");
            tUniqueItems = T("PassiveTree.Loot.UniqueItems");
            tUDef = T("PassiveTree.Loot.UniqueItems+Def");
            tLootAffixes = T("PassiveTree.LootAffixes");
            tADef = T("PassiveTree.LootAffixes+Def");
            tTier = T("PassiveTree.LootAffixes+Tier");
            tStat = T("PassiveTree.Stat");
            tMiniJson = T("PassiveTree.MiniJson");
            tItemCorruption = T("PassiveTree.ItemCorruption");
            tItemRarity = T("PassiveTree.ItemRarity");
            fAll = F(tJewels, "All");
            fIcons = F(tJewels, "icons");
            fKindId = F(tKind, "Id");
            fKindFixedRadius = F(tKind, "FixedRadius");
            fKindGlobalWeight = F(tKind, "GlobalWeight");
            fKindGlobalMinLevel = F(tKind, "GlobalMinLevel");
            fGemKind = F(tGem, "Kind");
            fUDefs = F(tUniqueItems, "defs");
            fUDefId = F(tUDef, "Id");
            fUDefRevision = F(tUDef, "Revision");
            fUDefLines = F(tUDef, "Lines");
            fADefId = F(tADef, "Id");
            fADefPlace = F(tADef, "Place");
            fADefText = F(tADef, "Text");
            fADefTiers = F(tADef, "Tiers");
            fADefWhole = F(tADef, "Whole");
            fADefModRef = F(tADef, "ModRef");
            fTierMin = F(tTier, "Min");
            fTierMax = F(tTier, "Max");
            fTierWeight = F(tTier, "Weight");
            fBorn = F(tItemCorruption, "born");
            fPovVersion = F(tPlugin, "VERSION");
            if (tKind != null && tItemRarity != null)
            {
                Type nullableRarity = typeof(Nullable<>).MakeGenericType(tItemRarity);
                ctorKind = tKind.GetConstructor(All, null,
                    new[] { typeof(string), typeof(string), typeof(Color), nullableRarity, typeof(string) }, null);
            }
            if (ctorKind == null) Miss("Jewels.Kind(string, string, Color, ItemRarity?, string)");
            Type dict = typeof(Dictionary<string, object>);
            Type probs = typeof(List<string>);
            mReadLine = M(tUniqueItems, "ReadLine", dict, typeof(string), probs);
            mRead = M(tUniqueItems, "Read", dict, probs);
            mAffixAdd = M(tLootAffixes, "Add", tADef);
            mAffixFind = M(tLootAffixes, "Find", typeof(string));
            mMiniParse = M(tMiniJson, "Parse", typeof(string));

            group = "werte";
            tProgress = T("PassiveTree.Progress");
            tRolled = T("PassiveTree.LootAffixes+Rolled");
            tGemEffects = T("PassiveTree.GemEffects");
            tStatSet = T("PassiveTree.StatSet");
            tMod = T("PassiveTree.Mod");
            tForm = T("PassiveTree.Form");
            tSubject = T("PassiveTree.Subject");
            tCondition = T("PassiveTree.Condition");
            fModForm = F(tMod, "Form");
            fModOvers = F(tMod, "Overs");
            fRolledId = F(tRolled, "Id");
            fRolledValue = F(tRolled, "Value");
            fRolledRef = F(tRolled, "Ref");
            mRoll = M(tUniqueItems, "Roll", tUDef, typeof(int));
            mAddStats = M(tGemEffects, "AddStats", tStatSet, tProgress);
            if (tMod != null) mAddAllMods = M(tStatSet, "AddAll", typeof(IEnumerable<>).MakeGenericType(tMod));
            else Miss("StatSet.AddAll(1)");
            mModWhen = M(tMod, "When", tStat, typeof(float), tCondition, typeof(float));
            mModOver = M(tMod, "Over_", tStat, typeof(float), tSubject != null ? tSubject.MakeArrayType() : null);
            mSocketed = M(tJewels, "Socketed", tProgress);
            mGemAffixes = tGem != null ? AccessTools.PropertyGetter(tGem, "Affixes") : null;
            if (mGemAffixes == null) Miss("Jewels.Gem.Affixes");

            group = "radius";
            tZone = T("PassiveTree.Jewels+Zone");
            tTree = T("PassiveTree.Tree");
            tNode = T("PassiveTree.Node");
            fZoneSocket = F(tZone, "Socket");
            fProgressAllocated = F(tProgress, "Allocated");
            fTreeNodes = F(tTree, "Nodes");
            fNodeId = F(tNode, "Id");
            fNodeMods = F(tNode, "Mods");
            fNodePos = F(tNode, "Pos");
            fNodeSize = F(tNode, "Size");
            mZones = M(tJewels, "Zones", tProgress, typeof(bool));
            mInside = M(tJewels, "Inside", typeof(Vector2), tZone);
            mBoostOf = M(tJewels, "BoostOf", tProgress, tNode);
            if (!Has("werte")) Miss("(Gruppe werte unvollstaendig)");

            // Auswahl-Zeilen mit mehr als einer Zeile (OneOfRolls, Heimdall's Eye). Fehlt hier etwas, traegt das Juwel wie
            // bei PoV ueblich nur eine der Auswahl-Zeilen; alles andere bleibt.
            group = "auswahl";
            tLine = T("PassiveTree.Loot.UniqueItems+Line");
            fLineOneOf = F(tLine, "OneOf");
            fLineAffix = F(tLine, "Affix");
            fLineWeight = F(tLine, "Weight");
            fLineDistinct = F(tLine, "Distinct");
            mLineCountAt = M(tLine, "CountAt", typeof(int));
            mRollLine = M(tUniqueItems, "RollLine", tLine, tRolled != null ? typeof(List<>).MakeGenericType(tRolled) : null, typeof(int));
            Stamp++;
            return Has("kern");
        }

        static void Miss(string what)
        {
            List<string> l;
            if (!missingIn.TryGetValue(group, out l)) missingIn[group] = l = new List<string>();
            l.Add(what);
            miss.Add(group + ": " + what);
        }
        static Type T(string name)
        {
            Type t = Pretend.Contains(name) ? null : AccessTools.TypeByName(name);
            if (t == null) Miss(name);
            return t;
        }

        static FieldInfo F(Type t, string name)
        {
            string what = (t != null ? t.Name : "?") + "." + name;
            FieldInfo f = t != null && !Pretend.Contains(what) ? t.GetField(name, All) : null;
            if (f == null) Miss(what);
            return f;
        }

        static MethodInfo M(Type t, string name, params Type[] args)
        {
            string what = (t != null ? t.Name : "?") + "." + name + "(" + args.Length + ")";
            MethodInfo m = null;
            if (t != null && Array.IndexOf(args, null) < 0 && !Pretend.Contains(what)) m = t.GetMethod(name, All, null, args, null);
            if (m == null) Miss(what);
            return m;
        }

        // PoV 7.0.x nennt die Attribute Might/Finesse/Spirit, ab 7.1 Strength/Dexterity/Intelligence. Unsere Definitionen
        // nutzen die neuen Namen; hier wird auf den Namen der laufenden PoV-Version abgebildet.
        static readonly string[][] StatAliases = {
            new[] { "AttrStrength", "AttrMight" }, new[] { "AttrDexterity", "AttrFinesse" }, new[] { "AttrIntelligence", "AttrSpirit" } };

        // Seit 1.0.3 mit Speicher je Name (die Werte-Rechnung fragt je Knoten-Mod): gleiche Antwort wie StatNameOf
        static readonly Dictionary<string, string> statNameCache = new Dictionary<string, string>();
        static Type statNameFor;

        internal static string StatName(string name)
        {
            if (name == null || Fast.Reference) return StatNameOf(name);
            if (!ReferenceEquals(statNameFor, tStat)) { statNameCache.Clear(); statNameFor = tStat; }
            string s;
            if (!statNameCache.TryGetValue(name, out s)) { s = StatNameOf(name); statNameCache[name] = s; }
            return s;
        }

        static string StatNameOf(string name)
        {
            if (tStat == null || Enum.IsDefined(tStat, name)) return name;
            foreach (string[] a in StatAliases)
                if (a[0] == name && Enum.IsDefined(tStat, a[1])) return a[1];
            return name;
        }

        internal static string MapStatNames(string json)
        {
            foreach (string[] a in StatAliases)
                if (json.Contains(a[0])) json = json.Replace("\"" + a[0] + "\"", "\"" + StatName(a[0]) + "\"");
            return json;
        }

        // Version von Path of Valheiman (PassiveTree.Plugin.VERSION), null wenn nicht lesbar.
        internal static System.Version PovVersion()
        {
            try
            {
                string v = fPovVersion != null ? fPovVersion.GetValue(null) as string : null;
                return string.IsNullOrEmpty(v) ? null : new System.Version(v);
            }
            catch (Exception) { return null; }
        }
    }
}
