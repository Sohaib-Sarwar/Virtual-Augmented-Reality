using UnityEngine;

/// <summary>
/// LAB TASK – the "fully script-controlled" GameObject.
///
/// Demonstrates Unity's execution order by printing a numbered message from
///   Awake -> OnEnable -> Start -> FixedUpdate -> Update -> LateUpdate
/// and modifies, every frame while the scene runs:
///   position  (kinematic figure-8 path via Rigidbody.MovePosition)
///   rotation  (continuous spin via Rigidbody.MoveRotation)
///   scale     (pulsing transform.localScale)
///   colour    (hue cycle on material colour + emission)
///   collider  (BoxCollider size + Physics Material swapped every few seconds)
///   Rigidbody (switches kinematic <-> dynamic, random mass, damping, gravity, impulse)
///
/// Input (Section 13): Space = jump/drop, hold Left Shift = speed boost,
/// T = swap collider now, click the object = jump (OnMouseDown).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(MeshRenderer))]
public class ScriptedShowcase : MonoBehaviour
{
    public enum Mode { KinematicPath, PhysicsDrop, Returning }

    [Header("Position – figure-8 path (kinematic mode)")]
    public Vector3 pathCenter = new Vector3(0.5f, 1.1f, -5f);
    public float pathRadius = 3.5f;
    [Tooltip("Radians per second along the path")]
    public float pathSpeed = 0.8f;
    public float bobHeight = 0.3f;
    public float bobSpeed = 2f;
    [Tooltip("Speed multiplier while Left Shift is held")]
    public float boostMultiplier = 3f;

    [Header("Rotation")]
    public Vector3 spinDegreesPerSecond = new Vector3(0f, 120f, 45f);

    [Header("Scale")]
    public float baseScale = 1.2f;
    public float scalePulseAmount = 0.3f;
    [Tooltip("Pulses per second")]
    public float scalePulseSpeed = 0.5f;

    [Header("Colour")]
    public float hueCycleSpeed = 0.15f;
    [Range(0f, 1f)] public float saturation = 0.85f;
    public float emissionStrength = 1.2f;

    [Header("Collider")]
    [Tooltip("Physics Materials cycled on the BoxCollider at runtime")]
    public PhysicsMaterial[] colliderMaterials;
    public float colliderSwapInterval = 3f;
    public float expandedColliderSize = 1.25f;

    [Header("Rigidbody")]
    public bool autoDrop = true;
    [Tooltip("Seconds between automatic kinematic -> dynamic switches")]
    public float dropInterval = 9f;
    public float dropDuration = 3.5f;
    public float jumpVelocity = 7f;
    public float returnDuration = 1.2f;

    [Header("Console logging")]
    public float periodicLogInterval = 3f;

    public Mode CurrentMode => mode;
    public string Status => status;
    public int CollisionCount => hits;

    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    Rigidbody rb;
    BoxCollider box;
    Renderer rend;
    Material mat;

    Mode mode = Mode.KinematicPath;
    Quaternion spinRotation = Quaternion.identity;
    Vector3 returnFrom;
    float pathAngle, modeTimer, dropTimer, colliderTimer, logTimer, hue, currentScale;
    int colliderIndex, hits;
    bool colliderExpanded, boost, hovered;
    bool loggedFixedUpdate, loggedUpdate, loggedLateUpdate;
    string status = "";

    // ------------------------------------------------------------------
    // 1. INITIALISATION EVENTS
    // ------------------------------------------------------------------
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        rend = GetComponent<Renderer>();
        mat = rend.material;              // per-object instance, the shared asset stays untouched
        mat.EnableKeyword("_EMISSION");
        Log("1. Awake()      – called first when the script instance loads (even if this component is disabled). References cached here.");
    }

    void OnEnable()
    {
        Log("2. OnEnable()   – called every time the object/component becomes enabled and active.");
    }

    void Start()
    {
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        spinRotation = transform.rotation;
        currentScale = baseScale;
        Log("3. Start()      – called after ALL Awake() calls, just before the first Update(). Initial state: kinematic, gravity off.");
    }

    // ------------------------------------------------------------------
    // 2. PHYSICS EVENTS (fixed time step)
    // ------------------------------------------------------------------
    void FixedUpdate()
    {
        if (!loggedFixedUpdate)
        {
            loggedFixedUpdate = true;
            Log($"4. FixedUpdate() – first physics step (fixed dt = {Time.fixedDeltaTime:0.000}s). Rigidbody movement is done here.");
        }

        float dt = Time.fixedDeltaTime;
        switch (mode)
        {
            case Mode.KinematicPath:
                pathAngle += pathSpeed * (boost ? boostMultiplier : 1f) * dt;
                spinRotation *= Quaternion.Euler(spinDegreesPerSecond * dt);
                rb.MovePosition(PathPoint(pathAngle));         // POSITION
                rb.MoveRotation(spinRotation);                 // ROTATION
                break;

            case Mode.Returning:
                modeTimer += dt;
                pathAngle += pathSpeed * dt;
                spinRotation *= Quaternion.Euler(spinDegreesPerSecond * dt);
                float t = Mathf.SmoothStep(0f, 1f, modeTimer / returnDuration);
                rb.MovePosition(Vector3.Lerp(returnFrom, PathPoint(pathAngle), t));
                rb.MoveRotation(spinRotation);
                if (modeTimer >= returnDuration)
                {
                    mode = Mode.KinematicPath;
                    Log("Back on the scripted path (kinematic mode).");
                }
                break;

            case Mode.PhysicsDrop:
                // Gravity, collisions and bouncing are handled by the physics engine.
                break;
        }
    }

    // ------------------------------------------------------------------
    // 3. FRAME UPDATE EVENTS
    // ------------------------------------------------------------------
    void Update()
    {
        if (!loggedUpdate)
        {
            loggedUpdate = true;
            Log($"5. Update()     – first frame (frame {Time.frameCount}). Runs once per frame: input, scale, colour, collider changes.");
        }

        HandleInput();

        // SCALE – smooth pulse
        currentScale = baseScale + Mathf.Sin(Time.time * scalePulseSpeed * Mathf.PI * 2f) * scalePulseAmount;
        transform.localScale = Vector3.one * currentScale;

        // COLOUR – hue cycle on base colour and emission
        hue = Mathf.Repeat(hue + hueCycleSpeed * Time.deltaTime, 1f);
        Color c = Color.HSVToRGB(hue, saturation, 1f);
        mat.color = c;
        float glow = emissionStrength * (mode == Mode.PhysicsDrop ? 2.5f : 1f) * (hovered ? 2f : 1f);
        mat.SetColor(EmissionColorId, c * glow);

        // COLLIDER – swap size + physics material on a timer
        colliderTimer += Time.deltaTime;
        if (colliderTimer >= colliderSwapInterval) SwapCollider("timer");

        // RIGIDBODY – switch to dynamic physics on a timer, then come back
        if (mode == Mode.KinematicPath && autoDrop)
        {
            dropTimer += Time.deltaTime;
            if (dropTimer >= dropInterval) EnterDropMode("auto timer");
        }
        else if (mode == Mode.PhysicsDrop)
        {
            modeTimer += Time.deltaTime;
            if (modeTimer >= dropDuration) ExitDropMode();
        }

        logTimer += Time.deltaTime;
        if (logTimer >= periodicLogInterval)
        {
            logTimer = 0f;
            Log($"Update() tick   – frame {Time.frameCount}, mode={mode}, scale={currentScale:0.00}, hue={hue:0.00}, mass={rb.mass:0.0}, kinematic={rb.isKinematic}");
        }
    }

    void LateUpdate()
    {
        if (!loggedLateUpdate)
        {
            loggedLateUpdate = true;
            Log("6. LateUpdate() – runs after every Update() of this frame. Used here for a safety check and the status text.");
        }

        // Safety net: if the object got knocked out of the arena, put it back on its path.
        Vector3 p = transform.position;
        if (p.y < -5f || Mathf.Abs(p.x) > 16f || Mathf.Abs(p.z) > 16f) ResetToPath();

        status = $"Mode: {mode}\nScale: {currentScale:0.00}   Hue: {hue:0.00}\n" +
                 $"Collider: size {box.size.x:0.00}, {(box.sharedMaterial ? box.sharedMaterial.name : "default")}\n" +
                 $"Rigidbody: mass {rb.mass:0.0}, kinematic {rb.isKinematic}, gravity {rb.useGravity}\n" +
                 $"Collisions: {hits}";
    }

    // ------------------------------------------------------------------
    // 4. COLLISION + MOUSE EVENTS
    // ------------------------------------------------------------------
    void OnCollisionEnter(Collision collision)
    {
        hits++;
        if (hits <= 5 || hits % 10 == 0)
            Log($"OnCollisionEnter() with '{collision.gameObject.name}' (impact {collision.relativeVelocity.magnitude:0.0} m/s) – total hits: {hits}");
    }

    void OnMouseDown() => EnterDropMode("mouse click (OnMouseDown)");
    void OnMouseEnter() => hovered = true;
    void OnMouseExit() => hovered = false;

    // ------------------------------------------------------------------
    // 5. DESTRUCTION EVENTS
    // ------------------------------------------------------------------
    void OnDisable() => Log("OnDisable()    – object/component disabled.");

    void OnDestroy()
    {
        if (mat != null) Destroy(mat);   // clean up the runtime material instance
        Log("OnDestroy()    – object destroyed (e.g. when you stop Play mode).");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    void HandleInput()
    {
        if (InputCompat.GetKeyDown(KeyCode.Space)) EnterDropMode("Space key (GetKeyDown)");

        boost = InputCompat.GetKey(KeyCode.LeftShift);
        if (InputCompat.GetKeyDown(KeyCode.LeftShift)) Log("Speed boost ON  (GetKey LeftShift held)");
        if (InputCompat.GetKeyUp(KeyCode.LeftShift)) Log("Speed boost OFF (GetKeyUp LeftShift)");

        if (InputCompat.GetKeyDown(KeyCode.T)) SwapCollider("T key");
    }

    Vector3 PathPoint(float a)
    {
        // Figure-8 (Lissajous) path around pathCenter, with a small vertical bob.
        return pathCenter + new Vector3(
            Mathf.Cos(a) * pathRadius,
            Mathf.Sin(Time.time * bobSpeed) * bobHeight,
            Mathf.Sin(a * 2f) * pathRadius * 0.5f);
    }

    void SwapCollider(string reason)
    {
        colliderTimer = 0f;
        colliderExpanded = !colliderExpanded;
        box.size = Vector3.one * (colliderExpanded ? expandedColliderSize : 1f);

        string matName = "default";
        if (colliderMaterials != null && colliderMaterials.Length > 0)
        {
            colliderIndex = (colliderIndex + 1) % colliderMaterials.Length;
            box.sharedMaterial = colliderMaterials[colliderIndex];
            if (box.sharedMaterial) matName = box.sharedMaterial.name;
        }
        Log($"Collider changed ({reason}) – size {box.size.x:0.00}, physics material '{matName}'");
    }

    public void EnterDropMode(string reason)
    {
        if (mode != Mode.KinematicPath) return;
        mode = Mode.PhysicsDrop;
        modeTimer = 0f;
        dropTimer = 0f;

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.mass = Random.Range(1f, 4f);
        rb.linearDamping = 0.1f;
        rb.angularDamping = 0.05f;
        rb.AddForce(Vector3.up * jumpVelocity, ForceMode.VelocityChange);
        rb.AddTorque(Random.onUnitSphere * 8f, ForceMode.VelocityChange);

        Log($"Rigidbody -> DYNAMIC ({reason}): gravity on, mass {rb.mass:0.0}, linearDamping {rb.linearDamping}, impulse up {jumpVelocity} m/s");
    }

    void ExitDropMode()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = false;
        rb.isKinematic = true;
        returnFrom = rb.position;
        spinRotation = rb.rotation;
        mode = Mode.Returning;
        modeTimer = 0f;
        Log("Rigidbody -> KINEMATIC: gravity off, returning to the scripted path.");
    }

    void ResetToPath()
    {
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.position = PathPoint(pathAngle);
        transform.position = rb.position;
        mode = Mode.KinematicPath;
        Log("LateUpdate() safety check: object left the arena – reset to its path.");
    }

    void Log(string message)
    {
        Debug.Log($"<color=#4FC3F7>[Showcase]</color> {message}", this);
    }
}
