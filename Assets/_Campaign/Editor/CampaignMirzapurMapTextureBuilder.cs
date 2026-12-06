using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Generates a warm, gritty Mirzapur-style parchment campaign map texture with:
    /// - Warm sepia-brown District borders
    /// - Bold indigo-and-gold State borders
    /// - Metallic barbed-wire International border (India vs Pakistan)
    /// - Charred parchment vignette edges
    /// </summary>
    public static class CampaignMirzapurMapTextureBuilder
    {
        public struct DistrictSeed
        {
            public Vector2 WorldXZ;
            public int StateIndex;
            public int CountryIndex; // 0 = India, 1 = Pakistan
            public Color StateTint;
        }

        public static Texture2D GenerateAndSaveTexture(
            string assetPath,
            Vector2 mapSizeXZ,
            IReadOnlyList<DistrictSeed> seeds,
            int seed,
            int width = 1280,
            int height = 896)
        {
            if (seeds == null || seeds.Count < 2)
            {
                return null;
            }

            int count = seeds.Count;
            float[,] pairDist = new float[count, count];
            Vector2[,] pairTangent = new Vector2[count, count];

            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    float dx = seeds[j].WorldXZ.x - seeds[i].WorldXZ.x;
                    float dz = seeds[j].WorldXZ.y - seeds[i].WorldXZ.y;
                    float len = Mathf.Max(0.01f, Mathf.Sqrt((dx * dx) + (dz * dz)));
                    pairDist[i, j] = len;

                    // Keep tangent orientation consistent regardless of i/j swap across border
                    float nx = dx / len;
                    float nz = dz / len;
                    pairTangent[i, j] = new Vector2(-nz, nx);
                }
            }

            float halfW = mapSizeXZ.x * 0.5f;
            float halfH = mapSizeXZ.y * 0.5f;
            float warpSeedA = (seed % 997) * 0.37f + 13.5f;
            float warpSeedB = ((seed * 31) % 991) * 0.41f + 59.2f;

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            Color32[] pixels = new Color32[width * height];

            Color parchmentLight = new Color(0.85f, 0.67f, 0.48f, 1f);
            Color parchmentWarm = new Color(0.75f, 0.53f, 0.35f, 1f);
            Color parchmentDeep = new Color(0.56f, 0.35f, 0.22f, 1f);

            // 3 distinct border palettes
            Color districtInk = new Color(0.32f, 0.20f, 0.13f, 1f);       // Subtle warm sepia brown
            Color stateCoreInk = new Color(0.11f, 0.25f, 0.45f, 1f);      // Deep royal indigo
            Color stateEdgeGold = new Color(0.86f, 0.65f, 0.24f, 1f);     // Warm gold trim around states
            Color wireDarkSteel = new Color(0.11f, 0.12f, 0.14f, 1f);     // Barbed-wire dark iron
            Color wireBrightSteel = new Color(0.76f, 0.80f, 0.84f, 1f);   // Metallic barb highlight
            Color borderDangerTint = new Color(0.52f, 0.11f, 0.08f, 1f);  // Subtle red border shadow

            for (int py = 0; py < height; py++)
            {
                float v = (py + 0.5f) / height;
                float worldZ = Mathf.Lerp(-halfH, halfH, v);

                for (int px = 0; px < width; px++)
                {
                    float u = (px + 0.5f) / width;
                    float worldX = Mathf.Lerp(-halfW, halfW, u);

                    // Domain warping for natural hand-drawn cartography lines
                    float wx = worldX
                        + (Mathf.PerlinNoise(worldX * 0.048f + warpSeedA, worldZ * 0.048f + warpSeedB) - 0.5f) * 8.5f
                        + (Mathf.PerlinNoise(worldX * 0.16f + 7.1f, worldZ * 0.16f + 3.4f) - 0.5f) * 2.4f;

                    float wz = worldZ
                        + (Mathf.PerlinNoise(worldX * 0.048f + warpSeedB + 41f, worldZ * 0.048f + warpSeedA + 19f) - 0.5f) * 8.5f
                        + (Mathf.PerlinNoise(worldX * 0.16f + 53.7f, worldZ * 0.16f + 88.2f) - 0.5f) * 2.4f;

                    int bestIdx = 0;
                    int secondIdx = 1;
                    float bestSq = float.MaxValue;
                    float secondSq = float.MaxValue;

                    for (int s = 0; s < count; s++)
                    {
                        float dx = wx - seeds[s].WorldXZ.x;
                        float dz = wz - seeds[s].WorldXZ.y;
                        float dSq = (dx * dx) + (dz * dz);

                        if (dSq < bestSq)
                        {
                            secondSq = bestSq;
                            secondIdx = bestIdx;
                            bestSq = dSq;
                            bestIdx = s;
                        }
                        else if (dSq < secondSq)
                        {
                            secondSq = dSq;
                            secondIdx = s;
                        }
                    }

                    float edgeDist = (secondSq - bestSq) / (2f * pairDist[bestIdx, secondIdx]);

                    // Base dusty parchment grain
                    float macroPaper = Mathf.PerlinNoise(worldX * 0.025f + 5f, worldZ * 0.025f + 9f);
                    float finePaper = Mathf.PerlinNoise(worldX * 0.28f + 17f, worldZ * 0.28f + 23f);
                    float gritNoise = Mathf.PerlinNoise(worldX * 0.85f + 31f, worldZ * 0.85f + 43f);

                    Color col = Color.Lerp(parchmentWarm, parchmentLight, Mathf.Clamp01(macroPaper * 0.85f + 0.15f));
                    col = Color.Lerp(col, parchmentDeep, Mathf.Clamp01((finePaper - 0.45f) * 0.52f));
                    col = Color.Lerp(col, seeds[bestIdx].StateTint, 0.14f);

                    float grainShift = (gritNoise - 0.5f) * 0.085f;
                    col.r += grainShift;
                    col.g += grainShift * 0.9f;
                    col.b += grainShift * 0.75f;

                    bool diffCountry = seeds[bestIdx].CountryIndex != seeds[secondIdx].CountryIndex;
                    bool diffState = seeds[bestIdx].StateIndex != seeds[secondIdx].StateIndex;

                    if (diffCountry)
                    {
                        // International Barbed-Wire Border (India vs Pakistan)
                        if (edgeDist < 2.1f)
                        {
                            // Subtle crimson hazard band underneath the fence
                            float halo = 1f - Mathf.SmoothStep(0.6f, 2.1f, edgeDist);
                            col = Color.Lerp(col, borderDangerTint, halo * 0.34f);

                            // Orient tangent consistently from India (0) -> Pakistan (1)
                            int aIdx = seeds[bestIdx].CountryIndex == 0 ? bestIdx : secondIdx;
                            int bIdx = aIdx == bestIdx ? secondIdx : bestIdx;
                            Vector2 tangent = pairTangent[aIdx, bIdx];
                            float along = (wx * tangent.x) + (wz * tangent.y);

                            // Twin fence wires (center + secondary parallel strand)
                            float wireDist = Mathf.Min(edgeDist, Mathf.Abs(edgeDist - 0.62f));

                            // Repeating X-shaped barb spikes every 3.0 world units
                            float cycle = Mathf.Repeat(along, 3.0f) - 1.5f;
                            float barbDist = Mathf.Abs(Mathf.Abs(cycle) * 1.1f - edgeDist);
                            bool inBarbRange = edgeDist < 1.50f;
                            float effectiveMetal = inBarbRange ? Mathf.Min(wireDist, barbDist) : wireDist;

                            if (effectiveMetal < 0.26f)
                            {
                                float steelAlpha = 1f - Mathf.SmoothStep(0.12f, 0.26f, effectiveMetal);
                                // Highlight thin barb ridges & wire core with bright steel glint
                                float glint = effectiveMetal < 0.09f ? 0.52f : 0.0f;
                                Color metalColor = Color.Lerp(wireDarkSteel, wireBrightSteel, glint);
                                col = Color.Lerp(col, metalColor, steelAlpha * 0.96f);
                            }
                        }
                    }
                    else if (diffState)
                    {
                        // Distinct State Border (Deep Royal Indigo core + Warm Gold edge)
                        if (edgeDist < 0.72f)
                        {
                            float coreAlpha = 1f - Mathf.SmoothStep(0.42f, 0.72f, edgeDist);
                            col = Color.Lerp(col, stateCoreInk, coreAlpha * 0.92f);
                        }
                        else if (edgeDist < 1.25f)
                        {
                            float trimAlpha = 1f - Mathf.SmoothStep(0.75f, 1.25f, edgeDist);
                            col = Color.Lerp(col, stateEdgeGold, trimAlpha * 0.62f);
                        }
                    }
                    else
                    {
                        // Subtle Sepia-Brown District Border
                        if (edgeDist < 0.38f)
                        {
                            float distAlpha = 1f - Mathf.SmoothStep(0.14f, 0.38f, edgeDist);
                            col = Color.Lerp(col, districtInk, distAlpha * 0.68f);
                        }
                    }

                    // Dark charred edge vignette matching the Mirzapur reference frame
                    float nx = Mathf.Abs((u - 0.5f) * 2f);
                    float ny = Mathf.Abs((v - 0.5f) * 2f);
                    float radial = Mathf.Clamp01(Mathf.Sqrt((nx * nx * 0.85f) + (ny * ny * 0.85f)));
                    float vignette = Mathf.Pow(Mathf.Clamp01((radial - 0.45f) / 0.72f), 1.85f);
                    col = Color.Lerp(col, new Color(0.08f, 0.05f, 0.04f, 1f), vignette * 0.70f);

                    col.a = 1f;
                    pixels[(py * width) + px] = (Color32)col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);

            string directory = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
