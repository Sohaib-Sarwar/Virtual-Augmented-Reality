using UnityEngine;

/// <summary>
/// Gentle breathing pulse for the vault beacon once the Star Core is placed.
/// Runs only while the Beacon object is active, so it costs nothing before that.
/// </summary>
public class BeaconPulse : MonoBehaviour
{
    public Light beaconLight;
    public Transform halo;
    public float baseIntensity = 6f;
    public float pulse = 0.35f;     // fraction of the base intensity
    public float rate = 1.6f;       // pulses per second
    public float spinSpeed = 40f;   // halo degrees per second

    float m_Start;
    Vector3 m_HaloScale = Vector3.one;

    void Awake() { if (halo != null) m_HaloScale = halo.localScale; }

    void OnEnable() { m_Start = Time.time; }

    void Update()
    {
        float t = Time.time - m_Start;
        float rise = Mathf.Clamp01(t / 0.6f);              // fade in over 0.6 s
        float wave = 1f + pulse * Mathf.Sin(t * rate * Mathf.PI * 2f);
        if (beaconLight != null) beaconLight.intensity = baseIntensity * rise * wave;
        if (halo != null)
        {
            halo.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            halo.localScale = m_HaloScale * Mathf.Lerp(0.6f, 1f, rise);
        }
    }
}
