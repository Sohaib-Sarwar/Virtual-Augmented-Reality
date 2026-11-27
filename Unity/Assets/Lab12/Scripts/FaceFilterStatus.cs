using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Lab12
{
    /// <summary>Tells the user whether the front camera currently tracks a face.</summary>
    public class FaceFilterStatus : MonoBehaviour
    {
        public ARFaceManager faceManager;
        public TMP_Text statusText;
        public TMP_Text detailText;
        public UnityEngine.UI.Image statusDot;
        public Color searchingColor = new Color(0.96f, 0.69f, 0.25f);
        public Color trackingColor = new Color(0.36f, 0.85f, 0.56f);

        void OnEnable()
        {
            faceManager.trackablesChanged.AddListener(OnFacesChanged);
            Refresh();
        }

        void OnDisable() => faceManager.trackablesChanged.RemoveListener(OnFacesChanged);

        void OnFacesChanged(ARTrackablesChangedEventArgs<ARFace> args) => Refresh();

        void Refresh()
        {
            int tracked = 0;
            foreach (var face in faceManager.trackables)
                if (face.trackingState == TrackingState.Tracking) tracked++;

            statusText.text = tracked > 0 ? "Face tracked" : "Looking for a face";
            detailText.text = tracked > 0 ? "Hat and glasses follow your head" : "Hold the phone at arm's length, front camera";
            statusDot.color = tracked > 0 ? trackingColor : searchingColor;
        }
    }
}
