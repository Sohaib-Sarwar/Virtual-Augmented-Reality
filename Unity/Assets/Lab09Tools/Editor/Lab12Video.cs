using System.IO;
using Lab12.Demo;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lab12.EditorTools
{
    [InitializeOnLoad]
    public static class Lab12Video
    {
        const string PendingKey = "Lab12.RecordPending";
        static RecorderController s_Controller;
        static double s_StartAt;

        static Lab12Video() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        /// <param name="part">"marker" or "face"</param>
        public static string Record(string part)
        {
            Directory.CreateDirectory("Recordings/Lab12");
            EditorSceneManager.OpenScene(part == "face" ? Lab12Builder.FacePreviewScene : Lab12Builder.MarkerScene);
            Lab12Tools.SetGameViewSize(1080, 1920, "16:9 Portrait (1080x1920)");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            SessionState.SetString(PendingKey, part);
            EditorApplication.isPlaying = true;
            return "recording " + part;
        }

        public static bool Busy => s_Controller != null && s_Controller.IsRecording();

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetString(PendingKey, "") != "")
            {
                Lab09.EditorTools.Lab09Shots.MaximizeGameView(true);
                s_StartAt = EditorApplication.timeSinceStartup + 2.5;
                EditorApplication.update += WaitThenGo;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                s_Controller = null;
                Time.captureFramerate = 0;
            }
        }

        static void WaitThenGo()
        {
            if (EditorApplication.timeSinceStartup < s_StartAt) return;
            EditorApplication.update -= WaitThenGo;
            string part = SessionState.GetString(PendingKey, "marker");
            SessionState.SetString(PendingKey, "");

            var pilot = new GameObject("Lab12 Pilot").AddComponent<Lab12DemoPilot>();
            if (part == "marker") pilot.PlayMarkerDemo(); else pilot.PlayFacePreview();

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Lab12 " + part; movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High };
            movie.CaptureAudio = part == "marker";
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1080, OutputHeight = 1920 };
            movie.OutputFile = Path.GetFullPath("Recordings/Lab12/Lab12_" + part).Replace('\\', '/');
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            s_Controller = new RecorderController(settings);
            s_Controller.PrepareRecording();
            s_Controller.StartRecording();
            pilot.Finished += () => EditorApplication.delayCall += () =>
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                EditorApplication.isPlaying = false;
            };
        }
    }
}
