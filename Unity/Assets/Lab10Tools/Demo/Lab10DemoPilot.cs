using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace Lab10.Demo
{
    /// <summary>
    /// Scripted "virtual user" for recording the Lab 10 demo video.
    ///
    /// It does not touch any interactable directly. Instead it writes head and
    /// controller poses plus grip / trigger buttons into the XR Interaction
    /// Simulator's own device state, exactly where the simulator stores what the
    /// keyboard and mouse produce. The simulator then drives the simulated
    /// headset and controllers, and every hover, grab, socket and poke in the
    /// video happens through the normal XR Interaction Toolkit path.
    ///
    /// Not part of the scene: the recorder (Tools > Lab 10 > Record Demo Video)
    /// adds it at runtime, so the lab scene is still played with the keyboard.
    /// </summary>
    [DefaultExecutionOrder(-31000)]
    public class Lab10DemoPilot : MonoBehaviour
    {
        public static Lab10DemoPilot Instance { get; private set; }

        [Tooltip("Stop at every hold point until Resume() is called (used for screenshots).")]
        public bool pauseAtHolds;
        public float speed = 1f;
        public float eyeHeight = 1.62f;

        public bool isHolding { get; private set; }
        public string currentHold { get; private set; } = "";
        public bool running { get; private set; }
        public bool finished { get; private set; }
        public string lastError { get; private set; } = "";
        public event Action Finished;

        XRInteractionSimulator m_Sim;
        FieldInfo m_FLeft, m_FRight, m_FLeftEuler, m_FRightEuler, m_FHmd, m_FEyeEuler;
        Transform m_Offset, m_Head, m_LeftCtrl, m_RightCtrl;
        NearFarInteractor m_LeftNF, m_RightNF;
        XRPokeInteractor m_RightPoke;
        bool m_Ready, m_Driving;

        // World-space targets written to the simulator every frame.
        Vector3 m_HeadPos; float m_Yaw, m_Pitch;
        Vector3 m_LPos, m_RPos; Quaternion m_LRot = Quaternion.identity, m_RRot = Quaternion.identity;
        bool m_LGrip, m_RGrip, m_LTrig, m_RTrig;

        readonly Dictionary<string, Transform> m_Cache = new Dictionary<string, Transform>();

        InputSettings.BackgroundBehavior m_OldBackground;
        InputSettings.EditorInputBehaviorInPlayMode m_OldEditorInput;
        bool m_SettingsChanged;

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (m_SettingsChanged && InputSystem.settings != null)
            {
                InputSystem.settings.backgroundBehavior = m_OldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = m_OldEditorInput;
            }
        }

        // The simulated XR devices must keep receiving state while the editor is not the
        // focused window (e.g. while the Recorder runs), so focus is ignored for the run.
        void KeepDevicesAlive()
        {
            Application.runInBackground = true;
            if (Time.captureFramerate == 0) Time.captureFramerate = 30;   // fixed game time: editor stalls cannot distort a throw
            var settings = InputSystem.settings;
            if (settings == null || m_SettingsChanged) return;
            m_OldBackground = settings.backgroundBehavior;
            m_OldEditorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            m_SettingsChanged = true;
        }

        // ------------------------------------------------------------ setup

        public bool Init()
        {
            if (m_Ready) return true;
            KeepDevicesAlive();
            try { var gb = GameObject.Find("Game Ball"); if (gb != null && gb.GetComponent<CollisionProbe>() == null) gb.AddComponent<CollisionProbe>(); } catch { }
            m_Sim = FindFirstObjectByType<XRInteractionSimulator>();
            if (m_Sim == null) { lastError = "No XR Interaction Simulator in the scene."; return false; }

            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            var t = typeof(XRInteractionSimulator);
            m_FLeft = t.GetField("m_LeftControllerState", F);
            m_FRight = t.GetField("m_RightControllerState", F);
            m_FLeftEuler = t.GetField("m_LeftControllerEuler", F);
            m_FRightEuler = t.GetField("m_RightControllerEuler", F);
            m_FHmd = t.GetField("m_HMDState", F);
            m_FEyeEuler = t.GetField("m_CenterEyeEuler", F);
            if (m_FLeft == null || m_FRight == null || m_FHmd == null)
            { lastError = "Simulator fields not found (XRI version changed?)."; return false; }

            var cam = Camera.main;
            if (cam == null) { lastError = "No main camera."; return false; }
            m_Head = cam.transform;
            m_Offset = m_Head.parent;
            m_LeftCtrl = Find("Left Controller");
            m_RightCtrl = Find("Right Controller");
            m_LeftNF = m_LeftCtrl.GetComponentInChildren<NearFarInteractor>(true);
            m_RightNF = m_RightCtrl.GetComponentInChildren<NearFarInteractor>(true);
            m_RightPoke = m_RightCtrl.GetComponentInChildren<XRPokeInteractor>(true);

            m_HeadPos = m_Head.position;
            // Stand up: a standing adult's eyes, measured from the rig's floor.
            var rig = m_Offset.parent != null ? m_Offset.parent : m_Offset;
            m_HeadPos.y = rig.position.y + eyeHeight;
            var e = m_Head.rotation.eulerAngles;
            m_Yaw = e.y; m_Pitch = Signed(e.x);
            m_LPos = m_LeftCtrl.position; m_LRot = m_LeftCtrl.rotation;
            m_RPos = m_RightCtrl.position; m_RRot = m_RightCtrl.rotation;
            m_Ready = true;
            return true;
        }

        static float Signed(float a) => a > 180f ? a - 360f : a;

        public Transform Find(string name)
        {
            if (m_Cache.TryGetValue(name, out var c) && c != null) return c;
            foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr.name == name && tr.gameObject.scene.IsValid())
                {
                    m_Cache[name] = tr;
                    return tr;
                }
            }
            throw new Exception("Lab10DemoPilot: object not found: " + name);
        }

        void Update()
        {
            if (m_Driving) Apply();
        }

        void Apply()
        {
            var inv = Quaternion.Inverse(m_Offset.rotation);

            var h = (XRSimulatedHMDState)m_FHmd.GetValue(m_Sim);
            var headRot = inv * Quaternion.Euler(m_Pitch, m_Yaw, 0f);
            var headPos = m_Offset.InverseTransformPoint(m_HeadPos);
            h.centerEyePosition = headPos; h.devicePosition = headPos;
            h.centerEyeRotation = headRot; h.deviceRotation = headRot;
            h.isTracked = true;
            m_FHmd.SetValue(m_Sim, h);
            if (m_FEyeEuler != null)
                m_FEyeEuler.SetValue(m_Sim, new Vector3(m_Pitch, Signed(headRot.eulerAngles.y), 0f));

            WriteController(m_FLeft, m_FLeftEuler, m_LPos, m_LRot, m_LGrip, m_LTrig, inv);
            WriteController(m_FRight, m_FRightEuler, m_RPos, m_RRot, m_RGrip, m_RTrig, inv);
        }

        void WriteController(FieldInfo field, FieldInfo eulerField, Vector3 pos, Quaternion rot,
                             bool grip, bool trigger, Quaternion inv)
        {
            var s = (XRSimulatedControllerState)field.GetValue(m_Sim);
            s.devicePosition = m_Offset.InverseTransformPoint(pos);
            s.deviceRotation = inv * rot;
            s.isTracked = true;
            s.grip = grip ? 1f : 0f;
            s.trigger = trigger ? 1f : 0f;
            s.WithButton(ControllerButton.GripButton, grip);
            s.WithButton(ControllerButton.TriggerButton, trigger);
            field.SetValue(m_Sim, s);
            eulerField?.SetValue(m_Sim, s.deviceRotation.eulerAngles);
        }

        // --------------------------------------------------------- run API

        public void Play(string routine)
        {
            if (!Init()) { Debug.LogError(lastError); return; }
            StopAllCoroutines();
            finished = false;
            StartCoroutine(Run(routine));
        }

        public void Resume() { isHolding = false; }

        IEnumerator Run(string routine)
        {
            running = true; m_Driving = true;
            IEnumerator body;
            switch (routine)
            {
                case "video": body = Video(); break;
                case "lab14video": body = Lab14Video(); break;
                case "lab14spatial": body = Lab14Spatial(); break;
                case "lab14hit": body = Lab14Hit(); break;
                case "lab14poke": body = Lab14Poke(); break;
                case "lab14grab": body = Lab14Grab(); break;
                case "lab14near": body = Lab14Near(); break;
                case "cubes": body = CubeTests(true); break;
                case "probe": body = CubeTests(false); break;
                case "drop": body = ThrowRoutine("Game Ball", false); break;
                case "throw": body = ThrowRoutine("Game Ball", true); break;
                case "float": body = FloatRoutine(); break;
                case "mini2": body = MiniTask2(); break;
                case "base": body = BaseGame(); break;
                case "basec": body = BaseConsole(); break;
                case "game1": body = EndlessGame(new[] { true, false, false, false }, "Ali"); break;
                case "game2": body = EndlessGame(new[] { true, true, false, true, false, false }, "Sohaib"); break;
                case "aimtest": body = AimTest(); break;
                case "idle": body = Idle(); break;
                case "clicktest": body = ClickTest(); break;
                case "opentest": body = OpenTest(); break;
                default: lastError = "Unknown routine " + routine; running = false; yield break;
            }
            yield return Guard(body);
            running = false; finished = true;
            Finished?.Invoke();
        }

        IEnumerator Guard(IEnumerator body)
        {
            // Runs a routine and its nested routines, logging exceptions instead of
            // silently freezing the recording.
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                bool moved;
                try { moved = top.MoveNext(); }
                catch (Exception ex) { lastError = ex.Message; Debug.LogException(ex); yield break; }
                if (!moved) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return top.Current;
            }
        }

        // ------------------------------------------------------ primitives

        static float Ease(float x) => x * x * x * (x * (6f * x - 15f) + 10f);

        IEnumerator Tween(float duration, Action<float> step)
        {
            duration /= Mathf.Max(0.05f, speed);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                step(Ease(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            step(1f);
        }

        IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds / Mathf.Max(0.05f, speed);
            while (Time.time < end) yield return null;
        }

        IEnumerator Hold(string name, float seconds) => Hold(name, seconds, true);

        IEnumerator Hold(string name, float seconds, bool freeze)
        {
            currentHold = name.Replace(' ', '_');
            if (pauseAtHolds)
            {
                isHolding = true;
                if (freeze) Debug.Break();      // freeze physics at this exact moment for the screenshot
                while (isHolding) yield return null;
            }
            else yield return Wait(seconds);
        }

        Quaternion Body => Quaternion.Euler(0f, m_Yaw, 0f);

        /// <summary>A point relative to the head, in the head's yaw frame (x right, y up, z forward).</summary>
        Vector3 HeadPoint(float x, float y, float z) => m_HeadPos + Body * new Vector3(x, y, z);

        Quaternion RestRot(float pitch = 15f, float yawOffset = 0f) => Quaternion.Euler(pitch, m_Yaw + yawOffset, 0f);

        IEnumerator Head(Vector3 pos, float yaw, float pitch, float duration, bool carryHands)
        {
            Vector3 p0 = m_HeadPos; float y0 = m_Yaw, pt0 = m_Pitch;
            float y1 = y0 + Mathf.DeltaAngle(y0, yaw);
            // Hands relative to the body at the start, so they can be carried along.
            var body0 = Quaternion.Euler(0f, y0, 0f);
            var inv0 = Quaternion.Inverse(body0);
            Vector3 lRel = inv0 * (m_LPos - p0), rRel = inv0 * (m_RPos - p0);
            Quaternion lRelR = inv0 * m_LRot, rRelR = inv0 * m_RRot;
            yield return Tween(duration, k =>
            {
                m_HeadPos = Vector3.Lerp(p0, pos, k);
                m_Yaw = Mathf.Lerp(y0, y1, k);
                m_Pitch = Mathf.Lerp(pt0, pitch, k);
                if (carryHands)
                {
                    var b = Quaternion.Euler(0f, m_Yaw, 0f);
                    m_LPos = m_HeadPos + b * lRel; m_LRot = b * lRelR;
                    m_RPos = m_HeadPos + b * rRel; m_RRot = b * rRelR;
                }
            });
        }

        IEnumerator Look(float yaw, float pitch, float duration) => Head(m_HeadPos, yaw, pitch, duration, false);

        IEnumerator LookAt(Vector3 target, float duration, bool carryHands = false)
        {
            var d = target - m_HeadPos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return Head(m_HeadPos, yaw, pitch, duration, carryHands);
        }

        IEnumerator Hand(bool right, Vector3 pos, Quaternion rot, float duration)
        {
            Vector3 p0 = right ? m_RPos : m_LPos;
            Quaternion r0 = right ? m_RRot : m_LRot;
            yield return Tween(duration, k =>
            {
                var p = Vector3.Lerp(p0, pos, k);
                var r = Quaternion.Slerp(r0, rot, k);
                if (right) { m_RPos = p; m_RRot = r; } else { m_LPos = p; m_LRot = r; }
            });
        }

        IEnumerator Hands(Vector3 lp, Quaternion lr, Vector3 rp, Quaternion rr, float duration)
        {
            Vector3 l0 = m_LPos, r0 = m_RPos; Quaternion lq0 = m_LRot, rq0 = m_RRot;
            yield return Tween(duration, k =>
            {
                m_LPos = Vector3.Lerp(l0, lp, k); m_LRot = Quaternion.Slerp(lq0, lr, k);
                m_RPos = Vector3.Lerp(r0, rp, k); m_RRot = Quaternion.Slerp(rq0, rr, k);
            });
        }

        /// <summary>Turn a controller so its ray points at a world point.</summary>
        IEnumerator Aim(bool right, Vector3 target, float duration, Vector3? from = null)
        {
            Vector3 pos = from ?? (right ? m_RPos : m_LPos);
            var rot = Quaternion.LookRotation(target - pos, Vector3.up);
            return Hand(right, pos, rot, duration);
        }

        // Where the controller has to be so that one of its child points lands on a world point.
        Vector3 ControllerFor(Transform controller, Transform childPoint, Vector3 world, Quaternion rot)
        {
            var local = controller.InverseTransformPoint(childPoint.position);
            return world - rot * Vector3.Scale(local, controller.lossyScale);
        }

        Transform NearPoint(bool right)
        {
            var nf = right ? m_RightNF : m_LeftNF;
            var caster = nf != null ? nf.nearInteractionCaster as Component : null;
            if (caster is SphereInteractionCaster sphere && sphere.castOrigin != null) return sphere.castOrigin;
            return nf != null ? nf.transform : (right ? m_RightCtrl : m_LeftCtrl);
        }

        /// <summary>Move a hand so its near-grab point touches a world point.</summary>
        IEnumerator Reach(bool right, Vector3 world, Quaternion rot, float duration)
        {
            var ctrl = right ? m_RightCtrl : m_LeftCtrl;
            var target = ControllerFor(ctrl, NearPoint(right), world, rot);
            return Hand(right, target, rot, duration);
        }

        /// <summary>Move a hand so the point a held object is attached to lands on a world point.</summary>
        IEnumerator HoldTo(bool right, Vector3 world, Quaternion rot, float duration)
        {
            var ctrl = right ? m_RightCtrl : m_LeftCtrl;
            var nf = right ? m_RightNF : m_LeftNF;
            var attach = nf != null && nf.attachTransform != null ? nf.attachTransform : NearPoint(right);
            var target = ControllerFor(ctrl, attach, world, rot);
            return Hand(right, target, rot, duration);
        }

        /// <summary>Move the right hand so the poke tip is at a world point.</summary>
        IEnumerator PokeTo(Vector3 world, Quaternion rot, float duration)
        {
            var tip = m_RightPoke != null ? m_RightPoke.attachTransform : m_RightCtrl;
            var target = ControllerFor(m_RightCtrl, tip, world, rot);
            return Hand(true, target, rot, duration);
        }

        IEnumerator Grip(bool right, bool on, float settle = 0.12f)
        {
            if (right) m_RGrip = on; else m_LGrip = on;
            yield return Wait(settle);
        }

        IEnumerator Trigger(bool right, bool on, float settle = 0.1f)
        {
            if (right) m_RTrig = on; else m_LTrig = on;
            yield return Wait(settle);
        }

        IEnumerator Rest(float duration)
        {
            return Hands(HeadPoint(-0.18f, -0.42f, 0.38f), RestRot(), HeadPoint(0.18f, -0.42f, 0.38f), RestRot(), duration);
        }

        Vector3 P(string name) => Find(name).position;

        // Press a UI button by poking it from the front.
        IEnumerator PokeButton(string buttonName, float approach = 0.35f)
        {
            var rt = Find(buttonName) as RectTransform;
            var canvas = rt.GetComponentInParent<Canvas>().transform;
            var front = -canvas.forward;                    // side the user reads
            var centre = rt.TransformPoint(rt.rect.center);
            var rot = Quaternion.LookRotation(-front, canvas.up) * Quaternion.Euler(10f, 0f, 0f);
            yield return PokeTo(centre + front * 0.06f, rot, approach);
            yield return PokeTo(centre - front * 0.012f, rot, 0.22f);
            yield return Wait(0.12f);
            yield return PokeTo(centre + front * 0.07f, rot, 0.2f);
        }


        // ------------------------------------------------------- Lab 14 routines

        public static string lab14 = "";
        public static float hitTestAmplitude = 0.2f;

        IEnumerator GrabRelease(bool right, string objectName, float hold = 0.5f)
        {
            var home = right ? HeadPoint(0.17f, -0.36f, 0.3f) : HeadPoint(-0.17f, -0.36f, 0.3f);
            yield return Aim(right, Find(objectName).position, 0.45f, home);
            yield return Wait(0.25f);                           // hover pulse
            yield return Grip(right, true, 0.35f);              // grab: click + pulse
            var up = HeadPoint(right ? 0.12f : -0.12f, -0.2f, 0.45f);
            yield return Hand(right, up, RestRot(-10f), 0.45f);
            yield return Hold((right ? "right" : "left") + "_holding", hold);
            yield return Grip(right, false, 0.3f);              // release: tick + pulse
            yield return Rest(0.3f);
        }

        IEnumerator Lab14Grab()
        {
            yield return StandAtTable(30f, 0.6f, -0.1f);
            yield return Rest(0.3f);
            yield return GrabRelease(true, "Velocity Cube", 0.6f);
            yield return GrabRelease(false, "Kinematic Cube", 0.6f);
        }

        IEnumerator ThrowGameBall()
        {
            yield return StandAtTable(20f, 0.5f);
            yield return Rest(0.25f);
            yield return RayGrab("Game Ball");
            yield return ThrowAt(Find("Target").position, 0.62f, ReleasePoint);
            yield return Wait(0.5f);
            yield return Hold("ball_hit", 0.9f);
            yield return Rest(0.3f);
        }

        Vector3 TargetPoint(float distance)
        {
            var t = Find("Target Board").position;
            var p = t - Flat(Range.forward).normalized * distance;
            p.y = Range.position.y + eyeHeight;
            return p;
        }

        IEnumerator WalkToTarget(float toDistance, float seconds)
        {
            var end = TargetPoint(toDistance);
            var d = Find("Target Board").position - end;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            yield return Head(end, yaw, 8f, seconds, true);
        }

        IEnumerator Lab14Near()
        {
            yield return StandAtTable(10f, 0.5f);
            yield return Rest(0.2f);
            yield return WalkToTarget(1.3f, 3f);
            yield return Look(m_Yaw + 60f, 8f, 1.2f);
            yield return Hold("near_target", 1f);
        }

        IEnumerator Lab14Poke()
        {
            var rt = Find("Light On") as RectTransform;
            var canvas = rt.GetComponentInParent<Canvas>().transform;
            var front = -canvas.forward;
            var centre = rt.TransformPoint(rt.rect.center);
            var stand = centre + Flat(front).normalized * 0.6f; stand.y = centre.y + 0.28f;
            yield return Head(stand, 0f, 0f, 0.01f, false);
            yield return LookAt(centre + Vector3.up * 0.1f, 0.3f);
            yield return Rest(0.3f);
            var rot = Quaternion.LookRotation(-front, canvas.up) * Quaternion.Euler(10f, 0f, 0f);
            yield return PokeTo(centre + front * 0.06f, rot, 0.4f);
            yield return PokeTo(centre - front * 0.012f, rot, 0.25f);
            yield return Wait(0.15f);
            yield return Hold("poke_pressed", 0.6f);
            yield return PokeTo(centre + front * 0.08f, rot, 0.25f);
            yield return Rest(0.3f);
        }

        IEnumerator Lab14Video()
        {
            yield return Lab14Grab();
            yield return ThrowGameBall();
            yield return WalkToTarget(1.2f, 5.5f);
            yield return Look(m_Yaw + 70f, 8f, 1.4f);            // target now on the left
            yield return Wait(1.2f);
            yield return Look(m_Yaw - 70f, 8f, 1.0f);
            yield return Wait(0.8f);
        }

        // ---- measurements (Mini Task 2 and 3): levels read from the Audio Listener output

        readonly float[] m_Buf = new float[2048];

        float Rms(int ch)
        {
            AudioListener.GetOutputData(m_Buf, ch);
            float s = 0f; foreach (var v in m_Buf) s += v * v;
            return Mathf.Sqrt(s / m_Buf.Length);
        }

        static float Db(float a) => a > 1e-6f ? 20f * Mathf.Log10(a) : -120f;

        IEnumerator Measure(string label)
        {
            float l = 0f, r = 0f; int n = 0;
            yield return Wait(0.5f);
            for (int i = 0; i < 20; i++) { l += Rms(0); r += Rms(1); n++; yield return Wait(0.05f); }
            lab14 += $"{label}: L {Db(l / n):0.0} dB, R {Db(r / n):0.0} dB\n";
        }

        IEnumerator Lab14Spatial()
        {
            lab14 = "";
            var hum = Find("Target Board").GetComponent<AudioSource>();
            foreach (var blend in new[] { 0f, 1f })
            {
                hum.spatialBlend = blend;
                foreach (var dist in new[] { 1f, 8f })
                {
                    yield return Head(TargetPoint(dist), RangeYaw, 0f, 0.01f, true);
                    yield return Measure($"blend {blend} dist {dist} facing");
                    yield return Look(RangeYaw + 90f, 0f, 0.01f);     // turn right: target on the left
                    yield return Measure($"blend {blend} dist {dist} turned90");
                }
            }
            hum.spatialBlend = 1f;
        }

        float m_Peak; bool m_Watch; float m_HitAt;

        void OnLog(string msg, string st, LogType t) { if (msg.StartsWith("Hit feedback")) { m_HitAt = Time.time; m_Watch = true; m_Peak = 0f; } }

        IEnumerator PeakWatch()
        {
            while (true)
            {
                if (m_Watch && Time.time - m_HitAt < 0.5f)
                {
                    AudioListener.GetOutputData(m_Buf, 0);
                    foreach (var v in m_Buf) m_Peak = Mathf.Max(m_Peak, Mathf.Abs(v));
                }
                yield return null;
            }
        }

        IEnumerator Lab14Hit()
        {
            
            var hum = Find("Target Board").GetComponent<AudioSource>();
            hum.mute = true;
            var pulses = FindObjectsByType<HapticPulseSound>(FindObjectsSortMode.None);
            foreach (var p in pulses) p.loudness = 0f;           // measure the thud alone
            var hf = Find("Game Ball").GetComponent<HitFeedback>();
            Application.logMessageReceived += OnLog;
            foreach (var amp in new[] { hitTestAmplitude })
            {
                hf.hitAmplitude = amp;
                m_Watch = false; m_Peak = 0f;
                var watcher = StartCoroutine(PeakWatch());
                yield return ThrowGameBall();
                StopCoroutine(watcher);
                lab14 += $"amp {amp}: hit={m_Watch} peak {Db(m_Peak):0.0} dBFS\n";
                yield return Wait(2.0f);
            }
            Application.logMessageReceived -= OnLog;
            hf.hitAmplitude = 0.8f; hum.mute = false;
            foreach (var p in pulses) p.loudness = 0.6f;
        }

        // ------------------------------------------------------- Lab 10 routines

        public static string report = "";
        public static string hits = "";

        /// <summary>Debug aid: records what the Game Ball touches.</summary>
        class CollisionProbe : MonoBehaviour
        {
            void OnCollisionEnter(Collision c) { if (hits.Length < 400) hits += c.gameObject.name + "@" + Time.time.ToString("F1") + "; "; }
        }
        public const float ThrowScale = 2.5f;

        IEnumerator Idle() { while (true) yield return null; }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        Transform Range => Find("Throw Range");
        Vector3 L(float x, float y, float z) => Range.TransformPoint(new Vector3(x, y, z));
        float RangeYaw => Range.eulerAngles.y;

        Transform Attach(bool right)
        {
            var nf = right ? m_RightNF : m_LeftNF;
            return nf != null && nf.attachTransform != null ? nf.attachTransform : NearPoint(right);
        }

        /// <summary>Stand behind the Throw Table, looking down the lane.</summary>
        IEnumerator StandAtTable(float pitch, float dur, float side = 0f)
        {
            var p = L(side, 0f, -0.78f); p.y = Range.position.y + eyeHeight;
            yield return Head(p, RangeYaw, pitch, dur, false);
        }

        /// <summary>Move the controller in a straight line at constant speed, keeping the held object's attach point on the line.</summary>
        IEnumerator LinearHold(bool right, Vector3 from, Vector3 to, Quaternion rot, float duration)
        {
            var ctrl = right ? m_RightCtrl : m_LeftCtrl;
            var attach = Attach(right);
            var local = ctrl.InverseTransformPoint(attach.position);
            var offset = rot * Vector3.Scale(local, ctrl.lossyScale);
            float t = 0f;
            duration /= Mathf.Max(0.05f, speed);
            while (t < duration)
            {
                t += Time.deltaTime;
                var p = Vector3.Lerp(from, to, Mathf.Clamp01(t / duration)) - offset;
                if (right) { m_RPos = p; m_RRot = rot; } else { m_LPos = p; m_LRot = rot; }
                yield return null;
            }
        }

        IEnumerator RayGrab(string objectName, float settle = 0.4f)
        {
            var home = HeadPoint(0.17f, -0.36f, 0.3f);
            yield return Aim(true, Find(objectName).position, 0.4f, home);
            yield return Grip(true, true, settle);
        }


        /// <summary>The real origin of the right ray (the far caster), which is offset and tilted from the controller.</summary>
        Transform RayOrigin()
        {
            var caster = m_RightNF != null ? m_RightNF.farInteractionCaster as Component : null;
            if (caster is UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.InteractionCasterBase cb && cb.castOrigin != null) return cb.castOrigin;
            return m_RightCtrl;
        }

        /// <summary>Closed-loop aim: rotate the controller until the actual ray points at the target.</summary>
        IEnumerator AimPrecise(Vector3 target, float duration, Vector3? from = null)
        {
            Vector3 pos = from ?? m_RPos;
            yield return Hand(true, pos, Quaternion.LookRotation(target - pos, Vector3.up), duration);
            for (int i = 0; i < 8; i++)
            {
                yield return null;
                var o = RayOrigin();
                var want = (target - o.position).normalized;
                var fix = Quaternion.FromToRotation(o.forward, want);
                if (Quaternion.Angle(Quaternion.identity, fix) < 0.05f) break;
                m_RRot = fix * m_RRot;
            }
        }


        void LogHover(string what)
        {
            string hovered = "-";
            if (m_RightNF != null && m_RightNF.TryGetCurrentUIRaycastResult(out var r) && r.gameObject != null) hovered = r.gameObject.name;
            var o = RayOrigin();
            string sel = "?";
            var mod = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentInputModule as UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule : null;
            if (mod != null && mod.GetTrackedDeviceModel(m_RightNF, out var m)) sel = m.select ? "SEL" : "up";
            int es = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length;
            if (report.Length < 2500) report += $"[{what}->{hovered} {sel} es={es} mod={(mod != null)}] ";
        }


        /// <summary>Correct the aim using where the UI ray actually lands, until it is within a few millimetres of the target.</summary>
        IEnumerator HomeIn(Vector3 target, Transform mustHit)
        {
            var aimPoint = target;
            for (int i = 0; i < 8; i++)
            {
                if (m_RightNF == null || !m_RightNF.TryGetCurrentUIRaycastResult(out var r) || r.gameObject == null) { yield return null; continue; }
                var err = r.worldPosition - target;
                bool onTarget = mustHit == null || r.gameObject.transform.IsChildOf(mustHit);
                if (onTarget && err.magnitude < 0.004f) yield break;
                aimPoint -= err;
                yield return AimPrecise(aimPoint, 0.04f);
                yield return null;
            }
        }

        /// <summary>Aim the right ray at a UI element and pull the trigger.</summary>
        IEnumerator Click(string uiName, float aim = 0.35f)
        {
            var rt = Find(uiName) as RectTransform;
            var centre = rt.TransformPoint(rt.rect.center);
            var home = HeadPoint(0.15f, -0.25f, 0.15f);
            yield return AimPrecise(centre, aim, home);
            yield return HomeIn(centre, rt);
            yield return Wait(0.12f);
            LogHover(uiName);
            yield return Trigger(true, true, 0.25f);
            LogHover(uiName + "*");
            yield return Trigger(true, false, 0.15f);
        }

        /// <summary>Ray + trigger on a keyboard key. The ray starts beside the head, so it is behind the keyboard plane.</summary>
        IEnumerator ClickKey(Component key)
        {
            var rt = key.transform as RectTransform;
            var centre = rt.TransformPoint(rt.rect.center);
            var from = HeadPoint(0.12f, -0.12f, 0.0f);
            yield return AimPrecise(centre, 0.14f, from);
            yield return HomeIn(centre, key.transform);
            yield return Wait(0.04f);
            LogHover(key.name);
            yield return Trigger(true, true, 0.2f);
            LogHover(key.name + "*");
            yield return Trigger(true, false, 0.12f);
        }

        /// <summary>Press a UI element by poking it from the front with the right controller.</summary>
        IEnumerator PokeRect(RectTransform rt, float approach = 0.25f)
        {
            var canvas = rt.GetComponentInParent<Canvas>().transform;
            var front = -canvas.forward;
            var centre = rt.TransformPoint(rt.rect.center);
            var rot = Quaternion.LookRotation(-front, canvas.up) * Quaternion.Euler(20f, 0f, 0f);
            yield return PokeTo(centre + front * 0.04f, rot, approach);
            yield return PokeTo(centre - front * 0.01f, rot, 0.1f);
            yield return Wait(0.06f);
            yield return PokeTo(centre + front * 0.045f, rot, 0.1f);
        }

        Transform KeyboardRoot()
        {
            var kb = FindFirstObjectByType<UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.XRKeyboard>();
            return kb != null ? kb.transform : null;
        }

        IEnumerator LookAtKeyboard(float duration)
        {
            var kb = KeyboardRoot();
            if (kb == null) yield break;
            var keys = kb.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.XRKeyboardKey>();
            var c = Vector3.zero; foreach (var k in keys) c += k.transform.position; c /= Mathf.Max(1, keys.Length);
            yield return LookAt(c, duration, false);
        }

        IEnumerator TypeName(string text, string holdBeforeHide = null)
        {
            var keys = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.XRKeyboardKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            bool first = true;
            foreach (var ch in text)
            {
                var c = char.ToLowerInvariant(ch).ToString();
                var key = keys.FirstOrDefault(k => k.character == c && k.isActiveAndEnabled);
                if (key == null) { lastError = "key not found: " + ch; continue; }
                if (first && char.IsUpper(ch))
                {
                    var shift = keys.FirstOrDefault(k => k.keyFunction != null && k.keyFunction.name.Contains("Shift") && k.isActiveAndEnabled);
                    if (shift != null) yield return ClickKey(shift);
                }
                first = false;
                yield return ClickKey(key);
            }
            if (holdBeforeHide != null) yield return Hold(holdBeforeHide, 0.4f, false);
            // close the keyboard with its hide key so it does not cover the Save button
            var hide = keys.FirstOrDefault(k => k.keyFunction != null && k.keyFunction.name.Contains("Hide") && k.isActiveAndEnabled);
            if (hide != null) yield return ClickKey(hide);
            yield return Rest(0.25f);
        }

        /// <summary>
        /// Throw the held object so that it reaches a world point after flightTime seconds.
        /// The hand moves at constant velocity for longer than the throw smoothing window,
        /// so the released velocity is the hand velocity times Throw Velocity Scale.
        /// </summary>
        IEnumerator ThrowAt(Vector3 target, float flightTime, Vector3 release, float scale = ThrowScale, bool aimForGravity = true)
        {
            var g = aimForGravity ? Physics.gravity : Vector3.zero;
            var v0 = (target - release) / flightTime - 0.5f * g * flightTime;
            var vh = v0 / scale;
            const float swing = 0.32f;
            var start = release - vh * swing;
            var rot = Quaternion.LookRotation(Flat(v0).normalized + Vector3.down * 0.15f, Vector3.up);
            // wind up
            yield return HoldTo(true, start, rot, 0.45f);
            yield return Wait(0.1f);
            // constant-speed swing, release while still moving
            yield return LinearHold(true, start, release, rot, swing);
            m_RGrip = false;
            yield return LinearHold(true, release, release + vh * 0.08f, rot, 0.08f);
        }

        Vector3 ReleasePoint => HeadPoint(0.16f, -0.22f, 0.42f);

        IEnumerator ThrowRoutine(string ball, bool toTarget)
        {
            yield return StandAtTable(28f, 0.6f);
            yield return Rest(0.3f);
            yield return RayGrab(ball);
            var target = Find("Target").position;
            // Throw On Detach unticked: a slow simulator-style swing, the ball just drops.
            if (toTarget) yield return ThrowAt(target, 0.62f, ReleasePoint);
            else yield return ThrowAt(target, 0.62f, ReleasePoint, 7.5f);
            yield return Wait(toTarget ? 0.42f : 0.16f);
            yield return Hold(toTarget ? "thrown_arc" : "dropped", 0.9f);
            yield return Rest(0.3f);
        }

        IEnumerator FloatRoutine()
        {
            yield return StandAtTable(18f, 0.6f, 0.15f);
            yield return Rest(0.3f);
            yield return Hold("float_before", 0.3f);
            yield return RayGrab("Float Ball");
            yield return ThrowAt(L(0.6f, 1.55f, 3.6f), 0.5f, ReleasePoint, ThrowScale, false);
            yield return Wait(0.32f);
            yield return Hold("float_thrown", 0.9f);
            yield return Rest(0.3f);
        }

        // Mini Task 2: Throw On Detach unticked, Force Gravity On Detach ticked.
        IEnumerator MiniTask2()
        {
            var fb = Find("Float Ball").GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            fb.throwOnDetach = false;
            yield return StandAtTable(18f, 0.6f, 0.15f);
            yield return Rest(0.3f);
            yield return RayGrab("Float Ball");
            yield return ThrowAt(L(0.6f, 1.55f, 3.6f), 0.5f, ReleasePoint, ThrowScale, false);
            yield return Wait(0.2f);
            yield return Hold("mini2_dropped", 0.9f);
            yield return Rest(0.3f);
            fb.throwOnDetach = true;
        }

        // Section 2: grab each cube, push it into the table, then sideways into the Box Stack.
        IEnumerator CubeTests(bool demo)
        {
            yield return StandAtTable(40f, 0.6f, -0.2f);
            yield return Rest(0.3f);
            var sb = new System.Text.StringBuilder();
            var boxes = new[] { Find("Box 1"), Find("Box 2"), Find("Box 3") };
            foreach (var name in new[] { "Instant Cube", "Kinematic Cube", "Velocity Cube" })
            {
                var cube = Find(name);
                var startCube = cube.position;
                var boxStart = boxes.Select(b => b.position).ToArray();
                var boxRot = boxes.Select(b => b.rotation).ToArray();
                var down = Quaternion.LookRotation(Range.forward * 0.5f + Vector3.down, Range.forward);
                yield return RayGrab(name, 0.35f);
                var above = new Vector3(startCube.x, L(0, 0.95f, 0).y, startCube.z);
                yield return HoldTo(true, above, down, 0.3f);
                // push 8 cm into the table top
                var into = new Vector3(startCube.x, L(0, name == "Velocity Cube" ? 0.73f : 0.67f, 0).y, startCube.z);
                yield return HoldTo(true, into, down, 0.45f);
                yield return Wait(0.25f);
                float tableTop = L(0, 0.75f, 0).y;
                float sink = tableTop - (cube.position.y - 0.05f);
                float lag = Vector3.Distance(cube.position, Attach(true).position);
                yield return Hold(name + "_into_table", 0.15f);
                // sideways through the Box Stack
                var stack = Find("Box Stack").position;
                var through = new Vector3(stack.x, L(0, 0.81f, 0).y, stack.z) + Range.right * 0.25f;
                var side = new Vector3(stack.x, L(0, 0.81f, 0).y, stack.z) - Range.right * 0.25f;
                yield return HoldTo(true, side, down, 0.3f);
                float maxLag = 0f;
                var ctrl = m_RightCtrl;
                {
                    float t = 0f, dur = 0.6f / Mathf.Max(0.05f, speed);
                    var attach = Attach(true);
                    var local = ctrl.InverseTransformPoint(attach.position);
                    var offset = down * Vector3.Scale(local, ctrl.lossyScale);
                    while (t < dur)
                    {
                        t += Time.deltaTime;
                        var p = Vector3.Lerp(side, through, Mathf.SmoothStep(0, 1, t / dur));
                        m_RPos = p - offset; m_RRot = down;
                        maxLag = Mathf.Max(maxLag, Vector3.Distance(cube.position, Attach(true).position));
                        yield return null;
                    }
                }
                yield return Wait(0.3f);
                float moved = boxes.Select((b, i) => Vector3.Distance(b.position, boxStart[i])).Sum();
                yield return Hold(name + "_pushed", 0.15f);
                yield return HoldTo(true, new Vector3(startCube.x, L(0, 0.95f, 0).y, startCube.z), down, 0.3f);
                yield return Grip(true, false, 0.4f);
                sb.AppendLine($"{name}: sink {sink * 100f:F1} cm, lag at rest {lag * 100f:F1} cm, max lag moving {maxLag * 100f:F1} cm, boxes moved {moved * 100f:F1} cm");
                if (!demo)
                {
                    // put things back for a fair comparison of the next cube
                    for (int i = 0; i < boxes.Length; i++)
                    {
                        var rb = boxes[i].GetComponent<Rigidbody>();
                        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                        rb.position = boxStart[i]; rb.rotation = boxRot[i];
                        boxes[i].SetPositionAndRotation(boxStart[i], boxRot[i]);
                    }
                    yield return Wait(0.4f);
                }
                yield return Rest(0.25f);
            }
            report = sb.ToString();
        }

        IEnumerator Miss(int kind)
        {
            yield return RayGrab("Game Ball", 0.35f);
            Vector3 aim = kind == 0 ? L(0.5f, 0f, 2.4f)            // floor of the lane
                        : kind == 1 ? L(1.4f, 1.9f, 5.4f)          // back wall, wide right
                                    : L(-0.9f, 0f, 3.4f);          // deck, short left
            yield return ThrowAt(aim, 0.55f, ReleasePoint);
            yield return Wait(1.75f);
        }

        IEnumerator Hit()
        {
            yield return RayGrab("Game Ball", 0.35f);
            yield return ThrowAt(Find("Target").position + Vector3.up * 0.04f, 0.62f, ReleasePoint);
            yield return Wait(1.75f);
        }

        // Section 5k: five tries, one miss ends the game (base version of ScoreManager).
        IEnumerator BaseGame()
        {
            yield return StandAtTable(20f, 0.6f);
            yield return Rest(0.3f);
            yield return Hit();
            yield return Hold("base_hit1", 0.3f);
            yield return Hit();
            yield return Hold("base_hit2", 0.3f);
            yield return Miss(0);
            yield return Hold("base_gameover", 0.3f);
            yield return LookAt(Find("Score Board").position, 0.6f, true);
            yield return Click("Name Input");
            yield return Wait(0.6f);
            yield return LookAtKeyboard(0.5f);
            yield return Hold("base_keyboard_open", 0.3f, false);
            yield return TypeName("Sohaib", "base_typed");
            yield return LookAt(Find("Score Board").position, 0.5f, true);
            yield return Click("Save Button");
            yield return Hold("base_saved", 0.6f);
        }

        // Mini Task 3: a short game with no pauses, so the Console only holds the game's own lines.
        IEnumerator BaseConsole()
        {
            yield return StandAtTable(20f, 0.6f);
            yield return Rest(0.3f);
            yield return Hit();
            yield return Hit();
            yield return Miss(0);
            yield return LookAt(Find("Score Board").position, 0.6f, true);
            while (true) yield return null;
        }

        // Lab task: endless game, three misses end it, best score kept.
        IEnumerator EndlessGame(bool[] throws, string player)
        {
            yield return StandAtTable(20f, 0.6f);
            yield return Rest(0.3f);
            yield return LookAt(Find("Score Board").position + Vector3.down * 0.15f, 0.5f, true);
            yield return Hold(player + "_start_panel", 0.4f);
            yield return Click("Play Button");
            yield return Hold(player + "_started", 0.2f);
            yield return StandAtTable(20f, 0.4f);
            int n = 0;
            foreach (var hit in throws)
            {
                n++;
                if (hit) yield return Hit(); else yield return Miss(n % 3);
                yield return Hold(player + "_throw" + n, 0.05f);
            }
            yield return LookAt(Find("Score Board").position + Vector3.down * 0.1f, 0.6f, true);
            yield return Hold(player + "_gameover", 0.3f);
            yield return Click("Name Input");
            yield return Wait(0.6f);
            yield return LookAtKeyboard(0.5f);
            yield return TypeName(player, player + "_typed");
            yield return LookAt(Find("Score Board").position + Vector3.down * 0.1f, 0.5f, true);
            yield return Click("Save Button");
            yield return Wait(0.5f);
            yield return Hold(player + "_saved", 1.0f);
        }

        IEnumerator OpenTest()
        {
            yield return LookAt(Find("Score Board").position, 0.4f, false);
            yield return Click("Name Input");
            yield return Wait(0.6f);
            yield return LookAtKeyboard(0.4f);
            var keys = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.XRKeyboardKey>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var k = keys.FirstOrDefault(x => x.character == "s");
            if (k != null) { yield return ClickKey(k); }
            var kb = FindFirstObjectByType<UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.XRKeyboard>();
            var input = Find("Name Input").GetComponent<TMPro.TMP_InputField>();
            report += $"[after s: kb='{(kb ? kb.text : "null")}' open={(kb ? kb.isOpen.ToString() : "-")} input='{input.text}' focused={input.isFocused} sel={(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name : "none")}] ";
            if (k != null) { k.onClick.Invoke(); }
            report += $"[after invoke: kb='{(kb ? kb.text : "null")}' input='{input.text}'] ";
        }

        IEnumerator ClickTest()
        {
            var panel = Find("Game Over Panel").gameObject;
            report += "[panel before=" + panel.activeSelf + "] ";
            yield return LookAt(Find("Score Board").position, 0.4f, false);
            yield return Click("Save Button");
            yield return Wait(0.3f);
            report += "[final=" + Find("Final Score Text").GetComponent<TMPro.TMP_Text>().text.Replace("\n", " ") + "] ";
        }

        // Calibrate the throw: one throw at the target, report where it crossed the board.
        IEnumerator AimTest()
        {
            yield return StandAtTable(20f, 0.6f);
            yield return Rest(0.3f);
            yield return RayGrab("Game Ball", 0.35f);
            var ball = Find("Game Ball");
            var target = Find("Target");
            var tgt = target.position;
            yield return ThrowAt(tgt, 0.62f, ReleasePoint);
            float best = 99f; Vector3 at = Vector3.zero;
            var plane = new Plane(target.forward, target.position);
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                float d = Mathf.Abs(plane.GetDistanceToPoint(ball.position));
                if (d < best) { best = d; at = ball.position; }
                yield return null;
            }
            var off = target.InverseTransformPoint(at);
            report = $"closest {best:F2} m, local offset x {off.x * 0.8f:F2} y {off.y * 0.8f:F2} (m), world {at - tgt}";
        }

        // Demo video: cubes, both balls, then a full endless game that beats the best score.
        IEnumerator Video()
        {
            yield return CubeTests(true);
            yield return ThrowRoutine("Game Ball", true);
            yield return FloatRoutine();
            yield return EndlessGame(new[] { true, true, false, true, false, false }, "Sohaib");
        }
    }
}
