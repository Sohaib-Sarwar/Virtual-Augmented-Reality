using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lab12
{
    /// <summary>Screen-space buttons shared by both AR scenes.</summary>
    public class ARScreenControls : MonoBehaviour
    {
        public string otherScene;

        public void ToggleModelInfo()
        {
            foreach (var display in FindObjectsByType<LunarModuleDisplay>(FindObjectsSortMode.None))
                display.ToggleInfo();
        }

        public void ToggleSound() => AudioListener.pause = !AudioListener.pause;

        public void ToggleHat() => FaceAccessories.ShowHat = !FaceAccessories.ShowHat;

        public void ToggleGlasses() => FaceAccessories.ShowGlasses = !FaceAccessories.ShowGlasses;

        public void OpenOtherScene() => SceneManager.LoadScene(otherScene);
    }
}
