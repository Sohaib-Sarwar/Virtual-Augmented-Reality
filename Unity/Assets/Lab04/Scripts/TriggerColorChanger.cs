using UnityEngine;
using UnityEngine.InputSystem;

public class TriggerColorChanger : MonoBehaviour
{
    // Assign XRI Right Interaction/Activate Value in the Inspector
    public InputActionReference triggerAction;
    public Color releasedColor = Color.white;
    public Color pressedColor = Color.red;

    private Renderer objectRenderer;

    void Awake()
    {
        objectRenderer = GetComponent<Renderer>();
    }

    void Update()
    {
        // 0 = trigger released, 1 = trigger fully pulled
        float triggerValue = triggerAction.action.ReadValue<float>();
        objectRenderer.material.color =
            Color.Lerp(releasedColor, pressedColor, triggerValue);
    }
}
