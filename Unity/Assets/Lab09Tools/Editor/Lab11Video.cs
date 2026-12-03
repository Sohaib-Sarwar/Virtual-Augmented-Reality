using System.IO;
using Lab11.Demo;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace Lab11.EditorTools
{
    [InitializeOnLoad]
    public static class Lab11Video
    {
        const string PendingKey = "Lab11.RecordPending";
        public const string OutputBase = "Recordings/Lab11/VAR_Lab11_Sohaib_465597_BESE14A";
        static RecorderController s_Controller;
        static double s_StartAt;

        static Lab11Video() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        public static void Record()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(OutputBase)));
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
        }

        public static string Pilot(string target)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            var p = Lab11DemoPilot.Instance ?? new GameObject("Lab11 Pilot").AddComponent<Lab11DemoPilot>();
            p.Snap(target);
            return "aimed at " + target;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                Lab09.EditorTools.Lab09Shots.MaximizeGameView(true);
                s_StartAt = EditorApplication.timeSinceStartup + 2.0;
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
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Lab11 Demo"; movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High };
            movie.CaptureAudio = false;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = Path.GetFullPath(OutputBase).Replace('\\', '/');
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30f;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            s_Controller = new RecorderController(settings);
            s_Controller.PrepareRecording();
            s_Controller.StartRecording();
            Time.captureFramerate = 30;
            var pilot = Lab11DemoPilot.Instance ?? new GameObject("Lab11 Pilot").AddComponent<Lab11DemoPilot>();
            pilot.Finished += () => EditorApplication.delayCall += () =>
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                EditorApplication.isPlaying = false;
            };
            pilot.PlayDemo();
        }
    }
}
