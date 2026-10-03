using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// The single source of truth for how Lab 05 looks: folder layout, texture
    /// resolution, and the colour palette every material and sign is derived from.
    ///
    /// The palette is deliberately architectural rather than "game bright": a warm
    /// limestone / cool concrete neutral base, one cool accent (teal) and one warm
    /// accent (brass), plus a small set of signal colours reserved for things the
    /// user can act on. Nothing else in the lab is allowed to invent a colour, which
    /// is what keeps a procedurally built scene looking deliberate instead of noisy.
    ///
    /// Colours are authored as sRGB hex (how a designer reads them) and converted to
    /// linear on access, because the project renders in linear colour space.
    /// </summary>
    public static class Lab05Design
    {
        // ---------------------------------------------------------------- folders

        public const string Root = "Assets/Lab05";
        public const string GeneratedRoot = Root + "/Generated";
        public const string TexturesFolder = GeneratedRoot + "/Textures";
        public const string MaterialsFolder = GeneratedRoot + "/Materials";
        public const string MeshesFolder = GeneratedRoot + "/Meshes";
        public const string PrefabsFolder = GeneratedRoot + "/Prefabs";
        public const string EnvironmentFolder = GeneratedRoot + "/Environment";
        public const string ScenesFolder = Root + "/Scenes";

        /// <summary>Deterministic seed so every rebuild produces byte-identical assets.</summary>
        public const int Seed = 20261013;

        // ---------------------------------------------------------- texture sizes

        /// <summary>Hero surfaces the user stands on and looks at up close.</summary>
        public const int ResolutionHero = 2048;

        /// <summary>Everything else: still high res, but half the memory.</summary>
        public const int ResolutionStandard = 1024;

        /// <summary>Small masks, gradients and sign faces.</summary>
        public const int ResolutionUtility = 512;

        // ----------------------------------------------------------- the palette

        // Neutrals -------------------------------------------------------------
        public static Color Ivory => Hex("F2EEE6");
        public static Color Limestone => Hex("D9D2C5");
        public static Color LimestoneDark => Hex("B5AC9C");
        public static Color Concrete => Hex("9AA0A6");
        public static Color ConcreteDark => Hex("6E757C");
        public static Color Graphite => Hex("2B3036");
        public static Color GraphiteDeep => Hex("171A1D");

        // Accents --------------------------------------------------------------
        public static Color Teal => Hex("1E5F74");
        public static Color TealLight => Hex("2E8CA8");
        public static Color Brass => Hex("C8923A");
        public static Color BrassLight => Hex("E4B860");

        // Naturals -------------------------------------------------------------
        public static Color Oak => Hex("8A6A45");
        public static Color OakDark => Hex("5E4730");
        public static Color Moss => Hex("4E6B4A");
        public static Color MossDeep => Hex("36492F");
        public static Color Conifer => Hex("31503F");
        public static Color Soil => Hex("5A4A3A");
        public static Color Stone => Hex("7D7A74");

        // Signals -- reserved. If it is one of these colours, the user can act on it.
        /// <summary>Teleport destinations: areas, anchors, reticles, beacons.</summary>
        public static Color SignalTeleport => Hex("36C5D6");

        /// <summary>Caution: slopes, drops, edges where gravity matters.</summary>
        public static Color SignalCaution => Hex("E08A2E");

        /// <summary>Blocked: walls and anything the character controller stops against.</summary>
        public static Color SignalBlocked => Hex("B4453C");

        /// <summary>Confirmed / grounded / pass.</summary>
        public static Color SignalGood => Hex("5B9E6A");

        // --------------------------------------------------------------- helpers

        /// <summary>
        /// Parses "RRGGBB" (sRGB, how the palette is authored) into the engine's
        /// working colour space. Alpha defaults to 1.
        /// </summary>
        public static Color Hex(string rrggbb, float alpha = 1f)
        {
            int packed = int.Parse(rrggbb, System.Globalization.NumberStyles.HexNumber);
            var srgb = new Color(
                ((packed >> 16) & 0xFF) / 255f,
                ((packed >> 8) & 0xFF) / 255f,
                (packed & 0xFF) / 255f,
                alpha);

            return QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;
        }

        /// <summary>sRGB value kept as-is -- for things written into a texture's pixels.</summary>
        public static Color HexRaw(string rrggbb, float alpha = 1f)
        {
            int packed = int.Parse(rrggbb, System.Globalization.NumberStyles.HexNumber);
            return new Color(
                ((packed >> 16) & 0xFF) / 255f,
                ((packed >> 8) & 0xFF) / 255f,
                (packed & 0xFF) / 255f,
                alpha);
        }

        /// <summary>Creates every folder Lab 05 writes into. Safe to call repeatedly.</summary>
        public static void EnsureFolders()
        {
            string[] paths =
            {
                Root, GeneratedRoot, TexturesFolder, MaterialsFolder,
                MeshesFolder, PrefabsFolder, EnvironmentFolder, ScenesFolder,
                Root + "/Scripts", Root + "/Editor", Root + "/Documentation"
            };

            foreach (string path in paths)
            {
                if (AssetDatabase.IsValidFolder(path))
                    continue;

                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                string leaf = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        /// <summary>
        /// Writes <paramref name="asset"/> to <paramref name="path"/>, replacing whatever
        /// was there. Replacing in place (rather than delete + create) keeps the GUID
        /// stable, so prefabs and scenes that already reference the asset do not break
        /// when the pipeline is re-run.
        /// </summary>
        public static T SaveAsset<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null && existing.GetType() == asset.GetType())
            {
                EditorUtility.CopySerialized(asset, existing);
                EditorUtility.SetDirty(existing);

                // The freshly built copy was a throwaway; only the asset on disk lives on.
                if (!AssetDatabase.Contains(asset))
                    Object.DestroyImmediate(asset);

                return existing;
            }

            if (existing != null)
                AssetDatabase.DeleteAsset(path);

            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
