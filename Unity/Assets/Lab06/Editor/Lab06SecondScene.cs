using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

namespace Lab06.EditorTools
{
    /// <summary>
    /// Builds <c>Lab6_SecondScene</c> — the destination for Section 9's scene switch.
    ///
    /// The handout asks for a scene that "looks clearly different from the main one".
    /// Rather than a grey plane with a few primitives, this is a dusk colonnade: a dark
    /// polished floor ringed by columns, a lit plinth at the centre, warm lanterns and
    /// a sunset sky. It reads as a different *place* the moment it loads, which is the
    /// whole point of demonstrating a scene switch — and it reuses the Lab 05 mesh and
    /// material pipeline, so it is built from the same system rather than bolted on.
    ///
    /// Two details the handout calls out and that are easy to miss:
    ///   - The XR Interaction Manager is NOT part of the XR Origin prefab, so each
    ///     scene needs its own or no interactor works.
    ///   - Each scene needs its own XR Interaction Simulator, which is expected.
    /// </summary>
    public static class Lab06SecondScene
    {
        private const string ScenePath = "Assets/Lab06/Scenes/Lab6_SecondScene.unity";
        private const string SimulatorPrefab =
            "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Interaction Simulator/XR Interaction Simulator.prefab";

        [MenuItem("Tools/Lab 06/2. Build Second Scene", false, 11)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Lab06SceneBuilder.EnsureFolders();

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab06SceneBuilder.RigPrefab);
            if (rigPrefab == null)
            {
                EditorUtility.DisplayDialog("Lab 06",
                    "The XR Origin prefab was not found at\n" + Lab06SceneBuilder.RigPrefab +
                    "\n\nRun 'Tools > Lab 06 > 1. Build UI Scene' first — it creates the prefab.", "OK");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Lab 06", "Creating the second scene…", 0.1f);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                EditorUtility.DisplayProgressBar("Lab 06", "Building the gallery…", 0.35f);
                BuildEnvironment();

                EditorUtility.DisplayProgressBar("Lab 06", "Placing the rig…", 0.6f);
                GameObject rig = PlaceRig(rigPrefab);

                EditorUtility.DisplayProgressBar("Lab 06", "Building the Travel Panel…", 0.8f);
                BuildTravelPanel(rig);

                EditorUtility.DisplayProgressBar("Lab 06", "Saving…", 0.95f);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Lab06BuildList.Register();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[Lab 06] {ScenePath} built and added to the Build Profiles Scene List.");
        }

        // ---------------------------------------------------------- environment

        private static void BuildEnvironment()
        {
            var root = new GameObject("Lab06_Gallery");

            // --- dusk lighting -------------------------------------------------
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.76f, 0.52f);
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sunGo.transform.rotation = Quaternion.Euler(8f, 212f, 0f);   // low raking sun
            RenderSettings.sun = sun;

            Material sky = BuildSunsetSkybox();
            if (sky != null)
                RenderSettings.skybox = sky;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.33f, 0.27f, 0.31f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.20f, 0.21f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.10f);
            RenderSettings.ambientIntensity = 0.9f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.38f, 0.29f, 0.28f);
            RenderSettings.fogDensity = 0.012f;

            // --- floor ----------------------------------------------------------
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(root.transform, false);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);     // 40 x 40 m
            floor.GetComponent<Renderer>().sharedMaterial =
                Material("Lab06_GalleryFloor", new Color(0.13f, 0.12f, 0.14f), smoothness: 0.72f, metallic: 0.1f);

            // --- colonnade ------------------------------------------------------
            Material stone = Material("Lab06_GalleryStone", new Color(0.56f, 0.52f, 0.47f), 0.22f);
            Material brass = Material("Lab06_GalleryBrass", new Color(0.72f, 0.54f, 0.24f), 0.78f, 0.9f);

            const int columns = 10;
            const float radius = 9f;
            for (int i = 0; i < columns; i++)
            {
                float angle = i / (float)columns * Mathf.PI * 2f;
                var position = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                var column = new GameObject($"Column_{i + 1:00}");
                column.transform.SetParent(root.transform, false);
                column.transform.localPosition = position;

                Primitive(column.transform, "Shaft", PrimitiveType.Cylinder,
                    new Vector3(0f, 2.3f, 0f), new Vector3(0.45f, 2.3f, 0.45f), stone);
                Primitive(column.transform, "Base", PrimitiveType.Cube,
                    new Vector3(0f, 0.12f, 0f), new Vector3(0.85f, 0.24f, 0.85f), stone);
                Primitive(column.transform, "Capital", PrimitiveType.Cube,
                    new Vector3(0f, 4.68f, 0f), new Vector3(0.68f, 0.20f, 0.68f), brass);

                // Warm lantern between every other pair of columns.
                if (i % 2 != 0)
                    continue;

                var lightGo = new GameObject("Lantern");
                lightGo.transform.SetParent(column.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 4.2f, 0f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.74f, 0.45f);
                light.intensity = 4.2f;
                light.range = 14f;
                light.shadows = LightShadows.None;   // five shadowed points is not worth it
            }

            // --- centrepiece ------------------------------------------------------
            var plinth = new GameObject("Plinth");
            plinth.transform.SetParent(root.transform, false);
            Primitive(plinth.transform, "Base", PrimitiveType.Cylinder,
                new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.25f, 2.2f), stone);
            Primitive(plinth.transform, "Top", PrimitiveType.Cylinder,
                new Vector3(0f, 0.56f, 0f), new Vector3(1.8f, 0.06f, 1.8f), brass);

            GameObject orb = Primitive(plinth.transform, "Artifact", PrimitiveType.Sphere,
                new Vector3(0f, 1.25f, 0f), Vector3.one * 0.8f,
                Emissive("Lab06_GalleryOrb", new Color(0.21f, 0.77f, 0.84f), 3.2f));
            Object.DestroyImmediate(orb.GetComponent<Collider>());

            var orbLight = new GameObject("ArtifactLight");
            orbLight.transform.SetParent(plinth.transform, false);
            orbLight.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            var ol = orbLight.AddComponent<Light>();
            ol.type = LightType.Point;
            ol.color = new Color(0.33f, 0.80f, 0.90f);
            ol.intensity = 5.5f;
            ol.range = 11f;
            ol.shadows = LightShadows.None;

            // --- probe, so the polished floor reflects the colonnade --------------
            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(root.transform, false);
            probeGo.transform.localPosition = new Vector3(0f, 3f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.resolution = 128;
            probe.size = new Vector3(34f, 14f, 34f);
            probe.boxProjection = true;
        }

        private static GameObject Primitive(Transform parent, string name, PrimitiveType type,
                                            Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        // -------------------------------------------------------------- materials

        private static Material Material(string name, Color colour, float smoothness, float metallic = 0f)
        {
            string path = $"Assets/Lab06/Generated/Materials/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_Color")) material.SetColor("_Color", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material Emissive(string name, Color colour, float intensity)
        {
            string path = $"Assets/Lab06/Generated/Materials/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", colour);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", colour * intensity);

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material BuildSunsetSkybox()
        {
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
                return null;

            string path = "Assets/Lab06/Generated/Materials/Lab06_SunsetSky.mat";

            // Unlike the surface materials, this one is re-applied every build rather
            // than reused on sight. Its values get tuned, and silently keeping a stale
            // asset is how you end up staring at a green sky wondering why an edit did
            // nothing.
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew)
                material = new Material(shader) { name = "Lab06_SunsetSky" };
            material.SetFloat("_SunSize", 0.06f);
            material.SetFloat("_AtmosphereThickness", 1.2f);        // thick air = long red scatter
            material.SetColor("_SkyTint", new Color(0.95f, 0.62f, 0.42f));
            material.SetColor("_GroundColor", new Color(0.18f, 0.15f, 0.16f));
            material.SetFloat("_Exposure", 1.25f);
            material.SetInt("_SunDisk", 2);

            if (isNew)
                AssetDatabase.CreateAsset(material, path);
            else
                EditorUtility.SetDirty(material);

            return material;
        }

        // --------------------------------------------------------------- the rig

        private static GameObject PlaceRig(GameObject rigPrefab)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rig.name = "XR Origin (VR)";
            // Section 9c: on the floor, Y = 0.
            rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, -6.5f), Quaternion.identity);

            // Section 9c: the Interaction Manager is not part of the prefab, so without
            // this every interactor in the scene is silently inert.
            if (Object.FindFirstObjectByType<XRInteractionManager>() == null)
                new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

            var simulator = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
            if (simulator != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(simulator);
                instance.name = "XR Interaction Simulator";
            }
            else
            {
                Debug.LogWarning("[Lab 06] XR Interaction Simulator prefab not found; " +
                                 "you will not be able to drive this scene from the keyboard.");
            }

            return rig;
        }

        /// <summary>Section 9d–9e: the way back.</summary>
        private static void BuildTravelPanel(GameObject rig)
        {
            Camera camera = rig.GetComponentInChildren<Camera>();
            Lab06UIKit.EnsureEventSystem();

            GameObject canvas = Lab06UIKit.CreateWorldCanvas("Travel Panel", 760f, 440f, camera);
            Vector3 eye = camera != null
                ? camera.transform.position
                : rig.transform.position + Vector3.up * 1.2f;

            canvas.transform.position = rig.transform.position
                                      + rig.transform.forward * 2.2f
                                      + rig.transform.right * 1.5f
                                      + Vector3.up * 1.45f;
            // Forward points AWAY from the viewer: a world-space canvas is read from
            // the side its -Z faces. Getting this backwards renders mirrored text.
            Vector3 awayFromUser = canvas.transform.position - eye;
            if (awayFromUser.sqrMagnitude > 1e-4f)
                canvas.transform.rotation = Quaternion.LookRotation(awayFromUser.normalized, Vector3.up);

            Transform panel = Lab06UIKit.AddPanelBackground(canvas.transform).transform;

            Lab06UIKit.AddText(panel, "Travel Title", "THE GALLERY", Lab06UIKit.SizeTitle,
                Lab06UIKit.TextPrimary, new Vector2(0f, 140f), new Vector2(700f, 56f));
            Lab06UIKit.AddText(panel, "Travel Subtitle", "Hi, this is Sohaib Sarwar  ·  Lab 06 second scene",
                Lab06UIKit.SizeCaption, Lab06UIKit.TextMuted,
                new Vector2(0f, 90f), new Vector2(700f, 40f));
            Lab06UIKit.AddText(panel, "Travel Body",
                "Scene switching keeps the same XR Origin prefab, so locomotion works here too.",
                Lab06UIKit.SizeBody, Lab06UIKit.TextMuted,
                new Vector2(0f, 10f), new Vector2(660f, 90f));

            var loader = canvas.AddComponent<SceneLoader>();
            Button back = Lab06UIKit.AddButton(panel, "Back Button", "Back to Main Scene",
                new Vector2(0f, -120f), new Vector2(480f, 88f), Lab06UIKit.Accent * 0.55f);

            Lab06Events.Clear(back, Lab06Events.Path.ButtonClick);
            Lab06Events.BindString(back, Lab06Events.Path.ButtonClick,
                loader, nameof(SceneLoader.LoadScene), Lab06SceneBuilder.MainSceneName);
        }
    }

    /// <summary>
    /// Keeps both Lab 06 scenes in the Build Profiles Scene List.
    ///
    /// <see cref="SceneManager.LoadScene(string)"/> can only load scenes that are in
    /// this list, and the deliverable asks for a screenshot of it. Getting it wrong is
    /// the single most common reason the scene-switch buttons do nothing.
    /// </summary>
    public static class Lab06BuildList
    {
        private const string Main = "Assets/Lab06/Scenes/Lab6_UIScene.unity";
        private const string Second = "Assets/Lab06/Scenes/Lab6_SecondScene.unity";

        [MenuItem("Tools/Lab 06/3. Register Scenes in Build List", false, 12)]
        public static void Register()
        {
            var entries = new List<EditorBuildSettingsScene>();

            foreach (string path in new[] { Main, Second })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    entries.Add(new EditorBuildSettingsScene(path, true));
            }

            // Keep any other scenes that were already listed, after the Lab 06 pair.
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (entries.All(e => e.path != existing.path) &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(existing.path) != null)
                {
                    entries.Add(existing);
                }
            }

            EditorBuildSettings.scenes = entries.ToArray();

            Debug.Log("[Lab 06] Build Profiles Scene List:\n  " +
                      string.Join("\n  ", entries.Select((e, i) => $"{i}  {e.path}  enabled={e.enabled}")));
        }
    }
}
