// Boss-Tabellen ueber PoVs Valheiman.Api.Loot.AddTable: je Boss eine Tabelle "sfu.boss-<prefab>" (PoV verlangt einen Punkt
// in der Id) mit den Juwelen dieses Bosses (Gewicht 1), 1 Versuch, Chance aus der Config. Chance 0 oder nur abgeschaltete
// Juwelen: keine Tabelle. Register ist wiederholbar (entfernt zuerst die eigenen Tabellen) und laeuft nach jedem
// Katalog-Laden (UniqueItems.Read-Postfix). PoVs eigene Katalog-Tabellen (LootCatalog.Tables) bleiben unberuehrt.
// Seit 1.0.2 stehen QuantityAttempts und RarityChance der Tabelle aus: PoVs LootTable hat beide als Voreinstellung an,
// dann rechnet LootExt.RollTable Versuche x Menge des Kills und Chance x (1 + Seltenheit). Der Entwurf sagt "Chance pro
// Kill" wie in der Config; bis 1.0.1 konnte ein Boss deshalb mehr als ein Juwel der Tabelle fallen lassen (Sammellauf
// 06.12.2026: 2 Juwelen bei Eikthyr mit Chance 1).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class BossTables
    {
        internal const string Prefix = "sfu.boss-";

        // Chance je Boss-Prefab (die Config schreibt hier hinein)
        internal static readonly Dictionary<string, float> Chances = new Dictionary<string, float> {
            { "Eikthyr", 0.04f }, { "gd_king", 0.04f }, { "Bonemass", 0.04f }, { "Dragon", 0.03f }, { "GoblinKing", 0.03f },
            { "SeekerQueen", 0.03f }, { "Fader", 0.03f }, { "PT_Morgrim", 0.03f }, { "PT_MistMother", 0.03f }, { "PT_Rungard", 0.03f } };

        internal static float ChanceOf(string boss)
        {
            float c;
            return Chances.TryGetValue(boss, out c) ? c : 0.03f;
        }

        static readonly List<string> registered = new List<string>();

        // Bosse in der Reihenfolge der Definitionen
        internal static List<string> Bosses()
        {
            List<string> l = new List<string>();
            foreach (JewelDef d in JewelDefs.All) if (d.Boss != null && !l.Contains(d.Boss)) l.Add(d.Boss);
            return l;
        }

        static void SetIfThere(Type t, object o, string field, object value)
        {
            FieldInfo f = t.GetField(field);
            if (f != null) f.SetValue(o, value);
        }

        internal static int Register()
        {
            Type tLoot = AccessTools.TypeByName("Valheiman.Api.Loot");
            Type tTable = AccessTools.TypeByName("Valheiman.Api.LootTable");
            Type tEntry = AccessTools.TypeByName("Valheiman.Api.LootEntry");
            MethodInfo add = tLoot != null ? AccessTools.Method(tLoot, "AddTable") : null;
            MethodInfo remove = tLoot != null ? AccessTools.Method(tLoot, "RemoveTable") : null;
            if (add == null || remove == null || tTable == null || tEntry == null)
            {
                PoVUniqueJewelsPlugin.WarnOnce("boss-api", "Valheiman.Api.Loot fehlt: keine Boss-Tabellen.");
                return 0;
            }
            foreach (string id in registered) remove.Invoke(null, new object[] { id });
            registered.Clear();
            ConstructorInfo entryCtor = tEntry.GetConstructor(new[] { typeof(string), typeof(float), typeof(int), typeof(int) });
            int n = 0;
            foreach (string boss in Bosses())
            {
                float chance = ChanceOf(boss);
                if (chance <= 0f) continue;
                object table = Activator.CreateInstance(tTable);
                IList entries = (IList)Activator.CreateInstance(tTable.GetField("Entries").FieldType);
                foreach (JewelDef d in JewelDefs.All)
                    if (d.Boss == boss && !KindRegistry.Disabled.Contains(d.Key))
                        entries.Add(entryCtor.Invoke(new object[] { d.Id, 1f, 1, 1 }));
                if (entries.Count == 0) continue;
                IList creatures = (IList)Activator.CreateInstance(tTable.GetField("Creatures").FieldType);
                creatures.Add(boss);
                string id = Prefix + boss;
                tTable.GetField("Id").SetValue(table, id);
                tTable.GetField("Entries").SetValue(table, entries);
                tTable.GetField("Attempts").SetValue(table, 1f);
                tTable.GetField("Chance").SetValue(table, chance);
                SetIfThere(tTable, table, "QuantityAttempts", false);
                SetIfThere(tTable, table, "RarityChance", false);
                tTable.GetField("Creatures").SetValue(table, creatures);
                if ((bool)add.Invoke(null, new[] { table })) { registered.Add(id); n++; }
                else PoVUniqueJewelsPlugin.WarnOnce("boss-add:" + id, "Boss-Tabelle " + id + " von PoV abgelehnt (siehe PoV-Log).");
            }
            PoVUniqueJewelsPlugin.Note("[SFU] Boss-Tabellen: " + n + "/" + Bosses().Count);
            return n;
        }
    }
}
