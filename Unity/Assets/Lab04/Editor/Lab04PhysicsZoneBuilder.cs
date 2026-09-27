using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lab04.EditorTools
{
    /// <summary>
    /// Places a compact Lab-03 physics zone on the Lab-02 terrain, built entirely from the
    /// assets Lab03SceneBuilder already generates. Nothing is duplicated: the prefabs, physics
    /// materials, surface materials and the PrefabSpawner component all come from Assets/Lab03.
    ///
    /// Run Tools → Lab 03 → Build Lab Task Scene (Arena) once first, so those assets exist.
    /// The full Lab-03 Arena is a walled 30 x 30 m room, which does not belong on open terrain,
    /// so this rebuilds the same ideas at a scale that suits a VR walkthrough.
    /// </summary>
    public static class Lab04PhysicsZoneBuilder
    {
        private const string Lab04Root = "Assets/Lab04/Generated";
        private const string Lab03Prefabs = "Assets/Lab03/Prefabs";
        private const string Lab03Physics = "Assets/Lab03/PhysicsMaterials";
        private const string Lab03Materials = "Assets/Lab03/Materials";

        private const string ZoneName = "Lab04_PhysicsZone";

        /// <summary>Metres ahead of the world origin. The VR start marker sits at z = -6.</summary>
        private static readonly Vector3 ZoneOffset = new Vector3(0f, 0f, 9f);

        // --- menu ---------------------------------------------------------------

        [MenuItem("Tools/Lab 04/Build Lab-03 Physics Zone", false, 21)]
        public static void BuildPhysicsZone()
        {
            if (!Lab03AssetsExist())
            {
                EditorUtility.DisplayDialog(
                    "Lab 03 assets not found",
                    "This builder reuses the prefabs, physics materials and materials created by " +
                    "Lab03SceneBuilder, rather than generating duplicates.\n\n" +
                    "Run Tools → Lab 03 → Build Lab Task Scene (Arena) once, then run this again.",
                    "OK");

                Debug.LogError("[Lab 04] Aborted: no physics prefabs found under " + Lab03Prefabs +
                               ". Run Tools → Lab 03 → Build Lab Task Scene (Arena) first.");
                return;
            }

            Directory.CreateDirectory($"{Lab04Root}/Materials");
            AssetDatabase.Refresh();

            var lab03 = new Lab03Library();
            Vector3 origin = ResolveZoneOrigin();

            GameObject zone = BuildZoneGeometry(origin, lab03);
            Transform spawnPoint = BuildSpawner(zone, origin, lab03);
            PlaceStartingObjects(zone, lab03);
            BuildTriggerTarget(zone);

            AssetDatabase.SaveAssets();
            Selection.activeGameObject = zone;

            Debug.Log(
                $"[Lab 04] Physics zone placed at {origin} using {lab03.Prefabs.Length} Lab-03 prefab(s). " +
                $"Spawner releases from {spawnPoint.position}. Trigger target is 'Lab04_TriggerTarget'.\n" +
                "Spawner controls in Play Mode: E = one, B = burst, hold Fire1 = stream, P = pause, R = clear.",
                zone);
        }

        [MenuItem("Tools/Lab 04/Build Everything (Terrain + Physics Zone)", false, 1)]
        public static void BuildEverything()
        {
            Lab04TerrainBuilder.BuildTerrain();
            BuildPhysicsZone();
        }

        // --- Lab-03 asset lookup ------------------------------------------------

        private static bool Lab03AssetsExist()
        {
            return AssetDatabase.IsValidFolder(Lab03Prefabs) &&
                   AssetDatabase.FindAssets("t:Prefab", new[] { Lab03Prefabs }).Length > 0;
        }

        /// <summary>Everything this builder borrows from Lab 03, resolved once.</summary>
        private class Lab03Library
        {
            public readonly GameObject[] Prefabs;
            public readonly GameObject Ball, IceCube, Crate, Capsule, Orb;

            public readonly PhysicsMaterial Wood, Ice, Rubber, Metal, Bouncy;
            public readonly Material RampWood, Chrome, Hazard, Emissive, Gold, UnlitMarker;

            public Lab03Library()
            {
                Ball = Prefab("P_BouncyBall");
                IceCube = Prefab("P_IceCube");
                Crate = Prefab("P_WoodCrate");
                Capsule = Prefab("P_HeavyCapsule");
                Orb = Prefab("P_GlowOrb");

                // Every Lab-03 prefab that actually simulates, including the prefab variant.
                Prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { Lab03Prefabs })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                    .Where(p => p != null && p.GetComponent<Rigidbody>() != null)
                    .ToArray();

                Wood = Load<PhysicsMaterial>(Lab03Physics, "PM_Wood", "physicsMaterial");
                Ice = Load<PhysicsMaterial>(Lab03Physics, "PM_Ice", "physicsMaterial");
                Rubber = Load<PhysicsMaterial>(Lab03Physics, "PM_Rubber", "physicsMaterial");
                Metal = Load<PhysicsMaterial>(Lab03Physics, "PM_Metal", "physicsMaterial");
                Bouncy = Load<PhysicsMaterial>(Lab03Physics, "PM_Bouncy", "physicsMaterial");

                RampWood = Load<Material>(Lab03Materials, "M_Ramp_Wood", "mat");
                Chrome = Load<Material>(Lab03Materials, "M_Metal_Chrome", "mat");
                Hazard = Load<Material>(Lab03Materials, "M_Hazard_Stripes", "mat");
                Emissive = Load<Material>(Lab03Materials, "M_Emissive_Glow", "mat");
                Gold = Load<Material>(Lab03Materials, "M_Specular_Gold", "mat");
                UnlitMarker = Load<Material>(Lab03Materials, "M_Unlit_Marker", "mat");
            }

            private static GameObject Prefab(string assetName) =>
                AssetDatabase.LoadAssetAtPath<GameObject>($"{Lab03Prefabs}/{assetName}.prefab");

            private static T Load<T>(string folder, string assetName, string extension) where T : Object =>
                AssetDatabase.LoadAssetAtPath<T>($"{folder}/{assetName}.{extension}");
        }

        // --- placement ----------------------------------------------------------

        private static Vector3 ResolveZoneOrigin()
        {
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();

            if (terrain == null)
            {
                Debug.LogWarning("[Lab 04] No terrain in the scene, so the physics zone sits at y = 0. " +
                                 "Run Tools → Lab 04 → Build Lab-02 Terrain first to put it on the ground.");
                return ZoneOffset;
            }

            float ground = terrain.SampleHeight(ZoneOffset) + terrain.transform.position.y;
            return new Vector3(ZoneOffset.x, ground, ZoneOffset.z);
        }

        private static GameObject BuildZoneGeometry(Vector3 origin, Lab03Library lab03)
        {
            GameObject existing = GameObject.Find(ZoneName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            var zone = new GameObject(ZoneName);
            zone.transform.position = origin;
            Undo.RegisterCreatedObjectUndo(zone, "Build Lab-03 Physics Zone");

            // Catch deck everything ends up on.
            Box(zone.transform, "Deck", new Vector3(0f, 0.2f, 0f),
                new Vector3(13f, 0.4f, 10f), Vector3.zero, lab03.Hazard, lab03.Wood);

            // Raised launch platform under the spawner.
            Box(zone.transform, "LaunchPlatform", new Vector3(0f, 3.0f, 4.6f),
                new Vector3(6f, 0.4f, 2.4f), Vector3.zero, lab03.Chrome, lab03.Metal);

            Box(zone.transform, "PlatformLeg_Left", new Vector3(-2.4f, 1.6f, 4.6f),
                new Vector3(0.4f, 3.2f, 0.4f), Vector3.zero, lab03.Chrome, lab03.Metal);

            Box(zone.transform, "PlatformLeg_Right", new Vector3(2.4f, 1.6f, 4.6f),
                new Vector3(0.4f, 3.2f, 0.4f), Vector3.zero, lab03.Chrome, lab03.Metal);

            // Two ramps, same slope, different friction. Their inner rails meet at x = 0 and
            // act as the divider, so an object lands on one side or the other.
            Ramp(zone.transform, "Ramp_Ice_Slides", new Vector3(-1.85f, 1.8f, 1.6f),
                 90f, 20f, 6.5f, 3.5f, lab03.RampWood, lab03.Chrome, lab03.Ice, lab03.Metal);

            Ramp(zone.transform, "Ramp_Rubber_Grips", new Vector3(1.85f, 1.8f, 1.6f),
                 90f, 20f, 6.5f, 3.5f, lab03.RampWood, lab03.Chrome, lab03.Rubber, lab03.Metal);

            // Bounce pad at the bottom of the run.
            Box(zone.transform, "BouncePad", new Vector3(0f, 0.5f, -2.6f),
                new Vector3(3.2f, 0.2f, 3.2f), Vector3.zero, lab03.Emissive, lab03.Bouncy);

            // Kerbs so nothing rolls off into the terrain.
            Box(zone.transform, "Kerb_Left", new Vector3(-6.65f, 0.8f, 0f),
                new Vector3(0.3f, 0.8f, 10f), Vector3.zero, lab03.Chrome, lab03.Metal);

            Box(zone.transform, "Kerb_Right", new Vector3(6.65f, 0.8f, 0f),
                new Vector3(0.3f, 0.8f, 10f), Vector3.zero, lab03.Chrome, lab03.Metal);

            Box(zone.transform, "Kerb_Front", new Vector3(0f, 0.8f, -5.15f),
                new Vector3(13f, 0.8f, 0.3f), Vector3.zero, lab03.Chrome, lab03.Metal);

            // Display shelf, mirroring the Lab-03 arena's prefab row.
            Box(zone.transform, "DisplayShelf", new Vector3(-5.2f, 0.7f, -3.4f),
                new Vector3(2.2f, 0.6f, 2.6f), Vector3.zero, lab03.Gold, lab03.Rubber);

            return zone;
        }

        private static Transform BuildSpawner(GameObject zone, Vector3 origin, Lab03Library lab03)
        {
            var spawnerObject = new GameObject("Lab04_PrefabSpawner");
            spawnerObject.transform.SetParent(zone.transform, false);
            spawnerObject.transform.localPosition = Vector3.zero;

            var spawnPoint = new GameObject("SpawnPoint");
            spawnPoint.transform.SetParent(spawnerObject.transform, false);
            spawnPoint.transform.localPosition = new Vector3(0f, 5.2f, 4.6f);

            if (lab03.UnlitMarker != null)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = "SpawnMarker (no collider)";
                Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.transform.SetParent(spawnPoint.transform, false);
                marker.transform.localScale = Vector3.one * 0.3f;
                marker.GetComponent<Renderer>().sharedMaterial = lab03.UnlitMarker;
            }

            // The Lab-03 PrefabSpawner component, configured for this zone.
            var spawner = spawnerObject.AddComponent<PrefabSpawner>();
            spawner.prefabs = lab03.Prefabs;
            spawner.spawnPoint = spawnPoint.transform;
            spawner.spawnRadius = 2.0f;
            spawner.launchDirection = Vector3.back;   // down the ramps, towards the user
            spawner.launchSpeed = 1.5f;
            spawner.randomSpin = 2.5f;
            spawner.autoSpawn = true;
            spawner.spawnInterval = 0.9f;
            spawner.burstCount = 10;
            spawner.maxAlive = 40;
            spawner.lifetime = 20f;
            spawner.killHeight = origin.y - 10f;      // world Y, comfortably below the terrain

            EditorUtility.SetDirty(spawner);
            return spawnPoint.transform;
        }

        /// <summary>
        /// Objects already in the scene at frame zero, so the zone reads as a physics
        /// demonstration before the spawner has released anything.
        /// </summary>
        private static void PlaceStartingObjects(GameObject zone, Lab03Library lab03)
        {
            var root = new GameObject("StartingObjects");
            root.transform.SetParent(zone.transform, false);

            // Crate stack on the deck.
            if (lab03.Crate != null)
            {
                int[] rows = { 3, 2, 1 };

                for (int row = 0; row < rows.Length; row++)
                {
                    for (int i = 0; i < rows[row]; i++)
                    {
                        float x = 4.2f + (i - (rows[row] - 1) * 0.5f) * 0.85f;
                        Place(lab03.Crate, root.transform,
                              zone.transform.TransformPoint(new Vector3(x, 0.82f + row * 0.82f, -3.2f)),
                              Quaternion.identity, $"Crate_{row}_{i}");
                    }
                }
            }

            // Friction comparison: identical slope, different physics materials.
            Transform iceRamp = zone.transform.Find("Ramp_Ice_Slides");
            Transform rubberRamp = zone.transform.Find("Ramp_Rubber_Grips");

            if (iceRamp != null)
                Place(lab03.IceCube, root.transform,
                      iceRamp.TransformPoint(new Vector3(-2.2f, 0.6f, 0f)),
                      iceRamp.rotation, "FrictionTest_IceCube (slides)");

            if (rubberRamp != null)
                Place(lab03.Crate, root.transform,
                      rubberRamp.TransformPoint(new Vector3(-2.2f, 0.65f, 0f)),
                      rubberRamp.rotation, "FrictionTest_WoodCrate (grips)");

            // Display shelf, one of each notable prefab.
            Place(lab03.Ball, root.transform, ShelfPoint(zone, -0.6f), Quaternion.identity, "Display_Ball");
            Place(lab03.Orb, root.transform, ShelfPoint(zone, 0.2f), Quaternion.identity, "Display_Orb");
            Place(lab03.Capsule, root.transform, ShelfPoint(zone, 1.0f), Quaternion.Euler(90f, 0f, 0f), "Display_Capsule");
        }

        private static Vector3 ShelfPoint(GameObject zone, float zOffset)
        {
            return zone.transform.TransformPoint(new Vector3(-5.2f, 1.4f, -3.4f + zOffset));
        }

        private static void Place(GameObject prefab, Transform parent, Vector3 position,
                                  Quaternion rotation, string objectName)
        {
            if (prefab == null)
                return;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.name = objectName;
        }

        private static void BuildTriggerTarget(GameObject zone)
        {
            Material targetMaterial = Lab04TerrainBuilder.CreateLitMaterial(
                "Lab04_Mat_TriggerTarget", Color.white, 0.6f);

            var pedestal = new GameObject("TriggerTargetPedestal");
            pedestal.transform.SetParent(zone.transform, false);
            pedestal.transform.localPosition = new Vector3(-5.2f, 1.1f, -4.6f);

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Lab04_TriggerTarget";
            cube.transform.SetParent(pedestal.transform, false);
            cube.transform.localScale = Vector3.one * 0.8f;
            cube.GetComponent<MeshRenderer>().sharedMaterial = targetMaterial;

            var changer = cube.AddComponent<TriggerColorChanger>();
            changer.releasedColor = Color.white;
            changer.pressedColor = Color.red;
            changer.triggerAction = FindActionReference("XRI Right Interaction", "Activate Value");

            var scaler = cube.AddComponent<GripScaler>();
            scaler.maxScaleMultiplier = 1.5f;
            scaler.gripAction = FindActionReference("XRI Right Interaction", "Select Value");

            EditorUtility.SetDirty(changer);
            EditorUtility.SetDirty(scaler);

            if (changer.triggerAction == null || scaler.gripAction == null)
            {
                Debug.LogWarning("[Lab 04] Could not locate the XRI Default Input Actions asset, so the " +
                                 "Trigger Action and/or Grip Action slots on 'Lab04_TriggerTarget' are empty. " +
                                 "Import the XRI Starter Assets sample, then assign them by hand.", cube);
            }
        }

        // --- geometry helpers ---------------------------------------------------

        private static GameObject Box(Transform parent, string objectName, Vector3 localPosition,
                                      Vector3 size, Vector3 euler,
                                      Material material, PhysicsMaterial physics)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = objectName;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.transform.localRotation = Quaternion.Euler(euler);
            box.transform.localScale = size;
            box.isStatic = true;

            if (material != null)
                box.GetComponent<MeshRenderer>().sharedMaterial = material;

            box.GetComponent<BoxCollider>().sharedMaterial = physics;
            return box;
        }

        /// <summary>
        /// Sloped surface with side rails, matching the construction Lab03SceneBuilder uses.
        /// Length runs along the ramp's local X; the +X end is the low end.
        /// </summary>
        private static Transform Ramp(Transform parent, string objectName, Vector3 localCentre,
                                      float yaw, float slope, float length, float width,
                                      Material surface, Material railMaterial,
                                      PhysicsMaterial surfacePhysics, PhysicsMaterial railPhysics)
        {
            var root = new GameObject(objectName).transform;
            root.SetParent(parent, false);
            root.localPosition = localCentre;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -slope);
            root.gameObject.isStatic = true;

            const float thickness = 0.4f;
            const float railHeight = 0.8f;

            Box(root, "Surface", Vector3.zero,
                new Vector3(length, thickness, width), Vector3.zero, surface, surfacePhysics);

            float y = thickness * 0.5f + railHeight * 0.5f;
            float z = width * 0.5f + 0.1f;

            Box(root, "Rail_Left", new Vector3(0f, y, z),
                new Vector3(length, railHeight, 0.2f), Vector3.zero, railMaterial, railPhysics);

            Box(root, "Rail_Right", new Vector3(0f, y, -z),
                new Vector3(length, railHeight, 0.2f), Vector3.zero, railMaterial, railPhysics);

            Box(root, "EndCap_Top", new Vector3(-length * 0.5f - 0.1f, y, 0f),
                new Vector3(0.2f, railHeight, width + 0.4f), Vector3.zero, railMaterial, railPhysics);

            return root;
        }

        // --- input actions ------------------------------------------------------

        /// <summary>
        /// Finds a sub-asset InputActionReference inside the XRI Default Input Actions asset,
        /// matching on action map and action name rather than on the reference's own name.
        /// </summary>
        private static InputActionReference FindActionReference(string actionMap, string actionName)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:InputActionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                if (!path.Contains("XRI Default Input Actions"))
                    continue;

                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is InputActionReference reference &&
                        reference.action != null &&
                        reference.action.actionMap != null &&
                        reference.action.actionMap.name == actionMap &&
                        reference.action.name == actionName)
                    {
                        return reference;
                    }
                }
            }

            return null;
        }
    }
}
