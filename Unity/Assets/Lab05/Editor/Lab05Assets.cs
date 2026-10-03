using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Builds the Lab 05 asset library: every material and every model prefab the
    /// scene uses, written to disk as real assets under Assets/Lab05/Generated.
    ///
    /// Run it once with Tools > Lab 05 > 1. Build Art Library. It is idempotent --
    /// re-running overwrites the same asset paths and keeps their GUIDs, so a scene
    /// already referencing these materials does not lose its references.
    ///
    /// Nothing here touches a scene. Scene assembly lives in Lab05LocomotionBuilder.
    /// </summary>
    public static class Lab05Assets
    {
        // Material names, referenced by the scene builder.
        public const string StoneFloor = "M_Lab05_StoneFloor";
        public const string Concrete = "M_Lab05_Concrete";
        public const string ConcreteDark = "M_Lab05_ConcreteDark";
        public const string Timber = "M_Lab05_Timber";
        public const string BrushedSteel = "M_Lab05_BrushedSteel";
        public const string Brass = "M_Lab05_Brass";
        public const string RockMaterial = "M_Lab05_Rock";
        public const string BarkConifer = "M_Lab05_BarkConifer";
        public const string BarkBroadleaf = "M_Lab05_BarkBroadleaf";
        public const string FoliageConifer = "M_Lab05_FoliageConifer";
        public const string FoliageBroadleaf = "M_Lab05_FoliageBroadleaf";
        public const string PaintTeal = "M_Lab05_PaintTeal";
        public const string PaintCaution = "M_Lab05_PaintCaution";
        public const string PaintBlocked = "M_Lab05_PaintBlocked";
        public const string GlowTeleport = "M_Lab05_Glow_Teleport";
        public const string GlowCaution = "M_Lab05_Glow_Caution";
        public const string ShaftGlow = "M_Lab05_Shaft";

        // Prefab names.
        public const string PrefabConiferA = "P_Lab05_Conifer_A";
        public const string PrefabConiferB = "P_Lab05_Conifer_B";
        public const string PrefabBroadleafA = "P_Lab05_Broadleaf_A";
        public const string PrefabBroadleafB = "P_Lab05_Broadleaf_B";
        public const string PrefabRockA = "P_Lab05_Rock_A";
        public const string PrefabRockB = "P_Lab05_Rock_B";
        public const string PrefabRockC = "P_Lab05_Rock_C";
        public const string PrefabAnchorPad = "P_Lab05_AnchorPad";
        public const string PrefabColumn = "P_Lab05_Column";

        [MenuItem("Tools/Lab 05/1. Build Art Library", false, 10)]
        public static void BuildAll()
        {
            try
            {
                Lab05Design.EnsureFolders();
                AssetDatabase.StartAssetEditing();
                BuildMaterials();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            // Prefab creation needs the materials importable, so it runs after the
            // asset-editing batch has been flushed.
            try
            {
                BuildPrefabs();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log("[Lab 05] Art library built: materials + model prefabs under " +
                      Lab05Design.GeneratedRoot);
        }

        // ------------------------------------------------------------ materials

        private static void BuildMaterials()
        {
            int step = 0;
            const int total = 17;

            void Progress(string label)
            {
                EditorUtility.DisplayProgressBar("Lab 05 — art library",
                    $"Generating {label}…", step++ / (float)total);
            }

            int hero = Lab05Design.ResolutionHero;
            int std = Lab05Design.ResolutionStandard;

            Progress(StoneFloor);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Ashlar(hero, Lab05Design.HexRaw("AFA89B"), Lab05Design.HexRaw("837C70"),
                                     coursesPerTile: 5, mortar: 0.016f, worldScale: 6f),
                StoneFloor, tiling: 1f / 6f);

            Progress(Concrete);
            Lab05Textures.BuildMaterial(
                Lab05Textures.BoardFormedConcrete(hero, Lab05Design.HexRaw("8E9398"), worldScale: 4f),
                Concrete, tiling: 1f / 4f);

            Progress(ConcreteDark);
            Lab05Textures.BuildMaterial(
                Lab05Textures.BoardFormedConcrete(std, Lab05Design.HexRaw("3D4247"), worldScale: 4f),
                ConcreteDark, tiling: 1f / 4f);

            Progress(Timber);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Timber(std, Lab05Design.HexRaw("8A6A41"), Lab05Design.HexRaw("4A3826"),
                                     planks: 5, worldScale: 2.4f),
                Timber, tiling: 1f / 2.4f);

            Progress(BrushedSteel);
            Lab05Textures.BuildMaterial(
                Lab05Textures.BrushedMetal(std, Lab05Design.HexRaw("9BA1A7"), 0.76f, worldScale: 1.4f),
                BrushedSteel, tiling: 1f / 1.4f);

            Progress(Brass);
            Lab05Textures.BuildMaterial(
                Lab05Textures.BrushedMetal(std, Lab05Design.HexRaw("C8923A"), 0.70f, worldScale: 1.2f),
                Brass, tiling: 1f / 1.2f);

            Progress(RockMaterial);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Rock(std, Lab05Design.HexRaw("6E6B66"), Lab05Design.HexRaw("3A3936"), worldScale: 2.5f),
                RockMaterial, tiling: 1f / 2.5f);

            Progress(BarkConifer);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Bark(std, Lab05Design.HexRaw("6B5742"), Lab05Design.HexRaw("332A20"), worldScale: 1.1f),
                BarkConifer, tiling: 1f / 1.1f);

            Progress(BarkBroadleaf);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Bark(std, Lab05Design.HexRaw("8A8070"), Lab05Design.HexRaw("4A4338"), worldScale: 1.3f),
                BarkBroadleaf, tiling: 1f / 1.3f);

            Progress(FoliageConifer);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Coated(std, Lab05Design.HexRaw("31503F"), 0f, 0.14f, worldScale: 1f),
                FoliageConifer, tiling: 1f);

            Progress(FoliageBroadleaf);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Coated(std, Lab05Design.HexRaw("4E6B4A"), 0f, 0.16f, worldScale: 1f),
                FoliageBroadleaf, tiling: 1f);

            Progress(PaintTeal);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Coated(Lab05Design.ResolutionUtility, Lab05Design.HexRaw("1E5F74"), 0.1f, 0.52f),
                PaintTeal, tiling: 1f);

            Progress(PaintCaution);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Coated(Lab05Design.ResolutionUtility, Lab05Design.HexRaw("E08A2E"), 0.05f, 0.44f),
                PaintCaution, tiling: 1f);

            Progress(PaintBlocked);
            Lab05Textures.BuildMaterial(
                Lab05Textures.Coated(Lab05Design.ResolutionUtility, Lab05Design.HexRaw("B4453C"), 0.05f, 0.40f),
                PaintBlocked, tiling: 1f);

            Progress(GlowTeleport);
            Lab05Textures.BuildEmissive(GlowTeleport, Lab05Design.SignalTeleport, 3.0f);

            Progress(GlowCaution);
            Lab05Textures.BuildEmissive(GlowCaution, Lab05Design.SignalCaution, 2.4f);

            Progress(ShaftGlow);
            Lab05Textures.BuildGlow(ShaftGlow,
                new Color(Lab05Design.SignalTeleport.r, Lab05Design.SignalTeleport.g,
                          Lab05Design.SignalTeleport.b, 0.16f), 1.5f);
        }

        /// <summary>Loads a generated material by name. Logs once if it is missing.</summary>
        public static Material Material(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(
                $"{Lab05Design.MaterialsFolder}/{name}.mat");

            if (material == null)
                Debug.LogWarning($"[Lab 05] Material '{name}' not found. Run Tools > Lab 05 > 1. Build Art Library first.");

            return material;
        }

        public static GameObject Prefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{Lab05Design.PrefabsFolder}/{name}.prefab");
        }

        // -------------------------------------------------------------- prefabs

        private static void BuildPrefabs()
        {
            EditorUtility.DisplayProgressBar("Lab 05 — art library", "Building model prefabs…", 0.6f);

            BuildConifer(PrefabConiferA, height: 7.5f, canopy: 2.3f, seed: 11);
            BuildConifer(PrefabConiferB, height: 5.4f, canopy: 1.8f, seed: 29);
            BuildBroadleaf(PrefabBroadleafA, height: 6.2f, canopy: 2.8f, seed: 47);
            BuildBroadleaf(PrefabBroadleafB, height: 4.6f, canopy: 2.2f, seed: 61);

            BuildRock(PrefabRockA, radius: 1.5f, seed: 73);
            BuildRock(PrefabRockB, radius: 0.95f, seed: 89);
            BuildRock(PrefabRockC, radius: 0.6f, seed: 101);

            BuildColumn();
            BuildAnchorPad();
        }

        private static void BuildConifer(string name, float height, float canopy, int seed)
        {
            var root = new GameObject(name);

            float trunkHeight = height * 0.96f;
            var trunk = MeshObject("Trunk",
                Lab05Meshes.Save(Lab05Meshes.Trunk(trunkHeight, height * 0.052f, height * 0.016f, seed), name + "_Trunk"),
                Material(BarkConifer), root.transform);
            trunk.transform.localPosition = Vector3.zero;

            var foliage = MeshObject("Foliage",
                Lab05Meshes.Save(Lab05Meshes.ConiferFoliage(height, canopy), name + "_Foliage"),
                Material(FoliageConifer), root.transform);
            foliage.transform.localPosition = Vector3.zero;

            // One capsule for the whole tree: cheap, and it is all the character
            // controller needs to be stopped by a trunk.
            var collider = root.AddComponent<CapsuleCollider>();
            collider.height = height;
            collider.radius = Mathf.Max(0.18f, height * 0.055f);
            collider.center = new Vector3(0f, height * 0.5f, 0f);

            SavePrefab(root, name);
        }

        private static void BuildBroadleaf(string name, float height, float canopy, int seed)
        {
            var root = new GameObject(name);

            float trunkHeight = height * 0.62f;
            var trunk = MeshObject("Trunk",
                Lab05Meshes.Save(Lab05Meshes.Trunk(trunkHeight, height * 0.058f, height * 0.030f, seed), name + "_Trunk"),
                Material(BarkBroadleaf), root.transform);
            trunk.transform.localPosition = Vector3.zero;

            var foliage = MeshObject("Canopy",
                Lab05Meshes.Save(Lab05Meshes.BroadleafFoliage(canopy, seed), name + "_Canopy"),
                Material(FoliageBroadleaf), root.transform);
            foliage.transform.localPosition = new Vector3(0f, trunkHeight + canopy * 0.42f, 0f);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.height = height;
            collider.radius = Mathf.Max(0.20f, height * 0.060f);
            collider.center = new Vector3(0f, height * 0.5f, 0f);

            SavePrefab(root, name);
        }

        private static void BuildRock(string name, float radius, int seed)
        {
            var root = new GameObject(name);
            Mesh mesh = Lab05Meshes.Save(Lab05Meshes.Rock(radius, seed), name + "_Mesh");

            var body = MeshObject("Body", mesh, Material(RockMaterial), root.transform);
            body.transform.localPosition = Vector3.zero;

            // Convex mesh collider: accurate enough to stand on, cheap enough to be
            // safe for a handful of boulders.
            var collider = root.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;

            SavePrefab(root, name);
        }

        private static void BuildColumn()
        {
            var root = new GameObject(PrefabColumn);
            const float height = 3.2f;

            var shaft = MeshObject("Shaft",
                Lab05Meshes.Save(Lab05Meshes.Cylinder(0.21f, 0.18f, height, 24), PrefabColumn + "_Shaft"),
                Material(Concrete), root.transform);
            shaft.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);

            var basePlate = MeshObject("Base",
                Lab05Meshes.Save(Lab05Meshes.ChamferedBox(new Vector3(0.62f, 0.16f, 0.62f), 0.02f), PrefabColumn + "_Base"),
                Material(ConcreteDark), root.transform);
            basePlate.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            var cap = MeshObject("Cap",
                Lab05Meshes.Save(Lab05Meshes.ChamferedBox(new Vector3(0.54f, 0.12f, 0.54f), 0.02f), PrefabColumn + "_Cap"),
                Material(Brass), root.transform);
            cap.transform.localPosition = new Vector3(0f, height + 0.06f, 0f);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.height = height + 0.2f;
            collider.radius = 0.24f;
            collider.center = new Vector3(0f, (height + 0.2f) * 0.5f, 0f);

            SavePrefab(root, PrefabColumn);
        }

        /// <summary>
        /// The visual half of a teleport anchor: a chamfered pad, a pulsing ring and a
        /// soft light shaft, driven by <see cref="AnchorBeacon"/>.
        ///
        /// It deliberately does NOT carry a TeleportationAnchor component. The scene
        /// builder adds that, because the anchor needs its teleportation provider wired
        /// to the one in the scene, and a prefab cannot hold a scene reference.
        /// </summary>
        private static void BuildAnchorPad()
        {
            var root = new GameObject(PrefabAnchorPad);

            var pad = MeshObject("Pad",
                Lab05Meshes.Save(Lab05Meshes.Cylinder(0.72f, 0.68f, 0.09f, 40), PrefabAnchorPad + "_Pad"),
                Material(BrushedSteel), root.transform);
            pad.transform.localPosition = new Vector3(0f, 0.045f, 0f);

            // The collider the teleport ray actually hits. Not a trigger: the teleport
            // raycast ignores trigger colliders.
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.44f, 0.09f, 1.44f);
            collider.center = new Vector3(0f, 0.045f, 0f);
            collider.isTrigger = false;

            var inlay = MeshObject("Inlay",
                Lab05Meshes.Save(Lab05Meshes.Ring(0.36f, 0.56f, 56), PrefabAnchorPad + "_Inlay"),
                Material(GlowTeleport), root.transform);
            inlay.transform.localPosition = new Vector3(0f, 0.095f, 0f);

            var ring = MeshObject("PulseRing",
                Lab05Meshes.Save(Lab05Meshes.Ring(0.74f, 0.84f, 64), PrefabAnchorPad + "_Ring"),
                Material(GlowTeleport), root.transform);
            ring.transform.localPosition = new Vector3(0f, 0.055f, 0f);

            var shaft = MeshObject("Shaft",
                Lab05Meshes.Save(Lab05Meshes.Cylinder(0.50f, 0.26f, 5.0f, 20, caps: false), PrefabAnchorPad + "_Shaft"),
                Material(ShaftGlow), root.transform);
            shaft.transform.localPosition = new Vector3(0f, 2.55f, 0f);

            // The shaft is a decorative volume; it must never block the teleport ray.
            foreach (Transform child in root.transform)
            {
                var existing = child.GetComponent<Collider>();
                if (existing != null)
                    Object.DestroyImmediate(existing);
            }

            var beacon = root.AddComponent<AnchorBeacon>();
            beacon.Configure(
                ring.transform,
                shaft.transform,
                new[] { inlay.GetComponent<Renderer>(), ring.GetComponent<Renderer>() },
                Lab05Design.SignalTeleport);

            SavePrefab(root, PrefabAnchorPad);
        }

        // --------------------------------------------------------------- helpers

        private static GameObject MeshObject(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            return go;
        }

        private static void SavePrefab(GameObject root, string name)
        {
            string path = $"{Lab05Design.PrefabsFolder}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
