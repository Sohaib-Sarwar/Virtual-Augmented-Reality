using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Builds the physical world Lab 05 adds on top of the Lab 04 terrain: the
    /// locomotion testing terrace (walls, ramp, ledge, tall platform), the vista tower
    /// that can only be reached by teleporting, and the scattered trees and boulders
    /// that tie the new geometry into the existing landscape.
    ///
    /// Design note on the terrace: the handout suggests dropping a 30 x 30 Plane onto
    /// a flat patch of terrain. That is fragile here, because Lab 04's terrain is only
    /// guaranteed flat within about 28 m of the origin and a 30 x 30 square reaches
    /// past that. Instead the terrace is a shallow raised deck on its own foundation,
    /// which is both robust to whatever the terrain does underneath and reads as a
    /// deliberate piece of architecture. The deck's 0.75 m lip doubles as the first
    /// place the user can walk off an edge and feel gravity.
    ///
    /// All dimensions the handout specifies are preserved exactly: ledge top 1 m above
    /// the floor, platform top 2.5 m above it, ramp climbing from floor level to the
    /// ledge, and a 30 x 30 m floor.
    /// </summary>
    public static class Lab05WorldBuilder
    {
        public const string TerraceRootName = "Lab05_LocomotionTerrace";
        public const string TowerRootName = "Lab05_VistaTower";
        public const string ScatterRootName = "Lab05_Scatter";
        public const string FloorName = "Floor";

        /// <summary>Terrace centre in world XZ. Clear of Lab 04's physics zone (z >= 3.8).</summary>
        public static readonly Vector2 TerraceCentre = new Vector2(-17f, -14f);

        public const float FloorSize = 30f;
        public const float DeckLip = 0.75f;      // how far the deck stands proud of the terrain
        public const float FoundationDepth = 5f; // buried, so the terrain never shows through

        /// <summary>Where the rig should start: on the floor, facing the test stations.</summary>
        public static Vector3 StartPosition { get; private set; }

        /// <summary>Points of interest the anchors and showcase cameras hang off.</summary>
        public sealed class Landmarks
        {
            public Transform Floor;
            public Transform Ledge;
            public Transform Platform;
            public Transform PlatformTop;
            public Transform WallAlcove;
            public Transform TowerDeck;
            public float FloorY;
            public Vector3 Centre;
        }

        // ---------------------------------------------------------------- build

        public static Landmarks BuildTerrace(Transform parent)
        {
            // Rebuild from scratch each run so the builder is idempotent.
            ReplaceRoot(TerraceRootName, parent, out GameObject root);

            float groundY = SampleGround(TerraceCentre.x, TerraceCentre.y);
            float floorY = groundY + DeckLip;
            var centre = new Vector3(TerraceCentre.x, floorY, TerraceCentre.y);
            root.transform.position = centre;

            var marks = new Landmarks { Centre = centre, FloorY = floorY };

            // --- foundation ---------------------------------------------------
            // Sunk an extra 10 cm. Its top face would otherwise land at local y = 0,
            // exactly coplanar with the Floor, and the two surfaces z-fight across the
            // entire deck -- which reads as the floor being dark asphalt rather than
            // the limestone it actually is.
            const float foundationClearance = 0.1f;
            var foundation = Box(root.transform, "Foundation",
                new Vector3(0f, -FoundationDepth * 0.5f - foundationClearance, 0f),
                new Vector3(FloorSize + 0.9f, FoundationDepth, FloorSize + 0.9f),
                Lab05Assets.Concrete, chamfer: 0.06f);
            // Buried: no collider needed, and skipping it keeps the physics scene light.
            Object.DestroyImmediate(foundation.GetComponent<Collider>());

            // A thin, slightly proud band around the deck edge reads as a kerb and
            // catches the sun, which makes the terrace edge legible before you step off.
            // Top sits 2 cm below the floor for the same reason as the foundation.
            Box(root.transform, "EdgeBand",
                new Vector3(0f, -0.11f, 0f),
                new Vector3(FloorSize + 0.5f, 0.18f, FloorSize + 0.5f),
                Lab05Assets.Brass, chamfer: 0.03f);

            // --- the floor itself ---------------------------------------------
            // Named exactly "Floor" because the handout refers to it by that name.
            var floor = new GameObject(FloorName);
            floor.transform.SetParent(root.transform, false);
            floor.transform.localPosition = Vector3.zero;

            Mesh floorMesh = Lab05Meshes.Save(
                Lab05Meshes.Ground(FloorSize, 30), "Lab05_FloorMesh");
            floor.AddComponent<MeshFilter>().sharedMesh = floorMesh;

            var floorRenderer = floor.AddComponent<MeshRenderer>();
            floorRenderer.sharedMaterial = Lab05Assets.Material(Lab05Assets.StoneFloor);
            floorRenderer.receiveShadows = true;

            // A thin box rather than a mesh collider: it is what the character
            // controller walks on and the teleport ray lands on, and a box is both
            // cheaper and far more numerically stable than a 1800-triangle plane.
            var floorCollider = floor.AddComponent<BoxCollider>();
            floorCollider.size = new Vector3(FloorSize, 0.2f, FloorSize);
            floorCollider.center = new Vector3(0f, -0.1f, 0f);

            marks.Floor = floor.transform;

            // --- station 01: walls you cannot walk through ---------------------
            var walls = new GameObject("Station_01_Walls");
            walls.transform.SetParent(root.transform, false);
            walls.transform.localPosition = Vector3.zero;

            Box(walls.transform, "Wall_Left", new Vector3(-5.5f, 1.6f, 2.5f),
                new Vector3(0.5f, 3.2f, 7f), Lab05Assets.Concrete);
            Box(walls.transform, "Wall_Right", new Vector3(5.5f, 1.6f, 2.5f),
                new Vector3(0.5f, 3.2f, 7f), Lab05Assets.Concrete);
            Box(walls.transform, "Wall_Back", new Vector3(0f, 1.6f, 6.25f),
                new Vector3(11.5f, 3.2f, 0.5f), Lab05Assets.Concrete);

            // Hazard stripe along the base of each wall: the reserved "blocked" colour.
            Box(walls.transform, "Wall_Left_Stripe", new Vector3(-5.22f, 0.22f, 2.5f),
                new Vector3(0.06f, 0.44f, 7f), Lab05Assets.PaintBlocked, chamfer: 0.01f);
            Box(walls.transform, "Wall_Right_Stripe", new Vector3(5.22f, 0.22f, 2.5f),
                new Vector3(0.06f, 0.44f, 7f), Lab05Assets.PaintBlocked, chamfer: 0.01f);

            var alcove = new GameObject("AlcoveCentre");
            alcove.transform.SetParent(walls.transform, false);
            alcove.transform.localPosition = new Vector3(0f, 0f, 3.2f);
            marks.WallAlcove = alcove.transform;

            // --- station 02: ramp up to a ledge --------------------------------
            var ledgeStation = new GameObject("Station_02_RampAndLedge");
            ledgeStation.transform.SetParent(root.transform, false);
            ledgeStation.transform.localPosition = Vector3.zero;

            // Ledge: top sits exactly 1 m above the floor, as specified.
            var ledge = Box(ledgeStation.transform, "Ledge",
                new Vector3(-10.5f, 0.5f, -3f), new Vector3(4f, 1f, 4f), Lab05Assets.Concrete);
            marks.Ledge = ledge.transform;

            // Ramp: 4.5 m run for a 1 m rise = 12.5 degrees, well inside the
            // character controller's 45-degree slope limit.
            const float run = 4.5f;
            const float rise = 1f;
            float rampAngle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float rampLength = Mathf.Sqrt(run * run + rise * rise);

            var ramp = Box(ledgeStation.transform, "Ramp",
                new Vector3(-10.5f, rise * 0.5f, -3f - 2f - run * 0.5f),
                new Vector3(3.2f, 0.3f, rampLength), Lab05Assets.Timber);
            // Negative X rotation lifts the +Z end, which is the end against the ledge.
            ramp.transform.localRotation = Quaternion.Euler(-rampAngle, 0f, 0f);

            Box(ledgeStation.transform, "Ledge_EdgeMarker",
                new Vector3(-10.5f, 1.01f, -1.05f), new Vector3(4f, 0.04f, 0.18f),
                Lab05Assets.PaintCaution, chamfer: 0.01f);

            // --- station 03: platform only teleportation can reach -------------
            var platformStation = new GameObject("Station_03_TallPlatform");
            platformStation.transform.SetParent(root.transform, false);
            platformStation.transform.localPosition = Vector3.zero;

            // Top exactly 2.5 m above the floor: too high to walk or jump onto.
            var platform = Box(platformStation.transform, "Platform",
                new Vector3(10.5f, 1.25f, -3f), new Vector3(4f, 2.5f, 4f), Lab05Assets.Concrete);
            marks.Platform = platform.transform;

            Box(platformStation.transform, "Platform_Band",
                new Vector3(10.5f, 2.42f, -3f), new Vector3(4.16f, 0.1f, 4.16f),
                Lab05Assets.PaintTeal, chamfer: 0.02f);

            var platformTop = new GameObject("PlatformTop");
            platformTop.transform.SetParent(platformStation.transform, false);
            platformTop.transform.localPosition = new Vector3(10.5f, 2.5f, -3f);
            marks.PlatformTop = platformTop.transform;

            // --- framing: columns along the back, for scale and shadow ---------
            GameObject columnPrefab = Lab05Assets.Prefab(Lab05Assets.PrefabColumn);
            if (columnPrefab != null)
            {
                var colonnade = new GameObject("Colonnade");
                colonnade.transform.SetParent(root.transform, false);
                colonnade.transform.localPosition = Vector3.zero;

                for (int i = 0; i < 6; i++)
                {
                    float x = -12.5f + i * 5f;
                    var column = (GameObject)PrefabUtility.InstantiatePrefab(columnPrefab, colonnade.transform);
                    column.name = $"Column_{i + 1:00}";
                    column.transform.localPosition = new Vector3(x, 0f, 13.6f);
                }
            }

            // --- start pad ------------------------------------------------------
            Box(root.transform, "StartPad", new Vector3(0f, 0.015f, -11.5f),
                new Vector3(2.6f, 0.03f, 2.6f), Lab05Assets.PaintTeal, chamfer: 0.01f);

            StartPosition = centre + new Vector3(0f, 0f, -11.5f);

            // --- Section 1e: Lab 03 prefabs as extra obstacles ------------------
            BuildLab03Obstacles(root.transform);

            return marks;
        }

        /// <summary>
        /// Section 1e: "Place two or three of your Lab 03 prefabs around the area as
        /// extra obstacles."
        ///
        /// These are the physics props from Lab 03, so they carry Rigidbodies and
        /// colliders. They are dropped a few centimetres above the deck and left to
        /// settle on the first physics step, which also demonstrates that the Lab 03
        /// physics materials still behave correctly inside the Lab 05 scene.
        /// </summary>
        private static void BuildLab03Obstacles(Transform parent)
        {
            var obstacles = new GameObject("Station_04_Lab03_Obstacles");
            obstacles.transform.SetParent(parent, false);
            obstacles.transform.localPosition = Vector3.zero;

            // (prefab name, local position on the deck, yaw)
            var placements = new (string prefab, Vector3 position, float yaw)[]
            {
                ("P_WoodCrate",   new Vector3(-3.4f, 0.55f, -6.5f), 24f),
                ("P_IceCube",     new Vector3( 3.1f, 0.45f, -7.2f), -15f),
                ("P_HeavyCapsule",new Vector3( 2.2f, 0.70f, -4.0f), 0f),
                ("P_GlowOrb",     new Vector3(-2.6f, 0.60f, -3.4f), 0f),
                ("P_BouncyBall",  new Vector3( 6.4f, 0.60f, -8.4f), 0f)
            };

            int placed = 0;
            foreach (var (prefabName, position, yaw) in placements)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/Lab03/Prefabs/{prefabName}.prefab");

                if (prefab == null)
                {
                    Debug.LogWarning($"[Lab 05] Lab 03 prefab '{prefabName}' not found; skipping.");
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, obstacles.transform);
                instance.name = $"Lab03_{prefabName}";
                instance.transform.localPosition = position;
                instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                placed++;
            }

            Debug.Log($"[Lab 05] Placed {placed} Lab 03 prefab(s) around the test area (Section 1e).");
        }

        /// <summary>
        /// An elevated viewing deck out on the terrain with no ramp, no stair and
        /// nothing within jumping distance. It satisfies the lab task's requirement for
        /// a structure reachable only by teleporting, and gives the demo video a
        /// genuinely dramatic destination.
        /// </summary>
        public static Transform BuildVistaTower(Transform parent, Landmarks marks)
        {
            ReplaceRoot(TowerRootName, parent, out GameObject root);

            const float towerX = 24f;
            const float towerZ = -34f;
            const float deckHeight = 11.5f;

            float groundY = SampleGround(towerX, towerZ);
            root.transform.position = new Vector3(towerX, groundY, towerZ);

            // Four legs, battered slightly inward so the tower does not read as a
            // rectangular box on stilts.
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sz = (i & 2) == 0 ? -1f : 1f;

                var leg = Box(root.transform, $"Leg_{i + 1}",
                    new Vector3(sx * 2.1f, deckHeight * 0.5f, sz * 2.1f),
                    new Vector3(0.5f, deckHeight, 0.5f), Lab05Assets.ConcreteDark);
                leg.transform.localRotation = Quaternion.Euler(sz * 1.4f, 0f, -sx * 1.4f);
            }

            // Cross bracing -- cheap geometry, big readability win at distance.
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -2.1f : 2.1f;
                var brace = Box(root.transform, $"Brace_{i + 1}",
                    new Vector3(0f, deckHeight * 0.52f, z),
                    new Vector3(6.2f, 0.22f, 0.22f), Lab05Assets.BrushedSteel, chamfer: 0.02f);
                brace.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            }

            var deck = Box(root.transform, "Deck",
                new Vector3(0f, deckHeight, 0f), new Vector3(5.6f, 0.45f, 5.6f), Lab05Assets.Concrete);

            // Railing: four low walls, so the user cannot immediately walk off a
            // 12 m drop the instant they arrive.
            float railY = deckHeight + 0.75f;
            Box(root.transform, "Rail_N", new Vector3(0f, railY, 2.68f), new Vector3(5.6f, 1.05f, 0.14f), Lab05Assets.BrushedSteel, chamfer: 0.02f);
            Box(root.transform, "Rail_S", new Vector3(0f, railY, -2.68f), new Vector3(5.6f, 1.05f, 0.14f), Lab05Assets.BrushedSteel, chamfer: 0.02f);
            Box(root.transform, "Rail_E", new Vector3(2.68f, railY, 0f), new Vector3(0.14f, 1.05f, 5.6f), Lab05Assets.BrushedSteel, chamfer: 0.02f);

            // West side deliberately left open: that gap is the "walk off a high ledge
            // and watch gravity work" moment, with the terrain far below.
            Box(root.transform, "Rail_W_Marker", new Vector3(-2.68f, deckHeight + 0.26f, 0f),
                new Vector3(0.16f, 0.08f, 5.6f), Lab05Assets.PaintCaution, chamfer: 0.01f);

            var deckTop = new GameObject("DeckTop");
            deckTop.transform.SetParent(root.transform, false);
            deckTop.transform.localPosition = new Vector3(0f, deckHeight + 0.225f, 0f);
            marks.TowerDeck = deckTop.transform;

            return deckTop.transform;
        }

        /// <summary>
        /// Trees and boulders placed around the terrace and tower. Deterministic, and
        /// kept clear of the terrace footprint and the Lab 04 physics zone so nothing
        /// ends up intersecting geometry the user walks on.
        /// </summary>
        public static void BuildScatter(Transform parent)
        {
            ReplaceRoot(ScatterRootName, parent, out GameObject root);

            GameObject[] trees =
            {
                Lab05Assets.Prefab(Lab05Assets.PrefabConiferA),
                Lab05Assets.Prefab(Lab05Assets.PrefabConiferB),
                Lab05Assets.Prefab(Lab05Assets.PrefabBroadleafA),
                Lab05Assets.Prefab(Lab05Assets.PrefabBroadleafB)
            };
            GameObject[] rocks =
            {
                Lab05Assets.Prefab(Lab05Assets.PrefabRockA),
                Lab05Assets.Prefab(Lab05Assets.PrefabRockB),
                Lab05Assets.Prefab(Lab05Assets.PrefabRockC)
            };

            var random = new System.Random(Lab05Design.Seed);
            var placed = new List<Vector2>();

            bool Blocked(Vector2 p)
            {
                // Terrace footprint, with a margin.
                if (Mathf.Abs(p.x - TerraceCentre.x) < FloorSize * 0.5f + 3f &&
                    Mathf.Abs(p.y - TerraceCentre.y) < FloorSize * 0.5f + 3f)
                    return true;

                // Lab 04 physics zone.
                if (Mathf.Abs(p.x) < 10f && p.y > 0f && p.y < 18f)
                    return true;

                // Vista tower base.
                if ((p - new Vector2(24f, -34f)).magnitude < 9f)
                    return true;

                // Keep the sight line from the terrace to the tower clear.
                foreach (Vector2 other in placed)
                {
                    if ((p - other).magnitude < 6f)
                        return true;
                }

                return false;
            }

            int placedTrees = 0;
            for (int attempt = 0; attempt < 600 && placedTrees < 54; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 34f + (float)random.NextDouble() * 62f;
                var p = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

                if (Mathf.Abs(p.x) > 110f || Mathf.Abs(p.y) > 110f || Blocked(p))
                    continue;

                GameObject prefab = trees[random.Next(trees.Length)];
                if (prefab == null)
                    continue;

                var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                tree.transform.position = new Vector3(p.x, SampleGround(p.x, p.y) - 0.1f, p.y);
                tree.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);

                float scale = 0.82f + (float)random.NextDouble() * 0.5f;
                tree.transform.localScale = new Vector3(scale, scale, scale);

                placed.Add(p);
                placedTrees++;
            }

            int placedRocks = 0;
            for (int attempt = 0; attempt < 300 && placedRocks < 22; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 26f + (float)random.NextDouble() * 54f;
                var p = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

                if (Mathf.Abs(p.x) > 105f || Mathf.Abs(p.y) > 105f || Blocked(p))
                    continue;

                GameObject prefab = rocks[random.Next(rocks.Length)];
                if (prefab == null)
                    continue;

                var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                rock.transform.position = new Vector3(p.x, SampleGround(p.x, p.y) - 0.15f, p.y);
                rock.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);

                placed.Add(p);
                placedRocks++;
            }

            Debug.Log($"[Lab 05] Scatter: {placedTrees} trees, {placedRocks} boulders.");
        }

        // -------------------------------------------------------------- helpers

        private static Terrain cachedTerrain;

        /// <summary>Drops the cached terrain. Call once at the start of a build.</summary>
        public static void ResetTerrainCache() => cachedTerrain = null;

        /// <summary>
        /// The terrain to measure against.
        ///
        /// Deliberately not <see cref="Terrain.activeTerrain"/>: the Lab 04 scene
        /// carries two GameObjects called Lab04_Terrain, and one of them has no
        /// TerrainData at all (a leftover from the Lab 04 builder having been run
        /// twice). activeTerrain returns that empty one, whose SampleHeight logs
        /// "Terrain has no valid TerrainData!" and returns 0 — which would drop the
        /// whole terrace and every tree to sea level, several metres under the real
        /// ground. So: pick the first terrain that actually has data.
        /// </summary>
        public static Terrain ResolveTerrain()
        {
            if (cachedTerrain != null && cachedTerrain.terrainData != null)
                return cachedTerrain;

            if (Terrain.activeTerrain != null && Terrain.activeTerrain.terrainData != null)
                return cachedTerrain = Terrain.activeTerrain;

            foreach (Terrain candidate in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                if (candidate.terrainData != null)
                    return cachedTerrain = candidate;
            }

            return null;
        }

        /// <summary>
        /// Deletes any Terrain GameObject that has no TerrainData. These render
        /// nothing, collide with nothing and only exist to confuse terrain lookups.
        /// Returns how many were removed.
        /// </summary>
        public static int RemoveEmptyTerrains()
        {
            var doomed = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)
                .Where(t => t.terrainData == null)
                .Select(t => t.gameObject)
                .Distinct()
                .ToList();

            foreach (GameObject go in doomed)
            {
                Debug.Log($"[Lab 05] Removing '{go.name}' — a Terrain with no TerrainData.");
                Object.DestroyImmediate(go);
            }

            ResetTerrainCache();
            return doomed.Count;
        }

        /// <summary>World-space height of the Lab 04 terrain at an XZ position.</summary>
        public static float SampleGround(float x, float z)
        {
            Terrain terrain = ResolveTerrain();
            if (terrain == null)
                return 0f;

            var world = new Vector3(x, 0f, z);
            return terrain.SampleHeight(world) + terrain.transform.position.y;
        }

        /// <summary>
        /// Creates a chamfered box with a matching collider. The collider is a plain
        /// BoxCollider sized to the nominal box, not the chamfered mesh: the 2 cm
        /// difference is invisible and a box is far cheaper than a mesh collider.
        /// </summary>
        public static GameObject Box(Transform parent, string name, Vector3 localPosition,
                                     Vector3 size, string materialName, float chamfer = 0.025f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            Mesh mesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(size, chamfer, name),
                $"Lab05_Box_{name}_{size.x:0.##}x{size.y:0.##}x{size.z:0.##}");

            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Lab05Assets.Material(materialName);

            var collider = go.AddComponent<BoxCollider>();
            collider.size = size;

            return go;
        }

        private static void ReplaceRoot(string name, Transform parent, out GameObject root)
        {
            Transform existing = parent != null
                ? parent.Find(name)
                : FindSceneRoot(name);

            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            root = new GameObject(name);
            if (parent != null)
                root.transform.SetParent(parent, false);
        }

        private static Transform FindSceneRoot(string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == name)
                    return go.transform;
            }
            return null;
        }
    }
}
