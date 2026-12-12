using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// EditMode world-building gates directly implementing scenario-unity-world-building/references/critique.md:
///   1. SameSeedSameHeightHash determinism
///   2. Persisted TerrainData structure (1025x1025, Detail Patch 16, 4 layers, non-lost alphamaps)
///   3. Slope-aware A* canyon road grade <= 10% across all 7 road segments
///   4. Spawn sightline to primary landmark dot >= 0.70 & unobstructed vista corridor
///   5. Continuous edge-of-world canyon rim containment (360° perimeter >= 38m elevation)
///   6. Kit grid alignment (2.5m grid, yaw multiples of 90°, zero floating props) & zero missing scripts/error shaders
/// </summary>
public sealed class Stage2SunburnWorldEditModeTests
{
    [Test]
    public void Gate1_TerrainRecipe_SameSeedProducesIdenticalHeightHash_AndZeroNaNs()
    {
        var runA = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);
        var runB = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);

        Assert.AreEqual(runA.HeightHash, runB.HeightHash, "Deterministic recipe must produce identical HeightHash.");
        Assert.AreEqual(0, runA.NaNCount, "Terrain heightfield must contain zero NaNs.");
        Assert.AreEqual(Stage2ZoneManifest.HeightmapResolution, runA.HeightRes);
        Assert.AreEqual(7, runA.Roads.Count, "Expected 7 A* canyon road connections linking all 6 zones.");
    }

    [Test]
    public void Gate2_TerrainRecipe_AllRoadGradesWithinTenPercent_AndAllFourSplatLayersActive()
    {
        var result = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);

        foreach (var road in result.Roads)
        {
            Assert.That(road.MaxGradePercent, Is.LessThanOrEqualTo(Stage2ZoneManifest.MaxRoadGradePercent),
                $"Road '{road.Name}' exceeded 10% grade limit ({road.MaxGradePercent:0.00}%).");
        }

        for (int i = 0; i < 4; i++)
        {
            Assert.That(result.LayerCoverageFraction[i], Is.GreaterThan(0.03f),
                $"Splat layer {i} coverage too small ({result.LayerCoverageFraction[i]:P2}) — check rule splat balance.");
        }
    }

    [Test]
    public void Gate2b_PersistedTerrainDataAsset_RetainsResolutionPatchAndNonLostAlphamaps()
    {
        Assert.IsTrue(File.Exists(Stage2ZoneManifest.TerrainDataPath),
            "Stage2_SunburnTerrainData.asset must be built before running EditMode audit.");

        // Git newline conversion of a native binary asset can remove bytes while leaving
        // its serialized file-size header intact. Catch that before Unity attempts to load it.
        byte[] binary = File.ReadAllBytes(Stage2ZoneManifest.TerrainDataPath);
        Assert.GreaterOrEqual(binary.Length, 48, "TerrainData must have a complete binary header.");
        long declaredSize = 0;
        for (int i = 24; i < 32; i++) declaredSize = (declaredSize << 8) | binary[i];
        Assert.AreEqual(binary.LongLength, declaredSize,
            "TerrainData byte length disagrees with its header; check Git binary/-eol attributes.");

        var td = AssetDatabase.LoadAssetAtPath<TerrainData>(Stage2ZoneManifest.TerrainDataPath);
        Assert.IsNotNull(td);
        Assert.AreEqual(Stage2ZoneManifest.HeightmapResolution, td.heightmapResolution, "Heightmap must be 1025 (2^10+1).");
        Assert.AreEqual(Stage2ZoneManifest.DetailResolutionPerPatch, td.detailResolutionPerPatch, "Detail patch must be 16.");
        Assert.AreEqual(Stage2ZoneManifest.TerrainLayerCount, td.terrainLayers.Length, "Terrain must use exactly 4 layers.");
        Assert.That(td.size.x, Is.EqualTo(Stage2ZoneManifest.WorldSize).Within(0.01f));
        Assert.That(td.size.z, Is.EqualTo(Stage2ZoneManifest.WorldSize).Within(0.01f));

        // Guard against world.splat_lost (all layer 0 after asset reload)
        float[,,] alpha = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
        double nonZeroL1 = 0, nonZeroL2 = 0, nonZeroL3 = 0;
        for (int z = 0; z < td.alphamapHeight; z += 4)
        {
            for (int x = 0; x < td.alphamapWidth; x += 4)
            {
                if (alpha[z, x, 1] > 0.15f) nonZeroL1++;
                if (alpha[z, x, 2] > 0.15f) nonZeroL2++;
                if (alpha[z, x, 3] > 0.15f) nonZeroL3++;
            }
        }
        Assert.Greater(nonZeroL1, 100, "Splat layer 1 (Red Clay) lost on persisted TerrainData!");
        Assert.Greater(nonZeroL2, 100, "Splat layer 2 (Canyon Rock) lost on persisted TerrainData!");
        Assert.Greater(nonZeroL3, 50, "Splat layer 3 (Packed Road/Lakebed) lost on persisted TerrainData!");
    }

    [Test]
    public void Gate5_GuidanceAndEdgeContainment_SpawnFacesPrimaryLandmark_AndPerimeterRimEnclosesWorld()
    {
        var result = Stage2TerrainRecipe.Build(Stage2ZoneManifest.RecipeSeed);

        // Spawn sightline dot >= 0.70 toward Zone 6 Obelisk landmark
        Vector3 spawnPos = new Vector3(
            Stage2ZoneManifest.SpawnXZ.x,
            result.SampleHeightWorld(Stage2ZoneManifest.SpawnXZ.x, Stage2ZoneManifest.SpawnXZ.y) + 1.6f,
            Stage2ZoneManifest.SpawnXZ.y);
        Vector3 landmarkTop = new Vector3(
            Stage2ZoneManifest.PrimaryLandmarkXZ.x,
            result.SampleHeightWorld(Stage2ZoneManifest.PrimaryLandmarkXZ.x, Stage2ZoneManifest.PrimaryLandmarkXZ.y) + Stage2ZoneManifest.PrimaryLandmarkObeliskHeight,
            Stage2ZoneManifest.PrimaryLandmarkXZ.y);

        Vector3 toLandmark = (landmarkTop - spawnPos).normalized;
        float dot = Vector3.Dot(Stage2ZoneManifest.SpawnForward.normalized, toLandmark);
        Assert.That(dot, Is.GreaterThanOrEqualTo(Stage2ZoneManifest.MinSpawnLandmarkDot),
            $"Spawn sightline dot to primary landmark was {dot:0.000} (< 0.70).");

        // Unobstructed terrain ray from Spawn eye to Obelisk top
        for (int s = 1; s < 30; s++)
        {
            float t = s / 30f;
            Vector3 p = Vector3.Lerp(spawnPos, landmarkTop, t);
            float groundY = result.SampleHeightWorld(p.x, p.z);
            Assert.Less(groundY, p.y - 0.5f, $"Terrain ridge at ({p.x:0},{p.z:0}) blocks Spawn-to-Obelisk sightline!");
        }

        // 360° edge-of-world perimeter containment (canyon rim >= 38m everywhere around outer edge)
        for (int deg = 0; deg < 360; deg += 10)
        {
            float rad = deg * Mathf.Deg2Rad;
            float ex = Mathf.Clamp(Mathf.Cos(rad) * 248f, -252f, 252f);
            float ez = Mathf.Clamp(Mathf.Sin(rad) * 248f, -252f, 252f);
            float rimY = result.SampleHeightWorld(ex, ez);
            Assert.That(rimY, Is.GreaterThanOrEqualTo(38.0f),
                $"Perimeter bearing {deg}° at ({ex:0},{ez:0}) dropped to {rimY:0.1}m — edge containment gap!");
        }
    }

    [Test]
    public void Gate4_Stage2Scene_KitGridZeroFloatZeroMissingScriptsAndZeroErrorShaders()
    {
        Assert.IsTrue(File.Exists(Stage2ZoneManifest.Stage2ScenePath), "Stage2_SunburnRidge.unity must exist.");
        Scene scene = EditorSceneManager.OpenScene(Stage2ZoneManifest.Stage2ScenePath, OpenSceneMode.Single);

        Terrain terrain = Object.FindAnyObjectByType<Terrain>();
        Assert.IsNotNull(terrain, "Terrain component missing in Stage2_SunburnRidge.unity.");
        Assert.IsNotNull(terrain.terrainData, "TerrainData missing in Stage2_SunburnRidge.unity.");

        // Verify all SunShadeCanopy pergolas sit cleanly on 2.5m grid, 90° yaw, and do not float > 0.08m
        var canopies = Object.FindObjectsByType<SunShadeCanopy>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(canopies.Length, 8, "Expected >= 8 shade canopies across Stage 2.");
        foreach (var c in canopies)
        {
            float gx = Mathf.Abs(c.transform.position.x / Stage2ZoneManifest.KitGridSize - Mathf.Round(c.transform.position.x / Stage2ZoneManifest.KitGridSize));
            float gz = Mathf.Abs(c.transform.position.z / Stage2ZoneManifest.KitGridSize - Mathf.Round(c.transform.position.z / Stage2ZoneManifest.KitGridSize));
            Assert.Less(gx, 0.02f, $"Canopy '{c.name}' X not on 2.5m kit grid.");
            Assert.Less(gz, 0.02f, $"Canopy '{c.name}' Z not on 2.5m kit grid.");

            float yawMod = Mathf.Repeat(c.transform.eulerAngles.y + 0.5f, 90f) - 0.5f;
            Assert.Less(Mathf.Abs(yawMod), 1.0f, $"Canopy '{c.name}' yaw ({c.transform.eulerAngles.y}) not a multiple of 90°.");

            float groundY = terrain.SampleHeight(c.transform.position) + terrain.transform.position.y;
            float hover = Mathf.Abs(c.transform.position.y - groundY);
            Assert.LessOrEqual(hover, Stage2ZoneManifest.MaxPropHoverMeters, $"Canopy '{c.name}' hovering by {hover:0.00}m.");
        }

        // Verify zero missing MonoBehaviours and zero error/magenta shaders
        int missingScripts = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject);
            }
        }
        Assert.AreEqual(0, missingScripts, "Stage2_SunburnRidge.unity has missing script references.");

        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            foreach (var mat in r.sharedMaterials)
            {
                Assert.IsNotNull(mat, $"Null material on '{r.name}'.");
                Assert.IsNotNull(mat.shader, $"Null shader on '{r.name}'.");
                Assert.IsFalse(mat.shader.name.Contains("Error"), $"Magenta/Error shader on '{r.name}'.");
                Assert.AreNotEqual("Standard", mat.shader.name, $"Built-in Standard shader on '{r.name}' renders magenta in URP!");
            }
        }

        // Verify player-only Sunburn: zero enemies carry Sunburn components
        Assert.AreEqual(1, Object.FindObjectsByType<PlayerSunburnController>(FindObjectsInactive.Exclude).Length,
            "Exactly one PlayerSunburnController should exist (on Player only).");
    }

    [Test]
    public void Gate6_AllPlayableScenes_ZeroDomedCapsuleCollidersAndZeroOversizedStage2Colliders()
    {
        // 1. Verify Stage 2 Sundial Dais uses flat MeshColliders (never giant 52m/26m CapsuleCollider spheres!)
        Scene stage2 = EditorSceneManager.OpenScene(Stage2ZoneManifest.Stage2ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();

        GameObject outerDisc = GameObject.Find("SundialOuterDisc_52m");
        GameObject innerDisc = GameObject.Find("SundialBronzeDial_26m");
        Assert.IsNotNull(outerDisc, "SundialOuterDisc_52m missing in Stage2_SunburnRidge.");
        Assert.IsNotNull(innerDisc, "SundialBronzeDial_26m missing in Stage2_SunburnRidge.");
        Assert.IsNull(outerDisc.GetComponent<CapsuleCollider>(), "SundialOuterDisc_52m must NOT have CapsuleCollider (creates 52m invisible dome blocking Zone 6!).");
        Assert.IsNull(innerDisc.GetComponent<CapsuleCollider>(), "SundialBronzeDial_26m must NOT have CapsuleCollider (creates 26m invisible dome!).");
        var outerMc = outerDisc.GetComponent<MeshCollider>();
        var innerMc = innerDisc.GetComponent<MeshCollider>();
        Assert.IsNotNull(outerMc, "SundialOuterDisc_52m must use flat MeshCollider.");
        Assert.IsNotNull(innerMc, "SundialBronzeDial_26m must use flat MeshCollider.");
        Assert.Less(outerMc.bounds.size.y, 1.5f, $"SundialOuterDisc_52m collider height {outerMc.bounds.size.y:0.00}m is domed!");
        Assert.Less(innerMc.bounds.size.y, 1.0f, $"SundialBronzeDial_26m collider height {innerMc.bounds.size.y:0.00}m is domed!");
        // Ensure Zone 6 Sundial Dais uses textured PBR materials (never flat untextured gray!)
        var outerMat = outerDisc.GetComponent<Renderer>().sharedMaterial;
        var innerMat = innerDisc.GetComponent<Renderer>().sharedMaterial;
        Assert.IsNotNull(outerMat.GetTexture("_BaseMap"), "SundialOuterDisc_52m must use textured sandstone material (not flat untextured color).");
        Assert.IsNotNull(innerMat.GetTexture("_BaseMap"), "SundialBronzeDial_26m must use textured volcanic-bronze solar material (not flat gray).");

        // 2. Scan ALL non-trigger colliders in Stage 2 + Gym + Dojo + Boss Arena for ANY oversized/domed mismatch
        string[] strictScenes =
        {
            Stage2ZoneManifest.Stage2ScenePath,
            Stage2ZoneManifest.GymScenePath,
            "Assets/ZenithUnity.unity",
            "Assets/Scenes/LavaBossArena.unity",
            "Assets/Scenes/Stage1_MountainForest.unity"
        };

        foreach (string scenePath in strictScenes)
        {
            if (!File.Exists(scenePath)) continue;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col is TerrainCollider || col is CharacterController) continue;

                Renderer ownRend = col.GetComponent<Renderer>();
                Bounds? visBounds = null;
                if (ownRend != null && ownRend.enabled)
                {
                    visBounds = ownRend.bounds;
                }
                else
                {
                    var childRends = col.GetComponentsInChildren<Renderer>(false);
                    if (childRends.Length > 0)
                    {
                        Bounds b = childRends[0].bounds;
                        for (int i = 1; i < childRends.Length; i++) b.Encapsulate(childRends[i].bounds);
                        visBounds = b;
                    }
                }

                if (!visBounds.HasValue) continue;
                Bounds cb = col.bounds;
                Bounds vb = visBounds.Value;

                Assert.LessOrEqual(cb.size.y, vb.size.y * 1.45f + 0.45f,
                    $"Oversized/domed Y collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colY={cb.size.y:0.00} vs visY={vb.size.y:0.00}.");
                Assert.LessOrEqual(cb.size.x, vb.size.x * 1.45f + 0.45f,
                    $"Oversized X collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colX={cb.size.x:0.00} vs visX={vb.size.x:0.00}.");
                Assert.LessOrEqual(cb.size.z, vb.size.z * 1.45f + 0.45f,
                    $"Oversized Z collider on '{col.name}' ({col.GetType().Name}) in {scenePath}: colZ={cb.size.z:0.00} vs visZ={vb.size.z:0.00}.");
            }
        }
        _ = stage2;
    }
}
