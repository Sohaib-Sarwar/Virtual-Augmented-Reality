using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lab09.EditorTools;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using Object = UnityEngine.Object;

namespace Lab11.EditorTools
{
    /// <summary>Builds the Lab 11 gaze gallery into a copy of the Lab 06 VR scene.</summary>
    public static class Lab11Builder
    {
        public const string Root = "Assets/Lab11";
        public const string ScenePath = Root + "/Scenes/Lab11_GazeScene.unity";
        const string SourceScene = "Assets/Lab06/Scenes/Lab6_UIScene.unity";
        const string MatDir = Root + "/Materials";
        const string GazePrefab = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/Interactors/Gaze Interactor.prefab";

        // name, shape, distance (m), bearing (deg), size, rest colour, gaze colour
        struct Item { public string n, shape; public float d, a, s; public string rest, gaze; }
        static readonly Item[] Items =
        {
            new Item { n = "Orb",      shape = "Sphere",   d = 1.6f,  a = -24f, s = 0.34f, rest = "D9D4C7", gaze = "FFB547" },
            new Item { n = "Block",    shape = "Cube",     d = 2.6f,  a = 20f,  s = 0.38f, rest = "8FA39A", gaze = "FFB547" },
            new Item { n = "Capsule",  shape = "Capsule",  d = 3.8f,  a = -9f,  s = 0.42f, rest = "B5715A", gaze = "FFB547" },
            new Item { n = "Pillar",   shape = "Cylinder", d = 5.4f,  a = 36f,  s = 0.5f,  rest = "5E7391", gaze = "FFB547" },
            new Item { n = "Prism",    shape = "Prism",    d = 7.4f,  a = -17f, s = 0.75f, rest = "C9B27C", gaze = "FFB547" },
            new Item { n = "Monolith", shape = "Monolith", d = 9.6f,  a = 3f,   s = 1.0f,  rest = "3A3F47", gaze = "FFB547" },
        };

        public static string Build()
        {
            foreach (var f in new[] { "Scenes", "Scripts", "Materials", "Meshes" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.CreateFolder(Root, f);
            if (!File.Exists(ScenePath)) AssetDatabase.CopyAsset(SourceScene, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var r in scene.GetRootGameObjects()) if (r.name == "Lab06_UI" || r.name.StartsWith("Lab04_PhysicsZone") || r.name == "Lab05_Showcase" || r.name == "Lab05_Anchors") r.SetActive(false);
            var old = Lab09Builder.FindInScene("Lab11_GazeGallery"); if (old) Object.DestroyImmediate(old);

            var origin = Lab09Builder.FindInScene("XR Origin (VR)").transform;
            foreach (var mb in origin.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (mb.GetType().Name == "LocomotionHUD") mb.enabled = false;
                if (mb.GetType().Name == "LabIdentity")
                {
                    var so = new SerializedObject(mb);
                    var p = so.FindProperty("labTitle"); if (p != null) p.stringValue = "Lab 11 — Gaze Interaction";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var gallery = new GameObject("Lab11_GazeGallery");
            Vector3 fwd = Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized;
            var basePos = origin.position;
            var plinthMat = Mat("Plinth Graphite", "24272D", 0.2f, 0.45f);
            var trimMat = Mat("Plinth Trim Brass", "B8924A", 1f, 0.7f);
            var labelMat = Mat("Label Ink", "EDE6D6", 0f, 0.3f);

            foreach (var it in Items)
            {
                var dir = Quaternion.Euler(0, it.a, 0) * fwd;
                var p = basePos + dir * it.d;
                float floor = FloorAt(p);
                var station = new GameObject(it.n + " Station");
                station.transform.SetParent(gallery.transform);
                station.transform.position = new Vector3(p.x, floor, p.z);
                station.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);

                float plinthH = it.shape == "Monolith" ? 0.12f : 0.85f;
                var plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                plinth.name = "Plinth"; plinth.transform.SetParent(station.transform, false);
                plinth.transform.localScale = new Vector3(0.5f, plinthH / 2f, 0.5f);
                plinth.transform.localPosition = new Vector3(0, plinthH / 2f, 0);
                plinth.GetComponent<Renderer>().sharedMaterial = plinthMat;
                Object.DestroyImmediate(plinth.GetComponent<Collider>());
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "Trim"; ring.transform.SetParent(station.transform, false);
                ring.transform.localScale = new Vector3(0.53f, 0.012f, 0.53f);
                ring.transform.localPosition = new Vector3(0, plinthH, 0);
                ring.GetComponent<Renderer>().sharedMaterial = trimMat;
                Object.DestroyImmediate(ring.GetComponent<Collider>());

                var rest = Mat(it.n + " Rest", it.rest, it.shape == "Pillar" || it.shape == "Prism" ? 0.6f : 0.1f, 0.55f);
                var gaze = Mat(it.n + " Gaze", it.gaze, 0.1f, 0.7f, emission: "FF9F1C", strength: 1.6f);

                GameObject obj;
                switch (it.shape)
                {
                    case "Prism":
                        obj = new GameObject(it.n, typeof(MeshFilter), typeof(MeshRenderer));
                        obj.GetComponent<MeshFilter>().sharedMesh = PrismMesh();
                        var mc = obj.AddComponent<MeshCollider>();
                        mc.sharedMesh = obj.GetComponent<MeshFilter>().sharedMesh;
                        mc.convex = true;                              // 1e: mesh colliders must be convex
                        break;
                    case "Monolith":
                        obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        break;
                    default:
                        obj = GameObject.CreatePrimitive((PrimitiveType)System.Enum.Parse(typeof(PrimitiveType), it.shape));
                        break;
                }
                obj.name = it.n;
                obj.transform.SetParent(station.transform, false);
                var scale = it.shape == "Monolith" ? new Vector3(0.9f, 2.4f, 0.25f) : Vector3.one * it.s;
                obj.transform.localScale = scale;
                float h = it.shape == "Capsule" || it.shape == "Cylinder" ? scale.y : it.shape == "Monolith" ? scale.y / 2f : it.shape == "Prism" ? scale.y * 0.5f : scale.y / 2f;
                obj.transform.localPosition = new Vector3(0, plinthH + h + 0.01f, 0);
                if (it.shape == "Cube") obj.transform.localRotation = Quaternion.Euler(0, 35, 0);
                var mr = obj.GetComponent<MeshRenderer>();
                mr.sharedMaterial = rest;

                // 1e: XR Simple Interactable with gaze interaction allowed
                var si = obj.AddComponent<XRSimpleInteractable>();
                si.allowGazeInteraction = true;
                si.allowGazeSelect = false;
                // 1f: Hover Entered -> gaze material, Hover Exited -> original material
                Lab09Builder.Events.Obj(si, "m_HoverEntered", mr, "set_material", gaze);
                Lab09Builder.Events.Obj(si, "m_HoverExited", mr, "set_material", rest);

                // Distance label on the plinth face
                var lbl = new GameObject("Label", typeof(TextMeshPro));
                lbl.transform.SetParent(station.transform, false);
                lbl.transform.localPosition = new Vector3(0, Mathf.Max(0.06f, plinthH * 0.55f), 0.262f);
                lbl.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var tmp = lbl.GetComponent<TextMeshPro>();
                tmp.text = $"<b>{it.n.ToUpperInvariant()}</b>\n<size=70%>{it.d:0.0} m</size>";
                tmp.fontSize = it.shape == "Monolith" ? 0.9f : 0.7f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Hex("EDE6D6");
                tmp.characterSpacing = 6;
                tmp.rectTransform.sizeDelta = new Vector2(0.6f, 0.3f);
                if (it.shape == "Monolith") { lbl.transform.localPosition = new Vector3(0, 0.18f, 0.6f); tmp.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f); }
            }

            var cam = origin.GetComponentsInChildren<Camera>(true).First();
            var offset = origin.Find("Camera Offset");

            // 1b-1d: Gaze Interactor as a child of Camera Offset (GameObject > XR > Gaze Interactor)
            var oldGaze = offset.Find("Gaze Interactor"); if (oldGaze) Object.DestroyImmediate(oldGaze.gameObject);
            Selection.activeGameObject = offset.gameObject;
            EditorApplication.ExecuteMenuItem("GameObject/XR/Gaze Interactor");
            var gazeGo = Selection.activeGameObject;
            if (gazeGo == null || gazeGo.GetComponent<XRGazeInteractor>() == null) return "menu failed";
            gazeGo.transform.SetParent(offset, false);
            gazeGo.name = "Gaze Interactor";
            // XRI 3 has no XR Controller component: the gaze pose comes from a Tracked Pose Driver
            // bound to XRI Head / Eye Gaze Position + Rotation (eye gaze, falling back to the HMD).
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(GazePrefab).GetComponent<TrackedPoseDriver>();
            UnityEditorInternal.ComponentUtility.CopyComponent(src);
            UnityEditorInternal.ComponentUtility.PasteComponentAsNew(gazeGo);
            var gim = gazeGo.AddComponent<GazeInputManager>();                 // 1d
            gim.fallbackIfEyeTrackingUnavailable = true;

            // 1g: controllers off so the gaze interactor is the only interactor
            foreach (var side in new[] { "Left Controller", "Right Controller" })
            { var c = offset.Find(side); if (c) c.gameObject.SetActive(false); }

            BuildHud(cam.transform);

            Selection.activeGameObject = gazeGo;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            return "built; origin=" + origin.position + " fwd=" + fwd;
        }

        static void BuildHud(Transform cam)
        {
            var old = cam.Find("Gaze HUD"); if (old) Object.DestroyImmediate(old.gameObject);
            var hud = new GameObject("Gaze HUD");
            hud.transform.SetParent(cam, false);

            // Reticle: a thin ring at the gaze point direction (no collider, so it never blocks the gaze ray)
            var ret = new GameObject("Reticle", typeof(MeshFilter), typeof(MeshRenderer));
            ret.transform.SetParent(hud.transform, false);
            ret.transform.localPosition = new Vector3(0, 0, 1.2f);
            ret.GetComponent<MeshFilter>().sharedMesh = RingMesh();
            var rm = Unlit("Reticle Ink", "FFF4DC");
            ret.GetComponent<MeshRenderer>().sharedMaterial = rm;
            ret.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Read-out panel, low in the view
            var canvasGo = new GameObject("Gaze Readout", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(hud.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.sortingOrder = 50;
            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(520, 104);
            rt.localScale = Vector3.one * 0.0011f;
            rt.localPosition = new Vector3(0, -0.36f, 1.3f);
            rt.localRotation = Quaternion.Euler(12, 0, 0);

            var bg = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(canvasGo.transform, false);
            Stretch(bg.GetComponent<RectTransform>());
            var img = bg.GetComponent<Image>();
            img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.35f;
            img.color = new Color(0.07f, 0.08f, 0.095f, 0.86f);

            var cap = Txt(bg.transform, "Caption", "GAZE TARGET", 15, Hex("8C929C"), new Vector2(26, -14), TextAlignmentOptions.TopLeft);
            cap.characterSpacing = 18;
            var id = Txt(bg.transform, "Student", "SOHAIB  ·  465597", 15, Hex("EDE6D6"), new Vector2(-24, -14), TextAlignmentOptions.TopRight);
            id.characterSpacing = 18;
            var target = Txt(bg.transform, "Target", "—", 34, Hex("F4EEE2"), new Vector2(26, -36), TextAlignmentOptions.TopLeft);
            target.fontStyle = FontStyles.Bold; target.characterSpacing = 8;
            var detail = Txt(bg.transform, "Detail", "look at an object", 18, Hex("FFB547"), new Vector2(-24, -44), TextAlignmentOptions.TopRight);

            var ro = canvasGo.AddComponent<GazeReadout>();
            var so = new SerializedObject(ro);
            so.FindProperty("targetLabel").objectReferenceValue = target;
            so.FindProperty("detailLabel").objectReferenceValue = detail;
            so.FindProperty("head").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color c, Vector2 pos, TextAlignmentOptions al)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1);
            r.offsetMin = new Vector2(pos.x > 0 ? pos.x : 40, pos.y - 50); r.offsetMax = new Vector2(pos.x < 0 ? pos.x : -24, pos.y);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = c; t.alignment = al; t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        static float FloorAt(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 30f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
            var best = hits.Where(h => h.collider.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>() == null)
                           .OrderBy(h => h.distance).FirstOrDefault();
            return best.collider != null ? best.point.y : p.y;
        }

        static Mesh PrismMesh()
        {
            string path = Root + "/Meshes/Prism.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            m = new Mesh { name = "Prism" };
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 top = new Vector3(0, 0.62f, 0), bot = new Vector3(0, -0.62f, 0);
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 0.42f;
                var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 0.42f;
                int b = v.Count; v.AddRange(new[] { top, p1, p0 }); t.AddRange(new[] { b, b + 1, b + 2 });
                b = v.Count; v.AddRange(new[] { bot, p0, p1 }); t.AddRange(new[] { b, b + 1, b + 2 });
            }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Mesh RingMesh()
        {
            string path = Root + "/Meshes/Reticle Ring.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            m = new Mesh { name = "Reticle Ring" };
            var v = new List<Vector3>(); var t = new List<int>();
            int n = 48; float r0 = 0.0085f, r1 = 0.0115f;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                v.Add(new Vector3(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, 0));
                v.Add(new Vector3(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, 0));
                if (i < n) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
            }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material Unlit(string name, string hex)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Hex(hex));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Mat(string name, string hex, float metal, float smooth, string emission = null, float strength = 1f)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Hex(hex));
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", smooth);
            if (emission != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Hex(emission) * strength);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
    }
}
