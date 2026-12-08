using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Apradh.Campaign.Editor
{
    /// <summary>
    /// Generates a high-resolution (2560x2240) Mirzapur-style parchment map texture driven by real State polygons:
    /// - Playable 8 States rendered in warm ochre/terracotta parchment
    /// - Dark-shaded muted outer territory with a drop shadow along the outer state perimeter
    /// - Bold near-black outer perimeter border, seamless indigo+gold inner state borders, and sepia district lines
    /// - Metallic barbed-wire fence line along the true India-Pakistan international border
    /// </summary>
    public static class CampaignMirzapurMapTextureBuilder
    {
        public struct StatePolygonSpec
        {
            public int StateIndex;
            public int CountryIndex; // 0 = India, 1 = Pakistan
            public Color StateTint;
            public Vector2[] VerticesXZ;
        }

        public struct DistrictSeed
        {
            public Vector2 WorldXZ;
            public int StateIndex;
        }

        private struct EdgeSegment
        {
            public Vector2 A;
            public Vector2 B;
            public Vector2 Tangent;
            public Vector2 OutwardNormal;
            public float LengthSq;
        }

        public static bool IsPointInPolygon(Vector2 p, Vector2[] poly)
        {
            if (poly == null || poly.Length < 3)
            {
                return false;
            }

            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 pi = poly[i];
                Vector2 pj = poly[j];
                bool intersect = ((pi.y > p.y) != (pj.y > p.y)) &&
                                 (p.x < ((pj.x - pi.x) * (p.y - pi.y) / ((pj.y - pi.y) + 1e-6f)) + pi.x);
                if (intersect)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        public static float MinDistanceToPolygonEdges(Vector2 p, Vector2[] poly)
        {
            if (poly == null || poly.Length < 2)
            {
                return float.MaxValue;
            }

            float minDistSq = float.MaxValue;
            int n = poly.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % n];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 1e-6f) continue;

                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                Vector2 closest = a + (ab * t);
                float dSq = (p - closest).sqrMagnitude;
                if (dSq < minDistSq)
                {
                    minDistSq = dSq;
                }
            }

            return Mathf.Sqrt(minDistSq);
        }

        public static Texture2D GenerateAndSaveTexture(
            string assetPath,
            Vector2 mapSizeXZ,
            IReadOnlyList<StatePolygonSpec> states,
            IReadOnlyList<DistrictSeed> seeds,
            int seed,
            float worldScale = 4.0f,
            int width = 2560,
            int height = 2240)
        {
            if (states == null || states.Count == 0 || seeds == null || seeds.Count == 0)
            {
                return null;
            }

            float detailScale = Mathf.Lerp(1f, Mathf.Max(1f, worldScale), 0.65f);
            float seamSearchRadius = 1.85f * worldScale;

            int stateCount = states.Count;
            EdgeSegment[][] edgesByState = new EdgeSegment[stateCount][];
            Rect[] boundsByState = new Rect[stateCount];
            List<int>[] seedIndicesByState = new List<int>[stateCount];

            for (int s = 0; s < stateCount; s++)
            {
                seedIndicesByState[s] = new List<int>();
                edgesByState[s] = BuildEdgeSegments(states[s].VerticesXZ, out boundsByState[s]);
            }

            for (int i = 0; i < seeds.Count; i++)
            {
                int st = seeds[i].StateIndex;
                if (st >= 0 && st < stateCount)
                {
                    seedIndicesByState[st].Add(i);
                }
            }

            int seedCount = seeds.Count;
            float[,] pairDist = new float[seedCount, seedCount];
            for (int i = 0; i < seedCount; i++)
            {
                for (int j = 0; j < seedCount; j++)
                {
                    pairDist[i, j] = Mathf.Max(0.01f, Vector2.Distance(seeds[i].WorldXZ, seeds[j].WorldXZ));
                }
            }

            float halfW = mapSizeXZ.x * 0.5f;
            float halfH = mapSizeXZ.y * 0.5f;
            float warpA = (seed % 997) * 0.37f + 13.5f;
            float warpB = ((seed * 31) % 991) * 0.41f + 59.2f;
            float noiseScale = 1f / Mathf.Max(1f, worldScale);

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            Color32[] pixels = new Color32[width * height];

            Color parchmentLight = new Color(0.86f, 0.68f, 0.49f, 1f);
            Color parchmentWarm = new Color(0.76f, 0.54f, 0.36f, 1f);
            Color parchmentDeep = new Color(0.56f, 0.35f, 0.22f, 1f);
            Color outerDarkShade = new Color(0.20f, 0.14f, 0.11f, 1f);
            Color dropShadowBlack = new Color(0.04f, 0.03f, 0.03f, 1f);
            Color seaDarkTint = new Color(0.15f, 0.22f, 0.26f, 1f);

            Color districtInk = new Color(0.32f, 0.20f, 0.13f, 1f);
            Color stateCoreInk = new Color(0.05f, 0.04f, 0.04f, 1f);
            Color outerStateBlackInk = new Color(0.04f, 0.03f, 0.03f, 1f);
            Color wireDarkSteel = new Color(0.10f, 0.11f, 0.13f, 1f);
            Color wireBrightSteel = new Color(0.82f, 0.86f, 0.90f, 1f);
            Color borderDangerTint = new Color(0.56f, 0.10f, 0.08f, 1f);

            float shadowWidth = 8.0f * detailScale;
            float outerRimWidth = 0.72f * detailScale;
            float stateCoreWidth = 0.55f * detailScale;
            float districtWidth = 0.42f * detailScale;
            float countryZoneWidth = 2.4f * detailScale;

            for (int py = 0; py < height; py++)
            {
                float v = (py + 0.5f) / height;
                float worldZ = Mathf.Lerp(-halfH, halfH, v);

                for (int px = 0; px < width; px++)
                {
                    float u = (px + 0.5f) / width;
                    float worldX = Mathf.Lerp(-halfW, halfW, u);

                    float nxCoord = worldX * noiseScale;
                    float nzCoord = worldZ * noiseScale;

                    float wx = worldX
                        + (Mathf.PerlinNoise(nxCoord * 0.07f + warpA, nzCoord * 0.07f + warpB) - 0.5f) * (1.0f * worldScale)
                        + (Mathf.PerlinNoise(nxCoord * 0.22f + 7.1f, nzCoord * 0.22f + 3.4f) - 0.5f) * (0.4f * worldScale);

                    float wz = worldZ
                        + (Mathf.PerlinNoise(nxCoord * 0.07f + warpB + 41f, nzCoord * 0.07f + warpA + 19f) - 0.5f) * (1.0f * worldScale)
                        + (Mathf.PerlinNoise(nxCoord * 0.22f + 53.7f, nzCoord * 0.22f + 88.2f) - 0.5f) * (0.4f * worldScale);

                    Vector2 wp = new Vector2(wx, wz);

                    float macroPaper = Mathf.PerlinNoise(nxCoord * 0.028f + 5f, nzCoord * 0.028f + 9f);
                    float finePaper = Mathf.PerlinNoise(nxCoord * 0.28f + 17f, nzCoord * 0.28f + 23f);
                    float gritNoise = Mathf.PerlinNoise(nxCoord * 0.90f + 31f, nzCoord * 0.90f + 43f);

                    Color col = Color.Lerp(parchmentWarm, parchmentLight, Mathf.Clamp01(macroPaper * 0.85f + 0.15f));
                    col = Color.Lerp(col, parchmentDeep, Mathf.Clamp01((finePaper - 0.45f) * 0.52f));

                    int stateIdx = FindContainingState(wp, states, boundsByState);

                    if (stateIdx < 0)
                    {
                        float bestDist = float.MaxValue;
                        float secondDist = float.MaxValue;
                        int bestState = -1;
                        int secondState = -1;
                        EdgeSegment bestSeg = default;

                        float bestInDist = float.MaxValue;
                        float bestPkDist = float.MaxValue;
                        EdgeSegment bestInSeg = default;

                        float searchPad = Mathf.Max(shadowWidth, seamSearchRadius);

                        for (int s = 0; s < stateCount; s++)
                        {
                            Rect expanded = Rect.MinMaxRect(
                                boundsByState[s].xMin - searchPad,
                                boundsByState[s].yMin - searchPad,
                                boundsByState[s].xMax + searchPad,
                                boundsByState[s].yMax + searchPad);
                            if (!expanded.Contains(wp)) continue;

                            FindClosestEdge(wp, edgesByState[s], out float d, out _, out EdgeSegment seg);
                            if (d < bestDist)
                            {
                                secondDist = bestDist;
                                secondState = bestState;
                                bestDist = d;
                                bestState = s;
                                bestSeg = seg;
                            }
                            else if (d < secondDist)
                            {
                                secondDist = d;
                                secondState = s;
                            }

                            if (states[s].CountryIndex == 0 && d < bestInDist)
                            {
                                bestInDist = d;
                                bestInSeg = seg;
                            }
                            else if (states[s].CountryIndex == 1 && d < bestPkDist)
                            {
                                bestPkDist = d;
                            }
                        }

                        if (bestInDist < seamSearchRadius && bestPkDist < seamSearchRadius)
                        {
                            // GeoJSON seam along the India-Pakistan international border
                            float wireCenterDist = Mathf.Min(bestInDist, bestPkDist);
                            col = Color.Lerp(col, states[bestState >= 0 ? bestState : 0].StateTint, 0.18f);
                            float halo = 1f - SmoothRange01(countryZoneWidth * 0.25f, countryZoneWidth, wireCenterDist);
                            col = Color.Lerp(col, borderDangerTint, halo * 0.38f);
                            DrawBarbedWirePixel(ref col, wp, wireCenterDist, bestInSeg.Tangent, detailScale, wireDarkSteel, wireBrightSteel);
                        }
                        else if (bestState >= 0 && secondState >= 0 && bestDist < seamSearchRadius && secondDist < seamSearchRadius)
                        {
                            // GeoJSON simplification wedge between two states of the SAME country -> render clean State Border
                            col = Color.Lerp(col, states[bestState].StateTint, 0.18f);
                            float seamEdge = Mathf.Min(bestDist, secondDist);
                            if (seamEdge < stateCoreWidth)
                            {
                                float coreAlpha = 1f - SmoothRange01(stateCoreWidth * 0.55f, stateCoreWidth, seamEdge);
                                col = Color.Lerp(col, stateCoreInk, coreAlpha * 0.95f);
                            }
                        }
                        else
                        {
                            // True outer non-playable territory with dark shade, drop shadow, and black outer border
                            col = Color.Lerp(col, outerDarkShade, 0.80f);

                            if (wx < -56f * worldScale && wz < -72f * worldScale)
                            {
                                float seaBlend = Mathf.Clamp01(((-72f * worldScale) - wz) * (0.045f / worldScale))
                                               * Mathf.Clamp01(((-56f * worldScale) - wx) * (0.03f / worldScale));
                                col = Color.Lerp(col, seaDarkTint, seaBlend * 0.68f);
                            }

                            if (bestDist < shadowWidth)
                            {
                                float shadowT = 1f - Mathf.Clamp01(bestDist / shadowWidth);
                                col = Color.Lerp(col, dropShadowBlack, Mathf.Pow(shadowT, 1.55f) * 0.78f);
                            }

                            if (bestDist < outerRimWidth)
                            {
                                float rimAlpha = 1f - SmoothRange01(outerRimWidth * 0.45f, outerRimWidth, bestDist);
                                col = Color.Lerp(col, outerStateBlackInk, rimAlpha * 0.96f);
                            }
                        }
                    }
                    else
                    {
                        col = Color.Lerp(col, states[stateIdx].StateTint, 0.18f);

                        // 1. In-State District Voronoi Border
                        List<int> stateSeeds = seedIndicesByState[stateIdx];
                        if (stateSeeds.Count >= 2)
                        {
                            int bestSeed = stateSeeds[0];
                            int secondSeed = stateSeeds[1];
                            float bestSq = float.MaxValue;
                            float secondSq = float.MaxValue;

                            float dwx = wx + (Mathf.PerlinNoise(nxCoord * 0.09f + 11f, nzCoord * 0.09f + 29f) - 0.5f) * (3.6f * worldScale);
                            float dwz = wz + (Mathf.PerlinNoise(nxCoord * 0.09f + 67f, nzCoord * 0.09f + 13f) - 0.5f) * (3.6f * worldScale);

                            for (int i = 0; i < stateSeeds.Count; i++)
                            {
                                int sIdx = stateSeeds[i];
                                float dx = dwx - seeds[sIdx].WorldXZ.x;
                                float dz = dwz - seeds[sIdx].WorldXZ.y;
                                float dSq = (dx * dx) + (dz * dz);
                                if (dSq < bestSq)
                                {
                                    secondSq = bestSq;
                                    secondSeed = bestSeed;
                                    bestSq = dSq;
                                    bestSeed = sIdx;
                                }
                                else if (dSq < secondSq)
                                {
                                    secondSq = dSq;
                                    secondSeed = sIdx;
                                }
                            }

                            float districtEdgeDist = (secondSq - bestSq) / (2f * pairDist[bestSeed, secondSeed]);
                            if (districtEdgeDist < districtWidth)
                            {
                                float alpha = 1f - SmoothRange01(districtWidth * 0.35f, districtWidth, districtEdgeDist);
                                col = Color.Lerp(col, districtInk, alpha * 0.68f);
                            }
                        }

                        // 2. State Border, Black Outer State Rim, & International Barbed-Wire Border
                        EdgeSegment[] edges = edgesByState[stateIdx];
                        FindClosestEdge(wp, edges, out float edgeDist, out Vector2 closestPt, out EdgeSegment closestSeg);

                        if (edgeDist < countryZoneWidth)
                        {
                            // Check distance from closestPt to ALL other state polygons so GeoJSON simplification
                            // gaps never misclassify an internal state border as a black outer border.
                            int neighborState = FindClosestNeighborStateNearBorder(
                                closestPt,
                                stateIdx,
                                seamSearchRadius,
                                states,
                                edgesByState,
                                boundsByState);

                            bool isCountryBorder = neighborState >= 0 &&
                                                   states[neighborState].CountryIndex != states[stateIdx].CountryIndex;
                            bool isStateBorder = neighborState >= 0 && !isCountryBorder;

                            if (isCountryBorder)
                            {
                                float halo = 1f - SmoothRange01(countryZoneWidth * 0.25f, countryZoneWidth, edgeDist);
                                col = Color.Lerp(col, borderDangerTint, halo * 0.38f);
                                DrawBarbedWirePixel(ref col, wp, edgeDist, closestSeg.Tangent, detailScale, wireDarkSteel, wireBrightSteel);
                            }
                            else if (isStateBorder)
                            {
                                if (edgeDist < stateCoreWidth)
                                {
                                    float coreAlpha = 1f - SmoothRange01(stateCoreWidth * 0.55f, stateCoreWidth, edgeDist);
                                    col = Color.Lerp(col, stateCoreInk, coreAlpha * 0.95f);
                                }
                            }
                            else
                            {
                                // True outer perimeter of the 8-state region -> bold black ink + subtle inner shadow
                                if (edgeDist < outerRimWidth)
                                {
                                    float rimAlpha = 1f - SmoothRange01(outerRimWidth * 0.45f, outerRimWidth, edgeDist);
                                    col = Color.Lerp(col, outerStateBlackInk, rimAlpha * 0.96f);
                                }
                                else if (edgeDist < outerRimWidth * 2.1f)
                                {
                                    float innerShade = 1f - SmoothRange01(outerRimWidth, outerRimWidth * 2.1f, edgeDist);
                                    col = Color.Lerp(col, dropShadowBlack, innerShade * 0.26f);
                                }
                            }
                        }
                    }

                    // Paper grit & charred map corner vignette
                    float grainShift = (gritNoise - 0.5f) * 0.075f;
                    col.r += grainShift;
                    col.g += grainShift * 0.9f;
                    col.b += grainShift * 0.75f;

                    float nx = Mathf.Abs((u - 0.5f) * 2f);
                    float ny = Mathf.Abs((v - 0.5f) * 2f);
                    float radial = Mathf.Clamp01(Mathf.Sqrt((nx * nx * 0.85f) + (ny * ny * 0.85f)));
                    float vignette = Mathf.Pow(Mathf.Clamp01((radial - 0.52f) / 0.68f), 1.85f);
                    col = Color.Lerp(col, new Color(0.06f, 0.04f, 0.03f, 1f), vignette * 0.70f);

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
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static int FindClosestNeighborStateNearBorder(
            Vector2 borderPoint,
            int currentState,
            float maxSearchRadius,
            IReadOnlyList<StatePolygonSpec> states,
            EdgeSegment[][] edgesByState,
            Rect[] boundsByState)
        {
            int bestOtherCountry = -1;
            float bestOtherCountryDist = maxSearchRadius;
            int bestSameCountry = -1;
            float bestSameCountryDist = maxSearchRadius;

            int currentCountry = states[currentState].CountryIndex;

            for (int s = 0; s < states.Count; s++)
            {
                if (s == currentState) continue;

                Rect expanded = Rect.MinMaxRect(
                    boundsByState[s].xMin - maxSearchRadius,
                    boundsByState[s].yMin - maxSearchRadius,
                    boundsByState[s].xMax + maxSearchRadius,
                    boundsByState[s].yMax + maxSearchRadius);
                if (!expanded.Contains(borderPoint)) continue;

                FindClosestEdge(borderPoint, edgesByState[s], out float d, out _, out _);
                if (states[s].CountryIndex != currentCountry)
                {
                    if (d < bestOtherCountryDist)
                    {
                        bestOtherCountryDist = d;
                        bestOtherCountry = s;
                    }
                }
                else
                {
                    if (d < bestSameCountryDist)
                    {
                        bestSameCountryDist = d;
                        bestSameCountry = s;
                    }
                }
            }

            return bestOtherCountry >= 0 ? bestOtherCountry : bestSameCountry;
        }

        private static void DrawBarbedWirePixel(
            ref Color col,
            Vector2 wp,
            float edgeDist,
            Vector2 tangent,
            float detailScale,
            Color darkSteel,
            Color brightSteel)
        {
            float along = Vector2.Dot(wp, tangent);
            float wireOffset = 0.62f * detailScale;
            float wireDist = Mathf.Min(edgeDist, Mathf.Abs(edgeDist - wireOffset));

            float barbPeriod = 3.0f * detailScale;
            float cycle = Mathf.Repeat(along, barbPeriod) - (barbPeriod * 0.5f);
            float barbDist = Mathf.Abs(Mathf.Abs(cycle) * 1.1f - edgeDist);

            float barbReach = 1.55f * detailScale;
            float metalDist = edgeDist < barbReach ? Mathf.Min(wireDist, barbDist) : wireDist;

            float metalThickness = 0.27f * detailScale;
            if (metalDist < metalThickness)
            {
                float steelAlpha = 1f - SmoothRange01(metalThickness * 0.42f, metalThickness, metalDist);
                float glint = metalDist < (metalThickness * 0.35f) ? 0.55f : 0f;
                Color metal = Color.Lerp(darkSteel, brightSteel, glint);
                col = Color.Lerp(col, metal, steelAlpha * 0.97f);
            }
        }

        private static float SmoothRange01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - (2f * t));
        }

        private static int FindContainingState(Vector2 p, IReadOnlyList<StatePolygonSpec> states, Rect[] boundsByState)
        {
            int bestState = -1;
            float bestArea = float.MaxValue;

            for (int s = 0; s < states.Count; s++)
            {
                Rect b = boundsByState[s];
                if (!b.Contains(p))
                {
                    continue;
                }

                if (IsPointInPolygon(p, states[s].VerticesXZ))
                {
                    float area = b.width * b.height;
                    if (area < bestArea)
                    {
                        bestArea = area;
                        bestState = s;
                    }
                }
            }
            return bestState;
        }

        private static EdgeSegment[] BuildEdgeSegments(Vector2[] verts, out Rect bounds)
        {
            int n = verts != null ? verts.Length : 0;
            EdgeSegment[] segs = new EdgeSegment[n];
            if (n == 0)
            {
                bounds = Rect.zero;
                return segs;
            }

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < n; i++)
            {
                Vector2 a = verts[i];
                Vector2 b = verts[(i + 1) % n];

                if (a.x < minX) minX = a.x;
                if (a.y < minY) minY = a.y;
                if (a.x > maxX) maxX = a.x;
                if (a.y > maxY) maxY = a.y;

                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float len = Mathf.Max(0.001f, Mathf.Sqrt(lenSq));
                Vector2 tangent = ab / len;

                segs[i] = new EdgeSegment
                {
                    A = a,
                    B = b,
                    Tangent = tangent,
                    OutwardNormal = new Vector2(tangent.y, -tangent.x),
                    LengthSq = Mathf.Max(1e-5f, lenSq)
                };
            }

            bounds = Rect.MinMaxRect(minX - 0.1f, minY - 0.1f, maxX + 0.1f, maxY + 0.1f);
            return segs;
        }

        private static void FindClosestEdge(
            Vector2 p,
            EdgeSegment[] edges,
            out float minDist,
            out Vector2 closestPt,
            out EdgeSegment closestSeg)
        {
            float minDistSq = float.MaxValue;
            closestPt = p;
            closestSeg = default;

            for (int i = 0; i < edges.Length; i++)
            {
                EdgeSegment seg = edges[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - seg.A, seg.B - seg.A) / seg.LengthSq);
                Vector2 candidate = seg.A + ((seg.B - seg.A) * t);
                float dSq = (p - candidate).sqrMagnitude;
                if (dSq < minDistSq)
                {
                    minDistSq = dSq;
                    closestPt = candidate;
                    closestSeg = seg;
                }
            }

            minDist = Mathf.Sqrt(minDistSq);
        }
    }
}
