using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Sky, sun, fog, ambient light and URP post-processing for the Lab 05 scene.
    ///
    /// This is where most of the "it looks finished" comes from. Correct tonemapping
    /// and a coherent sun/sky/fog triple do more for a procedurally built scene than
    /// any amount of extra geometry.
    ///
    /// Two graded looks are produced -- Daylight and Golden Hour -- so the scene can be
    /// presented in two moods from the same geometry. Both are tuned for VR comfort:
    /// no motion blur, no chromatic aberration, no film grain, and only a whisper of
    /// depth of field, because all four of those read as nausea in a headset.
    /// </summary>
    public static class Lab05Environment
    {
        public const string SkyboxMaterial = "Lab05_Skybox";
        public const string ProfileDaylight = "Lab05_Post_Daylight";
        public const string ProfileGoldenHour = "Lab05_Post_GoldenHour";

        /// <summary>The two graded looks this lab ships.</summary>
        public enum Look
        {
            Daylight,
            GoldenHour
        }

        [MenuItem("Tools/Lab 05/2. Build Environment Assets", false, 11)]
        public static void BuildEnvironmentAssets()
        {
            Lab05Design.EnsureFolders();
            BuildSkybox();
            BuildProfile(Look.Daylight);
            BuildProfile(Look.GoldenHour);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lab 05] Environment assets built (skybox + 2 post-processing profiles).");
        }

        // ---------------------------------------------------------------- skybox

        private static Material BuildSkybox()
        {
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                Debug.LogWarning("[Lab 05] Skybox/Procedural shader missing; skipping skybox.");
                return null;
            }

            var material = new Material(shader) { name = SkyboxMaterial };
            material.SetFloat("_SunSize", 0.035f);
            material.SetFloat("_SunSizeConvergence", 7f);
            material.SetFloat("_AtmosphereThickness", 0.92f);
            material.SetColor("_SkyTint", Lab05Design.Hex("8FB4C9"));
            material.SetColor("_GroundColor", Lab05Design.Hex("6E6A63"));
            material.SetFloat("_Exposure", 1.00f);
            material.SetInt("_SunDisk", 2);

            return Lab05Design.SaveAsset(material, $"{Lab05Design.EnvironmentFolder}/{SkyboxMaterial}.mat");
        }

        // -------------------------------------------------------------- profiles

        private static VolumeProfile BuildProfile(Look look)
        {
            string name = look == Look.Daylight ? ProfileDaylight : ProfileGoldenHour;
            string path = $"{Lab05Design.EnvironmentFolder}/{name}.asset";

            // Volume components are sub-assets of the profile, so an in-place
            // CopySerialized is not enough here: rebuild the profile from scratch.
            AssetDatabase.DeleteAsset(path);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = name;
            AssetDatabase.CreateAsset(profile, path);

            // --- tonemapping: ACES. The single most important setting here ------
            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            // --- colour grading --------------------------------------------------
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.overrideState = true;
            colour.contrast.overrideState = true;
            colour.saturation.overrideState = true;
            colour.colorFilter.overrideState = true;

            var whiteBalance = profile.Add<WhiteBalance>(true);
            whiteBalance.temperature.overrideState = true;
            whiteBalance.tint.overrideState = true;

            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.overrideState = true;
            smh.highlights.overrideState = true;

            if (look == Look.Daylight)
            {
                colour.postExposure.value = 0.10f;
                colour.contrast.value = 16f;
                colour.saturation.value = -2f;
                colour.colorFilter.value = Lab05Design.Hex("FFFBF2");

                whiteBalance.temperature.value = -6f;   // cool, overcast-clean
                whiteBalance.tint.value = 2f;

                smh.shadows.value = new Vector4(0.96f, 0.99f, 1.06f, 0f);  // cool shadows
                smh.highlights.value = new Vector4(1.03f, 1.01f, 0.97f, 0f);
            }
            else
            {
                colour.postExposure.value = 0.00f;
                colour.contrast.value = 20f;
                colour.saturation.value = 6f;
                colour.colorFilter.value = Lab05Design.Hex("FFEFD6");

                whiteBalance.temperature.value = 16f;   // warm, low sun
                whiteBalance.tint.value = 4f;

                smh.shadows.value = new Vector4(0.92f, 0.96f, 1.12f, 0f);
                smh.highlights.value = new Vector4(1.10f, 1.02f, 0.90f, 0f);
            }

            // --- bloom: subtle, so the emissive beacons glow without smearing ---
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = look == Look.Daylight ? 1.05f : 0.92f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = look == Look.Daylight ? 0.55f : 0.85f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;
            bloom.tint.overrideState = true;
            bloom.tint.value = look == Look.Daylight
                ? Lab05Design.Hex("EAF4FF")
                : Lab05Design.Hex("FFE2B8");
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            // --- vignette: very light. The comfort tunnelling vignette is a
            //     separate, XRI-driven effect; this is purely compositional. -----
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;
            vignette.rounded.overrideState = true;
            vignette.rounded.value = true;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ----------------------------------------------------------- scene setup

        /// <summary>
        /// Applies a look to the currently open scene: sun, sky, fog, ambient and a
        /// global post-processing volume. Returns the volume it created or reused.
        /// </summary>
        public static Volume ApplyToOpenScene(Light sun, Camera camera, Look look)
        {
            Material skybox = AssetDatabase.LoadAssetAtPath<Material>(
                $"{Lab05Design.EnvironmentFolder}/{SkyboxMaterial}.mat") ?? BuildSkybox();

            bool golden = look == Look.GoldenHour;

            // --- sun ----------------------------------------------------------
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = golden ? Lab05Design.Hex("FFD9A8") : Lab05Design.Hex("FFF6E6");
                sun.intensity = golden ? 1.15f : 1.40f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = golden ? 0.78f : 0.85f;
                sun.shadowBias = 0.03f;
                sun.shadowNormalBias = 0.22f;

                // Low raking sun for golden hour; a high-ish key for daylight. Both are
                // off-axis so nothing in the scene is lit straight down the camera.
                sun.transform.rotation = golden
                    ? Quaternion.Euler(14f, 135f, 0f)
                    : Quaternion.Euler(44f, 62f, 0f);
            }

            // --- sky and ambient ------------------------------------------------
            if (skybox != null)
            {
                skybox.SetColor("_SkyTint", golden ? Lab05Design.Hex("C9A98F") : Lab05Design.Hex("8FB4C9"));
                skybox.SetFloat("_AtmosphereThickness", golden ? 1.45f : 0.92f);
                skybox.SetFloat("_Exposure", golden ? 0.92f : 1.00f);
                RenderSettings.skybox = skybox;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = golden ? Lab05Design.Hex("8D9EB1") : Lab05Design.Hex("9AACBC");
            RenderSettings.ambientEquatorColor = golden ? Lab05Design.Hex("79705F") : Lab05Design.Hex("7A838A");
            RenderSettings.ambientGroundColor = golden ? Lab05Design.Hex("46403A") : Lab05Design.Hex("4A4F54");
            RenderSettings.ambientIntensity = 0.85f;

            if (sun != null)
                RenderSettings.sun = sun;

            // --- fog: keeps the 250 m terrain from ending in a hard edge --------
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = golden ? Lab05Design.Hex("C6B49C") : Lab05Design.Hex("AEC2D2");
            RenderSettings.fogDensity = golden ? 0.0075f : 0.0055f;

            // --- post-processing volume ------------------------------------------
            string profileName = golden ? ProfileGoldenHour : ProfileDaylight;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(
                $"{Lab05Design.EnvironmentFolder}/{profileName}.asset") ?? BuildProfile(look);

            var existing = Object.FindFirstObjectByType<Volume>();
            Volume volume;

            if (existing != null && existing.gameObject.name == "Lab05_PostProcessing")
            {
                volume = existing;
            }
            else
            {
                var go = new GameObject("Lab05_PostProcessing");
                volume = go.AddComponent<Volume>();
            }

            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.sharedProfile = profile;

            // --- camera -----------------------------------------------------------
            if (camera != null)
            {
                var data = camera.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    // MSAA is the right AA for VR; post AA on top would soften the view.
                    data.antialiasing = AntialiasingMode.None;
                }

                camera.allowHDR = true;
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 400f);
            }

            return volume;
        }
    }
}
