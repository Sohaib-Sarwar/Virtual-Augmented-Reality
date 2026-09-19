using UnityEngine;

/// <summary>
/// Section 13 – MINI TASK: Unity Input class.
///   Input.GetKeyDown  – Space pressed (fires once) → the cube jumps
///   Input.GetKey      – W held (fires every frame, logged 4x per second)
///   Input.GetKeyUp    – Space released
///   Input.GetMouseButtonDown – left / right click
///   Input.GetButton / GetButtonDown – "Fire1" and "Jump" (keyboard, mouse AND gamepad)
/// Requires Active Input Handling = "Input Manager (Old)" or "Both".
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class InputDemo : MonoBehaviour
{
    public float jumpImpulse = 5f;

#if ENABLE_LEGACY_INPUT_MANAGER
    Rigidbody rb;
    Renderer rend;
    float heldLogTimer;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rend = GetComponent<Renderer>();
        Debug.Log($"[{name}] InputDemo ready – Space, W, mouse clicks, Fire1, Jump, gamepad buttons.");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            // Code to execute when the Space key is pressed.
            Debug.Log("GetKeyDown(Space) – pressed this frame → jump!");
            rb.AddForce(Vector3.up * jumpImpulse, ForceMode.Impulse);
        }

        if (Input.GetKeyUp(KeyCode.Space))
            Debug.Log("GetKeyUp(Space) – released this frame");

        heldLogTimer += Time.deltaTime;
        if (Input.GetKey(KeyCode.W) && heldLogTimer > 0.25f)
        {
            heldLogTimer = 0f;
            Debug.Log("GetKey(W) – true every frame while held");
        }

        if (Input.GetMouseButtonDown(0))
        {
            Debug.Log($"GetMouseButtonDown(0) – left click at screen position {Input.mousePosition}");
            if (rend) rend.material.color = Random.ColorHSV(0f, 1f, 0.6f, 1f, 0.8f, 1f);
        }

        if (Input.GetMouseButtonDown(1))
            Debug.Log("GetMouseButtonDown(1) – right click");

        if (Input.GetButtonDown("Fire1"))
            Debug.Log("GetButtonDown(\"Fire1\") – Left Ctrl / Left Mouse / gamepad button 0");

        if (Input.GetButtonDown("Jump"))
            Debug.Log("GetButtonDown(\"Jump\") – Space or gamepad button 3");

        if (Input.GetKeyDown(KeyCode.JoystickButton0))
            Debug.Log("GetKeyDown(JoystickButton0) – gamepad A / Cross");
    }
#else
    void Start()
    {
        Debug.LogWarning("InputDemo uses the classic Input class. Set Edit > Project Settings > Player > " +
                         "Other Settings > Active Input Handling to 'Both' (the Editor restarts), then press Play again.");
    }
#endif
}
