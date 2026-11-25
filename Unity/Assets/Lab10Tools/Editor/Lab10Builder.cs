using System.IO;
using System.Linq;
using Lab06.EditorTools;
using Lab09.EditorTools;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using Object = UnityEngine.Object;

namespace Lab10.EditorTools
{
    /// <summary>
    /// Builds Lab 10 (physics and scoring) into a copy of the Lab 09 scene.
    /// The manual's positions are kept relative to the start point: the XR Origin is
    /// turned to (0, 180, 0) and the Throw Range sits 0.8 m behind it, exactly as the
    /// handout's (0, 0, -4.6) / (0, 0, -5.4) pair. Every child uses the handout's local values.
    /// </summary>
    public static class Lab10Builder
    {
        public const string Root = "Assets/Lab10";
        public const string ScenePath = Root + "/Scenes/Lab10_VRGame.unity";
        const string SourceScene = "Assets/Lab09/Scenes/Lab9_InteractionScene.unity";
        const string MatDir = Root + "/Materials";
        // The handout's (0, 0, -4.6) lies outside the Lab 05 terrace in this project, so the start
        // point is the free east lane of the terrace; everything else is relative to it.
        public static readonly Vector3 StartPoint = new Vector3(-4.5f, 7.9506f, -20.2f);
        const string KeyboardManagerPrefab = "Assets/Samples/XR Interaction Toolkit/3.3.2/Spatial Keyboard/Prefabs/XRI Global Keyboard Manager.prefab";

        // ------------------------------------------------------------- menu

        [MenuItem("Tools/Lab 10/1. Build Throw Range", priority = 1)]
        public static void Build()
        {
            foreach (var f in new[] { "Scenes", "Scripts", "Materials" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.CreateFolder(Root, f);

            if (!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(SourceScene, ScenePath))
            {
                Debug.LogError("[Lab 10] Could not duplicate " + SourceScene);
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var n in new[] { "Throw Range", "XRI Global Keyboard Manager" })
            {
                var old = Lab09Builder.FindInScene(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            EnsureTag("Target");
            BuildMaterials();

            // 1c: the user now starts facing away from the Lab 09 table.
            var origin = Lab09Builder.FindInScene("XR Origin (VR)").transform;
            origin.SetPositionAndRotation(StartPoint, Quaternion.Euler(0f, 180f, 0f));
            PrefabUtility.RecordPrefabInstancePropertyModifications(origin);

            // 1d: Throw Range 0.8 m behind the original start point, turned the same way.
            var range = new GameObject("Throw Range").transform;
            range.SetPositionAndRotation(origin.position + new Vector3(0f, 0f, -0.8f), Quaternion.Euler(0f, 180f, 0f));

            BuildRange(range);
            var ui = BuildScoreBoard(range);
            WireGame(range, ui);
            BuildKeyboard(origin, ui.nameInput);

            Selection.activeGameObject = range.gameObject;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Debug.Log("[Lab 10] Built " + ScenePath);
        }

        static void EnsureTag(string tag)
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var so = new SerializedObject(asset);
            var tags = so.FindProperty("tags");
            for (int i = 0; i < tags.arraySize; i++)
                if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ----------------------------------------------------------- materials

        static void BuildMaterials()
        {
            Mat("Instant Red", "C8202F", 0f, 0.55f);
            Mat("Kinematic Blue", "1F5FBF", 0f, 0.55f);
            Mat("Velocity Green", "2E9E5B", 0f, 0.55f);
            Mat("Box Yellow", "E8B323", 0f, 0.5f);
            Mat("Ball Orange", "F07F1F", 0f, 0.62f);
            Mat("Float Ball Blue", "7FD8F5", 0f, 0.8f, "4CC9F0", 1.6f);
            Mat("Target White", "F4F4F2", 0f, 0.35f);
            Mat("Target Red", "C8102E", 0f, 0.4f);
            Mat("Stand Steel", "2B2F36", 0.85f, 0.55f);
            Mat("Back Wall Slate", "5B6470", 0f, 0.25f, from: "M_Lab05_ConcreteDark", tiling: new Vector2(2f, 1.25f));
            Mat("Range Brass", "C8923A", 1f, 0.68f);
            Mat("Lamp Black", "1B1E23", 0.6f, 0.5f);
            Mat("Lamp Glow", "FFE2B0", 0f, 0.9f, "FFD08A", 3.5f);
            Mat("Range Deck", "8A8780", 0f, 0.25f);
            Mat("Lane Line", "E8B323", 0f, 0.4f);
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, string hex, float metal, float smooth, string emission = null, float strength = 1f, string from = null, Vector2? tiling = null)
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
            else if (source != null) { mat.shader = source.shader; mat.CopyPropertiesFromMaterial(source); }
            if (tiling.HasValue && mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", smooth);
            if (emission != null)
            {
                ColorUtility.TryParseHtmlString("#" + emission, out var e);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", e * strength);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material M(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
            return m != null ? m : Lab09Builder.M(name);
        }

        // ---------------------------------------------------------------- range

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler ?? Vector3.zero;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Rigidbody Body(GameObject go, float mass)
        {
            if (!go.TryGetComponent<Rigidbody>(out var rb)) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            return rb;
        }

        static void BuildRange(Transform r)
        {
            // A thin amber guide line down the lane (no collider).
            Object.DestroyImmediate(Prim(PrimitiveType.Cube, "Lane Line", r, new Vector3(0f, 0.004f, 2.2f), new Vector3(0.04f, 0.006f, 3.4f), M("Lane Line")).GetComponent<Collider>());

            // Handout table (Section 1d), local positions exactly as listed.
            Prim(PrimitiveType.Cube, "Throw Table", r, new Vector3(0f, 0.375f, 0f), new Vector3(1.4f, 0.75f, 0.6f), Lab09Builder.M("Table Walnut"));

            var instant = Prim(PrimitiveType.Cube, "Instant Cube", r, new Vector3(-0.5f, 0.8f, -0.12f), Vector3.one * 0.1f, M("Instant Red"));
            var kinematic = Prim(PrimitiveType.Cube, "Kinematic Cube", r, new Vector3(-0.3f, 0.8f, -0.12f), Vector3.one * 0.1f, M("Kinematic Blue"));
            var velocity = Prim(PrimitiveType.Cube, "Velocity Cube", r, new Vector3(-0.1f, 0.8f, -0.12f), Vector3.one * 0.1f, M("Velocity Green"));

            var stack = new GameObject("Box Stack").transform;
            stack.SetParent(r, false);
            stack.localPosition = new Vector3(-0.3f, 0.75f, 0.15f);
            var boxes = new[] { 0.05f, 0.15f, 0.25f }.Select((y, i) => Prim(PrimitiveType.Cube, "Box " + (i + 1), stack, new Vector3(0f, y, 0f), Vector3.one * 0.1f, M("Box Yellow"))).ToArray();

            var gameBall = Prim(PrimitiveType.Sphere, "Game Ball", r, new Vector3(0.35f, 0.81f, -0.1f), Vector3.one * 0.12f, M("Ball Orange"));
            var floatBall = Prim(PrimitiveType.Sphere, "Float Ball", r, new Vector3(0.45f, 1.25f, 0.15f), Vector3.one * 0.1f, M("Float Ball Blue"));

            var area = new GameObject("Target Area").transform;
            area.SetParent(r, false);
            area.localPosition = new Vector3(0f, 0f, 4f);
            var board = new GameObject("Target Board").transform;
            board.SetParent(area, false);
            board.localPosition = new Vector3(0f, 1.3f, 0f);
            var target = Prim(PrimitiveType.Cube, "Target", board, Vector3.zero, new Vector3(0.8f, 0.8f, 0.1f), M("Target White"));
            target.tag = "Target";
            foreach (var (n, s, m) in new[] { ("Ring", new Vector3(0.55f, 0.052f, 0.55f), "Target Red"), ("Inner", new Vector3(0.35f, 0.053f, 0.35f), "Target White"), ("Bullseye", new Vector3(0.15f, 0.054f, 0.15f), "Target Red") })
                Object.DestroyImmediate(Prim(PrimitiveType.Cylinder, n, board, Vector3.zero, s, M(m), new Vector3(90f, 0f, 0f)).GetComponent<Collider>());
            Prim(PrimitiveType.Cube, "Target Stand", area, new Vector3(0f, 0.45f, 0.1f), new Vector3(0.06f, 0.9f, 0.06f), M("Stand Steel"));
            Prim(PrimitiveType.Cube, "Back Wall", area, new Vector3(0f, 1.25f, 1.5f), new Vector3(4f, 2.5f, 0.2f), M("Back Wall Slate"));

            Dress(r, area);

            // 1e: Rigidbodies, mass 0.5 on cubes and 0.2 on boxes and balls, all interpolated.
            foreach (var c in new[] { instant, kinematic, velocity }) Body(c, 0.5f);
            foreach (var b in boxes) Body(b, 0.2f);
            Body(gameBall, 0.2f);
            Body(floatBall, 0.2f).useGravity = false;                       // 3f

            // Section 2: three movement types.
            Grab(instant, XRBaseInteractable.MovementType.Instantaneous);
            Grab(kinematic, XRBaseInteractable.MovementType.Kinematic);
            Grab(velocity, XRBaseInteractable.MovementType.VelocityTracking);

            Trail(gameBall, "F07F1F"); Trail(floatBall, "4CC9F0");

            // Section 3: throwing.
            var gb = Grab(gameBall, XRBaseInteractable.MovementType.VelocityTracking);
            gb.throwOnDetach = true; gb.throwVelocityScale = 2.5f;              // 3c
            var fb = Grab(floatBall, XRBaseInteractable.MovementType.VelocityTracking);
            fb.throwOnDetach = true; fb.throwVelocityScale = 2.5f;              // 3f
            fb.forceGravityOnDetach = true;                                     // 3h
        }


        /// <summary>Finishing touches that are not in the handout: trim, signage, distance marks and two lamps.</summary>
        static void Dress(Transform r, Transform area)
        {
            void NoCol(GameObject g) { var c = g.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c); }

            // Brass edge round the table top.
            var trim = new GameObject("Table Trim").transform; trim.SetParent(r, false);
            NoCol(Prim(PrimitiveType.Cube, "Trim Front", trim, new Vector3(0f, 0.74f, -0.302f), new Vector3(1.4f, 0.02f, 0.006f), M("Range Brass")));
            NoCol(Prim(PrimitiveType.Cube, "Trim Back", trim, new Vector3(0f, 0.74f, 0.302f), new Vector3(1.4f, 0.02f, 0.006f), M("Range Brass")));

            // Wall cap and sign.
            NoCol(Prim(PrimitiveType.Cube, "Wall Cap", area, new Vector3(0f, 2.51f, 1.5f), new Vector3(4.04f, 0.03f, 0.24f), M("Range Brass")));
            var sign = new GameObject("Range Sign", typeof(RectTransform));
            sign.transform.SetParent(area, false);
            sign.transform.localPosition = new Vector3(0f, 2.22f, 1.39f);
            sign.transform.localEulerAngles = Vector3.zero;
            var tmp = sign.AddComponent<TextMeshPro>();
            var font = Lab06Bootstrap.ResolveFont(); if (font != null) tmp.font = font;
            tmp.text = "TARGET RANGE"; tmp.fontSize = 1.6f; tmp.characterSpacing = 18f;
            tmp.alignment = TextAlignmentOptions.Center; tmp.color = Hex("E9E4DA");
            sign.GetComponent<RectTransform>().sizeDelta = new Vector2(3.6f, 0.4f);

            // Distance marks every metre down the lane (from the table front edge).
            var marks = new GameObject("Distance Marks").transform; marks.SetParent(r, false);
            for (int m = 1; m <= 4; m++)
            {
                float z = 0.3f + m;
                NoCol(Prim(PrimitiveType.Cube, "Mark " + m, marks, new Vector3(0f, 0.004f, z), new Vector3(0.5f, 0.006f, 0.03f), M("Lane Line")));
                var lab = new GameObject("Label " + m, typeof(RectTransform));
                lab.transform.SetParent(marks, false);
                lab.transform.localPosition = new Vector3(0.42f, 0.008f, z);
                lab.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
                var t = lab.AddComponent<TextMeshPro>();
                if (font != null) t.font = font;
                t.text = m + " m"; t.fontSize = 1.1f; t.color = Hex("E8B323"); t.alignment = TextAlignmentOptions.Left;
                lab.GetComponent<RectTransform>().sizeDelta = new Vector2(0.6f, 0.2f);
            }

            // Two slim lamps flanking the target.
            foreach (var x in new[] { -1.55f, 1.55f })
            {
                var lamp = new GameObject(x < 0 ? "Lamp Left" : "Lamp Right").transform;
                lamp.SetParent(area, false);
                lamp.localPosition = new Vector3(x, 0f, 0.4f);
                Prim(PrimitiveType.Cube, "Base", lamp, new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.04f, 0.22f), M("Lamp Black"));
                Prim(PrimitiveType.Cylinder, "Pole", lamp, new Vector3(0f, 1.1f, 0f), new Vector3(0.05f, 1.1f, 0.05f), M("Lamp Black"));
                NoCol(Prim(PrimitiveType.Sphere, "Globe", lamp, new Vector3(0f, 2.28f, 0f), Vector3.one * 0.18f, M("Lamp Glow")));
                var lgo = new GameObject("Lamp Light"); lgo.transform.SetParent(lamp, false);
                lgo.transform.localPosition = new Vector3(0f, 2.2f, -0.2f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point; l.range = 4.5f; l.intensity = 2.2f; l.color = Hex("FFD9A8"); l.shadows = LightShadows.None;
            }
        }

        /// <summary>Thin fading trail so the flight path of a thrown ball can be seen.</summary>
        static void Trail(GameObject ball, string hex)
        {
            var tr = ball.AddComponent<TrailRenderer>();
            tr.time = 0.55f; tr.minVertexDistance = 0.02f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.035f), new Keyframe(1f, 0f));
            tr.shadowCastingMode = ShadowCastingMode.Off; tr.receiveShadows = false;
            var c = Hex(hex);
            tr.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
            };
            string path = $"{MatDir}/Ball Trail.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); mat.SetInt("_ZWrite", 0);
                AssetDatabase.CreateAsset(mat, path);
            }
            tr.sharedMaterial = mat;
        }

        static XRGrabInteractable Grab(GameObject go, XRBaseInteractable.MovementType type)
        {
            var g = go.AddComponent<XRGrabInteractable>();
            g.movementType = type;
            return g;
        }

        // ------------------------------------------------------------ Section 4

        public class BoardUI
        {
            public GameObject canvas, gameOverPanel;
            public TMP_Text scoreText, finalScoreText;
            public TMP_InputField nameInput;
            public Button saveButton, playAgainButton;
        }

        // Palette: charcoal panels, one amber accent, crimson only for "game over".
        static readonly Color Panel = Hex("12161D", 0.97f);
        static readonly Color GameOverFill = Hex("1B1418", 1f);
        static readonly Color Amber = Hex("E8B323");
        static readonly Color Crimson = Hex("E5484D");
        static readonly Color Ink = Hex("14171C");
        static readonly Color Paper = Hex("F2EEE6");
        static readonly Color Muted = Hex("8E98A4");
        static readonly Color Slate = Hex("2A313C");

        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color colour,
                                            Vector2 pos, Vector2 box, FontStyles style = FontStyles.Normal, float spacing = 0f)
        {
            var t = Lab06UIKit.AddText(parent, name, text, size, colour, pos, box);
            t.fontStyle = style; t.characterSpacing = spacing;
            return t;
        }

        public static GameObject Bar(Transform parent, string name, Color colour, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, height); rt.anchoredPosition = new Vector2(0, y);
            var img = go.AddComponent<Image>(); img.color = colour; img.raycastTarget = false;
            return go;
        }

        /// <summary>Rounded TMP button: primary = amber fill with dark text, secondary = slate fill with light text.</summary>
        public static Button MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, bool primary)
        {
            var go = TMP_DefaultControls.CreateButton(Lab06UIKit.ControlResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size; rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.sprite = Lab06UIKit.RoundedRect(); img.type = Image.Type.Sliced;
            img.color = primary ? Amber : Slate;
            var b = go.GetComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f); cb.selectedColor = Color.white; cb.fadeDuration = 0.08f;
            b.colors = cb;
            var t = go.GetComponentInChildren<TextMeshProUGUI>();
            t.text = label; t.fontSize = 22; t.fontStyle = FontStyles.Bold; t.characterSpacing = 4f;
            t.color = primary ? Ink : Paper; t.alignment = TextAlignmentOptions.Center;
            var font = Lab06Bootstrap.ResolveFont(); if (font != null) t.font = font;
            Lab06UIKit.SetLayerRecursive(go.transform, parent.gameObject.layer);
            return b;
        }

        static BoardUI BuildScoreBoard(Transform range)
        {
            var ui = new BoardUI();
            var go = Lab06UIKit.CreateWorldCanvas("Score Board", 400, 350, Camera.main);
            go.transform.SetParent(range, false);
            go.transform.localPosition = new Vector3(-1.05f, 1.45f, 0.8f);
            go.transform.localEulerAngles = new Vector3(0f, -33f, 0f);
            go.transform.localScale = Vector3.one * 0.002f;
            ui.canvas = go;
            var c = go.transform;

            // 4b: Background (stretched, dark) with Score Text inside.
            var bg = Stretch(new GameObject("Background", typeof(RectTransform)), c);
            var bgImg = bg.AddComponent<Image>();
            bgImg.sprite = Lab06UIKit.RoundedRect(); bgImg.type = Image.Type.Sliced; bgImg.color = Panel;
            Bar(bg.transform, "Accent", Amber, -14f, 64f, 4f);
            Label(bg.transform, "Header", "TARGET RANGE", 16, Amber, new Vector2(0, 140), new Vector2(360, 24), FontStyles.Bold, 14f);
            ui.scoreText = Lab06UIKit.AddText(bg.transform, "Score Text", "Hits: 0\nTries left: 5", 40, Color.white, new Vector2(0, 60), new Vector2(360, 160));
            ui.scoreText.lineSpacing = 8f;

            // 4c-d: Game Over Panel with Final Score Text, Name Input, Save and Play Again.
            var over = Stretch(new GameObject("Game Over Panel", typeof(RectTransform)), c);
            var overImg = over.AddComponent<Image>();
            overImg.sprite = Lab06UIKit.RoundedRect(); overImg.type = Image.Type.Sliced; overImg.color = GameOverFill;
            ui.gameOverPanel = over;
            Bar(over.transform, "Accent", Crimson, -14f, 64f, 4f);
            ui.finalScoreText = Lab06UIKit.AddText(over.transform, "Final Score Text", "Game Over\nScore: 0", 34, Color.white, new Vector2(0, 100), new Vector2(360, 100));

            var input = TMP_DefaultControls.CreateInputField(Lab06UIKit.ControlResources());
            input.name = "Name Input";
            input.transform.SetParent(over.transform, false);
            input.layer = go.layer;
            var irt = input.GetComponent<RectTransform>();
            irt.sizeDelta = new Vector2(300, 50); irt.anchoredPosition = new Vector2(0, 18);
            var inputImg = input.GetComponent<Image>();
            inputImg.sprite = Lab06UIKit.RoundedRect(); inputImg.type = Image.Type.Sliced; inputImg.color = Paper;
            ui.nameInput = input.GetComponent<TMP_InputField>();
            ui.nameInput.pointSize = 24;
            ui.nameInput.characterLimit = 10;   // 6c: the keyboard monitors this limit (0 would block every key)
            var font = Lab06Bootstrap.ResolveFont();
            foreach (var t in input.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (font != null) t.font = font;
                t.fontSize = 24;
                t.alignment = TextAlignmentOptions.Center;
                t.color = t.name == "Placeholder" ? Muted : Ink;
                if (t.name == "Placeholder") { t.text = "Enter your name"; t.fontStyle = FontStyles.Italic; }
            }
            if (font != null) ui.nameInput.fontAsset = font;

            ui.saveButton = MakeButton(over.transform, "Save Button", "SAVE SCORE", new Vector2(0, -50), new Vector2(300, 52), true);
            ui.playAgainButton = MakeButton(over.transform, "Play Again Button", "PLAY AGAIN", new Vector2(0, -112), new Vector2(300, 52), false);
            Lab06UIKit.SetLayerRecursive(c, go.layer);
            return ui;
        }

        static GameObject Stretch(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            c.a = a;
            return c;
        }

        // ------------------------------------------------------------ Section 5

        static void WireGame(Transform range, BoardUI ui)
        {
            var gm = new GameObject("Game Manager");
            gm.transform.SetParent(range, false);
            var sm = gm.AddComponent<ScoreManager>();
            sm.scoreText = ui.scoreText;
            sm.gameOverPanel = ui.gameOverPanel;
            sm.finalScoreText = ui.finalScoreText;
            sm.nameInput = ui.nameInput;

            Lab09Builder.Events.Void(ui.saveButton, "m_OnClick", sm, "SaveScore");
            Lab09Builder.Events.Void(ui.playAgainButton, "m_OnClick", sm, "Restart");

            var ball = range.Find("Game Ball").gameObject;
            var tb = ball.AddComponent<ThrowBall>();
            tb.scoreManager = sm;
        }


        // ------------------------------------------------------------ Lab task

        public const int RegistrationNumber = 465597;

        [MenuItem("Tools/Lab 10/2. Apply Lab Task", priority = 2)]
        public static void ApplyLabTask()
        {
            var scene = EditorSceneManager.GetActiveScene();
            int lastDigit = RegistrationNumber % 10;                          // 7

            // Personal values: Target Area Z = 3 + 0.5 x (7 mod 4) = 4.5 m; odd digit -> 10 characters.
            var area = Lab09Builder.FindInScene("Target Area").transform;
            area.localPosition = new Vector3(0f, 0f, 3f + 0.5f * (lastDigit % 4));
            var input = Lab09Builder.FindInScene("Name Input").GetComponent<TMP_InputField>();
            input.characterLimit = lastDigit % 2 == 0 ? 8 : 10;
            EditorUtility.SetDirty(input);

            // Start Panel on the Score Board.
            var board = Lab09Builder.FindInScene("Score Board").transform;
            var old = board.Find("Start Panel");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var start = Stretch(new GameObject("Start Panel", typeof(RectTransform)), board);
            var img = start.AddComponent<Image>();
            img.sprite = Lab06UIKit.RoundedRect(); img.type = Image.Type.Sliced; img.color = Hex("12161D", 1f);
            Bar(start.transform, "Accent", Amber, -14f, 64f, 4f);
            Label(start.transform, "Title", "TARGET RANGE", 34, Paper, new Vector2(0, 118), new Vector2(380, 46), FontStyles.Bold, 6f);
            Label(start.transform, "Subtitle", "Endless mode  ·  three misses end the game", 16, Muted, new Vector2(0, 84), new Vector2(380, 24));
            var best = Label(start.transform, "Best Text", "BEST SCORE\n-", 40, Paper, new Vector2(0, 14), new Vector2(360, 96));
            best.richText = true; best.lineSpacing = -10f;
            var status = Label(start.transform, "Status Text", "", 18, Hex("4CC38A"), new Vector2(0, -52), new Vector2(360, 26), FontStyles.Bold, 2f);
            var play = MakeButton(start.transform, "Play Button", "PLAY", new Vector2(0, -110), new Vector2(240, 56), true);
            play.GetComponentInChildren<TextMeshProUGUI>().fontSize = 26;
            Lab06UIKit.SetLayerRecursive(start.transform, board.gameObject.layer);
            start.transform.SetAsLastSibling();

            var sm = Lab09Builder.FindInScene("Game Manager").GetComponent<ScoreManager>();
            var so = new SerializedObject(sm);
            so.FindProperty("startPanel").objectReferenceValue = start;
            so.FindProperty("bestText").objectReferenceValue = best;
            so.FindProperty("statusText").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();
            Lab09Builder.Events.Void(play, "m_OnClick", sm, "StartGame");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Lab 10] Lab task applied: Target Z = {area.localPosition.z}, Character Limit = {input.characterLimit}");
        }

        // ------------------------------------------------------------ Section 6

        static void BuildKeyboard(Transform origin, TMP_InputField nameInput)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeyboardManagerPrefab);
            if (prefab == null) { Debug.LogError("[Lab 10] Spatial Keyboard sample is not imported."); return; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var global = inst.GetComponentInChildren<GlobalNonNativeKeyboard>(true);
            global.playerRoot = origin;
            PrefabUtility.RecordPrefabInstancePropertyModifications(global);

            var display = nameInput.gameObject.AddComponent<XRKeyboardDisplay>();
            display.inputField = nameInput;
            display.m_MonitorInputFieldCharacterLimit = true;
            var so = new SerializedObject(display);
            so.FindProperty("m_InputField").objectReferenceValue = nameInput;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
