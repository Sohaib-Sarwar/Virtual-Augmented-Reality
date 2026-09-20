using UnityEngine;

/// <summary>
/// Section 12c – instantiates a prefab at a specific position when the scene starts.
/// Attach to an empty "container" GameObject; the instances become its children.
/// </summary>
public class PrefabManager : MonoBehaviour
{
    public GameObject prefabToInstantiate;
    public Vector3 spawnPosition = new Vector3(0f, 4f, 0f);
    public int count = 5;
    public Vector3 spacing = new Vector3(0.9f, 0.6f, 0f);

    void Start()
    {
        if (prefabToInstantiate == null)
        {
            Debug.LogWarning($"[{name}] PrefabManager: assign 'Prefab To Instantiate' in the Inspector.");
            return;
        }

        for (int i = 0; i < count; i++)
            Instantiate(prefabToInstantiate, spawnPosition + spacing * i, Quaternion.identity, transform);

        Debug.Log($"[{name}] Instantiated {count} x '{prefabToInstantiate.name}' starting at {spawnPosition}");
    }
}
