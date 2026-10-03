using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace Lab05
{
    /// <summary>
    /// Watches the Lab 05 locomotion stack and publishes a snapshot of what it is
    /// doing: current speed, whether the user is standing on something, which turn
    /// style is live, and how many times each provider has fired.
    ///
    /// This exists so the on-screen HUD (and the marker, and anything else) can read
    /// one tidy struct instead of each poking at XRI internals. It is read-only: it
    /// never drives locomotion, so switching it off changes nothing about how the rig
    /// behaves.
    ///
    /// Put it on the Locomotion GameObject; it finds the providers in its own children.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Lab 05/Locomotion Telemetry")]
    public sealed class LocomotionTelemetry : MonoBehaviour
    {
        [Header("Rig (left empty = found automatically)")]
        [Tooltip("Transform whose motion counts as 'the user moving'. Normally the XR Origin.")]
        [SerializeField] private Transform rigRoot;

        [Tooltip("Left-hand controller manager. Used to report which turn style is active.")]
        [SerializeField] private ControllerInputActionManager leftController;

        [Tooltip("Right-hand controller manager.")]
        [SerializeField] private ControllerInputActionManager rightController;

        // Providers, resolved once on enable.
        private ContinuousMoveProvider move;
        private SnapTurnProvider snapTurn;
        private ContinuousTurnProvider continuousTurn;
        private GravityProvider gravity;
        private JumpProvider jump;
        private TeleportationProvider teleport;
        private CharacterController character;

        private Vector3 previousPosition;
        private float smoothedSpeed;
        private float airborneSince = -1f;

        /// <summary>Horizontal speed of the rig in metres per second, lightly smoothed.</summary>
        public float Speed { get; private set; }

        /// <summary>Peak horizontal speed seen this session.</summary>
        public float PeakSpeed { get; private set; }

        /// <summary>True while the gravity provider reports the body resting on a collider.</summary>
        public bool IsGrounded { get; private set; } = true;

        /// <summary>Seconds since the user last left the ground, or 0 while grounded.</summary>
        public float AirborneTime { get; private set; }

        /// <summary>Height of the rig above whatever it last stood on.</summary>
        public float HeightAboveGround { get; private set; }

        public int JumpCount { get; private set; }
        public int TeleportCount { get; private set; }
        public int SnapTurnCount { get; private set; }
        public int ContinuousTurnCount { get; private set; }

        /// <summary>Which provider most recently took control, for the HUD's status line.</summary>
        public string ActiveProvider { get; private set; } = "Idle";

        /// <summary>"Snap" or "Smooth" -- whichever the right controller is currently set to.</summary>
        public string TurnStyle { get; private set; } = "Snap";

        public float MoveSpeedSetting => move != null ? move.moveSpeed : 0f;
        public float SnapTurnAmount => snapTurn != null ? snapTurn.turnAmount : 0f;
        public float ContinuousTurnSpeed => continuousTurn != null ? continuousTurn.turnSpeed : 0f;
        public float JumpHeightSetting => jump != null ? jump.jumpHeight : 0f;
        public bool GravityEnabled => gravity != null && gravity.useGravity;

        /// <summary>Raised whenever a teleport completes, so visuals can react.</summary>
        public event Action Teleported;

        private void OnEnable()
        {
            ResolveReferences();
            Subscribe();

            if (rigRoot != null)
                previousPosition = rigRoot.position;
        }

        private void OnDisable()
        {
            // Every handler added in Subscribe is removed here. XRI providers outlive
            // this component in the scene, so a missed unsubscribe would keep this
            // object alive and fire callbacks into a disabled component.
            Unsubscribe();
        }

        private void ResolveReferences()
        {
            if (rigRoot == null)
            {
                var origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
                rigRoot = origin != null ? origin.transform : transform.parent;
            }

            if (rigRoot != null && character == null)
                character = rigRoot.GetComponent<CharacterController>();

            // Explicit == null, not ??=. The null-coalescing operators bypass Unity's
            // overloaded equality, so a destroyed component would read as non-null.
            if (move == null) move = GetComponentInChildren<ContinuousMoveProvider>(true);
            if (snapTurn == null) snapTurn = GetComponentInChildren<SnapTurnProvider>(true);
            if (continuousTurn == null) continuousTurn = GetComponentInChildren<ContinuousTurnProvider>(true);
            if (gravity == null) gravity = GetComponentInChildren<GravityProvider>(true);
            if (jump == null) jump = GetComponentInChildren<JumpProvider>(true);
            if (teleport == null) teleport = GetComponentInChildren<TeleportationProvider>(true);
        }

        private void Subscribe()
        {
            if (move != null) move.locomotionStarted += OnMoveStarted;
            if (snapTurn != null) snapTurn.locomotionStarted += OnSnapTurnStarted;
            if (continuousTurn != null) continuousTurn.locomotionStarted += OnContinuousTurnStarted;
            if (jump != null) jump.locomotionStarted += OnJumpStarted;
            if (teleport != null) teleport.locomotionEnded += OnTeleportEnded;
            if (gravity != null) gravity.onGroundedChanged.AddListener(OnGroundedChanged);
        }

        private void Unsubscribe()
        {
            if (move != null) move.locomotionStarted -= OnMoveStarted;
            if (snapTurn != null) snapTurn.locomotionStarted -= OnSnapTurnStarted;
            if (continuousTurn != null) continuousTurn.locomotionStarted -= OnContinuousTurnStarted;
            if (jump != null) jump.locomotionStarted -= OnJumpStarted;
            if (teleport != null) teleport.locomotionEnded -= OnTeleportEnded;
            if (gravity != null) gravity.onGroundedChanged.RemoveListener(OnGroundedChanged);
        }

        private void OnMoveStarted(LocomotionProvider _) => ActiveProvider = "Continuous Move";

        private void OnSnapTurnStarted(LocomotionProvider _)
        {
            SnapTurnCount++;
            ActiveProvider = "Snap Turn";
        }

        private void OnContinuousTurnStarted(LocomotionProvider _)
        {
            ContinuousTurnCount++;
            ActiveProvider = "Continuous Turn";
        }

        private void OnJumpStarted(LocomotionProvider _)
        {
            JumpCount++;
            ActiveProvider = "Jump";
        }

        private void OnTeleportEnded(LocomotionProvider _)
        {
            TeleportCount++;
            ActiveProvider = "Teleport";

            // The rig was moved instantly; reset the speed sampler so the HUD does not
            // report a several-hundred-metres-per-second spike for one frame.
            if (rigRoot != null)
                previousPosition = rigRoot.position;

            smoothedSpeed = 0f;
            Teleported?.Invoke();
        }

        private void OnGroundedChanged(bool grounded)
        {
            IsGrounded = grounded;
            airborneSince = grounded ? -1f : Time.time;
        }

        private void Update()
        {
            if (rigRoot == null)
                return;

            Vector3 current = rigRoot.position;
            Vector3 delta = current - previousPosition;
            delta.y = 0f;

            float instant = Time.deltaTime > 1e-5f ? delta.magnitude / Time.deltaTime : 0f;

            // Ignore teleport-sized jumps: anything past 20 m/s is not locomotion.
            if (instant > 20f)
                instant = 0f;

            smoothedSpeed = Mathf.Lerp(smoothedSpeed, instant, 1f - Mathf.Exp(-12f * Time.deltaTime));
            Speed = smoothedSpeed < 0.02f ? 0f : smoothedSpeed;
            if (Speed > PeakSpeed)
                PeakSpeed = Speed;

            previousPosition = current;

            AirborneTime = airborneSince < 0f ? 0f : Time.time - airborneSince;

            // Distance down to whatever is below, measured from just under the body.
            Vector3 probe = current + Vector3.up * 0.2f;
            HeightAboveGround = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 60f,
                                                ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, hit.distance - 0.2f)
                : -1f;

            // The right controller owns turning in this lab, so it decides the style.
            var turnOwner = rightController != null ? rightController : leftController;
            if (turnOwner != null)
                TurnStyle = turnOwner.smoothTurnEnabled ? "Smooth" : "Snap";

            if (Speed <= 0f && ActiveProvider == "Continuous Move")
                ActiveProvider = IsGrounded ? "Idle" : "Falling";
            else if (!IsGrounded && AirborneTime > 0.25f && ActiveProvider != "Jump")
                ActiveProvider = "Falling";
        }

        /// <summary>Lets the builder wire the controllers without touching private fields.</summary>
        public void Bind(Transform rig, ControllerInputActionManager left, ControllerInputActionManager right)
        {
            rigRoot = rig;
            leftController = left;
            rightController = right;
        }
    }
}
