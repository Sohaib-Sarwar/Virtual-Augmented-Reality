using System;
using System.IO;
using UnityEngine;

namespace Lab05
{
    /// <summary>
    /// A set of saved camera viewpoints over the Lab 05 world, plus a high-resolution
    /// screenshot capture, for producing the figures the lab report needs.
    ///
    /// Safety note: the showcase camera starts <b>disabled</b> and is only switched on
    /// while showcase mode is active. A second enabled camera in an XR scene would
    /// fight the headset camera for the Game view, so it never runs unless asked for.
    /// Turning showcase mode off restores exactly what was there before.
    ///
    ///   V            toggle showcase mode
    ///   , / .        previous / next viewpoint
    ///   P            capture a PNG into Recordings/Lab05
    /// </summary>
    [AddComponentMenu("Lab 05/Showcase Views")]
    public sealed class ShowcaseViews : MonoBehaviour
    {
        [Serializable]
        public struct Viewpoint
        {
            public string name;
            public Vector3 position;
            public Vector3 eulerAngles;
            [Range(20f, 110f)] public float fieldOfView;
        }

        [Header("Viewpoints")]
        [SerializeField] private Viewpoint[] viewpoints = new Viewpoint[0];

        [Header("Camera")]
        [Tooltip("Dedicated camera used for showcase framing. Kept disabled until needed.")]
        [SerializeField] private Camera showcaseCamera;

        [Header("Keys")]
        [SerializeField] private KeyCode toggleKey = KeyCode.V;
        [SerializeField] private KeyCode previousKey = KeyCode.Comma;
        [SerializeField] private KeyCode nextKey = KeyCode.Period;
        [SerializeField] private KeyCode captureKey = KeyCode.P;

        [Header("Capture")]
        [Tooltip("Multiplier on the Game view resolution when capturing.")]
        [SerializeField, Range(1, 4)] private int superSize = 2;

        private int index;
        private bool active;
        private string banner = "";
        private float bannerUntil;
        private GUIStyle bannerStyle;

        public bool IsActive => active;
        public int ViewpointCount => viewpoints != null ? viewpoints.Length : 0;

        private void Awake()
        {
            // Guarantee the invariant even if the scene was saved in a bad state.
            if (showcaseCamera != null)
                showcaseCamera.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (InputCompat.GetKeyDown(toggleKey))
                SetActive(!active);

            if (active && viewpoints != null && viewpoints.Length > 0)
            {
                if (InputCompat.GetKeyDown(nextKey)) Step(1);
                if (InputCompat.GetKeyDown(previousKey)) Step(-1);
            }

            if (InputCompat.GetKeyDown(captureKey))
                Capture();
        }

        private void SetActive(bool value)
        {
            if (showcaseCamera == null)
            {
                Flash("No showcase camera assigned");
                return;
            }

            active = value;
            showcaseCamera.gameObject.SetActive(value);

            if (value)
            {
                Apply(index);
            }
            else
            {
                Flash("Showcase off — back to the rig");
            }
        }

        private void Step(int direction)
        {
            index = (index + direction + viewpoints.Length) % viewpoints.Length;
            Apply(index);
        }

        private void Apply(int i)
        {
            if (showcaseCamera == null || viewpoints == null || viewpoints.Length == 0)
                return;

            i = Mathf.Clamp(i, 0, viewpoints.Length - 1);
            Viewpoint v = viewpoints[i];

            Transform t = showcaseCamera.transform;
            t.SetPositionAndRotation(v.position, Quaternion.Euler(v.eulerAngles));
            showcaseCamera.fieldOfView = v.fieldOfView <= 0f ? 60f : v.fieldOfView;

            Flash($"{i + 1}/{viewpoints.Length}  {v.name}");
        }

        private void Capture()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Recordings", "Lab05");
            Directory.CreateDirectory(folder);

            string label = active && viewpoints != null && viewpoints.Length > 0
                ? Sanitise(viewpoints[Mathf.Clamp(index, 0, viewpoints.Length - 1)].name)
                : "Rig";

            string file = Path.Combine(folder, $"Lab05_{label}_{DateTime.Now:yyyyMMdd_HHmmss}.png");

            // ScreenCapture writes asynchronously at the end of the frame; the file is
            // on disk a frame or two after this returns.
            ScreenCapture.CaptureScreenshot(file, superSize);
            Flash($"Captured → Recordings/Lab05 (x{superSize})");
            Debug.Log($"[Lab 05] Screenshot queued: {file}");
        }

        private static string Sanitise(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "View";

            foreach (char invalid in Path.GetInvalidFileNameChars())
                value = value.Replace(invalid, '_');

            return value.Replace(' ', '_');
        }

        private void Flash(string message)
        {
            banner = message;
            bannerUntil = Time.unscaledTime + 2.2f;
        }

        private void OnGUI()
        {
            if (Time.unscaledTime > bannerUntil || string.IsNullOrEmpty(banner))
                return;

            bannerStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            float width = 420f;
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 64f, width, 24f);

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.212f, 0.773f, 0.839f);
            GUI.Label(rect, banner, bannerStyle);
            GUI.color = Color.white;
        }

        /// <summary>Replaces the viewpoint list. Used by the scene builder.</summary>
        public void SetViewpoints(Viewpoint[] points, Camera camera)
        {
            viewpoints = points ?? new Viewpoint[0];
            showcaseCamera = camera;
        }
    }
}
