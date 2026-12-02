using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lab12;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Simulation;
using Object = UnityEngine.Object;

namespace Lab12.EditorTools
{
    public static class Lab12Builder
    {
        public const string MarkerTex = "Assets/AR Markers/MarkerIcon.jpg";
        public const string LibraryPath = "Assets/AR Markers/ReferenceImageLibrary.asset";
        public const string Root = "Assets/Lab12";
        public const string MarkerScene = Root + "/Scenes/Lab12_MarkerAR.unity";
        public const string FaceScene = Root + "/Scenes/AR Scene.unity";
        public const string LunarPrefab = Root + "/Prefabs/LunarModule.prefab";
        public const string FacePrefab = Root + "/Prefabs/AR Default Face.prefab";
        public const string EnvPrefab = Root + "/Simulation/Lab12_StudyDesk_Environment.prefab";
        public const string FaceMesh = Root + "/Models/canonical_face_mesh.fbx";
        public const string HatModel = Root + "/Models/Accessories/FishermansHat/fishermans_hat_1k.fbx";
        public const string GlassesModel = Root + "/Models/Accessories/RoundSpectacles/round_spectacles_1k.fbx";
        public const float MarkerWidth = 0.20f;

        static readonly Color Ink = new Color(0.07f, 0.09f, 0.12f, 0.86f);
        static readonly Color Amber = new Color(0.96f, 0.69f, 0.25f);
        static readonly Color Paper = new Color(0.93f, 0.94f, 0.95f);
        static readonly Color Muted = new Color(0.66f, 0.70f, 0.75f);

        // ------------------------------------------------------------------ all
        public static string BuildAll()
        {
            var log = new List<string>();
            log.Add(ImportSettings());
            log.Add(BuildLibrary());
            log.Add(BuildLunarPrefab());
            log.Add(BuildEnvironment());
            log.Add(ConfigureProject());
            log.Add(BuildMarkerScene());
            log.Add(BuildFaceScene());
            log.Add(SetBuildList());
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ------------------------------------------------------------------ imports
        public static string ImportSettings()
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(MarkerTex);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;
            ti.isReadable = true;
            ti.maxTextureSize = 1024;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();

            foreach (var path in new[] { HatModel, GlassesModel, FaceMesh })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.SaveAndReimport();
            }

            var alpha = (TextureImporter)AssetImporter.GetAtPath(Root + "/Models/Accessories/RoundSpectacles/textures/round_spectacles_alpha_1k.png");
            if (alpha != null) { alpha.sRGBTexture = false; alpha.SaveAndReimport(); }
            return "imports ok";
        }

        // ------------------------------------------------------------------ reference image library
        public static string BuildLibrary()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerTex);
            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            while (lib.count > 0) lib.RemoveAt(0);
            lib.Add();
            lib.SetName(0, "MarkerIcon");
            lib.SetTexture(0, tex, true);
            lib.SetSpecifySize(0, true);
            lib.SetSize(0, new Vector2(MarkerWidth, MarkerWidth * tex.height / tex.width));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return $"library ok ({tex.width}x{tex.height})";
        }

        // ------------------------------------------------------------------ materials
        static Material Mat(string name, Color c, float metal = 0f, float smooth = 0.4f, Color? emission = null, bool transparent = false)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Strut(string name, Transform parent, Vector3 a, Vector3 b, float d, Material m)
        {
            var go = Prim(PrimitiveType.Cylinder, name, parent, (a + b) * 0.5f, new Vector3(d, (b - a).magnitude * 0.5f, d), m);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return go;
        }

        static Mesh OctagonPrism()
        {
            string path = Root + "/Models/LM_DescentStage.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "LM_DescentStage" };
            var v = new List<Vector3>(); var tri = new List<int>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            const int k = 8;
            for (int i = 0; i < k; i++)
            {
                float a0 = (i + 0.5f) * Mathf.PI * 2f / k, a1 = (i + 1.5f) * Mathf.PI * 2f / k;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.5f;
                var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.5f;
                var nn = ((p0 + p1) * 0.5f).normalized;
                int s = v.Count;
                v.AddRange(new[] { p0 + Vector3.down * 0.5f, p1 + Vector3.down * 0.5f, p1 + Vector3.up * 0.5f, p0 + Vector3.up * 0.5f });
                n.AddRange(new[] { nn, nn, nn, nn });
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            foreach (float y in new[] { 0.5f, -0.5f })
            {
                int c = v.Count; v.Add(new Vector3(0, y, 0)); n.Add(new Vector3(0, Mathf.Sign(y), 0)); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < k; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / k;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f)); n.Add(new Vector3(0, Mathf.Sign(y), 0));
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < k; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % k;
                    if (y > 0) tri.AddRange(new[] { c, b, a }); else tri.AddRange(new[] { c, a, b });
                }
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Texture2D BlobShadow()
        {
            string path = Root + "/Materials/BlobShadow.png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 63.5f;
                    float a = Mathf.Clamp01(1f - d); a = a * a * 0.75f;
                    t.SetPixel(x, y, new Color(0, 0, 0, a));
                }
                File.WriteAllBytes(path, t.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ lunar module prefab
        public static string BuildLunarPrefab()
        {
            var gold = Mat("LM_GoldFoil", new Color(0.83f, 0.62f, 0.22f), 0.85f, 0.62f);
            var foilDark = Mat("LM_FoilAmber", new Color(0.55f, 0.36f, 0.12f), 0.8f, 0.5f);
            var silver = Mat("LM_Aluminium", new Color(0.74f, 0.75f, 0.77f), 0.55f, 0.45f);
            var grey = Mat("LM_PanelGrey", new Color(0.36f, 0.38f, 0.41f), 0.3f, 0.35f);
            var black = Mat("LM_Window", new Color(0.03f, 0.04f, 0.06f), 0.2f, 0.9f);
            var nozzle = Mat("LM_Nozzle", new Color(0.18f, 0.18f, 0.19f), 0.6f, 0.3f);
            var white = Mat("LM_White", new Color(0.92f, 0.92f, 0.9f), 0f, 0.3f);

            var root = new GameObject("LunarModule");
            root.transform.position = new Vector3(0f, 0f, 1f);   // as in the manual (the tracked image overrides it)
            var display = root.AddComponent<LunarModuleDisplay>();

            // blob shadow on the marker
            var shadowMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/LM_BlobShadow.mat");
            if (shadowMat == null)
            {
                shadowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(shadowMat, Root + "/Materials/LM_BlobShadow.mat");
            }
            shadowMat.SetTexture("_BaseMap", BlobShadow());
            shadowMat.SetFloat("_Surface", 1f); shadowMat.SetOverrideTag("RenderType", "Transparent");
            shadowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); shadowMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            shadowMat.SetInt("_ZWrite", 0); shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); shadowMat.renderQueue = 3000;
            var shadow = Prim(PrimitiveType.Quad, "Contact Shadow", root.transform, new Vector3(0, 0.001f, 0), new Vector3(0.2f, 0.2f, 1f), shadowMat, new Vector3(90, 0, 0));
            shadow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // model built at real size (metres), then scaled so it stands ~16 cm tall on a 20 cm marker
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localScale = Vector3.one * 0.024f;

            var descent = new GameObject("Descent Stage").transform; descent.SetParent(model, false);
            var oct = new GameObject("Octagon Body", typeof(MeshFilter), typeof(MeshRenderer));
            oct.transform.SetParent(descent, false);
            oct.transform.localPosition = new Vector3(0, 2.15f, 0); oct.transform.localScale = new Vector3(4.2f, 1.65f, 4.2f);
            oct.GetComponent<MeshFilter>().sharedMesh = OctagonPrism();
            oct.GetComponent<MeshRenderer>().sharedMaterial = gold;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var q = Quaternion.Euler(0, a, 0);
                Prim(PrimitiveType.Cube, "Foil Panel " + i, descent, q * new Vector3(0, 2.15f, 2.02f), new Vector3(2.0f, 1.5f, 0.1f), foilDark, new Vector3(0, a, 0));
            }
            Prim(PrimitiveType.Cylinder, "Descent Engine Bell", descent, new Vector3(0, 1.05f, 0), new Vector3(1.35f, 0.38f, 1.35f), nozzle);

            var legs = new GameObject("Landing Gear").transform; legs.SetParent(model, false);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, 45f + i * 90f, 0);
                Vector3 top = q * new Vector3(0, 2.6f, 2.1f), knee = q * new Vector3(0, 1.0f, 3.9f), foot = q * new Vector3(0, 0.12f, 4.25f);
                Strut("Primary Strut " + i, legs, top, foot, 0.22f, gold);
                Strut("Secondary Strut " + i, legs, q * new Vector3(0, 1.45f, 2.05f), knee, 0.14f, silver);
                Prim(PrimitiveType.Cylinder, "Footpad " + i, legs, foot + Vector3.down * 0.06f, new Vector3(0.95f, 0.07f, 0.95f), silver);
            }

            var ascent = new GameObject("Ascent Stage").transform; ascent.SetParent(model, false);
            Prim(PrimitiveType.Cube, "Crew Cabin", ascent, new Vector3(0, 4.15f, 0.25f), new Vector3(3.0f, 2.1f, 2.3f), silver);
            Prim(PrimitiveType.Cube, "Aft Equipment Bay", ascent, new Vector3(0, 4.0f, -1.35f), new Vector3(2.6f, 1.6f, 1.1f), grey);
            Prim(PrimitiveType.Cube, "Front Face", ascent, new Vector3(0, 4.2f, 1.45f), new Vector3(2.2f, 1.7f, 0.5f), silver, new Vector3(-12f, 0, 0));
            Prim(PrimitiveType.Cube, "Window L", ascent, new Vector3(-0.55f, 4.65f, 1.72f), new Vector3(0.55f, 0.45f, 0.05f), black, new Vector3(-12f, 0, 0));
            Prim(PrimitiveType.Cube, "Window R", ascent, new Vector3(0.55f, 4.65f, 1.72f), new Vector3(0.55f, 0.45f, 0.05f), black, new Vector3(-12f, 0, 0));
            Prim(PrimitiveType.Cube, "Forward Hatch", ascent, new Vector3(0, 3.7f, 1.62f), new Vector3(0.8f, 0.8f, 0.06f), grey, new Vector3(-12f, 0, 0));
            Prim(PrimitiveType.Cylinder, "Docking Tunnel", ascent, new Vector3(0, 5.35f, 0.2f), new Vector3(0.95f, 0.22f, 0.95f), grey);
            Prim(PrimitiveType.Cylinder, "Ascent Engine Cover", ascent, new Vector3(0, 3.0f, 0f), new Vector3(1.6f, 0.12f, 1.6f), foilDark);
            Prim(PrimitiveType.Cube, "Platform (Porch)", ascent, new Vector3(0, 3.05f, 2.35f), new Vector3(0.9f, 0.06f, 0.6f), gold);
            for (int r = 0; r < 6; r++)
                Prim(PrimitiveType.Cube, "Ladder Rung " + r, ascent, new Vector3(0, 2.75f - r * 0.42f, 2.55f + r * 0.27f), new Vector3(0.6f, 0.05f, 0.05f), silver);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, 45f + i * 90f, 0);
                var c = q * new Vector3(0, 4.5f, 2.05f);
                Prim(PrimitiveType.Cube, "RCS Quad " + i, ascent, c, new Vector3(0.35f, 0.35f, 0.35f), grey, new Vector3(0, 45f + i * 90f, 0));
                Prim(PrimitiveType.Cylinder, "RCS Thruster Up " + i, ascent, c + Vector3.up * 0.3f, new Vector3(0.14f, 0.12f, 0.14f), nozzle);
                Prim(PrimitiveType.Cylinder, "RCS Thruster Down " + i, ascent, c + Vector3.down * 0.3f, new Vector3(0.14f, 0.12f, 0.14f), nozzle);
            }
            Strut("S-Band Boom", ascent, new Vector3(1.1f, 5.0f, -0.6f), new Vector3(1.6f, 5.9f, -0.9f), 0.07f, silver);
            Prim(PrimitiveType.Sphere, "S-Band Dish", ascent, new Vector3(1.65f, 6.0f, -0.92f), new Vector3(0.95f, 0.18f, 0.95f), white, new Vector3(-35f, 0, 20f));
            Strut("VHF Antenna L", ascent, new Vector3(-1.2f, 5.1f, -0.9f), new Vector3(-1.6f, 6.1f, -1.2f), 0.04f, silver);
            Strut("VHF Antenna R", ascent, new Vector3(1.2f, 5.1f, 0.9f), new Vector3(1.5f, 5.9f, 1.3f), 0.04f, silver);

            // info card (world-space UI) floating above the module
            var card = WorldCard(root.transform);
            display.model = model;
            display.infoCard = card.transform;

            // spatial (3D) audio
            var audio = root.AddComponent<AudioSource>();
            audio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Apollo_Quindar.wav");
            audio.playOnAwake = false;
            audio.loop = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 0.25f;
            audio.maxDistance = 4f;
            audio.dopplerLevel = 0f;
            audio.volume = 0.8f;
            display.radio = audio;

            Directory.CreateDirectory(Root + "/Prefabs");
            PrefabUtility.SaveAsPrefabAsset(root, LunarPrefab);
            Object.DestroyImmediate(root);
            return "lunar prefab ok";
        }

        static TMP_Text Label(Transform parent, string name, string text, float size, Color color, FontStyles style, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            return t;
        }

        static Image Panel(Transform parent, string name, Color c, Vector2 anchorMin, Vector2 anchorMax, Vector2 offMin, Vector2 offMax, bool rounded = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            var img = go.AddComponent<Image>();
            img.color = c;
            if (rounded)
            {
                img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 0.35f;
            }
            img.raycastTarget = false;
            return img;
        }

        static GameObject WorldCard(Transform parent)
        {
            var go = new GameObject("Info Card", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.185f, 0f);
            go.transform.localScale = Vector3.one * 0.00032f;
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(560, 250);
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4;
            var bg = Panel(go.transform, "Card", Ink, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Label(bg.transform, "Kicker", "APOLLO 11  ·  LUNAR MODULE", 22, Muted, FontStyles.Bold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -62), new Vector2(-24, -24));
            Label(bg.transform, "Title", "Eagle", 64, Paper, FontStyles.Bold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -140), new Vector2(-24, -60));
            Label(bg.transform, "Line 1", "Landed 20 July 1969  ·  Sea of Tranquility", 22, Muted, FontStyles.Normal, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -184), new Vector2(-24, -150));
            Label(bg.transform, "Line 2", "Crew: Neil Armstrong, Buzz Aldrin", 22, Muted, FontStyles.Normal, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -222), new Vector2(-24, -188));
            return go;
        }

        // ------------------------------------------------------------------ XR Simulation environment (desk with the printed marker)
        public static string BuildEnvironment()
        {
            var floorM = Mat("Env_Floor", new Color(0.32f, 0.27f, 0.22f), 0f, 0.35f);
            var wallM = Mat("Env_Wall", new Color(0.82f, 0.81f, 0.78f), 0f, 0.1f);
            var deskM = Mat("Env_DeskTop", new Color(0.18f, 0.20f, 0.23f), 0.1f, 0.55f);
            var legM = Mat("Env_DeskLeg", new Color(0.12f, 0.12f, 0.13f), 0.7f, 0.4f);
            var paperM = Mat("Env_Paper", new Color(0.97f, 0.97f, 0.96f), 0f, 0.2f);
            var mugM = Mat("Env_Mug", new Color(0.12f, 0.33f, 0.55f), 0f, 0.6f);
            var bookM = Mat("Env_Book", new Color(0.55f, 0.16f, 0.13f), 0f, 0.3f);
            var lampM = Mat("Env_LampShade", new Color(0.95f, 0.9f, 0.8f), 0f, 0.3f, new Color(1.2f, 1.05f, 0.8f));

            var root = new GameObject("Lab12 Study Desk Environment");
            root.AddComponent(Type.GetType("UnityEngine.XR.Simulation.SimulationEnvironment, Unity.XR.Simulation"));
            var t = root.transform;
            Prim(PrimitiveType.Cube, "Floor", t, new Vector3(0, -0.05f, 0), new Vector3(6, 0.1f, 6), floorM);
            Prim(PrimitiveType.Cube, "Back Wall", t, new Vector3(0, 1.4f, 1.2f), new Vector3(6, 2.8f, 0.1f), wallM);
            Prim(PrimitiveType.Cube, "Side Wall", t, new Vector3(-2.2f, 1.4f, 0), new Vector3(0.1f, 2.8f, 6), wallM);
            Prim(PrimitiveType.Cube, "Desk Top", t, new Vector3(0, 0.74f, 0.55f), new Vector3(1.4f, 0.04f, 0.75f), deskM);
            foreach (var x in new[] { -0.65f, 0.65f })
            foreach (var z in new[] { 0.22f, 0.88f })
                Prim(PrimitiveType.Cube, "Desk Leg", t, new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f), legM);

            // the printed marker: white A4-style border + the tracked image itself
            Prim(PrimitiveType.Cube, "Print Border", t, new Vector3(0, 0.7615f, 0.48f), new Vector3(0.23f, 0.002f, 0.23f), paperM);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerTex);
            var marker = new GameObject("MarkerIcon (Simulated Tracked Image)");
            marker.transform.SetParent(t, false);
            marker.transform.localPosition = new Vector3(0, 0.7630f, 0.48f);
            var sti = marker.AddComponent<SimulatedTrackedImage>();
            var so = new SerializedObject(sti);
            so.FindProperty("m_Image").objectReferenceValue = tex;
            so.FindProperty("m_ImagePhysicalSizeMeters").vector2Value = new Vector2(MarkerWidth, MarkerWidth * tex.height / tex.width);
            so.ApplyModifiedPropertiesWithoutUndo();

            Prim(PrimitiveType.Cylinder, "Mug", t, new Vector3(0.42f, 0.81f, 0.62f), new Vector3(0.08f, 0.05f, 0.08f), mugM);
            Prim(PrimitiveType.Cube, "Notebook", t, new Vector3(-0.38f, 0.775f, 0.6f), new Vector3(0.21f, 0.03f, 0.28f), bookM, new Vector3(0, 12, 0));
            Prim(PrimitiveType.Cylinder, "Lamp Base", t, new Vector3(-0.55f, 0.77f, 0.82f), new Vector3(0.14f, 0.01f, 0.14f), legM);
            Strut("Lamp Arm", t, new Vector3(-0.55f, 0.77f, 0.82f), new Vector3(-0.45f, 1.15f, 0.78f), 0.02f, legM);
            Prim(PrimitiveType.Sphere, "Lamp Shade", t, new Vector3(-0.42f, 1.15f, 0.76f), new Vector3(0.14f, 0.09f, 0.14f), lampM);

            var lamp = new GameObject("Desk Lamp Light").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(-0.38f, 1.1f, 0.7f);
            lamp.type = LightType.Point; lamp.range = 2.5f; lamp.intensity = 1.4f; lamp.color = new Color(1f, 0.9f, 0.75f);

            // camera starts standing in front of the desk, looking down at the print
            var envSo = new SerializedObject(root.GetComponent("SimulationEnvironment"));
            var start = new Pose(new Vector3(0f, 1.10f, 0.02f), Quaternion.LookRotation(new Vector3(0f, 0.80f, 0.48f) - new Vector3(0f, 1.10f, 0.02f)));
            SetPose(envSo.FindProperty("m_CameraStartingPose"), start);
            SetPose(envSo.FindProperty("m_DefaultViewPose"), start);
            envSo.FindProperty("m_DefaultViewPivot").vector3Value = new Vector3(0, 0.76f, 0.48f);
            var bounds = envSo.FindProperty("m_CameraMovementBounds");
            bounds.boundsValue = new Bounds(new Vector3(0, 1.3f, 0), new Vector3(4f, 2.4f, 4f));
            envSo.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Root + "/Simulation");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, EnvPrefab);
            Object.DestroyImmediate(root);

            // point XR Simulation at this environment
            var guids = AssetDatabase.FindAssets("t:XRSimulationPreferences");
            string prefs = guids.Length > 0 ? AssetDatabase.GUIDToAssetPath(guids[0]) : "(none)";
            if (guids.Length > 0)
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(prefs);
                var pso = new SerializedObject(asset);
                pso.FindProperty("m_EnvironmentPrefab").objectReferenceValue = prefab;
                pso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            return "environment ok, prefs=" + prefs;
        }

        static void SetPose(SerializedProperty p, Pose pose)
        {
            p.FindPropertyRelative("position").vector3Value = pose.position;
            p.FindPropertyRelative("rotation").quaternionValue = pose.rotation;
        }

        // ------------------------------------------------------------------ project configuration (manual part 2 + 4)
        public static string ConfigureProject()
        {
            var log = new List<string>();
            // XR Plug-in Management: ARCore on Android, XR Simulation on PC (for testing in the Editor)
            var android = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            var pc = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            log.Add("android loaders before: " + string.Join(",", android.Manager.activeLoaders.Select(l => l.GetType().Name)));
            log.Add("pc loaders before: " + string.Join(",", pc.Manager.activeLoaders.Select(l => l.GetType().Name)));
            XRPackageMetadataStore.RemoveLoader(android.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);
            XRPackageMetadataStore.AssignLoader(android.Manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android);
            XRPackageMetadataStore.RemoveLoader(pc.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Standalone);
            XRPackageMetadataStore.AssignLoader(pc.Manager, "UnityEngine.XR.Simulation.SimulationLoader", BuildTargetGroup.Standalone);
            android.InitManagerOnStart = true; pc.InitManagerOnStart = true;
            log.Add("android loaders: " + string.Join(",", android.Manager.activeLoaders.Select(l => l.GetType().Name)));
            log.Add("pc loaders: " + string.Join(",", pc.Manager.activeLoaders.Select(l => l.GetType().Name)));

            // Player settings for an AR Required Android app
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.companyName = "NUST SEECS";
            PlayerSettings.productName = "Lab12 AR Sohaib";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.nustseecs.lab12arsohaib");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.nustseecs.lab12arsohaib");
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            // URP: the camera image is drawn by the AR Background Renderer Feature
            var assets = new HashSet<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset d) assets.Add(d);
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q) assets.Add(q);
            foreach (var a in assets)
            {
                var aso = new SerializedObject(a);
                var list = aso.FindProperty("m_RendererDataList");
                for (int i = 0; i < list.arraySize; i++)
                {
                    var data = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                    if (data == null || data.rendererFeatures.Any(f => f is ARBackgroundRendererFeature)) continue;
                    var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                    feature.name = "ARBackgroundRendererFeature";
                    AssetDatabase.AddObjectToAsset(feature, data);
                    data.rendererFeatures.Add(feature);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                    var dso = new SerializedObject(data);
                    var map = dso.FindProperty("m_RendererFeatureMap");
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    dso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(data);
                    log.Add("AR background feature added to " + data.name);
                }
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ------------------------------------------------------------------ shared screen UI
        static (Canvas canvas, TMP_Text status, TMP_Text detail, Image dot, RectTransform buttons) ScreenUI(string title, string subtitle)
        {
            var cgo = new GameObject("Screen UI", typeof(RectTransform));
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();

            var top = Panel(cgo.transform, "Top Bar", Ink, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -230), new Vector2(-36, -60));
            Label(top.transform, "Kicker", subtitle, 30, Muted, FontStyles.Bold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -78), new Vector2(-32, -30));
            Label(top.transform, "Title", title, 54, Paper, FontStyles.Bold, new Vector2(0, 0), new Vector2(1, 1), new Vector2(42, 22), new Vector2(-32, -76));
            Label(top.transform, "Student", "SOHAIB · 465597", 30, Paper, FontStyles.Bold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(64, -78), new Vector2(-36, -30), TextAlignmentOptions.Right);

            var chip = Panel(cgo.transform, "Status Chip", Ink, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -380), new Vector2(-36, -256));
            var dot = Panel(chip.transform, "Dot", Amber, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, -14), new Vector2(68, 14));
            dot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"); dot.type = Image.Type.Simple;
            var status = Label(chip.transform, "Status", "Starting AR", 40, Paper, FontStyles.Bold, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(96, -4), new Vector2(-32, -10));
            var detail = Label(chip.transform, "Detail", "", 30, Muted, FontStyles.Normal, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(96, 12), new Vector2(-32, 6));

            var bar = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(cgo.transform, false);
            bar.anchorMin = new Vector2(0, 0); bar.anchorMax = new Vector2(1, 0); bar.offsetMin = new Vector2(36, 70); bar.offsetMax = new Vector2(-36, 200);
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24; h.childForceExpandWidth = true; h.childForceExpandHeight = true; h.childControlWidth = true; h.childControlHeight = true;

            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));
            return (canvas, status, detail, dot, bar);
        }

        static Button ScreenButton(RectTransform bar, string text, bool primary, UnityAction action)
        {
            var go = new GameObject(text + " Button", typeof(RectTransform));
            go.transform.SetParent(bar, false);
            var img = go.AddComponent<Image>();
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.35f;
            img.color = primary ? Amber : Ink;
            var b = go.AddComponent<Button>();
            var cb = b.colors; cb.highlightedColor = new Color(1, 1, 1, 0.92f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            Label(go.transform, "Label", text, 36, primary ? new Color(0.08f, 0.08f, 0.1f) : Paper, FontStyles.Bold, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
            UnityEventTools.AddPersistentListener(b.onClick, action);
            return b;
        }

        static GameObject Menu(string path)
        {
            Selection.activeGameObject = null;
            EditorApplication.ExecuteMenuItem(path);
            return Selection.activeGameObject;
        }

        // ------------------------------------------------------------------ Part 1: marker scene
        public static string BuildMarkerScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(GameObject.Find("Main Camera"));       // the AR camera replaces it
            var light = GameObject.Find("Directional Light");
            light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            var session = Menu("GameObject/XR/AR Session");
            var origin = Menu("GameObject/XR/XR Origin (Mobile AR)");
            origin.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            session.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var cam = origin.GetComponentInChildren<Camera>();
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();

            var tim = origin.AddComponent<ARTrackedImageManager>();
            var timSo = new SerializedObject(tim);
            timSo.FindProperty("m_SerializedLibrary").objectReferenceValue = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibraryPath);
            timSo.ApplyModifiedPropertiesWithoutUndo();
            tim.requestedMaxNumberOfMovingImages = 1;
            tim.trackedImagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LunarPrefab);

            // the model is spawned by the tracked image manager, so the scene copy stays disabled (manual 1-k)
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LunarPrefab));
            placed.SetActive(false);

            var ui = ScreenUI("Marker AR", "LAB 12 · IMAGE TRACKING");
            var controls = ui.canvas.gameObject.AddComponent<ARScreenControls>();
            controls.otherScene = "AR Scene";
            ScreenButton(ui.buttons, "Info", false, controls.ToggleModelInfo);
            ScreenButton(ui.buttons, "Sound", false, controls.ToggleSound);
            ScreenButton(ui.buttons, "Face Filter", true, controls.OpenOtherScene);
            var status = ui.canvas.gameObject.AddComponent<ARMarkerStatus>();
            status.imageManager = tim; status.statusText = ui.status; status.detailText = ui.detail; status.statusDot = ui.dot;

            EditorSceneManager.SaveScene(scene, MarkerScene);
            return "marker scene ok";
        }

        // ------------------------------------------------------------------ Part 3: face filter
        public static string BuildFaceScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Object.DestroyImmediate(GameObject.Find("Main Camera"));       // manual 3-b
            var session = Menu("GameObject/XR/AR Session");
            var origin = Menu("GameObject/XR/XR Origin (Mobile AR)");
            origin.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            session.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var cam = origin.GetComponentInChildren<Camera>();
            cam.tag = "MainCamera";
            cam.GetComponent<ARCameraManager>().requestedFacingDirection = CameraFacingDirection.User;   // manual 3-j

            var face = Menu("GameObject/XR/AR Default Face");
            face.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            face.name = "AR Default Face";
            var faceMat = Mat("Face_Mask", new Color(0.55f, 0.85f, 1f, 0.16f), 0f, 0.8f, null, true);
            face.GetComponent<MeshRenderer>().sharedMaterial = faceMat;                                 // manual 3-f
            face.AddComponent<FaceAccessories>();

            var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(face, FacePrefab, InteractionMode.AutomatedAction);   // manual 3-g
            EditPrefab();                                                                                              // manual 3-k..q
            var fm = origin.AddComponent<ARFaceManager>();                                                             // manual 3-h
            fm.facePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FacePrefab);
            fm.requestedMaximumFaceCount = 1;
            Object.DestroyImmediate(face);                                                                             // manual 3-i

            var ui = ScreenUI("Face Filter", "LAB 12 · FACE TRACKING");
            var controls = ui.canvas.gameObject.AddComponent<ARScreenControls>();
            controls.otherScene = "Lab12_MarkerAR";
            ScreenButton(ui.buttons, "Hat", false, controls.ToggleHat);
            ScreenButton(ui.buttons, "Glasses", false, controls.ToggleGlasses);
            ScreenButton(ui.buttons, "Marker AR", true, controls.OpenOtherScene);
            var status = ui.canvas.gameObject.AddComponent<FaceFilterStatus>();
            status.faceManager = fm; status.statusText = ui.status; status.detailText = ui.detail; status.statusDot = ui.dot;

            EditorSceneManager.SaveScene(scene, FaceScene);
            return "face scene ok";
        }

        public static Vector3 HatPos = new Vector3(0f, 0.092f, 0.020f);
        public static Vector3 HatEuler = new Vector3(-7f, 0f, 0f);
        public static float HatScale = 0.9f;
        public static Vector3 GlassesPos = new Vector3(0f, 0.022f, -0.071f);
        public static Vector3 GlassesEuler = new Vector3(4f, 180f, 0f);
        public static float GlassesScale = 1.0f;

        public static string EditPrefab(bool referenceVisible = false)
        {
            var root = PrefabUtility.LoadPrefabContents(FacePrefab);
            foreach (Transform c in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);

            var reference = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FaceMesh), root.transform);
            reference.name = "Face Reference Mesh";
            var refMat = Mat("Face_Reference", new Color(0.78f, 0.80f, 0.84f), 0f, 0.35f);
            foreach (var r in reference.GetComponentsInChildren<Renderer>()) r.sharedMaterial = refMat;

            var hat = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HatModel), root.transform);
            hat.name = "Hat";
            hat.transform.localPosition = HatPos; hat.transform.localRotation = Quaternion.Euler(HatEuler) * hat.transform.localRotation; hat.transform.localScale *= HatScale;

            var hatMat = Mat("Hat_Fabric", Color.white, 0f, 0.25f);
            hatMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Models/Accessories/FishermansHat/textures/fishermans_hat_diff_1k.jpg"));
            foreach (var r in hat.GetComponentsInChildren<Renderer>()) r.sharedMaterial = hatMat;

            var glasses = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GlassesModel), root.transform);
            glasses.name = "Glasses";
            glasses.transform.localPosition = GlassesPos; glasses.transform.localRotation = Quaternion.Euler(GlassesEuler) * glasses.transform.localRotation; glasses.transform.localScale *= GlassesScale;

            var acc = root.GetComponent<FaceAccessories>();
            acc.hat = hat; acc.glasses = glasses;
            reference.SetActive(referenceVisible);                 // manual 3-p: disabled once the accessories are placed
            PrefabUtility.SaveAsPrefabAsset(root, FacePrefab);
            PrefabUtility.UnloadPrefabContents(root);
            return "face prefab ok";
        }


        public const string FacePreviewScene = "Assets/Lab09Tools/Lab12_FacePreview.unity";
        public static string BuildFacePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Preview Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.11f, 0.12f, 0.14f);
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.01f;
            camGo.transform.position = new Vector3(0f, 0.065f, -0.86f);
            var key = new GameObject("Key Light").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.25f;
            key.transform.rotation = Quaternion.Euler(28f, 25f, 0f);
            var fill = new GameObject("Fill Light").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f; fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(10f, -140f, 0f);
            var face = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FacePrefab));
            face.name = "Face Preview";
            face.transform.rotation = Quaternion.identity;
            face.transform.Find("Face Reference Mesh").gameObject.SetActive(true);
            var ui = ScreenUI("Face Filter", "LAB 12 \u00B7 FACE FILTER PREFAB");
            ui.status.text = "AR Default Face prefab";
            ui.detail.text = "Face reference mesh shown for placement (editor)";
            ui.dot.color = new Color(0.36f, 0.85f, 0.56f);
            Object.DestroyImmediate(ui.buttons.gameObject);
            EditorSceneManager.SaveScene(scene, FacePreviewScene);
            return "face preview scene ok";
        }

        // ------------------------------------------------------------------ build list (manual 1-b, 4)
        public static string SetBuildList()
        {
            var keep = EditorBuildSettings.scenes.Where(s => s.path != MarkerScene && s.path != FaceScene)
                .Select(s => new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MarkerScene, true), new EditorBuildSettingsScene(FaceScene, true) }
                .Concat(keep).ToArray();
            return "build list: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path) + (s.enabled ? "*" : "")));
        }
    }
}
