using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Lab12.EditorTools
{
    public static class Lab12Build
    {
        const string Log = "Recordings/Lab12/build.txt";

        public static string Start()
        {
            File.WriteAllText(Log, "queued");
            EditorApplication.delayCall += Run;
            return "build queued";
        }

        public static void Run()
        {
            try
            {
                Directory.CreateDirectory("Builds");
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { Lab12Builder.MarkerScene, Lab12Builder.FaceScene },
                    locationPathName = "Builds/VAR_Lab12_Sohaib_465597.apk",
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                File.WriteAllText(Log, "building");
                var archs = PlayerSettings.Android.targetArchitectures;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;   // phone build: ARM64 only (S24 Ultra)
                BuildReport report;
                try { report = BuildPipeline.BuildPlayer(opts); }
                finally { PlayerSettings.Android.targetArchitectures = archs; AssetDatabase.SaveAssets(); }
                var s = report.summary;
                string msg = $"result={s.result} size={s.totalSize} time={s.totalTime} errors={s.totalErrors} path={s.outputPath}";
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == UnityEngine.LogType.Error || m.type == UnityEngine.LogType.Exception) msg += "\nERR " + m.content;
                File.WriteAllText(Log, msg);
            }
            catch (System.Exception e) { File.WriteAllText(Log, "exception " + e); }
        }
    }
}
