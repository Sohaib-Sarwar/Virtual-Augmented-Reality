using UnityEngine;

/// <summary>Keeps a 3D text label facing the camera (LateUpdate, after the camera moved).</summary>
public class Billboard : MonoBehaviour
{
    Camera cam;

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
