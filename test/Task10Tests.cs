// Task 10: Symbole. Blender rendert je Juwel zwei Bilder nach Tools\PoVJewelBlender\out\64 (sfu-<key>.png Inventar,
// sfs-<key>.png Sockel, 64 x 64; Entscheidung des Nutzers 06.12.2026, die Forge-Bilder sind verworfen). Nach der Freigabe
// kopiert Make-Jewels.ps1 -Install sie nach Tools\PoVUniqueJewels\icons, und der Bau bettet sie als
// SFUniqueJewels.icon.<key>.png und SFUniqueJewels.socket.<key>.png ein. Der Test prueft auch, dass die DLL genau die
// Blender-Bilder enthaelt (kein alter Forge-Stand).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

static partial class UniqueJewelsTest
{
    static HashSet<string> IconKeys()
    {
        HashSet<string> keys = new HashSet<string>();
        foreach (object d in OurDefs()) keys.Add(((string)Get(d, "Key")).ToLowerInvariant());
        return keys;
    }

    static int CheckPngs(IEnumerable<KeyValuePair<string, Func<Stream>>> files, HashSet<string> keys, string where)
    {
        int ok = 0;
        HashSet<string> seen = new HashSet<string>();
        foreach (KeyValuePair<string, Func<Stream>> f in files)
        {
            if (!keys.Contains(f.Key)) { Fail(where + ": Symbol ohne Juwel: " + f.Key); continue; }
            seen.Add(f.Key);
            using (Stream s = f.Value())
            using (System.Drawing.Image img = System.Drawing.Image.FromStream(s))
            {
                if (img.Width != 64 || img.Height != 64) { Fail(where + ": " + f.Key + " ist " + img.Width + "x" + img.Height); continue; }
            }
            ok++;
        }
        foreach (string k in keys) if (!seen.Contains(k)) Fail(where + ": Symbol fehlt fuer " + k);
        return ok;
    }

    // Wie PoV je Juwel zwei Bilder: Inventar (sfu-<key>, frei stehender Stein) und Sockel im Baum (sfs-<key>, runde Scheibe)
    static void T_IconsEmbedded()
    {
        EnsureRegistered();
        HashSet<string> keys = IconKeys();
        string forgeDir = Path.Combine(RootDir(), @"Tools\PoVJewelBlender\out\64");   // Bildquelle: Blender-Lauf
        string[][] sets = { new[] { "sfu-", "icon", "Inventar" }, new[] { "sfs-", "socket", "Sockel" } };
        int dllTotal = 0;
        foreach (string[] set in sets)
        {
            List<KeyValuePair<string, Func<Stream>>> forge = new List<KeyValuePair<string, Func<Stream>>>();
            if (Directory.Exists(forgeDir))
                foreach (string f in Directory.GetFiles(forgeDir, set[0] + "*.png"))
                {
                    string path = f;
                    forge.Add(new KeyValuePair<string, Func<Stream>>(Path.GetFileNameWithoutExtension(f).Substring(4), () => File.OpenRead(path)));
                }
            Check(CheckPngs(forge, keys, "Blender " + set[2]) == 67, "Blender: 67 " + set[2] + "-Bilder " + set[0] + "*, je 64x64, eines je Juwel");

            string prefix = "SFUniqueJewels." + set[1] + ".";
            List<KeyValuePair<string, Func<Stream>>> res = new List<KeyValuePair<string, Func<Stream>>>();
            foreach (string r in our.GetManifestResourceNames())
            {
                if (!r.StartsWith(prefix) || !r.EndsWith(".png")) continue;
                string name = r;
                res.Add(new KeyValuePair<string, Func<Stream>>(r.Substring(prefix.Length, r.Length - prefix.Length - 4), () => our.GetManifestResourceStream(name)));
            }
            dllTotal += res.Count;
            if (res.Count == 0) continue;
            Check(CheckPngs(res, keys, "DLL " + set[2]) == 67, "DLL: 67 Ressourcen " + prefix + "*.png, je 64x64");
            // die eingebetteten Bilder sind genau die aus dem Blender-Lauf
            int same = 0;
            foreach (KeyValuePair<string, Func<Stream>> r in res)
            {
                string src = Path.Combine(forgeDir, set[0] + r.Key + ".png");
                if (!File.Exists(src)) continue;
                byte[] a = File.ReadAllBytes(src), b;
                using (Stream s = r.Value())
                using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); b = ms.ToArray(); }
                bool eq = a.Length == b.Length;
                for (int i = 0; eq && i < a.Length; i++) eq = a[i] == b[i];
                if (eq) same++;
            }
            Check(same == 67, "DLL: " + set[2] + "-Bilder sind die Blender-Bilder (" + same + " von 67 bytegleich)");
        }
        if (dllTotal == 0) Skip("IconsEmbedded (DLL)", "Bilder noch nicht eingebaut (erst nach Freigabe des Nutzers)");
        else Check(dllTotal == 134, "DLL: Inventar- und Sockelbilder vollstaendig (" + dllTotal + " von 134)");
    }
}