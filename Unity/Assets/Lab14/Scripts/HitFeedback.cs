using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

// Put this on the Game Ball. When a thrown ball hits the target, the controller
// that threw it vibrates and a sound plays where the ball hit.
public class HitFeedback : MonoBehaviour
{
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitAmplitude = 0.8f;
    public float hitDuration = 0.25f;

    HapticImpulsePlayer lastHand;
    bool thrown;

    void Start()
    {
        var grab = GetComponent<XRGrabInteractable>();
        grab.selectExited.AddListener(OnReleased);
    }

    void OnReleased(SelectExitEventArgs args)
    {
        // Remember the Haptic Impulse Player of the hand that let go of the ball
        Transform hand = args.interactorObject.transform;
        lastHand = hand.GetComponentInParent<HapticImpulsePlayer>();
        thrown = true;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!thrown) return;
        thrown = false;
        if (!collision.gameObject.CompareTag("Target")) return;

        if (lastHand != null)
        {
            lastHand.SendHapticImpulse(hitAmplitude, hitDuration);
            // Audible copy of the impulse (the simulator has no motor)
            var pulse = lastHand.GetComponent<HapticPulseSound>();
            if (pulse != null) pulse.Play(hitAmplitude, hitDuration, "Target hit");
        }

        Vector3 hitPoint = collision.GetContact(0).point;
        // Mini Task 3: the volume of the thud follows the hit amplitude
        AudioSource.PlayClipAtPoint(hitSound, hitPoint, hitAmplitude);
        Debug.Log("Hit feedback: amplitude " + hitAmplitude +
                  ", duration " + hitDuration);
    }
}
