using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Zenith.Editor
{
    public static class Stage1Zone2ManorSetup
    {
        private const string MatDir = "Assets/Materials/Stage1";
        private const string WuxiaInnDir = "Assets/MapAssets/Wuxia_Inn/Exports/FBX/";
        private const string TeahouseDir = "Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/exports/fbx/";
        private const string VefectsFireSmallPath = "Assets/MapAssets/Vefects/Free Fire VFX URP/Particles/VFX_Fire_01_Small_Smoke.prefab";
        private const string RareChestPath = "Assets/Prefabs/Props/Chest_Rare.prefab";

        [MenuItem("Zenith/Zone 2/Build Tea Manor Compound")]
        public static void ApplyFromMenu()
        {
            string report = Apply();
            Debug.Log("[Stage1Zone2ManorSetup] " + report);
        }

        [MenuItem("Zenith/Zone 2/Populate Tea Manor 2F & Hidden Chest")]
        public static void Apply2FFromMenu()
        {
            string report = ApplySecondFloorInteriorAndChest();
            Debug.Log("[Stage1Zone2ManorSetup 2F] " + report);
        }

        public static string ApplySecondFloorInteriorAndChest()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play Mode before populating Tea Manor 2F.");
            }

            GameObject stageRoot = GameObject.Find("Stage1_MountainForest")
                ?? throw new InvalidOperationException("Stage1_MountainForest not found.");
            Transform manorRoot = stageRoot.transform.Find("03_ArchitectureAndLandmarks/Zone2_TeaManorCompound")
                ?? throw new InvalidOperationException("Zone2_TeaManorCompound not found.");
            Transform chestsRoot = stageRoot.transform.Find("05_HiddenChests")
                ?? throw new InvalidOperationException("05_HiddenChests not found.");

            var counts = PopulateSecondFloorInternal(manorRoot, chestsRoot);

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            return $"2F Populated: furnishings={counts.furnishingCount}, chest={counts.chestName}, isDirty={scene.isDirty}";
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play Mode before building Tea Manor Compound.");
            }

            GameObject stageRoot = GameObject.Find("Stage1_MountainForest")
                ?? throw new InvalidOperationException("Stage1_MountainForest not found.");
            GameObject terrainGo = GameObject.Find("OpenWorldValleyTerrain")
                ?? throw new InvalidOperationException("OpenWorldValleyTerrain not found.");
            MeshCollider terrainCol = terrainGo.GetComponent<MeshCollider>()
                ?? throw new InvalidOperationException("OpenWorldValleyTerrain MeshCollider missing.");

            Transform archRoot = stageRoot.transform.Find("03_ArchitectureAndLandmarks")
                ?? throw new InvalidOperationException("03_ArchitectureAndLandmarks not found.");

            Transform old = archRoot.Find("Zone2_TeaManorCompound");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // World anchor in the broad eastern clearing right of Z2_Camp3_NorthPassAmbush (-92, -66), facing WSW (-95 deg)
            Vector2 anchorXZ = new Vector2(-73.5f, -60.5f);
            float yaw = -95f;
            Quaternion rootRot = Quaternion.Euler(0f, yaw, 0f);

            // Sample manor hall corners so no ground floor planks bury under the gentle eastern slope
            float hallFloorBaseY = SampleGroundY(terrainCol, anchorXZ.x, anchorXZ.y);
            Vector2[] cornerOffsets =
            {
                new Vector2(-6f, -3.75f), new Vector2(6f, -3.75f),
                new Vector2(-6f,  3.75f), new Vector2(6f,  3.75f)
            };
            foreach (Vector2 lc in cornerOffsets)
            {
                Vector3 wp = new Vector3(anchorXZ.x, 0f, anchorXZ.y) + rootRot * new Vector3(lc.x, 0f, lc.y);
                float cy = SampleGroundY(terrainCol, wp.x, wp.z);
                if (cy > hallFloorBaseY) hallFloorBaseY = cy;
            }

            var rootGo = new GameObject("Zone2_TeaManorCompound");
            Transform root = rootGo.transform;
            root.SetParent(archRoot, false);
            root.SetPositionAndRotation(new Vector3(anchorXZ.x, hallFloorBaseY, anchorXZ.y), rootRot);

            // Non-destructively disable existing foliage ONLY inside the exact footprint box of the manor + courtyard
            int disabledFoliage = DisableFootprintFoliage(stageRoot.transform, root);

            // Load modular Wuxia Inn & Teahouse FBXs
            GameObject plankFloor = Load<GameObject>(WuxiaInnDir + "PlankFloor.fbx");
            GameObject stonePaving = Load<GameObject>(WuxiaInnDir + "StonePaving.fbx");
            GameObject wall = Load<GameObject>(WuxiaInnDir + "Wall.fbx");
            GameObject winBay = Load<GameObject>(WuxiaInnDir + "WindowBay.fbx");
            GameObject streetPortal = Load<GameObject>(WuxiaInnDir + "StreetPortal.fbx");
            GameObject porch = Load<GameObject>(WuxiaInnDir + "Porch.fbx");
            GameObject stairFlight = Load<GameObject>(WuxiaInnDir + "StairFlight.fbx");
            GameObject balustrade = Load<GameObject>(WuxiaInnDir + "Balustrade.fbx");
            GameObject timberPost = Load<GameObject>(WuxiaInnDir + "TimberPost.fbx");
            GameObject lanternArm = Load<GameObject>(WuxiaInnDir + "LanternArm.fbx");
            GameObject tileSlope = Load<GameObject>(WuxiaInnDir + "TileSlope.fbx");
            GameObject ridge = Load<GameObject>(WuxiaInnDir + "Ridge.fbx");
            GameObject gable = Load<GameObject>(WuxiaInnDir + "Gable.fbx");
            GameObject courtyardGate = Load<GameObject>(WuxiaInnDir + "CourtyardGate.fbx");
            GameObject stoneWell = Load<GameObject>(WuxiaInnDir + "StoneWell.fbx");
            GameObject diningTable = Load<GameObject>(WuxiaInnDir + "DiningTable.fbx");
            GameObject longBench = Load<GameObject>(WuxiaInnDir + "LongBench.fbx");
            GameObject keyCounter = Load<GameObject>(WuxiaInnDir + "KeyCounter.fbx");
            GameObject wineShelf = Load<GameObject>(WuxiaInnDir + "WineShelf.fbx");
            GameObject wineUrn = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
            GameObject travelChest = Load<GameObject>(WuxiaInnDir + "TravelChest.fbx");
            GameObject woodpile = Load<GameObject>(WuxiaInnDir + "Woodpile.fbx");
            GameObject tavernBanner = Load<GameObject>(WuxiaInnDir + "TavernBanner.fbx");
            GameObject screen = Load<GameObject>(WuxiaInnDir + "Screen.fbx");
            GameObject innPlaque = Load<GameObject>(WuxiaInnDir + "InnPlaque.fbx");

            GameObject teahousePlaque = Load<GameObject>(TeahouseDir + "E01_Teahouse_Horizontal_Plaque.fbx");
            GameObject teaCabinet = Load<GameObject>(TeahouseDir + "B10_Tea_Display_Cabinet.fbx");
            GameObject teaTableRound = Load<GameObject>(TeahouseDir + "B02_Round_Tea_Table.fbx");
            GameObject roundStool = Load<GameObject>(TeahouseDir + "B05_Round_Stool.fbx");
            GameObject teaBrazier = Load<GameObject>(TeahouseDir + "D02_Tea_Brazier.fbx");
            GameObject waterJar = Load<GameObject>(TeahouseDir + "D04_Water_Jar.fbx");
            GameObject woodenBucket = Load<GameObject>(TeahouseDir + "D05_Wooden_Bucket.fbx");
            GameObject straightRailing = Load<GameObject>(TeahouseDir + "A11_Straight_Railing.fbx");
            GameObject roundLantern = Load<GameObject>(TeahouseDir + "E05_Round_Lantern.fbx");
            GameObject longLantern = Load<GameObject>(TeahouseDir + "E06_Long_Lantern.fbx");
            GameObject fireSmall = Load<GameObject>(VefectsFireSmallPath);

            Material stoneTrimMat = Load<Material>(MatDir + "/Stage1_StoneTrim.mat");

            // -----------------------------------------------------------------
            // 1. Stone Plinth Skirt & Ground Floor (12m x 7.5m + Porch)
            // -----------------------------------------------------------------
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = "ManorStonePlinth";
            plinth.transform.SetParent(root, false);
            plinth.transform.localPosition = new Vector3(0f, -0.22f, 0.45f);
            plinth.transform.localScale = new Vector3(12.35f, 0.56f, 9.75f);
            plinth.isStatic = true;
            plinth.GetComponent<Renderer>().sharedMaterial = stoneTrimMat;

            AddLocalBoxCollider(root, "ManorGroundFloorCol", new Vector3(0f, -0.06f, 0.45f), new Vector3(12.6f, 0.36f, 10.1f), Quaternion.identity);

            float[] floorX = { -4.5f, -1.5f, 1.5f, 4.5f };
            for (int ix = 0; ix < floorX.Length; ix++)
            {
                for (int iz = -1; iz <= 1; iz++)
                {
                    PlaceLocal(plankFloor, root, $"GroundPlank_{ix}_{iz + 1}", new Vector3(floorX[ix], 0.08f, iz * 2.5f), Quaternion.identity, Vector3.one);
                }
                PlaceLocal(porch, root, $"FrontPorch_{ix}", new Vector3(floorX[ix], 0.08f, 4.55f), Quaternion.identity, Vector3.one);
            }

            // Porch support timber posts
            float[] postX = { -5.8f, -2.9f, 2.9f, 5.8f };
            for (int i = 0; i < postX.Length; i++)
            {
                var p = PlaceLocal(timberPost, root, $"PorchPost_{i}", new Vector3(postX[i], 0.08f, 5.15f), Quaternion.identity, new Vector3(0.95f, 0.90f, 0.95f));
                EnsureSolidCollider(p);
            }

            // -----------------------------------------------------------------
            // 2. Ground Floor Walls & Open Double Street Portal
            // -----------------------------------------------------------------
            for (int ix = 0; ix < floorX.Length; ix++)
            {
                PlaceLocal(wall, root, $"G_WallBack_{ix}", new Vector3(floorX[ix], 0.08f, -3.75f), Quaternion.identity, Vector3.one);
            }
            AddLocalBoxCollider(root, "Col_GBack", new Vector3(0f, 1.74f, -3.75f), new Vector3(12.2f, 3.32f, 0.30f), Quaternion.identity);

            for (int iz = -1; iz <= 1; iz++)
            {
                GameObject sidePiece = (iz == 0) ? winBay : wall;
                PlaceLocal(sidePiece, root, $"G_WallL_{iz + 1}", new Vector3(-6.0f, 0.08f, iz * 2.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.84f, 1f, 1f));
                PlaceLocal(sidePiece, root, $"G_WallR_{iz + 1}", new Vector3( 6.0f, 0.08f, iz * 2.5f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.84f, 1f, 1f));
            }
            AddLocalBoxCollider(root, "Col_GLeft",  new Vector3(-6.0f, 1.74f, 0f), new Vector3(0.30f, 3.32f, 7.6f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_GRight", new Vector3( 6.0f, 1.74f, 0f), new Vector3(0.30f, 3.32f, 7.6f), Quaternion.identity);

            PlaceLocal(winBay,       root, "G_FrontWin_L",   new Vector3(-4.5f, 0.08f, 3.75f), Quaternion.identity, Vector3.one);
            PlaceLocal(streetPortal, root, "G_FrontDoor_L",  new Vector3(-1.5f, 0.08f, 3.75f), Quaternion.identity, Vector3.one);
            PlaceLocal(streetPortal, root, "G_FrontDoor_R",  new Vector3( 1.5f, 0.08f, 3.75f), Quaternion.identity, Vector3.one);
            PlaceLocal(winBay,       root, "G_FrontWin_R",   new Vector3( 4.5f, 0.08f, 3.75f), Quaternion.identity, Vector3.one);
            AddLocalBoxCollider(root, "Col_GFrontL", new Vector3(-4.5f, 1.74f, 3.75f), new Vector3(3.05f, 3.32f, 0.30f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_GFrontR", new Vector3( 4.5f, 1.74f, 3.75f), new Vector3(3.05f, 3.32f, 0.30f), Quaternion.identity);

            GameObject plaquePrefab = teahousePlaque != null ? teahousePlaque : innPlaque;
            PlaceLocal(plaquePrefab, root, "ManorEntrancePlaque", new Vector3(0f, 3.15f, 3.96f), Quaternion.identity, Vector3.one * 1.2f);

            // -----------------------------------------------------------------
            // 3. Walkable 2nd Floor Loft, Stairs, Upper Walls & Pitched Roof
            // -----------------------------------------------------------------
            var stairGo = PlaceLocal(stairFlight, root, "ManorStairFlight", new Vector3(5.18f, 0.08f, -1.95f), Quaternion.identity, new Vector3(1.25f, 1.50f, 1.00f));
            if (stairGo.transform.childCount > 0) stairGo.transform.GetChild(0).localPosition = Vector3.zero;
            BuildLocalRampCollider(root, "ManorStairRamp", new Vector3(5.25f, 0.08f, -1.95f), new Vector3(1.40f, 2.76f, -1.95f), 1.45f, 0.28f);

            AddLocalBoxCollider(root, "SecondFloorDeckCol", new Vector3(-2.3f, 2.60f, 0f), new Vector3(7.4f, 0.32f, 7.5f), Quaternion.identity);
            for (int iz = -1; iz <= 1; iz++)
            {
                PlaceLocal(plankFloor, root, $"Floor2_L_{iz + 1}", new Vector3(-4.5f, 2.76f, iz * 2.5f), Quaternion.identity, Vector3.one);
                PlaceLocal(plankFloor, root, $"Floor2_M_{iz + 1}", new Vector3(-1.5f, 2.76f, iz * 2.5f), Quaternion.identity, Vector3.one);
                PlaceLocal(plankFloor, root, $"Floor2_E_{iz + 1}", new Vector3( 0.72f, 2.76f, iz * 2.5f), Quaternion.identity, new Vector3(0.48f, 1f, 1f));
            }

            PlaceLocal(balustrade, root, "LoftRail_1", new Vector3(1.38f, 2.76f, 0.3f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            PlaceLocal(balustrade, root, "LoftRail_2", new Vector3(1.38f, 2.76f, 2.3f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            AddLocalBoxCollider(root, "Col_LoftRail", new Vector3(1.38f, 3.28f, 1.3f), new Vector3(0.16f, 1.05f, 4.0f), Quaternion.identity);

            for (int ix = 0; ix < floorX.Length; ix++)
            {
                PlaceLocal(wall,   root, $"U_WallBack_{ix}",  new Vector3(floorX[ix], 2.76f, -3.75f), Quaternion.identity, Vector3.one);
                PlaceLocal(winBay, root, $"U_WallFront_{ix}", new Vector3(floorX[ix], 2.76f,  3.75f), Quaternion.identity, Vector3.one);
            }
            for (int iz = -1; iz <= 1; iz++)
            {
                PlaceLocal(winBay, root, $"U_WallL_{iz + 1}", new Vector3(-6.0f, 2.76f, iz * 2.5f), Quaternion.Euler(0f,  90f, 0f), new Vector3(0.84f, 1f, 1f));
                PlaceLocal(winBay, root, $"U_WallR_{iz + 1}", new Vector3( 6.0f, 2.76f, iz * 2.5f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.84f, 1f, 1f));
            }
            AddLocalBoxCollider(root, "Col_UBack",  new Vector3( 0.0f, 4.42f, -3.75f), new Vector3(12.2f, 3.32f, 0.30f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_UFront", new Vector3( 0.0f, 4.42f,  3.75f), new Vector3(12.2f, 3.32f, 0.30f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_ULeft",  new Vector3(-6.0f, 4.42f,  0.00f), new Vector3( 0.30f, 3.32f, 7.60f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_URight", new Vector3( 6.0f, 4.42f,  0.00f), new Vector3( 0.30f, 3.32f, 7.60f), Quaternion.identity);

            // Pitched Roof + Gables
            float[] roofX = { -4.725f, -1.575f, 1.575f, 4.725f };
            for (int ix = 0; ix < roofX.Length; ix++)
            {
                Vector3 rScale = new Vector3(1.12f, 1f, 1f);
                PlaceLocal(tileSlope, root, $"RoofFront_{ix}", new Vector3(roofX[ix], 6.08f,  5.15f), Quaternion.identity, rScale);
                PlaceLocal(tileSlope, root, $"RoofBack_{ix}",  new Vector3(roofX[ix], 6.08f, -5.15f), Quaternion.Euler(0f, 180f, 0f), rScale);
                PlaceLocal(ridge,     root, $"RoofRidge_{ix}", new Vector3(roofX[ix], 8.31f,  0.00f), Quaternion.identity, rScale);
            }
            PlaceLocal(gable, root, "ManorGable_L", new Vector3(-5.98f, 6.08f, 0f), Quaternion.Euler(0f,  90f, 0f), new Vector3(0.77f, 1.09f, 1f));
            PlaceLocal(gable, root, "ManorGable_R", new Vector3( 5.98f, 6.08f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.77f, 1.09f, 1f));

            // -----------------------------------------------------------------
            // 4. Furnished Manor Interior + Warm Lanterns (All Solid Colliders)
            // -----------------------------------------------------------------
            EnsureSolidCollider(PlaceLocal(keyCounter,  root, "Interior_ReceptionCounter", new Vector3( 3.4f, 0.08f,  1.4f), Quaternion.Euler(0f, 180f, 0f), Vector3.one));
            EnsureSolidCollider(PlaceLocal(wineShelf,   root, "Interior_WineShelf_A",      new Vector3(-3.8f, 0.08f, -3.1f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(wineShelf,   root, "Interior_WineShelf_B",      new Vector3(-1.2f, 0.08f, -3.1f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(teaCabinet,  root, "Interior_TeaCabinet",       new Vector3(-5.25f, 0.08f, -2.10f), Quaternion.Euler(0f, 90f, 0f), Vector3.one));
            EnsureSolidCollider(PlaceLocal(screen,      root, "Interior_DividerScreen",    new Vector3(-4.2f, 0.08f,  0.4f), Quaternion.Euler(0f, 90f, 0f), Vector3.one));

            EnsureSolidCollider(PlaceLocal(diningTable, root, "Interior_DiningTable_A",    new Vector3(-2.8f, 0.08f,  1.2f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(longBench,   root, "Interior_DiningBench_A",    new Vector3(-2.8f, 0.08f,  2.1f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(diningTable, root, "Interior_DiningTable_B",    new Vector3(-2.8f, 0.08f, -0.8f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(longBench,   root, "Interior_DiningBench_B",    new Vector3(-2.8f, 0.08f, -1.7f), Quaternion.identity, Vector3.one));

            EnsureSolidCollider(PlaceLocal(wineUrn,     root, "Interior_WineUrn",          new Vector3( 4.9f, 0.08f,  2.4f), Quaternion.identity, Vector3.one * 1.15f));
            EnsureSolidCollider(PlaceLocal(travelChest, root, "Interior_LoftChest",        new Vector3(-4.2f, 2.76f,  1.4f), Quaternion.Euler(0f, 90f, 0f), Vector3.one));

            PlaceHangingLantern(root, "EavesLantern_L",   new Vector3(-2.6f, 2.55f, 4.15f), roundLantern, 1.8f);
            PlaceHangingLantern(root, "EavesLantern_R",   new Vector3( 2.6f, 2.55f, 4.15f), roundLantern, 1.8f);
            PlaceHangingLantern(root, "InteriorLantern",  new Vector3(-1.8f, 5.15f, 0.40f), longLantern,  2.2f);

            // -----------------------------------------------------------------
            // 5. Walled Stone-Paved Front Courtyard, Well, Brazier & Fixed Gate Lanterns
            // -----------------------------------------------------------------
            var courtyardApron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            courtyardApron.name = "CourtyardStoneFoundation";
            courtyardApron.transform.SetParent(root, false);
            courtyardApron.transform.localPosition = new Vector3(0f, -0.22f, 7.85f);
            courtyardApron.transform.localScale = new Vector3(12.2f, 0.50f, 5.5f);
            courtyardApron.isStatic = true;
            courtyardApron.GetComponent<Renderer>().sharedMaterial = stoneTrimMat;

            AddLocalBoxCollider(root, "CourtyardFloorCol", new Vector3(0f, -0.04f, 7.75f), new Vector3(12.2f, 0.24f, 5.4f), Quaternion.identity);
            // Visible stone entry step & ramp outside CourtyardGate so player walks smoothly onto courtyard
            var entryStep = GameObject.CreatePrimitive(PrimitiveType.Cube);
            entryStep.name = "CourtyardEntryStoneStep";
            entryStep.transform.SetParent(root, false);
            entryStep.transform.localPosition = new Vector3(0f, -0.17f, 11.05f);
            entryStep.transform.localScale = new Vector3(3.1f, 0.28f, 1.1f);
            entryStep.isStatic = true;
            entryStep.GetComponent<Renderer>().sharedMaterial = stoneTrimMat;
            BuildLocalRampCollider(root, "CourtyardEntryRamp", new Vector3(0f, -0.32f, 11.75f), new Vector3(0f, 0.06f, 10.35f), 3.4f, 0.24f);

            for (int ix = 0; ix < floorX.Length; ix++)
            {
                PlaceLocal(stonePaving, root, $"YardStone_Inner_{ix}", new Vector3(floorX[ix], 0.06f, 6.5f), Quaternion.identity, Vector3.one);
                PlaceLocal(stonePaving, root, $"YardStone_Outer_{ix}", new Vector3(floorX[ix], 0.06f, 9.0f), Quaternion.identity, Vector3.one);
            }

            // Open passable Courtyard Gate with solid colliders on pillars only
            PlaceLocal(courtyardGate, root, "CourtyardMainGate", new Vector3(0f, 0.04f, 10.4f), Quaternion.identity, Vector3.one);
            AddLocalBoxCollider(root, "Col_GatePillar_L", new Vector3(-1.25f, 1.35f, 10.4f), new Vector3(0.45f, 2.65f, 0.45f), Quaternion.identity);
            AddLocalBoxCollider(root, "Col_GatePillar_R", new Vector3( 1.25f, 1.35f, 10.4f), new Vector3(0.45f, 2.65f, 0.45f), Quaternion.identity);

            // Courtyard Perimeter Railings & Corner Timber Posts
            float[] sideZ = { 6.2f, 8.5f };
            foreach (float sz in sideZ)
            {
                EnsureSolidCollider(PlaceLocal(straightRailing, root, $"YardRail_L_{sz:F0}", new Vector3(-5.9f, 0.06f, sz), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f));
                EnsureSolidCollider(PlaceLocal(straightRailing, root, $"YardRail_R_{sz:F0}", new Vector3( 5.9f, 0.06f, sz), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f));
            }
            EnsureSolidCollider(PlaceLocal(straightRailing, root, "YardRail_FrontL", new Vector3(-3.8f, 0.06f, 10.4f), Quaternion.identity, Vector3.one * 1.45f));
            EnsureSolidCollider(PlaceLocal(straightRailing, root, "YardRail_FrontR", new Vector3( 3.8f, 0.06f, 10.4f), Quaternion.identity, Vector3.one * 1.45f));
            EnsureSolidCollider(PlaceLocal(timberPost, root, "YardCornerPost_L", new Vector3(-5.9f, -0.08f, 10.4f), Quaternion.identity, new Vector3(0.85f, 0.65f, 0.85f)));
            EnsureSolidCollider(PlaceLocal(timberPost, root, "YardCornerPost_R", new Vector3( 5.9f, -0.08f, 10.4f), Quaternion.identity, new Vector3(0.85f, 0.65f, 0.85f)));

            // 2 Fixed-Arm Wayfinding Lantern Posts outside the Courtyard Gate
            PlaceGroundedGateLantern(root, terrainCol, timberPost, lanternArm, longLantern, "ManorGateLantern_L", new Vector3(-2.8f, 0f, 11.1f), 1.7f);
            PlaceGroundedGateLantern(root, terrainCol, timberPost, lanternArm, longLantern, "ManorGateLantern_R", new Vector3( 2.8f, 0f, 11.1f), 1.7f);

            // Courtyard living details: Stone Well (left) & Outdoor Tea Table + Brazier + Banner (right)
            EnsureSolidCollider(PlaceLocal(stoneWell,     root, "Courtyard_StoneWell",   new Vector3(-4.0f, 0.06f,  7.6f), Quaternion.Euler(0f, 18f, 0f), Vector3.one));
            EnsureSolidCollider(PlaceLocal(woodenBucket,  root, "Courtyard_WellBucket",  new Vector3(-2.8f, 0.06f,  7.2f), Quaternion.identity, Vector3.one * 1.15f));
            EnsureSolidCollider(PlaceLocal(woodpile,      root, "Courtyard_Woodpile",    new Vector3(-5.0f, 0.06f,  6.1f), Quaternion.Euler(0f, 85f, 0f), Vector3.one * 0.85f));
            EnsureSolidCollider(PlaceLocal(waterJar,      root, "Courtyard_WaterJar",    new Vector3(-5.0f, 0.06f,  8.8f), Quaternion.identity, Vector3.one * 1.15f));

            EnsureSolidCollider(PlaceLocal(teaTableRound, root, "Courtyard_TeaTable",    new Vector3( 3.8f, 0.06f,  7.8f), Quaternion.identity, Vector3.one * 1.05f));
            EnsureSolidCollider(PlaceLocal(roundStool,    root, "Courtyard_Stool_A",     new Vector3( 2.9f, 0.06f,  7.4f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(roundStool,    root, "Courtyard_Stool_B",     new Vector3( 4.6f, 0.06f,  8.3f), Quaternion.identity, Vector3.one));
            EnsureSolidCollider(PlaceLocal(tavernBanner,  root, "Courtyard_Banner",      new Vector3( 4.8f, 0.06f, 10.6f), Quaternion.Euler(0f, -15f, 0f), Vector3.one * 1.1f));

            var brazier = PlaceLocal(teaBrazier, root, "Courtyard_Brazier", new Vector3(2.8f, 0.06f, 8.9f), Quaternion.identity, Vector3.one * 1.2f);
            EnsureSolidCollider(brazier);
            if (fireSmall != null)
            {
                var fire = (GameObject)PrefabUtility.InstantiatePrefab(fireSmall, brazier.transform);
                fire.name = fireSmall.name;
                fire.transform.localPosition = new Vector3(0f, 0.68f, 0f);
                fire.transform.localScale = Vector3.one * 0.30f;
            }
            var brazierLight = new GameObject("EmberLight");
            brazierLight.transform.SetParent(brazier.transform, false);
            brazierLight.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var bl = brazierLight.AddComponent<Light>();
            bl.type = LightType.Point;
            bl.color = new Color(1.0f, 0.54f, 0.18f);
            bl.range = 7.5f;
            bl.intensity = 1.8f;
            bl.shadows = LightShadows.None;

            // Step 2: Populate 2nd-floor storage/cabinet interior & rare hidden chest
            var twoFCounts = PopulateSecondFloorInternal(root, stageRoot.transform.Find("05_HiddenChests"));

            // Step 3: Sync physics & re-bake ONLY Zone2_StylizedGrassField so zero grass pokes through manor floor/courtyard
            Physics.SyncTransforms();
            string grassReport = Stage1Zone2ReworkSetup.RebuildGrassFieldOnly();

            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            var sb = new StringBuilder();
            sb.AppendLine($"Zone2_TeaManorCompound built at {root.position:F2} yaw={yaw}, disabledFootprintFoliage={disabledFoliage}");
            sb.AppendLine($"Manor renderers={rootGo.GetComponentsInChildren<Renderer>(true).Length}, colliders={rootGo.GetComponentsInChildren<Collider>(true).Length}");
            sb.AppendLine($"2F: furnishings={twoFCounts.furnishingCount}, chest={twoFCounts.chestName}");
            sb.AppendLine(grassReport.Trim());
            sb.AppendLine($"isDirty={scene.isDirty}");
            return sb.ToString();
        }

        private static (int furnishingCount, string chestName) PopulateSecondFloorInternal(Transform manorRoot, Transform chestsRoot)
        {
            Transform old2F = manorRoot.Find("Loft2F_Furnishings");
            if (old2F != null) Object.DestroyImmediate(old2F.gameObject);

            Transform loftRoot = new GameObject("Loft2F_Furnishings").transform;
            loftRoot.SetParent(manorRoot, false);

            GameObject teaCabinet   = Load<GameObject>(TeahouseDir + "B10_Tea_Display_Cabinet.fbx");
            GameObject lowCabinet   = Load<GameObject>(TeahouseDir + "B11_Low_Storage_Cabinet.fbx");
            GameObject foldScreen   = Load<GameObject>(TeahouseDir + "B12_Folding_Screen.fbx");
            GameObject bookStack    = Load<GameObject>(TeahouseDir + "E14_Stack_of_Stitched_Books.fbx");
            GameObject flowerVase   = Load<GameObject>(TeahouseDir + "E15_Celadon_Flower_Vase.fbx");
            GameObject pottedPlant  = Load<GameObject>(TeahouseDir + "E16_Potted_Plant.fbx");
            GameObject waterJar     = Load<GameObject>(TeahouseDir + "D04_Water_Jar.fbx");

            GameObject wineShelf    = Load<GameObject>(WuxiaInnDir + "WineShelf.fbx");
            GameObject prepShelf    = Load<GameObject>(WuxiaInnDir + "PrepShelf.fbx");
            GameObject rack         = Load<GameObject>(WuxiaInnDir + "Rack.fbx");
            GameObject washstand    = Load<GameObject>(WuxiaInnDir + "Washstand.fbx");
            GameObject screen       = Load<GameObject>(WuxiaInnDir + "Screen.fbx");
            GameObject wineUrn      = Load<GameObject>(WuxiaInnDir + "WineUrn.fbx");
            GameObject oilLamp      = Load<GameObject>(WuxiaInnDir + "OilLamp.fbx");
            GameObject bundle       = Load<GameObject>(WuxiaInnDir + "Bundle.fbx");
            GameObject basket       = Load<GameObject>(WuxiaInnDir + "Basket.fbx");

            int items = 0;

            // Back Wall Storage Row (localZ ~ -3.15, facing +Z)
            EnsureSolidCollider(PlaceLocal(teaCabinet, loftRoot, "Loft_TeaCabinet_Back",    new Vector3(-4.70f, 2.76f, -3.15f), Quaternion.identity, Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(wineShelf,  loftRoot, "Loft_WineShelf_Back",     new Vector3(-2.75f, 2.76f, -3.18f), Quaternion.identity, Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(lowCabinet, loftRoot, "Loft_LowCabinet_Back",    new Vector3(-0.90f, 2.76f, -3.12f), Quaternion.identity, Vector3.one)); items++;
            PlaceLocal(flowerVase, loftRoot, "Loft_BackCab_Vase",  new Vector3(-1.22f, 3.62f, -3.12f), Quaternion.identity, Vector3.one); items++;
            PlaceLocal(bookStack,  loftRoot, "Loft_BackCab_Books", new Vector3(-0.85f, 3.62f, -3.10f), Quaternion.Euler(0f, 18f, 0f), Vector3.one); items++;
            PlaceLocal(oilLamp,    loftRoot, "Loft_BackCab_Lamp",  new Vector3(-0.52f, 3.62f, -3.12f), Quaternion.identity, Vector3.one); items++;
            EnsureSolidCollider(PlaceLocal(wineUrn,    loftRoot, "Loft_WineUrn_StairSide",  new Vector3( 0.18f, 2.76f, -3.05f), Quaternion.Euler(0f, 15f, 0f), Vector3.one)); items++;

            // Left Wall Storage Row (localX ~ -5.35, facing +X)
            EnsureSolidCollider(PlaceLocal(rack,       loftRoot, "Loft_StorageRack_L",      new Vector3(-5.38f, 2.76f, -1.35f), Quaternion.Euler(0f, 90f, 0f), Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(prepShelf,  loftRoot, "Loft_PrepShelf_L",        new Vector3(-5.35f, 2.76f,  0.45f), Quaternion.Euler(0f, 90f, 0f), Vector3.one)); items++;
            PlaceLocal(bundle,     loftRoot, "Loft_Bundle_L",      new Vector3(-4.70f, 2.76f, -0.35f), Quaternion.Euler(0f, 25f, 0f), Vector3.one); items++;
            PlaceLocal(basket,     loftRoot, "Loft_Basket_L",      new Vector3(-4.65f, 2.76f, -2.10f), Quaternion.Euler(0f, 40f, 0f), Vector3.one); items++;

            // Front Wall Cabinets & Decor (localZ ~ +3.12, facing -Z)
            EnsureSolidCollider(PlaceLocal(lowCabinet,  loftRoot, "Loft_LowCabinet_Front",   new Vector3(-1.60f, 2.76f, 3.12f), Quaternion.Euler(0f, 180f, 0f), Vector3.one)); items++;
            PlaceLocal(flowerVase, loftRoot, "Loft_FrontCab_Vase",  new Vector3(-1.90f, 3.62f, 3.10f), Quaternion.identity, Vector3.one); items++;
            PlaceLocal(bookStack,  loftRoot, "Loft_FrontCab_Books", new Vector3(-1.40f, 3.62f, 3.12f), Quaternion.Euler(0f, -22f, 0f), Vector3.one); items++;
            EnsureSolidCollider(PlaceLocal(washstand,   loftRoot, "Loft_Washstand_Front",    new Vector3(-0.15f, 2.76f, 3.12f), Quaternion.Euler(0f, 180f, 0f), Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(pottedPlant, loftRoot, "Loft_PottedPlant_Corner", new Vector3( 0.78f, 2.76f, 3.02f), Quaternion.Euler(0f, 200f, 0f), Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(waterJar,    loftRoot, "Loft_WaterJar_Front",     new Vector3(-2.65f, 2.76f, 3.05f), Quaternion.Euler(0f, 15f, 0f), Vector3.one)); items++;

            // Secret Alcove Screens (conceals Chest_S1_Z2_TeaManorUpperFloor while leaving ~0.9m walkway near front wall)
            EnsureSolidCollider(PlaceLocal(screen,     loftRoot, "Loft_HiddenScreen_Main",  new Vector3(-3.35f, 2.76f, 1.70f), Quaternion.Euler(0f, 105f, 0f), Vector3.one)); items++;
            EnsureSolidCollider(PlaceLocal(foldScreen, loftRoot, "Loft_HiddenScreen_Side",  new Vector3(-3.85f, 2.76f, 0.55f), Quaternion.Euler(0f,  18f, 0f), Vector3.one)); items++;

            var nookLightGo = new GameObject("Loft_HiddenNookGlow");
            nookLightGo.transform.SetParent(loftRoot, false);
            nookLightGo.transform.localPosition = new Vector3(-4.75f, 3.55f, 2.45f);
            var nl = nookLightGo.AddComponent<Light>();
            nl.type = LightType.Point;
            nl.color = new Color(1.0f, 0.824f, 0.478f); // #FFD27A warm glint
            nl.range = 4.5f;
            nl.intensity = 1.25f;
            nl.shadows = LightShadows.None;

            // Real Interactable Hidden LootChest inside the 2nd-floor secret alcove
            string chestObjName = "Chest_S1_Z2_TeaManorUpperFloor";
            if (chestsRoot != null)
            {
                Transform oldChest = chestsRoot.Find(chestObjName);
                if (oldChest != null) Object.DestroyImmediate(oldChest.gameObject);

                GameObject rareChestPrefab = Load<GameObject>(RareChestPath);
                var chestGo = (GameObject)PrefabUtility.InstantiatePrefab(rareChestPrefab, chestsRoot);
                chestGo.name = chestObjName;
                chestGo.transform.SetPositionAndRotation(
                    manorRoot.TransformPoint(new Vector3(-4.95f, 2.76f, 2.65f)),
                    manorRoot.rotation * Quaternion.Euler(0f, 135f, 0f));

                foreach (var mb in chestGo.GetComponents<MonoBehaviour>())
                {
                    if (mb == null || mb.GetType().Name != "LootChest") continue;
                    var so = new SerializedObject(mb);
                    SetStringProp(so, "chestId", "stage1_v3_chest_z2_manor_2f");
                    SetStringProp(so, "chestDisplayName", "Rương Ẩn Lầu Hai Trà Quán");
                    SetStringProp(so, "lockedHintText", "Đang khóa");
                    SetEnumByName(so, "tier", "Rare");
                    SetIntProp(so, "gold", 1650);
                    SetIntProp(so, "stoneTier1", 12);
                    SetIntProp(so, "stoneTier2", 6);
                    SetIntProp(so, "stoneTier3", 2);
                    SetIntProp(so, "herbalPoultice", 2);
                    SetIntProp(so, "focusTea", 2);
                    SetIntProp(so, "ironSkinTonic", 1);
                    SetIntProp(so, "throwingKunai", 2);
                    SetStringProp(so, "unlockAccessoryId", "");
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(mb);
                }
            }

            return (items, chestObjName);
        }

        private static void SetStringProp(SerializedObject so, string name, string val)
        {
            var p = so.FindProperty(name);
            if (p != null && p.propertyType == SerializedPropertyType.String) p.stringValue = val;
        }

        private static void SetIntProp(SerializedObject so, string name, int val)
        {
            var p = so.FindProperty(name);
            if (p != null && p.propertyType == SerializedPropertyType.Integer) p.intValue = val;
        }

        private static void SetEnumByName(SerializedObject so, string name, string displayName)
        {
            var p = so.FindProperty(name);
            if (p == null || p.propertyType != SerializedPropertyType.Enum) return;
            for (int i = 0; i < p.enumDisplayNames.Length; i++)
            {
                if (string.Equals(p.enumDisplayNames[i], displayName, StringComparison.OrdinalIgnoreCase))
                {
                    p.enumValueIndex = i;
                    return;
                }
            }
        }

        private static int DisableFootprintFoliage(Transform stageRoot, Transform manorRoot)
        {
            Transform folRoot = stageRoot.Find("04_FoliageAndTrees");
            if (folRoot == null) return 0;

            int disabled = 0;
            string[] targetSubs = { "Trees", "BushesBambooAndStumps", "GrassAndDetails" };
            foreach (string subName in targetSubs)
            {
                Transform sub = folRoot.Find(subName);
                if (sub == null) continue;
                foreach (Transform child in sub)
                {
                    if (!child.gameObject.activeSelf) continue;
                    Vector3 lp = manorRoot.InverseTransformPoint(child.position);
                    if (Mathf.Abs(lp.x) <= 7.4f && lp.z >= -5.4f && lp.z <= 11.8f)
                    {
                        child.gameObject.SetActive(false);
                        disabled++;
                    }
                }
            }
            return disabled;
        }

        private static GameObject PlaceLocal(GameObject prefab, Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            Vector3 wPos = parent.TransformPoint(localPos);
            Quaternion wRot = parent.rotation * localRot;
            GameObject inst;
            bool hasBakedRot = Quaternion.Angle(prefab.transform.localRotation, Quaternion.identity) > 0.01f;
            if (hasBakedRot)
            {
                inst = new GameObject(name);
                inst.transform.SetParent(parent, false);
                inst.transform.SetPositionAndRotation(wPos, wRot);
                inst.transform.localScale = localScale;

                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, inst.transform);
                model.name = prefab.name + "_Model";
                model.transform.localPosition = Vector3.zero;
            }
            else
            {
                inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = name;
                inst.transform.SetPositionAndRotation(wPos, wRot);
                inst.transform.localScale = Vector3.Scale(prefab.transform.localScale, localScale);
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return inst;
        }

        private static void PlaceHangingLantern(Transform manorRoot, string name, Vector3 localPos, GameObject lanternPrefab, float intensity)
        {
            var lan = PlaceLocal(lanternPrefab, manorRoot, name, localPos, Quaternion.identity, Vector3.one * 1.05f);
            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(lan.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.68f, 0.36f);
            pt.range = 8.5f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;
        }

        private static void PlaceGroundedGateLantern(
            Transform manorRoot, MeshCollider terrainCol,
            GameObject timberPost, GameObject lanternArm, GameObject longLantern,
            string name, Vector3 localPos, float intensity)
        {
            Vector3 worldXZ = manorRoot.TransformPoint(localPos);
            float gy = SampleGroundY(terrainCol, worldXZ.x, worldXZ.z);

            var lanRoot = new GameObject(name).transform;
            lanRoot.SetParent(manorRoot, false);
            lanRoot.SetPositionAndRotation(new Vector3(worldXZ.x, gy - 0.04f, worldXZ.z), manorRoot.rotation);

            var post = PlaceLocal(timberPost, lanRoot, "Post", Vector3.zero, Quaternion.identity, new Vector3(0.95f, 0.95f, 0.95f));
            EnsureSolidCollider(post);

            var arm = PlaceLocal(lanternArm, lanRoot, "Arm", new Vector3(0f, 2.35f, 0.25f), Quaternion.identity, Vector3.one);
            if (arm.transform.childCount > 0)
            {
                Transform armModel = arm.transform.GetChild(0);
                armModel.localPosition = new Vector3(0.0f, 0.312f, -0.191f);
                armModel.localEulerAngles = new Vector3(270.0f, 90.0f, 0.0f);
            }

            var lan = PlaceLocal(longLantern, lanRoot, "Lantern", new Vector3(0f, 1.756f, 0.451f), Quaternion.identity, Vector3.one * 1.05f);
            var lightGo = new GameObject("LanternLight");
            lightGo.transform.SetParent(lan.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.745f, 0.463f);
            pt.range = 7.5f;
            pt.intensity = intensity;
            pt.shadows = LightShadows.None;
        }

        private static void AddLocalBoxCollider(Transform parent, string name, Vector3 localCenter, Vector3 size, Quaternion localRot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = localRot;
            go.isStatic = true;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void BuildLocalRampCollider(Transform parent, string name, Vector3 localStartTop, Vector3 localEndTop, float width, float thickness)
        {
            Vector3 dir = localEndTop - localStartTop;
            float len = dir.magnitude;
            Quaternion localRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Vector3 midTop = (localStartTop + localEndTop) * 0.5f;
            Vector3 localCenter = midTop - (localRot * Vector3.up) * (thickness * 0.5f);
            AddLocalBoxCollider(parent, name, localCenter, new Vector3(width, thickness, len + 0.4f), localRot);
        }

        private static void EnsureSolidCollider(GameObject go)
        {
            if (go == null) return;
            if (go.GetComponentInChildren<Collider>(true) != null) return;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) worldBounds.Encapsulate(renderers[i].bounds);
            if (worldBounds.size.sqrMagnitude < 0.0001f) return;

            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = go.transform.lossyScale;
            box.size = new Vector3(
                worldBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                worldBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                worldBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
        }

        private static float SampleGroundY(MeshCollider terrainCol, float x, float z)
        {
            if (terrainCol != null && terrainCol.Raycast(new Ray(new Vector3(x, 120f, z), Vector3.down), out RaycastHit hit, 220f))
            {
                return hit.point.y;
            }
            return Stage1MountainForestSetup.SampleTerrainHeightPublic(x, z);
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing required asset: " + path);
    }
}
