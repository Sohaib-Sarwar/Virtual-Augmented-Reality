using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Feedback;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Put this on a controller next to its Haptic Impulse Player.
// The XR Interaction Simulator has no vibration motor, so every impulse the controller
// sends is also played as the Buzz clip: volume = amplitude, length = duration.
[RequireComponent(typeof(AudioSource))]
public class HapticPulseSound : MonoBehaviour
{
    public AudioClip pulseClip;
    [Tooltip("Overall loudness of the pulse sound; the amplitude of each impulse is multiplied by it.")]
    [Range(0f, 1f)] public float loudness = 1f;
    public string handName = "Right";

    // Raised for every pulse: hand, event, amplitude, duration
    public static event Action<string, string, float, float> Pulsed;

    AudioSource source;
    HapticImpulsePlayer player;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.clip = pulseClip;
        player = GetComponent<HapticImpulsePlayer>();
    }

    void Start()
    {
        // Mirror every Simple Haptic Feedback below this controller (Near-Far and Poke)
        foreach (var feedback in GetComponentsInChildren<SimpleHapticFeedback>(true))
            Mirror(feedback);
    }

    void Mirror(SimpleHapticFeedback fb)
    {
        var interactor = fb.GetInteractorSource() ?? fb.GetComponentInParent<IXRInteractor>();
        string kind = interactor is XRPokeInteractor ? "Poke" : "Near-Far";

        if (interactor is IXRHoverInteractor hover)
            hover.hoverEntered.AddListener(args =>
            {
                bool selecting = interactor is IXRSelectInteractor s && s.hasSelection;
                if (fb.playHoverEntered && (!selecting || fb.allowHoverHapticsWhileSelecting))
                    Play(fb.hoverEnteredData, kind + " · Hover Entered");
            });

        if (interactor is IXRSelectInteractor select)
        {
            select.selectEntered.AddListener(args =>
            {
                if (fb.playSelectEntered) Play(fb.selectEnteredData, kind + " · Select Entered");
            });
            select.selectExited.AddListener(args =>
            {
                if (args.isCanceled) { if (fb.playSelectCanceled) Play(fb.selectCanceledData, kind + " · Select Canceled"); }
                else if (fb.playSelectExited) Play(fb.selectExitedData, kind + " · Select Exited");
            });
        }
    }

    void Play(HapticImpulseData data, string label)
    {
        if (data != null) Play(data.amplitude, data.duration, label);
    }

    // Plays the pulse clip with the impulse's amplitude as volume, cut to its duration.
    public void Play(float amplitude, float duration, string label)
    {
        float multiplier = player != null ? player.amplitudeMultiplier : 1f;
        float volume = Mathf.Clamp01(amplitude * multiplier) * loudness;
        source.Stop();
        source.clip = pulseClip;
        source.volume = volume;
        double start = AudioSettings.dspTime + 0.01;
        source.PlayScheduled(start);
        source.SetScheduledEndTime(start + duration);
        Pulsed?.Invoke(handName, label, amplitude * multiplier, duration);
        Debug.Log($"Haptic impulse: {handName} {label}, amplitude {amplitude * multiplier:0.##}, duration {duration:0.###} s");
    }
}
