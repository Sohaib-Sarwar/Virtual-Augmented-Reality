using TMPro;
using UnityEngine;

namespace Lab06
{
    /// <summary>
    /// Drives the Object Panel's target: the slider resizes it, the dropdown recolours
    /// it, and the label echoes the current size.
    ///
    /// The public surface is exactly what the handout specifies — <c>SetSize(float)</c>
    /// and <c>SetColor(int)</c>, with a <c>sizeLabel</c> field and a <c>colors</c>
    /// array in the dropdown's option order — so the UI events bind to it the same way.
    ///
    /// Two things are done differently from the handout listing, both deliberate:
    ///
    /// 1. <b>Colour goes through a MaterialPropertyBlock.</b> The listing uses
    ///    <c>GetComponent&lt;Renderer&gt;().material.color</c>. Reading <c>.material</c>
    ///    clones the shared material on first access and that clone is never released,
    ///    so every scene load leaks one material. A property block changes the colour
    ///    with no allocation and no clone.
    ///
    /// 2. <b>Size is clamped and the label is built from a cached StringBuilder.</b>
    ///    A slider dragged in VR fires on every frame of the drag; naive string
    ///    concatenation there produces garbage continuously.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Lab 06/Cube Controller")]
    public sealed class CubeController : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("Label that echoes the current size. Assigned by the scene builder.")]
        public TMP_Text sizeLabel;

        [Tooltip("Must match the Color Dropdown's option order.")]
        public Color[] colors =
        {
            Color.white,
            new Color(0.78f, 0.27f, 0.24f),   // red
            new Color(0.35f, 0.62f, 0.42f),   // green
            new Color(0.21f, 0.47f, 0.72f)    // blue
        };

        [Header("Limits")]
        [SerializeField] private float minSize = 0.5f;
        [SerializeField] private float maxSize = 5f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly System.Text.StringBuilder builder = new System.Text.StringBuilder(16);
        private MaterialPropertyBlock block;
        private Renderer targetRenderer;
        private Vector3 baseScale;

        /// <summary>Current size, so other UI can read it back.</summary>
        public float CurrentSize { get; private set; } = 1f;

        /// <summary>Index of the colour last chosen from the dropdown.</summary>
        public int CurrentColorIndex { get; private set; }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            targetRenderer = GetComponentInChildren<Renderer>();
            baseScale = transform.localScale;
            ApplyColor(0);
        }

        /// <summary>Called by the Size Slider's On Value Changed (Dynamic float).</summary>
        public void SetSize(float size)
        {
            CurrentSize = Mathf.Clamp(size, minSize, maxSize);
            // Scale relative to the authored size, so a non-unit cube is not snapped
            // to 1 m the first time the slider moves.
            transform.localScale = baseScale * CurrentSize;

            if (sizeLabel == null)
                return;

            builder.Clear();
            builder.Append("Size: ").Append(CurrentSize.ToString("0.00"));
            sizeLabel.text = builder.ToString();
        }

        /// <summary>Called by the Color Dropdown's On Value Changed (Dynamic int).</summary>
        public void SetColor(int index)
        {
            if (colors == null || colors.Length == 0)
                return;

            ApplyColor(Mathf.Clamp(index, 0, colors.Length - 1));
        }

        private void ApplyColor(int index)
        {
            CurrentColorIndex = index;

            if (targetRenderer == null || block == null)
                return;

            Color colour = colors[index];
            targetRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, colour);   // URP Lit
            block.SetColor(ColorId, colour);       // built-in fallback
            targetRenderer.SetPropertyBlock(block);
        }

        /// <summary>Lets the scene builder set the label without touching serialisation.</summary>
        public void Bind(TMP_Text label) => sizeLabel = label;
    }
}
