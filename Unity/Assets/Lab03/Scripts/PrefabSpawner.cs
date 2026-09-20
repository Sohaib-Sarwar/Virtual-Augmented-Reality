using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// LAB TASK – releases prefab instances from a designated spawn location at runtime
/// (Instantiate), so they slide/roll/bounce down the ramps and collide with each other.
///
/// Controls:  E = spawn one (GetKeyDown)   B = burst of 10   P = pause/resume auto spawn
///            hold Fire1 (Left Mouse / Left Ctrl / gamepad A) = continuous stream (GetButton)
///            R = remove all spawned objects
/// </summary>
public class PrefabSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    public GameObject[] prefabs;

    [Header("Where")]
    public Transform spawnPoint;
    public float spawnRadius = 0.5f;
    public Vector3 launchDirection = Vector3.right;
    public float launchSpeed = 1.5f;
    public float randomSpin = 3f;

    [Header("When")]
    public bool autoSpawn = true;
    public float spawnInterval = 0.7f;
    public int burstCount = 10;
    public float burstDelay = 0.08f;
    public float streamInterval = 0.12f;

    [Header("Limits")]
    public int maxAlive = 60;
    [Tooltip("Seconds before a spawned object is destroyed (0 = never)")]
    public float lifetime = 30f;
    public float killHeight = -5f;

    public int AliveCount => alive.Count;
    public int TotalSpawned => total;
    public bool IsAutoSpawning => autoSpawn;

    readonly List<GameObject> alive = new List<GameObject>();
    Transform container;
    float autoTimer, streamTimer;
    int total;

    void Awake()
    {
        if (spawnPoint == null) spawnPoint = transform;
        container = new GameObject("Spawned Prefabs (runtime)").transform;
    }

    void Start()
    {
        int count = prefabs != null ? prefabs.Length : 0;
        Debug.Log($"<color=#FFB74D>[Spawner]</color> Ready – {count} prefab types, auto spawn every {spawnInterval}s from '{spawnPoint.name}'. E = one, B = burst, hold Fire1 = stream, P = pause, R = clear.");
    }

    void Update()
    {
        // Clean up destroyed / fallen objects
        alive.RemoveAll(go => go == null);
        for (int i = alive.Count - 1; i >= 0; i--)
        {
            if (alive[i].transform.position.y < killHeight)
            {
                Destroy(alive[i]);
                alive.RemoveAt(i);
            }
        }

        // Automatic spawning
        if (autoSpawn)
        {
            autoTimer += Time.deltaTime;
            if (autoTimer >= spawnInterval)
            {
                autoTimer = 0f;
                SpawnOne();
            }
        }

        // User input
        if (InputCompat.GetKeyDown(KeyCode.E)) SpawnOne();
        if (InputCompat.GetKeyDown(KeyCode.B)) StartCoroutine(Burst(burstCount));
        if (InputCompat.GetKeyDown(KeyCode.P))
        {
            autoSpawn = !autoSpawn;
            Debug.Log($"<color=#FFB74D>[Spawner]</color> Auto spawn {(autoSpawn ? "resumed" : "paused")} (P key)");
        }
        if (InputCompat.GetKeyDown(KeyCode.R)) ClearAll();

        if (InputCompat.GetFire1())
        {
            streamTimer += Time.deltaTime;
            if (streamTimer >= streamInterval)
            {
                streamTimer = 0f;
                SpawnOne();
            }
        }
    }

    public GameObject SpawnOne()
    {
        if (prefabs == null || prefabs.Length == 0) return null;

        if (alive.Count >= maxAlive)
        {
            GameObject oldest = alive[0];
            alive.RemoveAt(0);
            if (oldest != null) Destroy(oldest);
        }

        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
        if (prefab == null) return null;

        Vector3 pos = spawnPoint.position + Random.insideUnitSphere * spawnRadius;
        GameObject go = Instantiate(prefab, pos, Random.rotation, container);
        total++;
        go.name = $"{prefab.name}_{total:000}";

        if (go.TryGetComponent(out Rigidbody rb))
        {
            rb.linearVelocity = launchDirection.normalized * launchSpeed;
            rb.angularVelocity = Random.insideUnitSphere * randomSpin;
        }

        alive.Add(go);
        if (lifetime > 0f) Destroy(go, lifetime);
        return go;
    }

    IEnumerator Burst(int count)
    {
        Debug.Log($"<color=#FFB74D>[Spawner]</color> Burst of {count} (B key)");
        for (int i = 0; i < count; i++)
        {
            SpawnOne();
            yield return new WaitForSeconds(burstDelay);
        }
    }

    public void ClearAll()
    {
        foreach (GameObject go in alive)
            if (go != null) Destroy(go);
        alive.Clear();
        Debug.Log("<color=#FFB74D>[Spawner]</color> Cleared all spawned objects (R key)");
    }

    void OnDrawGizmos()
    {
        Transform p = spawnPoint != null ? spawnPoint : transform;
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(p.position, spawnRadius);
        Gizmos.DrawLine(p.position, p.position + launchDirection.normalized * 1.5f);
    }
}
