using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Runs the whole Lab 05 pipeline once, unattended, when a request file is present
    /// at the project root.
    ///
    /// This exists so the three build steps can be kicked off without someone sitting
    /// at the editor clicking menu items. It is deliberately a one-shot: the request
    /// file is deleted *before* the build starts, so a failure part-way through can
    /// never leave the project re-running the pipeline on every domain reload.
    ///
    /// To trigger it, create an empty file called <c>Lab05_BUILD_REQUEST.txt</c> next
    /// to Assets/ and let the editor regain focus. Nothing happens otherwise, and the
    /// menu items remain the normal way to run this by hand.
    /// </summary>
    [InitializeOnLoad]
    internal static class Lab05AutoRun
    {
        private const string RequestFile = "Lab05_BUILD_REQUEST.txt";
        private const string LogFile = "Lab05_BUILD_LOG.txt";

        private static bool forceRebuild;

        static Lab05AutoRun()
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(), RequestFile);
            if (!File.Exists(path))
                return;

            // The word "full" anywhere in the request forces the art and environment
            // steps to re-run even though their output already exists -- needed when
            // the generators themselves have changed.
            bool full = false;
            try { full = File.ReadAllText(path).IndexOf("full", System.StringComparison.OrdinalIgnoreCase) >= 0; }
            catch (IOException) { /* an unreadable request is still a request */ }

            // Consume the request immediately. If anything below throws, the next
            // reload must not pick it up again.
            try { File.Delete(path); }
            catch (IOException e)
            {
                Debug.LogError($"[Lab 05] Could not consume the build request: {e.Message}. Skipping auto-run.");
                return;
            }

            forceRebuild = full;

            // Defer to the first idle editor frame: InitializeOnLoad runs mid domain
            // reload, which is far too early to be opening scenes or importing assets.
            EditorApplication.delayCall += RunPipeline;
        }

        private static void RunPipeline()
        {
            var log = new System.Text.StringBuilder();
            void Note(string line)
            {
                log.AppendLine($"[{System.DateTime.Now:HH:mm:ss}] {line}");
                Debug.Log("[Lab 05 auto] " + line);
            }

            bool ok = false;

            try
            {
                Lab05LocomotionBuilder.Silent = true;

                // Steps 1 and 2 write assets that do not change between runs, and step 1
                // takes minutes. Skip them when their output is already on disk, so a
                // re-run to pick up a scene fix is quick.
                if (forceRebuild || AssetDatabase.LoadAssetAtPath<Material>(
                        $"{Lab05Design.MaterialsFolder}/{Lab05Assets.StoneFloor}.mat") == null)
                {
                    Note("Step 1/3 — building the art library (textures, materials, model prefabs)…");
                    Lab05Assets.BuildAll();
                    Note("Step 1/3 complete.");
                }
                else
                {
                    Note("Step 1/3 — art library already present, skipping.");
                }

                if (forceRebuild || AssetDatabase.LoadAssetAtPath<Material>(
                        $"{Lab05Design.EnvironmentFolder}/{Lab05Environment.SkyboxMaterial}.mat") == null)
                {
                    Note("Step 2/3 — building environment assets (skybox + post-processing profiles)…");
                    Lab05Environment.BuildEnvironmentAssets();
                    Note("Step 2/3 complete.");
                }
                else
                {
                    Note("Step 2/3 — environment assets already present, skipping.");
                }

                Note("Step 3/3 — building the locomotion scene…");
                Lab05LocomotionBuilder.Build();
                Note("Step 3/3 complete.");

                Note("Validating against the handout…");
                string report = Lab05Validator.RunHeadless();
                File.WriteAllText(
                    Path.Combine(Directory.GetCurrentDirectory(), "Lab05_VALIDATION.txt"), report);
                Note("Validation written to Lab05_VALIDATION.txt");
                Note(report.Substring(report.LastIndexOf("---", System.StringComparison.Ordinal) + 1).Trim());

                ok = true;
                Note("Pipeline finished. Open Tools > Lab 05 > 4. Setup Validator to review.");
            }
            catch (System.Exception e)
            {
                Note("FAILED: " + e.GetType().Name + ": " + e.Message);
                log.AppendLine(e.StackTrace);
                Debug.LogException(e);
            }
            finally
            {
                Lab05LocomotionBuilder.Silent = false;
                forceRebuild = false;
                EditorUtility.ClearProgressBar();

                log.Insert(0, ok
                    ? "LAB 05 AUTO-BUILD: SUCCESS\n\n"
                    : "LAB 05 AUTO-BUILD: FAILED\n\n");

                try
                {
                    File.WriteAllText(
                        Path.Combine(Directory.GetCurrentDirectory(), LogFile),
                        log.ToString());
                }
                catch (IOException)
                {
                    // Writing the transcript is a convenience, not a requirement.
                }
            }
        }
    }
}
