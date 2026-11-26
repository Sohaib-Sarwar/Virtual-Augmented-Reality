using UnityEngine;

namespace Lab12
{
    /// <summary>On the AR Default Face prefab: shows or hides the hat and glasses of every tracked face.</summary>
    public class FaceAccessories : MonoBehaviour
    {
        public static bool ShowHat = true;
        public static bool ShowGlasses = true;

        public GameObject hat;
        public GameObject glasses;

        void Update()
        {
            if (hat != null && hat.activeSelf != ShowHat) hat.SetActive(ShowHat);
            if (glasses != null && glasses.activeSelf != ShowGlasses) glasses.SetActive(ShowGlasses);
        }
    }
}
