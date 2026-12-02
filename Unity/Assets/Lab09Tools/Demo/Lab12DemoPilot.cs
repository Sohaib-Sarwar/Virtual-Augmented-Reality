#if UNITY_EDITOR
using System;
using System.Collections;
using Lab12;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Simulation;

namespace Lab12.Demo
{
    /// <summary>Drives the XR Simulation camera along a fixed path so the demo video is repeatable.</summary>
    public class Lab12DemoPilot : MonoBehaviour
    {
        public event Action Finished;
        static readonly Vector3 Marker = new Vector3(0f, 0.865f, 0.48f);

        public void PlayMarkerDemo() { DontDestroyOnLoad(gameObject); StartCoroutine(MarkerDemo()); }
        public void PlayFacePreview() { StartCoroutine(FacePreview()); }

        static Transform Rig()
        {
            var p = FindFirstObjectByType<SimulationCameraPoseProvider>();
            return p != null ? p.transform : null;
        }

        static void Set(Vector3 pos, Vector3 lookAt)
        {
            var r = Rig(); if (r == null) return;
            r.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
        }

        static IEnumerator Move(Vector3 fromPos, Vector3 fromLook, Vector3 toPos, Vector3 toLook, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                Set(Vector3.Lerp(fromPos, toPos, k), Vector3.Lerp(fromLook, toLook, k));
                yield return null;
            }
            Set(toPos, toLook);
        }

        static Vector3 Orbit(float deg, float radius, float height)
        {
            float a = deg * Mathf.Deg2Rad;
            return Marker + new Vector3(Mathf.Sin(a) * radius, height, -Mathf.Cos(a) * radius);
        }

        static void Press(string buttonName)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.name == buttonName) { b.onClick.Invoke(); b.Select(); return; }
        }

        IEnumerator MarkerDemo()
        {
            while (Rig() == null) yield return null;
            Vector3 wallPos = new Vector3(0.45f, 1.45f, -0.35f), wallLook = new Vector3(1.0f, 1.55f, 1.2f);
            Set(wallPos, wallLook);
            yield return new WaitForSeconds(2.2f);                                   // scanning, marker not in view
            Vector3 front = Orbit(0f, 0.50f, 0.27f);
            yield return Move(wallPos, wallLook, front, Marker, 2.4f);               // marker comes into view -> detected
            yield return new WaitForSeconds(1.6f);
            for (float t = 0; t < 6f; t += Time.deltaTime)                            // walk around the model
            {
                float k = Mathf.SmoothStep(0, 1, t / 6f);
                Set(Orbit(Mathf.Lerp(0f, -110f, k), Mathf.Lerp(0.50f, 0.40f, Mathf.Sin(k * Mathf.PI)), Mathf.Lerp(0.27f, 0.18f, Mathf.Sin(k * Mathf.PI))), Marker);
                yield return null;
            }
            Vector3 back = Orbit(-110f, 0.50f, 0.27f);
            yield return Move(back, Marker, front, Marker, 2.2f);
            Press("Info Button");                                                     // hide the info card
            yield return new WaitForSeconds(1.2f);
            Press("Info Button");                                                     // show it again
            yield return new WaitForSeconds(1.2f);
            Press("Face Filter Button");                                              // switch to the face filter scene
            yield return new WaitForSeconds(1.4f);
            Finished?.Invoke();
        }

        IEnumerator FacePreview()
        {
            var face = GameObject.Find("Face Preview");
            for (float t = 0; t < 7.5f; t += Time.deltaTime)
            {
                if (face) face.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(t / 7.5f * Mathf.PI * 2f) * 38f, 0f);
                yield return null;
            }
            Finished?.Invoke();
        }
    }
}
#endif
