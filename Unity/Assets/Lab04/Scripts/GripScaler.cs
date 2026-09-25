using UnityEngine;
using UnityEngine.InputSystem;

public class GripScaler : MonoBehaviour
{
    // Assign XRI Right Interaction/Select Value in the Inspector
    public InputActionReference gripAction;
    public float maxScaleMultiplier = 1.5f;

    private Vector3 restingScale;

    void Awake()
    {
        restingScale = transform.localScale;
    }

    void Update()
    {
        // 0 = grip released, 1 = grip fully squeezed
        float gripValue = gripAction.action.ReadValue<float>();
        transform.localScale =
            restingScale * Mathf.Lerp(1f, maxScaleMultiplier, gripValue);
    }
}
