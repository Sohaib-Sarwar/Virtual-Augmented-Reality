using UnityEngine;

/// <summary>
/// Section 10e – shows the difference between Update() and FixedUpdate().
/// Every second it logs how many times each ran: Update depends on frame rate,
/// FixedUpdate runs at the fixed physics rate (default 50 Hz).
/// One cube is moved in Update (transform), the other in FixedUpdate (Rigidbody.MovePosition,
/// interpolation OFF) – watch the FixedUpdate cube move in visible 20 ms steps.
/// </summary>
public class UpdateVsFixedUpdate : MonoBehaviour
{
    public Transform movedInUpdate;
    public Rigidbody movedInFixedUpdate;
    public float speed = 2f;
    public float range = 2f;

    Vector3 updateStart, fixedStart;
    int updateCalls, fixedCalls;
    float timer;

    void Start()
    {
        if (movedInUpdate) updateStart = movedInUpdate.position;
        if (movedInFixedUpdate) fixedStart = movedInFixedUpdate.position;
    }

    void Update()
    {
        updateCalls++;
        timer += Time.deltaTime;

        if (movedInUpdate)
            movedInUpdate.position = updateStart + Vector3.right * Mathf.Sin(Time.time * speed) * range;

        if (timer >= 1f)
        {
            Debug.Log($"[Update vs FixedUpdate] last {timer:0.00}s → Update(): {updateCalls} calls (deltaTime ≈ {Time.deltaTime * 1000f:0.0} ms, varies with FPS) | " +
                      $"FixedUpdate(): {fixedCalls} calls (fixedDeltaTime = {Time.fixedDeltaTime * 1000f:0} ms, constant)");
            timer = 0f;
            updateCalls = 0;
            fixedCalls = 0;
        }
    }

    void FixedUpdate()
    {
        fixedCalls++;
        if (movedInFixedUpdate)
            movedInFixedUpdate.MovePosition(fixedStart + Vector3.right * Mathf.Sin(Time.time * speed) * range);
    }
}
