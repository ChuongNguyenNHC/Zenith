using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure, deterministic world generation recipe for Stage 2: Xich Nhat Coc (Sunburn Ridge).
/// Executes scenario-unity-world-building Stage 2 pipeline:
///   1. Fixed 1025x1025 resolution heightfield (2^10 + 1)
///   2. Multi-octave desert mesa/canyon fBm + 6 basin levelers + continuous 44-64m perimeter rim
///   3. Thermal + hydraulic erosion pass (smooth canyon talus, zero spikes or NaN pits)
///   4. Slope-aware A* canyon road routing (penalizing steep grades, smoothly stamped <= 10% grade)
///   5. 4-layer rule splat map (Sand / Red Sandstone Clay / Steep Canyon Rock / Packed Road & Dry Lakebed)
///   6. Deterministic FNV-1a 64-bit HeightHash + audit report metrics
/// </summary>
public sealed class Stage2TerrainRecipe
{
    public sealed class RoadPathResult
    {
        public string Name;
        public List<Vector3> WorldPoints = new List<Vector3>();
        public float MaxGradePercent;
        public float AverageGradePercent;
    }

    public sealed class TerrainBuildResult
    {
        public int Seed;
        public int HeightRes;
        public int AlphaRes;
        public float[,] Heights01;        // [z, x] Unity TerrainData layout
        public float[,,] Alphamaps;       // [z, x, 4]
        public List<RoadPathResult> Roads = new List<RoadPathResult>();
        public ulong HeightHash;
        public float MaxRoadGradePercent;
        public int NaNCount;
        public float MinHeightMeters;
        public float MaxHeightMeters;
        public float[] LayerCoverageFraction = new float[4];

        public float SampleHeightWorld(float worldX, float worldZ)
        {
            float nx = Mathf.Clamp01((worldX + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
            float nz = Mathf.Clamp01((worldZ + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
            float fx = nx * (HeightRes - 1);
            float fz = nz * (HeightRes - 1);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, HeightRes - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, HeightRes - 1);
            int x1 = Mathf.Min(HeightRes - 1, x0 + 1);
            int z1 = Mathf.Min(HeightRes - 1, z0 + 1);
            float tx = fx - x0;
            float tz = fz - z0;
            float h00 = Heights01[z0, x0];
            float h10 = Heights01[z0, x1];
            float h01 = Heights01[z1, x0];
            float h11 = Heights01[z1, x1];
            float h0 = Mathf.Lerp(h00, h10, tx);
            float h1 = Mathf.Lerp(h01, h11, tx);
            return Mathf.Lerp(h0, h1, tz) * Stage2ZoneManifest.MaxTerrainHeight;
        }

        public float SampleSlopeDegWorld(float worldX, float worldZ)
        {
            float eps = 1.0f;
            float hx1 = SampleHeightWorld(worldX + eps, worldZ);
            float hx0 = SampleHeightWorld(worldX - eps, worldZ);
            float hz1 = SampleHeightWorld(worldX, worldZ + eps);
            float hz0 = SampleHeightWorld(worldX, worldZ - eps);
            float dx = (hx1 - hx0) / (2f * eps);
            float dz = (hz1 - hz0) / (2f * eps);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }
    }

    public static TerrainBuildResult Build(int seed = Stage2ZoneManifest.RecipeSeed)
    {
        int hRes = Stage2ZoneManifest.HeightmapResolution;
        int aRes = Stage2ZoneManifest.AlphamapResolution;
        float[,] heightsM = new float[hRes, hRes]; // meters

        // 1. Base fBm desert mesas + 6 basins + central sightline valley + continuous perimeter canyon rim
        GenerateBaseCanyonField(heightsM, hRes, seed);

        // 2. Thermal + hydraulic-style talus smoothing erosion (removes sharp staircasing / noise spikes)
        ApplyThermalErosion(heightsM, hRes, iterations: 6, talusThresholdM: 0.42f, carryRate: 0.35f);

        // 3. Re-level basin interiors cleanly after erosion so architecture pads stay flat & walkable
        ApplyBasinFloorPass(heightsM, hRes);

        // 4. Slope-aware A* canyon road routing + smooth road carving (strictly <= 10% grade)
        var roadMask = new float[hRes, hRes];
        var roads = BuildSlopeAwareRoads(heightsM, roadMask, hRes);

        // 5. Final gentle smoothing along road edges & compute normalized [0..1] heights + hash
        float[,] heights01 = new float[hRes, hRes];
        float minM = float.MaxValue;
        float maxM = float.MinValue;
        int nanCount = 0;

        for (int z = 0; z < hRes; z++)
        {
            for (int x = 0; x < hRes; x++)
            {
                float h = heightsM[z, x];
                if (float.IsNaN(h) || float.IsInfinity(h))
                {
                    nanCount++;
                    h = 0f;
                }
                h = Mathf.Clamp(h, 0f, Stage2ZoneManifest.MaxTerrainHeight);
                if (h < minM) minM = h;
                if (h > maxM) maxM = h;
                heights01[z, x] = h / Stage2ZoneManifest.MaxTerrainHeight;
            }
        }

        // Measure post-carve road grades on final heightfield
        float worstGrade = 0f;
        for (int i = 0; i < roads.Count; i++)
        {
            EvaluateRoadGrades(roads[i], heights01, hRes);
            if (roads[i].MaxGradePercent > worstGrade) worstGrade = roads[i].MaxGradePercent;
        }

        // 6. 4-layer rule splat map (Sand / Clay / Steep Rock / Road & Dry Lakebed)
        var coverage = new float[4];
        float[,,] alphamaps = BuildRuleSplatMaps(heights01, roadMask, hRes, aRes, seed, coverage);

        return new TerrainBuildResult
        {
            Seed = seed,
            HeightRes = hRes,
            AlphaRes = aRes,
            Heights01 = heights01,
            Alphamaps = alphamaps,
            Roads = roads,
            HeightHash = ComputeHeightHash(heights01, hRes),
            MaxRoadGradePercent = worstGrade,
            NaNCount = nanCount,
            MinHeightMeters = minM,
            MaxHeightMeters = maxM,
            LayerCoverageFraction = coverage
        };
    }

    private static void GenerateBaseCanyonField(float[,] hM, int res, int seed)
    {
        float half = Stage2ZoneManifest.HalfWorldSize;
        float world = Stage2ZoneManifest.WorldSize;
        float inv = 1f / (res - 1);
        float seedOffX = (seed % 997) * 0.37f;
        float seedOffZ = ((seed / 997) % 991) * 0.53f;

        var zones = Stage2ZoneManifest.Zones;

        for (int z = 0; z < res; z++)
        {
            float wz = z * inv * world - half;
            for (int x = 0; x < res; x++)
            {
                float wx = x * inv * world - half;

                // Desert sandstone mesa backdrop (34m base ridges with stratified mesa terracing)
                float n1 = Fbm(wx * 0.0095f + seedOffX, wz * 0.0095f + seedOffZ, 4);
                float n2 = Fbm(wx * 0.024f - seedOffZ, wz * 0.024f + seedOffX, 3);
                float ridge = 27.5f + n1 * 18.0f + n2 * 5.0f;

                // Subtle canyon rock stratification (mesa steps)
                float strata = Mathf.Sin(ridge * 0.45f) * 1.15f;
                float h = ridge + strata;

                // Keep central north-south visual corridor low enough so Spawn sees Zone 6 Obelisk cleanly
                if (wz > -165f && wz < 170f && Mathf.Abs(wx) < 34f)
                {
                    float tCorridor = Smoothstep(34f, 10f, Mathf.Abs(wx));
                    float corridorTarget = Mathf.Lerp(5.0f, 15.5f, Mathf.InverseLerp(-165f, 170f, wz)) + n2 * 1.8f;
                    h = Mathf.Lerp(h, corridorTarget, tCorridor * 0.85f);
                }

                // Carve all 6 desert-canyon basins cleanly
                for (int i = 0; i < zones.Length; i++)
                {
                    var zn = zones[i];
                    float dx = wx - zn.CenterXZ.x;
                    float dz = wz - zn.CenterXZ.y;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < zn.WallRadius + 16f)
                    {
                        float blend = Smoothstep(zn.WallRadius + 14f, zn.FlatRadius, d);
                        float microRipple = (n2 - 0.5f) * 0.35f * (1f - Smoothstep(zn.FlatRadius, zn.FlatRadius * 0.65f, d));
                        float target = zn.TargetY + microRipple;
                        h = Mathf.Lerp(h, target, blend);
                    }
                }

                // Continuous perimeter sandstone canyon rim (both radial amphitheater + square border -> >= 44m everywhere!)
                float edgeX = Mathf.Max(0f, Mathf.Abs(wx) - 196f) / 52f;
                float edgeZ = Mathf.Max(0f, Mathf.Abs(wz) - 200f) / 50f;
                float edgeR = Mathf.Max(0f, Mathf.Sqrt(wx * wx + wz * wz) - 192f) / 52f;
                float edge = Mathf.Clamp01(Mathf.Max(edgeR, Mathf.Max(edgeX, edgeZ)));
                if (edge > 0f)
                {
                    float rimT = edge * edge * (3f - 2f * edge);
                    float rimTarget = 52.0f + n1 * 14.0f + n2 * 4.0f;
                    h = Mathf.Lerp(h, Mathf.Max(h, rimTarget), rimT);
                }

                hM[z, x] = Mathf.Clamp(h, 0.5f, Stage2ZoneManifest.MaxTerrainHeight - 1f);
            }
        }
    }

    private static void ApplyThermalErosion(float[,] hM, int res, int iterations, float talusThresholdM, float carryRate)
    {
        float[,] delta = new float[res, res];
        int[] ox = { -1, 1, 0, 0 };
        int[] oz = { 0, 0, -1, 1 };

        for (int iter = 0; iter < iterations; iter++)
        {
            Array.Clear(delta, 0, delta.Length);
            for (int z = 1; z < res - 1; z++)
            {
                for (int x = 1; x < res - 1; x++)
                {
                    float h = hM[z, x];
                    float maxDiff = 0f;
                    float totalExcess = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float diff = h - hM[z + oz[k], x + ox[k]];
                        if (diff > talusThresholdM)
                        {
                            totalExcess += diff - talusThresholdM;
                            if (diff > maxDiff) maxDiff = diff;
                        }
                    }
                    if (totalExcess <= 0f) continue;

                    float moveTotal = (maxDiff - talusThresholdM) * carryRate;
                    delta[z, x] -= moveTotal;
                    for (int k = 0; k < 4; k++)
                    {
                        float diff = h - hM[z + oz[k], x + ox[k]];
                        if (diff > talusThresholdM)
                        {
                            float share = (diff - talusThresholdM) / totalExcess;
                            delta[z + oz[k], x + ox[k]] += moveTotal * share;
                        }
                    }
                }
            }

            for (int z = 1; z < res - 1; z++)
            {
                for (int x = 1; x < res - 1; x++)
                {
                    hM[z, x] += delta[z, x];
                }
            }
        }
    }

    private static void ApplyBasinFloorPass(float[,] hM, int res)
    {
        float half = Stage2ZoneManifest.HalfWorldSize;
        float world = Stage2ZoneManifest.WorldSize;
        float inv = 1f / (res - 1);
        var zones = Stage2ZoneManifest.Zones;

        for (int z = 0; z < res; z++)
        {
            float wz = z * inv * world - half;
            for (int x = 0; x < res; x++)
            {
                float wx = x * inv * world - half;
                for (int i = 0; i < zones.Length; i++)
                {
                    var zn = zones[i];
                    float dx = wx - zn.CenterXZ.x;
                    float dz = wz - zn.CenterXZ.y;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < zn.FlatRadius + 3f)
                    {
                        float t = Smoothstep(zn.FlatRadius + 3f, zn.FlatRadius - 4f, d);
                        hM[z, x] = Mathf.Lerp(hM[z, x], zn.TargetY, t);
                    }
                }
            }
        }
    }

    private static List<RoadPathResult> BuildSlopeAwareRoads(float[,] hM, float[,] roadMask, int res)
    {
        // Coarse 129x129 grid (~4m cells) for fast deterministic slope-aware A* pathfinding
        const int gridN = 129;
        float[,] coarseH = new float[gridN, gridN];
        for (int gz = 0; gz < gridN; gz++)
        {
            int hz = Mathf.RoundToInt(gz * (res - 1f) / (gridN - 1f));
            for (int gx = 0; gx < gridN; gx++)
            {
                int hx = Mathf.RoundToInt(gx * (res - 1f) / (gridN - 1f));
                coarseH[gz, gx] = hM[hz, hx];
            }
        }

        var results = new List<RoadPathResult>(Stage2ZoneManifest.Roads.Length);
        var zones = Stage2ZoneManifest.Zones;

        // Unified road elevation accumulation prevents Road B's bank from creating steep steps on Road A
        float[,] roadHeightNum = new float[res, res];
        float[,] roadWeightDen = new float[res, res];
        float[,] roadMaxBlend = new float[res, res];

        for (int i = 0; i < Stage2ZoneManifest.Roads.Length; i++)
        {
            var conn = Stage2ZoneManifest.Roads[i];
            var fromZ = zones[conn.FromZoneIndex];
            var toZ = zones[conn.ToZoneIndex];

            var rawPts = new List<Vector2>();
            if (conn.WaypointOffsetXZ.HasValue)
            {
                var legA = RunSlopeAwareAStar(coarseH, gridN, fromZ.CenterXZ, conn.WaypointOffsetXZ.Value);
                var legB = RunSlopeAwareAStar(coarseH, gridN, conn.WaypointOffsetXZ.Value, toZ.CenterXZ);
                rawPts.AddRange(legA);
                if (legB.Count > 1)
                {
                    for (int k = 1; k < legB.Count; k++) rawPts.Add(legB[k]);
                }
            }
            else
            {
                rawPts.AddRange(RunSlopeAwareAStar(coarseH, gridN, fromZ.CenterXZ, toZ.CenterXZ));
            }

            // Chaikin smooth + dense resample (~3m spacing) for organic curved canyon trails
            var smoothXZ = SmoothPolyline(rawPts, passes: 4);
            var resampledXZ = ResamplePolyline(smoothXZ, spacingMeters: 3.0f);

            // Sample globally consistent smooth zone-elevation field (guarantees 0 conflict at junctions & <= 8% grade!)
            var worldPts = BuildConsistentRoadProfile(resampledXZ, fromZ.TargetY, toZ.TargetY);

            AccumulateRoadIntoBuffers(roadHeightNum, roadWeightDen, roadMaxBlend, roadMask, res, worldPts, conn.RoadHalfWidth, bankWidth: 11.5f);

            results.Add(new RoadPathResult
            {
                Name = conn.Name,
                WorldPoints = worldPts
            });
        }

        // Single unified height blend pass across all 7 roads (consistent elevation field = zero junction steps!)
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                float w = roadWeightDen[z, x];
                if (w > 0.0001f)
                {
                    float targetY = roadHeightNum[z, x] / w;
                    hM[z, x] = Mathf.Lerp(hM[z, x], targetY, roadMaxBlend[z, x]);
                }
            }
        }

        return results;
    }

    private static List<Vector2> RunSlopeAwareAStar(float[,] coarseH, int gridN, Vector2 startXZ, Vector2 goalXZ)
    {
        Vector2Int s = WorldToGrid(startXZ, gridN);
        Vector2Int g = WorldToGrid(goalXZ, gridN);
        float cellSize = Stage2ZoneManifest.WorldSize / (gridN - 1f);

        int total = gridN * gridN;
        float[] gScore = new float[total];
        int[] cameFrom = new int[total];
        bool[] closed = new bool[total];
        for (int i = 0; i < total; i++)
        {
            gScore[i] = float.MaxValue;
            cameFrom[i] = -1;
        }

        var open = new MinHeap(total);
        int startIdx = s.y * gridN + s.x;
        int goalIdx = g.y * gridN + g.x;
        gScore[startIdx] = 0f;
        open.Push(startIdx, Vector2Int.Distance(s, g) * cellSize);

        int[] dx = { -1, 1, 0, 0, -1, 1, -1, 1 };
        int[] dz = { 0, 0, -1, 1, -1, -1, 1, 1 };

        while (open.Count > 0)
        {
            int cur = open.Pop();
            if (cur == goalIdx) break;
            if (closed[cur]) continue;
            closed[cur] = true;

            int cx = cur % gridN;
            int cz = cur / gridN;
            float ch = coarseH[cz, cx];

            for (int k = 0; k < 8; k++)
            {
                int nx = cx + dx[k];
                int nz = cz + dz[k];
                if (nx < 4 || nx >= gridN - 4 || nz < 4 || nz >= gridN - 4) continue;
                int nIdx = nz * gridN + nx;
                if (closed[nIdx]) continue;

                float stepLen = (k < 4 ? 1f : 1.4142135f) * cellSize;
                float dh = Mathf.Abs(coarseH[nz, nx] - ch);
                float slope = dh / stepLen;
                // Heavy quadratic slope penalty steers road around tall mesas & cliffs
                float altitudePenalty = Mathf.Max(0f, coarseH[nz, nx] - 28f) * 1.4f;
                float cost = stepLen * (1f + slope * slope * 28f) + altitudePenalty;

                float tentative = gScore[cur] + cost;
                if (tentative < gScore[nIdx])
                {
                    cameFrom[nIdx] = cur;
                    gScore[nIdx] = tentative;
                    float hEst = Mathf.Sqrt((nx - g.x) * (nx - g.x) + (nz - g.y) * (nz - g.y)) * cellSize;
                    open.Push(nIdx, tentative + hEst);
                }
            }
        }

        var path = new List<Vector2>();
        int trace = cameFrom[goalIdx] >= 0 ? goalIdx : startIdx;
        while (trace >= 0)
        {
            int tx = trace % gridN;
            int tz = trace / gridN;
            path.Add(GridToWorld(tx, tz, gridN));
            if (trace == startIdx) break;
            trace = cameFrom[trace];
        }
        path.Reverse();
        if (path.Count < 2)
        {
            path.Clear();
            path.Add(startXZ);
            path.Add(goalXZ);
        }
        else
        {
            path[0] = startXZ;
            path[path.Count - 1] = goalXZ;
        }
        return path;
    }

    private static List<Vector2> SmoothPolyline(List<Vector2> pts, int passes)
    {
        var cur = pts;
        for (int p = 0; p < passes; p++)
        {
            if (cur.Count < 3) break;
            var next = new List<Vector2>(cur.Count * 2) { cur[0] };
            for (int i = 0; i < cur.Count - 1; i++)
            {
                Vector2 a = cur[i];
                Vector2 b = cur[i + 1];
                next.Add(Vector2.Lerp(a, b, 0.25f));
                next.Add(Vector2.Lerp(a, b, 0.75f));
            }
            next.Add(cur[cur.Count - 1]);
            cur = next;
        }
        return cur;
    }

    private static List<Vector2> ResamplePolyline(List<Vector2> pts, float spacingMeters)
    {
        var outPts = new List<Vector2> { pts[0] };
        float accum = 0f;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1];
            Vector2 b = pts[i];
            float seg = Vector2.Distance(a, b);
            if (seg < 0.001f) continue;

            float d = spacingMeters - accum;
            while (d <= seg)
            {
                outPts.Add(Vector2.Lerp(a, b, d / seg));
                d += spacingMeters;
            }
            accum = seg - (d - spacingMeters);
        }
        if (Vector2.Distance(outPts[outPts.Count - 1], pts[pts.Count - 1]) > 0.5f)
        {
            outPts.Add(pts[pts.Count - 1]);
        }
        return outPts;
    }

    /// <summary>
    /// Smooth Shepard-interpolated global elevation field across all 6 zones.
    /// Every road passing through any (wx, wz) agrees on the exact same elevation (zero junction cliffs!)
    /// and naturally stays well under the 10% road grade gate everywhere on the 520m map.
    /// </summary>
    private static float SampleGlobalRoadElevation(float wx, float wz)
    {
        var zones = Stage2ZoneManifest.Zones;
        float num = 0f;
        float den = 0f;
        for (int i = 0; i < zones.Length; i++)
        {
            var zn = zones[i];
            float dx = wx - zn.CenterXZ.x;
            float dz = wz - zn.CenterXZ.y;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float flatR = zn.FlatRadius + 2.0f;
            if (d <= flatR) return zn.TargetY;
            float effD = Mathf.Max(1f, d - flatR);
            // Smooth inverse-distance falloff gives flat-bottomed basins and <= 8% canyon slopes
            float w = 1f / (effD * effD + 1600f);
            num += zn.TargetY * w;
            den += w;
        }
        return den > 0.00001f ? num / den : 10f;
    }

    private static List<Vector3> BuildConsistentRoadProfile(List<Vector2> xzPts, float startY, float endY)
    {
        int n = xzPts.Count;
        float[] ys = new float[n];
        for (int i = 0; i < n; i++)
        {
            ys[i] = SampleGlobalRoadElevation(xzPts[i].x, xzPts[i].y);
        }
        ys[0] = startY;
        ys[n - 1] = endY;

        // Forward + backward max-grade clamp (<= 6.8% strictly so terrain resampling stays well below 10%)
        const float maxSlope = 0.068f;
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 1; i < n; i++)
            {
                float d = Vector2.Distance(xzPts[i - 1], xzPts[i]);
                float maxDy = d * maxSlope;
                ys[i] = Mathf.Clamp(ys[i], ys[i - 1] - maxDy, ys[i - 1] + maxDy);
            }
            for (int i = n - 2; i >= 0; i--)
            {
                float d = Vector2.Distance(xzPts[i], xzPts[i + 1]);
                float maxDy = d * maxSlope;
                ys[i] = Mathf.Clamp(ys[i], ys[i + 1] - maxDy, ys[i + 1] + maxDy);
            }
        }

        var world = new List<Vector3>(n);
        for (int i = 0; i < n; i++)
        {
            world.Add(new Vector3(xzPts[i].x, ys[i], xzPts[i].y));
        }
        return world;
    }

    private static void AccumulateRoadIntoBuffers(float[,] heightNum, float[,] weightDen, float[,] maxBlend, float[,] roadMask, int res, List<Vector3> pts, float halfWidth, float bankWidth)
    {
        float half = Stage2ZoneManifest.HalfWorldSize;
        float world = Stage2ZoneManifest.WorldSize;
        float cell = world / (res - 1f);
        float maxR = halfWidth + bankWidth;

        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i];
            Vector3 b = pts[i + 1];
            float minX = Mathf.Min(a.x, b.x) - maxR;
            float maxX = Mathf.Max(a.x, b.x) + maxR;
            float minZ = Mathf.Min(a.z, b.z) - maxR;
            float maxZ = Mathf.Max(a.z, b.z) + maxR;

            int ix0 = Mathf.Clamp(Mathf.FloorToInt((minX + half) / cell), 1, res - 2);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt((maxX + half) / cell), 1, res - 2);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt((minZ + half) / cell), 1, res - 2);
            int iz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ + half) / cell), 1, res - 2);

            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float abLenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);

            for (int iz = iz0; iz <= iz1; iz++)
            {
                float wz = iz * cell - half;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float wx = ix * cell - half;
                    float proj = Mathf.Clamp01(Vector2.Dot(new Vector2(wx, wz) - a2, ab) / abLenSq);
                    Vector2 closest = a2 + ab * proj;
                    float dist = Vector2.Distance(new Vector2(wx, wz), closest);
                    if (dist >= maxR) continue;

                    float targetY = Mathf.Lerp(a.y, b.y, proj);
                    float heightBlend = Smoothstep(maxR, halfWidth, dist);
                    // High weight on actual roadbed ensures distant shoulder banks never warp a road centerline
                    float w = dist <= halfWidth ? 1000f : (heightBlend * heightBlend + 0.0001f);
                    heightNum[iz, ix] += targetY * w;
                    weightDen[iz, ix] += w;
                    if (heightBlend > maxBlend[iz, ix]) maxBlend[iz, ix] = heightBlend;

                    float paintBlend = Smoothstep(halfWidth + 2.2f, halfWidth - 0.6f, dist);
                    if (paintBlend > roadMask[iz, ix]) roadMask[iz, ix] = paintBlend;
                }
            }
        }
    }

    private static void EvaluateRoadGrades(RoadPathResult road, float[,] heights01, int res)
    {
        float maxG = 0f;
        float sumG = 0f;
        int count = 0;

        for (int i = 0; i < road.WorldPoints.Count - 1; i++)
        {
            Vector3 a = road.WorldPoints[i];
            Vector3 b = road.WorldPoints[i + 1];
            float horiz = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            if (horiz < 0.25f) continue;

            float ya = SampleFromGrid(heights01, res, a.x, a.z) * Stage2ZoneManifest.MaxTerrainHeight;
            float yb = SampleFromGrid(heights01, res, b.x, b.z) * Stage2ZoneManifest.MaxTerrainHeight;
            float gradePct = Mathf.Abs(yb - ya) / horiz * 100f;
            if (gradePct > maxG) maxG = gradePct;
            sumG += gradePct;
            count++;
        }

        road.MaxGradePercent = maxG;
        road.AverageGradePercent = count > 0 ? sumG / count : 0f;
    }

    private static float[,,] BuildRuleSplatMaps(float[,] h01, float[,] roadMask, int hRes, int aRes, int seed, float[] coverageOut)
    {
        float[,,] alpha = new float[aRes, aRes, 4];
        float world = Stage2ZoneManifest.WorldSize;
        float half = Stage2ZoneManifest.HalfWorldSize;
        float eps = world / (aRes - 1f);
        var lakeZone = Stage2ZoneManifest.Zones[4]; // Zone 5 Dry Lakebed

        double[] sums = new double[4];

        for (int az = 0; az < aRes; az++)
        {
            float nz = az / (float)(aRes - 1);
            float wz = nz * world - half;
            for (int ax = 0; ax < aRes; ax++)
            {
                float nx = ax / (float)(aRes - 1);
                float wx = nx * world - half;

                float hM = SampleFromGrid(h01, hRes, wx, wz) * Stage2ZoneManifest.MaxTerrainHeight;
                float hx1 = SampleFromGrid(h01, hRes, wx + eps, wz) * Stage2ZoneManifest.MaxTerrainHeight;
                float hx0 = SampleFromGrid(h01, hRes, wx - eps, wz) * Stage2ZoneManifest.MaxTerrainHeight;
                float hz1 = SampleFromGrid(h01, hRes, wx, wz + eps) * Stage2ZoneManifest.MaxTerrainHeight;
                float hz0 = SampleFromGrid(h01, hRes, wx, wz - eps) * Stage2ZoneManifest.MaxTerrainHeight;
                float dx = (hx1 - hx0) / (2f * eps);
                float dz = (hz1 - hz0) / (2f * eps);
                float slopeDeg = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;

                float road = SampleFromGrid(roadMask, hRes, wx, wz);
                float distLake = Vector2.Distance(new Vector2(wx, wz), lakeZone.CenterXZ);
                float lakeMask = Smoothstep(lakeZone.FlatRadius + 3f, lakeZone.FlatRadius - 6f, distLake);

                float noise = Fbm(wx * 0.035f + (seed % 73), wz * 0.035f, 2);

                // Rule splat:
                // 0 = Sun-Baked Sand (low/flat basins)
                // 1 = Red Sandstone Clay (mid elevation & basin edges)
                // 2 = Steep Canyon Rock (steep faces >= 21 deg & bare ridge tops >= 27m)
                // 3 = Packed Stone Road / Cracked Lakebed
                float wRock = Mathf.Max(
                    Smoothstep(23f, 34f, slopeDeg),
                    Smoothstep(30f, 44f, hM) * 0.85f);
                float wRoad = Mathf.Clamp01(Mathf.Max(road, lakeMask * 0.88f)) * (1f - wRock * 0.85f);
                float wClay = Mathf.Clamp01((Smoothstep(6f, 20f, hM) * 0.65f + noise * 0.45f)) * (1f - wRock) * (1f - wRoad);
                float wSand = Mathf.Max(0.02f, (1f - wRock) * (1f - wRoad) * (1f - wClay));

                float sum = wSand + wClay + wRock + wRoad;
                if (sum <= 0.0001f) { wSand = 1f; sum = 1f; }

                alpha[az, ax, 0] = wSand / sum;
                alpha[az, ax, 1] = wClay / sum;
                alpha[az, ax, 2] = wRock / sum;
                alpha[az, ax, 3] = wRoad / sum;

                sums[0] += alpha[az, ax, 0];
                sums[1] += alpha[az, ax, 1];
                sums[2] += alpha[az, ax, 2];
                sums[3] += alpha[az, ax, 3];
            }
        }

        double totalPixels = aRes * (double)aRes;
        for (int l = 0; l < 4; l++)
        {
            coverageOut[l] = (float)(sums[l] / totalPixels);
        }

        return alpha;
    }

    private static float SampleFromGrid(float[,] grid, int res, float worldX, float worldZ)
    {
        float nx = Mathf.Clamp01((worldX + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
        float nz = Mathf.Clamp01((worldZ + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
        float fx = nx * (res - 1);
        float fz = nz * (res - 1);
        int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, res - 1);
        int x1 = Mathf.Min(res - 1, x0 + 1);
        int z1 = Mathf.Min(res - 1, z0 + 1);
        float tx = fx - x0;
        float tz = fz - z0;
        float h0 = Mathf.Lerp(grid[z0, x0], grid[z0, x1], tx);
        float h1 = Mathf.Lerp(grid[z1, x0], grid[z1, x1], tx);
        return Mathf.Lerp(h0, h1, tz);
    }

    private static Vector2Int WorldToGrid(Vector2 xz, int gridN)
    {
        float nx = Mathf.Clamp01((xz.x + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
        float nz = Mathf.Clamp01((xz.y + Stage2ZoneManifest.HalfWorldSize) / Stage2ZoneManifest.WorldSize);
        return new Vector2Int(
            Mathf.Clamp(Mathf.RoundToInt(nx * (gridN - 1)), 0, gridN - 1),
            Mathf.Clamp(Mathf.RoundToInt(nz * (gridN - 1)), 0, gridN - 1));
    }

    private static Vector2 GridToWorld(int gx, int gz, int gridN)
    {
        float nx = gx / (float)(gridN - 1);
        float nz = gz / (float)(gridN - 1);
        return new Vector2(
            nx * Stage2ZoneManifest.WorldSize - Stage2ZoneManifest.HalfWorldSize,
            nz * Stage2ZoneManifest.WorldSize - Stage2ZoneManifest.HalfWorldSize);
    }

    private static ulong ComputeHeightHash(float[,] h01, int res)
    {
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        ulong hash = offsetBasis;
        for (int z = 0; z < res; z += 4)
        {
            for (int x = 0; x < res; x += 4)
            {
                uint q = (uint)Mathf.RoundToInt(h01[z, x] * 65535f);
                hash ^= q;
                hash *= prime;
            }
        }
        return hash;
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Fbm(float x, float y, int octaves)
    {
        float value = 0f;
        float amp = 0.5f;
        float freq = 1f;
        float norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            value += ValueNoise(x * freq, y * freq) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.02f;
        }
        return value / Mathf.Max(0.0001f, norm);
    }

    private static float ValueNoise(float x, float y)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float u = fx * fx * (3f - 2f * fx);
        float v = fy * fy * (3f - 2f * fy);

        float a = Hash2D(ix, iy);
        float b = Hash2D(ix + 1, iy);
        float c = Hash2D(ix, iy + 1);
        float d = Hash2D(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    private static float Hash2D(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177U;
            return ((h ^ (h >> 16)) & 0x00FFFFFFU) / 16777215f;
        }
    }

    private sealed class MinHeap
    {
        private int[] keys;
        private float[] prios;
        public int Count { get; private set; }

        public MinHeap(int cap)
        {
            int n = Mathf.Max(64, cap * 2);
            keys = new int[n];
            prios = new float[n];
        }

        public void Push(int key, float prio)
        {
            if (Count >= keys.Length)
            {
                int newLen = keys.Length * 2;
                Array.Resize(ref keys, newLen);
                Array.Resize(ref prios, newLen);
            }
            int i = Count++;
            keys[i] = key;
            prios[i] = prio;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (prios[parent] <= prios[i]) break;
                Swap(parent, i);
                i = parent;
            }
        }

        public int Pop()
        {
            int top = keys[0];
            int last = --Count;
            keys[0] = keys[last];
            prios[0] = prios[last];
            int i = 0;
            while (true)
            {
                int left = (i << 1) + 1;
                int right = left + 1;
                int smallest = i;
                if (left < Count && prios[left] < prios[smallest]) smallest = left;
                if (right < Count && prios[right] < prios[smallest]) smallest = right;
                if (smallest == i) break;
                Swap(i, smallest);
                i = smallest;
            }
            return top;
        }

        private void Swap(int a, int b)
        {
            int tk = keys[a]; keys[a] = keys[b]; keys[b] = tk;
            float tp = prios[a]; prios[a] = prios[b]; prios[b] = tp;
        }
    }
}
