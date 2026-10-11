using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lab06
{
    /// <summary>
    /// Loads a scene by name when a UI button asks for it.
    ///
    /// The handout's one-liner is <c>SceneManager.LoadScene(sceneName)</c>, and that is
    /// still what happens. What is added around it is the diagnosis for the single most
    /// common way this fails in this lab: the scene is not in the Build Profiles Scene
    /// List. When that happens Unity throws a bare "Scene couldn't be loaded because it
    /// has not been added to the build settings", which is easy to miss in a headset
    /// with the Console behind you. This checks first and logs a message naming the
    /// scene and the exact fix.
    ///
    /// A guard also stops a second press during the load — in VR the ray can easily
    /// trigger a button twice, and a double LoadScene produces a visible hitch.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Lab 06/Scene Loader")]
    public sealed class SceneLoader : MonoBehaviour
    {
        [Header("Behaviour")]
        [Tooltip("Ignore further requests once a load has been asked for.")]
        [SerializeField] private bool blockDoubleLoad = true;

        [Tooltip("Logs the name greeting before switching, so the video shows which scene is which.")]
        [SerializeField] private bool announceOnLoad = true;

        private bool loading;

        /// <summary>Called by a button's On Click () with the scene name typed in the Inspector.</summary>
        public void LoadScene(string sceneName)
        {
            if (blockDoubleLoad && loading)
                return;

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError($"[Lab 06] {name}: LoadScene was called with no scene name. " +
                               "Type the scene name into the On Click () field — no file extension.", this);
                return;
            }

            if (!IsInBuildList(sceneName))
            {
                Debug.LogError(
                    $"[Lab 06] Scene '{sceneName}' is not in the Build Profiles Scene List, so it cannot be loaded.\n" +
                    "Fix: File > Build Profiles > Scene List > Add Open Scenes (both Lab6_UIScene and Lab6_SecondScene).",
                    this);
                return;
            }

            loading = true;

            if (announceOnLoad)
                Debug.Log($"[Lab 06] Hi, this is Sohaib Sarwar — loading scene '{sceneName}'.");

            SceneManager.LoadScene(sceneName);
        }

        /// <summary>Reloads whatever scene is active. Handy as a reset button.</summary>
        public void ReloadCurrentScene() => LoadScene(SceneManager.GetActiveScene().name);

        /// <summary>
        /// Walks the build list comparing file names. SceneManager exposes paths, not
        /// names, so the comparison has to strip the directory and the .unity extension.
        /// </summary>
        private static bool IsInBuildList(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (string.IsNullOrEmpty(path))
                    continue;

                if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path),
                                  sceneName, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
