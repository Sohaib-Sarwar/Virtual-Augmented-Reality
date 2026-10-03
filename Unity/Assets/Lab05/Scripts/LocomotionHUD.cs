using System.Text;
using UnityEngine;

namespace Lab05
{
    /// <summary>
    /// Screen-space readout for the Lab 05 locomotion rig.
    ///
    /// Drawn with OnGUI deliberately: the lab is demonstrated and recorded through the
    /// Game view with the XR Interaction Simulator, so a screen-space panel is what
    /// actually ends up in the submitted video. It costs nothing in the headset, where
    /// it simply is not rendered.
    ///
    /// All strings are assembled once per frame in <see cref="Update"/> and only drawn
    /// in OnGUI, because OnGUI runs at least twice a frame and building strings in it
    /// is a steady source of garbage. Every texture this creates is released in
    /// <see cref="OnDestroy"/>.
    ///
    /// Press H to collapse to the title bar.
    /// </summary>
    [RequireComponent(typeof(LocomotionTelemetry))]
    [AddComponentMenu("Lab 05/Locomotion HUD")]
    public sealed class LocomotionHUD : MonoBehaviour
    {
        [Header("Placement")]
        [SerializeField] private Vector2 margin = new Vector2(24f, 24f);
        [SerializeField] private float panelWidth = 352f;

        [Header("Behaviour")]
        [SerializeField] private bool visible = true;
        [SerializeField] private KeyCode toggleKey = KeyCode.H;
        [SerializeField] private string titleText = "LAB 05 — LOCOMOTION IN VR";
        [SerializeField] private string subtitleText = "CS-365 · Virtual and Augmented Reality";

        // --- palette, matched to Lab05Design -----------------------------------
        private static readonly Color PanelFill = new Color(0.063f, 0.075f, 0.086f, 0.90f);
        private static readonly Color PanelEdge = new Color(1f, 1f, 1f, 0.10f);
        private static readonly Color Accent = new Color(0.212f, 0.773f, 0.839f);     // teleport cyan
        private static readonly Color AccentWarm = new Color(0.784f, 0.573f, 0.227f); // brass
        private static readonly Color TextPrimary = new Color(0.949f, 0.933f, 0.902f);
        private static readonly Color TextMuted = new Color(0.624f, 0.655f, 0.682f);
        private static readonly Color Good = new Color(0.357f, 0.620f, 0.416f);
        private static readonly Color Caution = new Color(0.878f, 0.541f, 0.180f);

        private LocomotionTelemetry telemetry;
        private LabIdentity identity;

        // Resolved once in Awake from LabIdentity when one is present, so the student's
        // name is burnt into the Game view for the whole recording.
        private string headerTitle;
        private string headerSubtitle;

        // Generated once, destroyed on teardown.
        private Texture2D panelTexture;
        private Texture2D pixelTexture;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle pillStyle;
        private bool stylesReady;

        // Per-frame cached strings.
        private readonly StringBuilder builder = new StringBuilder(64);
        private string speedText = "0.00 m/s";
        private string stateText = "GROUNDED";
        private string providerText = "Idle";
        private string turnText = "Snap";
        private string countsText = "0 / 0 / 0";
        private string settingsText = "";
        private string heightText = "";
        private Color stateColor;
        private float speedFraction;

        private void Awake()
        {
            telemetry = GetComponent<LocomotionTelemetry>();

            identity = GetComponentInParent<LabIdentity>();
            if (identity == null)
                identity = FindFirstObjectByType<LabIdentity>();

            headerTitle = identity != null ? identity.Greeting : titleText;
            headerSubtitle = identity != null
                ? $"{identity.LabTitle}  ·  {identity.CourseLine}"
                : subtitleText;

            panelTexture = BuildRoundedPanel(64, 10);
            pixelTexture = BuildPixel();
        }

        private void OnDestroy()
        {
            // Textures created with `new Texture2D` are not garbage collected on their
            // own; without this the HUD leaks one panel and one pixel per play session.
            if (panelTexture != null) Destroy(panelTexture);
            if (pixelTexture != null) Destroy(pixelTexture);
        }

        private void Update()
        {
            // Routed through Lab 03's InputCompat so the toggle keeps working if the
            // project is ever switched to "Input System (New)" only, where the classic
            // Input class throws.
            if (InputCompat.GetKeyDown(toggleKey))
                visible = !visible;

            if (telemetry == null)
                return;

            builder.Clear();
            builder.Append(telemetry.Speed.ToString("0.00")).Append(" m/s");
            speedText = builder.ToString();

            // Full bar at 4 m/s, which is comfortably above the 2.5 m/s walk setting.
            speedFraction = Mathf.Clamp01(telemetry.Speed / 4f);

            if (telemetry.IsGrounded)
            {
                stateText = "GROUNDED";
                stateColor = Good;
            }
            else
            {
                builder.Clear();
                builder.Append("AIRBORNE  ").Append(telemetry.AirborneTime.ToString("0.0")).Append('s');
                stateText = builder.ToString();
                stateColor = Caution;
            }

            providerText = telemetry.ActiveProvider;
            turnText = telemetry.TurnStyle;

            builder.Clear();
            builder.Append(telemetry.JumpCount).Append("  /  ")
                   .Append(telemetry.TeleportCount).Append("  /  ")
                   .Append(telemetry.SnapTurnCount);
            countsText = builder.ToString();

            builder.Clear();
            builder.Append("move ").Append(telemetry.MoveSpeedSetting.ToString("0.0"))
                   .Append(" m/s   snap ").Append(telemetry.SnapTurnAmount.ToString("0"))
                   .Append("°   jump ").Append(telemetry.JumpHeightSetting.ToString("0.00")).Append(" m");
            settingsText = builder.ToString();

            builder.Clear();
            if (telemetry.HeightAboveGround < 0f)
            {
                builder.Append("no ground below");
            }
            else
            {
                builder.Append(telemetry.HeightAboveGround.ToString("0.00")).Append(" m above ground");
            }
            heightText = builder.ToString();
        }

        private void OnGUI()
        {
            if (!stylesReady)
                BuildStyles();

            float x = margin.x;
            float y = margin.y;
            float headerHeight = 54f;

            if (!visible)
            {
                DrawPanel(new Rect(x, y, panelWidth, headerHeight));
                DrawHeader(x, y, headerHeight, collapsed: true);
                return;
            }

            float bodyHeight = 232f;
            var panel = new Rect(x, y, panelWidth, headerHeight + bodyHeight);
            DrawPanel(panel);
            DrawHeader(x, y, headerHeight, collapsed: false);

            float cursor = y + headerHeight + 10f;
            float left = x + 18f;
            float contentWidth = panelWidth - 36f;

            // --- speed, with a bar ------------------------------------------
            Row(left, cursor, contentWidth, "SPEED", speedText, Accent);
            cursor += 22f;
            DrawBar(new Rect(left, cursor, contentWidth, 4f), speedFraction, Accent);
            cursor += 16f;

            // --- state pill ---------------------------------------------------
            DrawPill(new Rect(left, cursor, 132f, 20f), stateText, stateColor);
            GUI.color = TextMuted;
            GUI.Label(new Rect(left + 142f, cursor + 1f, contentWidth - 142f, 20f), heightText, labelStyle);
            GUI.color = Color.white;
            cursor += 30f;

            DrawSeparator(left, cursor, contentWidth);
            cursor += 11f;

            // --- live locomotion ----------------------------------------------
            Row(left, cursor, contentWidth, "ACTIVE", providerText, TextPrimary);
            cursor += 21f;
            Row(left, cursor, contentWidth, "TURN STYLE", turnText, AccentWarm);
            cursor += 21f;
            Row(left, cursor, contentWidth, "JUMP / TP / SNAP", countsText, TextPrimary);
            cursor += 27f;

            DrawSeparator(left, cursor, contentWidth);
            cursor += 11f;

            GUI.color = TextMuted;
            GUI.Label(new Rect(left, cursor, contentWidth, 18f), settingsText, labelStyle);
            cursor += 22f;

            GUI.Label(new Rect(left, cursor, contentWidth, 34f),
                      "[ + I/J/K/L  move      ] + J/L  snap turn\n" +
                      "] + I  aim teleport    ] + 1  jump      H  hide",
                      labelStyle);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------- drawing

        private void DrawHeader(float x, float y, float height, bool collapsed)
        {
            // Accent rule down the left edge of the header: cheap, and it gives the
            // panel an anchor so it does not read as a floating grey box.
            GUI.color = Accent;
            GUI.DrawTexture(new Rect(x + 1f, y + 10f, 3f, height - 20f), pixelTexture);
            GUI.color = TextPrimary;
            GUI.Label(new Rect(x + 18f, y + 9f, panelWidth - 36f, 20f), headerTitle, titleStyle);
            GUI.color = TextMuted;
            GUI.Label(new Rect(x + 18f, y + 29f, panelWidth - 36f, 18f),
                      collapsed ? "H to show" : headerSubtitle, subtitleStyle);
            GUI.color = Color.white;
        }

        private void Row(float x, float y, float width, string label, string value, Color valueColor)
        {
            GUI.color = TextMuted;
            GUI.Label(new Rect(x, y, width * 0.52f, 18f), label, labelStyle);
            GUI.color = valueColor;
            GUI.Label(new Rect(x + width * 0.52f, y, width * 0.48f, 18f), value, valueStyle);
            GUI.color = Color.white;
        }

        private void DrawPanel(Rect rect)
        {
            // This DrawTexture overload takes the tint as an argument and ignores
            // GUI.color, so the colour has to be passed in rather than set around it.
            GUI.DrawTexture(rect, panelTexture, ScaleMode.StretchToFill, true, 0f,
                            PanelFill, 0f, 10f);
            GUI.DrawTexture(rect, panelTexture, ScaleMode.StretchToFill, true, 0f,
                            PanelEdge, 1f, 10f);
        }

        private void DrawBar(Rect rect, float fraction, Color color)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.10f);
            GUI.DrawTexture(rect, pixelTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * fraction, rect.height), pixelTexture);
            GUI.color = Color.white;
        }

        private void DrawSeparator(float x, float y, float width)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(x, y, width, 1f), pixelTexture);
            GUI.color = Color.white;
        }

        private void DrawPill(Rect rect, string text, Color color)
        {
            GUI.DrawTexture(rect, panelTexture, ScaleMode.StretchToFill, true, 0f,
                            new Color(color.r, color.g, color.b, 0.18f), 0f, 9f);
            GUI.color = color;
            GUI.Label(rect, text, pillStyle);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------- styling

        private void BuildStyles()
        {
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                richText = false
            };
            titleStyle.normal.textColor = Color.white;

            subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleLeft };
            subtitleStyle.normal.textColor = Color.white;

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = Color.white;

            valueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            valueStyle.normal.textColor = Color.white;

            pillStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            pillStyle.normal.textColor = Color.white;

            stylesReady = true;
        }

        /// <summary>
        /// A white rounded-rectangle sprite with a soft (antialiased) edge, used as the
        /// panel background and tinted per use. Built once; the radius is baked in via
        /// a signed distance so the corners stay smooth at any stretch.
        /// </summary>
        private static Texture2D BuildRoundedPanel(int size, int radius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            float r = radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance outside the rounded rect, in pixels.
                    float dx = Mathf.Max(r - x, 0f, x - (size - 1 - r));
                    float dy = Mathf.Max(r - y, 0f, y - (size - 1 - r));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) - r;

                    float alpha = Mathf.Clamp01(0.5f - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D BuildPixel()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply(false, false);
            return texture;
        }
    }
}
