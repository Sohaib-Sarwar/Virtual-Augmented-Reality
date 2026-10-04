using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Builds the complete CS-365 Lab 05 locomotion scene from the Lab 04 scene.
    ///
    /// This is the handout, in code. Each region below maps onto a numbered section of
    /// "Lab-05: Locomotion in VR", and the values are the ones the handout specifies --
    /// the character controller dimensions, the 45-degree snap turn, the 2.5 m/s walk,
    /// the (0, -0.02, -0.035) teleport interactor offset, and so on.
    ///
    /// Building it from a script rather than by hand means the whole rig can be torn
    /// down and rebuilt identically, which is what makes the setup validator meaningful
    /// and keeps the scene diffable in version control.
    ///
    /// Run order: Tools > Lab 05 > 1, then 2, then 3.
    /// </summary>
    public static class Lab05LocomotionBuilder
    {
        /// <summary>
        /// When true, the builder never opens a modal dialog. Set by the one-shot
        /// auto-runner, which executes outside any user interaction and would
        /// otherwise hang the editor on a prompt nobody is there to answer.
        /// </summary>
        public static bool Silent;

        private const string Lab4Scene = "Assets/Lab04/Scenes/Lab4_VRScene.unity";
        private const string Lab5Scene = Lab05Design.ScenesFolder + "/Lab5_LocomotionScene.unity";

        private const string StarterAssets = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets";
        private const string PresetFolder = StarterAssets + "/Presets";
        private const string TeleportInteractorPrefab = StarterAssets + "/Prefabs/Interactors/Teleport Interactor.prefab";
        private const string DemoAnchorPrefab = StarterAssets + "/DemoSceneAssets/Prefabs/Teleport/Teleport Anchor.prefab";
        private const string VignettePrefab = StarterAssets + "/TunnelingVignette/TunnelingVignette.prefab";
        private const string XriActions = StarterAssets + "/XRI Default Input Actions.inputactions";

        private const string TeleportLayerName = "Teleport";
        private static readonly int IgnoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");

        // Character controller values, straight from Section 3d of the handout.
        private const float SlopeLimit = 45f;
        private const float StepOffset = 0.5f;
        private const float SkinWidth = 0.08f;
        private const float MinMoveDistance = 0.001f;
        private const float BodyRadius = 0.1f;
        private const float BodyHeight = 1.36144f;
        private const float BodyCentreY = 0.76072f;   // height / 2 + skin width

        private const float MoveSpeed = 2.5f;
        private const float SnapTurnAmount = 45f;
        private const float ContinuousTurnSpeed = 60f;
        private const float JumpHeight = 1.25f;

        // ============================================================ entry point

        [MenuItem("Tools/Lab 05/3. Build Locomotion Scene", false, 12)]
        public static void Build()
        {
            if (!EnsureSceneOpen())
                return;

            try
            {
                EditorUtility.DisplayProgressBar("Lab 05", "Locating the XR rig…", 0.05f);
                if (!FindRig(out Rig rig))
                    return;

                EditorUtility.DisplayProgressBar("Lab 05", "Removing scratch objects…", 0.08f);
                RemoveScratchObjects();

                EditorUtility.DisplayProgressBar("Lab 05", "Cleaning up stale terrain objects…", 0.10f);
                Lab05WorldBuilder.ResetTerrainCache();
                int removed = Lab05WorldBuilder.RemoveEmptyTerrains();
                if (removed > 0)
                    Debug.Log($"[Lab 05] Removed {removed} Terrain object(s) that had no TerrainData.");

                if (Lab05WorldBuilder.ResolveTerrain() == null)
                {
                    Report("No terrain with TerrainData was found in the scene. " +
                           "The terrace and scatter need it to sit at the right height.");
                    return;
                }

                EditorUtility.DisplayProgressBar("Lab 05", "Building the testing terrace…", 0.15f);
                var marks = Lab05WorldBuilder.BuildTerrace(null);
                Lab05WorldBuilder.BuildVistaTower(null, marks);

                EditorUtility.DisplayProgressBar("Lab 05", "Scattering trees and boulders…", 0.3f);
                Lab05WorldBuilder.BuildScatter(null);

                EditorUtility.DisplayProgressBar("Lab 05", "Dressing the scene…", 0.35f);
                Lab05Atmosphere.Build(marks);

                EditorUtility.DisplayProgressBar("Lab 05", "Configuring the character controller…", 0.4f);
                PlaceRig(rig, marks);
                ConfigureCharacterController(rig);

                EditorUtility.DisplayProgressBar("Lab 05", "Adding locomotion providers…", 0.5f);
                var loco = BuildLocomotion(rig);

                EditorUtility.DisplayProgressBar("Lab 05", "Setting interaction layers…", 0.6f);
                ApplyLayers(rig, loco);

                EditorUtility.DisplayProgressBar("Lab 05", "Adding teleport interactors…", 0.68f);
                var teleportInteractors = AddTeleportInteractors(rig);

                EditorUtility.DisplayProgressBar("Lab 05", "Giving each controller its job…", 0.76f);
                var managers = ConfigureControllers(rig, teleportInteractors);

                EditorUtility.DisplayProgressBar("Lab 05", "Marking teleport destinations…", 0.84f);
                AddTeleportationAreas(loco, marks);
                AddAnchors(loco, marks);

                EditorUtility.DisplayProgressBar("Lab 05", "Comfort, telemetry and views…", 0.92f);
                AddComfortVignette(rig, loco);
                AddTelemetry(rig, loco, managers);
                AddShowcaseViews(marks);

                EditorUtility.DisplayProgressBar("Lab 05", "Lighting and post-processing…", 0.96f);
                Lab05Environment.ApplyToOpenScene(FindSun(), rig.Camera, Lab05Environment.Look.Daylight);

                EditorUtility.DisplayProgressBar("Lab 05", "Saving…", 0.99f);
                SaveAndRegister();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Lab 05] Locomotion scene built. Open Tools > Lab 05 > 4. Setup Validator to check it.");
            Lab05Validator.Open();
        }

        // ================================================================= scene

        private static bool EnsureSceneOpen()
        {
            Lab05Design.EnsureFolders();

            if (Silent)
                EditorSceneManager.SaveOpenScenes();
            else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Lab5Scene) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Lab4Scene) == null)
                {
                    Report(
                        "Could not find the Lab 04 scene at\n" + Lab4Scene +
                        "\n\nLab 05 continues from it, so that scene has to exist first.");
                    return false;
                }

                // Section 1b: duplicate the Lab 04 scene and rename the copy.
                if (!AssetDatabase.CopyAsset(Lab4Scene, Lab5Scene))
                {
                    Report( "Could not copy the Lab 04 scene.");
                    return false;
                }

                AssetDatabase.Refresh();
                Debug.Log($"[Lab 05] Created {Lab5Scene} from the Lab 04 scene.");
            }

            Scene scene = EditorSceneManager.OpenScene(Lab5Scene, OpenSceneMode.Single);
            return scene.IsValid();
        }

        private static void SaveAndRegister()
        {
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Put the Lab 05 scene first and enabled, so a build or a fresh Play starts here.
            var entries = EditorBuildSettings.scenes.ToList();
            entries.RemoveAll(e => e.path == Lab5Scene);
            entries.Insert(0, new EditorBuildSettingsScene(Lab5Scene, true));
            EditorBuildSettings.scenes = entries.ToArray();
        }

        // =================================================================== rig

        private sealed class Rig
        {
            public XROrigin Origin;
            public Transform CameraOffset;
            public Camera Camera;
            public Transform LeftController;
            public Transform RightController;
        }

        private static bool FindRig(out Rig rig)
        {
            rig = new Rig();
            rig.Origin = Object.FindFirstObjectByType<XROrigin>();

            if (rig.Origin == null)
            {
                Report(
                    "No XR Origin found in the scene. Lab 05 continues from the hand-built rig " +
                    "made in Lab 04 — open that scene and check the rig is there.");
                return false;
            }

            rig.CameraOffset = rig.Origin.CameraFloorOffsetObject != null
                ? rig.Origin.CameraFloorOffsetObject.transform
                : rig.Origin.transform.Find("Camera Offset");

            rig.Camera = rig.Origin.Camera != null
                ? rig.Origin.Camera
                : rig.Origin.GetComponentInChildren<Camera>();

            if (rig.CameraOffset == null || rig.Camera == null)
            {
                Report(
                    "The XR Origin is missing its Camera Offset or Main Camera.");
                return false;
            }

            rig.LeftController = rig.CameraOffset.Find("Left Controller");
            rig.RightController = rig.CameraOffset.Find("Right Controller");

            if (rig.LeftController == null || rig.RightController == null)
            {
                Report(
                    "Could not find 'Left Controller' / 'Right Controller' under Camera Offset.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Section 1f: stand the rig on the floor. Y must match the floor surface
        /// exactly, or the user spawns buried in it or hovering above it.
        /// </summary>
        private static void PlaceRig(Rig rig, Lab05WorldBuilder.Landmarks marks)
        {
            rig.Origin.transform.SetPositionAndRotation(
                Lab05WorldBuilder.StartPosition, Quaternion.identity);

            // Keep Lab 04's start marker in step with where the rig now begins.
            var startPoint = GameObject.Find("Lab04_VR_StartPoint");
            if (startPoint != null)
                startPoint.transform.position = Lab05WorldBuilder.StartPosition;
        }

        /// <summary>Section 3c-3d.</summary>
        private static void ConfigureCharacterController(Rig rig)
        {
            var controller = rig.Origin.GetComponent<CharacterController>();
            if (controller == null)
                controller = rig.Origin.gameObject.AddComponent<CharacterController>();

            controller.slopeLimit = SlopeLimit;
            controller.stepOffset = StepOffset;
            controller.skinWidth = SkinWidth;
            controller.minMoveDistance = MinMoveDistance;
            controller.radius = BodyRadius;
            controller.height = BodyHeight;
            controller.center = new Vector3(0f, BodyCentreY, 0f);
            controller.enableOverlapRecovery = true;
        }

        // =========================================================== locomotion

        private sealed class Loco
        {
            public GameObject Root;
            public LocomotionMediator Mediator;
            public XRBodyTransformer BodyTransformer;
            public DynamicMoveProvider Move;
            public SnapTurnProvider SnapTurn;
            public ContinuousTurnProvider ContinuousTurn;
            public GravityProvider Gravity;
            public JumpProvider Jump;
            public TeleportationProvider Teleportation;
        }

        /// <summary>Sections 3-7: the Locomotion object and one child per provider.</summary>
        private static Loco BuildLocomotion(Rig rig)
        {
            var loco = new Loco();

            Transform existing = rig.Origin.transform.Find("Locomotion");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            loco.Root = new GameObject("Locomotion");
            loco.Root.transform.SetParent(rig.Origin.transform, false);

            // --- Section 3: mediator + body transformer -----------------------
            loco.Mediator = loco.Root.AddComponent<LocomotionMediator>();
            loco.BodyTransformer = loco.Root.GetComponent<XRBodyTransformer>();
            if (loco.BodyTransformer == null)
                loco.BodyTransformer = loco.Root.AddComponent<XRBodyTransformer>();

            loco.BodyTransformer.xrOrigin = rig.Origin;
            loco.BodyTransformer.useCharacterControllerIfExists = true;

            // --- Section 4: continuous movement --------------------------------
            var moveGo = Child(loco.Root.transform, "Move");
            loco.Move = moveGo.AddComponent<DynamicMoveProvider>();
            ApplyPreset("XRI Default Dynamic Move", loco.Move);

            loco.Move.mediator = loco.Mediator;
            loco.Move.moveSpeed = MoveSpeed;
            loco.Move.enableStrafe = true;
            loco.Move.forwardSource = rig.Camera.transform;
            loco.Move.headTransform = rig.Camera.transform;
            loco.Move.leftControllerTransform = rig.LeftController;
            loco.Move.rightControllerTransform = rig.RightController;
            // Section 4f: pushing forward moves you where you are looking.
            loco.Move.leftHandMovementDirection = DynamicMoveProvider.MovementDirection.HeadRelative;
            loco.Move.rightHandMovementDirection = DynamicMoveProvider.MovementDirection.HeadRelative;

            BindValue(loco.Move.leftHandMoveInput, "XRI Left Locomotion", "Move");
            BindValue(loco.Move.rightHandMoveInput, "XRI Right Locomotion", "Move");

            // --- Section 5: turning ---------------------------------------------
            var turnGo = Child(loco.Root.transform, "Turn");

            loco.SnapTurn = turnGo.AddComponent<SnapTurnProvider>();
            ApplyPreset("XRI Default Snap Turn", loco.SnapTurn);
            loco.SnapTurn.mediator = loco.Mediator;
            loco.SnapTurn.turnAmount = SnapTurnAmount;
            loco.SnapTurn.enableTurnLeftRight = true;
            BindValue(loco.SnapTurn.leftHandTurnInput, "XRI Left Locomotion", "Snap Turn");
            BindValue(loco.SnapTurn.rightHandTurnInput, "XRI Right Locomotion", "Snap Turn");

            loco.ContinuousTurn = turnGo.AddComponent<ContinuousTurnProvider>();
            ApplyPreset("XRI Default Continuous Turn", loco.ContinuousTurn);
            loco.ContinuousTurn.mediator = loco.Mediator;
            loco.ContinuousTurn.turnSpeed = ContinuousTurnSpeed;
            loco.ContinuousTurn.enableTurnLeftRight = true;
            BindValue(loco.ContinuousTurn.leftHandTurnInput, "XRI Left Locomotion", "Turn");
            BindValue(loco.ContinuousTurn.rightHandTurnInput, "XRI Right Locomotion", "Turn");

            // Section 5g: both stay enabled. The Controller Input Action Manager
            // decides which one is live, with snap turn as the default.
            loco.SnapTurn.enabled = true;
            loco.ContinuousTurn.enabled = true;

            // --- Section 6: gravity and jumping ----------------------------------
            var gravityGo = Child(loco.Root.transform, "Gravity");
            loco.Gravity = gravityGo.AddComponent<GravityProvider>();
            loco.Gravity.mediator = loco.Mediator;
            loco.Gravity.useGravity = true;
            // Section 6b: the grounded sphere cast must not see the user's own body.
            // Default + TransparentFX + Water + UI, which excludes Ignore Raycast.
            loco.Gravity.sphereCastLayerMask = (1 << 0) | (1 << 1) | (1 << 4) | (1 << 5);

            var jumpGo = Child(loco.Root.transform, "Jump");
            loco.Jump = jumpGo.AddComponent<JumpProvider>();
            loco.Jump.mediator = loco.Mediator;
            loco.Jump.jumpHeight = JumpHeight;
            BindButton(loco.Jump.jumpInput, "XRI Right Locomotion", "Jump");

            // --- Section 7: teleportation provider --------------------------------
            var teleportGo = Child(loco.Root.transform, "Teleportation");
            loco.Teleportation = teleportGo.AddComponent<TeleportationProvider>();
            loco.Teleportation.mediator = loco.Mediator;

            return loco;
        }

        /// <summary>Section 6b: layers, so the grounded check ignores the user's own body.</summary>
        private static void ApplyLayers(Rig rig, Loco loco)
        {
            if (IgnoreRaycastLayer < 0)
            {
                Debug.LogWarning("[Lab 05] No 'Ignore Raycast' layer in this project; skipping layer setup.");
                return;
            }

            // XR Origin: this object only. The controllers and interactors keep theirs.
            rig.Origin.gameObject.layer = IgnoreRaycastLayer;

            // Locomotion: this object and every provider under it.
            SetLayerRecursive(loco.Root.transform, IgnoreRaycastLayer);
        }

        private static void SetLayerRecursive(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
                SetLayerRecursive(child, layer);
        }

        // ================================================= teleport interactors

        private sealed class TeleportPair
        {
            public XRRayInteractor Left;
            public XRRayInteractor Right;
        }

        /// <summary>Section 7b-7c.</summary>
        private static TeleportPair AddTeleportInteractors(Rig rig)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TeleportInteractorPrefab);
            if (prefab == null)
            {
                Debug.LogError($"[Lab 05] Teleport Interactor prefab not found at {TeleportInteractorPrefab}");
                return new TeleportPair();
            }

            return new TeleportPair
            {
                Left = AddTeleportInteractor(rig.LeftController, prefab, InteractorHandedness.Left,
                                             "XRI Left Locomotion"),
                Right = AddTeleportInteractor(rig.RightController, prefab, InteractorHandedness.Right,
                                              "XRI Right Locomotion")
            };
        }

        private static XRRayInteractor AddTeleportInteractor(Transform hand, GameObject prefab,
                                                            InteractorHandedness handedness, string map)
        {
            Transform existing = hand.Find("Teleport Interactor");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hand);
            instance.name = "Teleport Interactor";

            // Section 7b: nudge the ray origin back and down to the controller tip.
            instance.transform.localPosition = new Vector3(0f, -0.02f, -0.035f);
            instance.transform.localRotation = Quaternion.identity;

            var ray = instance.GetComponent<XRRayInteractor>();
            if (ray != null)
            {
                ray.handedness = handedness;
                // Section 7c: each hand must aim with its own Teleport Mode action.
                BindButton(ray.selectInput, map, "Teleport Mode");
            }

            return ray;
        }

        // ===================================================== controller roles

        private sealed class Managers
        {
            public ControllerInputActionManager Left;
            public ControllerInputActionManager Right;
        }

        /// <summary>
        /// Section 8: one Controller Input Action Manager per hand. This is what makes
        /// the left stick move and the right stick turn/teleport, instead of both
        /// doing everything at once.
        /// </summary>
        private static Managers ConfigureControllers(Rig rig, TeleportPair teleport)
        {
            return new Managers
            {
                Left = ConfigureController(rig.LeftController,
                    "XRI Default Left Controller InputActionManager",
                    "Left_NearFarInteractor", teleport.Left,
                    smoothMotion: true, smoothTurn: false),

                Right = ConfigureController(rig.RightController,
                    "XRI Default Right Controller InputActionManager",
                    "Right_NearFarInteractor", teleport.Right,
                    // Section 8d/8e: the right stick snap-turns and teleports.
                    smoothMotion: false, smoothTurn: false)
            };
        }

        private static ControllerInputActionManager ConfigureController(
            Transform hand, string presetName, string nearFarName,
            XRRayInteractor teleportInteractor, bool smoothMotion, bool smoothTurn)
        {
            var manager = hand.GetComponent<ControllerInputActionManager>();
            if (manager == null)
                manager = hand.gameObject.AddComponent<ControllerInputActionManager>();

            ApplyPreset(presetName, manager);

            manager.smoothMotionEnabled = smoothMotion;
            manager.smoothTurnEnabled = smoothTurn;

            // nearFarInteractor / teleportInteractor are serialized but have no public
            // setters, so they are assigned through SerializedObject.
            NearFarInteractor nearFar = hand.GetComponentsInChildren<NearFarInteractor>(true)
                .FirstOrDefault(n => n.name == nearFarName)
                ?? hand.GetComponentInChildren<NearFarInteractor>(true);

            var so = new SerializedObject(manager);
            so.FindProperty("m_NearFarInteractor").objectReferenceValue = nearFar;
            so.FindProperty("m_TeleportInteractor").objectReferenceValue = teleportInteractor;
            // Section 8b: Ray Interactor stays empty; the Near-Far interactor replaces it.
            so.FindProperty("m_RayInteractor").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            return manager;
        }

        // ====================================================== teleport targets

        /// <summary>
        /// Section 9a-9c plus the lab task: the terrace floor and the Lab 04 terrain
        /// both become teleportable surfaces.
        /// </summary>
        private static void AddTeleportationAreas(Loco loco, Lab05WorldBuilder.Landmarks marks)
        {
            if (marks.Floor != null)
                MakeTeleportArea(marks.Floor.gameObject, loco.Teleportation);

            // Lab task: the terrain's own TerrainCollider is used for the raycast.
            // Resolved through the world builder so this picks the terrain that
            // actually has data, not the empty duplicate Lab 04 left behind.
            Terrain terrain = Lab05WorldBuilder.ResolveTerrain();

            if (terrain != null)
                MakeTeleportArea(terrain.gameObject, loco.Teleportation);
            else
                Debug.LogWarning("[Lab 05] No terrain found; skipped the terrain teleportation area.");
        }

        private static TeleportationArea MakeTeleportArea(GameObject target, TeleportationProvider provider)
        {
            var area = target.GetComponent<TeleportationArea>();
            if (area == null)
                area = target.AddComponent<TeleportationArea>();

            area.interactionLayers = InteractionLayerMask.GetMask(TeleportLayerName);
            area.teleportationProvider = provider;
            area.matchOrientation = MatchOrientation.WorldSpaceUp;
            area.teleportTrigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;

            return area;
        }

        /// <summary>
        /// Section 9e-9i plus the lab task. Five anchors: the handout's three, plus one
        /// on the vista tower that nothing but teleportation can reach, plus one that
        /// links back to the Lab 04 physics zone.
        /// </summary>
        private static void AddAnchors(Loco loco, Lab05WorldBuilder.Landmarks marks)
        {
            Transform existing = Lab05WorldBuilder.TerraceCentre != Vector2.zero
                ? FindRoot("Lab05_Anchors")
                : null;
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject("Lab05_Anchors");

            // 1. On top of the tall platform: the handout's hand-made anchor.
            //    Target Up And Forward, turned to face the start pad.
            if (marks.PlatformTop != null)
            {
                CreateAnchor(root.transform, "Anchor_01_Platform",
                    marks.PlatformTop.position,
                    LookFrom(marks.PlatformTop.position, marks.Centre),
                    loco.Teleportation, MatchOrientation.TargetUpAndForward);
            }

            // 2. On the ledge, reachable by walking the ramp or by teleport.
            //    Section 9h asks for the ready-made Starter Assets visual here, so
            //    this one anchor uses that prefab rather than the custom beacon pad.
            if (marks.Ledge != null)
            {
                Vector3 top = marks.Ledge.position + Vector3.up * 0.5f;
                CreateAnchor(root.transform, "Anchor_02_Ledge", top,
                    LookFrom(top, marks.Centre), loco.Teleportation,
                    MatchOrientation.TargetUpAndForward, useStarterAssetsVisual: true);
            }

            // 3. On the floor near the walls: the handout's duplicated anchor.
            if (marks.WallAlcove != null)
            {
                Vector3 p = marks.WallAlcove.position;
                CreateAnchor(root.transform, "Anchor_03_Alcove", p,
                    Quaternion.identity, loco.Teleportation, MatchOrientation.WorldSpaceUp);
            }

            // 4. Lab task: an elevated deck with no ramp and no stair.
            if (marks.TowerDeck != null)
            {
                Vector3 p = marks.TowerDeck.position;
                CreateAnchor(root.transform, "Anchor_04_VistaTower", p,
                    LookFrom(p, marks.Centre), loco.Teleportation,
                    MatchOrientation.TargetUpAndForward);
            }

            // 5. Back to Lab 04's physics zone, so the two labs form one world.
            var physicsZone = GameObject.Find("Lab04_PhysicsZone");
            if (physicsZone != null)
            {
                Vector3 p = physicsZone.transform.position + new Vector3(0f, 0.45f, -3.2f);
                CreateAnchor(root.transform, "Anchor_05_PhysicsZone", p,
                    LookFrom(p, physicsZone.transform.position), loco.Teleportation,
                    MatchOrientation.TargetUpAndForward);
            }
        }

        private static GameObject CreateAnchor(Transform parent, string name, Vector3 position,
                                               Quaternion rotation, TeleportationProvider provider,
                                               MatchOrientation orientation,
                                               bool useStarterAssetsVisual = false)
        {
            GameObject padPrefab = useStarterAssetsVisual
                ? AssetDatabase.LoadAssetAtPath<GameObject>(DemoAnchorPrefab)
                : Lab05Assets.Prefab(Lab05Assets.PrefabAnchorPad);

            if (padPrefab == null)
                padPrefab = Lab05Assets.Prefab(Lab05Assets.PrefabAnchorPad);

            GameObject go = padPrefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(padPrefab, parent)
                : new GameObject(name);

            go.name = name;
            go.transform.SetPositionAndRotation(position, rotation);
            if (go.transform.parent != parent)
                go.transform.SetParent(parent, true);

            // The pad prefab ships without a teleport component on purpose: the anchor
            // needs a scene reference to the provider, which a prefab cannot hold.
            var anchor = go.GetComponent<TeleportationAnchor>();
            if (anchor == null)
                anchor = go.AddComponent<TeleportationAnchor>();

            anchor.interactionLayers = InteractionLayerMask.GetMask(TeleportLayerName);
            anchor.teleportationProvider = provider;
            anchor.matchOrientation = orientation;
            anchor.teleportTrigger = BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;
            // Section 9f: the anchor transform is the pad itself, so the user lands
            // centred on it rather than at the parent's origin.
            anchor.teleportAnchorTransform = go.transform;

            if (go.GetComponent<Collider>() == null)
            {
                var collider = go.AddComponent<BoxCollider>();
                collider.size = new Vector3(1.44f, 0.09f, 1.44f);
                collider.center = new Vector3(0f, 0.045f, 0f);
            }

            return go;
        }

        /// <summary>A yaw-only rotation pointing <paramref name="from"/> at <paramref name="target"/>.</summary>
        private static Quaternion LookFrom(Vector3 from, Vector3 target)
        {
            Vector3 direction = target - from;
            direction.y = 0f;
            return direction.sqrMagnitude < 1e-4f
                ? Quaternion.identity
                : Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        // ============================================== comfort / telemetry / UI

        /// <summary>
        /// The tunnelling vignette from the Starter Assets, driven by the move and
        /// continuous-turn providers. This is the comfort mechanism Section 2 of the
        /// handout describes: narrowing peripheral vision during smooth motion is what
        /// stops continuous locomotion from causing sickness.
        ///
        /// Snap turn is deliberately left out -- it shows no motion, so there is
        /// nothing to mask.
        /// </summary>
        private static void AddComfortVignette(Rig rig, Loco loco)
        {
            Transform existing = rig.CameraOffset.Find("TunnelingVignette");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VignettePrefab);
            if (prefab == null)
            {
                Debug.LogWarning("[Lab 05] Tunneling vignette prefab not found; skipping comfort vignette.");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rig.Camera.transform);
            instance.name = "TunnelingVignette";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var controller = instance.GetComponent<TunnelingVignetteController>();
            if (controller == null)
                return;

            // Outside Play Mode nothing drives the vignette material, so it keeps
            // whatever aperture was last authored -- which renders as black lobes
            // across the top of the view in the editor and in any camera capture.
            // Force it fully open (aperture 1 = no vignette) as the resting state.
            var vignetteRenderer = instance.GetComponentInChildren<MeshRenderer>(true);
            if (vignetteRenderer != null && vignetteRenderer.sharedMaterial != null)
            {
                Material material = vignetteRenderer.sharedMaterial;
                if (material.HasProperty("_ApertureSize"))
                    material.SetFloat("_ApertureSize", 1f);
                if (material.HasProperty("_FeatheringEffect"))
                    material.SetFloat("_FeatheringEffect", 0f);
                EditorUtility.SetDirty(material);
            }

            controller.locomotionVignetteProviders = new List<LocomotionVignetteProvider>
            {
                new LocomotionVignetteProvider
                {
                    locomotionProvider = loco.Move,
                    enabled = true,
                    overrideDefaultParameters = true,
                    overrideParameters = new VignetteParameters
                    {
                        apertureSize = 0.70f,
                        featheringEffect = 0.30f,
                        easeInTime = 0.22f,
                        easeOutTime = 0.35f,
                        easeOutDelayTime = 0.10f,
                        vignetteColor = Color.black,
                        vignetteColorBlend = Color.black
                    }
                },
                new LocomotionVignetteProvider
                {
                    locomotionProvider = loco.ContinuousTurn,
                    enabled = true,
                    overrideDefaultParameters = true,
                    overrideParameters = new VignetteParameters
                    {
                        // Tighter during a turn: rotation is the worst offender.
                        apertureSize = 0.58f,
                        featheringEffect = 0.35f,
                        easeInTime = 0.12f,
                        easeOutTime = 0.28f,
                        vignetteColor = Color.black,
                        vignetteColorBlend = Color.black
                    }
                }
            };

            EditorUtility.SetDirty(controller);
        }

        private static void AddTelemetry(Rig rig, Loco loco, Managers managers)
        {
            var telemetry = loco.Root.GetComponent<LocomotionTelemetry>();
            if (telemetry == null)
                telemetry = loco.Root.AddComponent<LocomotionTelemetry>();

            telemetry.Bind(rig.Origin.transform, managers.Left, managers.Right);

            // Identity goes on the same object so the HUD finds it with
            // GetComponentInParent and the name is on screen for the whole recording.
            if (loco.Root.GetComponent<LabIdentity>() == null)
                loco.Root.AddComponent<LabIdentity>();

            if (loco.Root.GetComponent<LocomotionHUD>() == null)
                loco.Root.AddComponent<LocomotionHUD>();
        }

        /// <summary>
        /// A disabled showcase camera with saved viewpoints, for capturing the figures
        /// the report needs without having to fly the Scene view by hand each time.
        /// </summary>
        private static void AddShowcaseViews(Lab05WorldBuilder.Landmarks marks)
        {
            Transform existing = FindRoot("Lab05_Showcase");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject("Lab05_Showcase");
            var cameraGo = new GameObject("ShowcaseCamera");
            cameraGo.transform.SetParent(root.transform, false);

            var camera = cameraGo.AddComponent<Camera>();
            camera.depth = 10f;             // draws over the rig camera while active
            camera.farClipPlane = 600f;
            camera.allowHDR = true;
            cameraGo.SetActive(false);      // never on unless explicitly toggled

            Vector3 c = marks.Centre;
            var views = new[]
            {
                View("01 Terrace overview", c + new Vector3(-6f, 17f, -34f), new Vector3(27f, 18f, 0f), 55f),
                View("02 Start pad", c + new Vector3(0f, 2.4f, -16f), new Vector3(6f, 0f, 0f), 62f),
                View("03 Ramp and ledge", c + new Vector3(-20f, 5.5f, -12f), new Vector3(14f, 52f, 0f), 58f),
                View("04 Tall platform", c + new Vector3(19f, 6.5f, -12f), new Vector3(16f, -42f, 0f), 58f),
                View("05 Wall alcove", c + new Vector3(0f, 4.5f, -6f), new Vector3(12f, 0f, 0f), 64f),
                View("06 Vista tower", c + new Vector3(30f, 9f, -14f), new Vector3(4f, 48f, 0f), 50f),
                View("07 World wide", c + new Vector3(0f, 48f, -78f), new Vector3(28f, 12f, 0f), 60f),
                View("08 Golden hour hero", c + new Vector3(-26f, 9f, -30f), new Vector3(8f, 38f, 0f), 46f)
            };

            var showcase = root.AddComponent<ShowcaseViews>();
            showcase.SetViewpoints(views, camera);
        }

        private static ShowcaseViews.Viewpoint View(string name, Vector3 position, Vector3 euler, float fov)
        {
            return new ShowcaseViews.Viewpoint
            {
                name = name,
                position = position,
                eulerAngles = euler,
                fieldOfView = fov
            };
        }

        // =============================================================== helpers

        /// <summary>Shows a dialog, or logs an error when running unattended.</summary>
        private static void Report(string message)
        {
            if (Silent)
                Debug.LogError("[Lab 05] " + message);
            else
                EditorUtility.DisplayDialog("Lab 05", message, "OK");
        }

        /// <summary>
        /// Deletes any root object named TEMP_*. These get created when inspecting the
        /// scene (a throwaway camera to render a view from, say) and would otherwise
        /// be saved into the scene and committed.
        /// </summary>
        private static void RemoveScratchObjects()
        {
            var doomed = SceneManager.GetActiveScene().GetRootGameObjects()
                .Where(go => go.name.StartsWith("TEMP_", System.StringComparison.Ordinal))
                .ToList();

            foreach (GameObject go in doomed)
            {
                Debug.Log($"[Lab 05] Removing scratch object '{go.name}'.");
                Object.DestroyImmediate(go);
            }
        }

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Transform FindRoot(string name)
        {
            foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == name)
                    return go.transform;
            }
            return null;
        }

        private static Light FindSun()
        {
            Light best = null;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional)
                    continue;
                if (best == null || light.intensity > best.intensity)
                    best = light;
            }
            return best;
        }

        /// <summary>
        /// Applies one of the Starter Assets presets, which is how the handout asks for
        /// these components to be set up. Using the real preset asset means the input
        /// action references come from the same source the handout points at, rather
        /// than being re-derived here and drifting from it.
        /// </summary>
        private static void ApplyPreset(string presetName, Object target)
        {
            var preset = AssetDatabase.LoadAssetAtPath<Preset>($"{PresetFolder}/{presetName}.preset");
            if (preset == null)
            {
                Debug.LogWarning($"[Lab 05] Preset '{presetName}' not found; falling back to explicit values.");
                return;
            }

            if (!preset.CanBeAppliedTo(target))
            {
                Debug.LogWarning($"[Lab 05] Preset '{presetName}' does not match {target.GetType().Name}.");
                return;
            }

            preset.ApplyTo(target);
        }

        private static InputActionReference FindAction(string mapName, string actionName)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(XriActions))
            {
                if (asset is InputActionReference reference &&
                    reference.action != null &&
                    reference.action.actionMap != null &&
                    reference.action.actionMap.name == mapName &&
                    reference.action.name == actionName)
                {
                    return reference;
                }
            }

            Debug.LogWarning($"[Lab 05] Input action '{mapName}/{actionName}' not found in {XriActions}");
            return null;
        }

        private static void BindValue(XRInputValueReader<Vector2> reader, string map, string action)
        {
            if (reader == null) return;

            InputActionReference reference = FindAction(map, action);
            if (reference == null) return;

            reader.inputSourceMode = XRInputValueReader.InputSourceMode.InputActionReference;
            reader.inputActionReference = reference;
        }

        private static void BindButton(XRInputButtonReader reader, string map, string action)
        {
            if (reader == null) return;

            InputActionReference reference = FindAction(map, action);
            if (reference == null) return;

            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
            reader.inputActionReferencePerformed = reference;
            reader.inputActionReferenceValue = reference;
        }
    }
}
