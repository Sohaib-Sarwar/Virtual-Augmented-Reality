using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lab04.EditorTools
{
    /// <summary>
    /// Generates the Lab-02 half of the Lab-04 scene from nothing: ground textures, terrain
    /// layers, a heightmap, tree prefabs, grass detail and a procedural skybox.
    ///
    /// Everything is written as real assets under Assets/Lab04/Generated, so the result is
    /// an ordinary Unity terrain you can keep sculpting and painting by hand afterwards.
    /// </summary>
    public static class Lab04TerrainBuilder
    {
        // --- shape of the world -------------------------------------------------

        private const float TerrainSize = 250f;      // metres along X and Z
        private const float TerrainHeight = 45f;     // metres from lowest to highest point
        private const int HeightmapResolution = 257; // must be 2^n + 1
        private const int AlphamapResolution = 256;
        private const int DetailResolution = 256;

        // A flat plateau is carved around the world origin so the VR rig has level ground
        // to stand on and the physics zone has somewhere stable to sit.
        private const float PlateauRadius = 28f;
        private const float PlateauBlend = 16f;
        private const float PlateauHeight01 = 0.16f;

        private const int TreeCount = 260;
        private const bool AddGrassDetail = true;
        private const int Seed = 20261002;

        private const string Root = "Assets/Lab04/Generated";

        // --- menu ---------------------------------------------------------------

        [MenuItem("Tools/Lab 04/Build Lab-02 Terrain", false, 20)]
        public static void BuildTerrain()
        {
            Random.State previousState = Random.state;
            Random.InitState(Seed);

            try
            {
                EnsureFolders();

                Texture2D grassTexture = CreateGroundTexture(
                    "Lab04_Ground_Grass",
                    new Color(0.21f, 0.33f, 0.14f),
                    new Color(0.42f, 0.55f, 0.24f), 5.5f, 0.22f);

                Texture2D dirtTexture = CreateGroundTexture(
                    "Lab04_Ground_Dirt",
                    new Color(0.30f, 0.23f, 0.15f),
                    new Color(0.52f, 0.42f, 0.29f), 7f, 0.26f);

                Texture2D rockTexture = CreateGroundTexture(
                    "Lab04_Ground_Rock",
                    new Color(0.27f, 0.27f, 0.29f),
                    new Color(0.56f, 0.56f, 0.58f), 9f, 0.32f);

                TerrainLayer[] layers =
                {
                    CreateLayer("Lab04_Layer_Grass", grassTexture, 12f),
                    CreateLayer("Lab04_Layer_Dirt",  dirtTexture,  10f),
                    CreateLayer("Lab04_Layer_Rock",  rockTexture,  14f)
                };

                TerrainData data = CreateTerrainData(layers);
                GameObject terrainObject = InstantiateTerrain(data);
                Terrain terrain = terrainObject.GetComponent<Terrain>();

                PlantTrees(data);

                if (AddGrassDetail)
                    ScatterGrass(data);

                terrain.Flush();

                ConfigureSkyAndSun();
                GameObject marker = CreateStartMarker(terrain);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Selection.activeGameObject = terrainObject;

                Debug.Log(
                    $"[Lab 04] Terrain built: {TerrainSize} x {TerrainSize} m, {layers.Length} textures, " +
                    $"{data.treeInstances.Length} trees, procedural skybox assigned.\n" +
                    $"Place the XR Origin at {marker.transform.position} " +
                    "(the 'Lab04_VR_StartPoint' marker shows the spot).", terrainObject);
            }
            finally
            {
                Random.state = previousState;
            }
        }

        // --- terrain data -------------------------------------------------------

        private static TerrainData CreateTerrainData(TerrainLayer[] layers)
        {
            var data = new TerrainData { name = "Lab04_TerrainData" };

            // Resolution must be set before size; assigning it resets the size.
            data.heightmapResolution = HeightmapResolution;
            data.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            data.alphamapResolution = AlphamapResolution;

            AssetDatabase.CreateAsset(data, $"{Root}/Terrain/Lab04_TerrainData.asset");

            data.SetHeights(0, 0, GenerateHeights());
            data.terrainLayers = layers;
            data.SetAlphamaps(0, 0, GenerateSplatmap(data, layers.Length));

            return data;
        }

        private static float[,] GenerateHeights()
        {
            var heights = new float[HeightmapResolution, HeightmapResolution];
            float half = TerrainSize * 0.5f;

            for (int z = 0; z < HeightmapResolution; z++)
            {
                float z01 = z / (float)(HeightmapResolution - 1);

                for (int x = 0; x < HeightmapResolution; x++)
                {
                    float x01 = x / (float)(HeightmapResolution - 1);

                    // Two octave sets: broad hills plus finer surface relief.
                    float hills = Fbm(x01 * 2.4f + 11.3f, z01 * 2.4f + 7.9f, 4, 2.1f, 0.5f);
                    float relief = Fbm(x01 * 9f + 41.7f, z01 * 9f + 23.1f, 3, 2f, 0.45f);
                    float height = 0.12f + hills * 0.52f + relief * 0.09f;

                    // Flatten towards the centre so the rig and ramps sit on level ground.
                    float worldX = (x01 - 0.5f) * TerrainSize;
                    float worldZ = (z01 - 0.5f) * TerrainSize;
                    float distance = Mathf.Sqrt(worldX * worldX + worldZ * worldZ);
                    float flatness = 1f - Mathf.Clamp01((distance - PlateauRadius) / PlateauBlend);

                    height = Mathf.Lerp(height, PlateauHeight01, Smoothstep(flatness));

                    // Lift the far edges so the world reads as a bowl rather than a cliff.
                    float edge = Mathf.Clamp01((distance - half * 0.72f) / (half * 0.28f));
                    height += Smoothstep(edge) * 0.22f;

                    heights[z, x] = Mathf.Clamp01(height);
                }
            }

            return heights;
        }

        private static float[,,] GenerateSplatmap(TerrainData data, int layerCount)
        {
            var alphas = new float[AlphamapResolution, AlphamapResolution, layerCount];

            for (int z = 0; z < AlphamapResolution; z++)
            {
                float z01 = z / (float)(AlphamapResolution - 1);

                for (int x = 0; x < AlphamapResolution; x++)
                {
                    float x01 = x / (float)(AlphamapResolution - 1);

                    float steepness = data.GetSteepness(x01, z01);
                    float height01 = data.GetInterpolatedHeight(x01, z01) / TerrainHeight;

                    float rock = Mathf.InverseLerp(0.52f, 0.80f, height01);
                    float dirt = Mathf.InverseLerp(14f, 34f, steepness) * (1f - rock);
                    float grass = Mathf.Max(0.02f, 1f - rock - dirt);

                    float total = rock + dirt + grass;
                    alphas[z, x, 0] = grass / total;
                    alphas[z, x, 1] = dirt / total;
                    alphas[z, x, 2] = rock / total;
                }
            }

            return alphas;
        }

        private static GameObject InstantiateTerrain(TerrainData data)
        {
            GameObject existing = GameObject.Find("Lab04_Terrain");
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "Lab04_Terrain";
            terrainObject.transform.position = new Vector3(-TerrainSize * 0.5f, 0f, -TerrainSize * 0.5f);

            Terrain terrain = terrainObject.GetComponent<Terrain>();
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 180f;
            terrain.treeDistance = 180f;
            terrain.detailObjectDistance = 60f;

            Undo.RegisterCreatedObjectUndo(terrainObject, "Build Lab-02 Terrain");
            return terrainObject;
        }

        // --- vegetation ---------------------------------------------------------

        private static void PlantTrees(TerrainData data)
        {
            GameObject broadleaf = CreateTreePrefab("Lab04_Tree_Broadleaf",
                new Color(0.26f, 0.42f, 0.18f), new Color(0.30f, 0.22f, 0.15f), false);

            GameObject conifer = CreateTreePrefab("Lab04_Tree_Conifer",
                new Color(0.16f, 0.31f, 0.20f), new Color(0.24f, 0.18f, 0.13f), true);

            data.treePrototypes = new[]
            {
                new TreePrototype { prefab = broadleaf },
                new TreePrototype { prefab = conifer }
            };

            var instances = new List<TreeInstance>(TreeCount);
            float keepClear = PlateauRadius + PlateauBlend;

            for (int i = 0; i < TreeCount; i++)
            {
                float x01 = Random.value;
                float z01 = Random.value;

                float worldX = (x01 - 0.5f) * TerrainSize;
                float worldZ = (z01 - 0.5f) * TerrainSize;

                // Keep the plateau and the physics zone clear of trees.
                if (Mathf.Sqrt(worldX * worldX + worldZ * worldZ) < keepClear)
                    continue;

                // Trees look wrong clinging to cliffs.
                if (data.GetSteepness(x01, z01) > 30f)
                    continue;

                instances.Add(new TreeInstance
                {
                    position = new Vector3(x01, data.GetInterpolatedHeight(x01, z01) / TerrainHeight, z01),
                    prototypeIndex = Random.value < 0.6f ? 0 : 1,
                    widthScale = Random.Range(0.8f, 1.35f),
                    heightScale = Random.Range(0.85f, 1.45f),
                    rotation = Random.Range(0f, Mathf.PI * 2f),
                    color = Color.white,
                    lightmapColor = Color.white
                });
            }

            data.SetTreeInstances(instances.ToArray(), true);
        }

        private static GameObject CreateTreePrefab(string assetName, Color foliage, Color bark, bool conical)
        {
            string path = $"{Root}/Prefabs/{assetName}.prefab";

            Material foliageMaterial = CreateLitMaterial($"{assetName}_Foliage", foliage, 0.85f);
            Material barkMaterial = CreateLitMaterial($"{assetName}_Bark", bark, 0.95f);

            var root = new GameObject(assetName);

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(root.transform);
            trunk.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            trunk.transform.localScale = new Vector3(0.32f, 1.9f, 0.32f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = barkMaterial;
            Object.DestroyImmediate(trunk.GetComponent<Collider>());

            int canopyCount = conical ? 4 : 3;

            for (int i = 0; i < canopyCount; i++)
            {
                float t = i / (float)(canopyCount - 1);

                GameObject canopy = GameObject.CreatePrimitive(
                    conical ? PrimitiveType.Capsule : PrimitiveType.Sphere);

                canopy.name = $"Canopy_{i}";
                canopy.transform.SetParent(root.transform);

                if (conical)
                {
                    float width = Mathf.Lerp(2.4f, 0.7f, t);
                    canopy.transform.localPosition = new Vector3(0f, 3.2f + t * 3.0f, 0f);
                    canopy.transform.localScale = new Vector3(width, Mathf.Lerp(1.5f, 0.9f, t), width);
                }
                else
                {
                    float width = Mathf.Lerp(3.1f, 2.0f, t);
                    canopy.transform.localPosition = new Vector3(
                        Mathf.Sin(t * 5.2f) * 0.5f, 4.0f + t * 1.5f, Mathf.Cos(t * 4.1f) * 0.5f);
                    canopy.transform.localScale = new Vector3(width, width * 0.82f, width);
                }

                canopy.GetComponent<MeshRenderer>().sharedMaterial = foliageMaterial;
                Object.DestroyImmediate(canopy.GetComponent<Collider>());
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void ScatterGrass(TerrainData data)
        {
            Texture2D grassBillboard = CreateGrassBillboard();

            data.SetDetailResolution(DetailResolution, 16);
            data.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototypeTexture = grassBillboard,
                    usePrototypeMesh = false,
                    renderMode = DetailRenderMode.GrassBillboard,
                    healthyColor = new Color(0.52f, 0.70f, 0.33f),
                    dryColor = new Color(0.70f, 0.66f, 0.36f),
                    minWidth = 0.7f,
                    maxWidth = 1.4f,
                    minHeight = 0.5f,
                    maxHeight = 1.1f,
                    noiseSpread = 0.25f
                }
            };

            var layer = new int[DetailResolution, DetailResolution];

            for (int z = 0; z < DetailResolution; z++)
            {
                float z01 = z / (float)(DetailResolution - 1);

                for (int x = 0; x < DetailResolution; x++)
                {
                    float x01 = x / (float)(DetailResolution - 1);

                    bool flatEnough = data.GetSteepness(x01, z01) < 20f;
                    bool lowEnough = data.GetInterpolatedHeight(x01, z01) / TerrainHeight < 0.55f;
                    float clumping = Mathf.PerlinNoise(x01 * 14f, z01 * 14f);

                    layer[z, x] = flatEnough && lowEnough && clumping > 0.45f
                        ? Mathf.RoundToInt(Mathf.Lerp(1f, 6f, clumping))
                        : 0;
                }
            }

            data.SetDetailLayer(0, 0, 0, layer);
        }

        // --- lighting -----------------------------------------------------------

        private static void ConfigureSkyAndSun()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");

            if (skyShader == null)
            {
                Debug.LogWarning("[Lab 04] Skybox/Procedural shader not found. Assign a skybox by hand in " +
                                 "Window → Rendering → Lighting → Environment.");
            }
            else
            {
                var sky = new Material(skyShader) { name = "Lab04_Skybox" };
                sky.SetColor("_SkyTint", new Color(0.44f, 0.58f, 0.78f));
                sky.SetColor("_GroundColor", new Color(0.32f, 0.30f, 0.27f));
                sky.SetFloat("_AtmosphereThickness", 1.05f);
                sky.SetFloat("_Exposure", 1.15f);
                sky.SetFloat("_SunSize", 0.045f);

                AssetDatabase.CreateAsset(sky, $"{Root}/Materials/Lab04_Skybox.mat");
                RenderSettings.skybox = sky;
            }

            Light sun = Object.FindFirstObjectByType<Light>();

            if (sun == null || sun.type != LightType.Directional)
            {
                var sunObject = new GameObject("Directional Light");
                sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                Undo.RegisterCreatedObjectUndo(sunObject, "Build Lab-02 Terrain");
            }

            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
        }

        private static GameObject CreateStartMarker(Terrain terrain)
        {
            GameObject existing = GameObject.Find("Lab04_VR_StartPoint");
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            var marker = new GameObject("Lab04_VR_StartPoint");
            float ground = terrain.SampleHeight(Vector3.zero) + terrain.transform.position.y;
            marker.transform.position = new Vector3(0f, ground, -6f);
            marker.transform.rotation = Quaternion.identity;

            Undo.RegisterCreatedObjectUndo(marker, "Build Lab-02 Terrain");
            return marker;
        }

        // --- asset helpers ------------------------------------------------------

        private static void EnsureFolders()
        {
            foreach (string folder in new[] { "Terrain", "Textures", "TerrainLayers", "Materials", "Prefabs", "PhysicsMaterials" })
                Directory.CreateDirectory($"{Root}/{folder}");

            AssetDatabase.Refresh();
        }

        private static TerrainLayer CreateLayer(string assetName, Texture2D texture, float tileSize)
        {
            var layer = new TerrainLayer
            {
                name = assetName,
                diffuseTexture = texture,
                tileSize = new Vector2(tileSize, tileSize),
                tileOffset = Vector2.zero,
                specular = Color.black,
                metallic = 0f,
                smoothness = 0f
            };

            AssetDatabase.CreateAsset(layer, $"{Root}/TerrainLayers/{assetName}.terrainlayer");
            return layer;
        }

        /// <summary>Creates a URP Lit material, falling back to the pipeline default shader.</summary>
        internal static Material CreateLitMaterial(string assetName, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var material = new Material(shader) { name = assetName };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", 1f - smoothness);
            material.SetFloat("_Glossiness", 1f - smoothness);

            AssetDatabase.CreateAsset(material, $"{Root}/Materials/{assetName}.mat");
            return material;
        }

        private static Texture2D CreateGroundTexture(string assetName, Color low, Color high, float frequency, float grain)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;

                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;

                    float value = TileableNoise(u, v, frequency) * 0.65f
                                + TileableNoise(u, v, frequency * 3.1f) * 0.35f;

                    value += (Random.value - 0.5f) * grain;
                    pixels[y * size + x] = Color.Lerp(low, high, Mathf.Clamp01(value));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            return SaveAsPng(texture, assetName, TextureWrapMode.Repeat, false);
        }

        private static Texture2D CreateGrassBillboard()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];

            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0.35f, 0.5f, 0.25f, 0f);

            for (int blade = 0; blade < 28; blade++)
            {
                float baseX = Random.Range(0.12f, 0.88f) * size;
                float bladeHeight = Random.Range(0.45f, 0.95f) * size;
                float lean = Random.Range(-0.3f, 0.3f) * size;
                float thickness = Random.Range(1.6f, 3.4f);

                Color tip = Color.Lerp(
                    new Color(0.34f, 0.54f, 0.23f),
                    new Color(0.63f, 0.79f, 0.37f),
                    Random.value);

                for (int y = 0; y < bladeHeight; y++)
                {
                    float t = y / bladeHeight;
                    float centre = baseX + lean * t * t;
                    float halfWidth = thickness * (1f - t * 0.9f);
                    Color colour = Color.Lerp(new Color(0.21f, 0.35f, 0.15f), tip, t);
                    colour.a = 1f;

                    int span = Mathf.CeilToInt(halfWidth);

                    for (int offset = -span; offset <= span; offset++)
                    {
                        int px = Mathf.RoundToInt(centre) + offset;
                        if (px < 0 || px >= size)
                            continue;

                        pixels[y * size + px] = colour;
                    }
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            return SaveAsPng(texture, "Lab04_GrassBillboard", TextureWrapMode.Clamp, true);
        }

        private static Texture2D SaveAsPng(Texture2D source, string assetName, TextureWrapMode wrapMode, bool hasAlpha)
        {
            string path = $"{Root}/Textures/{assetName}.png";
            File.WriteAllBytes(path, source.EncodeToPNG());
            Object.DestroyImmediate(source);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = wrapMode;
                importer.alphaIsTransparency = hasAlpha;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // --- maths --------------------------------------------------------------

        private static float Fbm(float x, float z, int octaves, float lacunarity, float gain)
        {
            float sum = 0f, amplitude = 1f, frequency = 1f, normalisation = 0f;

            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * frequency, z * frequency) * amplitude;
                normalisation += amplitude;
                amplitude *= gain;
                frequency *= lacunarity;
            }

            return sum / normalisation;
        }

        /// <summary>Perlin sampled on a torus, so the resulting texture tiles without a seam.</summary>
        private static float TileableNoise(float u, float v, float frequency)
        {
            return Mathf.PerlinNoise(u * frequency, v * frequency) * (1f - u) * (1f - v)
                 + Mathf.PerlinNoise((u - 1f) * frequency, v * frequency) * u * (1f - v)
                 + Mathf.PerlinNoise(u * frequency, (v - 1f) * frequency) * (1f - u) * v
                 + Mathf.PerlinNoise((u - 1f) * frequency, (v - 1f) * frequency) * u * v;
        }

        private static float Smoothstep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
