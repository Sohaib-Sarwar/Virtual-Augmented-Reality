using UnityEngine;

/// <summary>
/// On-screen help/status panel drawn with OnGUI() (the "GUI Events" category in the handout).
/// H = hide/show.
/// </summary>
public class Lab03HUD : MonoBehaviour
{
    public PrefabSpawner spawner;
    public ScriptedShowcase showcase;
    public bool show = true;

    float fps = 60f;
    GUIStyle style;

    void Update()
    {
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.05f);
        if (InputCompat.GetKeyDown(KeyCode.H)) show = !show;
    }

    void OnGUI()
    {
        if (!show) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13 };

        GUILayout.BeginArea(new Rect(10, 10, 360, 330), GUI.skin.box);
        GUILayout.Label("<b>Lab 03 – Physics · Rendering · Scripting</b>", style);
        GUILayout.Label($"FPS: {fps:0}", style);

        if (spawner != null)
            GUILayout.Label($"Spawner: {spawner.AliveCount} alive / {spawner.TotalSpawned} total  (auto: {(spawner.IsAutoSpawning ? "on" : "paused")})", style);

        if (showcase != null)
            GUILayout.Label("<b>Scripted object</b>\n" + showcase.Status, style);

        GUILayout.Label(
            "<b>Controls</b>\n" +
            "Space – scripted object jumps (Rigidbody → dynamic)\n" +
            "Hold L-Shift – speed boost   T – swap collider\n" +
            "Click scripted object – jump (OnMouseDown)\n" +
            "E – spawn one   B – burst   P – pause auto spawn\n" +
            "Hold L-Mouse/L-Ctrl – stream   R – clear\n" +
            "R-Mouse drag – orbit   Scroll – zoom   C – auto orbit\n" +
            "H – hide this panel", style);

        if (!InputCompat.UsingLegacyInput)
            GUILayout.Label("<color=yellow>Tip: set Active Input Handling = Both so OnMouseDown works.</color>", style);

        GUILayout.EndArea();
    }
}
