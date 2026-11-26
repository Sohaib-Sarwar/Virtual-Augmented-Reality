using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Lab12
{
    /// <summary>Shows on the screen UI whether the MarkerIcon image is being tracked.</summary>
    public class ARMarkerStatus : MonoBehaviour
    {
        public ARTrackedImageManager imageManager;
        public TMP_Text statusText;
        public TMP_Text detailText;
        public UnityEngine.UI.Image statusDot;
        public Color scanningColor = new Color(0.96f, 0.69f, 0.25f);
        public Color trackingColor = new Color(0.36f, 0.85f, 0.56f);

        void OnEnable()
        {
            imageManager.trackablesChanged.AddListener(OnTrackablesChanged);
            Refresh();
        }

        void OnDisable() => imageManager.trackablesChanged.RemoveListener(OnTrackablesChanged);

        void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            foreach (var image in args.added)
                Debug.Log($"[Lab 12] Marker '{image.referenceImage.name}' detected - prefab spawned.");
            Refresh();
        }

        void Refresh()
        {
            ARTrackedImage tracked = null;
            foreach (var image in imageManager.trackables)
                if (image.trackingState == TrackingState.Tracking) { tracked = image; break; }

            if (tracked == null)
            {
                statusText.text = "Scanning for marker";
                detailText.text = "Point the camera at the MarkerIcon print";
                statusDot.color = scanningColor;
            }
            else
            {
                statusText.text = "Marker tracked";
                detailText.text = $"{tracked.referenceImage.name}  ·  {tracked.size.x * 100f:0} × {tracked.size.y * 100f:0} cm";
                statusDot.color = trackingColor;
            }
        }
    }
}
