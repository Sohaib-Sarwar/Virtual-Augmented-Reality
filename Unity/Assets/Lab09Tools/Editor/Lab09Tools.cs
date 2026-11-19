using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Lab09.Demo;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace Lab09.EditorTools
{
    // ===================================================================
    //  Video: Play Mode + XR Interaction Simulator + Unity Recorder
    // ===================================================================
    [InitializeOnLoad]
    public static class Lab09VideoRecorder
    {
        const string PendingKey = "Lab09.RecordPending";
        public const string OutputBase = "Recordings/Lab09/VAR_Lab09_Sohaib_465597_BESE14A";
        static RecorderController s_Controller;
        static double s_StartAt;
        static bool s_PilotStarted;

        static Lab09VideoRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Lab 09/3. Record Demo Video", priority = 3)]
        public static void Record()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Lab 09] Stop Play Mode first."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(OutputBase)));
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                Lab09Shots.MaximizeGameView(true);   // the Game view must be visible to be captured
                s_StartAt = EditorApplication.timeSinceStartup + 2.0;
                s_PilotStarted = false;
                EditorApplication.update += WaitThenPilot;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode && s_Controller != null)
            {
                if (s_Controller.IsRecording()) s_Controller.StopRecording();
                s_Controller = null;
                EditorApplication.update -= WaitThenPilot;
            }
        }

        static void StartRecorder()
        {
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Lab09 Demo";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.CaptureAudio = false;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = Path.GetFullPath(OutputBase).Replace('\\', '/');
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            RecorderOptions.VerboseMode = false;
            s_Controller = new RecorderController(settings);
            s_Controller.PrepareRecording();
            s_Controller.StartRecording();
            Debug.Log("[Lab 09] Recording to " + movie.OutputFile + ".mp4");
        }

        static void WaitThenPilot()
        {
            if (s_PilotStarted || EditorApplication.timeSinceStartup < s_StartAt) return;
            s_PilotStarted = true;
            EditorApplication.update -= WaitThenPilot;
            StartRecorder();                        // start capturing only once the view is live
            var pilot = new GameObject("Lab09 Demo Pilot").AddComponent<Lab09DemoPilot>();
            pilot.Finished += () => EditorApplication.delayCall += () =>
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                Debug.Log("[Lab 09] Demo finished, recording stopped.");
                EditorApplication.isPlaying = false;
            };
            pilot.speed = 1.05f;
            pilot.Play("video");
        }

        public static bool IsRecording => s_Controller != null && s_Controller.IsRecording();
    }

    // ===================================================================
    //  Screenshot staging helpers (called from the MCP bridge)
    // ===================================================================
    public static class Lab09Shots
    {
        /// <summary>
        /// Select an object, ping it in the Hierarchy, frame it in the Scene view and
        /// fold the Inspector so the components that matter for a step are visible.
        /// </summary>
        public static string Focus(string objectName, string expandTypes, string openFoldouts,
                                   float yaw, float pitch, float size, string frameOn = null)
        {
            var go = Lab09Builder.FindInScene(objectName);
            if (go == null) return "not found: " + objectName;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);

            var keep = (expandTypes ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) continue;
                bool expand = keep.Contains("*") || keep.Contains(c.GetType().Name);
                InternalEditorUtility.SetIsInspectorExpanded(c, expand);
            }

            // Foldouts inside XRI editors are driven by a property's isExpanded flag.
            foreach (var spec in (openFoldouts ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = spec.Split(':');      // Type:prop=true
                if (parts.Length != 2) continue;
                var comp = go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == parts[0]);
                if (comp == null) continue;
                var so = new SerializedObject(comp);
                foreach (var kv in parts[1].Split(','))
                {
                    var p = kv.Split('=');
                    var prop = so.FindProperty(p[0]);
                    if (prop != null) prop.isExpanded = p.Length < 2 || p[1] == "true";
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            ActiveEditorTracker.sharedTracker.ForceRebuild();

            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                var target = string.IsNullOrEmpty(frameOn) ? go : Lab09Builder.FindInScene(frameOn) ?? go;
                var rs = target.GetComponentsInChildren<Renderer>(true);
                var centre = target.transform.position;
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); centre = b.center; }
                sv.LookAt(centre, Quaternion.Euler(pitch, yaw, 0f), size, false, true);
                sv.Repaint();
            }
            RepaintAll();
            return "focused " + objectName;
        }

        public static void ScrollInspector(float y)
        {
            foreach (var w in InspectorWindows())
            {
                var sv = w.rootVisualElement.Q<ScrollView>();
                if (sv == null) continue;
                float max = Mathf.Max(0f, sv.contentContainer.layout.height - sv.contentViewport.layout.height);
                sv.scrollOffset = new Vector2(0, y < 0 ? max : Mathf.Min(y, max));
                w.Repaint();
            }
        }

        public static string InspectorInfo()
        {
            var sb = new StringBuilder();
            foreach (var w in InspectorWindows())
            {
                var sv = w.rootVisualElement.Q<ScrollView>();
                sb.Append($"{w.position} scroll={(sv != null ? sv.scrollOffset.y : -1)} content={(sv != null ? sv.contentContainer.layout.height : -1)} viewport={(sv != null ? sv.contentViewport.layout.height : -1)}\n");
            }
            return sb.ToString();
        }

        static IEnumerable<EditorWindow> InspectorWindows()
        {
            var t = typeof(Editor).Assembly.GetType("UnityEditor.InspectorWindow");
            return Resources.FindObjectsOfTypeAll(t).Cast<EditorWindow>();
        }

        /// <summary>Saves the user's current window layout so it can be restored after capturing.</summary>
        public static string SaveLayout(string path)
        {
            var wl = typeof(Editor).Assembly.GetType("UnityEditor.WindowLayout");
            var m = wl.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                      .FirstOrDefault(x => x.Name == "SaveWindowLayout" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(string));
            if (m == null) return "SaveWindowLayout not found";
            m.Invoke(null, new object[] { path });
            return File.Exists(path) ? "saved " + path : "save failed";
        }

        public static string LoadLayout(string path)
        {
            if (!File.Exists(path)) return "missing " + path;
            EditorUtility.LoadWindowLayout(path);
            return "loaded " + path;
        }

        public static string Windows()
        {
            return string.Join("; ", Resources.FindObjectsOfTypeAll<EditorWindow>().Select(w => w.GetType().Name + " " + w.position + " docked=" + w.docked));
        }

        public static void CloseWindowsOfType(string typeNamePart)
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>().Where(w => w.GetType().Name.Contains(typeNamePart)).ToList())
                w.Close();
        }

        /// <summary>Tidy editor state before a screenshot: Project tab in front, empty Console, no UI rect gizmos.</summary>
        public static void Clean()
        {
            Debug.unityLogger.filterLogType = LogType.Warning;
            var le = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries");
            le?.GetMethod("Clear", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
            foreach (SceneView v in SceneView.sceneViews) v.drawGizmos = false;
            EditorUtility.FocusProjectWindow();
            RepaintAll();
        }

        public static void MaximizeProject(bool on)
        {
            var t = typeof(Editor).Assembly.GetType("UnityEditor.ProjectBrowser");
            var w = Resources.FindObjectsOfTypeAll(t).Cast<EditorWindow>().FirstOrDefault();
            if (w == null) return;
            w.Focus();
            w.maximized = on;
        }

        public static void ExpandAssetProperty(string path, string prop)
        {
            var obj = AssetDatabase.LoadMainAssetAtPath(path);
            var so = new SerializedObject(obj);
            var p = so.FindProperty(prop);
            if (p != null) { p.isExpanded = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }

        public static void CleanLogs()
        {
            Debug.unityLogger.filterLogType = LogType.Warning;
            var le = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries");
            le?.GetMethod("Clear", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
        }

        public static string ExpandTo(string childName)
        {
            var go = Lab09Builder.FindInScene(childName);
            if (go == null) return "missing " + childName;
            EditorGUIUtility.PingObject(go);
            return "expanded to " + childName;
        }

        public static string PingAsset(string path)
        {
            var obj = AssetDatabase.LoadMainAssetAtPath(path);
            if (obj == null) return "missing " + path;
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = obj;
            EditorGUIUtility.PingObject(obj);
            RepaintAll();
            return "pinged " + path;
        }

        public static void ShowConsole()
        {
            var t = typeof(Editor).Assembly.GetType("UnityEditor.ConsoleWindow");
            var w = EditorWindow.GetWindow(t);
            w.Focus();
        }

        public static void ShowProject()
        {
            EditorUtility.FocusProjectWindow();
        }

        public static void RepaintAll()
        {
            InternalEditorUtility.RepaintAllViews();
        }

        public static void MaximizeGameView(bool on)
        {
            var t = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            var gv = Resources.FindObjectsOfTypeAll(t).Cast<EditorWindow>().FirstOrDefault();
            if (gv == null) return;
            gv.Focus();
            gv.maximized = on;
        }

        public static void FocusSceneView()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv != null) sv.Focus();
        }

        public static string StartPilot(string routine, bool pause)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            var pilot = Lab09DemoPilot.Instance;
            if (pilot == null) pilot = new GameObject("Lab09 Demo Pilot").AddComponent<Lab09DemoPilot>();
            pilot.pauseAtHolds = pause;
            pilot.Play(routine);
            return "started " + routine + (pilot.lastError != "" ? " err=" + pilot.lastError : "");
        }

        public static string PilotState()
        {
            var p = Lab09DemoPilot.Instance;
            if (p == null) return "no pilot";
            return $"running={p.running} holding={p.isHolding} hold={p.currentHold} finished={p.finished} err={p.lastError}";
        }

        public static void PilotResume() { if (Lab09DemoPilot.Instance != null) Lab09DemoPilot.Instance.Resume(); }
    }

    // ===================================================================
    //  Setup validator
    // ===================================================================
    public static class Lab09Validator
    {
        [MenuItem("Tools/Lab 09/2. Setup Validator", priority = 2)]
        public static void Run()
        {
            var lines = new List<string>();
            int pass = 0, fail = 0;
            void Check(string step, string what, bool ok, string detail)
            {
                lines.Add($"[{(ok ? "PASS" : "FAIL")}] ({step}) {what}\n        {detail}");
                if (ok) pass++; else fail++;
            }
            GameObject F(string n) => Lab09Builder.FindInScene(n);
            string Calls(Object owner, string path)
            {
                var so = new SerializedObject(owner);
                var calls = so.FindProperty(path + ".m_PersistentCalls.m_Calls");
                if (calls == null) return "";
                var parts = new List<string>();
                for (int i = 0; i < calls.arraySize; i++)
                {
                    var c = calls.GetArrayElementAtIndex(i);
                    var t = c.FindPropertyRelative("m_Target").objectReferenceValue;
                    var m = c.FindPropertyRelative("m_MethodName").stringValue;
                    var a = c.FindPropertyRelative("m_Arguments");
                    var mode = (PersistentListenerMode)c.FindPropertyRelative("m_Mode").enumValueIndex;
                    string arg = mode == PersistentListenerMode.Bool ? a.FindPropertyRelative("m_BoolArgument").boolValue.ToString()
                               : mode == PersistentListenerMode.Object ? (a.FindPropertyRelative("m_ObjectArgument").objectReferenceValue?.name ?? "null") : "";
                    parts.Add($"{(t != null ? t.name : "null")}.{m}({arg})");
                }
                return string.Join(", ", parts);
            }

            var scene = EditorSceneManager.GetActiveScene();
            Check("1b", "Working in Lab9_InteractionScene", scene.path == Lab09Builder.ScenePath, scene.path);
            foreach (var f in new[] { "Scenes", "Scripts", "Materials" })
                Check("1a", $"Folder Assets/Lab09/{f}", AssetDatabase.IsValidFolder("Assets/Lab09/" + f), "exists");
            var welcome = F("Welcome Panel");
            Check("1c", "Welcome Panel unticked", welcome != null && !welcome.activeSelf, welcome != null ? "activeSelf=" + welcome.activeSelf : "missing");
            var settings = F("Settings Panel");
            var lazy = settings != null ? settings.GetComponentInChildren<LazyFollow>(true) : null;
            Check("1c", "Settings Panel Lazy Follow unticked", lazy == null || !lazy.enabled, lazy == null ? "no Lazy Follow" : "enabled=" + lazy.enabled);
            var area = F("Interaction Area"); var origin = F("XR Origin (VR)");
            if (area != null && origin != null)
            {
                var d = Vector3.ProjectOnPlane(area.transform.position - origin.transform.position, Vector3.up).magnitude;
                Check("1d", "Interaction Area ~1.5 m in front of XR Origin", Mathf.Abs(d - 1.5f) < 0.05f, d.ToString("F2") + " m");
            }
            var postL = F("Post Left"); var postR = F("Post Right");
            if (postL != null && postR != null)
            {
                var gap = Vector3.Distance(postL.transform.position, postR.transform.position) - 0.1f;
                Check("1e", "Door posts 1.1 m apart (inner faces)", Mathf.Abs(gap - 1.1f) < 0.02f, gap.ToString("F2") + " m");
            }
            Check("1e", "Door Panel is a child of Door Hinge", F("Door Panel")?.transform.parent?.name == "Door Hinge", "parent=" + F("Door Panel")?.transform.parent?.name);
            var lk = F("Lock");
            if (lk != null) Check("1e", "Lock at about 1 m height", Mathf.Abs(lk.transform.localPosition.y - 1f) < 0.05f, lk.transform.localPosition.y.ToString("F2") + " m");

            foreach (var m in new[] { "Orb Normal", "Orb Hover", "Orb Selected", "Torch Lens", "Torch Lens On" })
                Check("3a/5b", "Material " + m, Lab09Builder.M(m) != null, "Assets/Lab09/Materials/" + m + ".mat");
            Check("3a", "Orb Hover / Orb Selected emissive", Lab09Builder.M("Orb Hover").IsKeywordEnabled("_EMISSION") && Lab09Builder.M("Orb Selected").IsKeywordEnabled("_EMISSION"), "Emission ticked");

            var orb = F("Info Orb");
            var simple = orb != null ? orb.GetComponent<XRSimpleInteractable>() : null;
            Check("3b", "Info Orb has XR Simple Interactable + Sphere Collider", simple != null && orb.GetComponent<SphereCollider>() != null, simple != null ? "ok" : "missing");
            if (simple != null)
            {
                Check("3c", "Hover Entered -> Orb Hover", Calls(simple, "m_HoverEntered").Contains("set_material(Orb Hover)"), Calls(simple, "m_HoverEntered"));
                Check("3c", "Hover Exited -> Orb Normal", Calls(simple, "m_HoverExited").Contains("set_material(Orb Normal)"), Calls(simple, "m_HoverExited"));
                Check("3e", "Select Entered -> Selected Shell on", Calls(simple, "m_SelectEntered").Contains("Selected Shell.SetActive(True)"), Calls(simple, "m_SelectEntered"));
                Check("3e", "Select Exited -> Selected Shell off", Calls(simple, "m_SelectExited").Contains("Selected Shell.SetActive(False)"), Calls(simple, "m_SelectExited"));
                Check("Mini 1", "Activated / Deactivated -> Orb Light", Calls(simple, "m_Activated").Contains("Orb Light.SetActive(True)") && Calls(simple, "m_Deactivated").Contains("Orb Light.SetActive(False)"), Calls(simple, "m_Activated") + " | " + Calls(simple, "m_Deactivated"));
            }
            var shell = F("Selected Shell");
            Check("3d", "Selected Shell: scale 1.1, no collider, unticked", shell != null && shell.GetComponent<Collider>() == null && !shell.activeSelf && Mathf.Approximately(shell.transform.localScale.x, 1.1f), shell != null ? "ok" : "missing");
            var orbLight = F("Orb Light");
            Check("Mini 1", "Orb Light is a Point Light, unticked", orbLight != null && orbLight.GetComponent<Light>()?.type == LightType.Point && !orbLight.activeSelf, "ok");

            foreach (var n in new[] { "Grab Cube", "Ball" })
            {
                var g = F(n);
                Check("4a-b", n + " has XR Grab Interactable + Rigidbody", g != null && g.GetComponent<XRGrabInteractable>() != null && g.GetComponent<Rigidbody>() != null, "ok");
            }
            foreach (var nf in origin.GetComponentsInChildren<NearFarInteractor>(true))
                Check("4e", nf.name + " Far Attach Mode = Near", nf.farAttachMode == InteractorFarAttachMode.Near, nf.farAttachMode.ToString());

            var torch = F("Torch");
            var tg = torch != null ? torch.GetComponent<XRGrabInteractable>() : null;
            Check("5a", "Spot Light child of Torch, unticked", F("Spot Light") != null && !F("Spot Light").activeSelf && F("Spot Light").transform.parent == torch.transform, "ok");
            Check("5c", "Attach Point at (0,0,-0.05)", F("Attach Point") != null && (F("Attach Point").transform.localPosition - new Vector3(0, 0, -0.05f)).sqrMagnitude < 1e-6f, F("Attach Point")?.transform.localPosition.ToString("F3"));
            Check("5d", "Torch Attach Transform = Attach Point", tg != null && tg.attachTransform != null && tg.attachTransform.name == "Attach Point", tg?.attachTransform?.name);
            if (tg != null)
            {
                Check("5e", "Activated -> Spot Light on + Torch Lens On", Calls(tg, "m_Activated").Contains("Spot Light.SetActive(True)") && Calls(tg, "m_Activated").Contains("Torch Lens On"), Calls(tg, "m_Activated"));
                Check("5e", "Deactivated -> Spot Light off + Torch Lens", Calls(tg, "m_Deactivated").Contains("Spot Light.SetActive(False)") && Calls(tg, "m_Deactivated").Contains("(Torch Lens)"), Calls(tg, "m_Deactivated"));
            }
            var plank = F("Plank");
            var pg = plank?.GetComponent<XRGrabInteractable>();
            Check("6a", "Plank Select Mode = Multiple", pg != null && pg.selectMode == InteractableSelectMode.Multiple, pg?.selectMode.ToString());
            var pgt = plank?.GetComponent<XRGeneralGrabTransformer>();
            Check("6b", "Plank has XR General Grab Transformer (two-handed scaling off)", pgt != null && !pgt.allowTwoHandedScaling, pgt != null ? "allowTwoHandedScaling=" + pgt.allowTwoHandedScaling : "missing");

            var key = F("Key")?.GetComponent<XRGrabInteractable>();
            Check("7a-b", "Key: XR Grab Interactable, layers Default + Key", key != null && key.interactionLayers.value == 0b11, key != null ? "mask=" + key.interactionLayers.value : "missing");
            var ks = F("Key Socket");
            var ksi = ks?.GetComponent<XRSocketInteractor>();
            var kbox = ks?.GetComponent<BoxCollider>();
            Check("7c", "Key Socket is a child of Lock", ks != null && ks.transform.parent.name == "Lock", "ok");
            Check("7d", "Key Socket Box Collider: Is Trigger, size 0.15", kbox != null && kbox.isTrigger && Mathf.Approximately(kbox.size.x, 0.15f), kbox != null ? "trigger=" + kbox.isTrigger + " size=" + kbox.size.x : "missing");
            Check("7d", "Key Socket Interaction Layer Mask = Key only", ksi != null && ksi.interactionLayers.value == 0b10, ksi != null ? "mask=" + ksi.interactionLayers.value : "missing");
            Check("7f", "DoorLock.cs in Assets/Lab09/Scripts", File.Exists("Assets/Lab09/Scripts/DoorLock.cs"), "exists");
            var hinge = F("Door Hinge")?.GetComponent<DoorLock>();
            Check("7g", "DoorLock on Door Hinge", hinge != null, hinge != null ? "openAngle=" + hinge.openAngle : "missing");
            if (ksi != null)
                Check("7g", "Key Socket Select Entered/Exited -> Unlock/Lock", Calls(ksi, "m_SelectEntered").Contains("Door Hinge.Unlock") && Calls(ksi, "m_SelectExited").Contains("Door Hinge.Lock"), Calls(ksi, "m_SelectEntered") + " | " + Calls(ksi, "m_SelectExited"));

            foreach (var side in new[] { "Left Controller", "Right Controller" })
            {
                var c = F(side);
                var poke = c?.GetComponentInChildren<XRPokeInteractor>(true);
                Check("8a-b", side + " has Poke Interactor with UI Interaction", poke != null && poke.enableUIInteraction, poke != null ? "ok" : "missing");
            }
            var dl = F("Desk Light");
            var dll = dl?.GetComponent<Light>();
            Check("8c", "Desk Light: Point, Range 3, Intensity 12, unticked", dll != null && dll.type == LightType.Point && Mathf.Approximately(dll.range, 3) && Mathf.Approximately(dll.intensity, 12) && !dl.activeSelf, "ok");
            var bulb = F("Bulb");
            Check("8c", "Bulb is a child of Desk Light, no collider", bulb != null && bulb.transform.parent == dl.transform && bulb.GetComponent<Collider>() == null, "ok");
            var cp = F("Control Panel");
            var rt = cp?.GetComponent<RectTransform>();
            Check("8d", "Control Panel 600 x 300, scale 0.001", rt != null && rt.sizeDelta == new Vector2(600, 300) && Mathf.Approximately(rt.localScale.x, 0.001f), rt != null ? rt.sizeDelta + " " + rt.localScale.x : "missing");
            Check("8d", "Control Panel has Tracked Device Graphic Raycaster", cp?.GetComponent<TrackedDeviceGraphicRaycaster>() != null, "ok");
            var on = F("Light On")?.GetComponent<Button>(); var off = F("Light Off")?.GetComponent<Button>();
            if (on != null && off != null)
                Check("8e", "Light On / Light Off -> Desk Light.SetActive", Calls(on, "m_OnClick").Contains("Desk Light.SetActive(True)") && Calls(off, "m_OnClick").Contains("Desk Light.SetActive(False)"), Calls(on, "m_OnClick") + " | " + Calls(off, "m_OnClick"));

            var reveal = F("Reveal Key")?.GetComponent<Button>();
            var gk = F("Gate Key");
            Check("Task", "Reveal Key button on the Control Panel", reveal != null && reveal.transform.parent.name == "Control Panel", "ok");
            if (reveal != null) Check("Task", "Reveal Key -> Gate Key.SetActive(true)", Calls(reveal, "m_OnClick").Contains("Gate Key.SetActive(True)"), Calls(reveal, "m_OnClick"));
            Check("Task", "Gate Key unticked at the start", gk != null && !gk.activeSelf, gk != null ? "activeSelf=" + gk.activeSelf : "missing");
            var gkg = gk?.GetComponent<XRGrabInteractable>();
            Check("Task", "Gate Key has its own Attach Transform", gkg != null && gkg.attachTransform != null && gkg.attachTransform != gk.transform, gkg?.attachTransform?.name);
            Check("Task", "Gate Key layers = Default + Gate Key (new layer)", gkg != null && gkg.interactionLayers.value == 0b101, gkg != null ? "mask=" + gkg.interactionLayers.value : "missing");
            var gsi = F("Gate Key Socket")?.GetComponent<XRSocketInteractor>();
            Check("Task", "Gate socket accepts only the Gate Key", gsi != null && gsi.interactionLayers.value == 0b100, gsi != null ? "mask=" + gsi.interactionLayers.value : "missing");
            if (gsi != null) Check("Task", "Gate socket -> DoorLock Unlock / Lock on Gate Hinge", Calls(gsi, "m_SelectEntered").Contains("Gate Hinge.Unlock") && Calls(gsi, "m_SelectExited").Contains("Gate Hinge.Lock"), Calls(gsi, "m_SelectEntered") + " | " + Calls(gsi, "m_SelectExited"));
            var core = F("Star Core")?.GetComponent<XRGrabInteractable>();
            Check("Task", "Star Core: Select Mode Multiple + General Grab Transformer", core != null && core.selectMode == InteractableSelectMode.Multiple && core.GetComponent<XRGeneralGrabTransformer>() != null, "ok");
            var csi = F("Core Socket")?.GetComponent<XRSocketInteractor>();
            Check("Task", "Core Socket on the pedestal accepts only the Star Core", csi != null && csi.interactionLayers.value == 0b1000, csi != null ? "mask=" + csi.interactionLayers.value : "missing");
            if (csi != null) Check("Task", "Core placed -> Beacon on", Calls(csi, "m_SelectEntered").Contains("Beacon.SetActive(True)") && Calls(csi, "m_SelectExited").Contains("Beacon.SetActive(False)"), Calls(csi, "m_SelectEntered"));
            Check("Task", "Beacon off at the start", F("Beacon") != null && !F("Beacon").activeSelf, "ok");

            var report = new StringBuilder();
            report.AppendLine("CS-365 Lab 09 - User Input and Interaction in VR (Hand Interaction) : setup validation");
            report.AppendLine("Scene: " + scene.path);
            report.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            report.AppendLine(new string('-', 72));
            foreach (var l in lines) report.AppendLine(l);
            report.AppendLine(new string('-', 72));
            report.AppendLine($"{pass} pass, {fail} fail");
            File.WriteAllText("Lab09_VALIDATION.txt", report.ToString());
            Debug.Log($"[Lab 09] Validator: {pass} pass, {fail} fail\n" + report);
        }
    }
}
