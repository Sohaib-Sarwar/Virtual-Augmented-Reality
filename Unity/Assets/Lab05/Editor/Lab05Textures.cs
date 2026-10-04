using System;
using UnityEditor;
using UnityEngine;

namespace Lab05.EditorTools
{
    /// <summary>
    /// Procedural PBR texture generation for Lab 05.
    ///
    /// Every surface is authored as a height field first, then the albedo, normal and
    /// mask maps are all derived from that same field. Deriving them together is what
    /// makes the result read as one material instead of three unrelated images: the
    /// mortar line that is dark in the albedo is also the groove in the normal map and
    /// the occluded pixel in the AO channel.
    ///
    /// All noise is period-wrapped, so every map tiles seamlessly.
    /// Maps written:
    ///   _BaseMap          sRGB    albedo
    ///   _BumpMap          linear  tangent-space normal, derived from height
    ///   _MetallicGlossMap linear  R = metallic, G = occlusion, A = smoothness
    /// </summary>
    public static class Lab05Textures
    {
        /// <summary>
        /// A surface mid-build: parallel per-pixel arrays that the finisher turns into
        /// the three texture maps. Kept as flat arrays rather than a struct-per-pixel
        /// because these run to four million entries at hero resolution.
        /// </summary>
        public sealed class Surface
        {
            public readonly int Size;
            public readonly Color[] Albedo;
            public readonly float[] Height;
            public readonly float[] Metallic;
            public readonly float[] Smoothness;

            /// <summary>Metres across one tile of the texture; drives normal strength.</summary>
            public float WorldScale = 2f;

            public Surface(int size)
            {
                Size = size;
                Albedo = new Color[size * size];
                Height = new float[size * size];
                Metallic = new float[size * size];
                Smoothness = new float[size * size];
            }

            public int Index(int x, int y) => y * Size + x;
        }

        // ============================================================ noise basis

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise on a lattice of <paramref name="period"/> cells, wrapping at the edge.</summary>
        public static float ValueNoise(float x, float y, int period, int seed)
        {
            float sx = x * period;
            float sy = y * period;
            int x0 = Mathf.FloorToInt(sx);
            int y0 = Mathf.FloorToInt(sy);
            float fx = Smooth(sx - x0);
            float fy = Smooth(sy - y0);

            int xa = ((x0 % period) + period) % period;
            int ya = ((y0 % period) + period) % period;
            int xb = (xa + 1) % period;
            int yb = (ya + 1) % period;

            float v00 = Hash(xa, ya, seed);
            float v10 = Hash(xb, ya, seed);
            float v01 = Hash(xa, yb, seed);
            float v11 = Hash(xb, yb, seed);

            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        /// <summary>Fractal sum of value noise. Returns roughly 0..1.</summary>
        public static float Fbm(float x, float y, int basePeriod, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0f;
            float amp = 1f;
            float norm = 0f;
            int period = basePeriod;

            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x, y, period, seed + o * 7919) * amp;
                norm += amp;
                amp *= gain;
                period *= 2;
            }

            return sum / Mathf.Max(norm, 1e-5f);
        }

        /// <summary>Ridged noise -- sharp creases, good for rock and bark.</summary>
        public static float Ridged(float x, float y, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amp = 1f;
            float norm = 0f;
            int period = basePeriod;

            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Mathf.Abs(ValueNoise(x, y, period, seed + o * 6151) * 2f - 1f);
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }

            return sum / Mathf.Max(norm, 1e-5f);
        }

        /// <summary>
        /// Worley / cellular distance field on a wrapped grid.
        /// Returns distance to the nearest feature point, normalised to roughly 0..1.
        /// </summary>
        public static float Worley(float x, float y, int cells, int seed)
        {
            float sx = x * cells;
            float sy = y * cells;
            int cx = Mathf.FloorToInt(sx);
            int cy = Mathf.FloorToInt(sy);
            float best = float.MaxValue;

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = cx + ox;
                    int gy = cy + oy;
                    int wx = ((gx % cells) + cells) % cells;
                    int wy = ((gy % cells) + cells) % cells;

                    float px = gx + Hash(wx, wy, seed);
                    float py = gy + Hash(wx, wy, seed + 1013);

                    float dx = px - sx;
                    float dy = py - sy;
                    float d = dx * dx + dy * dy;
                    if (d < best) best = d;
                }
            }

            return Mathf.Clamp01(Mathf.Sqrt(best) * 1.35f);
        }

        // ======================================================= surface builders

        /// <summary>
        /// Coursed ashlar stone: staggered rectangular blocks with recessed mortar,
        /// per-block tonal variation and a light surface grain. The lab's hero floor.
        /// </summary>
        public static Surface Ashlar(int size, Color light, Color dark, int coursesPerTile = 6,
                                     float mortar = 0.018f, float worldScale = 4f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                float courseF = v * coursesPerTile;
                int course = Mathf.FloorToInt(courseF);
                float courseLocal = courseF - course;

                // Every other course is offset by half a block: that stagger is what
                // separates masonry from a grid of tiles.
                float offset = (course & 1) == 0 ? 0f : 0.5f;

                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;
                    float blocksPerCourse = coursesPerTile * 0.75f;
                    float blockF = u * blocksPerCourse + offset;
                    int block = Mathf.FloorToInt(blockF);
                    float blockLocal = blockF - block;

                    // Distance to the nearest joint, in tile space, on each axis.
                    float dU = Mathf.Min(blockLocal, 1f - blockLocal) / blocksPerCourse;
                    float dV = Mathf.Min(courseLocal, 1f - courseLocal) / coursesPerTile;
                    float joint = Mathf.Min(dU, dV);

                    // 0 inside the joint, 1 on the block face, smooth across the chamfer.
                    float face = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(joint / mortar));

                    float grain = Fbm(u * 3f, v * 3f, 16, 4, Lab05Design.Seed);
                    float blockTone = Hash(block, course, Lab05Design.Seed + 31);

                    float height = face * (0.78f + grain * 0.22f);
                    float tone = Mathf.Lerp(0.82f, 1.06f, blockTone) * (0.92f + grain * 0.16f);

                    Color stone = Color.Lerp(dark, light, Mathf.Clamp01(tone - 0.2f));
                    Color mortarColor = Color.Lerp(dark, Lab05Design.HexRaw("5F5A52"), 0.55f);
                    Color albedo = Color.Lerp(mortarColor, stone, face);

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = height;
                    s.Metallic[i] = 0f;
                    // Joints stay matte; block faces pick up a faint polish.
                    s.Smoothness[i] = Mathf.Lerp(0.08f, 0.26f + blockTone * 0.08f, face);
                }
            }

            return s;
        }

        /// <summary>
        /// Board-formed architectural concrete: large cast panels with form-tie
        /// dimples, subtle board grain and blotchy curing variation.
        /// </summary>
        public static Surface BoardFormedConcrete(int size, Color tint, float worldScale = 4f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;
            const int boards = 10;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                float boardF = v * boards;
                int board = Mathf.FloorToInt(boardF);
                float boardLocal = boardF - board;
                float boardEdge = Mathf.SmoothStep(0f, 1f, Mathf.Min(boardLocal, 1f - boardLocal) / 0.06f);

                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;

                    float blotch = Fbm(u * 1.6f, v * 1.6f, 6, 5, Lab05Design.Seed + 77);
                    float grain = Fbm(u * 24f, v * 2f, 48, 3, Lab05Design.Seed + 211);
                    float pores = Worley(u, v, 42, Lab05Design.Seed + 303);

                    // Form ties on a regular grid -- small recessed cones.
                    float tieU = Mathf.Abs(Mathf.Repeat(u * 3f, 1f) - 0.5f);
                    float tieV = Mathf.Abs(Mathf.Repeat(v * 2f, 1f) - 0.5f);
                    float tieDist = Mathf.Sqrt(tieU * tieU + tieV * tieV);
                    float tie = 1f - Mathf.SmoothStep(0.02f, 0.055f, tieDist);

                    float height = 0.62f
                                 + boardEdge * 0.14f
                                 + grain * 0.10f
                                 + blotch * 0.08f
                                 - tie * 0.34f
                                 - (1f - pores) * 0.05f;

                    float shade = 0.86f + blotch * 0.22f + grain * 0.06f - tie * 0.18f;
                    Color albedo = tint * shade;
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = Mathf.Clamp01(height);
                    s.Metallic[i] = 0f;
                    s.Smoothness[i] = Mathf.Clamp01(0.14f + blotch * 0.10f - tie * 0.06f);
                }
            }

            return s;
        }

        /// <summary>Brushed metal: fine anisotropic streaks, high metallic, panel smoothness.</summary>
        public static Surface BrushedMetal(int size, Color tint, float smoothness = 0.72f, float worldScale = 1f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;

                    // Streaks: very high frequency across U, very low across V. Two
                    // octaves at different frequencies stop the brushing reading as a
                    // single regular comb.
                    float streak = Fbm(u * 1f, v * 140f, 512, 2, Lab05Design.Seed + 401);
                    float fine = Fbm(u * 1f, v * 420f, 1024, 1, Lab05Design.Seed + 433);
                    float broad = Fbm(u * 2f, v * 2f, 8, 4, Lab05Design.Seed + 509);

                    streak = Mathf.Clamp01(streak * 0.65f + fine * 0.35f);

                    float height = 0.5f + (streak - 0.5f) * 0.34f + (broad - 0.5f) * 0.08f;
                    float shade = 0.90f + (streak - 0.5f) * 0.42f + (broad - 0.5f) * 0.14f;

                    Color albedo = tint * shade;
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = Mathf.Clamp01(height);
                    s.Metallic[i] = 1f;
                    s.Smoothness[i] = Mathf.Clamp01(smoothness + (streak - 0.5f) * 0.18f);
                }
            }

            return s;
        }

        /// <summary>Planed timber: planks with end joints, grain lines and knots.</summary>
        public static Surface Timber(int size, Color light, Color dark, int planks = 6, float worldScale = 2f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                float plankF = v * planks;
                int plank = Mathf.FloorToInt(plankF);
                float plankLocal = plankF - plank;
                float gap = Mathf.SmoothStep(0f, 1f, Mathf.Min(plankLocal, 1f - plankLocal) / 0.035f);
                float plankTone = Hash(plank, 0, Lab05Design.Seed + 613);

                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;

                    // Grain: concentric-ish rings stretched hard along the plank. The
                    // ring count and the gamma below are what separate "wood" from
                    // "brown"; too few rings or too soft a curve and it reads flat.
                    float warp = Fbm(u * 3f, v * 9f, 12, 4, Lab05Design.Seed + 719) - 0.5f;
                    float rings = Mathf.Repeat((u * 16f + warp * 2.4f + plankTone * 5f), 1f);
                    float grain = Mathf.Abs(rings - 0.5f) * 2f;
                    grain = Mathf.Pow(grain, 0.42f);

                    // A second, much finer pass gives the close-up fibre you see when
                    // standing on the ramp in VR.
                    float fibre = Fbm(u * 60f, v * 6f, 128, 2, Lab05Design.Seed + 751);
                    grain = Mathf.Clamp01(grain * 0.82f + fibre * 0.18f);

                    float knot = 1f - Mathf.SmoothStep(0.0f, 0.03f,
                        Mathf.Abs(Worley(u * 1f, v * 1f, 7, Lab05Design.Seed + 823) - 0.06f));

                    float height = gap * (0.74f + grain * 0.22f - knot * 0.14f);
                    float shade = Mathf.Lerp(0.62f, 1.18f, grain) * Mathf.Lerp(0.88f, 1.08f, plankTone);

                    Color wood = Color.Lerp(dark, light, Mathf.Clamp01(shade - 0.25f));
                    wood = Color.Lerp(wood, dark * 0.65f, knot * 0.7f);
                    Color seam = dark * 0.35f;
                    Color albedo = Color.Lerp(seam, wood, gap);
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = Mathf.Clamp01(height);
                    s.Metallic[i] = 0f;
                    s.Smoothness[i] = Mathf.Lerp(0.05f, 0.30f + grain * 0.10f, gap);
                }
            }

            return s;
        }

        /// <summary>Weathered rock: ridged creases, cellular fracture, mineral speckle.</summary>
        public static Surface Rock(int size, Color light, Color dark, float worldScale = 3f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;

                    float ridges = Ridged(u * 2f, v * 2f, 8, 5, Lab05Design.Seed + 907);
                    float cells = Worley(u, v, 9, Lab05Design.Seed + 1051);
                    float speck = Fbm(u * 8f, v * 8f, 64, 3, Lab05Design.Seed + 1151);

                    float height = ridges * 0.55f + cells * 0.35f + speck * 0.10f;
                    float shade = 0.72f + height * 0.42f + (speck - 0.5f) * 0.18f;

                    Color albedo = Color.Lerp(dark, light, Mathf.Clamp01(shade - 0.2f));
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = Mathf.Clamp01(height);
                    s.Metallic[i] = 0f;
                    s.Smoothness[i] = Mathf.Clamp01(0.06f + speck * 0.12f);
                }
            }

            return s;
        }

        /// <summary>Tree bark: deep vertical fissures.</summary>
        public static Surface Bark(int size, Color light, Color dark, float worldScale = 1.2f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;

                    // Fissures run with the trunk: stretched along V, tight along U.
                    float fissure = Ridged(u * 6f, v * 1.2f, 14, 4, Lab05Design.Seed + 1277);
                    float detail = Fbm(u * 16f, v * 6f, 48, 3, Lab05Design.Seed + 1381);

                    float height = fissure * 0.78f + detail * 0.22f;
                    float shade = 0.60f + height * 0.60f;

                    Color albedo = Color.Lerp(dark, light, Mathf.Clamp01(shade - 0.25f));
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = Mathf.Clamp01(height);
                    s.Metallic[i] = 0f;
                    s.Smoothness[i] = 0.05f + detail * 0.06f;
                }
            }

            return s;
        }

        /// <summary>
        /// Flat-colour surface with a whisper of noise, for painted / coated parts.
        /// Keeps painted metal from looking like a dead flat fill under VR lighting.
        /// </summary>
        public static Surface Coated(int size, Color tint, float metallic, float smoothness, float worldScale = 1f)
        {
            var s = new Surface(size) { WorldScale = worldScale };
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv;
                    float n = Fbm(u * 4f, v * 4f, 32, 3, Lab05Design.Seed + 1487);
                    float orangePeel = Fbm(u * 20f, v * 20f, 96, 2, Lab05Design.Seed + 1559);

                    Color albedo = tint * (0.97f + (n - 0.5f) * 0.07f);
                    albedo.a = 1f;

                    int i = s.Index(x, y);
                    s.Albedo[i] = albedo;
                    s.Height[i] = 0.5f + (orangePeel - 0.5f) * 0.12f;
                    s.Metallic[i] = metallic;
                    s.Smoothness[i] = Mathf.Clamp01(smoothness + (orangePeel - 0.5f) * 0.08f);
                }
            }

            return s;
        }

        // ========================================================= map generation

        /// <summary>
        /// Turns a <see cref="Surface"/> into albedo / normal / mask textures on disk and
        /// returns them. <paramref name="name"/> is the asset-name stem.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal, Texture2D mask) Write(Surface s, string name)
        {
            int size = s.Size;

            // --- albedo -------------------------------------------------------
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            albedo.SetPixels(s.Albedo);
            albedo.Apply(true, false);

            // --- normal, from the height field --------------------------------
            // Sobel on the wrapped height field. Strength scales with texel density so
            // a 2 m tile and a 4 m tile read with the same physical bump depth.
            var normalPixels = new Color[size * size];
            float strength = 2.4f * (s.WorldScale > 0f ? 2f / s.WorldScale : 1f);

            for (int y = 0; y < size; y++)
            {
                int yp = (y + 1) % size;
                int ym = (y - 1 + size) % size;

                for (int x = 0; x < size; x++)
                {
                    int xp = (x + 1) % size;
                    int xm = (x - 1 + size) % size;

                    float hL = s.Height[y * size + xm];
                    float hR = s.Height[y * size + xp];
                    float hD = s.Height[ym * size + x];
                    float hU = s.Height[yp * size + x];
                    float hLD = s.Height[ym * size + xm];
                    float hRD = s.Height[ym * size + xp];
                    float hLU = s.Height[yp * size + xm];
                    float hRU = s.Height[yp * size + xp];

                    float dx = (hRU + 2f * hR + hRD) - (hLU + 2f * hL + hLD);
                    float dy = (hLU + 2f * hU + hRU) - (hLD + 2f * hD + hRD);

                    var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;

                    // Unity reads normal maps from the alpha and green channels when the
                    // texture is imported as NormalMap, so write the full vector and let
                    // the importer repack it.
                    normalPixels[y * size + x] = new Color(
                        n.x * 0.5f + 0.5f,
                        n.y * 0.5f + 0.5f,
                        n.z * 0.5f + 0.5f,
                        1f);
                }
            }

            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            normal.SetPixels(normalPixels);
            normal.Apply(true, false);

            // --- mask: R metallic, G occlusion, B unused, A smoothness --------
            // Occlusion is a cheap cavity term: how far this texel sits below the
            // average of a wide neighbourhood.
            var maskPixels = new Color[size * size];
            int radius = Mathf.Max(2, size / 256);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    float h = s.Height[i];

                    float sum = 0f;
                    int count = 0;
                    for (int oy = -radius; oy <= radius; oy += 2)
                    {
                        int sy = ((y + oy) % size + size) % size;
                        for (int ox = -radius; ox <= radius; ox += 2)
                        {
                            int sx = ((x + ox) % size + size) % size;
                            sum += s.Height[sy * size + sx];
                            count++;
                        }
                    }

                    float average = sum / Mathf.Max(count, 1);
                    float cavity = Mathf.Clamp01(1f - (average - h) * 2.6f);
                    cavity = Mathf.Lerp(0.55f, 1f, cavity);

                    maskPixels[i] = new Color(s.Metallic[i], cavity, 0f, s.Smoothness[i]);
                }
            }

            var mask = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            mask.SetPixels(maskPixels);
            mask.Apply(true, false);

            // --- save ---------------------------------------------------------
            string albedoPath = $"{Lab05Design.TexturesFolder}/{name}_Albedo.png";
            string normalPath = $"{Lab05Design.TexturesFolder}/{name}_Normal.png";
            string maskPath = $"{Lab05Design.TexturesFolder}/{name}_Mask.png";

            WritePng(albedo, albedoPath);
            WritePng(normal, normalPath);
            WritePng(mask, maskPath);

            UnityEngine.Object.DestroyImmediate(albedo);
            UnityEngine.Object.DestroyImmediate(normal);
            UnityEngine.Object.DestroyImmediate(mask);

            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceUpdate);

            ConfigureImporter(albedoPath, sRgb: true, normalMap: false);
            ConfigureImporter(normalPath, sRgb: false, normalMap: true);
            ConfigureImporter(maskPath, sRgb: false, normalMap: false);

            return (
                AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
        }

        private static void WritePng(Texture2D texture, string assetPath)
        {
            byte[] png = texture.EncodeToPNG();
            string systemPath = System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(), assetPath);
            System.IO.File.WriteAllBytes(systemPath, png);
        }

        private static void ConfigureImporter(string path, bool sRgb, bool normalMap)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = sRgb;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 100;

            if (normalMap)
                importer.convertToNormalmap = false;

            importer.SaveAndReimport();
        }

        /// <summary>
        /// Convenience: build a surface, write its maps, and hand back a configured
        /// URP/Lit material. The material is what the rest of the pipeline consumes.
        /// </summary>
        public static Material BuildMaterial(Surface surface, string name, float tiling = 1f)
        {
            var (albedo, normal, mask) = Write(surface, name);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[Lab 05] URP/Lit shader not found. Is the project on URP?");
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader) { name = name };
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);

            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_BumpScale", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
            material.SetTextureScale("_MetallicGlossMap", new Vector2(tiling, tiling));

            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");

            return Lab05Design.SaveAsset(material, $"{Lab05Design.MaterialsFolder}/{name}.mat");
        }

        /// <summary>
        /// An unlit, emissive material for signal geometry -- beacons, reticle rings,
        /// anchor glow. Emissive so it reads at distance without depending on lighting.
        /// </summary>
        public static Material BuildEmissive(string name, Color color, float intensity = 2.2f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name };

            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            // Unlit does not bloom on its own; push the base colour past 1 so the
            // post-processing bloom threshold picks it up.
            Color hdr = color * intensity;
            hdr.a = color.a;
            material.SetColor("_BaseColor", hdr);

            return Lab05Design.SaveAsset(material, $"{Lab05Design.MaterialsFolder}/{name}.mat");
        }

        /// <summary>Transparent emissive, for light shafts and soft volumes.</summary>
        public static Material BuildGlow(string name, Color color, float intensity = 1.6f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name };

            Color hdr = color * intensity;
            hdr.a = color.a;
            material.SetColor("_BaseColor", hdr);

            material.SetFloat("_Surface", 1f);           // transparent
            material.SetFloat("_Blend", 1f);             // additive-ish (premultiplied)
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");

            return Lab05Design.SaveAsset(material, $"{Lab05Design.MaterialsFolder}/{name}.mat");
        }
    }
}
