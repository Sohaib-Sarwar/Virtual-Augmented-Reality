using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A small read-out in the corner of the Game view. It shows the last haptic impulse
// (the simulator cannot vibrate) and how loud the target hum reaches the listener.
public class FeedbackMonitor : MonoBehaviour
{
    public AudioSource hum;
    public Transform listener;

    TMP_Text pulseText, humText;
    Image leftBar, rightBar;
    float pulseAge = 99f;
    int pulseCount;
    readonly float[] samples = new float[1024];
    float leftDb = -80f, rightDb = -80f;

    void Awake()
    {
        var canvasGo = new GameObject("Feedback Monitor Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var panel = Rect("Panel", canvasGo.transform, new Vector2(28, 28), new Vector2(470, 150));
        panel.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.08f, 0.10f, 0.78f);
        var accent = Rect("Accent", panel, new Vector2(0, 0), new Vector2(4, 150));
        accent.gameObject.AddComponent<Image>().color = new Color(0.91f, 0.66f, 0.22f, 1f);

        Label(panel, "LAB 14 · FEEDBACK", new Vector2(22, 116), 15, new Color(0.62f, 0.65f, 0.70f), FontStyles.Bold);
        pulseText = Label(panel, "Haptic: waiting", new Vector2(22, 80), 20, Color.white, FontStyles.Normal);
        humText = Label(panel, "Target hum", new Vector2(22, 44), 20, Color.white, FontStyles.Normal);
        Label(panel, "L", new Vector2(22, 14), 14, new Color(0.62f, 0.65f, 0.70f), FontStyles.Bold);
        Label(panel, "R", new Vector2(240, 14), 14, new Color(0.62f, 0.65f, 0.70f), FontStyles.Bold);
        leftBar = Bar(panel, new Vector2(40, 18));
        rightBar = Bar(panel, new Vector2(258, 18));

        HapticPulseSound.Pulsed += OnPulse;
    }

    void OnDestroy() { HapticPulseSound.Pulsed -= OnPulse; }

    void OnPulse(string hand, string label, float amplitude, float duration)
    {
        pulseCount++;
        pulseAge = 0f;
        pulseText.text = $"<b>{hand}</b>  {label}   <color=#E8A838>{amplitude:0.00}</color> · {duration:0.00} s";
    }

    void Update()
    {
        pulseAge += Time.unscaledDeltaTime;
        pulseText.alpha = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(0.6f, 2.5f, pulseAge));

        leftDb = Mathf.Lerp(leftDb, Level(0), 0.35f);
        rightDb = Mathf.Lerp(rightDb, Level(1), 0.35f);
        leftBar.fillAmount = Mathf.InverseLerp(-50f, 0f, leftDb);
        rightBar.fillAmount = Mathf.InverseLerp(-50f, 0f, rightDb);

        if (hum != null && listener != null)
        {
            float d = Vector3.Distance(listener.position, hum.transform.position);
            humText.text = $"Target hum   {d:0.0} m   L {leftDb:0} dB · R {rightDb:0} dB";
        }
    }

    float Level(int channel)
    {
        AudioListener.GetOutputData(samples, channel);
        float sum = 0f;
        foreach (var s in samples) sum += s * s;
        float rms = Mathf.Sqrt(sum / samples.Length);
        return rms > 1e-5f ? 20f * Mathf.Log10(rms) : -80f;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static TMP_Text Label(Transform parent, string text, Vector2 pos, float size, Color colour, FontStyles style)
    {
        var rt = Rect("Text", parent, pos, new Vector2(440, 28));
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = colour; t.fontStyle = style;
        t.alignment = TextAlignmentOptions.MidlineLeft; t.enableWordWrapping = false; t.richText = true;
        return t;
    }

    static Image Bar(Transform parent, Vector2 pos)
    {
        var bg = Rect("Meter", parent, pos, new Vector2(180, 8));
        bg.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
        var fill = Rect("Fill", bg, Vector2.zero, new Vector2(180, 8));
        var img = fill.gameObject.AddComponent<Image>();
        img.color = new Color(0.91f, 0.66f, 0.22f, 1f);
        img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.fillAmount = 0f;
        img.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
        return img;
    }
}
