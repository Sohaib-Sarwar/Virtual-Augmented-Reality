using System;
using System.Collections;
using UnityEngine;

namespace Lab11.Demo
{
    /// <summary>Turns the XR Origin / Camera Offset so the head (and gaze) sweeps across the gallery.</summary>
    public class Lab11DemoPilot : MonoBehaviour
    {
        public static Lab11DemoPilot Instance;
        public event Action Finished;
        public bool running;
        Transform origin, offset, cam;

        static readonly string[] Order = { "Orb", "Block", "Capsule", "Pillar", "Prism", "Monolith" };

        void Awake()
        {
            Instance = this;
            var o = GameObject.Find("XR Origin (VR)");
            origin = o.transform; offset = origin.Find("Camera Offset");
            cam = o.GetComponentInChildren<Camera>().transform;
        }

        public void Snap(string target)
        {
            var (yaw, pitch) = Aim(target);
            origin.rotation = Quaternion.Euler(0, yaw, 0);
            offset.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        (float, float) Aim(string target)
        {
            Vector3 p = target == "sky" ? cam.position + Quaternion.Euler(0, -48, 0) * Vector3.forward * 5 + Vector3.up * 2.2f
                                         : GameObject.Find(target).GetComponent<Renderer>().bounds.center;
            var d = p - cam.position;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return (yaw, pitch);
        }

        public void PlayDemo() => StartCoroutine(Run());

        IEnumerator Run()
        {
            running = true;
            Snap("sky");
            yield return new WaitForSeconds(1.5f);
            foreach (var t in Order)
            {
                yield return Turn(t, 1.0f);
                yield return new WaitForSeconds(1.9f);
            }
            yield return Turn("sky", 1.1f);
            yield return new WaitForSeconds(1.6f);
            yield return Turn("Orb", 1.0f);
            yield return new WaitForSeconds(1.4f);
            running = false;
            Finished?.Invoke();
        }

        IEnumerator Turn(string target, float secs)
        {
            float y0 = origin.eulerAngles.y, p0 = offset.localEulerAngles.x;
            if (p0 > 180) p0 -= 360;
            var (y1, p1) = Aim(target);
            for (float t = 0; t < 1f; t += Time.deltaTime / secs)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                origin.rotation = Quaternion.Euler(0, Mathf.LerpAngle(y0, y1, e), 0);
                offset.localRotation = Quaternion.Euler(Mathf.Lerp(p0, p1, e), 0, 0);
                yield return null;
            }
            origin.rotation = Quaternion.Euler(0, y1, 0);
            offset.localRotation = Quaternion.Euler(p1, 0, 0);
        }
    }
}
