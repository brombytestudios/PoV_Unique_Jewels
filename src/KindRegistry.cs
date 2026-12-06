// Meldet die 67 Juwel-Arten in PoVs Jewels.All an (Technik aus PoV Cluster Jewels 2.x: Array vergroessert tauschen, danach
// jeden Leser von Jewels.All neu kompilieren lassen), setzt Pool-Gewichte und "korrumpiert geboren".
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Senfdeckel.PoVUniqueJewels
{
    internal static class KindRegistry
    {
        // Abgeschaltete Juwelen (Key), gefuellt aus der Config Drops/Enable.<Key>.
        internal static readonly HashSet<string> Disabled = new HashSet<string>();

        static readonly Dictionary<string, object> kinds = new Dictionary<string, object>();
        static readonly List<object> keepAlive = new List<object>();
        static readonly Dictionary<Module, Dictionary<int, bool>> allTokens = new Dictionary<Module, Dictionary<int, bool>>();
        static readonly float[] ZoneOf = { 400f, 500f, 600f };
        static readonly string[] IconBase = { "root-seed", "sun-splinter", "runic-saturation" };
        const string NoRadiusIcon = "ashen-crown";
        static MethodInfo mLoadImage, mIcon, mTinted;

        internal static bool IsOwn(string id) { return id != null && kinds.ContainsKey(id); }

        internal static object KindOf(string id)
        {
            object k;
            return id != null && kinds.TryGetValue(id, out k) ? k : null;
        }

        internal static int Register(Harmony h, float totalWeight)
        {
            if (kinds.Count > 0) return kinds.Count;
            Array old = (Array)PovRefs.fAll.GetValue(null);
            HashSet<string> present = new HashSet<string>();
            foreach (object existing in old)
                if (existing != null) present.Add((string)PovRefs.fKindId.GetValue(existing));
            object unique = Activator.CreateInstance(typeof(Nullable<>).MakeGenericType(PovRefs.tItemRarity),
                                                     Enum.ToObject(PovRefs.tItemRarity, 3));
            bool headless = Headless();
            IDictionary icons = PovRefs.fIcons.GetValue(null) as IDictionary;
            int own = 0, tinted = 0;
            List<object> made = new List<object>();
            foreach (JewelDef d in JewelDefs.All)
            {
                if (present.Contains(d.Id))
                {
                    PoVUniqueJewelsPlugin.WarnOnce("dup:" + d.Id, "Jewels.All enthaelt schon " + d.Id + "; ausgelassen.");
                    continue;
                }
                string icon = d.Radius >= 0 ? IconBase[d.Radius] : NoRadiusIcon;
                if (!headless && icons != null)
                {
                    string key = "sfu-" + d.Key.ToLowerInvariant();
                    Sprite s = LoadOwnIcon("icon", d.Key.ToLowerInvariant());
                    if (s != null) own++;
                    else if ((s = MakeIcon(icon, d.Tint)) != null) tinted++;
                    if (s != null)
                    {
                        icons[key] = s;
                        // PoV sucht in der Sockel-Ansicht zuerst "socket.<Symbol>": eigene runde Scheibe wie PoVs Juwele
                        icons["socket." + key] = LoadOwnIcon("socket", d.Key.ToLowerInvariant()) ?? s;
                        icon = key;
                    }
                }
                object kind = PovRefs.ctorKind.Invoke(new object[] { icon, d.Name, d.Tint, unique, d.Flavor });
                PovRefs.fKindId.SetValue(kind, d.Id);
                // Limit bleibt -1: PoVs Standard fuer Uniques "Limited to 1" (Kind.LimitOf)
                if (d.Radius >= 0)
                {
                    PovRefs.fKindFixedRadius.SetValue(kind, d.Radius);
                    PovRefs.tKind.GetField("Zone").SetValue(kind, ZoneOf[d.Radius]);
                }
                kinds[d.Id] = kind;
                made.Add(kind);
            }
            Array grown = Array.CreateInstance(PovRefs.tKind, old.Length + made.Count);
            Array.Copy(old, grown, old.Length);
            for (int i = 0; i < made.Count; i++) grown.SetValue(made[i], old.Length + i);
            keepAlive.Add(old);
            keepAlive.Add(grown);
            PovRefs.fAll.SetValue(null, grown);
            ApplyWeights(totalWeight);
            MarkBornCorrupted();
            PoVUniqueJewelsPlugin.Note("Jewels.All: " + old.Length + " -> " + grown.Length + " Arten" +
                (headless ? " (Server ohne Grafik: PoV-Standardsymbole)" : ", eigene Symbole: " + own + ", eingefaerbte: " + tinted));
            if (h != null) RebuildAllReaders(h);
            return kinds.Count;
        }

        // Ohne Grafik (dedizierter Server, Offline-Test ausserhalb von Unity): keine Symbole bauen.
        static bool Headless()
        {
            try { return SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null; }
            catch (Exception) { return true; }
        }

        // Pool-Gewicht je Juwel: Stufengewicht, skaliert auf totalWeight ueber alle eingeschalteten Juwelen.
        internal static void ApplyWeights(float totalWeight)
        {
            float sum = 0f;
            foreach (JewelDef d in JewelDefs.All) if (!Disabled.Contains(d.Key)) sum += JewelDefs.TierWeight(d.Tier);
            foreach (JewelDef d in JewelDefs.All)
            {
                object k = KindOf(d.Id);
                if (k == null) continue;
                float w = Disabled.Contains(d.Key) || sum <= 0f ? 0f : Mathf.Max(0f, totalWeight) * JewelDefs.TierWeight(d.Tier) / sum;
                PovRefs.fKindGlobalWeight.SetValue(k, w);
                PovRefs.fKindGlobalMinLevel.SetValue(k, JewelDefs.MinLevel(d.Tier));
            }
        }

        // PoVs Menge "korrumpiert geboren" (ItemCorruption.Born) um unsere korrumpierten Juwelen ergaenzen.
        static void MarkBornCorrupted()
        {
            PropertyInfo p = PovRefs.tItemCorruption.GetProperty("Born", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            HashSet<string> born = p != null ? p.GetValue(null, null) as HashSet<string> : null;
            if (born == null) born = PovRefs.fBorn.GetValue(null) as HashSet<string>;
            if (born == null)
            {
                PoVUniqueJewelsPlugin.WarnOnce("born", "ItemCorruption.Born nicht lesbar: korrumpierte Juwelen fallen unkorrumpiert.");
                return;
            }
            foreach (JewelDef d in JewelDefs.All) if (d.Corrupt) born.Add(d.Id);
        }

        // ------------------------------------------------------------------ Symbole

        // kind "icon" (Inventar) oder "socket" (Sockel im Baum)
        static Sprite LoadOwnIcon(string kind, string key)
        {
            string res = "SFUniqueJewels." + kind + "." + key + ".png";
            try
            {
                byte[] data;
                using (Stream st = typeof(KindRegistry).Assembly.GetManifestResourceStream(res))
                {
                    if (st == null) return null;
                    data = new byte[st.Length];
                    int read = 0;
                    while (read < data.Length)
                    {
                        int n = st.Read(data, read, data.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                }
                if (mLoadImage == null)
                {
                    // Per Reflection: die Span-Ueberladung neuerer Unity-Versionen laesst sich mit csc/.NET 4 nicht binden.
                    Type tConv = AccessTools.TypeByName("UnityEngine.ImageConversion");
                    if (tConv != null)
                        mLoadImage = tConv.GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static, null,
                                                     new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) }, null);
                    if (mLoadImage == null) return null;
                }
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!(bool)mLoadImage.Invoke(null, new object[] { tex, data, false })) return null;
                tex.name = "SF_UniqueJewel_" + (kind == "socket" ? "socket_" : "") + key;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = tex.name;
                s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s;
            }
            catch (Exception e)
            {
                PoVUniqueJewelsPlugin.WarnOnce("ownicon", "Eigenes Symbol nicht ladbar (" + res + "): " + e.Message);
                return null;
            }
        }

        static Sprite MakeIcon(string baseKey, Color tint)
        {
            if (mIcon == null) mIcon = AccessTools.Method(PovRefs.tJewels, "Icon", new[] { typeof(string) });
            if (mTinted == null) mTinted = AccessTools.Method(PovRefs.tJewels, "Tinted");
            if (mIcon == null || mTinted == null) return null;
            try
            {
                Sprite basis = mIcon.Invoke(null, new object[] { baseKey }) as Sprite;
                if (basis == null || basis.texture == null) return null;
                Texture2D tex = mTinted.Invoke(null, new object[] { basis.texture, tint }) as Texture2D;
                if (tex == null) return null;
                Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = "SF_UniqueJewel_" + baseKey;
                return s;
            }
            catch (Exception e)
            {
                PoVUniqueJewelsPlugin.WarnOnce("icon", "Symbol konnte nicht eingefaerbt werden: " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ Leser von Jewels.All neu bauen

        // Laesst jeden Leser von Jewels.All neu kompilieren, damit er das neue Array sieht (wie Cluster Jewels): alle schon
        // gepatchten Methoden in jeder Assembly und die ungepatchten in PoV selbst (ohne .cctor und SelfTest).
        static void RebuildAllReaders(Harmony h)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            List<MethodBase> targets = new List<MethodBase>();
            HashSet<string> patched = new HashSet<string>();
            try
            {
                foreach (MethodBase m in Harmony.GetAllPatchedMethods())
                    if (IsAllReader(m) && patched.Add(MethodKey(m))) targets.Add(m);
                Type[] types;
                try { types = PovRefs.tJewels.Assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static |
                                         BindingFlags.Public | BindingFlags.NonPublic;
                foreach (Type t in types)
                {
                    if (t == null || t.ContainsGenericParameters) continue;
                    string tn = t.FullName ?? "";
                    if (tn == "PassiveTree.SelfTest" || tn.StartsWith("PassiveTree.SelfTest+")) continue;
                    foreach (MethodInfo m in t.GetMethods(all))
                        if (!patched.Contains(MethodKey(m)) && IsAllReader(m)) targets.Add(m);
                    foreach (ConstructorInfo c in t.GetConstructors(BindingFlags.DeclaredOnly | BindingFlags.Instance |
                                                                    BindingFlags.Public | BindingFlags.NonPublic))
                        if (!patched.Contains(MethodKey(c)) && IsAllReader(c)) targets.Add(c);
                }
            }
            catch (Exception e)
            {
                PoVUniqueJewelsPlugin.WarnOnce("readers", "Leser von Jewels.All nicht vollstaendig gesucht: " + e.Message);
            }
            HarmonyMethod keep = new HarmonyMethod(typeof(KindRegistry), "KeepIL");
            int done = 0, failed = 0;
            foreach (MethodBase m in targets)
            {
                try { h.Patch(m, null, null, keep, null, null); done++; }
                catch (Exception e)
                {
                    failed++;
                    PoVUniqueJewelsPlugin.WarnOnce("reader:" + MethodKey(m), "Jewels.All-Leser " + m.Name + " nicht neu gebaut: " + e.Message);
                    try { h.Unpatch(m, HarmonyPatchType.Transpiler, h.Id); } catch (Exception) { }
                }
            }
            PoVUniqueJewelsPlugin.Note("Jewels.All-Leser neu gebaut: " + done + (failed > 0 ? ", fehlgeschlagen: " + failed : "") +
                                       ", " + watch.ElapsedMilliseconds + " ms");
        }

        static bool IsAllReader(MethodBase m)
        {
            if (m == null || m.IsAbstract || m.ContainsGenericParameters || (m.IsConstructor && m.IsStatic)) return false;
            byte[] il;
            try
            {
                MethodBody body = m.GetMethodBody();
                il = body != null ? body.GetILAsByteArray() : null;
            }
            catch (Exception) { return false; }
            if (il == null) return false;
            Module mod = m.Module;
            for (int i = 0; i + 4 < il.Length; i++)
            {
                if (il[i] != 0x7E && il[i] != 0x7F) continue;   // ldsfld / ldsflda
                int tok = BitConverter.ToInt32(il, i + 1);
                int table = (tok >> 24) & 0xFF;
                if ((table == 0x04 || table == 0x0A) && TokenIsAll(mod, tok)) return true;
            }
            return false;
        }

        static bool TokenIsAll(Module mod, int tok)
        {
            Dictionary<int, bool> known;
            if (!allTokens.TryGetValue(mod, out known)) { known = new Dictionary<int, bool>(); allTokens[mod] = known; }
            bool hit;
            if (known.TryGetValue(tok, out hit)) return hit;
            try
            {
                FieldInfo f = mod.ResolveField(tok);
                hit = f != null && f.Module == PovRefs.fAll.Module && f.MetadataToken == PovRefs.fAll.MetadataToken;
            }
            catch (Exception) { hit = false; }
            known[tok] = hit;
            return hit;
        }

        static IEnumerable<CodeInstruction> KeepIL(IEnumerable<CodeInstruction> code) { return code; }

        static string MethodKey(MethodBase m) { return m.Module.ModuleVersionId + ":" + m.MetadataToken; }
    }
}
