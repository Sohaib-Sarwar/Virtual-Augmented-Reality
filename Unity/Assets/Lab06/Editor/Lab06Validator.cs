using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace Lab06.EditorTools
{
    /// <summary>
    /// Checks the open scene against every requirement in the CS-365 Lab 06 handout.
    ///
    /// The event checks are the interesting ones. Rather than trusting that a binding
    /// was written, each one reads the persistent call back off the component through
    /// <c>GetPersistentEventCount</c> / <c>GetPersistentMethodName</c> — the same data
    /// the Inspector draws — so a row that would show up blank in a screenshot fails
    /// here too.
    ///
    /// Read-only: nothing in this window changes the scene.
    /// </summary>
    public sealed class Lab06Validator : EditorWindow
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
                Status = status; Section = section; Label = label; Detail = detail;
            }
        }

        private readonly List<Check> checks = new List<Check>();
        private Vector2 scroll;

        private static readonly Color PassColor = new Color(0.33f, 0.69f, 0.42f);
        private static readonly Color WarnColor = new Color(0.86f, 0.64f, 0.18f);
        private static readonly Color FailColor = new Color(0.84f, 0.32f, 0.28f);

        [MenuItem("Tools/Lab 06/4. Setup Validator", false, 13)]
        public static void Open()
        {
            var window = GetWindow<Lab06Validator>("Lab 06");
            window.minSize = new Vector2(580f, 480f);
            window.Run();
        }

        [MenuItem("Tools/Lab 06/5. Write Validation Report", false, 14)]
        public static void WriteReportToDisk()
        {
            var instance = CreateInstance<Lab06Validator>();
            try
            {
                instance.Run();
                string report = instance.BuildReport();
                string path = System.IO.Path.Combine(
                    System.IO.Directory.GetCurrentDirectory(), "Lab06_VALIDATION.txt");
                System.IO.File.WriteAllText(path, report);
                Debug.Log($"[Lab 06] Validation report written to {path}");
            }
            finally
            {
                DestroyImmediate(instance);
            }
        }

        private void OnEnable() => Run();

        // ================================================================ checks

        private void Run()
        {
            checks.Clear();

            Scene scene = SceneManager.GetActiveScene();

            if (scene.name != "Lab6_UIScene")
            {
                // Stop here rather than checking on. Most of these checks look for
                // objects that only exist in the main scene, so running them against
                // any other scene produces a wall of "not found" failures that look
                // like the lab is broken when the only problem is which scene is open.
                Add(Status.Fail, "1b", $"WRONG SCENE OPEN — this report is not valid",
                    $"The validator is looking at '{scene.name}'.\n" +
                    "        Open Assets/Lab06/Scenes/Lab6_UIScene.unity and run this again.\n" +
                    "        (The Object, Settings and Welcome panels only exist in that scene,\n" +
                    "         so every check for them would fail here for no real reason.)");
                return;
            }

            Add(Status.Pass, "1b", "Working in Lab6_UIScene", scene.path);

            CheckTextMeshPro();
            CheckRigPrefab();
            CheckEventSystem();
            CheckUiInteraction();
            CheckObjectPanel();
            CheckSettingsPanel();
            CheckWelcomePanel();
            CheckSceneSwitching();
        }

        private void CheckTextMeshPro()
        {
            bool ready = Lab06Bootstrap.HasUsableFont(out string how);
            Add(ready ? Status.Pass : Status.Fail, "4c",
                "TextMeshPro has a usable font",
                ready ? how : "No TMP font — every label will render as nothing. Run Tools > Lab 06 > 0.");
        }

        private void CheckRigPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lab06SceneBuilder.RigPrefab);
            Add(prefab != null ? Status.Pass : Status.Fail, "1c",
                "XR Origin saved as a prefab",
                prefab != null ? Lab06SceneBuilder.RigPrefab : "Not found — the second scene cannot reuse the rig.");

            var origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null)
            {
                Add(Status.Fail, "1c", "XR Origin in the scene", "Missing.");
                return;
            }

            bool connected = PrefabUtility.IsPartOfPrefabInstance(origin.gameObject);
            Add(connected ? Status.Pass : Status.Warn, "1c",
                "Scene rig is a prefab instance",
                connected ? "Shows blue in the Hierarchy, as the handout describes."
                          : "The rig is a plain GameObject, not linked to the prefab.");

            // The simulator must sit outside the rig or it is duplicated per scene.
            bool simulatorOutside = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(m => m != null && m.GetType().Name.Contains("XRInteractionSimulator"))
                .All(m => m.GetComponentInParent<XROrigin>() == null);

            Add(simulatorOutside ? Status.Pass : Status.Warn, "1c (note)",
                "XR Interaction Simulator is outside the XR Origin",
                simulatorOutside ? "Stays a separate object per scene, so it can be disabled for a headset build."
                                 : "The simulator is inside the rig prefab.");
        }

        private void CheckEventSystem()
        {
            EventSystem[] systems = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);

            Add(systems.Length == 1 ? Status.Pass : Status.Fail, "3e",
                "Exactly one EventSystem",
                $"{systems.Length} found. A second one silently swallows every click.");

            if (systems.Length == 0)
                return;

            EventSystem system = systems[0];
            bool hasXr = system.GetComponent<XRUIInputModule>() != null;
            int otherModules = system.GetComponents<BaseInputModule>().Count(m => !(m is XRUIInputModule));

            Add(hasXr ? Status.Pass : Status.Fail, "3a/3e",
                "EventSystem uses the XR UI Input Module",
                hasXr ? "Controller input is converted into UI clicks." : "Missing XRUIInputModule.");

            Add(otherModules == 0 ? Status.Pass : Status.Fail, "3e",
                "No other input module on the EventSystem",
                otherModules == 0 ? "Clean." : $"{otherModules} extra module(s) present.");
        }

        private void CheckUiInteraction()
        {
            NearFarInteractor[] interactors =
                Object.FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None);

            bool allOn = interactors.Length > 0 && interactors.All(i => i.enableUIInteraction);
            Add(allOn ? Status.Pass : Status.Fail, "4a",
                "UI Interaction enabled on both Near-Far Interactors",
                $"{interactors.Count(i => i.enableUIInteraction)}/{interactors.Length} enabled.");

            ControllerInputActionManager[] managers =
                Object.FindObjectsByType<ControllerInputActionManager>(FindObjectsSortMode.None);

            bool scrolling = managers.Length > 0 && managers.All(m => m.uiScrollingEnabled);
            Add(scrolling ? Status.Pass : Status.Fail, "4b",
                "UI Scrolling Enabled on both controllers",
                $"{managers.Count(m => m.uiScrollingEnabled)}/{managers.Length} enabled.");
        }

        // ---------------------------------------------------------- Object Panel

        private void CheckObjectPanel()
        {
            Canvas canvas = FindCanvas("Object Panel");
            if (!CheckCanvasBasics(canvas, "Object Panel", "3a-3c"))
                return;

            var cube = GameObject.Find("UI Target Cube");
            var controller = cube != null ? cube.GetComponent<CubeController>() : null;

            Add(controller != null ? Status.Pass : Status.Fail, "5e",
                "UI Target Cube has CubeController",
                controller != null ? "Present." : "Missing.");

            Button hide = FindIn<Button>(canvas, "Hide Cube Button");
            CheckEvent(hide, hide != null ? hide.onClick : null, "4e",
                "Hide Cube Button → GameObject.SetActive", "SetActive");

            Slider size = FindIn<Slider>(canvas, "Size Slider");
            if (size != null)
            {
                Add(Mathf.Approximately(size.minValue, 0.5f) && Mathf.Approximately(size.maxValue, 5f)
                        ? Status.Pass : Status.Warn, "5a",
                    "Size Slider range 0.5 – 5",
                    $"min {size.minValue}, max {size.maxValue}, value {size.value:0.00}");
            }
            CheckEvent(size, size != null ? size.onValueChanged : null, "5f",
                "Size Slider → CubeController.SetSize", "SetSize");

            TMP_Dropdown dropdown = FindIn<TMP_Dropdown>(canvas, "Color Dropdown");
            if (dropdown != null)
            {
                Add(dropdown.options.Count == 4 ? Status.Pass : Status.Warn, "5c",
                    "Color Dropdown has four options",
                    string.Join(", ", dropdown.options.Select(o => o.text)));
            }
            CheckEvent(dropdown, dropdown != null ? dropdown.onValueChanged : null, "5g",
                "Color Dropdown → CubeController.SetColor", "SetColor");

            TMP_Text label = FindIn<TMP_Text>(canvas, "Size Label");
            Add(label != null ? Status.Pass : Status.Fail, "5b",
                "Size Label present", label != null ? $"\"{label.text}\"" : "Missing.");
        }

        // -------------------------------------------------------- Settings Panel

        private void CheckSettingsPanel()
        {
            Canvas canvas = FindCanvas("Settings Panel");
            if (!CheckCanvasBasics(canvas, "Settings Panel", "6a"))
                return;

            Toggle turn = FindIn<Toggle>(canvas, "Smooth Turn Toggle");
            if (turn != null)
            {
                Add(!turn.isOn ? Status.Pass : Status.Warn, "6b",
                    "Smooth Turn Toggle starts unticked",
                    !turn.isOn ? "Snap turn stays the default." : "It is ticked; the handout wants snap turn as default.");
            }
            CheckEvent(turn, turn != null ? turn.onValueChanged : null, "6b",
                "Smooth Turn Toggle → smoothTurnEnabled", "set_smoothTurnEnabled");

            Slider speed = FindIn<Slider>(canvas, "Move Speed Slider");
            if (speed != null)
            {
                Add(Mathf.Approximately(speed.minValue, 1f) && Mathf.Approximately(speed.maxValue, 5f)
                        ? Status.Pass : Status.Warn, "6c",
                    "Move Speed Slider range 1 – 5",
                    $"min {speed.minValue}, max {speed.maxValue}, value {speed.value:0.00}");
            }
            CheckEvent(speed, speed != null ? speed.onValueChanged : null, "6c",
                "Move Speed Slider → moveSpeed", "set_moveSpeed");

            Toggle move = FindIn<Toggle>(canvas, "Smooth Movement Toggle");
            Add(move != null && move.isOn ? Status.Pass : Status.Warn, "Mini Task",
                "Smooth Movement Toggle present and ticked",
                move == null ? "Missing." : $"Is On = {move.isOn}");
            CheckEvent(move, move != null ? move.onValueChanged : null, "Mini Task",
                "Smooth Movement Toggle → smoothMotionEnabled", "set_smoothMotionEnabled");

            var follow = canvas.GetComponent<LazyFollow>();
            Add(follow != null ? Status.Pass : Status.Warn, "7a",
                "Lazy Follow on the Settings Panel",
                follow != null
                    ? $"offset {follow.targetOffset}, enabled={follow.enabled} (off while building, per the handout)"
                    : "Not present — Section 7 is optional.");
        }

        // --------------------------------------------------------- Welcome Panel

        private void CheckWelcomePanel()
        {
            Canvas canvas = FindCanvas("Welcome Panel");
            if (!CheckCanvasBasics(canvas, "Welcome Panel", "8a"))
                return;

            var cycler = canvas.GetComponent<MessageCycler>();
            if (cycler == null)
            {
                Add(Status.Fail, "8c", "MessageCycler on the Welcome Panel", "Missing.");
                return;
            }

            Add(cycler.Count >= 3 ? Status.Pass : Status.Fail, "8c",
                "At least three messages", $"{cycler.Count} message(s).");

            Add(cycler.messageText != null ? Status.Pass : Status.Fail, "8c",
                "Message Text assigned", cycler.messageText != null ? "Bound." : "Empty field.");

            Button next = FindIn<Button>(canvas, "Next Button");
            CheckEvent(next, next != null ? next.onClick : null, "8d",
                "Next Button → MessageCycler.NextMessage", "NextMessage");

            CheckEvent(cycler, cycler.onComplete, "8e",
                "On Complete → hides the Welcome Panel", "SetActive");
        }

        // -------------------------------------------------------- scene switching

        private void CheckSceneSwitching()
        {
            SceneLoader[] loaders = Object.FindObjectsByType<SceneLoader>(FindObjectsSortMode.None);
            Add(loaders.Length > 0 ? Status.Pass : Status.Fail, "9a",
                "SceneLoader in the scene", $"{loaders.Length} found.");

            Canvas settings = FindCanvas("Settings Panel");
            Button go = settings != null ? FindIn<Button>(settings, "Go Button") : null;
            CheckEvent(go, go != null ? go.onClick : null, "9f",
                "Go to Second Scene button → SceneLoader.LoadScene", "LoadScene");

            // The build list: LoadScene can only reach scenes that are in it.
            string[] paths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            bool main = paths.Any(p => p.EndsWith("Lab6_UIScene.unity"));
            bool second = paths.Any(p => p.EndsWith("Lab6_SecondScene.unity"));

            Add(main && second ? Status.Pass : Status.Fail, "9g",
                "Both scenes in the Build Profiles Scene List",
                $"Lab6_UIScene {(main ? "yes" : "NO")}, Lab6_SecondScene {(second ? "yes" : "NO")}\n" +
                "        " + string.Join("\n        ", paths));

            bool secondExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                "Assets/Lab06/Scenes/Lab6_SecondScene.unity") != null;
            Add(secondExists ? Status.Pass : Status.Fail, "9b",
                "Lab6_SecondScene exists",
                secondExists ? "Built." : "Run Tools > Lab 06 > 2. Build Second Scene.");
        }

        // =============================================================== helpers

        private bool CheckCanvasBasics(Canvas canvas, string name, string section)
        {
            if (canvas == null)
            {
                Add(Status.Fail, section, $"{name} exists", "Not found in the scene.");
                return false;
            }

            Add(canvas.renderMode == RenderMode.WorldSpace ? Status.Pass : Status.Fail, section,
                $"{name} is World Space", $"Render mode: {canvas.renderMode}");

            bool tracked = canvas.GetComponent<TrackedDeviceGraphicRaycaster>() != null;
            Add(tracked ? Status.Pass : Status.Fail, section,
                $"{name} has a Tracked Device Graphic Raycaster",
                tracked ? "Controller rays can hit it." : "Missing — rays pass straight through.");

            var rect = canvas.GetComponent<RectTransform>();
            Vector3 scale = rect.localScale;
            Vector2 pixels = rect.sizeDelta;
            Add(Mathf.Approximately(scale.x, Lab06UIKit.CanvasScale) ? Status.Pass : Status.Warn, section,
                $"{name} scale is {Lab06UIKit.CanvasScale}",
                $"{pixels.x:0} x {pixels.y:0} px at scale {scale.x} = " +
                $"{pixels.x * scale.x:0.00} m x {pixels.y * scale.y:0.00} m");

            return true;
        }

        /// <summary>
        /// Verifies a persistent listener exists and names the expected method. Reads
        /// the same data the Inspector shows, so a blank On Click () row fails here.
        /// </summary>
        private void CheckEvent(Object owner, UnityEventBase evt, string section,
                                string label, string expectedMethod)
        {
            if (owner == null || evt == null)
            {
                Add(Status.Fail, section, label, "Component not found.");
                return;
            }

            int count = evt.GetPersistentEventCount();
            if (count == 0)
            {
                Add(Status.Fail, section, label,
                    "No persistent listener — the Inspector's event list is empty.");
                return;
            }

            var found = new List<string>();
            bool match = false;
            for (int i = 0; i < count; i++)
            {
                string method = evt.GetPersistentMethodName(i);
                Object target = evt.GetPersistentTarget(i);
                found.Add($"{(target != null ? target.name : "null")}.{method}");
                if (method == expectedMethod)
                    match = true;
            }

            Add(match ? Status.Pass : Status.Fail, section, label,
                (match ? "" : $"Expected '{expectedMethod}'. ") + "Bound: " + string.Join(", ", found));
        }

        private static Canvas FindCanvas(string name)
            => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                     .FirstOrDefault(c => c.name == name);

        private static T FindIn<T>(Canvas canvas, string name) where T : Component
            => canvas == null ? null
             : canvas.GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name);

        private void Add(Status status, string section, string label, string detail)
            => checks.Add(new Check(status, section, label, detail));

        // =================================================================== GUI

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Re-run", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                    Run();
                if (GUILayout.Button("Copy report", EditorStyles.toolbarButton, GUILayout.Width(90f)))
                    EditorGUIUtility.systemCopyBuffer = BuildReport();

                GUILayout.FlexibleSpace();
                GUILayout.Label($"{checks.Count(c => c.Status == Status.Pass)} pass · " +
                                $"{checks.Count(c => c.Status == Status.Warn)} warn · " +
                                $"{checks.Count(c => c.Status == Status.Fail)} fail",
                                EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("CS-365 Lab 06 — User Interface in VR", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Each row cites the handout section it comes from.", EditorStyles.miniLabel);
            EditorGUILayout.Space(4f);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (Check check in checks)
            {
                Color colour = check.Status == Status.Pass ? PassColor
                             : check.Status == Status.Warn ? WarnColor : FailColor;
                string glyph = check.Status == Status.Pass ? "PASS"
                             : check.Status == Status.Warn ? "WARN" : "FAIL";

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Color previous = GUI.color;
                        GUI.color = colour;
                        GUILayout.Label(glyph, EditorStyles.boldLabel, GUILayout.Width(42f));
                        GUI.color = previous;
                        GUILayout.Label($"[{check.Section}]", EditorStyles.miniLabel, GUILayout.Width(74f));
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
            sb.AppendLine("CS-365 Lab 06 - User Interface in VR : setup validation");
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
    }
}
