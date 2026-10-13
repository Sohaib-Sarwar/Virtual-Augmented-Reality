using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Lab06.EditorTools
{
    /// <summary>
    /// A small design system for VR UI, plus the factory methods that build it.
    ///
    /// Two things shape every decision here.
    ///
    /// <b>Hierarchy comes from Unity, styling comes from us.</b> Widgets are created
    /// through <see cref="TMP_DefaultControls"/> rather than assembled by hand. A TMP
    /// dropdown alone is nine nested objects — Label, Arrow, Template, Viewport,
    /// Content, Item, Item Background, Item Checkmark, Item Label — wired through a
    /// ScrollRect and a Mask, and hand-building that is a reliable way to produce a
    /// dropdown that looks right and silently fails to open. Unity's factory gets the
    /// structure correct; this file then restyles the result so nothing looks like
    /// default grey Unity UI.
    ///
    /// <b>Sizes are physical, not pixel.</b> Canvases run at 0.002 scale, so 1000 px is
    /// 2 m. Every size below is chosen from that: body text at 28 px is 5.6 cm tall,
    /// which is comfortable at the 2 m viewing distance Section 2 of the handout
    /// recommends, and buttons are never below 70 px (14 cm) because a controller ray
    /// at arm's length is far less precise than a mouse.
    /// </summary>
    public static class Lab06UIKit
    {
        // ------------------------------------------------------------- dimensions

        /// <summary>Canvas scale. 1000 px x 0.002 = 2 m.</summary>
        public const float CanvasScale = 0.002f;

        /// <summary>Type ramp, in canvas pixels.</summary>
        public const float SizeDisplay = 52f;
        public const float SizeTitle = 40f;
        public const float SizeBody = 28f;
        public const float SizeCaption = 22f;

        /// <summary>Minimum comfortable ray target. 70 px = 14 cm.</summary>
        public const float MinTouchTarget = 70f;

        // ----------------------------------------------------------------- colour

        public static Color PanelFill => Hex("141C2E", 0.92f);
        public static Color PanelEdge => Hex("36C5D6", 0.55f);
        public static Color Surface => Hex("1E2A3E", 0.95f);
        public static Color SurfaceRaised => Hex("2A3850", 1f);

        public static Color TextPrimary => Hex("F2EEE6");
        public static Color TextMuted => Hex("9AA7B0");

        public static Color Accent => Hex("36C5D6");       // cyan, matches Lab 05 teleport signal
        public static Color AccentWarm => Hex("C8923A");   // brass, matches Lab 05 trim
        public static Color Positive => Hex("5B9E6A");

        private static Color Hex(string rrggbb, float alpha = 1f)
        {
            int packed = int.Parse(rrggbb, System.Globalization.NumberStyles.HexNumber);
            return new Color(((packed >> 16) & 0xFF) / 255f,
                             ((packed >> 8) & 0xFF) / 255f,
                             (packed & 0xFF) / 255f, alpha);
        }

        // ---------------------------------------------------------------- sprites

        private const string SpriteFolder = "Assets/Lab06/Generated/Sprites";

        /// <summary>
        /// Rounded-rectangle sprite with a 9-slice border, so one texture serves panels,
        /// buttons and fields at any size without the corners stretching.
        /// </summary>
        public static Sprite RoundedRect(int radius = 24, string name = "UI_RoundedRect")
        {
            string path = $"{SpriteFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
                return existing;

            EnsureFolder();

            int size = radius * 2 + 8;   // 4 px of flat centre to stretch
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Signed distance to the rounded rect, in pixels.
                    float dx = Mathf.Max(radius - x, 0f, x - (size - 1 - radius));
                    float dy = Mathf.Max(radius - y, 0f, y - (size - 1 - radius));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - distance);   // 1 px of antialiasing
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            return WriteSprite(pixels, size, path, new Vector4(radius, radius, radius, radius));
        }

        /// <summary>Filled circle, for slider handles and toggle knobs.</summary>
        public static Sprite Circle(int diameter = 48, string name = "UI_Circle")
        {
            string path = $"{SpriteFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
                return existing;

            EnsureFolder();
            var pixels = new Color32[diameter * diameter];
            float r = diameter * 0.5f;

            for (int y = 0; y < diameter; y++)
            {
                for (int x = 0; x < diameter; x++)
                {
                    float distance = Mathf.Sqrt((x - r + 0.5f) * (x - r + 0.5f) + (y - r + 0.5f) * (y - r + 0.5f)) - (r - 1f);
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    pixels[y * diameter + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            return WriteSprite(pixels, diameter, path, Vector4.zero);
        }

        /// <summary>Tick mark for toggles and dropdown items.</summary>
        public static Sprite Checkmark(int size = 48, string name = "UI_Check")
        {
            string path = $"{SpriteFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
                return existing;

            EnsureFolder();
            var pixels = new Color32[size * size];

            // Two strokes: short down-right, then long up-right.
            var a = new Vector2(size * 0.22f, size * 0.52f);
            var b = new Vector2(size * 0.42f, size * 0.30f);
            var c = new Vector2(size * 0.80f, size * 0.74f);
            float thickness = size * 0.11f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c)) - thickness;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            return WriteSprite(pixels, size, path, Vector4.zero);
        }

        /// <summary>Downward chevron for the dropdown arrow.</summary>
        public static Sprite Chevron(int size = 48, string name = "UI_Chevron")
        {
            string path = $"{SpriteFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
                return existing;

            EnsureFolder();
            var pixels = new Color32[size * size];

            var a = new Vector2(size * 0.24f, size * 0.62f);
            var b = new Vector2(size * 0.50f, size * 0.36f);
            var c = new Vector2(size * 0.76f, size * 0.62f);
            float thickness = size * 0.085f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c)) - thickness;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            return WriteSprite(pixels, size, path, Vector4.zero);
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
            return Vector2.Distance(p, a + ab * t);
        }

        private static Sprite WriteSprite(Color32[] pixels, int size, string path, Vector4 border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();

            System.IO.File.WriteAllBytes(
                System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), path),
                texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.spriteBorder = border;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EnsureFolder()
        {
            foreach (string folder in new[] { "Assets/Lab06", "Assets/Lab06/Generated", SpriteFolder })
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    AssetDatabase.CreateFolder(
                        System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'),
                        System.IO.Path.GetFileName(folder));
                }
            }
        }

        /// <summary>The sprite set handed to Unity's TMP control factory.</summary>
        public static TMP_DefaultControls.Resources ControlResources()
        {
            Sprite rounded = RoundedRect();
            return new TMP_DefaultControls.Resources
            {
                standard = rounded,
                background = rounded,
                inputField = rounded,
                knob = Circle(),
                checkmark = Checkmark(),
                dropdown = Chevron(),
                mask = rounded
            };
        }

        // ----------------------------------------------------------------- canvas

        /// <summary>
        /// A world-space canvas set up for XR: Tracked Device Graphic Raycaster so
        /// controller rays can hit it, sized in pixels and scaled to metres.
        /// </summary>
        public static GameObject CreateWorldCanvas(string name, float width, float height, Camera eventCamera)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one * CanvasScale;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;       // crisper text than the default 1
            scaler.referencePixelsPerUnit = 100f;

            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<TrackedDeviceGraphicRaycaster>();

            return go;
        }

        /// <summary>
        /// Guarantees exactly one EventSystem driven by the XR UI Input Module.
        /// A scene with two EventSystems, or one with a Standalone Input Module left
        /// over, silently swallows every controller click.
        /// </summary>
        public static EventSystem EnsureEventSystem()
        {
            EventSystem system = Object.FindFirstObjectByType<EventSystem>();
            if (system == null)
            {
                var go = new GameObject("EventSystem");
                system = go.AddComponent<EventSystem>();
            }

            foreach (BaseInputModule module in system.GetComponents<BaseInputModule>())
            {
                if (!(module is XRUIInputModule))
                    Object.DestroyImmediate(module);
            }

            if (system.GetComponent<XRUIInputModule>() == null)
                system.gameObject.AddComponent<XRUIInputModule>();

            return system;
        }

        // ---------------------------------------------------------------- widgets

        /// <summary>Full-bleed background with a rounded edge and a thin accent rule.</summary>
        public static GameObject AddPanelBackground(Transform canvas, string name = "Background")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            go.transform.SetParent(canvas, false);

            var rect = go.GetComponent<RectTransform>();
            Stretch(rect);

            var image = go.AddComponent<Image>();
            image.sprite = RoundedRect();
            image.type = Image.Type.Sliced;
            image.color = PanelFill;
            // Raycast target on: the panel body should absorb rays so a near-miss on a
            // button does not shoot through the panel and teleport the user behind it.
            image.raycastTarget = true;

            // Accent rule along the top edge, purely to stop the panel reading as a
            // featureless dark slab.
            var rule = new GameObject("AccentRule", typeof(RectTransform));
            rule.layer = go.layer;
            rule.transform.SetParent(go.transform, false);
            var ruleRect = rule.GetComponent<RectTransform>();
            ruleRect.anchorMin = new Vector2(0f, 1f);
            ruleRect.anchorMax = new Vector2(1f, 1f);
            ruleRect.pivot = new Vector2(0.5f, 1f);
            ruleRect.offsetMin = new Vector2(28f, -10f);
            ruleRect.offsetMax = new Vector2(-28f, 0f);

            var ruleImage = rule.AddComponent<Image>();
            ruleImage.color = PanelEdge;
            ruleImage.raycastTarget = false;

            return go;
        }

        public static TextMeshProUGUI AddText(Transform parent, string name, string content,
                                              float fontSize, Color colour,
                                              Vector2 anchoredPosition, Vector2 size,
                                              TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;

            var text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.color = colour;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.enableWordWrapping = true;

            TMP_FontAsset font = Lab06Bootstrap.ResolveFont();
            if (font != null)
                text.font = font;

            return text;
        }

        public static Button AddButton(Transform parent, string name, string label,
                                       Vector2 anchoredPosition, Vector2 size,
                                       Color? tint = null)
        {
            GameObject go = TMP_DefaultControls.CreateButton(ControlResources());
            go.name = name;
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(size.x, Mathf.Max(size.y, MinTouchTarget));
            rect.anchoredPosition = anchoredPosition;

            var image = go.GetComponent<Image>();
            image.sprite = RoundedRect();
            image.type = Image.Type.Sliced;
            image.color = tint ?? SurfaceRaised;

            var button = go.GetComponent<Button>();
            // Colour tint rather than sprite swap, with a visibly brighter hover: at
            // ray distance the user needs a clear signal that they are on target.
            var colours = button.colors;
            colours.normalColor = Color.white;
            colours.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colours.pressedColor = new Color(0.72f, 0.82f, 0.88f, 1f);
            colours.selectedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colours.fadeDuration = 0.06f;
            button.colors = colours;

            var text = go.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
            {
                text.text = label;
                text.fontSize = SizeBody;
                text.color = TextPrimary;
                text.alignment = TextAlignmentOptions.Center;
                TMP_FontAsset font = Lab06Bootstrap.ResolveFont();
                if (font != null) text.font = font;
            }

            SetLayerRecursive(go.transform, parent.gameObject.layer);
            return button;
        }

        public static Slider AddSlider(Transform parent, string name,
                                       Vector2 anchoredPosition, Vector2 size,
                                       float min, float max, float value)
        {
            GameObject go = DefaultControls.CreateSlider(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;

            var slider = go.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;

            // Restyle the three parts Unity's factory produces.
            Transform background = go.transform.Find("Background");
            if (background != null)
            {
                var image = background.GetComponent<Image>();
                image.sprite = RoundedRect(12);
                image.type = Image.Type.Sliced;
                image.color = Surface;
            }

            Transform fill = go.transform.Find("Fill Area/Fill");
            if (fill != null)
            {
                var image = fill.GetComponent<Image>();
                image.sprite = RoundedRect(12);
                image.type = Image.Type.Sliced;
                image.color = Accent;
            }

            Transform handle = go.transform.Find("Handle Slide Area/Handle");
            if (handle != null)
            {
                var image = handle.GetComponent<Image>();
                image.sprite = Circle();
                image.color = TextPrimary;
                // Oversized handle: a ray is far less precise than a mouse, and a
                // 20 px handle at 2 m is almost impossible to grab.
                handle.GetComponent<RectTransform>().sizeDelta = new Vector2(46f, 46f);
            }

            SetLayerRecursive(go.transform, parent.gameObject.layer);
            return slider;
        }

        public static Toggle AddToggle(Transform parent, string name, string label, bool isOn,
                                       Vector2 anchoredPosition, Vector2 size)
        {
            GameObject go = DefaultControls.CreateToggle(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;

            var toggle = go.GetComponent<Toggle>();
            toggle.isOn = isOn;

            Transform background = go.transform.Find("Background");
            if (background != null)
            {
                var image = background.GetComponent<Image>();
                image.sprite = RoundedRect(10);
                image.type = Image.Type.Sliced;
                image.color = Surface;
                // Large checkbox: same ray-precision reasoning as the slider handle.
                background.GetComponent<RectTransform>().sizeDelta = new Vector2(44f, 44f);
            }

            Transform checkmark = go.transform.Find("Background/Checkmark");
            if (checkmark != null)
            {
                var image = checkmark.GetComponent<Image>();
                image.sprite = Checkmark();
                image.color = Accent;
                checkmark.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
            }

            // Unity's factory makes a legacy Text label; swap it for TMP so the whole
            // interface uses one text pipeline.
            Transform legacy = go.transform.Find("Label");
            if (legacy != null)
                Object.DestroyImmediate(legacy.gameObject);

            TextMeshProUGUI text = AddText(go.transform, "Label", label, SizeBody, TextPrimary,
                                           Vector2.zero, size, TextAlignmentOptions.MidlineLeft);
            var textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0f, 0.5f);
            textRect.anchorMax = new Vector2(1f, 0.5f);
            textRect.offsetMin = new Vector2(58f, -size.y * 0.5f);
            textRect.offsetMax = new Vector2(0f, size.y * 0.5f);

            SetLayerRecursive(go.transform, parent.gameObject.layer);
            return toggle;
        }

        public static TMP_Dropdown AddDropdown(Transform parent, string name, string[] options,
                                               Vector2 anchoredPosition, Vector2 size)
        {
            GameObject go = TMP_DefaultControls.CreateDropdown(ControlResources());
            go.name = name;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(size.x, Mathf.Max(size.y, MinTouchTarget));
            rect.anchoredPosition = anchoredPosition;

            var image = go.GetComponent<Image>();
            image.sprite = RoundedRect();
            image.type = Image.Type.Sliced;
            image.color = SurfaceRaised;

            var dropdown = go.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new System.Collections.Generic.List<string>(options));
            dropdown.value = 0;

            TMP_FontAsset font = Lab06Bootstrap.ResolveFont();
            foreach (TextMeshProUGUI text in go.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.fontSize = SizeBody;
                text.color = TextPrimary;
                if (font != null) text.font = font;
            }

            // The dropdown list opens over the panel; give it enough room that options
            // are not a 20 px sliver, and style it to match.
            Transform template = go.transform.Find("Template");
            if (template != null)
            {
                template.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 260f);

                var templateImage = template.GetComponent<Image>();
                if (templateImage != null)
                {
                    templateImage.sprite = RoundedRect();
                    templateImage.type = Image.Type.Sliced;
                    templateImage.color = Surface;
                }

                Transform item = template.Find("Viewport/Content/Item");
                if (item != null)
                {
                    item.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 56f);
                    var itemBackground = item.Find("Item Background")?.GetComponent<Image>();
                    if (itemBackground != null) itemBackground.color = SurfaceRaised;
                    var itemCheck = item.Find("Item Checkmark")?.GetComponent<Image>();
                    if (itemCheck != null) { itemCheck.sprite = Checkmark(); itemCheck.color = Accent; }
                }
            }

            SetLayerRecursive(go.transform, parent.gameObject.layer);
            return dropdown;
        }

        /// <summary>Unity UI's own sprite set, for the non-TMP factories (slider, toggle).</summary>
        private static DefaultControls.Resources UiResources()
        {
            Sprite rounded = RoundedRect();
            return new DefaultControls.Resources
            {
                standard = rounded,
                background = rounded,
                inputField = rounded,
                knob = Circle(),
                checkmark = Checkmark(),
                dropdown = Chevron(),
                mask = rounded
            };
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void SetLayerRecursive(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
                SetLayerRecursive(child, layer);
        }
    }
}
