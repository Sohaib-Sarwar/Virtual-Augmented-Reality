using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Lab11
{
    /// <summary>
    /// Read-out board for the gaze gallery. Listens to the Hover events of every
    /// XR Simple Interactable in the scene and shows which object the player is
    /// looking at, its distance from the head, and how many gaze hovers occurred.
    /// The colour change itself is wired in the Inspector (Hover Entered / Exited).
    /// </summary>
    public class GazeReadout : MonoBehaviour
    {
        [SerializeField] TMP_Text targetLabel;   // e.g. "ORB"
        [SerializeField] TMP_Text detailLabel;   // e.g. "1.52 m  ·  hover 3"
        [SerializeField] Transform head;         // Main Camera

        int hoverCount;
        Transform current;

        void Start()
        {
            foreach (var item in FindObjectsByType<XRSimpleInteractable>(FindObjectsSortMode.None))
            {
                item.hoverEntered.AddListener(OnHoverEntered);
                item.hoverExited.AddListener(OnHoverExited);
            }
            ShowIdle();
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            hoverCount++;
            current = args.interactableObject.transform;
            targetLabel.text = current.name.ToUpperInvariant();
            Debug.Log($"[Lab 11] Gaze entered {current.name}");
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            if (args.interactableObject.transform != current) return;
            Debug.Log($"[Lab 11] Gaze exited {current.name}");
            current = null;
            ShowIdle();
        }

        void Update()
        {
            if (current == null || head == null) return;
            float d = Vector3.Distance(head.position, current.position);
            detailLabel.text = $"{d:0.00} m  ·  hover {hoverCount}";
        }

        void ShowIdle()
        {
            targetLabel.text = "—";
            detailLabel.text = $"look at an object  ·  hover {hoverCount}";
        }
    }
}
