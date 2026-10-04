using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Puts the project on a desktop-quality footing and clears out template leftovers.
    ///
    /// Why this exists: the project was left on the <b>Android</b> build target. Unity
    /// maps Android to quality level 0 ("Mobile"), which selects Mobile_RPAsset — soft
    /// shadows off, a 1024 shadow map, anisotropic filtering on "per texture" — and
    /// that is what makes the scene look low-resolution and noisy in the Game view,
    /// regardless of how large the source textures are. The 2048 maps generated for
    /// Lab 05 are being rendered through a mobile tier.
    ///
    /// Separately, PC_RPAsset shipped with <c>m_MSAA: 1</c>, i.e. anti-aliasing off.
    /// Switching to Standalone without fixing that would trade one aliasing problem
    /// for another, so both are corrected here.
    /// </summary>
    public static class Lab05ProjectSetup
    {
        private const string PcAsset = "Assets/Settings/PC_RPAsset.asset";
        private const string MobileAsset = "Assets/Settings/Mobile_RPAsset.asset";

        [MenuItem("Tools/Lab 05/5. Fix Quality + Switch to Windows", false, 30)]
        public static void ApplyAll()
        {
            TuneRenderPipelineAssets();
            TuneQualitySettings();
            SwitchToStandalone();
        }

        // ------------------------------------------------------- render pipeline

        /// <summary>
        /// Raises both URP assets to settings appropriate for a desktop VR lab.
        ///
        /// MSAA rather than post anti-aliasing is deliberate: in a headset, post AA
        /// (FXAA/SMAA) smears the whole image and reads as blur, whereas MSAA resolves
        /// the geometric edges that actually shimmer. 4x is the usual VR default.
        /// </summary>
        public static void TuneRenderPipelineAssets()
        {
            Tune(PcAsset, msaa: 4, shadowRes: 4096, shadowDistance: 160f, softShadows: true);
            // The mobile tier is kept a step lower so an Android build still runs, but
            // it is no longer the embarrassing fallback it was.
            Tune(MobileAsset, msaa: 4, shadowRes: 2048, shadowDistance: 110f, softShadows: true);
        }

        private static void Tune(string path, int msaa, int shadowRes, float shadowDistance, bool softShadows)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[Lab 05] URP asset not found at {path}");
                return;
            }

            var so = new SerializedObject(asset);

            void Set(string property, System.Action<SerializedProperty> apply)
            {
                SerializedProperty p = so.FindProperty(property);
                if (p != null) apply(p);
                else Debug.LogWarning($"[Lab 05] '{property}' not found on {Path.GetFileName(path)}");
            }

            Set("m_MSAA", p => p.intValue = msaa);
            Set("m_MainLightShadowmapResolution", p => p.intValue = shadowRes);
            Set("m_AdditionalLightsShadowmapResolution", p => p.intValue = Mathf.Min(shadowRes, 2048));
            Set("m_ShadowDistance", p => p.floatValue = shadowDistance);
            Set("m_SoftShadowsSupported", p => p.boolValue = softShadows);
            Set("m_SupportsHDR", p => p.boolValue = true);
            Set("m_ShadowCascadeCount", p => p.intValue = 4);
            Set("m_RenderScale", p => p.floatValue = 1f);
            // Opaque/depth textures cost a little but several URP effects silently
            // degrade without them.
            Set("m_RequireDepthTexture", p => p.boolValue = true);
            Set("m_RequireOpaqueTexture", p => p.boolValue = true);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            Debug.Log($"[Lab 05] {Path.GetFileName(path)}: MSAA {msaa}x, shadows {shadowRes} @ {shadowDistance} m, " +
                      $"soft shadows {(softShadows ? "on" : "off")}.");
        }

        // ------------------------------------------------------ quality settings

        /// <summary>
        /// Forces anisotropic filtering on and raises shadow quality on every level.
        ///
        /// Anisotropic filtering is the single biggest win for this scene: the terrace
        /// is a large flat plane viewed at a grazing angle, which is exactly the case
        /// trilinear filtering handles worst. Without aniso the ashlar courses turn
        /// into shimmering mush a few metres out, which reads as "low resolution"
        /// however big the texture is.
        /// </summary>
        public static void TuneQualitySettings()
        {
            int original = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;

            for (int level = 0; level < names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);

                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.globalTextureMipmapLimit = 0;   // full resolution mips
                QualitySettings.shadows = UnityEngine.ShadowQuality.All;
                QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = Mathf.Max(QualitySettings.shadowDistance, 150f);
                QualitySettings.shadowCascades = 4;
                QualitySettings.softParticles = true;
                QualitySettings.realtimeReflectionProbes = true;
                QualitySettings.billboardsFaceCameraPosition = true;
                QualitySettings.lodBias = Mathf.Max(QualitySettings.lodBias, 1.5f);
                QualitySettings.vSyncCount = 0;                  // VR drives its own timing

                Debug.Log($"[Lab 05] Quality level '{names[level]}': aniso forced, mip limit 0, " +
                          $"shadows VeryHigh @ {QualitySettings.shadowDistance} m.");
            }

            // Prefer the PC level if one exists, whatever the platform default says.
            int pc = System.Array.FindIndex(names, n => n.Equals("PC", System.StringComparison.OrdinalIgnoreCase));
            QualitySettings.SetQualityLevel(pc >= 0 ? pc : original, true);

            AssetDatabase.SaveAssets();
        }

        // -------------------------------------------------------- build target

        /// <summary>
        /// Moves the editor off Android and onto Windows x86-64.
        ///
        /// This reimports textures for the new target and can take a few minutes. It
        /// is the step that actually makes the editor render through the PC tier.
        /// </summary>
        public static void SwitchToStandalone()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64)
            {
                Debug.Log("[Lab 05] Already on Windows x86-64; no platform switch needed.");
                return;
            }

            Debug.Log($"[Lab 05] Switching build target from {EditorUserBuildSettings.activeBuildTarget} " +
                      "to StandaloneWindows64 — this reimports assets and may take a few minutes.");

            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

            Debug.Log(ok
                ? "[Lab 05] Build target is now Windows x86-64."
                : "[Lab 05] Build target switch was refused — is an Android build still running?");
        }

        // -------------------------------------------------------------- cleanup

        /// <summary>
        /// Deletes Unity template leftovers that nothing in Lab 03, 04 or 05 references.
        /// Lab content is never touched. Everything removed here is recoverable from
        /// the Git baseline commit.
        /// </summary>
        [MenuItem("Tools/Lab 05/6. Clean Template Leftovers", false, 31)]
        public static void CleanTemplateLeftovers()
        {
            // Unity's "URP sample" template drops these into every new project.
            var candidates = new List<string>
            {
                "Assets/TutorialInfo",
                "Assets/Readme.asset",
                "Assets/Scenes/SampleScene.unity",
                "Assets/Resources/PerformanceTestRunInfo.json",
                "Assets/Resources/PerformanceTestRunSettings.json"
            };

            var removed = new List<string>();
            var kept = new List<string>();

            foreach (string path in candidates)
            {
                if (!AssetDatabase.AssetPathExists(path))
                    continue;

                if (IsReferencedByLabContent(path))
                {
                    kept.Add(path);
                    continue;
                }

                if (AssetDatabase.DeleteAsset(path))
                    removed.Add(path);
            }

            // Drop the deleted scenes out of the build list so it has no dead entries.
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (AssetDatabase.AssetPathExists(scene.path))
                    scenes.Add(scene);
                else
                    removed.Add($"(build settings entry) {scene.path}");
            }
            EditorBuildSettings.scenes = scenes.ToArray();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(removed.Count == 0
                ? "[Lab 05] Nothing to clean — no template leftovers found."
                : "[Lab 05] Removed:\n  " + string.Join("\n  ", removed));

            if (kept.Count > 0)
                Debug.Log("[Lab 05] Kept (still referenced):\n  " + string.Join("\n  ", kept));
        }

        /// <summary>
        /// True if any scene or prefab under Assets/Lab03, Lab04 or Lab05 still points
        /// at this asset. Cheap insurance against deleting something load-bearing.
        /// </summary>
        private static bool IsReferencedByLabContent(string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid))
                return false;

            string[] searchIn = { "Assets/Lab03", "Assets/Lab04", "Assets/Lab05" };
            foreach (string folder in searchIn)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                    continue;

                foreach (string assetGuid in AssetDatabase.FindAssets("t:Scene t:Prefab", new[] { folder }))
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(assetGuid);
                    foreach (string dependency in AssetDatabase.GetDependencies(assetPath, true))
                    {
                        if (dependency == path)
                            return true;
                    }
                }
            }

            return false;
        }
    }
}
