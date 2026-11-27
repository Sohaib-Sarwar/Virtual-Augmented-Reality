using UnityEngine;

namespace Lab12
{
    /// <summary>
    /// Lives on the LunarModule prefab that the AR Tracked Image Manager spawns on the marker:
    /// grows in, turns slowly, keeps its info card facing the camera and plays its 3D sound once.
    /// </summary>
    public class LunarModuleDisplay : MonoBehaviour
    {
        public Transform model;
        public Transform infoCard;
        public AudioSource radio;
        public float turnSpeed = 14f;      // degrees per second
        public float growTime = 0.6f;      // seconds

        Vector3 m_FullScale;
        float m_SpawnTime;

        void Awake()
        {
            m_FullScale = model.localScale;
            model.localScale = Vector3.zero;
            m_SpawnTime = Time.time;
        }

        void Start()
        {
            if (radio != null) radio.Play();
        }

        void Update()
        {
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - m_SpawnTime) / growTime);
            model.localScale = m_FullScale * k;
            model.Rotate(0f, turnSpeed * Time.deltaTime, 0f, Space.Self);

            var cam = Camera.main;
            if (cam != null && infoCard != null)
            {
                Vector3 away = infoCard.position - cam.transform.position;
                if (away.sqrMagnitude > 1e-6f) infoCard.rotation = Quaternion.LookRotation(away, cam.transform.up);
            }
        }

        public void ToggleInfo() => infoCard.gameObject.SetActive(!infoCard.gameObject.activeSelf);
    }
}
