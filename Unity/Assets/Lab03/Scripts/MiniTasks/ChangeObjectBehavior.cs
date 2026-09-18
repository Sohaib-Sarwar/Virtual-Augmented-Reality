using UnityEngine;

/// <summary>
/// Section 9 – changes a GameObject's position, rotation and scale from a script.
///  * transform.Translate  – continuous automatic ping-pong movement
///  * transform.Rotate     – continuous spin
///  * transform.position   – Home key resets the object to its start point
///  * user input           – Arrow keys move, Q/E rotate, Z/X shrink/grow
/// Public variables can be tweaked in the Inspector while playing (step 9e).
/// </summary>
public class ChangeObjectBehavior : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float rotationSpeed = 90f;
    public float scaleSpeed = 1f;
    public float minScale = 0.5f, maxScale = 2.5f;

    [Header("Automatic movement")]
    public bool autoMove = true;
    public Vector3 autoMoveAxis = Vector3.right;
    public float autoMoveRange = 2.5f;
    public bool autoSpin = true;

    Vector3 startPosition;
    float direction = 1f;

    void Start()
    {
        startPosition = transform.position;
        Debug.Log($"[{name}] ChangeObjectBehavior ready – Arrow keys move, Q/E rotate, Z/X scale, Home resets.");
    }

    void Update()
    {
        bool userMoved = false;

#if ENABLE_LEGACY_INPUT_MANAGER
        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
        if (Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
        if (Input.GetKey(KeyCode.UpArrow)) move.z += 1f;
        if (Input.GetKey(KeyCode.DownArrow)) move.z -= 1f;
        if (move != Vector3.zero)
        {
            transform.Translate(move.normalized * moveSpeed * Time.deltaTime, Space.World);
            userMoved = true;
        }

        if (Input.GetKey(KeyCode.Q)) transform.Rotate(0f, -rotationSpeed * Time.deltaTime, 0f, Space.World);
        if (Input.GetKey(KeyCode.E)) transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.World);

        float s = transform.localScale.x;
        if (Input.GetKey(KeyCode.Z)) s -= scaleSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.X)) s += scaleSpeed * Time.deltaTime;
        transform.localScale = Vector3.one * Mathf.Clamp(s, minScale, maxScale);

        if (Input.GetKeyDown(KeyCode.Home))
        {
            transform.position = startPosition;          // direct assignment via transform.position
            Debug.Log($"[{name}] Position reset with transform.position");
        }
#endif

        // Continuous automatic movement with transform.Translate (step 9g)
        if (autoMove && !userMoved)
        {
            Vector3 axis = autoMoveAxis.normalized;
            float along = Vector3.Dot(transform.position - startPosition, axis);
            if (along > autoMoveRange) direction = -1f;
            else if (along < -autoMoveRange) direction = 1f;
            transform.Translate(axis * direction * moveSpeed * 0.5f * Time.deltaTime, Space.World);
        }

        if (autoSpin) transform.Rotate(0f, rotationSpeed * 0.5f * Time.deltaTime, 0f, Space.World);
    }
}
