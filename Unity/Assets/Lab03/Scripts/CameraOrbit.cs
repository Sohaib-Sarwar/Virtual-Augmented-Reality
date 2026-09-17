using UnityEngine;

/// <summary>
/// Orbit camera for recording the video. Runs in LateUpdate() so it moves AFTER all
/// objects have been updated this frame (the classic LateUpdate use-case from the handout).
/// Right-mouse drag = orbit, scroll = zoom, C = toggle slow automatic orbit.
/// </summary>
public class CameraOrbit : MonoBehaviour
{
    public Vector3 target = new Vector3(0f, 2f, 0f);
    public bool autoOrbit = true;
    public float autoOrbitSpeed = 6f;
    public float mouseSensitivity = 3f;
    public float zoomSpeed = 2f;
    public float minDistance = 8f, maxDistance = 45f;
    public float minPitch = 10f, maxPitch = 80f;

    float yaw, pitch, distance;

    void Start()
    {
        Vector3 offset = transform.position - target;
        distance = Mathf.Clamp(offset.magnitude, minDistance, maxDistance);
        pitch = Mathf.Asin(Mathf.Clamp(offset.y / offset.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
        yaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
    }

    void LateUpdate()
    {
        if (InputCompat.GetKeyDown(KeyCode.C))
        {
            autoOrbit = !autoOrbit;
            Debug.Log($"[Camera] Auto orbit {(autoOrbit ? "ON" : "OFF")} (C key)");
        }

        if (autoOrbit) yaw += autoOrbitSpeed * Time.deltaTime;

        if (InputCompat.GetMouseButton(1))
        {
            Vector2 d = InputCompat.MouseDelta();
            yaw += d.x * mouseSensitivity;
            pitch -= d.y * mouseSensitivity;
        }

        distance = Mathf.Clamp(distance - InputCompat.ScrollDelta() * zoomSpeed, minDistance, maxDistance);
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(target + rot * (Vector3.back * distance), rot);
    }
}
