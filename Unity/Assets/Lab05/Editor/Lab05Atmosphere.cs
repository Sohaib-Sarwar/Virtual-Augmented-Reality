using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lab05.EditorTools
{
    /// <summary>
    /// The dressing that turns the Lab 05 test area from a correct grey-box into
    /// somewhere worth walking around: a lit colonnade, an entrance arch, a reflection
    /// probe, drifting dust, planting, and rock outcrops that tie the terrace into the
    /// hillside it is cut from.
    ///
    /// Everything here is chosen to survive a headset. Specifically:
    ///   - No real-time shadows on the lanterns. Eight shadow-casting point lights
    ///     would cost more than the rest of the scene combined.
    ///   - The dust system is unlit, additive and capped at 120 particles. Dense
    ///     particles close to the eye are a reliable way to make people queasy.
    ///   - One realtime reflection probe refreshed on awake, not per frame.
    ///
    /// Idempotent: each root is deleted and rebuilt, so re-running the builder never
    /// doubles anything up.
    /// </summary>
    public static class Lab05Atmosphere
    {
        public const string RootName = "Lab05_Atmosphere";

        public static void Build(Lab05WorldBuilder.Landmarks marks)
        {
            Transform existing = FindRoot(RootName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject(RootName);
            root.transform.position = marks.Centre;

            BuildReflectionProbe(root.transform);
            BuildLanterns(root.transform);
            BuildEntranceArch(root.transform);
            BuildPlanting(root.transform, marks);
            BuildOutcrops(root.transform, marks);
            BuildDust(root.transform);

            Debug.Log("[Lab 05] Atmosphere built: reflection probe, lanterns, arch, planting, outcrops, dust.");
        }

        // ---------------------------------------------------------------- probe

        /// <summary>
        /// Without a probe, every metal surface in the scene reflects only the skybox,
        /// so the brass edge band and steel railings read as flat paint. One probe over
        /// the terrace gives them something local to reflect.
        /// </summary>
        private static void BuildReflectionProbe(Transform parent)
        {
            var go = new GameObject("ReflectionProbe");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 6f, 0f);

            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            // OnAwake, not EveryFrame: the scene is static, so one render at start is
            // all it needs and a per-frame probe would be the most expensive thing here.
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(44f, 24f, 44f);
            probe.center = Vector3.zero;
            probe.cullingMask = ~0;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.intensity = 1f;
            probe.boxProjection = true;
            probe.importance = 1;
        }

        // -------------------------------------------------------------- lanterns

        /// <summary>
        /// Eight lantern posts around the terrace perimeter. These do three jobs: they
        /// give the deck a readable boundary in peripheral vision, they put warm points
        /// of light against the cool stone, and they give the eye something at human
        /// scale to judge distance against while moving.
        /// </summary>
        private static void BuildLanterns(Transform parent)
        {
            var group = new GameObject("Lanterns");
            group.transform.SetParent(parent, false);

            const float half = Lab05WorldBuilder.FloorSize * 0.5f - 1.2f;

            // Corners and side midpoints only. The front-centre position is
            // deliberately absent: the start pad sits there, and a lantern growing out
            // of it blocks the first thing the user sees when the scene loads.
            var spots = new[]
            {
                new Vector2(-half, -half),                         new Vector2(half, -half),
                new Vector2(-half,  0f),                           new Vector2(half,  0f),
                new Vector2(-half,  half), new Vector2(0f,  half), new Vector2(half,  half)
            };

            Material postMaterial = Lab05Assets.Material(Lab05Assets.Brass);
            Material brass = Lab05Assets.Material(Lab05Assets.Brass);
            Material glow = Lab05Assets.Material(Lab05Assets.GlowCaution);

            Mesh postMesh = Lab05Meshes.Save(
                Lab05Meshes.Cylinder(0.13f, 0.10f, 2.6f, 16), "Lab05_LanternPost");
            Mesh headMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(0.30f, 0.34f, 0.30f), 0.05f), "Lab05_LanternHead");
            Mesh capMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(0.40f, 0.06f, 0.40f), 0.02f), "Lab05_LanternCap");

            for (int i = 0; i < spots.Length; i++)
            {
                var lantern = new GameObject($"Lantern_{i + 1:00}");
                lantern.transform.SetParent(group.transform, false);
                lantern.transform.localPosition = new Vector3(spots[i].x, 0f, spots[i].y);

                MeshObject("Post", postMesh, postMaterial, lantern.transform, new Vector3(0f, 1.3f, 0f));
                MeshObject("Head", headMesh, glow, lantern.transform, new Vector3(0f, 2.77f, 0f));
                MeshObject("Cap", capMesh, brass, lantern.transform, new Vector3(0f, 2.97f, 0f));

                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(lantern.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.77f, 0f);

                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = Lab05Design.Hex("FFC98A");
                light.intensity = 3.2f;
                light.range = 9f;
                // Deliberately shadowless: eight shadow-casting point lights would
                // dominate the frame budget for almost no visual gain outdoors.
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
            }
        }

        // ------------------------------------------------------------------ arch

        /// <summary>
        /// A gateway behind the start pad. It frames the first thing the user sees when
        /// the scene loads and gives the demo video a clear "you start here".
        /// </summary>
        private static void BuildEntranceArch(Transform parent)
        {
            var arch = new GameObject("EntranceArch");
            arch.transform.SetParent(parent, false);
            arch.transform.localPosition = new Vector3(0f, 0f, -13.6f);

            Material concrete = Lab05Assets.Material(Lab05Assets.Concrete);
            Material brass = Lab05Assets.Material(Lab05Assets.Brass);
            Material teal = Lab05Assets.Material(Lab05Assets.PaintTeal);

            Mesh legMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(0.45f, 4.2f, 0.45f), 0.04f), "Lab05_ArchLeg");
            Mesh beamMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(6.4f, 0.55f, 0.50f), 0.04f), "Lab05_ArchBeam");
            Mesh bandMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(6.4f, 0.12f, 0.56f), 0.02f), "Lab05_ArchBand");
            Mesh footMesh = Lab05Meshes.Save(
                Lab05Meshes.ChamferedBox(new Vector3(0.80f, 0.22f, 0.80f), 0.03f), "Lab05_ArchFoot");

            foreach (float x in new[] { -2.9f, 2.9f })
            {
                MeshObject($"Leg_{(x < 0 ? "L" : "R")}", legMesh, concrete, arch.transform,
                           new Vector3(x, 2.1f, 0f));
                MeshObject($"Foot_{(x < 0 ? "L" : "R")}", footMesh, brass, arch.transform,
                           new Vector3(x, 0.11f, 0f));
            }

            MeshObject("Beam", beamMesh, concrete, arch.transform, new Vector3(0f, 4.45f, 0f));
            MeshObject("Band", bandMesh, teal, arch.transform, new Vector3(0f, 4.12f, 0f));
            MeshObject("Crown", bandMesh, brass, arch.transform, new Vector3(0f, 4.78f, 0f));

            // Two small washes pointing back at the deck, so the arch reads as lit
            // rather than as a silhouette against a bright sky.
            foreach (float x in new[] { -2.4f, 2.4f })
            {
                var lightGo = new GameObject("ArchWash");
                lightGo.transform.SetParent(arch.transform, false);
                lightGo.transform.localPosition = new Vector3(x, 4.1f, 0.4f);
                lightGo.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);

                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Spot;
                light.color = Lab05Design.Hex("CFE6FF");
                light.intensity = 6f;
                light.range = 16f;
                light.spotAngle = 68f;
                light.shadows = LightShadows.None;
            }
        }

        // -------------------------------------------------------------- planting

        /// <summary>
        /// Low shrubs scattered on the terrain immediately around the terrace. The
        /// scatter pass already places full trees further out; this fills the awkward
        /// middle distance where bare terrain meets built geometry.
        /// </summary>
        private static void BuildPlanting(Transform parent, Lab05WorldBuilder.Landmarks marks)
        {
            var group = new GameObject("Planting");
            group.transform.SetParent(parent, false);
            group.transform.position = Vector3.zero;   // world space: follows terrain

            Material foliage = Lab05Assets.Material(Lab05Assets.FoliageBroadleaf);
            var random = new System.Random(Lab05Design.Seed + 4242);

            Mesh[] shrubs =
            {
                Lab05Meshes.Save(Lab05Meshes.BroadleafFoliage(0.75f, 901, 3), "Lab05_Shrub_A"),
                Lab05Meshes.Save(Lab05Meshes.BroadleafFoliage(0.55f, 907, 3), "Lab05_Shrub_B"),
                Lab05Meshes.Save(Lab05Meshes.BroadleafFoliage(0.40f, 911, 2), "Lab05_Shrub_C")
            };

            float deckHalf = Lab05WorldBuilder.FloorSize * 0.5f;
            int placed = 0;

            for (int attempt = 0; attempt < 400 && placed < 46; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = deckHalf + 2.5f + (float)random.NextDouble() * 14f;

                float x = marks.Centre.x + Mathf.Cos(angle) * radius;
                float z = marks.Centre.z + Mathf.Sin(angle) * radius;

                // Keep clear of the deck footprint itself.
                if (Mathf.Abs(x - marks.Centre.x) < deckHalf + 1.5f &&
                    Mathf.Abs(z - marks.Centre.z) < deckHalf + 1.5f)
                    continue;

                float y = Lab05WorldBuilder.SampleGround(x, z);
                var shrub = MeshObject($"Shrub_{placed:00}", shrubs[random.Next(shrubs.Length)],
                                       foliage, group.transform, Vector3.zero);
                shrub.transform.position = new Vector3(x, y + 0.25f, z);
                shrub.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);

                float scale = 0.7f + (float)random.NextDouble() * 0.8f;
                shrub.transform.localScale = new Vector3(scale, scale * 0.8f, scale);
                placed++;
            }
        }

        /// <summary>
        /// Boulders along the cut edge where the terrace meets rising ground. The deck
        /// is set into a slope, and without something at the join the foundation reads
        /// as a slab dropped on a hill. Rocks make it read as excavated.
        /// </summary>
        private static void BuildOutcrops(Transform parent, Lab05WorldBuilder.Landmarks marks)
        {
            var group = new GameObject("Outcrops");
            group.transform.SetParent(parent, false);
            group.transform.position = Vector3.zero;

            GameObject[] rocks =
            {
                Lab05Assets.Prefab(Lab05Assets.PrefabRockA),
                Lab05Assets.Prefab(Lab05Assets.PrefabRockB),
                Lab05Assets.Prefab(Lab05Assets.PrefabRockC)
            };

            var random = new System.Random(Lab05Design.Seed + 7777);
            float deckHalf = Lab05WorldBuilder.FloorSize * 0.5f;
            int placed = 0;

            for (int i = 0; i < 26 && placed < 18; i++)
            {
                // Hug the perimeter of the deck, just outside the edge band.
                float t = i / 26f * Mathf.PI * 2f;
                float jitter = 0.6f + (float)random.NextDouble() * 2.4f;
                float x = marks.Centre.x + Mathf.Cos(t) * (deckHalf + jitter);
                float z = marks.Centre.z + Mathf.Sin(t) * (deckHalf + jitter);

                GameObject prefab = rocks[random.Next(rocks.Length)];
                if (prefab == null)
                    continue;

                var rock = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                float ground = Lab05WorldBuilder.SampleGround(x, z);
                rock.transform.position = new Vector3(x, ground - 0.25f, z);
                rock.transform.rotation = Quaternion.Euler(
                    (float)random.NextDouble() * 18f - 9f,
                    (float)random.NextDouble() * 360f,
                    (float)random.NextDouble() * 18f - 9f);

                float scale = 0.6f + (float)random.NextDouble() * 0.9f;
                rock.transform.localScale = new Vector3(scale, scale, scale);
                placed++;
            }
        }

        // ------------------------------------------------------------------ dust

        /// <summary>
        /// Slow motes drifting over the deck. Kept sparse, large-radius and unlit:
        /// enough to catch the light and give the air some depth, not enough to read as
        /// snow or to sit distractingly close to the eye in a headset.
        /// </summary>
        private static void BuildDust(Transform parent)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 4f, 0f);

            var system = go.AddComponent<ParticleSystem>();

            var main = system.main;
            main.duration = 12f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.86f, 0.30f), new Color(0.85f, 0.92f, 1f, 0.16f));
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.004f;   // the faintest upward drift
            main.playOnAwake = true;

            var emission = system.emission;
            emission.rateOverTime = 9f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Lab05WorldBuilder.FloorSize, 7f, Lab05WorldBuilder.FloorSize);

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.08f;

            var colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f),
                    new GradientAlphaKey(1f, 0.70f), new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Lab05Assets.Material(Lab05Assets.ShaftGlow);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 1;
        }

        // --------------------------------------------------------------- helpers

        private static GameObject MeshObject(string name, Mesh mesh, Material material,
                                             Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        private static Transform FindRoot(string name)
        {
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager
                         .GetActiveScene().GetRootGameObjects())
            {
                if (go.name == name)
                    return go.transform;
            }
            return null;
        }
    }
}
