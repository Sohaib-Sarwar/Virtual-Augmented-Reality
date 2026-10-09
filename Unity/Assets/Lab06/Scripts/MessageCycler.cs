using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Lab06
{
    /// <summary>
    /// Steps a panel through a short series of messages, one at a time, and raises
    /// <see cref="onComplete"/> once the last one has been read.
    ///
    /// This is the pattern VR onboarding uses instead of one long paragraph: a wall of
    /// text at 2 m in a headset is unreadable, and the user has no way to pace it. One
    /// short line plus a Next button lets them take it at their own speed.
    ///
    /// The public surface matches the handout — <c>messageText</c>, <c>messages</c>,
    /// <c>onComplete</c>, <c>NextMessage()</c> — so the Next button binds identically.
    /// Beyond that it guards the cases the listing does not: an empty message array
    /// (the listing indexes <c>messages[0]</c> in Start and throws), and repeated
    /// presses after the last message.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Lab 06/Message Cycler")]
    public sealed class MessageCycler : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("The TMP label these messages are written into.")]
        public TMP_Text messageText;

        [Tooltip("Shown one at a time, in order.")]
        [TextArea(2, 4)] public string[] messages;

        [Header("Events")]
        [Tooltip("Raised once, after the final message has been advanced past.")]
        public UnityEvent onComplete;

        [Header("Progress")]
        [Tooltip("Optional 'Step 2 of 3' readout.")]
        [SerializeField] private TMP_Text progressLabel;

        private int index;
        private bool finished;

        /// <summary>Zero-based index of the message currently on screen.</summary>
        public int CurrentIndex => index;

        /// <summary>How many messages this panel holds.</summary>
        public int Count => messages != null ? messages.Length : 0;

        private void Start() => Show(0);

        /// <summary>Called by the Next button's On Click ().</summary>
        public void NextMessage()
        {
            // Guard against a second press landing after the panel has already
            // completed — without it, onComplete fires repeatedly.
            if (finished)
                return;

            index++;

            if (index < Count)
            {
                Show(index);
                return;
            }

            finished = true;
            onComplete?.Invoke();
        }

        /// <summary>Puts the panel back to its first message. Useful when re-entering a scene.</summary>
        public void Restart()
        {
            finished = false;
            Show(0);
        }

        private void Show(int i)
        {
            index = i;

            if (messageText == null)
                return;

            if (Count == 0)
            {
                // The handout's version throws here. Say something useful instead.
                messageText.text = "(no messages assigned)";
                Debug.LogWarning($"[Lab 06] {name}: MessageCycler has no messages.", this);
                return;
            }

            messageText.text = messages[Mathf.Clamp(i, 0, Count - 1)];

            if (progressLabel != null)
                progressLabel.text = $"{Mathf.Min(i + 1, Count)} / {Count}";
        }

        /// <summary>Lets the scene builder wire this up without touching serialisation.</summary>
        public void Bind(TMP_Text label, TMP_Text progress, string[] lines)
        {
            messageText = label;
            progressLabel = progress;
            messages = lines;
        }
    }
}
