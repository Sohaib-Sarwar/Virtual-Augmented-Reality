using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Feedback;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab14.EditorTools
{
    /// <summary>Lab 14: haptic and sound feedback added to a copy of the Lab 10 throwing game.</summary>
    public static class Lab14Builder
    {
        public const string Root = "Assets/Lab14";
        public const string ScenePath = Root + "/Scenes/Lab14_FeedbackScene.unity";
        const string SourceScene = "Assets/Lab10/Scenes/Lab10_VRGame.unity";
        const string Actions = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions";

        static AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + n + ".wav");

        public static GameObject Find(string name)
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        public static string Build()
        {
            var log = new StringBuilder();
            foreach (var f in new[] { "Scenes", "Scripts", "Audio" })
                if (!AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.CreateFolder(Root, f);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !AssetDatabase.CopyAsset(SourceScene, ScenePath))
                return "copy failed";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 1d: audio import – short UI clips decompress on load, the hum streams from memory
            foreach (var n in new[] { "Grab Click", "Release Tick", "Hit Thud", "Buzz", "Target Hum" })
            {
                var imp = (AudioImporter)AssetImporter.GetAtPath(Root + "/Audio/" + n + ".wav");
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }

            var refs = AssetDatabase.LoadAllAssetsAtPath(Actions).OfType<InputActionReference>().ToList();
            foreach (var side in new[] { "Left", "Right" })
            {
                var ctrl = Find(side + " Controller");
                if (ctrl == null) { log.Append("no " + side + " Controller; "); continue; }

                // 2: Haptic Impulse Player -> XRI <side>/Haptic Device
                var hip = Need<HapticImpulsePlayer>(ctrl);
                var so = new SerializedObject(hip);
                so.FindProperty("m_HapticOutput.m_InputSourceMode").enumValueIndex = 2;   // Input Action Reference
                so.FindProperty("m_HapticOutput.m_InputActionReference").objectReferenceValue =
                    refs.FirstOrDefault(r => r.name == "XRI " + side + "/Haptic Device");
                so.FindProperty("m_AmplitudeMultiplier").floatValue = 1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                // 3: Simple Haptic Feedback on the Near-Far interactor
                var nf = ctrl.GetComponentInChildren<NearFarInteractor>(true);
                var shf = Need<SimpleHapticFeedback>(nf.gameObject);
                shf.SetInteractorSource(nf);
                shf.hapticImpulsePlayer = hip;
                Events(shf, hover: true, enter: true, exit: true);
                shf.hoverEnteredData = new HapticImpulseData { amplitude = 0.1f, duration = 0.05f };
                shf.selectEnteredData = new HapticImpulseData { amplitude = 0.6f, duration = 0.1f };
                shf.selectExitedData = new HapticImpulseData { amplitude = 0.3f, duration = 0.05f };
                EditorUtility.SetDirty(shf);

                // Mini Task 1: Poke interactor, Select Entered only (0.5 / 0.08)
                var poke = ctrl.GetComponentInChildren<XRPokeInteractor>(true);
                if (poke != null)
                {
                    var pf = Need<SimpleHapticFeedback>(poke.gameObject);
                    pf.SetInteractorSource(poke);
                    pf.hapticImpulsePlayer = hip;
                    Events(pf, hover: false, enter: true, exit: false);
                    pf.selectEnteredData = new HapticImpulseData { amplitude = 0.5f, duration = 0.08f };
                    EditorUtility.SetDirty(pf);
                }

                // 4: Audio Source (3D, no Play On Awake) + Simple Audio Feedback
                var src = Need<AudioSource>(nf.gameObject);
                src.playOnAwake = false; src.spatialBlend = 1f; src.loop = false; src.clip = null;
                var saf = Need<SimpleAudioFeedback>(nf.gameObject);
                saf.SetInteractorSource(nf);
                saf.audioSource = src;
                saf.playSelectEntered = true; saf.selectEnteredClip = Clip("Grab Click");
                saf.playSelectExited = true; saf.selectExitedClip = Clip("Release Tick");
                saf.playSelectCanceled = false; saf.playHoverEntered = false; saf.playHoverExited = false; saf.playHoverCanceled = false;
                EditorUtility.SetDirty(saf);

                // Pulse sound: every impulse of this controller is heard (Buzz, volume = amplitude, length = duration)
                var psrc = Need<AudioSource>(ctrl);
                psrc.playOnAwake = false; psrc.spatialBlend = 1f; psrc.clip = Clip("Buzz");
                var pulse = Need<HapticPulseSound>(ctrl);
                pulse.pulseClip = Clip("Buzz"); pulse.loudness = 0.6f; pulse.handName = side;
                EditorUtility.SetDirty(pulse);
                log.Append(side + " ok (poke " + (poke != null) + "); ");
            }

            // 5: spatial hum on the Target Board
            var board = Find("Target Board");
            var hum = Need<AudioSource>(board);
            hum.clip = Clip("Target Hum"); hum.playOnAwake = true; hum.loop = true; hum.volume = 0.5f;
            hum.spatialBlend = 1f; hum.rolloffMode = AudioRolloffMode.Logarithmic; hum.minDistance = 1f; hum.maxDistance = 12f;
            hum.dopplerLevel = 0f;

            // 6: HitFeedback on the Game Ball
            var ball = Find("Game Ball");
            var hit = Need<HitFeedback>(ball);
            hit.hitSound = Clip("Hit Thud"); hit.hitAmplitude = 0.8f; hit.hitDuration = 0.25f;

            // Mini Task 1: the Light On button is a UI button, which never raises Select on the poke
            // interactor. A Simple Interactable with a Poke Filter turns the press into Select Entered.
            log.Append(PokeTarget("Light On") + "; ");

            // Feedback read-out (Game view only)
            var mon = Find("Feedback Monitor"); if (mon == null) mon = new GameObject("Feedback Monitor");
            var fm = Need<FeedbackMonitor>(mon);
            fm.hum = hum; fm.listener = Camera.main != null ? Camera.main.transform : null;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, false)); EditorBuildSettings.scenes = list.ToArray(); }
            int audioCount = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            return log + "audio sources=" + audioCount + " saved " + ScenePath;
        }

        public static string PokeAxisName = "Z";
        public static string PokeTarget(string name)
        {
            var go = Find(name);
            if (go == null) return "no " + name;
            var rt = (RectTransform)go.transform;
            var box = Need<BoxCollider>(go);
            box.center = new Vector3(rt.rect.center.x, rt.rect.center.y, 0f);
            box.size = new Vector3(rt.rect.width, rt.rect.height, 20f);
            Need<XRSimpleInteractable>(go);
            var filter = Need<UnityEngine.XR.Interaction.Toolkit.Filtering.XRPokeFilter>(go);
            var so = new SerializedObject(filter);
            var it = so.GetIterator(); var names = new StringBuilder();
            while (it.Next(true)) if (it.propertyPath.Contains("PokeDirection") || it.propertyPath.Contains("AngleThreshold")) names.Append(it.propertyPath + "=" + (it.propertyType == SerializedPropertyType.Enum ? it.enumNames[it.enumValueIndex] : it.propertyType == SerializedPropertyType.Boolean ? it.boolValue.ToString() : "") + " ");
            var dir = so.FindProperty("m_PokeConfiguration.m_Constant.m_PokeDirection") ?? so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_PokeDirection");
            if (dir != null) dir.enumValueIndex = System.Array.IndexOf(dir.enumNames, PokeAxisName);
            var ang = so.FindProperty("m_PokeConfiguration.m_ConstantValue.m_EnablePokeAngleThreshold"); if (ang != null) ang.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "poke target " + name + " [" + names + "] set=" + (dir != null);
        }

        static T Need<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c != null ? c : Undo.AddComponent<T>(go); }
        static T Need<T>(Component c) where T : Component => Need<T>(c.gameObject);

        static void Events(SimpleHapticFeedback f, bool hover, bool enter, bool exit)
        {
            f.playHoverEntered = hover; f.playHoverExited = false; f.playHoverCanceled = false;
            f.playSelectEntered = enter; f.playSelectExited = exit; f.playSelectCanceled = false;
        }
    }
}
