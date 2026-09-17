using UnityEngine;

/// <summary>
/// Section 7 – MINI TASK: prints a unique message in Awake() and Start().
/// Put this on TWO objects: the Console shows BOTH Awake() messages before ANY Start() message.
/// </summary>
public class AwakeStartDemo : MonoBehaviour
{
    void Awake()
    {
        Debug.Log($"[{name}] Awake()  – runs first, when the script instance is loaded. Use it to set up references.");
    }

    void OnEnable()
    {
        Debug.Log($"[{name}] OnEnable() – runs right after Awake(), whenever the object becomes active.");
    }

    void Start()
    {
        Debug.Log($"[{name}] Start()  – runs after every Awake() in the scene, just before the first Update().");
    }
}
