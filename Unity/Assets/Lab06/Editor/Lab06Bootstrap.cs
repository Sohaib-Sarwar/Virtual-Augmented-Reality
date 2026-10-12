using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Lab06.EditorTools
{
    /// <summary>
    /// Makes sure TextMeshPro is actually usable before Lab 06 starts building UI.
    ///
    /// Lab 06 is built almost entirely from TMP widgets (Button - TextMeshPro, Text -
    /// TextMeshPro, Dropdown - TextMeshPro). If TMP has no default font asset, every
    /// one of those renders as nothing at all, and the failure is silent — you get a
    /// correctly structured panel with invisible labels.
    ///
    /// The "Import TMP Essential Resources" menu item is the normal route, but it is a
    /// no-op when it decides resources already exist, so this checks the thing that
    /// actually matters (can TMP resolve a font?) and imports the package from the
    /// package cache itself if not.
    /// </summary>
    public static class Lab06Bootstrap
    {
        private const string EssentialsFolder = "Assets/TextMesh Pro";

        [MenuItem("Tools/Lab 06/0. Ensure TextMeshPro Ready", false, 1)]
        public static void EnsureTextMeshPro()
        {
            if (HasUsableFont(out string how))
            {
                Debug.Log($"[Lab 06] TextMeshPro is ready — {how}");
                return;
            }

            string package = FindEssentialsPackage();
            if (package == null)
            {
                Debug.LogError(
                    "[Lab 06] Could not find 'TMP Essential Resources.unitypackage' in the package cache. " +
                    "Import it by hand from Window > TextMeshPro > Import TMP Essential Resources.");
                return;
            }

            Debug.Log($"[Lab 06] Importing TMP Essential Resources from:\n{package}");
            // interactive:false — no dialog, so this works when driven from automation.
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// True when TMP can resolve a font to render with. Checks the settings asset
        /// first, then falls back to looking for any TMP_FontAsset in the project,
        /// because a project can be perfectly usable without the settings asset.
        /// </summary>
        public static bool HasUsableFont(out string how)
        {
            TMP_Settings settings = TMP_Settings.instance;
            if (settings != null && TMP_Settings.defaultFontAsset != null)
            {
                how = $"default font asset '{TMP_Settings.defaultFontAsset.name}'";
                return true;
            }

            string[] fonts = AssetDatabase.FindAssets("t:TMP_FontAsset");
            if (fonts.Length > 0)
            {
                how = $"{fonts.Length} font asset(s) in the project, no TMP_Settings default";
                return true;
            }

            how = "no TMP font assets found";
            return false;
        }

        /// <summary>Resolves the first TMP font asset available, for direct assignment.</summary>
        public static TMP_FontAsset ResolveFont()
        {
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                return TMP_Settings.defaultFontAsset;

            return AssetDatabase.FindAssets("t:TMP_FontAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>)
                .FirstOrDefault(f => f != null);
        }

        private static string FindEssentialsPackage()
        {
            // Shipped inside com.unity.ugui since TMP was folded into it in Unity 6.
            string cache = Path.Combine(Directory.GetCurrentDirectory(), "Library", "PackageCache");
            if (!Directory.Exists(cache))
                return null;

            return Directory
                .GetDirectories(cache, "com.unity.ugui@*")
                .Select(dir => Path.Combine(dir, "Package Resources", "TMP Essential Resources.unitypackage"))
                .FirstOrDefault(File.Exists);
        }

        /// <summary>Reports what TMP currently has, for diagnosis from automation.</summary>
        [MenuItem("Tools/Lab 06/0b. Report TextMeshPro State", false, 2)]
        public static void ReportState()
        {
            bool ready = HasUsableFont(out string how);
            TMP_FontAsset font = ResolveFont();

            Debug.Log(
                $"[Lab 06] TMP ready: {ready} ({how})\n" +
                $"  TMP_Settings.instance : {(TMP_Settings.instance != null ? "present" : "MISSING")}\n" +
                $"  Resolved font         : {(font != null ? font.name : "NONE")}\n" +
                $"  '{EssentialsFolder}'  : {(AssetDatabase.IsValidFolder(EssentialsFolder) ? "exists" : "absent")}");
        }
    }
}
