using UnityEngine;

public class DoorLock : MonoBehaviour
{
    public float openAngle = 90f;  // degrees the door turns
    public float speed = 90f;      // degrees per second

    private Quaternion closedRotation;
    private float angle = 0f;
    private float targetAngle = 0f;

    void Start()
    {
        closedRotation = transform.localRotation;
    }

    void Update()
    {
        // Turn a little towards the target angle every frame
        angle = Mathf.MoveTowards(angle, targetAngle,
                                  speed * Time.deltaTime);
        transform.localRotation =
            closedRotation * Quaternion.Euler(0f, angle, 0f);
    }

    // Called by the Key Socket (Select Entered)
    public void Unlock() { targetAngle = openAngle; }

    // Called by the Key Socket (Select Exited)
    public void Lock() { targetAngle = 0f; }
}
