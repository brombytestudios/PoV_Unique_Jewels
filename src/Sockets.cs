// Lesen von PoVs Jewels.Socketed(progress) an einer Stelle (seit 1.0.3).
// - SocketOf/GemOf: die zwei Felder des Tupels (Sockel, Juwel), die FieldInfo einmal je Tupel-Typ statt je Eintrag gesucht.
// - OwnRolled: die gewuerfelten Zeilen der eigenen gesockelten Juwelen. Die zwei Halbsekunden-Takte (Effects.Tick fuer
//   zustandsabhaengige Werte, JewelEvents.Refresh fuer Weg E) lasen bisher beide; innerhalb EINES Plugin.Update teilen sie
//   sich jetzt das Ergebnis. Rechnet PoV dazwischen die Werte neu (Effects.Tick stoesst das an), wird neu gelesen.
//   Die Werte-Rechnung selbst (Effects.Apply) liest immer frisch.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class Sockets
    {
        static Type tupleType;
        static FieldInfo fItem1, fItem2;

        static void Bind(object entry)
        {
            Type t = entry.GetType();
            if (ReferenceEquals(t, tupleType)) return;
            fItem1 = t.GetField("Item1");
            fItem2 = t.GetField("Item2");
            tupleType = t;
        }

        internal static string SocketOf(object entry) { Bind(entry); return (string)fItem1.GetValue(entry); }
        internal static object GemOf(object entry) { Bind(entry); return fItem2.GetValue(entry); }

        static bool inUpdate;
        static object sharedFor;
        static List<IList> shared;

        internal static void BeginUpdate() { inUpdate = true; sharedFor = null; shared = null; }
        internal static void EndUpdate() { inUpdate = false; sharedFor = null; shared = null; }

        // PoV hat die Werte neu gerechnet: das Geteilte gilt nicht weiter
        internal static void Invalidate() { sharedFor = null; shared = null; }

        // Je eigenem gesockelten Juwel die Liste seiner gewuerfelten Zeilen, in PoVs Reihenfolge; null, wenn PoV nichts liefert
        internal static List<IList> OwnRolled(object progress)
        {
            if (inUpdate && shared != null && ReferenceEquals(sharedFor, progress) && !Fast.Reference) return shared;
            IList socketed = PovRefs.mSocketed.Invoke(null, new[] { progress }) as IList;
            if (socketed == null) return null;
            List<IList> own = new List<IList>();
            foreach (object entry in socketed)
            {
                object gem = GemOf(entry);
                object kind = gem != null ? PovRefs.fGemKind.GetValue(gem) : null;
                if (kind == null || !KindRegistry.IsOwn((string)PovRefs.fKindId.GetValue(kind))) continue;
                IList rolled = PovRefs.mGemAffixes.Invoke(gem, null) as IList;
                if (rolled == null) continue;
                own.Add(rolled);
            }
            if (inUpdate) { sharedFor = progress; shared = own; }
            return own;
        }
    }
}
