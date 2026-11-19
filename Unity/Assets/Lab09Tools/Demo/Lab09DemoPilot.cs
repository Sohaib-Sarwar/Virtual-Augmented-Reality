using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace Lab09.Demo
{
    /// <summary>
    /// Scripted "virtual user" for recording the Lab 09 demo video.
    ///
    /// It does not touch any interactable directly. Instead it writes head and
    /// controller poses plus grip / trigger buttons into the XR Interaction
    /// Simulator's own device state, exactly where the simulator stores what the
    /// keyboard and mouse produce. The simulator then drives the simulated
    /// headset and controllers, and every hover, grab, socket and poke in the
    /// video happens through the normal XR Interaction Toolkit path.
    ///
    /// Not part of the scene: the recorder (Tools > Lab 09 > Record Demo Video)
    /// adds it at runtime, so the lab scene is still played with the keyboard.
    /// </summary>
    [DefaultExecutionOrder(-31000)]
    public class Lab09DemoPilot : MonoBehaviour
    {
        public static Lab09DemoPilot Instance { get; private set; }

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
            throw new Exception("Lab09DemoPilot: object not found: " + name);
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
                case "far": body = FarAttachFar(); break;
                case "mini2": body = MiniTask2(); break;
                case "mini3": body = MiniTask3(); break;
                case "mini4": body = MiniTask4(); break;
                case "idle": body = Idle(); break;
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

        IEnumerator Hold(string name, float seconds)
        {
            currentHold = name;
            if (pauseAtHolds)
            {
                isHolding = true;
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

        // ------------------------------------------------------- routines

        IEnumerator Idle() { while (true) yield return null; }

        Vector3 StandAt(string anchor, float back, float side = 0f)
        {
            var a = Find(anchor);
            var p = a.position - a.forward * back + a.right * side;
            p.y = m_HeadPos.y;
            return p;
        }

        IEnumerator Video()
        {
            float eye = m_HeadPos.y;
            var area = Find("Interaction Area");
            var tableFwd = area.forward; var tableRight = area.right;
            float areaYaw = area.eulerAngles.y;
            Vector3 stand = area.position - tableFwd * 0.78f; stand.y = eye;

            // 0. Step up to the table.
            yield return Head(stand, areaYaw, 42f, 0.9f, false);
            yield return Rest(0.3f);

            // 1. Info Orb: hover (yellow), select (green shell), activate (light).
            var orb = P("Info Orb");
            var rHome = HeadPoint(0.16f, -0.38f, 0.3f);
            yield return Aim(true, orb, 0.45f, rHome);
            yield return Hold("orb_hover", 0.35f);
            yield return Grip(true, true, 0.2f);
            yield return Hold("orb_select", 0.3f);
            yield return Trigger(true, true, 0.15f);
            yield return Hold("orb_activate", 0.35f);
            yield return Trigger(true, false, 0.05f);
            yield return Grip(true, false, 0.12f);

            // 2. Near grab: Grab Cube.
            var cube = P("Grab Cube");
            var down = Quaternion.LookRotation(tableFwd * 0.6f + Vector3.down, tableFwd);
            yield return Reach(true, cube + Vector3.up * 0.09f, down, 0.4f);
            yield return Reach(true, cube + Vector3.up * 0.02f, down, 0.18f);
            yield return Grip(true, true, 0.15f);
            yield return Reach(true, cube + Vector3.up * 0.3f + tableRight * 0.05f, Quaternion.Euler(10f, areaYaw - 25f, 0f), 0.4f);
            yield return Hold("cube_near", 0.25f);
            yield return Reach(true, cube + Vector3.up * 0.075f - tableFwd * 0.1f + tableRight * 0.04f, down, 0.35f);
            yield return Wait(0.2f);
            yield return Grip(true, false, 0.15f);

            // 3. Far grab: the Ball flies to the hand (Far Attach Mode = Near).
            var ball = P("Ball");
            rHome = HeadPoint(0.2f, -0.4f, 0.28f);
            yield return Aim(true, ball, 0.35f, rHome);
            yield return Grip(true, true, 0.45f);
            yield return Hold("ball_far", 0.3f);
            yield return Reach(true, P("Ball") + Vector3.zero, Quaternion.Euler(20f, areaYaw - 10f, 0f), 0.01f);
            yield return HoldTo(true, area.position + Vector3.up * 0.9f - tableFwd * 0.26f - tableRight * 0.12f, Quaternion.Euler(30f, areaYaw, 0f), 0.4f);
            yield return Wait(0.25f);
            yield return Grip(true, false, 0.1f);

            // 4. Torch: held by its Attach Point, trigger turns it on.
            var torch = Find("Torch");
            var grip = Find("Attach Point");
            yield return Reach(true, grip.position + Vector3.up * 0.07f, Quaternion.LookRotation(torch.forward, Vector3.up), 0.4f);
            yield return Reach(true, grip.position, Quaternion.LookRotation(torch.forward, Vector3.up), 0.15f);
            yield return Grip(true, true, 0.15f);
            var aimPt = area.position + Vector3.up * 0.8f + tableFwd * 0.15f - tableRight * 0.25f;
            var torchHand = HeadPoint(0.16f, -0.28f, 0.35f);
            yield return Hand(true, torchHand, Quaternion.LookRotation(aimPt - torchHand, Vector3.up), 0.4f);
            yield return Trigger(true, true, 0.2f);
            yield return Hold("torch_on", 0.5f);
            var aimPt2 = area.position + Vector3.up * 0.8f + tableFwd * 0.1f + tableRight * 0.15f;
            yield return Aim(true, aimPt2, 0.3f);
            yield return Trigger(true, false, 0.05f);
            var torchDrop = area.position + Vector3.up * 0.86f - tableFwd * 0.14f + tableRight * 0.2f;
            yield return HoldTo(true, torchDrop, Quaternion.LookRotation(-tableRight + tableFwd * 0.3f, Vector3.up), 0.4f);
            yield return Wait(0.25f);
            yield return Grip(true, false, 0.1f);

            // 5. Plank with both hands.
            var plank = Find("Plank");
            var pl = plank.position - plank.right * 0.32f;
            var pr = plank.position + plank.right * 0.32f;
            var dn = Quaternion.LookRotation(tableFwd * 0.5f + Vector3.down, tableFwd);
            yield return Head(stand + tableFwd * 0.15f, areaYaw, 45f, 0.25f, false);
            yield return Hands(ControllerFor(m_LeftCtrl, NearPoint(false), pl + Vector3.up * 0.08f, dn), dn,
                               ControllerFor(m_RightCtrl, NearPoint(true), pr + Vector3.up * 0.08f, dn), dn, 0.4f);
            yield return Hands(ControllerFor(m_LeftCtrl, NearPoint(false), pl + Vector3.up * 0.01f, dn), dn,
                               ControllerFor(m_RightCtrl, NearPoint(true), pr + Vector3.up * 0.01f, dn), dn, 0.15f);
            m_LGrip = true; yield return Wait(0.06f);
            m_RGrip = true; yield return Wait(0.12f);
            var lift = Vector3.up * 0.32f - tableFwd * 0.1f;
            var tilt = Vector3.up * 0.14f;
            var flat = Quaternion.Euler(20f, areaYaw, 0f);
            yield return Hands(m_LPos + lift - tilt * 0.5f, flat, m_RPos + lift + tilt, flat, 0.5f);
            yield return Hold("plank_two_hands", 0.35f);
            yield return Hands(m_LPos - lift + tilt * 0.5f + Vector3.up * 0.04f, dn, m_RPos - lift - tilt + Vector3.up * 0.04f, dn, 0.4f);
            m_LGrip = false; m_RGrip = false;
            yield return Wait(0.1f);

            // 6. Key -> Key Socket -> door swings open.
            var key = Find("Key");
            var keyRot = Quaternion.LookRotation(key.forward, Vector3.up);
            yield return Rest(0.2f);
            yield return Reach(true, key.position + Vector3.up * 0.06f, keyRot, 0.35f);
            yield return Reach(true, key.position, keyRot, 0.12f);
            yield return Grip(true, true, 0.12f);
            var socket = Find("Key Socket");
            var doorStand = socket.position - socket.forward * 0.75f - socket.right * 0.38f; doorStand.y = eye;
            yield return Head(doorStand, socket.eulerAngles.y + 22f, 22f, 1.3f, true);
            var keyHeld = Find("Key");
            yield return Hand(true, socket.position - socket.forward * 0.12f + (m_RPos - keyHeld.position), socket.rotation * Quaternion.identity, 0.35f);
            yield return Hand(true, socket.position + (m_RPos - keyHeld.position), m_RRot, 0.2f);
            yield return Hold("key_hover", 0.12f);
            yield return Grip(true, false, 0.1f);
            yield return Hand(true, HeadPoint(0.2f, -0.4f, 0.3f), RestRot(), 0.3f);
            yield return Hold("door_open", 0.55f);

            // 7. Poke the Control Panel: Light On.
            var panel = Find("Control Panel");
            var pStand = panel.position - Flat(-panel.forward) * -0.45f; // overwritten below
            pStand = panel.position + Flat(-panel.forward) * 0.5f; pStand.y = eye;
            yield return Head(pStand, Yaw(Flat(panel.forward)), 35f, 1.0f, true);
            yield return PokeButton("Light On", 0.3f);
            yield return Hold("poke_light", 0.3f);

            // 8. Lab task: Reveal Key -> Gate Key appears.
            yield return PokeButton("Reveal Key", 0.3f);
            yield return Hold("gate_key_revealed", 0.3f);
            var gk = Find("Gate Key");
            var gkGrip = Find("Gate Key Grip");
            var gkRot = Quaternion.LookRotation(gk.forward, Vector3.up);
            yield return Reach(true, gkGrip.position + Vector3.up * 0.06f, gkRot, 0.3f);
            yield return Reach(true, gkGrip.position, gkRot, 0.12f);
            yield return Grip(true, true, 0.12f);

            // 9. Walk through the open door to the vault gate.
            var gs = Find("Gate Key Socket");
            var gateStand = gs.position - gs.forward * 0.75f - gs.right * 0.38f; gateStand.y = eye;
            var mid = Find("Door Panel").parent.parent.position + Find("Door Panel").parent.parent.forward * 0.6f; mid.y = eye;
            yield return Head(mid, gs.eulerAngles.y + 10f, 12f, 0.9f, true);
            yield return Head(gateStand, gs.eulerAngles.y + 22f, 20f, 0.8f, true);
            var gHeld = Find("Gate Key");
            yield return Hand(true, gs.position - gs.forward * 0.12f + (m_RPos - Find("Gate Key Grip").position), gs.rotation, 0.3f);
            yield return Hand(true, gs.position + (m_RPos - Find("Gate Key Grip").position), m_RRot, 0.18f);
            yield return Grip(true, false, 0.1f);
            yield return Hand(true, HeadPoint(0.2f, -0.4f, 0.3f), RestRot(), 0.25f);
            yield return Hold("gate_open", 0.7f);

            // 10. Carry the Star Core out with both hands and place it on the pedestal.
            var core = Find("Star Core");
            var gate = Find("Gate Hinge").parent;
            var inStand = gate.position + gate.forward * 0.05f; inStand.y = eye;
            yield return Head(inStand, gate.eulerAngles.y, 40f, 0.6f, false);
            var cpos = core.position;
            float r = 0.21f;
            var side = Quaternion.Euler(0f, m_Yaw, 0f) * Vector3.right;
            var lRot = Quaternion.LookRotation(Body * Vector3.forward + Vector3.down * 0.3f, Vector3.up) * Quaternion.Euler(0, 0, 70f);
            var rRot = Quaternion.LookRotation(Body * Vector3.forward + Vector3.down * 0.3f, Vector3.up) * Quaternion.Euler(0, 0, -70f);
            yield return Hands(ControllerFor(m_LeftCtrl, NearPoint(false), cpos - side * (r + 0.02f), lRot), lRot,
                               ControllerFor(m_RightCtrl, NearPoint(true), cpos + side * (r + 0.02f), rRot), rRot, 0.45f);
            m_LGrip = true; yield return Wait(0.06f);
            m_RGrip = true; yield return Wait(0.12f);
            yield return Hands(m_LPos + Vector3.up * 0.2f, m_LRot, m_RPos + Vector3.up * 0.2f, m_RRot, 0.3f);
            yield return Hold("core_two_hands", 0.2f);
            var ped = Find("Core Socket");
            var pedFlat = ped.position; pedFlat.y = eye;
            var away = Flat(pedFlat - gate.position).normalized;
            var pedStand = pedFlat - Flat(ped.position - gate.position).normalized * 0.55f;
            pedStand = pedFlat + Flat(gate.position - ped.position).normalized * 0.6f; pedStand.y = eye;
            yield return Head(pedStand, Yaw(Flat(ped.position - pedStand)), 38f, 1.2f, true);
            // Lower the core onto the socket.
            var heldCentre = (m_LPos + m_RPos) * 0.5f;
            var coreNow = Find("Star Core").position;
            var delta = ped.position + Vector3.up * 0.02f - coreNow;
            yield return Hands(m_LPos + delta, m_LRot, m_RPos + delta, m_RRot, 0.5f);
            yield return Hold("core_hover", 0.12f);
            m_LGrip = false; yield return Wait(0.05f);
            m_RGrip = false; yield return Wait(0.1f);
            yield return Hands(m_LPos - Body * Vector3.right * 0.15f + Vector3.up * 0.05f, m_LRot,
                               m_RPos + Body * Vector3.right * 0.15f + Vector3.up * 0.05f, m_RRot, 0.3f);
            yield return Head(m_HeadPos - Body * Vector3.forward * 0.6f + Vector3.up * 0.05f, m_Yaw, 8f, 0.8f, true);
            yield return Hold("beacon_on", 1.6f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        // 4d with Far Attach Mode = Far: the ball stays at the end of the ray.
        IEnumerator FarAttachFar()
        {
            var area = Find("Interaction Area");
            float eye = m_HeadPos.y;
            Vector3 stand = area.position - area.forward * 0.78f; stand.y = eye;
            if (m_RightNF != null) m_RightNF.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractorFarAttachMode.Far;
            yield return Head(stand, area.eulerAngles.y, 40f, 0.6f, false);
            yield return Rest(0.2f);
            var rHome = HeadPoint(0.2f, -0.4f, 0.28f);
            yield return Aim(true, P("Ball"), 0.4f, rHome);
            yield return Grip(true, true, 0.4f);
            yield return Aim(true, area.position + Vector3.up * 1.25f + area.right * 0.1f, 0.6f);
            yield return Hold("far_mode_far", 0.5f);
            yield return Aim(true, area.position + Vector3.up * 0.85f, 0.4f);
            yield return Grip(true, false, 0.4f);
            if (m_RightNF != null) m_RightNF.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractorFarAttachMode.Near;
        }

        // Mini Task 2: two-handed scaling ticked, pulling the hands apart scales the plank.
        IEnumerator MiniTask2()
        {
            var area = Find("Interaction Area");
            float eye = m_HeadPos.y;
            float areaYaw = area.eulerAngles.y;
            var tableFwd = area.forward;
            Vector3 stand = area.position - tableFwd * 0.65f; stand.y = eye;
            var plank = Find("Plank");
            var gt = plank.GetComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
            gt.allowTwoHandedScaling = true;
            yield return Head(stand, areaYaw, 38f, 0.6f, false);
            var pl = plank.position - plank.right * 0.32f;
            var pr = plank.position + plank.right * 0.32f;
            var dn = Quaternion.LookRotation(tableFwd * 0.5f + Vector3.down, tableFwd);
            yield return Hands(ControllerFor(m_LeftCtrl, NearPoint(false), pl + Vector3.up * 0.01f, dn), dn,
                               ControllerFor(m_RightCtrl, NearPoint(true), pr + Vector3.up * 0.01f, dn), dn, 0.5f);
            m_LGrip = true; yield return Wait(0.06f);
            m_RGrip = true; yield return Wait(0.15f);
            var lift = Vector3.up * 0.3f - tableFwd * 0.1f;
            var flat = Quaternion.Euler(20f, areaYaw, 0f);
            yield return Hands(m_LPos + lift, flat, m_RPos + lift, flat, 0.5f);
            var apart = area.right * 0.22f;
            yield return Hands(m_LPos - apart, m_LRot, m_RPos + apart, m_RRot, 0.8f);
            yield return Hold("mini2_scaled", 0.8f);
            yield return Hands(m_LPos + apart, m_LRot, m_RPos - apart, m_RRot, 0.6f);
            yield return Hands(m_LPos - lift + Vector3.up * 0.03f, dn, m_RPos - lift + Vector3.up * 0.03f, dn, 0.5f);
            m_LGrip = false; m_RGrip = false;
            yield return Wait(0.2f);
            gt.allowTwoHandedScaling = false;
        }

        // Mini Task 3: the Grab Cube is held at the lock, but the Key Socket ignores it.
        IEnumerator MiniTask3()
        {
            var area = Find("Interaction Area");
            float eye = m_HeadPos.y;
            Vector3 stand = area.position - area.forward * 0.78f; stand.y = eye;
            yield return Head(stand, area.eulerAngles.y, 42f, 0.6f, false);
            var cube = P("Grab Cube");
            var down = Quaternion.LookRotation(area.forward * 0.6f + Vector3.down, area.forward);
            yield return Reach(true, cube + Vector3.up * 0.02f, down, 0.5f);
            yield return Grip(true, true, 0.2f);
            var socket = Find("Key Socket");
            var doorStand = socket.position - socket.forward * 0.75f - socket.right * 0.38f; doorStand.y = eye;
            yield return Head(doorStand, socket.eulerAngles.y + 22f, 22f, 1.5f, true);
            var held = Find("Grab Cube");
            yield return Hand(true, socket.position + (m_RPos - held.position), socket.rotation, 0.5f);
            yield return Hold("mini3_cube_at_lock", 0.8f);
            yield return Grip(true, false, 0.8f);
            yield return Hold("mini3_cube_dropped", 0.8f);
        }

        // Mini Task 4: poke Hide Cube on the Lab 06 Object Panel.
        IEnumerator MiniTask4()
        {
            float eye = m_HeadPos.y;
            var btn = Find("Hide Cube Button") as RectTransform;
            var canvas = btn.GetComponentInParent<Canvas>().transform;
            var centre = btn.TransformPoint(btn.rect.center);
            var stand = centre + Flat(-canvas.forward).normalized * 0.55f; stand.y = eye;
            yield return Head(stand, Yaw(Flat(canvas.forward)), Mathf.Clamp(-Mathf.Atan2(centre.y - eye, 0.55f) * Mathf.Rad2Deg, -30f, 40f), 1.6f, true);
            yield return PokeButton("Hide Cube Button", 0.5f);
            yield return Hold("mini4_poked", 0.8f);
        }
    }
}
