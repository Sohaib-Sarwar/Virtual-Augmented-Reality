using System.IO;
using Lab10.Demo;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

namespace Lab14.EditorTools
{
    [InitializeOnLoad]
    public static class Lab14Video
    {
        const string PendingKey = "Lab14.RecordPending";
        public const string OutputBase = "Recordings/Lab14/VAR_Lab14_raw";
        static RecorderController s_Controller;
        static double s_StartAt;

        static Lab14Video() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        public static string Record()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(OutputBase)));
            EditorUtility.audioMasterMute = false;
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
            return "recording";
        }

        static Lab10DemoPilot Pilot()
        {
            var p = Lab10DemoPilot.Instance;
            return p != null ? p : new GameObject("Lab14 Pilot").AddComponent<Lab10DemoPilot>();
        }

        public static string Start(string routine, bool pause)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            EditorUtility.audioMasterMute = false;
            var p = Pilot();
            p.pauseAtHolds = pause;
            p.Play(routine);
            return "started " + routine + " " + p.lastError;
        }

        public static string State()
        {
            var p = Lab10DemoPilot.Instance;
            if (p == null) return "no pilot";
            return $"running={p.running} holding={p.isHolding} hold={p.currentHold} finished={p.finished} paused={EditorApplication.isPaused} err={p.lastError} | {Lab10DemoPilot.lab14.Replace("\n", " | ")}";
        }

        public static void Resume()
        {
            if (Lab10DemoPilot.Instance != null) Lab10DemoPilot.Instance.Resume();
            EditorApplication.isPaused = false;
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
            movie.name = "Lab14 Demo"; movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High };
            movie.CaptureAudio = true;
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
            var pilot = Pilot();
            pilot.pauseAtHolds = false;
            pilot.Finished += () => EditorApplication.delayCall += () =>
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                EditorApplication.isPlaying = false;
            };
            pilot.Play("lab14video");
        }
    }
}
