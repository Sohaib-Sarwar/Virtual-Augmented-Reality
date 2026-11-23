using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Put this on the ball. It tells the ScoreManager if a throw hit the target or missed,
// and puts the ball back on the table after every throw.
public class ThrowBall : MonoBehaviour
{
    public ScoreManager scoreManager;
    public float respawnDelay = 1f;

    XRGrabInteractable grab;
    Rigidbody rb;
    Vector3 startPosition;
    Quaternion startRotation;
    bool thrown;

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
        startPosition = transform.position;
        startRotation = transform.rotation;

        // Hook into the XR Grab Interactable: called when the ball is let go
        grab.selectExited.AddListener(OnReleased);
    }

    void OnReleased(SelectExitEventArgs args)
    {
        thrown = true;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!thrown) return;
        thrown = false;

        if (collision.gameObject.CompareTag("Target"))
            scoreManager.AddHit();
        else
            scoreManager.AddMiss();

        Invoke(nameof(Respawn), respawnDelay);
    }

    void Update()
    {
        // The ball fell off the floor: count a miss
        if (thrown && transform.position.y < -2f)
        {
            thrown = false;
            scoreManager.AddMiss();
            Respawn();
        }
    }

    void Respawn()
    {
        if (grab.isSelected) return;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(startPosition, startRotation);
    }
}
