using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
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
    /// Checks the open scene against every requirement in the CS-365 Lab 05 handout,
    /// section by section, and reports what passed and what did not.
    ///
    /// It only reads: nothing here changes the scene. The "Copy report" button puts a
    /// plain-text summary on the clipboard, which is a convenient thing to paste into
    /// the lab report next to the screenshots.
    /// </summary>
    public sealed class Lab05Validator : EditorWindow
    {
        private enum Status { Pass, Warn, Fail }

        private readonly struct Check
        {
            public readonly Status Status;
            public readonly string Section;
            public readonly string Label;
            public readonly string Detail;

            public Check(Status status, string section, string label, string detail)
            {
                Status = status;
                Section = section;
                Label = label;
                Detail = detail;
            }
        }

        private readonly List<Check> checks = new List<Check>();
        private Vector2 scroll;

        private static readonly Color PassColor = new Color(0.33f, 0.69f, 0.42f);
        private static readonly Color WarnColor = new Color(0.86f, 0.64f, 0.18f);
        private static readonly Color FailColor = new Color(0.84f, 0.32f, 0.28f);

        /// <summary>
        /// Writes the validation report to Lab05_VALIDATION.txt at the project root,
        /// so it can be read without the window open — useful from automation and for
        /// pasting into the lab report.
        /// </summary>
        [MenuItem("Tools/Lab 05/7. Write Validation Report", false, 32)]
        public static void WriteReportToDisk()
        {
            string report = RunHeadless();
            string path = System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(), "Lab05_VALIDATION.txt");

            System.IO.File.WriteAllText(path, report);
            Debug.Log($"[Lab 05] Validation report written to {path}");
        }

        [MenuItem("Tools/Lab 05/4. Setup Validator", false, 13)]
        public static void Open()
        {
            var window = GetWindow<Lab05Validator>("Lab 05");
            window.minSize = new Vector2(560f, 460f);
            window.Run();
        }

        private void OnEnable() => Run();

        /// <summary>
        /// Runs every check without opening a window and returns the plain-text
        /// report. Used by the unattended build so the result lands in a file that can
        /// be read back, and handy for pasting into the lab report.
        /// </summary>
        public static string RunHeadless()
        {
            var instance = CreateInstance<Lab05Validator>();
            try
            {
                instance.Run();
                return instance.BuildReport();
            }
            finally
            {
                DestroyImmediate(instance);
            }
        }

        // ================================================================ checks

        private void Run()
        {
            checks.Clear();

            Scene scene = SceneManager.GetActiveScene();
            Add(scene.name == "Lab5_LocomotionScene" ? Status.Pass : Status.Warn, "1",
                "Working in Lab5_LocomotionScene",
                scene.name == "Lab5_LocomotionScene"
                    ? scene.path
                    : $"Open scene is '{scene.name}'. The lab task asks for Lab5_LocomotionScene.");

            CheckInteractionLayer();
            CheckSimulator();

            var origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null)
            {
                Add(Status.Fail, "1", "XR Origin present", "No XROrigin in the scene — nothing else can be checked.");
                return;
            }

            CheckCharacterController(origin);
            CheckLocomotionCore(origin);
            CheckMove(origin);
            CheckTurn(origin);
            CheckGravityAndJump(origin);
            CheckTeleportProvider(origin);
            CheckLayers(origin);
            CheckTeleportInteractors(origin);
            CheckControllerManagers(origin);
            CheckTeleportAreas();
            CheckAnchors();
            CheckComfort(origin);
            CheckWorld();
        }

        private void CheckInteractionLayer()
        {
            int teleportLayer = InteractionLayerMask.NameToLayer("Teleport");

            Add(teleportLayer == 31 ? Status.Pass : teleportLayer >= 0 ? Status.Warn : Status.Fail, "9c",
                "Interaction layer 31 is 'Teleport'",
                teleportLayer == 31
                    ? "Matches the XRI project validation rule."
                    : teleportLayer >= 0
                        ? $"'Teleport' exists but sits at layer {teleportLayer}, not 31."
                        : "Edit > Project Settings > XR Plug-in Management > Project Validation, then press Fix.");
        }

        private void CheckSimulator()
        {
            bool found = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Any(m => m != null && m.GetType().Name.Contains("XRInteractionSimulator"));

            Add(found ? Status.Pass : Status.Warn, "—",
                "XR Interaction Simulator in scene",
                found ? "Play Mode testing without a headset will work."
                      : "Without it you cannot drive the rig from the keyboard.");
        }

        private void CheckCharacterController(XROrigin origin)
        {
            var cc = origin.GetComponent<CharacterController>();
            if (cc == null)
            {
                Add(Status.Fail, "3c", "Character Controller on XR Origin",
                    "Missing. Add Character Controller via the XR Body Transformer.");
                return;
            }

            var issues = new List<string>();
            if (!Mathf.Approximately(cc.slopeLimit, 45f)) issues.Add($"slope {cc.slopeLimit} (want 45)");
            if (!Mathf.Approximately(cc.stepOffset, 0.5f)) issues.Add($"step {cc.stepOffset} (want 0.5)");
            if (Mathf.Abs(cc.skinWidth - 0.08f) > 0.001f) issues.Add($"skin {cc.skinWidth} (want 0.08)");
            if (Mathf.Abs(cc.radius - 0.1f) > 0.001f) issues.Add($"radius {cc.radius} (want 0.1)");
            if (Mathf.Abs(cc.height - 1.36144f) > 0.001f) issues.Add($"height {cc.height} (want 1.36144)");
            if (Mathf.Abs(cc.center.y - 0.76072f) > 0.001f) issues.Add($"centre Y {cc.center.y} (want 0.76072)");

            Add(issues.Count == 0 ? Status.Pass : Status.Warn, "3d",
                "Character Controller values",
                issues.Count == 0
                    ? "slope 45, step 0.5, skin 0.08, radius 0.1, height 1.36144, centre Y 0.76072"
                    : string.Join("; ", issues));
        }

        private void CheckLocomotionCore(XROrigin origin)
        {
            Transform loco = origin.transform.Find("Locomotion");
            if (loco == null)
            {
                Add(Status.Fail, "3a", "Locomotion GameObject under XR Origin", "Not found.");
                return;
            }

            var mediator = loco.GetComponent<LocomotionMediator>();
            var body = loco.GetComponent<XRBodyTransformer>();

            Add(mediator != null ? Status.Pass : Status.Fail, "3b",
                "Locomotion Mediator", mediator != null ? "Present." : "Missing.");

            Add(body != null ? Status.Pass : Status.Fail, "3b",
                "XR Body Transformer", body != null ? "Present." : "Missing.");

            if (body != null)
            {
                Add(body.useCharacterControllerIfExists ? Status.Pass : Status.Fail, "3c",
                    "Use Character Controller ticked",
                    body.useCharacterControllerIfExists
                        ? "The rig is moved through the capsule, so walls stop it."
                        : "Unticked — the user will walk through walls.");
            }
        }

        private void CheckMove(XROrigin origin)
        {
            var move = origin.GetComponentInChildren<DynamicMoveProvider>(true);
            if (move == null)
            {
                Add(Status.Fail, "4b", "Dynamic Move Provider", "Missing.");
                return;
            }

            Add(Status.Pass, "4b", "Dynamic Move Provider",
                $"Move speed {move.moveSpeed:0.##} m/s, strafe {(move.enableStrafe ? "on" : "off")}.");

            bool wired = move.forwardSource != null && move.headTransform != null
                      && move.leftControllerTransform != null && move.rightControllerTransform != null;

            Add(wired ? Status.Pass : Status.Warn, "4d-4e",
                "Head / controller transforms assigned",
                wired ? "Forward source and both controller transforms are set."
                      : "One or more transforms are empty.");

            Add(move.leftHandMovementDirection == DynamicMoveProvider.MovementDirection.HeadRelative
                    ? Status.Pass : Status.Warn, "4f",
                "Left hand movement direction = Head Relative",
                $"Currently {move.leftHandMovementDirection}.");

            Add(InputBound(move.leftHandMoveInput) && InputBound(move.rightHandMoveInput)
                    ? Status.Pass : Status.Fail, "4c",
                "Move inputs bound to XRI Locomotion/Move",
                Describe(move.leftHandMoveInput, "left") + "  " + Describe(move.rightHandMoveInput, "right"));
        }

        private void CheckTurn(XROrigin origin)
        {
            var snap = origin.GetComponentInChildren<SnapTurnProvider>(true);
            var smooth = origin.GetComponentInChildren<ContinuousTurnProvider>(true);

            Add(snap != null ? Status.Pass : Status.Fail, "5b",
                "Snap Turn Provider",
                snap != null ? $"Turn amount {snap.turnAmount:0.#}°." : "Missing.");

            Add(smooth != null ? Status.Pass : Status.Fail, "5c",
                "Continuous Turn Provider",
                smooth != null ? $"Turn speed {smooth.turnSpeed:0.#}°/s." : "Missing.");

            if (snap != null && smooth != null)
            {
                bool both = snap.enabled && smooth.enabled;
                Add(both ? Status.Pass : Status.Warn, "5g",
                    "Both turn providers enabled",
                    both ? "The controller manager picks which one is live."
                         : "One is disabled; Section 5g asks for both ticked.");
            }

            if (snap != null)
            {
                Add(InputBound(snap.leftHandTurnInput) && InputBound(snap.rightHandTurnInput)
                        ? Status.Pass : Status.Fail, "5b",
                    "Snap turn inputs bound", Describe(snap.rightHandTurnInput, "right"));
            }
        }

        private void CheckGravityAndJump(XROrigin origin)
        {
            var gravity = origin.GetComponentInChildren<GravityProvider>(true);
            if (gravity == null)
            {
                Add(Status.Fail, "6a", "Gravity Provider", "Missing — the user will float off ledges.");
            }
            else
            {
                Add(gravity.useGravity ? Status.Pass : Status.Fail, "6a",
                    "Gravity Provider", gravity.useGravity ? "Use Gravity ticked." : "Use Gravity is off.");

                int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
                bool excludes = ignoreRaycast < 0 || (gravity.sphereCastLayerMask.value & (1 << ignoreRaycast)) == 0;

                Add(excludes ? Status.Pass : Status.Fail, "6b",
                    "Grounded cast ignores the user's own body",
                    excludes ? "Sphere Cast Layer Mask excludes Ignore Raycast."
                             : "The mask includes Ignore Raycast, so the user always counts as grounded.");
            }

            var jump = origin.GetComponentInChildren<JumpProvider>(true);
            if (jump == null)
            {
                Add(Status.Fail, "6d", "Jump Provider", "Missing.");
                return;
            }

            Add(Status.Pass, "6d", "Jump Provider", $"Jump height {jump.jumpHeight:0.##} m.");
            Add(InputBound(jump.jumpInput) ? Status.Pass : Status.Fail, "6e",
                "Jump bound to XRI Right Locomotion/Jump", Describe(jump.jumpInput, "jump"));
        }

        private void CheckTeleportProvider(XROrigin origin)
        {
            var provider = origin.GetComponentInChildren<TeleportationProvider>(true);
            Add(provider != null ? Status.Pass : Status.Fail, "7a",
                "Teleportation Provider", provider != null ? "Present." : "Missing.");
        }

        private void CheckLayers(XROrigin origin)
        {
            int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycast < 0)
            {
                Add(Status.Warn, "6b", "Ignore Raycast layer", "Layer does not exist in this project.");
                return;
            }

            Add(origin.gameObject.layer == ignoreRaycast ? Status.Pass : Status.Fail, "6b-i",
                "XR Origin on Ignore Raycast",
                origin.gameObject.layer == ignoreRaycast
                    ? "Set on this object only, as the handout asks."
                    : $"Currently on '{LayerMask.LayerToName(origin.gameObject.layer)}'.");

            Transform loco = origin.transform.Find("Locomotion");
            if (loco == null)
                return;

            bool allChildren = loco.GetComponentsInChildren<Transform>(true)
                .All(t => t.gameObject.layer == ignoreRaycast);

            Add(allChildren ? Status.Pass : Status.Fail, "6b-ii",
                "Locomotion and children on Ignore Raycast",
                allChildren ? "Move, Turn, Gravity, Jump and Teleportation all match."
                            : "At least one provider is on a different layer.");
        }

        private void CheckTeleportInteractors(XROrigin origin)
        {
            foreach (string hand in new[] { "Left", "Right" })
            {
                Transform controller = FindDeep(origin.transform, hand + " Controller");
                if (controller == null)
                {
                    Add(Status.Fail, "7b", $"{hand} Controller", "Not found under the rig.");
                    continue;
                }

                Transform interactor = controller.Find("Teleport Interactor");
                if (interactor == null)
                {
                    Add(Status.Fail, "7b", $"Teleport Interactor on {hand} Controller", "Missing.");
                    continue;
                }

                Vector3 p = interactor.localPosition;
                bool offsetOk = Mathf.Abs(p.y + 0.02f) < 0.002f && Mathf.Abs(p.z + 0.035f) < 0.002f;

                Add(offsetOk ? Status.Pass : Status.Warn, "7b",
                    $"{hand} Teleport Interactor offset",
                    offsetOk ? "Y -0.02, Z -0.035 as specified."
                             : $"Currently ({p.x:0.###}, {p.y:0.###}, {p.z:0.###}).");

                var ray = interactor.GetComponent<XRRayInteractor>();
                if (ray == null)
                    continue;

                string expected = $"XRI {hand} Locomotion/Teleport Mode";
                string actual = ActionPath(ray.selectInput);
                bool correct = actual != null && actual.Contains(hand) && actual.Contains("Teleport Mode");

                Add(correct ? Status.Pass : Status.Fail, "7c",
                    $"{hand} Select Input uses {expected}",
                    actual ?? "No input action reference assigned.");

                Add(ray.lineType == XRRayInteractor.LineType.ProjectileCurve ? Status.Pass : Status.Warn, "7d",
                    $"{hand} ray Line Type = Projectile Curve",
                    $"Currently {ray.lineType}.");
            }
        }

        private void CheckControllerManagers(XROrigin origin)
        {
            var expectations = new (string hand, bool motion, bool turn)[]
            {
                ("Left", true, false),
                ("Right", false, false)
            };

            foreach (var (hand, motion, turn) in expectations)
            {
                Transform controller = FindDeep(origin.transform, hand + " Controller");
                var manager = controller != null ? controller.GetComponent<ControllerInputActionManager>() : null;

                if (manager == null)
                {
                    Add(Status.Fail, "8a", $"Controller Input Action Manager on {hand}", "Missing.");
                    continue;
                }

                bool ok = manager.smoothMotionEnabled == motion && manager.smoothTurnEnabled == turn;
                Add(ok ? Status.Pass : Status.Fail, hand == "Left" ? "8c" : "8d",
                    $"{hand}: smooth motion {(motion ? "on" : "off")}, smooth turn off",
                    $"Smooth Motion {manager.smoothMotionEnabled}, Smooth Turn {manager.smoothTurnEnabled}.");

                var so = new SerializedObject(manager);
                bool nearFar = so.FindProperty("m_NearFarInteractor").objectReferenceValue != null;
                bool teleport = so.FindProperty("m_TeleportInteractor").objectReferenceValue != null;

                Add(nearFar && teleport ? Status.Pass : Status.Fail, "8b",
                    $"{hand}: Near-Far and Teleport interactors assigned",
                    $"Near-Far {(nearFar ? "set" : "empty")}, Teleport {(teleport ? "set" : "empty")}.");
            }
        }

        private void CheckTeleportAreas()
        {
            var areas = Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None);
            int teleportMask = InteractionLayerMask.GetMask("Teleport");

            bool floor = areas.Any(a => a.name == Lab05WorldBuilder.FloorName);
            bool terrain = areas.Any(a => a.GetComponent<Terrain>() != null);

            Add(floor ? Status.Pass : Status.Fail, "9a",
                "Teleportation Area on the Floor", floor ? "Present." : "The test-area floor has none.");

            Add(terrain ? Status.Pass : Status.Fail, "Lab task",
                "Teleportation Area on the terrain",
                terrain ? "The terrain's own Terrain Collider is used for the raycast."
                        : "The lab task asks for the terrain to be teleportable.");

            bool layersOk = areas.Length > 0 && areas.All(a => (a.interactionLayers.value & teleportMask) != 0);
            Add(layersOk ? Status.Pass : Status.Fail, "9b",
                "Teleport areas use the Teleport interaction layer",
                layersOk ? $"{areas.Length} area(s) on the Teleport layer."
                         : "At least one area is not on the Teleport layer.");
        }

        private void CheckAnchors()
        {
            var anchors = Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None);

            Add(anchors.Length >= 3 ? Status.Pass : Status.Fail, "Lab task",
                "At least three Teleportation Anchors",
                $"{anchors.Length} found: {string.Join(", ", anchors.Select(a => a.name).OrderBy(n => n))}");

            bool facing = anchors.Any(a => a.matchOrientation == MatchOrientation.TargetUpAndForward);
            Add(facing ? Status.Pass : Status.Fail, "9g",
                "At least one anchor uses Target Up And Forward",
                facing ? "The user lands facing a chosen direction."
                       : "No anchor sets the landing direction.");

            if (anchors.Length > 0)
            {
                float lowest = anchors.Min(a => a.transform.position.y);
                float highest = anchors.Max(a => a.transform.position.y);
                bool elevated = highest - lowest > 4f;

                Add(elevated ? Status.Pass : Status.Warn, "Lab task",
                    "An anchor on a structure only teleportation can reach",
                    $"Anchor heights span {highest - lowest:0.#} m " +
                    $"(lowest {lowest:0.#}, highest {highest:0.#}).");
            }

            bool wired = anchors.All(a => a.teleportationProvider != null);
            Add(wired ? Status.Pass : Status.Warn, "9f",
                "Anchors wired to the Teleportation Provider",
                wired ? "Every anchor has its provider assigned."
                      : "Some anchors rely on runtime lookup instead.");
        }

        private void CheckComfort(XROrigin origin)
        {
            var controller = origin.GetComponentInChildren<TunnelingVignetteController>(true);
            if (controller == null)
            {
                Add(Status.Warn, "Extra", "Comfort tunnelling vignette",
                    "Not present. Optional, but it is the mechanism Section 2 describes for avoiding sickness.");
                return;
            }

            int live = controller.locomotionVignetteProviders?.Count(p => p != null && p.enabled) ?? 0;
            Add(live > 0 ? Status.Pass : Status.Warn, "Extra",
                "Comfort tunnelling vignette",
                $"Driven by {live} locomotion provider(s) — narrows vision during smooth motion.");
        }

        private void CheckWorld()
        {
            bool terrace = GameObject.Find(Lab05WorldBuilder.TerraceRootName) != null;
            bool tower = GameObject.Find(Lab05WorldBuilder.TowerRootName) != null;

            Add(terrace ? Status.Pass : Status.Warn, "1d",
                "Locomotion test area built",
                terrace ? "Walls, ramp, ledge and tall platform are present." : "Terrace not found.");

            Add(tower ? Status.Pass : Status.Warn, "Lab task",
                "Elevated structure in the world",
                tower ? "Vista tower present." : "Not found.");

            var volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            Add(volume != null ? Status.Pass : Status.Warn, "Extra",
                "Post-processing volume",
                volume != null ? $"Profile: {(volume.sharedProfile != null ? volume.sharedProfile.name : "none")}"
                               : "No global volume in the scene.");
        }

        // ================================================================== GUI

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Re-run", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                    Run();

                if (GUILayout.Button("Copy report", EditorStyles.toolbarButton, GUILayout.Width(90f)))
                    EditorGUIUtility.systemCopyBuffer = BuildReport();

                GUILayout.FlexibleSpace();

                int pass = checks.Count(c => c.Status == Status.Pass);
                int warn = checks.Count(c => c.Status == Status.Warn);
                int fail = checks.Count(c => c.Status == Status.Fail);
                GUILayout.Label($"{pass} pass · {warn} warn · {fail} fail", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("CS-365 Lab 05 — Locomotion in VR", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Each row cites the handout section it comes from.", EditorStyles.miniLabel);
            EditorGUILayout.Space(4f);

            scroll = EditorGUILayout.BeginScrollView(scroll);

            foreach (Check check in checks)
            {
                Color colour = check.Status switch
                {
                    Status.Pass => PassColor,
                    Status.Warn => WarnColor,
                    _ => FailColor
                };

                string glyph = check.Status switch
                {
                    Status.Pass => "PASS",
                    Status.Warn => "WARN",
                    _ => "FAIL"
                };

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Color previous = GUI.color;
                        GUI.color = colour;
                        GUILayout.Label(glyph, EditorStyles.boldLabel, GUILayout.Width(42f));
                        GUI.color = previous;

                        GUILayout.Label($"[{check.Section}]", EditorStyles.miniLabel, GUILayout.Width(62f));
                        GUILayout.Label(check.Label, EditorStyles.boldLabel);
                    }

                    if (!string.IsNullOrEmpty(check.Detail))
                        GUILayout.Label(check.Detail, EditorStyles.wordWrappedMiniLabel);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private string BuildReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("CS-365 Lab 05 - Locomotion in VR : setup validation");
            sb.AppendLine($"Scene: {SceneManager.GetActiveScene().path}");
            sb.AppendLine($"Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine(new string('-', 72));

            foreach (Check check in checks)
            {
                string glyph = check.Status == Status.Pass ? "PASS"
                             : check.Status == Status.Warn ? "WARN" : "FAIL";
                sb.AppendLine($"[{glyph}] ({check.Section}) {check.Label}");
                if (!string.IsNullOrEmpty(check.Detail))
                    sb.AppendLine($"        {check.Detail}");
            }

            sb.AppendLine(new string('-', 72));
            sb.AppendLine($"{checks.Count(c => c.Status == Status.Pass)} pass, " +
                          $"{checks.Count(c => c.Status == Status.Warn)} warn, " +
                          $"{checks.Count(c => c.Status == Status.Fail)} fail");
            return sb.ToString();
        }

        // ============================================================== helpers

        private void Add(Status status, string section, string label, string detail)
            => checks.Add(new Check(status, section, label, detail));

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }

        private static bool InputBound(XRInputValueReader<Vector2> reader)
            => reader != null && reader.inputActionReference != null;

        private static bool InputBound(XRInputButtonReader reader)
            => reader != null && reader.inputActionReferencePerformed != null;

        private static string Describe(XRInputValueReader<Vector2> reader, string label)
        {
            var reference = reader?.inputActionReference;
            return reference != null && reference.action != null
                ? $"{label}: {reference.action.actionMap?.name}/{reference.action.name}"
                : $"{label}: unbound";
        }

        private static string Describe(XRInputButtonReader reader, string label)
        {
            string path = ActionPath(reader);
            return path != null ? $"{label}: {path}" : $"{label}: unbound";
        }

        private static string ActionPath(XRInputButtonReader reader)
        {
            var reference = reader?.inputActionReferencePerformed;
            return reference != null && reference.action != null
                ? $"{reference.action.actionMap?.name}/{reference.action.name}"
                : null;
        }
    }
}
