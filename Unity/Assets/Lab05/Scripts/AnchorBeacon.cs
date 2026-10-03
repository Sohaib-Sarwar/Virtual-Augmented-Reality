using UnityEngine;

namespace Lab05
{
    /// <summary>
    /// Makes a teleportation anchor readable from across the scene.
    ///
    /// A bare <c>TeleportationAnchor</c> is invisible until the teleport ray happens to
    /// land on it, which makes "teleport to every anchor" a hunt. This drives a slow
    /// pulsing ring plus a vertical light shaft so each anchor advertises itself, and
    /// brightens as the user gets close so the nearest destination stands out.
    ///
    /// Colours are pushed through a <see cref="MaterialPropertyBlock"/> rather than by
    /// touching <c>Renderer.material</c>. Reading <c>.material</c> clones the material
    /// on first access and that clone is never freed, so a scene with five beacons
    /// would leak five materials every time it is entered.
    /// </summary>
    [AddComponentMenu("Lab 05/Anchor Beacon")]
    public sealed class AnchorBeacon : MonoBehaviour
    {
        [Header("Parts")]
        [Tooltip("Ring that scales and fades outward. Optional.")]
        [SerializeField] private Transform ring;

        [Tooltip("Vertical shaft of light. Optional.")]
        [SerializeField] private Transform shaft;

        [Tooltip("Renderers tinted by this beacon.")]
        [SerializeField] private Renderer[] tinted = new Renderer[0];

        [Header("Look")]
        [SerializeField] private Color color = new Color(0.212f, 0.773f, 0.839f);
        [SerializeField, Range(0.1f, 4f)] private float pulsesPerSecond = 0.5f;
        [SerializeField, Range(1f, 12f)] private float emissionBase = 2.2f;
        [SerializeField, Range(0f, 12f)] private float emissionNear = 5.5f;

        [Header("Proximity")]
        [Tooltip("Distance at which the beacon reaches full brightness.")]
        [SerializeField] private float nearDistance = 6f;
        [SerializeField] private float farDistance = 28f;

        [Header("Ring motion")]
        [SerializeField] private float ringMinScale = 0.85f;
        [SerializeField] private float ringMaxScale = 1.35f;
        [SerializeField] private float ringSpinDegreesPerSecond = 14f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private MaterialPropertyBlock block;
        private Transform viewer;
        private Vector3 ringBaseScale = Vector3.one;
        private Vector3 shaftBaseScale = Vector3.one;
        private float phase;

        private void Awake()
        {
            block = new MaterialPropertyBlock();

            if (ring != null) ringBaseScale = ring.localScale;
            if (shaft != null) shaftBaseScale = shaft.localScale;

            // Desynchronise beacons so they do not all pulse in lockstep.
            phase = Mathf.Repeat(transform.position.x * 0.37f + transform.position.z * 0.71f, 1f);
        }

        private void OnEnable() => viewer = ResolveViewer();

        private Transform ResolveViewer()
        {
            Camera camera = Camera.main;
            return camera != null ? camera.transform : null;
        }

        private void Update()
        {
            if (viewer == null)
            {
                viewer = ResolveViewer();
                if (viewer == null)
                    return;
            }

            float distance = Vector3.Distance(viewer.position, transform.position);
            float closeness = 1f - Mathf.Clamp01(Mathf.InverseLerp(nearDistance, farDistance, distance));

            // Triangle-ish pulse, eased so it breathes rather than blinks.
            float t = Mathf.Repeat(Time.time * pulsesPerSecond + phase, 1f);
            float pulse = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(t * 2f - 1f));

            float emission = Mathf.Lerp(emissionBase, emissionNear, closeness) * (0.70f + pulse * 0.55f);

            block.Clear();
            block.SetColor(BaseColorId, color * emission);
            block.SetColor(ColorId, color * emission);

            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] != null)
                    tinted[i].SetPropertyBlock(block);
            }

            if (ring != null)
            {
                float scale = Mathf.Lerp(ringMinScale, ringMaxScale, pulse);
                ring.localScale = new Vector3(ringBaseScale.x * scale, ringBaseScale.y, ringBaseScale.z * scale);
                ring.Rotate(Vector3.up, ringSpinDegreesPerSecond * Time.deltaTime, Space.Self);
            }

            if (shaft != null)
            {
                float breathe = Mathf.Lerp(0.94f, 1.06f, pulse);
                shaft.localScale = new Vector3(shaftBaseScale.x * breathe, shaftBaseScale.y, shaftBaseScale.z * breathe);
            }
        }

        private void OnDisable()
        {
            // Hand the renderers back to their shared material so a disabled beacon
            // does not keep a stale override on screen.
            if (block == null)
                return;

            block.Clear();
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] != null)
                    tinted[i].SetPropertyBlock(null);
            }
        }

        /// <summary>Lets the scene builder configure a freshly created beacon.</summary>
        public void Configure(Transform ringTransform, Transform shaftTransform, Renderer[] renderers, Color tint)
        {
            ring = ringTransform;
            shaft = shaftTransform;
            tinted = renderers ?? new Renderer[0];
            color = tint;
        }
    }
}
