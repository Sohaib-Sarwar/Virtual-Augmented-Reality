using System.Collections.Generic;
using System.IO;
using System.Linq;
using Object = UnityEngine.Object;
using Lab06.EditorTools;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Lab09.EditorTools
{
    /// <summary>
    /// Builds Lab 09 (Hand Interaction: grabbing, sockets and poking) into a copy of
    /// the Lab 06 scene, following the handout section by section. Safe to re-run:
    /// everything it creates lives under four roots that are rebuilt each time.
    ///
    /// Theme: "Star Vault Workshop". A walnut workbench with brass fittings, an iron
    /// door, and a small stone vault whose Star Core lights a beacon when it is
    /// carried to its pedestal.
    /// </summary>
    public static class Lab09Builder
    {
        public const string Root = "Assets/Lab09";
        public const string ScenePath = Root + "/Scenes/Lab9_InteractionScene.unity";
        const string SourceScene = "Assets/Lab06/Scenes/Lab6_UIScene.unity";
        const string MatDir = Root + "/Materials";
        const string PokePrefab = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/Interactors/Poke Interactor.prefab";
        const string LayerSettingsPath = "Assets/XRI/Settings/Resources/InteractionLayerSettings.asset";

        // Interaction layers (bit index in InteractionLayerSettings).
        public const int LayerDefault = 0, LayerKey = 1, LayerGateKey = 2, LayerCore = 3;
        static int Bits(params int[] layers) => layers.Aggregate(0, (m, l) => m | (1 << l));

        static float s_Floor;
        static readonly Dictionary<string, Material> s_Mats = new Dictionary<string, Material>();

        // ------------------------------------------------------------- menu

        [MenuItem("Tools/Lab 09/1. Build Interaction Scene", priority = 1)]
        public static void Build()
        {
            EnsureFolders();
            if (!File.Exists(ScenePath))
            {
                if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
                {
                    Debug.LogError("[Lab 09] Could not duplicate " + SourceScene);
                    return;
                }
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 1c: Welcome Panel off, Settings Panel's Lazy Follow off.
            var welcome = FindInScene("Welcome Panel");
            if (welcome != null) welcome.SetActive(false);
            var settings = FindInScene("Settings Panel");
            if (settings != null)
                foreach (var lf in settings.GetComponentsInChildren<LazyFollow>(true)) lf.enabled = false;

            foreach (var n in new[] { "Interaction Area", "Door", "Star Vault", "Core Pedestal" })
            {
                var old = FindInScene(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            EnsureInteractionLayers();
            BuildMaterials();

            var origin = FindInScene("XR Origin (VR)").transform;
            foreach (var mb in origin.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "LocomotionHUD") { mb.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(mb); continue; }
                if (mb == null || mb.GetType().Name != "LabIdentity") continue;
                var so = new SerializedObject(mb);
                so.FindProperty("labTitle").stringValue = "Lab 09 — Hand Interaction in VR";
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
            }
            s_Floor = FloorAt(origin.position + origin.forward * 1.5f);

            var area = BuildInteractionArea(origin);     // sections 1d, 3, 4, 5, 6, 7a-b, 8c
            var door = BuildDoor(origin);                // sections 1e, 7c-g
            var panel = BuildControlPanel(area.transform); // section 8d-e + lab task button
            BuildPuzzle(origin, area.transform, panel);  // lab task
            SetupControllers(origin);                    // 4e far attach, 8a-b poke interactors

            Selection.activeGameObject = area;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            RegisterInBuild();
            Debug.Log("[Lab 09] Built " + ScenePath + " (floor at y=" + s_Floor.ToString("F3") + ")");
        }

        [MenuItem("Tools/Lab 09/0. Open Lab 09 Scene", priority = 0)]
        public static void OpenScene()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // ---------------------------------------------------------- folders

        public static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "Lab09");
            foreach (var f in new[] { "Scenes", "Scripts", "Materials" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.CreateFolder(Root, f);
        }

        static void RegisterInBuild()
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != ScenePath))
            {
                list.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
        }

        // ------------------------------------------------- interaction layers

        static void EnsureInteractionLayers()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(LayerSettingsPath);
            if (asset == null) { Debug.LogError("[Lab 09] InteractionLayerSettings asset missing."); return; }
            var so = new SerializedObject(asset);
            var names = so.FindProperty("m_LayerNames");
            void Set(int i, string n)
            {
                var p = names.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == n) p.stringValue = n;
                else Debug.LogWarning($"[Lab 09] Interaction layer {i} already named '{p.stringValue}'.");
            }
            Set(LayerKey, "Key");
            Set(LayerGateKey, "Gate Key");
            Set(LayerCore, "Star Core");
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // ----------------------------------------------------------- materials

        static void BuildMaterials()
        {
            s_Mats.Clear();
            // Handout materials (section 3a, 5b).
            Mat("Orb Normal", "2F6BFF", 0.1f, 0.75f);
            Mat("Orb Hover", "FFD23F", 0f, 0.7f, emission: "FFC21A", emissionStrength: 1.4f);
            Mat("Orb Selected", "35D07F", 0f, 0.7f, emission: "21C46B", emissionStrength: 1.6f);
            Mat("Torch Lens", "C9CED6", 0.2f, 0.85f);
            Mat("Torch Lens On", "FFF1B8", 0f, 0.9f, emission: "FFE7A0", emissionStrength: 3.2f);

            // Each object gets its own coloured material (section 1d).
            Mat("Table Walnut", "6B4630", 0f, 0.38f, from: "M_Lab05_Timber", tiling: new Vector2(2.2f, 1f));
            Mat("Table Legs", "23262B", 0.85f, 0.55f, from: "M_Lab05_BrushedSteel");
            Mat("Brass Trim", "C8923A", 1f, 0.68f);
            Mat("Orb Stand", "B8862F", 1f, 0.66f);
            Mat("Grab Cube", "D7263D", 0f, 0.55f);
            Mat("Ball", "FF7A1A", 0f, 0.62f);
            Mat("Torch Body", "1D2733", 0.75f, 0.6f, from: "M_Lab05_BrushedSteel");
            Mat("Torch Grip", "0E1014", 0f, 0.25f);
            Mat("Plank Oak", "B78A55", 0f, 0.35f, from: "M_Lab05_Timber", tiling: new Vector2(1.6f, 0.3f));
            Mat("Key Brass", "E0B14A", 1f, 0.74f);
            Mat("Gate Key Verdigris", "2FA39A", 0.85f, 0.65f, emission: "0E5A55", emissionStrength: 0.9f);
            Mat("Key Tray Velvet", "3B1F3A", 0f, 0.15f);
            Mat("Lamp Metal", "2A2E35", 0.9f, 0.6f, from: "M_Lab05_BrushedSteel");
            Mat("Bulb Glow", "FFE0A3", 0f, 0.9f, emission: "FFD27A", emissionStrength: 4f);
            Mat("Door Frame Iron", "2B2F36", 0.8f, 0.45f, from: "M_Lab05_BrushedSteel");
            Mat("Door Panel Navy", "21407A", 0.1f, 0.45f, from: "M_Lab05_Timber", tiling: new Vector2(1f, 2f));
            Mat("Lock Brass", "C99A3E", 1f, 0.66f);
            Mat("Keyhole Black", "08090B", 0f, 0.2f);
            Mat("Vault Stone", "8C8A85", 0f, 0.25f, from: "M_Lab05_Concrete");
            Mat("Gate Iron", "3A3F47", 0.9f, 0.5f, from: "M_Lab05_BrushedSteel");
            Mat("Star Core", "6E4BFF", 0.2f, 0.85f, emission: "5B3BFF", emissionStrength: 2.2f);
            Mat("Pedestal Stone", "A9A49A", 0f, 0.3f, from: "M_Lab05_Concrete");
            Mat("Beacon Glow", "7FF3FF", 0f, 0.9f, emission: "39E6FF", emissionStrength: 5f);
            Mat("Vault Sign", "C8923A", 1f, 0.7f);
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, string hex, float metal, float smooth,
                            string emission = null, float emissionStrength = 1f,
                            string from = null, Vector2? tiling = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Material source = null;
            if (from != null)
            {
                var guid = AssetDatabase.FindAssets(from + " t:Material").FirstOrDefault();
                if (guid != null) source = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            }

            if (mat == null)
            {
                mat = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (source != null)
            {
                mat.shader = source.shader;
                mat.CopyPropertiesFromMaterial(source);
            }
            else
            {
                mat.shader = Shader.Find("Universal Render Pipeline/Lit");
                foreach (var tex in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                    if (mat.HasProperty(tex)) mat.SetTexture(tex, null);
                mat.DisableKeyword("_NORMALMAP"); mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            mat.name = name;
            var c = Hex(hex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            if (tiling.HasValue && mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);

            if (emission != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Hex(emission) * emissionStrength);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            EditorUtility.SetDirty(mat);
            s_Mats[name] = mat;
            return mat;
        }

        public static Material M(string name)
        {
            if (s_Mats.TryGetValue(name, out var m) && m != null) return m;
            return AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
        }

        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        // -------------------------------------------------------- geometry

        static float FloorAt(Vector3 p)
        {
            // Highest solid surface under p, ignoring the rig (its capsule would read as "floor").
            Physics.SyncTransforms();
            var origin = FindInScene("XR Origin (VR)");
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (origin != null && hit.transform.IsChildOf(origin.transform)) continue;
                var go = hit.transform.gameObject;
                if (go.GetComponentInParent<Canvas>() != null) continue;
                if (go.GetComponent<Rigidbody>() != null) continue;
                if (hit.point.y > p.y + 1.0f) continue;          // ignore overhead geometry
                best = Mathf.Max(best, hit.point.y);
            }
            return float.IsNegativeInfinity(best) ? p.y : best;
        }

        static GameObject Empty(string name, Transform parent, Vector3 localPos, Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler ?? Vector3.zero;
            return go;
        }

        enum Col { Keep, None, Box, Convex }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
                               string mat, Vector3? euler = null, Col col = Col.Keep)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler ?? Vector3.zero;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = M(mat);
            r.shadowCastingMode = ShadowCastingMode.On;

            if (col != Col.Keep)
            {
                var existing = go.GetComponent<Collider>();
                if (existing != null) Object.DestroyImmediate(existing);
                if (col == Col.Box) go.AddComponent<BoxCollider>();
                else if (col == Col.Convex) { var mc = go.AddComponent<MeshCollider>(); mc.convex = true; }
            }
            return go;
        }

        // ------------------------------------------------ section 1d + 3 to 8

        static GameObject BuildInteractionArea(Transform origin)
        {
            var yaw = origin.eulerAngles.y;
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var pos = origin.position + fwd * 1.5f; pos.y = FloorAt(new Vector3(pos.x, origin.position.y, pos.z));
            var area = new GameObject("Interaction Area");
            area.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var a = area.transform;

            // Table: walnut top with brass edge, steel legs.
            var table = Empty("Table", a, Vector3.zero);
            const float top = 0.805f;
            Prim(PrimitiveType.Cube, "Table Top", table.transform, new Vector3(0, 0.78f, 0), new Vector3(1.6f, 0.05f, 0.8f), "Table Walnut");
            Prim(PrimitiveType.Cube, "Edge Trim", table.transform, new Vector3(0, 0.765f, -0.402f), new Vector3(1.6f, 0.02f, 0.006f), "Brass Trim", col: Col.None);
            Prim(PrimitiveType.Cube, "Apron", table.transform, new Vector3(0, 0.71f, 0), new Vector3(1.44f, 0.08f, 0.64f), "Table Legs");
            foreach (var (n, x, z) in new[] { ("Leg FL", -0.74f, -0.34f), ("Leg FR", 0.74f, -0.34f), ("Leg BL", -0.74f, 0.34f), ("Leg BR", 0.74f, 0.34f) })
                Prim(PrimitiveType.Cube, n, table.transform, new Vector3(x, 0.3775f, z), new Vector3(0.055f, 0.755f, 0.055f), "Table Legs");

            BuildInfoOrb(a, top);           // section 3 + Mini Task 1
            BuildGrabbables(a, top);        // section 4
            BuildTorch(a, top);             // section 5
            BuildPlank(a, top);             // section 6
            BuildKey(a, top);               // section 7a-b
            BuildDeskLamp(a, top);          // section 8c
            return area;
        }

        static void BuildInfoOrb(Transform a, float top)
        {
            Prim(PrimitiveType.Cylinder, "Orb Stand", a, new Vector3(-0.62f, top + 0.012f, -0.05f), new Vector3(0.15f, 0.012f, 0.15f), "Orb Stand", col: Col.Convex);
            var orb = Prim(PrimitiveType.Sphere, "Info Orb", a, new Vector3(-0.62f, top + 0.024f + 0.1f, -0.05f), Vector3.one * 0.18f, "Orb Normal");

            var simple = orb.AddComponent<XRSimpleInteractable>();

            // 3d: Selected Shell (green, no collider, unticked).
            var shell = Prim(PrimitiveType.Sphere, "Selected Shell", orb.transform, Vector3.zero, Vector3.one * 1.1f, "Orb Selected", col: Col.None);
            shell.SetActive(false);

            // Mini Task 1: Point Light under the orb, unticked, switched by Activate.
            var lightGo = Empty("Orb Light", orb.transform, Vector3.zero);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 2.2f; light.intensity = 4f;
            light.color = Hex("FFE6A8"); light.shadows = LightShadows.None;
            lightGo.SetActive(false);

            var mr = orb.GetComponent<MeshRenderer>();
            Events.Obj(simple, "m_HoverEntered", mr, "set_material", M("Orb Hover"));
            Events.Obj(simple, "m_HoverExited", mr, "set_material", M("Orb Normal"));
            Events.Bool(simple, "m_SelectEntered", shell, "SetActive", true);
            Events.Bool(simple, "m_SelectExited", shell, "SetActive", false);
            Events.Bool(simple, "m_Activated", lightGo, "SetActive", true);
            Events.Bool(simple, "m_Deactivated", lightGo, "SetActive", false);
        }

        static void BuildGrabbables(Transform a, float top)
        {
            var cube = Prim(PrimitiveType.Cube, "Grab Cube", a, new Vector3(-0.34f, top + 0.061f, -0.12f), Vector3.one * 0.12f, "Grab Cube", new Vector3(0, 12f, 0));
            cube.AddComponent<XRGrabInteractable>();

            var ball = Prim(PrimitiveType.Sphere, "Ball", a, new Vector3(-0.1f, top + 0.071f, -0.12f), Vector3.one * 0.14f, "Ball");
            ball.AddComponent<XRGrabInteractable>();
            var rb = ball.GetComponent<Rigidbody>();
            rb.angularDamping = 2.5f;
            rb.linearDamping = 0.4f;
        }

        static void BuildTorch(Transform a, float top)
        {
            var torch = Empty("Torch", a, new Vector3(0.16f, top + 0.036f, -0.1f), new Vector3(0, -62f, 0));
            var t = torch.transform;
            Prim(PrimitiveType.Cylinder, "Body", t, Vector3.zero, new Vector3(0.05f, 0.11f, 0.05f), "Torch Body", new Vector3(90, 0, 0));
            var head = Prim(PrimitiveType.Cylinder, "Head", t, new Vector3(0, 0, 0.13f), new Vector3(0.072f, 0.03f, 0.072f), "Torch Lens", new Vector3(90, 0, 0));
            Prim(PrimitiveType.Cylinder, "Grip Ring", t, new Vector3(0, 0, -0.05f), new Vector3(0.056f, 0.022f, 0.056f), "Torch Grip", new Vector3(90, 0, 0), Col.None);
            Prim(PrimitiveType.Cylinder, "Tail Cap", t, new Vector3(0, 0, -0.113f), new Vector3(0.054f, 0.006f, 0.054f), "Brass Trim", new Vector3(90, 0, 0), Col.None);

            // 5a: Spot Light along the torch, unticked.
            var spotGo = Empty("Spot Light", t, new Vector3(0, 0, 0.17f));
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot; spot.range = 7f; spot.spotAngle = 42f; spot.innerSpotAngle = 22f;
            spot.intensity = 14f; spot.color = Hex("FFF0C8"); spot.shadows = LightShadows.Soft;
            spotGo.SetActive(false);

            // 5c: Attach Point at the back of the body, where a hand holds it.
            var attach = Empty("Attach Point", t, new Vector3(0, 0, -0.05f));

            // 5d: XR Grab Interactable using the Attach Point.
            var grab = torch.AddComponent<XRGrabInteractable>();
            grab.attachTransform = attach.transform;
            torch.GetComponent<Rigidbody>().mass = 0.6f;

            // 5e: Activated / Deactivated switch the light and the lens.
            var headR = head.GetComponent<MeshRenderer>();
            Events.Bool(grab, "m_Activated", spotGo, "SetActive", true);
            Events.Obj(grab, "m_Activated", headR, "set_material", M("Torch Lens On"));
            Events.Bool(grab, "m_Deactivated", spotGo, "SetActive", false);
            Events.Obj(grab, "m_Deactivated", headR, "set_material", M("Torch Lens"));
        }

        static void BuildPlank(Transform a, float top)
        {
            var plank = Prim(PrimitiveType.Cube, "Plank", a, new Vector3(-0.05f, top + 0.021f, 0.24f), new Vector3(0.9f, 0.04f, 0.12f), "Plank Oak");
            var grab = plank.AddComponent<XRGrabInteractable>();
            grab.selectMode = InteractableSelectMode.Multiple;           // 6a
            plank.AddComponent<XRGeneralGrabTransformer>();             // 6b, defaults kept
            plank.GetComponent<Rigidbody>().mass = 2f;
        }

        static void BuildKey(Transform a, float top)
        {
            var key = Empty("Key", a, new Vector3(0.42f, top + 0.008f, -0.12f), new Vector3(0, 18f, 0));
            var k = key.transform;
            Prim(PrimitiveType.Cube, "Shaft", k, new Vector3(0, 0, 0.005f), new Vector3(0.012f, 0.012f, 0.09f), "Key Brass");
            Prim(PrimitiveType.Cylinder, "Bow", k, new Vector3(0, 0, -0.06f), new Vector3(0.052f, 0.005f, 0.052f), "Key Brass", col: Col.Box);
            Prim(PrimitiveType.Cylinder, "Bow Hole", k, new Vector3(0, 0.0011f, -0.06f), new Vector3(0.022f, 0.0045f, 0.022f), "Keyhole Black", col: Col.None);
            Prim(PrimitiveType.Cube, "Bit", k, new Vector3(0.013f, 0, 0.036f), new Vector3(0.024f, 0.01f, 0.018f), "Key Brass");

            var grab = key.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = Bits(LayerDefault, LayerKey);      // 7b: Default + Key
            key.GetComponent<Rigidbody>().mass = 0.15f;
        }

        static void BuildDeskLamp(Transform a, float top)
        {
            var lamp = Empty("Desk Lamp", a, new Vector3(0.62f, top, 0.24f));
            var l = lamp.transform;
            Prim(PrimitiveType.Cylinder, "Base", l, new Vector3(0, 0.012f, 0), new Vector3(0.14f, 0.012f, 0.14f), "Lamp Metal", col: Col.Convex);
            Prim(PrimitiveType.Cylinder, "Pole", l, new Vector3(0, 0.024f + 0.18f, 0), new Vector3(0.016f, 0.18f, 0.016f), "Lamp Metal", col: Col.Convex);
            Prim(PrimitiveType.Cylinder, "Lamp Cap", l, new Vector3(0, 0.43f, 0), new Vector3(0.1f, 0.012f, 0.1f), "Brass Trim", col: Col.None);

            var lightGo = Empty("Desk Light", l, new Vector3(0, 0.385f, 0));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 3f; light.intensity = 12f;
            light.color = Hex("FFD9A0"); light.shadows = LightShadows.Soft;
            Prim(PrimitiveType.Sphere, "Bulb", lightGo.transform, Vector3.zero, Vector3.one * 0.065f, "Bulb Glow", col: Col.None);
            lightGo.SetActive(false);
        }

        // ------------------------------------------------- section 1e + 7

        static GameObject BuildDoor(Transform origin)
        {
            var yaw = origin.eulerAngles.y;
            var body = Quaternion.Euler(0, yaw, 0);
            var pos = origin.position + body * new Vector3(3.7f, 0, 0.9f); pos.y = FloorAt(pos);
            var door = new GameObject("Door");
            door.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw + 90f, 0));
            var d = door.transform;

            Prim(PrimitiveType.Cube, "Post Left", d, new Vector3(-0.6f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.12f), "Door Frame Iron");
            Prim(PrimitiveType.Cube, "Post Right", d, new Vector3(0.6f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.12f), "Door Frame Iron");
            Prim(PrimitiveType.Cube, "Top Beam", d, new Vector3(0, 2.16f, 0), new Vector3(1.32f, 0.12f, 0.14f), "Door Frame Iron");
            Prim(PrimitiveType.Cube, "Threshold", d, new Vector3(0, 0.006f, 0), new Vector3(1.32f, 0.012f, 0.2f), "Brass Trim", col: Col.None);

            var hinge = Empty("Door Hinge", d, new Vector3(-0.545f, 0, 0));
            Prim(PrimitiveType.Cube, "Door Panel", hinge.transform, new Vector3(0.535f, 1.04f, 0), new Vector3(1.06f, 2.04f, 0.05f), "Door Panel Navy");
            Prim(PrimitiveType.Cylinder, "Handle Front", hinge.transform, new Vector3(0.95f, 1.0f, -0.045f), new Vector3(0.04f, 0.02f, 0.04f), "Lock Brass", new Vector3(90, 0, 0), Col.None);
            Prim(PrimitiveType.Cylinder, "Handle Back", hinge.transform, new Vector3(0.95f, 1.0f, 0.045f), new Vector3(0.04f, 0.02f, 0.04f), "Lock Brass", new Vector3(90, 0, 0), Col.None);

            var doorLock = hinge.AddComponent<DoorLock>();
            doorLock.openAngle = -90f;   // +90 swings towards the user, so -90 (7h)

            // Lock on the right post at 1 m, with the Key Socket just in front of it.
            var lockGo = Empty("Lock", d, new Vector3(0.6f, 1.0f, -0.085f));
            Prim(PrimitiveType.Cube, "Lock Body", lockGo.transform, Vector3.zero, new Vector3(0.09f, 0.13f, 0.05f), "Lock Brass");
            Prim(PrimitiveType.Cylinder, "Keyhole", lockGo.transform, new Vector3(0, -0.01f, -0.026f), new Vector3(0.018f, 0.003f, 0.018f), "Keyhole Black", new Vector3(90, 0, 0), Col.None);

            var socket = Empty("Key Socket", lockGo.transform, new Vector3(0, -0.01f, -0.05f));
            var box = socket.AddComponent<BoxCollider>();
            box.isTrigger = true; box.size = Vector3.one * 0.15f;
            var si = socket.AddComponent<XRSocketInteractor>();
            si.interactionLayers = Bits(LayerKey);                     // Key only

            Events.Void(si, "m_SelectEntered", doorLock, "Unlock");
            Events.Void(si, "m_SelectExited", doorLock, "Lock");
            return door;
        }

        // --------------------------------------------- section 8d-e (+ lab task)

        static GameObject BuildControlPanel(Transform area)
        {
            var cam = Camera.main;
            var go = Lab06UIKit.CreateWorldCanvas("Control Panel", 600, 300, cam);
            go.transform.SetParent(area, false);
            go.transform.localPosition = new Vector3(1.06f, 1.1f, -0.42f);
            go.transform.localEulerAngles = new Vector3(30f, 35f, 0f);
            go.transform.localScale = Vector3.one * 0.001f;
            var c = go.transform;

            Lab06UIKit.AddPanelBackground(c, "Panel");
            Lab06UIKit.AddText(c, "Title", "CONTROL PANEL", 30, Lab06UIKit.TextPrimary, new Vector2(-95, 112), new Vector2(380, 44), TextAlignmentOptions.Left);
            Lab06UIKit.AddText(c, "Subtitle", "poke a button to press it", 17, Lab06UIKit.TextMuted, new Vector2(-95, 82), new Vector2(380, 26), TextAlignmentOptions.Left);
            Lab06UIKit.AddText(c, "Tag", "LAB 09  ·  SOHAIB 465597", 15, Lab06UIKit.Accent, new Vector2(170, 112), new Vector2(230, 30), TextAlignmentOptions.Right);

            var on = Lab06UIKit.AddButton(c, "Light On", "Light On", new Vector2(-192, 18), new Vector2(176, 84));
            var off = Lab06UIKit.AddButton(c, "Light Off", "Light Off", new Vector2(0, 18), new Vector2(176, 84));
            var reveal = Lab06UIKit.AddButton(c, "Reveal Key", "Reveal Key", new Vector2(192, 18), new Vector2(176, 84), Hex("6A4A1C"));
            foreach (var b in new[] { on, off, reveal })
            {
                var t = b.GetComponentInChildren<TextMeshProUGUI>();
                t.fontSize = 26; t.fontStyle = FontStyles.Bold;
            }

            var deskLight = area.Find("Desk Lamp/Desk Light").gameObject;
            Events.Bool(on, "m_OnClick", deskLight, "SetActive", true);     // 8e
            Events.Bool(off, "m_OnClick", deskLight, "SetActive", false);

            // Status strip for the vault puzzle.
            var board = go.AddComponent<PuzzleStatusBoard>();
            board.headline = Lab06UIKit.AddText(c, "Puzzle Headline", "Press Reveal Key to begin", 17, Lab06UIKit.TextMuted,
                new Vector2(0, -56), new Vector2(560, 26), TextAlignmentOptions.Center);
            board.keyRevealed = Chip(c, "Chip Key", "Gate Key", -190);
            board.gateOpen = Chip(c, "Chip Gate", "Gate Open", 0);
            board.corePlaced = Chip(c, "Chip Core", "Core Placed", 190);
            return go;
        }

        static PuzzleStatusBoard.Stage Chip(Transform canvas, string name, string label, float x)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            go.transform.SetParent(canvas, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(176, 44); rt.anchoredPosition = new Vector2(x, -102);
            var img = go.AddComponent<Image>();
            img.sprite = Lab06UIKit.RoundedRect(); img.type = Image.Type.Sliced; img.raycastTarget = false;
            img.color = new Color(0.12f, 0.16f, 0.24f, 1f);

            var dotGo = new GameObject("Dot", typeof(RectTransform));
            dotGo.layer = go.layer; dotGo.transform.SetParent(go.transform, false);
            var drt = dotGo.GetComponent<RectTransform>();
            drt.sizeDelta = new Vector2(14, 14); drt.anchoredPosition = new Vector2(-66, 0);
            var dot = dotGo.AddComponent<Image>();
            dot.sprite = Lab06UIKit.Circle(); dot.raycastTarget = false;

            var text = Lab06UIKit.AddText(go.transform, "Label", label, 18, Lab06UIKit.TextPrimary, new Vector2(12, 0), new Vector2(130, 36), TextAlignmentOptions.Left);
            return new PuzzleStatusBoard.Stage { chip = img, dot = dot, label = text };
        }

        // ------------------------------------------------------------ lab task

        static void BuildPuzzle(Transform origin, Transform area, GameObject panel)
        {
            var board = panel.GetComponent<PuzzleStatusBoard>();
            var yaw = origin.eulerAngles.y;
            var body = Quaternion.Euler(0, yaw, 0);

            // Gate Key on a velvet tray, hidden until Reveal Key is poked.
            const float top = 0.805f;
            Prim(PrimitiveType.Cube, "Key Tray", area, new Vector3(0.64f, top + 0.005f, -0.27f), new Vector3(0.22f, 0.01f, 0.12f), "Key Tray Velvet");
            var gk = Empty("Gate Key", area, new Vector3(0.64f, top + 0.019f, -0.27f), new Vector3(0, 82f, 0));
            var g = gk.transform;
            Prim(PrimitiveType.Cube, "Shaft", g, new Vector3(0, 0, 0.0f), new Vector3(0.015f, 0.015f, 0.12f), "Gate Key Verdigris");
            Prim(PrimitiveType.Cylinder, "Bow", g, new Vector3(0, 0, -0.075f), new Vector3(0.064f, 0.006f, 0.064f), "Gate Key Verdigris", col: Col.Box);
            Prim(PrimitiveType.Cylinder, "Bow Hole", g, new Vector3(0, 0.0013f, -0.075f), new Vector3(0.03f, 0.0055f, 0.03f), "Keyhole Black", col: Col.None);
            Prim(PrimitiveType.Cube, "Bit A", g, new Vector3(0.014f, 0, 0.045f), new Vector3(0.026f, 0.012f, 0.014f), "Gate Key Verdigris");
            Prim(PrimitiveType.Cube, "Bit B", g, new Vector3(0.012f, 0, 0.022f), new Vector3(0.022f, 0.012f, 0.01f), "Gate Key Verdigris");
            var gkGrip = Empty("Gate Key Grip", g, new Vector3(0, 0, -0.075f));       // its own Attach Transform
            var gkGrab = gk.AddComponent<XRGrabInteractable>();
            gkGrab.attachTransform = gkGrip.transform;
            gkGrab.interactionLayers = Bits(LayerDefault, LayerGateKey);
            gk.GetComponent<Rigidbody>().mass = 0.2f;
            gk.SetActive(false);

            var reveal = panel.transform.Find("Reveal Key").GetComponent<Button>();
            Events.Bool(reveal, "m_OnClick", gk, "SetActive", true);
            Events.Bool(reveal, "m_OnClick", board, "SetKeyRevealed", true);

            // ---- Star Vault: a stone vault whose iron gate opens with the Gate Key.
            var vpos = origin.position + body * new Vector3(6.8f, 0, 0.9f); vpos.y = FloorAt(vpos);
            var vault = new GameObject("Star Vault");
            vault.transform.SetPositionAndRotation(vpos, Quaternion.Euler(0, yaw + 90f, 0));
            var v = vault.transform;

            Prim(PrimitiveType.Cube, "Gate Post Left", v, new Vector3(-0.6f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.14f), "Gate Iron");
            Prim(PrimitiveType.Cube, "Gate Post Right", v, new Vector3(0.6f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.14f), "Gate Iron");
            Prim(PrimitiveType.Cube, "Gate Beam", v, new Vector3(0, 2.2f, 0), new Vector3(1.4f, 0.2f, 0.16f), "Gate Iron");
            Prim(PrimitiveType.Cube, "Wall Left", v, new Vector3(-0.72f, 1.15f, 0.82f), new Vector3(0.14f, 2.3f, 1.78f), "Vault Stone");
            Prim(PrimitiveType.Cube, "Wall Right", v, new Vector3(0.72f, 1.15f, 0.82f), new Vector3(0.14f, 2.3f, 1.78f), "Vault Stone");
            Prim(PrimitiveType.Cube, "Wall Back", v, new Vector3(0, 1.15f, 1.65f), new Vector3(1.58f, 2.3f, 0.14f), "Vault Stone");
            Prim(PrimitiveType.Cube, "Roof", v, new Vector3(0, 2.36f, 0.8f), new Vector3(1.7f, 0.14f, 1.9f), "Vault Stone");
            Prim(PrimitiveType.Cube, "Roof Trim", v, new Vector3(0, 2.28f, -0.13f), new Vector3(1.72f, 0.04f, 0.04f), "Brass Trim", col: Col.None);

            var gateHinge = Empty("Gate Hinge", v, new Vector3(-0.545f, 0, 0));
            var gh = gateHinge.transform;
            Prim(PrimitiveType.Cube, "Gate Panel", gh, new Vector3(0.535f, 1.05f, 0), new Vector3(1.06f, 2.06f, 0.04f), "Gate Iron");
            for (int i = 0; i < 6; i++)   // raised bars on both faces (visual only)
            {
                float x = 0.1f + i * 0.17f;
                Prim(PrimitiveType.Cube, "Bar " + (i + 1), gh, new Vector3(x, 1.05f, -0.03f), new Vector3(0.03f, 2.0f, 0.02f), "Door Frame Iron", col: Col.None);
            }
            Prim(PrimitiveType.Cube, "Rail Top", gh, new Vector3(0.535f, 1.8f, -0.035f), new Vector3(1.02f, 0.05f, 0.02f), "Brass Trim", col: Col.None);
            Prim(PrimitiveType.Cube, "Rail Bottom", gh, new Vector3(0.535f, 0.3f, -0.035f), new Vector3(1.02f, 0.05f, 0.02f), "Brass Trim", col: Col.None);
            var gateLock = gateHinge.AddComponent<DoorLock>();
            gateLock.openAngle = -100f;
            gateLock.speed = 110f;

            var lockGo = Empty("Gate Lock", v, new Vector3(0.6f, 1.0f, -0.095f));
            Prim(PrimitiveType.Cube, "Lock Body", lockGo.transform, Vector3.zero, new Vector3(0.1f, 0.15f, 0.05f), "Gate Key Verdigris");
            Prim(PrimitiveType.Cylinder, "Keyhole", lockGo.transform, new Vector3(0, -0.012f, -0.026f), new Vector3(0.02f, 0.003f, 0.02f), "Keyhole Black", new Vector3(90, 0, 0), Col.None);
            var gs = Empty("Gate Key Socket", lockGo.transform, new Vector3(0, -0.012f, -0.115f));
            var gbox = gs.AddComponent<BoxCollider>(); gbox.isTrigger = true; gbox.size = Vector3.one * 0.15f;
            var gsi = gs.AddComponent<XRSocketInteractor>();
            gsi.interactionLayers = Bits(LayerGateKey);                // Gate Key only
            Events.Void(gsi, "m_SelectEntered", gateLock, "Unlock");
            Events.Bool(gsi, "m_SelectEntered", board, "SetGateOpen", true);
            Events.Void(gsi, "m_SelectExited", gateLock, "Lock");
            Events.Bool(gsi, "m_SelectExited", board, "SetGateOpen", false);

            Sign(v, "Vault Sign", "STAR VAULT", new Vector3(0, 2.2f, -0.085f));

            // Inside: the Star Core on a cradle, lit softly so it reads through the gate.
            Prim(PrimitiveType.Cylinder, "Core Cradle", v, new Vector3(0, 0.42f, 0.7f), new Vector3(0.34f, 0.42f, 0.34f), "Pedestal Stone", col: Col.Convex);
            var core = Prim(PrimitiveType.Sphere, "Star Core", v, new Vector3(0, 0.84f + 0.215f, 0.7f), Vector3.one * 0.42f, "Star Core");
            var coreGrab = core.AddComponent<XRGrabInteractable>();
            coreGrab.selectMode = InteractableSelectMode.Multiple;     // carried with both hands
            coreGrab.useDynamicAttach = true;                          // held where it is touched
            coreGrab.interactionLayers = Bits(LayerDefault, LayerCore);
            core.AddComponent<XRGeneralGrabTransformer>();
            var crb = core.GetComponent<Rigidbody>(); crb.mass = 4f; crb.angularDamping = 1.2f;
            var glowGo = Empty("Vault Glow", v, new Vector3(0, 1.9f, 0.8f));
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 3.2f; glow.intensity = 2.5f; glow.color = Hex("9C86FF"); glow.shadows = LightShadows.None;

            // ---- Core Pedestal with a socket that only accepts the Star Core.
            var ppos = origin.position + body * new Vector3(5.6f, 0, -0.6f); ppos.y = FloorAt(ppos);
            var ped = new GameObject("Core Pedestal");
            ped.transform.SetPositionAndRotation(ppos, Quaternion.Euler(0, yaw + 90f, 0));
            var p = ped.transform;
            Prim(PrimitiveType.Cube, "Plinth", p, new Vector3(0, 0.04f, 0), new Vector3(0.6f, 0.08f, 0.6f), "Pedestal Stone");
            Prim(PrimitiveType.Cube, "Column", p, new Vector3(0, 0.5f, 0), new Vector3(0.36f, 0.84f, 0.36f), "Pedestal Stone");
            Prim(PrimitiveType.Cylinder, "Cap", p, new Vector3(0, 0.94f, 0), new Vector3(0.5f, 0.02f, 0.5f), "Brass Trim", col: Col.Convex);
            var csock = Empty("Core Socket", p, new Vector3(0, 0.96f + 0.215f, 0));
            var cbox = csock.AddComponent<BoxCollider>(); cbox.isTrigger = true; cbox.size = Vector3.one * 0.5f;
            var csi = csock.AddComponent<XRSocketInteractor>();
            csi.interactionLayers = Bits(LayerCore);
            Sign(p, "Pedestal Sign", "PLACE THE STAR CORE", new Vector3(0, 0.6f, -0.185f), 0.55f);

            // Beacon: what turns on when the core is placed.
            var beacon = Empty("Beacon", p, Vector3.zero);
            var bl = Empty("Beacon Light", beacon.transform, new Vector3(0, 1.6f, 0));
            var blight = bl.AddComponent<Light>();
            blight.type = LightType.Point; blight.range = 9f; blight.intensity = 6f; blight.color = Hex("6FEFFF"); blight.shadows = LightShadows.None;
            Prim(PrimitiveType.Cylinder, "Beacon Beam", beacon.transform, new Vector3(0, 1.4f + 1.6f, 0), new Vector3(0.05f, 1.6f, 0.05f), "Beacon Glow", col: Col.None);
            var halo = Prim(PrimitiveType.Cylinder, "Halo", beacon.transform, new Vector3(0, 0.955f, 0), new Vector3(0.62f, 0.004f, 0.62f), "Beacon Glow", col: Col.None);
            var pulse = beacon.AddComponent<BeaconPulse>();
            pulse.beaconLight = blight; pulse.halo = halo.transform; pulse.baseIntensity = 6f;
            beacon.SetActive(false);

            Events.Bool(csi, "m_SelectEntered", beacon, "SetActive", true);
            Events.Bool(csi, "m_SelectEntered", board, "SetCorePlaced", true);
            Events.Bool(csi, "m_SelectExited", beacon, "SetActive", false);
            Events.Bool(csi, "m_SelectExited", board, "SetCorePlaced", false);

            WarnOverlaps(vault.transform, ped.transform);
        }

        static void Sign(Transform parent, string name, string text, Vector3 localPos, float size = 0.9f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            var font = Lab06Bootstrap.ResolveFont();
            if (font != null) tmp.font = font;
            tmp.text = text; tmp.fontSize = size; tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Hex("F3D28A"); tmp.fontStyle = FontStyles.Bold; tmp.characterSpacing = 8f;
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(1.6f, 0.2f);
        }

        static void WarnOverlaps(params Transform[] roots)
        {
            Physics.SyncTransforms();
            foreach (var root in roots)
            {
                var rs = root.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                foreach (var hit in Physics.OverlapBox(b.center + Vector3.up * 0.05f, b.extents * 0.95f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(root) && !hit.name.Contains("Floor") && !hit.name.Contains("Terrain"))
                        Debug.LogWarning($"[Lab 09] {root.name} overlaps {hit.name}", hit);
            }
        }

        // --------------------------------------------------- section 4e + 8a-b

        static void SetupControllers(Transform origin)
        {
            foreach (var nf in origin.GetComponentsInChildren<NearFarInteractor>(true))
            {
                nf.farAttachMode = InteractorFarAttachMode.Near;
                PrefabUtility.RecordPrefabInstancePropertyModifications(nf);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PokePrefab);
            if (prefab == null) { Debug.LogError("[Lab 09] Poke Interactor prefab not found: " + PokePrefab); return; }
            foreach (var side in new[] { "Left Controller", "Right Controller" })
            {
                var ctrl = origin.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == side);
                if (ctrl == null) continue;
                var existing = ctrl.GetComponentInChildren<XRPokeInteractor>(true);
                if (existing == null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ctrl);
                    inst.name = "Poke Interactor";
                    existing = inst.GetComponent<XRPokeInteractor>();
                }
                existing.enableUIInteraction = true;                    // 8b
                PrefabUtility.RecordPrefabInstancePropertyModifications(existing);
            }
        }

        // ---------------------------------------------------------- utility

        public static GameObject FindInScene(string name)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (name.Contains("/"))
            {
                int cut = name.IndexOf('/');
                var parent = FindInScene(name.Substring(0, cut));
                var child = parent != null ? parent.transform.Find(name.Substring(cut + 1)) : null;
                return child != null ? child.gameObject : null;
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
                var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        /// <summary>Writes persistent UnityEvent calls exactly as the Inspector would.</summary>
        public static class Events
        {
            public static void Bool(Object owner, string path, Object target, string method, bool v)
                => Write(owner, path, target, method, PersistentListenerMode.Bool, v);
            public static void Void(Object owner, string path, Object target, string method)
                => Write(owner, path, target, method, PersistentListenerMode.Void, null);
            public static void Obj(Object owner, string path, Object target, string method, Object arg)
                => Write(owner, path, target, method, PersistentListenerMode.Object, arg);

            static void Write(Object owner, string path, Object target, string method, PersistentListenerMode mode, object arg)
            {
                var so = new SerializedObject(owner);
                var ev = so.FindProperty(path);
                if (ev == null) { Debug.LogError($"[Lab 09] No event {path} on {owner}"); return; }
                var calls = ev.FindPropertyRelative("m_PersistentCalls.m_Calls");
                int i = calls.arraySize;
                calls.InsertArrayElementAtIndex(i);
                var call = calls.GetArrayElementAtIndex(i);
                call.FindPropertyRelative("m_Target").objectReferenceValue = target;
                call.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue = TypeName(target.GetType());
                call.FindPropertyRelative("m_MethodName").stringValue = method;
                call.FindPropertyRelative("m_Mode").enumValueIndex = (int)mode;
                call.FindPropertyRelative("m_CallState").enumValueIndex = (int)UnityEventCallState.RuntimeOnly;
                var args = call.FindPropertyRelative("m_Arguments");
                args.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = null;
                args.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue = "";
                args.FindPropertyRelative("m_BoolArgument").boolValue = false;
                if (mode == PersistentListenerMode.Bool) args.FindPropertyRelative("m_BoolArgument").boolValue = (bool)arg;
                if (mode == PersistentListenerMode.Object)
                {
                    var o = (Object)arg;
                    args.FindPropertyRelative("m_ObjectArgument").objectReferenceValue = o;
                    args.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName").stringValue = TypeName(o.GetType());
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(owner);
            }

            static string TypeName(System.Type t) => $"{t.FullName}, {t.Assembly.GetName().Name}";
        }
    }
}
