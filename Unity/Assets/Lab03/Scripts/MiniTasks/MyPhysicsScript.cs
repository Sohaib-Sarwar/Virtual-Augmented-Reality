// NOTE: the handout's sample starts with "Using UnityEngine;" – C# keywords are case-sensitive,
// so it must be lowercase "using" or the script will not compile.
using UnityEngine;

/// <summary>
/// Section 11 – runtime physics interactions (corrected version of the handout example).
/// Forces are applied in FixedUpdate() (not Update) so they stay consistent with the physics step.
///  * continuous force: a gentle spring that pulls the ball back towards its start point
///  * impulse force:   a random hop every few seconds
///  * collision events: OnCollisionEnter / OnCollisionExit are logged
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class MyPhysicsScript : MonoBehaviour
{
    public float springStrength = 4f;
    public float hopInterval = 2f;
    public float hopImpulse = 4f;

    private Rigidbody rb;
    Vector3 home;
    float hopTimer;

    void Start()
    {
        // Get the Rigidbody component attached to this GameObject.
        rb = GetComponent<Rigidbody>();
        home = transform.position;
    }

    void FixedUpdate()
    {
        // Continuous force (ForceMode.Force is the default) – e.g. rb.AddForce(Vector3.forward * 10);
        Vector3 toHome = home - rb.position;
        toHome.y = 0f;
        rb.AddForce(toHome * springStrength);

        // Periodic impulse
        hopTimer += Time.fixedDeltaTime;
        if (hopTimer >= hopInterval)
        {
            hopTimer = 0f;
            Vector2 r = Random.insideUnitCircle.normalized;
            rb.AddForce(new Vector3(r.x, 1.5f, r.y) * hopImpulse, ForceMode.Impulse);
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        Debug.Log($"[{name}] OnCollisionEnter with '{collision.gameObject.name}' at {collision.relativeVelocity.magnitude:0.0} m/s");
    }

    void OnCollisionExit(Collision collision)
    {
        Debug.Log($"[{name}] OnCollisionExit – left '{collision.gameObject.name}'");
    }
}
