using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Lab04.EditorTools
{
    /// <summary>
    /// Checks the open scene and the project against the CS-365 Lab-04 requirements.
    /// Open from Window → Lab 04 → Setup Validator.
    ///
    /// XRI types are located by type name rather than by direct reference, so this window
    /// still compiles before the XR packages are installed and survives the namespace
    /// reshuffle between XRI 2.x and 3.x. It only reports; it never changes a setting.
    /// </summary>
    public class Lab04SetupValidator : EditorWindow
    {
        private enum Status { Pass, Warn, Fail }

        private struct Check
        {
            public Status Status;
            public string Label;
            public string Detail;
        }

        private readonly List<Check> checks = new List<Check>();
        private Vector2 scroll;

        private static readonly Color PassColor = new Color(0.30f, 0.70f, 0.35f);
        private static readonly Color WarnColor = new Color(0.85f, 0.65f, 0.15f);
        private static readonly Color FailColor = new Color(0.85f, 0.30f, 0.28f);

        [MenuItem("Tools/Lab 04/Setup Validator", false, 40)]
        private static void Open()
        {
            var window = GetWindow<Lab04SetupValidator>("Lab 04");
            window.minSize = new Vector2(540f, 420f);
        }

        private void OnEnable() => RunAllChecks();

        // ---------------------------------------------------------------- checks

        private void RunAllChecks()
        {
            checks.Clear();

            CheckRenderPipeline();
            CheckActiveInputHandling();
            CheckProjectWideActions();
            CheckSceneCameras();
            CheckRig();
            CheckSimulator();
            CheckLabScripts();
            CheckLabTaskContent();
            CheckAndroidPlayerSettings();
            CheckBuildSceneList();

            Repaint();
        }

        private void CheckRenderPipeline()
        {
            RenderPipelineAsset asset = GraphicsSettings.defaultRenderPipeline;

            if (asset == null)
                Fail("Default Render Pipeline",
                     "Project Settings → Graphics has no pipeline asset. Lab-04 requires URP.");
            else if (!asset.GetType().Name.Contains("Universal"))
                Fail("Default Render Pipeline",
                     $"'{asset.name}' is not a Universal Render Pipeline Asset.");
            else
                Pass("Default Render Pipeline", asset.name);

            RenderPipelineAsset quality = QualitySettings.renderPipeline;
            if (quality == null)
                Warn("Quality level pipeline",
                     "The active quality level inherits the default pipeline. Confirm by hand that the " +
                     "Android default level references a mobile URP asset (Project Settings → Quality).");
            else
                Pass("Quality level pipeline", quality.name);
        }

        private void CheckActiveInputHandling()
        {
#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
            Pass("Active Input Handling", "Both");
#elif ENABLE_INPUT_SYSTEM
            Fail("Active Input Handling",
                 "Set to 'Input System Package (New)'. Your Lab-03 keyboard scripts will throw at runtime. " +
                 "Project Settings → Player → Other Settings → Configuration → set it to Both.");
#else
            Fail("Active Input Handling",
                 "Set to the legacy Input Manager. The XR packages need the Input System. Set it to Both.");
#endif
        }

        private void CheckProjectWideActions()
        {
            InputActionAsset actions = InputSystem.actions;

            if (actions == null)
                Fail("Project-wide Input Actions",
                     "None assigned. Select XRI Default Input Actions and click " +
                     "'Assign as the Project-wide Input Actions' in the Inspector.");
            else if (!actions.name.Contains("XRI"))
                Fail("Project-wide Input Actions",
                     $"'{actions.name}' is assigned instead of XRI Default Input Actions.");
            else
                Pass("Project-wide Input Actions", actions.name);
        }

        private void CheckSceneCameras()
        {
            Camera[] tagged = UnityEngine.Object
                .FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.CompareTag("MainCamera"))
                .ToArray();

            if (tagged.Length == 1)
                Pass("MainCamera tag", HierarchyPath(tagged[0].transform));
            else if (tagged.Length == 0)
                Fail("MainCamera tag", "No camera tagged MainCamera in the open scene.");
            else
                Fail("MainCamera tag",
                     $"{tagged.Length} cameras tagged MainCamera: " +
                     string.Join(", ", tagged.Select(c => HierarchyPath(c.transform))) +
                     ". Delete the standalone one; keep only the camera inside the rig.");
        }

        private void CheckRig()
        {
            Component origin = FindInScene("XROrigin");
            if (origin == null)
            {
                Fail("XR Origin",
                     "No XROrigin component in the open scene. Hierarchy → right-click → XR → XR Origin (VR).");
                return;
            }

            Pass("XR Origin", HierarchyPath(origin.transform));

            Component manager = FindOnObject(origin.gameObject, "InputActionManager");
            if (manager == null)
            {
                Fail("Input Action Manager",
                     $"Missing on '{origin.name}'. Add Component → Input Action Manager, then add " +
                     "XRI Default Input Actions to its Action Assets list.");
            }
            else
            {
                SerializedProperty assets = new SerializedObject(manager).FindProperty("m_ActionAssets");
                if (assets == null)
                    Warn("Input Action Manager", "Present, but its Action Assets list could not be read.");
                else if (assets.arraySize == 0)
                    Fail("Input Action Manager", "Present, but its Action Assets list is empty.");
                else
                    Pass("Input Action Manager", $"{assets.arraySize} action asset(s) listed");
            }

            TrackedPoseDriver[] drivers = origin.GetComponentsInChildren<TrackedPoseDriver>(true);
            if (drivers.Length == 0)
            {
                Fail("Tracked Pose Drivers", "None found under the XR Origin.");
                return;
            }

            CheckHeadDriver(drivers);
            CheckControllerDriver(drivers, "XRI Left", "Left Controller");
            CheckControllerDriver(drivers, "XRI Right", "Right Controller");

            if (FindInScene("XRInteractionManager") == null)
                Warn("XR Interaction Manager",
                     "Not in the scene. Hierarchy → right-click → XR → Interaction Manager. " +
                     "Unused until Lab-09 but expected by the lab sheet.");
            else
                Pass("XR Interaction Manager", "present");

            CheckStartPose(origin);
        }

        private void CheckHeadDriver(TrackedPoseDriver[] drivers)
        {
            TrackedPoseDriver head = drivers.FirstOrDefault(d => d.GetComponent<Camera>() != null);

            if (head == null)
                Fail("Head tracking",
                     "The camera has no Tracked Pose Driver (Input System). The view will not follow the headset.");
            else
                Pass("Head tracking", $"Tracked Pose Driver on {HierarchyPath(head.transform)}");
        }

        private void CheckControllerDriver(TrackedPoseDriver[] drivers, string actionMap, string expectedName)
        {
            TrackedPoseDriver driver = drivers.FirstOrDefault(d => ActionMapOf(d.positionInput) == actionMap);

            if (driver == null)
            {
                Fail($"{expectedName} tracking",
                     $"No Tracked Pose Driver whose Position Input references the '{actionMap}' map. " +
                     "Use the gear icon on each input field → Use Reference → " +
                     $"{actionMap}/Position, {actionMap}/Rotation, {actionMap}/Tracking State.");
                return;
            }

            var problems = new List<string>();

            if (ActionMapOf(driver.rotationInput) != actionMap)
                problems.Add($"Rotation Input is not bound to {actionMap}/Rotation");
            if (ActionMapOf(driver.trackingStateInput) != actionMap)
                problems.Add($"Tracking State Input is not bound to {actionMap}/Tracking State");

            GameObject host = driver.gameObject;

            bool hasModel = host.GetComponentsInChildren<Renderer>(true)
                                .Any(r => r.transform != host.transform);
            if (!hasModel)
                problems.Add("no visual model child (drag the XR Controller prefab from Starter Assets → Prefabs → Controllers)");

            bool hasInteractor = AllDescendants(host.transform)
                                 .Any(t => t.name.Contains("NearFarInteractor"));
            if (!hasInteractor)
                problems.Add("no Near-Far Interactor child (Starter Assets → Prefabs → Interactors)");

            if (problems.Count == 0)
                Pass($"{expectedName} tracking", $"{HierarchyPath(host.transform)}, model and interactor attached");
            else
                Warn($"{expectedName} tracking", $"{HierarchyPath(host.transform)}: " + string.Join("; ", problems));
        }

        /// <summary>
        /// The Lab Task requires the user to start standing on the terrain with nothing
        /// intersecting the camera.
        /// </summary>
        private void CheckStartPose(Component origin)
        {
            Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
            if (terrain == null)
                return;

            Vector3 position = origin.transform.position;
            float ground = terrain.SampleHeight(position) + terrain.transform.position.y;
            float offset = position.y - ground;

            if (offset < -0.25f)
                Fail("Rig start pose",
                     $"The XR Origin sits {Mathf.Abs(offset):0.00} m below the terrain at {position}. " +
                     $"Raise it to y = {ground:0.00}.");
            else if (offset > 1.5f)
                Warn("Rig start pose",
                     $"The XR Origin floats {offset:0.00} m above the terrain. Lower it to y = {ground:0.00}.");
            else
                Pass("Rig start pose", $"standing on the terrain at y = {position.y:0.00}");

            Camera camera = origin.GetComponentInChildren<Camera>(true);
            if (camera == null)
                return;

            Collider[] overlapping = Physics.OverlapSphere(camera.transform.position, 0.35f);
            Collider[] blocking = overlapping
                .Where(c => !c.transform.IsChildOf(origin.transform))
                .ToArray();

            if (blocking.Length > 0)
                Fail("Camera clearance",
                     "Geometry intersects the camera at the start position: " +
                     string.Join(", ", blocking.Take(3).Select(c => c.name)) +
                     ". Move the rig to clear ground.");
            else
                Pass("Camera clearance", "nothing intersects the camera at frame zero");
        }

        private void CheckSimulator()
        {
            Component simulator = FindInScene("XRInteractionSimulator", "XRDeviceSimulator");

            if (simulator == null)
            {
                Warn("XR Interaction Simulator",
                     "Not in the scene. Drag the prefab from Samples → XR Interaction Toolkit → 3.x.x → " +
                     "XR Interaction Simulator (Section 9).");
                return;
            }

            var serialized = new SerializedObject(simulator);
            SerializedProperty left = serialized.FindProperty("m_LeftControllerTransform");
            SerializedProperty right = serialized.FindProperty("m_RightControllerTransform");

            if (left == null || right == null)
                Warn("XR Interaction Simulator",
                     "Present, but its controller transform fields could not be read. Verify by hand that " +
                     "Left and Right Controller Transform point at your controller GameObjects.");
            else if (left.objectReferenceValue == null || right.objectReferenceValue == null)
                Fail("XR Interaction Simulator",
                     "Left Controller Transform and/or Right Controller Transform is empty. A hand-built rig " +
                     "cannot be auto-discovered, so assign both by hand.");
            else
                Pass("XR Interaction Simulator",
                     $"wired to {left.objectReferenceValue.name} and {right.objectReferenceValue.name}");

            if (simulator.gameObject.activeInHierarchy)
                Warn("Simulator state",
                     "Enabled. Correct for Play Mode testing, but it MUST be disabled before you build the " +
                     ".apk or head tracking will not work on the headset.");
            else
                Pass("Simulator state", "disabled, ready to build");
        }

        private void CheckLabScripts()
        {
            var changers = UnityEngine.Object
                .FindObjectsByType<TriggerColorChanger>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (changers.Length == 0)
            {
                Fail("TriggerColorChanger",
                     "Not attached to anything in the scene. The Lab Task requires it on at least one object.");
            }
            else
            {
                foreach (var changer in changers)
                {
                    string where = HierarchyPath(changer.transform);

                    if (changer.triggerAction == null)
                        Fail("TriggerColorChanger",
                             $"{where}: Trigger Action is empty. Assign XRI Right Interaction/Activate Value.");
                    else if (changer.GetComponent<Renderer>() == null)
                        Fail("TriggerColorChanger",
                             $"{where}: the GameObject has no Renderer, so Awake() will leave the field null.");
                    else
                        Pass("TriggerColorChanger", $"{where} → {changer.triggerAction.name}");
                }
            }

            var scalers = UnityEngine.Object
                .FindObjectsByType<GripScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (scalers.Length == 0)
                Warn("GripScaler", "Not attached to anything. Mini Task 3 requires it on at least one object.");
            else
                foreach (var scaler in scalers)
                {
                    string where = HierarchyPath(scaler.transform);
                    if (scaler.gripAction == null)
                        Fail("GripScaler", $"{where}: Grip Action is empty. Assign XRI Right Interaction/Select Value.");
                    else
                        Pass("GripScaler", $"{where} → {scaler.gripAction.name}");
                }
        }

        /// <summary>Checks the Lab-02 and Lab-03 content the Lab Task asks you to combine.</summary>
        private void CheckLabTaskContent()
        {
            Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();

            if (terrain == null || terrain.terrainData == null)
            {
                Fail("Lab-02 terrain",
                     "No terrain in the scene. Window → Lab 04 → Build Lab-02 Terrain, or bring in your own.");
            }
            else
            {
                TerrainData data = terrain.terrainData;
                var missing = new List<string>();

                if (data.terrainLayers == null || data.terrainLayers.Length < 2)
                    missing.Add("fewer than two terrain textures");
                if (data.treeInstances == null || data.treeInstances.Length == 0)
                    missing.Add("no vegetation");

                if (missing.Count > 0)
                    Warn("Lab-02 terrain", $"{terrain.name}: " + string.Join("; ", missing));
                else
                    Pass("Lab-02 terrain",
                         $"{data.terrainLayers.Length} textures, {data.treeInstances.Length} trees");
            }

            if (RenderSettings.skybox == null)
                Fail("Skybox", "No skybox material. Window → Rendering → Lighting → Environment → Skybox Material.");
            else
                Pass("Skybox", RenderSettings.skybox.name);

            var spawners = UnityEngine.Object
                .FindObjectsByType<PrefabSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (spawners.Length == 0)
                Fail("Prefab spawner",
                     "No PrefabSpawner in the scene. The Lab Task requires a spawner releasing objects at runtime.");
            else
            {
                PrefabSpawner spawner = spawners[0];

                if (spawner.prefabs == null || spawner.prefabs.Length == 0)
                    Fail("Prefab spawner", $"{HierarchyPath(spawner.transform)}: its prefab list is empty.");
                else if (spawner.prefabs.Any(p => p == null))
                    Warn("Prefab spawner",
                         $"{HierarchyPath(spawner.transform)}: one or more prefab slots are empty. " +
                         "Re-run Tools → Lab 03 → Build Lab Task Scene (Arena) if the Lab-03 prefabs were deleted.");
                else
                    Pass("Prefab spawner",
                         $"{HierarchyPath(spawner.transform)}, {spawner.prefabs.Length} Lab-03 prefab(s), " +
                         $"auto spawn {(spawner.autoSpawn ? $"every {spawner.spawnInterval:0.0}s" : "paused")}");
            }

            int physicsBodies = UnityEngine.Object
                .FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            int rampColliders = UnityEngine.Object
                .FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(c => c.sharedMaterial != null);

            if (rampColliders == 0)
                Warn("Physics zone",
                     "No collider in the scene uses a physics material. The Lab Task asks for ramps or " +
                     "platforms and prefabs with physics materials.");
            else
                Pass("Physics zone",
                     $"{rampColliders} collider(s) with physics materials, {physicsBodies} rigidbody(s) at edit time");

            CheckLab03Leftovers();
        }

        /// <summary>
        /// The Lab-03 arena ships a desktop orbit camera and an OnGUI HUD. Both belong to the
        /// flat-screen scene and fight the VR rig if they are dragged into Lab4_VRScene.
        /// </summary>
        private void CheckLab03Leftovers()
        {
            Component orbit = FindInScene("CameraOrbit");
            if (orbit != null)
                Fail("Lab-03 CameraOrbit",
                     $"{HierarchyPath(orbit.transform)} still drives the camera in LateUpdate. " +
                     "It overwrites the Tracked Pose Driver every frame, so head tracking stops. " +
                     "Remove the component from the VR scene.");

            Component hud = FindInScene("Lab03HUD");
            if (hud != null)
                Warn("Lab-03 HUD",
                     $"{HierarchyPath(hud.transform)} draws with OnGUI, which does not render inside a " +
                     "headset. Harmless in the simulator, but disable it before recording on hardware.");
        }

        private void CheckAndroidPlayerSettings()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;

            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(android);
            if (backend == ScriptingImplementation.IL2CPP)
                Pass("Scripting Backend", "IL2CPP");
            else
                Fail("Scripting Backend",
                     $"{backend}. Mono cannot emit the 64-bit ARM code headsets need. Set it to IL2CPP.");

            AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
            if (architectures == AndroidArchitecture.ARM64)
                Pass("Target Architectures", "ARM64 only");
            else
                Fail("Target Architectures",
                     $"{architectures}. Untick ARMv7 and leave ARM64 ticked, or the build will not install.");

            int minSdk = (int)PlayerSettings.Android.minSdkVersion;
            if (minSdk >= 29)
                Pass("Minimum API Level", $"API {minSdk}");
            else
                Fail("Minimum API Level",
                     $"API {minSdk}. Meta Quest requires Android 10 (API 29) or higher.");

            string identifier = PlayerSettings.GetApplicationIdentifier(android);
            if (string.IsNullOrEmpty(identifier) ||
                identifier.StartsWith("com.DefaultCompany") ||
                identifier.StartsWith("com.UnityTechnologies") ||
                identifier.Contains("yourqalamid"))
                Fail("Package Name",
                     $"'{identifier}' is still a placeholder. Use something like com.nust.var.lab4.<your qalam id>.");
            else if (identifier != identifier.ToLowerInvariant())
                Warn("Package Name", $"'{identifier}' contains uppercase characters. Keep it lowercase.");
            else
                Pass("Package Name", identifier);
        }

        private void CheckBuildSceneList()
        {
            Scene active = SceneManager.GetActiveScene();

            if (active.isDirty)
                Warn("Scene saved", $"'{active.name}' has unsaved changes. Press Ctrl+S before building.");

            if (string.IsNullOrEmpty(active.path))
            {
                Fail("Scene in build list", "The open scene has never been saved to disk.");
                return;
            }

            EditorBuildSettingsScene[] enabled = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();

            if (!enabled.Any(s => s.path == active.path))
                Fail("Scene in build list",
                     $"'{active.name}' is not in the enabled Scene List. File → Build Profiles → Add Open Scenes.");
            else if (enabled.Length > 1)
                Warn("Scene in build list",
                     $"{enabled.Length} scenes are enabled. The lab asks you to untick every previous scene.");
            else
                Pass("Scene in build list", active.name);
        }

        // ---------------------------------------------------------------- helpers

        private static string ActionMapOf(InputActionProperty property)
        {
            InputActionReference reference = property.reference;
            return reference != null && reference.action != null && reference.action.actionMap != null
                ? reference.action.actionMap.name
                : null;
        }

        private static Component FindInScene(params string[] typeNames)
        {
            var all = UnityEngine.Object
                .FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (Component component in all)
            {
                if (component != null && typeNames.Contains(component.GetType().Name))
                    return component;
            }

            return null;
        }

        private static Component FindOnObject(GameObject target, params string[] typeNames)
        {
            foreach (Component component in target.GetComponents<Component>())
            {
                if (component != null && typeNames.Contains(component.GetType().Name))
                    return component;
            }

            return null;
        }

        private static IEnumerable<Transform> AllDescendants(Transform root)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child != root)
                    yield return child;
            }
        }

        private static string HierarchyPath(Transform transform)
        {
            string path = transform.name;
            Transform walker = transform.parent;

            while (walker != null)
            {
                path = walker.name + "/" + path;
                walker = walker.parent;
            }

            return path;
        }

        private void Pass(string label, string detail) => Add(Status.Pass, label, detail);
        private void Warn(string label, string detail) => Add(Status.Warn, label, detail);
        private void Fail(string label, string detail) => Add(Status.Fail, label, detail);

        private void Add(Status status, string label, string detail)
        {
            checks.Add(new Check { Status = status, Label = label, Detail = detail });
        }

        private string BuildTextReport()
        {
            var report = new StringBuilder();
            report.AppendLine("CS-365 Lab 04 — setup validation");
            report.AppendLine($"Scene: {SceneManager.GetActiveScene().name}");
            report.AppendLine();

            foreach (Check check in checks)
            {
                string marker = check.Status == Status.Pass ? "PASS" : check.Status == Status.Warn ? "WARN" : "FAIL";
                report.AppendLine($"[{marker}] {check.Label}: {check.Detail}");
            }

            return report.ToString();
        }

        // ---------------------------------------------------------------- gui

        private void OnGUI()
        {
            EditorGUILayout.Space(4f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Re-run checks", GUILayout.Height(24f)))
                    RunAllChecks();

                if (GUILayout.Button("Copy as text", GUILayout.Height(24f), GUILayout.Width(120f)))
                    EditorGUIUtility.systemCopyBuffer = BuildTextReport();
            }

            int failures = checks.Count(c => c.Status == Status.Fail);
            int warnings = checks.Count(c => c.Status == Status.Warn);

            EditorGUILayout.HelpBox(
                failures == 0
                    ? $"No blocking failures. {checks.Count - warnings} passed, {warnings} warning(s)."
                    : $"{failures} failure(s) and {warnings} warning(s) still to resolve.",
                failures == 0 ? MessageType.Info : MessageType.Error);

            scroll = EditorGUILayout.BeginScrollView(scroll);

            foreach (Check check in checks)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    Color previous = GUI.contentColor;
                    GUI.contentColor = check.Status == Status.Pass ? PassColor
                                     : check.Status == Status.Warn ? WarnColor
                                     : FailColor;

                    string marker = check.Status == Status.Pass ? "PASS"
                                  : check.Status == Status.Warn ? "WARN"
                                  : "FAIL";

                    EditorGUILayout.LabelField($"{marker}  {check.Label}", EditorStyles.boldLabel);
                    GUI.contentColor = previous;

                    EditorGUILayout.LabelField(check.Detail, EditorStyles.wordWrappedLabel);
                }
            }

            EditorGUILayout.EndScrollView();
        }
    }
}
