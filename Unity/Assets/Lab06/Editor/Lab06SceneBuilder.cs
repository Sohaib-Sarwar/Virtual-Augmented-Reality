using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Lab06.EditorTools
{
    /// <summary>
    /// Builds <c>Lab6_UIScene</c> — the CS-365 Lab 06 handout, in code.
    ///
    /// Each region maps onto a numbered section of "Lab-06: User Interface in VR", and
    /// the values are the ones the handout specifies: 1000 x 750 at 0.002 scale for the
    /// Object Panel, 600 x 500 for Settings, 800 x 500 for Welcome, a 300 x 80 Hide
    /// Cube button, slider range 0.5–5, dropdown options White/Red/Green/Blue.
    ///
    /// Panels are placed by measuring from the rig rather than by hard-coded world
    /// coordinates, so they stay correct wherever Lab 05 left the XR Origin standing.
    /// Placement follows Section 2's comfort table: 1.8–2.6 m out, centred near eye
    /// height, and angled to face the user instead of sitting axis-aligned.
    /// </summary>
    public static class Lab06SceneBuilder
    {
        private const string Lab5Scene = "Assets/Lab05/Scenes/Lab5_LocomotionScene.unity";
        private const string Lab6Scene = "Assets/Lab06/Scenes/Lab6_UIScene.unity";
        public const string RigPrefab = "Assets/Lab06/XR Origin.prefab";

        public const string SecondSceneName = "Lab6_SecondScene";
        public const string MainSceneName = "Lab6_UIScene";

        // Panel sizes, in canvas pixels, straight from the handout.
        /// <summary>
        /// Diegetic frames behind each panel. Off while the facing fix is verified in
        /// isolation — changing two things at once is how you end up unable to tell
        /// which one worked.
        /// </summary>
        private const bool UseHousings = false;

        private static readonly Vector2 ObjectPanelSize = new Vector2(1000f, 750f);
        private static readonly Vector2 SettingsPanelSize = new Vector2(600f, 500f);
        private static readonly Vector2 WelcomePanelSize = new Vector2(800f, 500f);

        [MenuItem("Tools/Lab 06/1. Build UI Scene", false, 10)]
        public static void Build()
        {
            if (!Lab06Bootstrap.HasUsableFont(out string how))
            {
                EditorUtility.DisplayDialog("Lab 06",
                    "TextMeshPro has no usable font (" + how + ").\n\n" +
                    "Run Tools > Lab 06 > 0. Ensure TextMeshPro Ready first, or every " +
                    "label in the UI will render as nothing at all.", "OK");
                return;
            }

            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Lab 06",
                    "Unity is in Play Mode. Scene changes are discarded when Play stops, " +
                    "and saving throws outright, so building now would appear to succeed " +
                    "and then quietly do nothing. Press Play to stop, then run this again.",
                    "OK");
                Debug.LogError("[Lab 06] Build refused: the editor is in Play Mode.");
                return;
            }

            if (!OpenScene())
                return;

            try
            {
                EditorUtility.DisplayProgressBar("Lab 06", "Locating the rig…", 0.05f);
                if (!FindRig(out Rig rig))
                    return;

                EditorUtility.DisplayProgressBar("Lab 06", "Saving the XR Origin as a prefab…", 0.12f);
                SaveRigPrefab(rig);

                // Re-resolve after the prefab save. SaveAsPrefabAssetAndConnect
                // rebuilds the instance hierarchy, which quietly invalidates every
                // component reference captured before it — and a stale reference here
                // means an event binding is written against an object that is no longer
                // in the scene, so the Inspector row comes out empty.
                if (!FindRig(out rig))
                    return;

                EditorUtility.DisplayProgressBar("Lab 06", "Enabling UI interaction on the controllers…", 0.2f);
                ConfigureUiInteraction(rig);

                EditorUtility.DisplayProgressBar("Lab 06", "Removing scratch objects…", 0.24f);
                RemoveScratchObjects();

                EditorUtility.DisplayProgressBar("Lab 06", "Preparing the event system…", 0.26f);
                Lab06UIKit.EnsureEventSystem();
                MoveLocomotionHudClear();

                Transform root = ReplaceRoot("Lab06_UI");
                var anchor = new PanelAnchor(rig);

                EditorUtility.DisplayProgressBar("Lab 06", "Building the Object Panel…", 0.4f);
                BuildObjectPanel(root, rig, anchor);

                EditorUtility.DisplayProgressBar("Lab 06", "Building the Settings Panel…", 0.6f);
                BuildSettingsPanel(root, rig, anchor);

                EditorUtility.DisplayProgressBar("Lab 06", "Building the Welcome Panel…", 0.8f);
                BuildWelcomePanel(root, rig, anchor);

                EditorUtility.DisplayProgressBar("Lab 06", "Saving…", 0.95f);
                SaveAndRegister();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Lab 06] Lab6_UIScene built. Run 'Tools > Lab 06 > 2. Build Second Scene' next.");
        }

        // ================================================================== scene

        private static bool OpenScene()
        {
            EnsureFolders();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Lab6Scene) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Lab5Scene) == null)
                {
                    EditorUtility.DisplayDialog("Lab 06",
                        "Lab 05's scene was not found at\n" + Lab5Scene +
                        "\n\nLab 06 continues from it.", "OK");
                    return false;
                }

                // Section 1b: duplicate the Lab 05 scene.
                AssetDatabase.CopyAsset(Lab5Scene, Lab6Scene);
                AssetDatabase.Refresh();
                Debug.Log($"[Lab 06] Created {Lab6Scene} from the Lab 05 scene.");
            }

            return EditorSceneManager.OpenScene(Lab6Scene, OpenSceneMode.Single).IsValid();
        }

        public static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Lab06", "Assets/Lab06/Scenes", "Assets/Lab06/Scripts",
                "Assets/Lab06/Editor", "Assets/Lab06/Generated",
                "Assets/Lab06/Generated/Sprites", "Assets/Lab06/Generated/Materials",
                "Assets/Lab06/Documentation"
            };

            foreach (string folder in folders)
            {
                if (AssetDatabase.IsValidFolder(folder))
                    continue;

                AssetDatabase.CreateFolder(
                    System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'),
                    System.IO.Path.GetFileName(folder));
            }
        }

        private static void SaveAndRegister()
        {
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Lab06BuildList.Register();
        }

        // ==================================================================== rig

        private sealed class Rig
        {
            public XROrigin Origin;
            public Camera Camera;
            public Transform LeftController;
            public Transform RightController;
            public ControllerInputActionManager LeftManager;
            public ControllerInputActionManager RightManager;
            public ContinuousMoveProvider Move;
        }

        private static bool FindRig(out Rig rig)
        {
            rig = new Rig();
            rig.Origin = Object.FindFirstObjectByType<XROrigin>();

            if (rig.Origin == null)
            {
                EditorUtility.DisplayDialog("Lab 06", "No XR Origin in the scene.", "OK");
                return false;
            }

            rig.Camera = rig.Origin.Camera != null
                ? rig.Origin.Camera
                : rig.Origin.GetComponentInChildren<Camera>();

            foreach (Transform t in rig.Origin.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Controller") rig.LeftController = t;
                else if (t.name == "Right Controller") rig.RightController = t;
            }

            rig.LeftManager = rig.LeftController != null
                ? rig.LeftController.GetComponent<ControllerInputActionManager>() : null;
            rig.RightManager = rig.RightController != null
                ? rig.RightController.GetComponent<ControllerInputActionManager>() : null;
            rig.Move = rig.Origin.GetComponentInChildren<ContinuousMoveProvider>(true);

            return rig.Camera != null;
        }

        /// <summary>
        /// Section 1c: turn the rig into a prefab so the second scene can reuse it.
        ///
        /// SaveAsPrefabAssetAndConnect, not SaveAsPrefabAsset: "connect" leaves the
        /// instance in this scene linked to the new asset, which is what turns it blue
        /// in the Hierarchy and what the handout is describing.
        /// </summary>
        private static void SaveRigPrefab(Rig rig)
        {
            GameObject instance = rig.Origin.gameObject;
            PrefabInstanceStatus before = PrefabUtility.GetPrefabInstanceStatus(instance);

            if (before == PrefabInstanceStatus.Connected)
            {
                // Already linked: push this scene's edits back into the asset so the
                // second scene picks them up, and leave the link intact.
                PrefabUtility.ApplyPrefabInstance(instance, InteractionMode.AutomatedAction);
            }
            else
            {
                // Covers both "never been a prefab" and "the link was broken". Saving
                // and connecting in one call is what turns the object blue in the
                // Hierarchy, which is what Section 1c is describing.
                GameObject saved = PrefabUtility.SaveAsPrefabAssetAndConnect(
                    instance, RigPrefab, InteractionMode.AutomatedAction);

                if (saved != null)
                    instance = saved;
            }

            PrefabInstanceStatus after = PrefabUtility.GetPrefabInstanceStatus(instance);
            if (after == PrefabInstanceStatus.Connected)
            {
                Debug.Log($"[Lab 06] XR Origin prefab: {before} -> {after}  ({RigPrefab})");
            }
            else
            {
                Debug.LogError(
                    $"[Lab 06] XR Origin did not end up connected to its prefab (status {after}). " +
                    "The second scene reuses this prefab, so Section 1c is not satisfied.");
            }
        }

        /// <summary>
        /// Deletes any root object named TEMP_*. Inspecting the scene means creating
        /// throwaway cameras to render from, and an extra *enabled* camera left behind
        /// competes with the headset camera in Play Mode.
        /// </summary>
        private static void RemoveScratchObjects()
        {
            var doomed = SceneManager.GetActiveScene().GetRootGameObjects()
                .Where(go => go.name.StartsWith("TEMP_", System.StringComparison.Ordinal))
                .ToList();

            foreach (GameObject go in doomed)
            {
                Debug.Log($"[Lab 06] Removing scratch object '{go.name}'.");
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Pushes Lab 05's locomotion HUD down the screen.
        ///
        /// The HUD is inherited from the duplicated Lab 05 scene and draws at the top
        /// left, which is exactly where the Settings Panel sits once the panels are
        /// fanned out — it covers the panel title and its first two toggles. Lab 06 is
        /// about the world-space UI, so the screen-space HUD gives way.
        /// </summary>
        private static void MoveLocomotionHudClear()
        {
            var hud = Object.FindFirstObjectByType<Lab05.LocomotionHUD>();
            if (hud == null)
                return;

            var so = new SerializedObject(hud);
            SerializedProperty margin = so.FindProperty("margin");
            if (margin == null)
                return;

            // Down the left edge, below the Settings Panel's screen footprint.
            margin.vector2Value = new Vector2(24f, 430f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);

            Debug.Log("[Lab 06] Moved the Lab 05 locomotion HUD clear of the Settings Panel.");
        }

        /// <summary>Section 4a–4b.</summary>
        private static void ConfigureUiInteraction(Rig rig)
        {
            foreach (NearFarInteractor interactor in
                     rig.Origin.GetComponentsInChildren<NearFarInteractor>(true))
            {
                interactor.enableUIInteraction = true;
                EditorUtility.SetDirty(interactor);
            }

            foreach (ControllerInputActionManager manager in
                     new[] { rig.LeftManager, rig.RightManager }.Where(m => m != null))
            {
                // Section 4b: while a controller points at UI its thumbstick scrolls the
                // UI instead of moving, turning or teleporting the user.
                manager.uiScrollingEnabled = true;
                EditorUtility.SetDirty(manager);
            }
        }

        // ============================================================== placement

        /// <summary>
        /// Works out where panels go, measured from the rig rather than hard-coded.
        /// Section 2's table wants 1–3 m out and at or slightly below eye level; these
        /// sit at 1.9–2.6 m with their centres just under eye height, fanned out so all
        /// three are reachable without the user walking.
        /// </summary>
        private sealed class PanelAnchor
        {
            public readonly Vector3 Eye;

            /// <summary>Floor height. The XR Origin stands on it, so its Y is the floor.</summary>
            public readonly float FloorY;

            private readonly Vector3 origin;
            private readonly Vector3 forward;
            private readonly Vector3 right;

            public PanelAnchor(Rig rig)
            {
                origin = rig.Origin.transform.position;
                forward = rig.Origin.transform.forward;
                right = rig.Origin.transform.right;
                Eye = rig.Camera.transform.position;
                FloorY = origin.y;
            }

            /// <summary>A point ahead/right/up of the rig, in the rig's own frame.</summary>
            public Vector3 Place(float ahead, float side, float height)
                => origin + forward * ahead + right * side + Vector3.up * height;
        }

        /// <summary>
        /// Gives a canvas a physical body: a chamfered frame behind it and a post down
        /// to the floor.
        ///
        /// A bare canvas in VR reads as a decal floating in mid-air, because it has no
        /// thickness and casts no shadow — there is nothing for the stereo view to
        /// resolve it against. A 6 cm frame and a visible mount fix that for almost no
        /// cost, and tie the panels into the built environment Lab 05 established.
        /// </summary>
        private static void AddHousing(GameObject canvas, Vector2 pixelSize, PanelAnchor anchor)
        {
            float width = pixelSize.x * Lab06UIKit.CanvasScale;
            float height = pixelSize.y * Lab06UIKit.CanvasScale;

            var housing = new GameObject("Housing");
            housing.transform.SetParent(canvas.transform, false);
            // Canvas forward points away from the viewer, so +Z is behind the panel.
            housing.transform.localPosition = new Vector3(0f, 0f, 0.035f);
            housing.transform.localRotation = Quaternion.identity;
            // Cancel the canvas's 0.002 scale so the frame can be built in metres.
            housing.transform.localScale = Vector3.one / Lab06UIKit.CanvasScale;

            Material frameMaterial = Lab05.EditorTools.Lab05Assets.Material(
                Lab05.EditorTools.Lab05Assets.ConcreteDark);
            Material trimMaterial = Lab05.EditorTools.Lab05Assets.Material(
                Lab05.EditorTools.Lab05Assets.Brass);

            Frame(housing.transform, "Frame",
                new Vector3(width + 0.13f, height + 0.13f, 0.055f), Vector3.zero, frameMaterial);
            Frame(housing.transform, "Trim",
                new Vector3(width + 0.17f, 0.035f, 0.07f),
                new Vector3(0f, -(height + 0.13f) * 0.5f, 0f), trimMaterial);

            // Post down to the ground, so the panel is visibly mounted on something.
            float drop = canvas.transform.position.y - anchor.FloorY;
            if (drop > 0.3f)
            {
                float postHeight = drop - height * 0.5f;
                if (postHeight > 0.15f)
                {
                    Frame(housing.transform, "Post",
                        new Vector3(0.07f, postHeight, 0.07f),
                        new Vector3(0f, -(height * 0.5f) - postHeight * 0.5f, 0.02f), frameMaterial);
                    Frame(housing.transform, "Foot",
                        new Vector3(0.38f, 0.05f, 0.38f),
                        new Vector3(0f, -(height * 0.5f) - postHeight, 0.02f), trimMaterial);
                }
            }
        }

        private static void Frame(Transform parent, string name, Vector3 size,
                                  Vector3 localPosition, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            Mesh mesh = Lab05.EditorTools.Lab05Meshes.Save(
                Lab05.EditorTools.Lab05Meshes.ChamferedBox(size, 0.012f, name),
                $"Lab06_{name}_{size.x:0.##}x{size.y:0.##}x{size.z:0.##}");

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        /// <summary>
        /// Turns a panel to face the user.
        ///
        /// A world-space canvas draws its content on the local XY plane and is read
        /// from the side its local <b>-Z</b> points at, so the canvas's forward has to
        /// point <b>away</b> from the viewer. Pointing forward at the user instead is
        /// the easy mistake, and it does not look broken in the Scene view — it only
        /// shows up in Play Mode as perfectly laid out, completely mirrored text.
        /// </summary>
        private static void FaceUser(Transform panel, Vector3 eye)
        {
            Vector3 awayFromUser = panel.position - eye;
            if (awayFromUser.sqrMagnitude < 1e-4f)
                return;

            panel.rotation = Quaternion.LookRotation(awayFromUser.normalized, Vector3.up);
        }

        private static Transform ReplaceRoot(string name)
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == name)
                    Object.DestroyImmediate(go);
            }

            return new GameObject(name).transform;
        }

        // ========================================================= Object Panel

        /// <summary>Sections 3, 4c–4e and 5.</summary>
        private static void BuildObjectPanel(Transform root, Rig rig, PanelAnchor anchor)
        {
            GameObject canvas = Lab06UIKit.CreateWorldCanvas(
                "Object Panel", ObjectPanelSize.x, ObjectPanelSize.y, rig.Camera);
            canvas.transform.SetParent(root, false);
            canvas.transform.position = anchor.Place(ahead: 2.30f, side: 1.80f, height: 1.40f);
            FaceUser(canvas.transform, anchor.Eye);
            if (UseHousings) AddHousing(canvas, ObjectPanelSize, anchor);

            Transform panel = Lab06UIKit.AddPanelBackground(canvas.transform).transform;

            Lab06UIKit.AddText(panel, "Panel Title", "OBJECT", Lab06UIKit.SizeTitle,
                Lab06UIKit.TextPrimary, new Vector2(0f, 300f), new Vector2(900f, 60f));
            Lab06UIKit.AddText(panel, "Panel Subtitle", "slider · dropdown · button",
                Lab06UIKit.SizeCaption, Lab06UIKit.TextMuted,
                new Vector2(0f, 252f), new Vector2(900f, 40f));

            // --- the object the panel drives --------------------------------
            GameObject cube = BuildTargetCube(root, anchor);
            var controller = cube.GetComponent<CubeController>();

            // --- Section 4c–4e: Hide Cube button ------------------------------
            Button hide = Lab06UIKit.AddButton(panel, "Hide Cube Button", "Hide Cube",
                new Vector2(0f, 150f), new Vector2(300f, 80f));
            Lab06Events.Clear(hide, Lab06Events.Path.ButtonClick);
            // Static bool, unticked: pressing it hides the cube.
            Lab06Events.BindBool(hide, Lab06Events.Path.ButtonClick, cube, "SetActive", false);

            Button show = Lab06UIKit.AddButton(panel, "Show Cube Button", "Show Cube",
                new Vector2(0f, 52f), new Vector2(300f, 80f), Lab06UIKit.Surface);
            Lab06Events.Clear(show, Lab06Events.Path.ButtonClick);
            Lab06Events.BindBool(show, Lab06Events.Path.ButtonClick, cube, "SetActive", true);

            // --- Section 5a–5b: slider + label --------------------------------
            TextMeshProUGUI sizeLabel = Lab06UIKit.AddText(panel, "Size Label", "Size: 1.00",
                Lab06UIKit.SizeBody, Lab06UIKit.TextPrimary,
                new Vector2(0f, -40f), new Vector2(500f, 50f));

            Slider sizeSlider = Lab06UIKit.AddSlider(panel, "Size Slider",
                new Vector2(0f, -110f), new Vector2(640f, 50f), 0.5f, 5f, 1f);

            controller.Bind(sizeLabel);
            EditorUtility.SetDirty(controller);

            Lab06Events.Clear(sizeSlider, Lab06Events.Path.SliderValueChanged);
            // Dynamic float: the slider's own value is passed to SetSize.
            Lab06Events.BindDynamic(sizeSlider, Lab06Events.Path.SliderValueChanged,
                controller, nameof(CubeController.SetSize));

            // --- Section 5c: dropdown ------------------------------------------
            Lab06UIKit.AddText(panel, "Colour Caption", "Colour", Lab06UIKit.SizeCaption,
                Lab06UIKit.TextMuted, new Vector2(0f, -190f), new Vector2(500f, 40f));

            TMP_Dropdown dropdown = Lab06UIKit.AddDropdown(panel, "Color Dropdown",
                new[] { "White", "Red", "Green", "Blue" },
                new Vector2(0f, -250f), new Vector2(420f, 80f));

            Lab06Events.Clear(dropdown, Lab06Events.Path.DropdownValueChanged);
            // Dynamic int: the chosen index is passed to SetColor.
            Lab06Events.BindDynamic(dropdown, Lab06Events.Path.DropdownValueChanged,
                controller, nameof(CubeController.SetColor));
        }

        private static GameObject BuildTargetCube(Transform root, PanelAnchor anchor)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "UI Target Cube";
            cube.transform.SetParent(root, false);
            cube.transform.position = anchor.Place(ahead: 2.20f, side: 0.70f, height: 1.00f);
            cube.transform.localScale = Vector3.one * 0.38f;

            // A plain primitive collider would block the teleport ray at chest height
            // right where the user aims; the cube is decorative, so it keeps none.
            Object.DestroyImmediate(cube.GetComponent<Collider>());

            var renderer = cube.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Lab06_TargetCube" };
            material.SetFloat("_Smoothness", 0.45f);
            AssetDatabase.CreateAsset(material, "Assets/Lab06/Generated/Materials/Lab06_TargetCube.mat");
            renderer.sharedMaterial = material;

            cube.AddComponent<CubeController>();
            return cube;
        }

        // ======================================================= Settings Panel

        /// <summary>Sections 6, 7 and 9f.</summary>
        private static void BuildSettingsPanel(Transform root, Rig rig, PanelAnchor anchor)
        {
            GameObject canvas = Lab06UIKit.CreateWorldCanvas(
                "Settings Panel", SettingsPanelSize.x, SettingsPanelSize.y, rig.Camera);
            canvas.transform.SetParent(root, false);
            canvas.transform.position = anchor.Place(ahead: 2.30f, side: -1.80f, height: 1.40f);
            FaceUser(canvas.transform, anchor.Eye);
            if (UseHousings) AddHousing(canvas, SettingsPanelSize, anchor);

            Transform panel = Lab06UIKit.AddPanelBackground(canvas.transform).transform;

            Lab06UIKit.AddText(panel, "Settings Title", "SETTINGS", Lab06UIKit.SizeTitle,
                Lab06UIKit.TextPrimary, new Vector2(0f, 198f), new Vector2(540f, 56f));
            Lab06UIKit.AddText(panel, "Settings Subtitle", "locomotion · comfort",
                Lab06UIKit.SizeCaption, Lab06UIKit.TextMuted,
                new Vector2(0f, 160f), new Vector2(540f, 36f));

            // --- Section 6b: snap vs smooth turning ---------------------------
            Toggle smoothTurn = Lab06UIKit.AddToggle(panel, "Smooth Turn Toggle", "Smooth Turn",
                false, new Vector2(0f, 98f), new Vector2(460f, 52f));

            if (rig.RightManager == null)
            {
                Debug.LogError("[Lab 06] Right Controller has no ControllerInputActionManager — " +
                               "Smooth Turn Toggle left unbound.");
            }
            else
            {
                Lab06Events.Clear(smoothTurn, Lab06Events.Path.ToggleValueChanged);
                // Dynamic bool into the property setter, so the toggle's own state
                // drives smoothTurnEnabled on the right controller.
                Lab06Events.BindDynamic(smoothTurn, Lab06Events.Path.ToggleValueChanged,
                    rig.RightManager, Lab06Events.Setter(nameof(ControllerInputActionManager.smoothTurnEnabled)));
            }

            // --- Mini Task: smooth movement on the LEFT controller -------------
            Toggle smoothMove = Lab06UIKit.AddToggle(panel, "Smooth Movement Toggle", "Smooth Movement",
                true, new Vector2(0f, 40f), new Vector2(460f, 52f));

            if (rig.LeftManager == null)
            {
                Debug.LogError("[Lab 06] Left Controller has no ControllerInputActionManager — " +
                               "Smooth Movement Toggle left unbound.");
            }
            else
            {
                Lab06Events.Clear(smoothMove, Lab06Events.Path.ToggleValueChanged);
                Lab06Events.BindDynamic(smoothMove, Lab06Events.Path.ToggleValueChanged,
                    rig.LeftManager, Lab06Events.Setter(nameof(ControllerInputActionManager.smoothMotionEnabled)));
            }

            // --- Comfort vignette, carried over from Lab 05 --------------------
            var vignette = rig.Origin.GetComponentInChildren<
                UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController>(true);

            Toggle comfort = Lab06UIKit.AddToggle(panel, "Comfort Vignette Toggle", "Comfort Vignette",
                true, new Vector2(0f, -18f), new Vector2(460f, 52f));

            if (vignette != null)
            {
                Lab06Events.Clear(comfort, Lab06Events.Path.ToggleValueChanged);
                Lab06Events.BindDynamic(comfort, Lab06Events.Path.ToggleValueChanged,
                    vignette.gameObject, "SetActive");
            }

            // --- Section 6c: move speed ----------------------------------------
            Lab06UIKit.AddText(panel, "Move Speed Caption", "Move Speed", Lab06UIKit.SizeCaption,
                Lab06UIKit.TextMuted, new Vector2(0f, -74f), new Vector2(460f, 36f));

            float current = rig.Move != null ? rig.Move.moveSpeed : 2.5f;
            Slider moveSpeed = Lab06UIKit.AddSlider(panel, "Move Speed Slider",
                new Vector2(0f, -116f), new Vector2(460f, 46f), 1f, 5f, current);

            if (rig.Move == null)
            {
                Debug.LogError("[Lab 06] No ContinuousMoveProvider found — Move Speed Slider left unbound.");
            }
            else
            {
                Lab06Events.Clear(moveSpeed, Lab06Events.Path.SliderValueChanged);
                Lab06Events.BindDynamic(moveSpeed, Lab06Events.Path.SliderValueChanged,
                    rig.Move, Lab06Events.Setter(nameof(ContinuousMoveProvider.moveSpeed)));
            }

            // --- Section 9f: travel to the second scene -------------------------
            var loader = canvas.AddComponent<SceneLoader>();
            Button go = Lab06UIKit.AddButton(panel, "Go Button", "Go to Second Scene",
                new Vector2(0f, -186f), new Vector2(460f, 76f), Lab06UIKit.Accent * 0.55f);

            Lab06Events.Clear(go, Lab06Events.Path.ButtonClick);
            Lab06Events.BindString(go, Lab06Events.Path.ButtonClick,
                loader, nameof(SceneLoader.LoadScene), SecondSceneName);

            // --- Section 7: Lazy Follow ----------------------------------------
            var follow = canvas.AddComponent<LazyFollow>();
            follow.target = null;                                   // defaults to the main camera
            follow.targetOffset = new Vector3(0f, -0.3f, 1.2f);
            follow.positionFollowMode = LazyFollow.PositionFollowMode.Follow;
            follow.rotationFollowMode = LazyFollow.RotationFollowMode.LookAt;
            // Off by default: with it on, the Settings Panel drifts in front of the
            // other two panels the moment you turn, which makes them impossible to
            // build against or screenshot. The handout says the same. Tick it before
            // recording if you want the follow behaviour on camera.
            follow.enabled = false;
        }

        // ======================================================== Welcome Panel

        /// <summary>Section 8.</summary>
        private static void BuildWelcomePanel(Transform root, Rig rig, PanelAnchor anchor)
        {
            GameObject canvas = Lab06UIKit.CreateWorldCanvas(
                "Welcome Panel", WelcomePanelSize.x, WelcomePanelSize.y, rig.Camera);
            canvas.transform.SetParent(root, false);
            canvas.transform.position = anchor.Place(ahead: 2.05f, side: 0f, height: 1.58f);
            FaceUser(canvas.transform, anchor.Eye);
            if (UseHousings) AddHousing(canvas, WelcomePanelSize, anchor);

            Transform panel = Lab06UIKit.AddPanelBackground(canvas.transform).transform;

            Lab06UIKit.AddText(panel, "Welcome Title", "Hi, this is Sohaib Sarwar",
                Lab06UIKit.SizeTitle, Lab06UIKit.Accent,
                new Vector2(0f, 180f), new Vector2(740f, 56f));

            TextMeshProUGUI message = Lab06UIKit.AddText(panel, "Message Text",
                string.Empty, 36f, Lab06UIKit.TextPrimary,
                new Vector2(0f, 40f), new Vector2(700f, 180f));

            TextMeshProUGUI progress = Lab06UIKit.AddText(panel, "Progress Label", "1 / 3",
                Lab06UIKit.SizeCaption, Lab06UIKit.TextMuted,
                new Vector2(0f, -80f), new Vector2(300f, 40f));

            Button next = Lab06UIKit.AddButton(panel, "Next Button", "Next",
                new Vector2(0f, -165f), new Vector2(260f, 84f), Lab06UIKit.Accent * 0.55f);

            var cycler = canvas.AddComponent<MessageCycler>();
            cycler.Bind(message, progress, new[]
            {
                "Welcome! Point at a button with the controller ray and pull the trigger to press it.",
                "Use the left stick to move, and the right stick to snap turn or teleport.",
                "Open the Settings panel to change how you move. Press Next to begin."
            });
            EditorUtility.SetDirty(cycler);

            Lab06Events.Clear(next, Lab06Events.Path.ButtonClick);
            Lab06Events.BindVoid(next, Lab06Events.Path.ButtonClick,
                cycler, nameof(MessageCycler.NextMessage));

            // Section 8e: after the last message the panel hides itself.
            Lab06Events.Clear(cycler, Lab06Events.Path.MessageCyclerComplete);
            Lab06Events.BindBool(cycler, Lab06Events.Path.MessageCyclerComplete,
                canvas, "SetActive", false);
        }
    }
}
