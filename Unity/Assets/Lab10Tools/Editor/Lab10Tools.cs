using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Lab09.EditorTools;
using Lab10.Demo;
using TMPro;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using Object = UnityEngine.Object;

namespace Lab10.EditorTools
{
    public static class Lab10Shots
    {
        public static string StartPilot(string routine, bool pause)
        {
            if (!EditorApplication.isPlaying) return "not playing";
            var pilot = Lab10DemoPilot.Instance;
            if (pilot == null) pilot = new GameObject("Lab10 Demo Pilot").AddComponent<Lab10DemoPilot>();
            pilot.pauseAtHolds = pause;
            pilot.Play(routine);
            return "started " + routine + (pilot.lastError != "" ? " err=" + pilot.lastError : "");
        }

        public static string PilotState()
        {
            var p = Lab10DemoPilot.Instance;
            if (p == null) return "no pilot";
            return $"running={p.running} holding={p.isHolding} hold={p.currentHold} finished={p.finished} err={p.lastError} report={Lab10DemoPilot.report.Replace("\n", " | ")} coll={Lab10DemoPilot.hits}";
        }

        public static void PilotResume() { if (Lab10DemoPilot.Instance != null) Lab10DemoPilot.Instance.Resume(); EditorApplication.isPaused = false; }

        /// <summary>Clear the Console a moment from now (after the bridge's own log lines).</summary>
        public static void ClearConsoleSoon(double seconds)
        {
            double at = EditorApplication.timeSinceStartup + seconds;
            EditorApplication.CallbackFunction cb = null;
            cb = () =>
            {
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= cb;
                var le = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries");
                le?.GetMethod("Clear", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.Invoke(null, null);
            };
            EditorApplication.update += cb;
        }

        public static string ConsoleFilter(string text)
        {
            var le = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries");
            var m = le?.GetMethod("SetFilteringText", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m == null) return "no SetFilteringText";
            m.Invoke(null, new object[] { text });
            var cw = typeof(Editor).Assembly.GetType("UnityEditor.ConsoleWindow");
            foreach (var w in Resources.FindObjectsOfTypeAll(cw).Cast<EditorWindow>())
            {
                var f = cw.GetField("m_SearchText", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                f?.SetValue(w, text);
                w.Repaint();
            }
            return "filter=" + text;
        }

        public static void LogLevel(bool all) { Debug.unityLogger.filterLogType = all ? LogType.Log : LogType.Warning; }

        public static void ShowConsoleAndGame()
        {
            var gv = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            var game = Resources.FindObjectsOfTypeAll(gv).Cast<EditorWindow>().FirstOrDefault();
            if (game != null) { game.maximized = false; game.Focus(); }
            var cw = typeof(Editor).Assembly.GetType("UnityEditor.ConsoleWindow");
            EditorWindow.GetWindow(cw).Focus();
        }

        public static string SetPlayerPrefs(string lastPlayer, int lastScore, string bestPlayer, int bestScore)
        {
            if (lastPlayer == null) PlayerPrefs.DeleteAll();
            else
            {
                PlayerPrefs.SetString("LastPlayer", lastPlayer); PlayerPrefs.SetInt("LastScore", lastScore);
                if (bestPlayer != null) { PlayerPrefs.SetString("BestPlayer", bestPlayer); PlayerPrefs.SetInt("BestScore", bestScore); }
            }
            PlayerPrefs.Save();
            return $"Last={PlayerPrefs.GetString("LastPlayer", "-")}/{PlayerPrefs.GetInt("LastScore", -1)} Best={PlayerPrefs.GetString("BestPlayer", "-")}/{PlayerPrefs.GetInt("BestScore", -1)}";
        }

        public static string Prefs() => SetPrefsRead();
        static string SetPrefsRead() => $"Last={PlayerPrefs.GetString("LastPlayer", "-")}/{PlayerPrefs.GetInt("LastScore", -1)} Best={PlayerPrefs.GetString("BestPlayer", "-")}/{PlayerPrefs.GetInt("BestScore", -1)}";

        /// <summary>Change a grab setting on an object in the open scene (used to show the in-between states the manual asks for).</summary>
        public static string SetGrab(string obj, bool throwOnDetach, bool forceGravity)
        {
            var g = Lab09Builder.FindInScene(obj)?.GetComponent<XRGrabInteractable>();
            if (g == null) return "missing " + obj;
            g.throwOnDetach = throwOnDetach;
            g.forceGravityOnDetach = forceGravity;
            EditorUtility.SetDirty(g);
            return $"{obj}: throwOnDetach={g.throwOnDetach} forceGravity={g.forceGravityOnDetach}";
        }
    }

    // ===================================================================
    [InitializeOnLoad]
    public static class Lab10VideoRecorder
    {
        const string PendingKey = "Lab10.RecordPending";
        const string RoutineKey = "Lab10.RecordRoutine";
        public const string OutputBase = "Recordings/Lab10/VAR_Lab10_Sohaib_465597_BESE14A";
        static RecorderController s_Controller;
        static double s_StartAt;
        static bool s_PilotStarted;

        static Lab10VideoRecorder() { EditorApplication.playModeStateChanged += OnPlayModeChanged; }

        [MenuItem("Tools/Lab 10/3. Record Demo Video", priority = 3)]
        public static void Record() => Record("video");

        public static void Record(string routine)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Lab 10] Stop Play Mode first."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(OutputBase)));
            SessionState.SetBool(PendingKey, true);
            SessionState.SetString(RoutineKey, routine);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                Lab09Shots.MaximizeGameView(true);
                s_StartAt = EditorApplication.timeSinceStartup + 2.0;
                s_PilotStarted = false;
                EditorApplication.update += WaitThenPilot;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode && s_Controller != null)
            {
                if (s_Controller.IsRecording()) s_Controller.StopRecording();
                s_Controller = null;
                EditorApplication.update -= WaitThenPilot;
            }
        }

        static void StartRecorder()
        {
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Lab10 Demo";
            movie.Enabled = true;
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
        }

        static void WaitThenPilot()
        {
            if (s_PilotStarted || EditorApplication.timeSinceStartup < s_StartAt) return;
            s_PilotStarted = true;
            EditorApplication.update -= WaitThenPilot;
            StartRecorder();
            var pilot = new GameObject("Lab10 Demo Pilot").AddComponent<Lab10DemoPilot>();
            pilot.Finished += () => EditorApplication.delayCall += () =>
            {
                if (s_Controller != null && s_Controller.IsRecording()) s_Controller.StopRecording();
                EditorApplication.isPlaying = false;
            };
            pilot.speed = 1f;
            pilot.Play(SessionState.GetString(RoutineKey, "video"));
        }
    }
}
