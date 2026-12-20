using System.Collections.Generic;
using System.IO;
using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Environment;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Online;
using SilentSemester.Systems.Persistence;
using SilentSemester.Systems.Pooling;
using SilentSemester.Systems.Spawning;
using SilentSemester.UI;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SilentSemester.EditorTools
{
    /// <summary>
    /// Builds ALL 10 UNIQUE Silent Semester campus level scenes (Level_01 through Level_10).
    /// - Every level has its own distinct 3D architectural layout, lighting mood, and props.
    /// - Every openable interior door leads into a REAL furnished room (zero doors opening to nowhere!).
    /// - Unused outer perimeter doors stay cleanly locked closed; Emergency Exit doors unlock once
    ///   the level objective is completed.
    /// - Tactical FPS HUD uses Bat [1] -> Pistol [2] -> SMG [3] -> Rifle [4] kill-based progression.
    /// </summary>
    public static class SilentSemesterLevelBuilder
    {
        [System.Serializable] private class LayoutItem { public string asset; public float[] position; public float[] rotation; }
        [System.Serializable] private class LayoutFile { public string area; public LayoutItem[] items; }

        private struct LevelMapSpec
        {
            public int LevelNumber;
            public string SceneName;
            public string AmbientHex;
            public string FogHex;
            public float FogDensity;
            public bool PlaceFuses;
        }

        private static readonly LevelMapSpec[] AllLevelSpecs =
        {
            new LevelMapSpec { LevelNumber = 1,  SceneName = "Level_01_HostelCorridor", AmbientHex = "#0D131E", FogHex = "#06090F", FogDensity = 0.015f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 2,  SceneName = "Level_02_HostelLockdown", AmbientHex = "#120C11", FogHex = "#090609", FogDensity = 0.017f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 3,  SceneName = "Level_03_Cafeteria",      AmbientHex = "#0E151E", FogHex = "#060A0F", FogDensity = 0.014f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 4,  SceneName = "Level_04_CafeteriaRush",  AmbientHex = "#130F0B", FogHex = "#090705", FogDensity = 0.016f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 5,  SceneName = "Level_05_Library",        AmbientHex = "#0B101B", FogHex = "#05080F", FogDensity = 0.016f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 6,  SceneName = "Level_06_LibraryArchive", AmbientHex = "#0A0C18", FogHex = "#05060F", FogDensity = 0.018f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 7,  SceneName = "Level_07_ComputerLab",    AmbientHex = "#09111D", FogHex = "#040910", FogDensity = 0.015f, PlaceFuses = true  },
            new LevelMapSpec { LevelNumber = 8,  SceneName = "Level_08_ServerWing",     AmbientHex = "#07121B", FogHex = "#03090F", FogDensity = 0.017f, PlaceFuses = true  },
            new LevelMapSpec { LevelNumber = 9,  SceneName = "Level_09_AuditoriumHall", AmbientHex = "#110C17", FogHex = "#08050C", FogDensity = 0.015f, PlaceFuses = false },
            new LevelMapSpec { LevelNumber = 10, SceneName = "Level_10_ProctorBoss",    AmbientHex = "#100B18", FogHex = "#07050D", FogDensity = 0.013f, PlaceFuses = false }
        };

        private static readonly Quaternion FbxYFix = Quaternion.Euler(0f, 180f, 0f);
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        [MenuItem("Tools/Silent Semester/Build All 10 Unique Campus Levels")]
        public static string BuildAllCampusScenes()
        {
            PrefabCache.Clear();
            var report = new System.Text.StringBuilder();
            var buildList = new List<EditorBuildSettingsScene>();

            string menuPath = "Assets/_Project/Scenes/MainMenu.unity";
            if (File.Exists(menuPath))
                buildList.Add(new EditorBuildSettingsScene(menuPath, true));

            foreach (var spec in AllLevelSpecs)
            {
                string scenePath = $"Assets/_Project/Scenes/Levels/{spec.SceneName}.unity";
                string res = BuildSingleLevelScene(spec, scenePath);
                report.AppendLine(res);
                buildList.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            string protoPath = "Assets/_Project/Scenes/Levels/Prototype_Corridor.unity";
            if (File.Exists(protoPath))
                buildList.Add(new EditorBuildSettingsScene(protoPath, true));

            EditorBuildSettings.scenes = buildList.ToArray();
            AssetDatabase.SaveAssets();

            if (File.Exists(menuPath))
                EditorSceneManager.OpenScene(menuPath);
            else
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/Levels/Level_01_HostelCorridor.unity");

            Debug.Log("[Silent Semester] Built all 10 UNIQUE Campus Level Scenes + Build Settings:\n" + report);
            return report.ToString();
        }

        [MenuItem("Tools/Silent Semester/Reset Saved Progress (Fresh Bat-Only Run)")]
        public static void ResetSavedProgressForFreshRun()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("[Silent Semester] Cleared PlayerPrefs — next Play starts fresh with 0 kills, 0 coins, and Cricket Bat [1] only.");
            EditorUtility.DisplayDialog("Silent Semester", "Saved progress reset! Next Play starts fresh at Level 1 with Cricket Bat [1] only.", "OK");
        }

        private static string BuildSingleLevelScene(LevelMapSpec spec, string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");

            var area = new GameObject($"Area_Level{spec.LevelNumber:00}");
            var floorTiles = new List<Bounds>();

            // 1. Construct this level's unique 3D campus architecture & connected rooms
            switch (spec.LevelNumber)
            {
                case 1:  BuildMap01_HostelCorridorAndDorms(area.transform); break;
                case 2:  BuildMap02_HostelEastWingLShape(area.transform); break;
                case 3:  BuildMap03_CafeteriaWithPantry(area.transform); break;
                case 4:  BuildMap04_KitchenAndStorageWing(area.transform); break;
                case 5:  BuildMap05_MainLibrary(area.transform); break;
                case 6:  BuildMap06_LibraryArchiveMaze(area.transform); break;
                case 7:  BuildMap07_ComputerLabAndAnnex(area.transform); break;
                case 8:  BuildMap08_ServerTwinChambers(area.transform); break;
                case 9:  BuildMap09_AuditoriumFoyerAndBackstage(area.transform); break;
                case 10: BuildMap10_AuditoriumBossArena(area.transform); break;
            }

            foreach (var t in area.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;

            // Collect real floor tile bounds (each 4m x 4m floor slab)
            var overallFloorBounds = new Bounds();
            bool hasFloor = false;
            foreach (Transform child in area.transform)
            {
                CollectFloorBoundsRecursive(child, floorTiles, ref overallFloorBounds, ref hasFloor);
            }

            // Apply realistic CoD-style per-level interior lighting, flickering fluorescents,
            // theme accent lights, moonlight window spills, and URP ReflectionProbe (ZERO punctual shadows!)
            ApplyRealisticCampusLighting(spec.LevelNumber, area.transform, overallFloorBounds);

            // Locate Emergency Exit sign (if placed) so Exit doors and Exit trigger align with it!
            Vector3? exitSignPos = FindEmergencyExitSignPosition(area.transform);

            // 2. Classify EVERY door leaf:
            //    - Real interior door (floor on BOTH sides) -> PassableRoomDoor (swings open into real room!)
            //    - Emergency Exit door (near Exit Sign)     -> LevelExitDoor (locked until objective done!)
            //    - Outer wall door with NO room behind      -> LockedExteriorDoor (firmly closed, NEVER opens into void!)
            var passableDoorColliders = new List<Collider>();
            int roomDoors = 0, exitDoors = 0, lockedDoors = 0;

            foreach (var t in area.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("PF_SM_Door_")) continue;

                // Doors are already snapped cleanly closed in InstantiateLayoutJson / BuildModularTileMap
                var doorBounds = GetHierarchyBounds(t);
                Vector3 doorCenter = doorBounds.center;

                // Determine doorway normal perpendicular to the closed door's wide horizontal face
                Vector3 normal = doorBounds.size.x >= doorBounds.size.z ? Vector3.forward : Vector3.right;
                bool sideAHasFloor = HasFloorTileAt(floorTiles, doorCenter + normal * 1.25f);
                bool sideBHasFloor = HasFloorTileAt(floorTiles, doorCenter - normal * 1.25f);
                bool isRealInterior = sideAHasFloor && sideBHasFloor;

                bool isExitDoor = exitSignPos.HasValue &&
                    Vector2.Distance(new Vector2(doorCenter.x, doorCenter.z), new Vector2(exitSignPos.Value.x, exitSignPos.Value.z)) <= 2.4f;

                var doorComp = t.GetComponent<InteractiveDoor>() ?? t.gameObject.AddComponent<InteractiveDoor>();
                if (isRealInterior)
                {
                    // EVERY level spawns the player inside a dedicated safe starting room behind a manual [E] door!
                    bool isSpawnRoomDoor =
                        (spec.LevelNumber == 1 && Vector2.Distance(new Vector2(doorCenter.x, doorCenter.z), new Vector2(-2.0f, -4.0f)) <= 1.2f) ||
                        (spec.LevelNumber == 3 && Vector2.Distance(new Vector2(doorCenter.x, doorCenter.z), new Vector2(-6.0f, 0.0f)) <= 1.8f) ||
                        ((spec.LevelNumber == 2 || spec.LevelNumber == 4 || spec.LevelNumber == 5 || spec.LevelNumber == 6 || spec.LevelNumber == 7 || spec.LevelNumber == 10) &&
                            Vector2.Distance(new Vector2(doorCenter.x, doorCenter.z), new Vector2(0.0f, -6.0f)) <= 1.4f) ||
                        ((spec.LevelNumber == 8 || spec.LevelNumber == 9) &&
                            Vector2.Distance(new Vector2(doorCenter.x, doorCenter.z), new Vector2(0.0f, -2.0f)) <= 1.4f);

                    float swingAngle = t.name.Contains("_Leaf_R") ? -88f : 88f;
                    roomDoors++;

                    // Add bidirectional NavMeshLink across EVERY interior doorway:
                    // - Always active for regular connecting room doors (zombies roam between rooms)
                    // - Starts disabled on [E] spawn doors and enables automatically once opened!
                    var linkGo = new GameObject($"DoorNavLink_{roomDoors}");
                    linkGo.transform.SetParent(area.transform, false);
                    linkGo.transform.position = new Vector3(doorCenter.x, 0.05f, doorCenter.z);
                    var link = linkGo.AddComponent<NavMeshLink>();
                    link.width = 0.85f;
                    link.bidirectional = true;
                    link.autoUpdate = false;
                    link.startPoint = normal * 0.95f;
                    link.endPoint = -normal * 0.95f;
                    if (isSpawnRoomDoor) link.enabled = false;

                    // Leave 1-2 eerie non-spawn dorm/side doors cracked slightly ajar (20-24 deg) for survival-horror tension!
                    float ajar = (!isSpawnRoomDoor && (roomDoors == 2 || roomDoors == 4))
                        ? (swingAngle > 0f ? 22f : -22f)
                        : 0f;
                    doorComp.Configure(DoorBehavior.PassableRoomDoor, swingAngle, manualInteract: isSpawnRoomDoor, navLink: link, ajarAngle: ajar);

                    foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    {
                        c.enabled = false; // Open during NavMesh bake so player & zombies roam between rooms!
                        passableDoorColliders.Add(c);
                    }
                }
                else if (isExitDoor)
                {
                    float swingDir = t.name.Contains("_Leaf_R") ? -85f : 85f;
                    doorComp.Configure(DoorBehavior.LevelExitDoor, swingDir);
                    exitDoors++;
                }
                else
                {
                    // Unused exterior door -> stays locked shut so it NEVER reveals void!
                    doorComp.Configure(DoorBehavior.LockedExteriorDoor, 0f);
                    lockedDoors++;
                }
            }

            // Also temporarily disable narrow interior DoorFrame trim colliders during NavMesh bake
            // so the 0.5m-radius NavMeshAgent bridges cleanly through 0.9m single doorways into all side rooms!
            foreach (var t in area.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("PF_MOD_DoorFrame_")) continue;
                var fb = GetHierarchyBounds(t);
                Vector3 nrm = fb.size.x >= fb.size.z ? Vector3.forward : Vector3.right;
                if (HasFloorTileAt(floorTiles, fb.center + nrm * 1.25f) && HasFloorTileAt(floorTiles, fb.center - nrm * 1.25f))
                {
                    foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    {
                        c.enabled = false;
                        passableDoorColliders.Add(c);
                    }
                }
            }

            // 2b. Remove any decorative furniture accidentally blocking an Exit Door (2.0m) or Interior Room Door (1.25m)!
            ClearPropsBlockingAllDoorwaysAndExits(area.transform);

            // 2c. Disable physics colliders on lightweight chairs/trays/bins so zombies & players never jam on chair legs!
            foreach (var t in area.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("PF_SM_Chair_") || t.name.Contains("PF_SM_Bench_Cafeteria") ||
                    t.name.Contains("PF_SM_Tray_Food") || t.name.Contains("PF_SM_TrashBin"))
                {
                    foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
            }

            // 3. Add exact per-tile floor colliders + exact outer perimeter wall colliders
            BuildPerTileFloorAndPerimeterColliders(area.transform, floorTiles, envLayer);
            Physics.SyncTransforms();

            // 4. Bake NavMeshSurface with fine voxel resolution & interior doors open (clean lanes around furniture!)
            var navSurface = area.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.layerMask = 1 << envLayer;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.overrideVoxelSize = true;
            navSurface.voxelSize = 0.12f;
            navSurface.BuildNavMesh();

            // Snap every DoorNavLink start/end cleanly onto the baked NavMesh height on both sides (handles raised stages & tiles!)
            foreach (var nl in area.GetComponentsInChildren<NavMeshLink>(true))
            {
                Vector3 wStart = nl.transform.TransformPoint(nl.startPoint);
                Vector3 wEnd = nl.transform.TransformPoint(nl.endPoint);
                if (NavMesh.SamplePosition(wStart, out NavMeshHit sh, 1.6f, NavMesh.AllAreas))
                    nl.startPoint = nl.transform.InverseTransformPoint(sh.position);
                if (NavMesh.SamplePosition(wEnd, out NavMeshHit eh, 1.6f, NavMesh.AllAreas))
                    nl.endPoint = nl.transform.InverseTransformPoint(eh.position);
                if (nl.enabled) nl.UpdateLink();
            }

            // Re-enable interior door leaf colliders (InteractiveDoor toggles them when swinging open)
            foreach (var c in passableDoorColliders) c.enabled = true;
            Physics.SyncTransforms();

            // 5. Sample walkable points strictly inside real room interiors
            var walkable = SampleWalkableInsideFloors(floorTiles, 0.85f);
            var mainCluster = FindLargestConnectedWalkableCluster(walkable);

            // Keep default Player spawn inside the main building (X <= -0.4, Z <= -0.4) so it never lands inside an attached side spawn room!
            var mainInteriorPts = new List<Vector3>();
            foreach (var p in mainCluster)
                if (p.x <= -0.4f && p.z <= -0.4f && p.z >= -11.5f) mainInteriorPts.Add(p);
            if (mainInteriorPts.Count == 0) mainInteriorPts = mainCluster;

            Vector3 playerSpawn = PickExtremePoint(mainInteriorPts, preferMaxX: true, centerZ: overallFloorBounds.center.z);
            Vector3 exitPos = exitSignPos.HasValue
                ? SnapExitPointToDoorThreshold(exitSignPos.Value, mainCluster)
                : PickFarthestPoint(mainCluster, playerSpawn);
            if (Vector3.Distance(exitPos, playerSpawn) < 5f)
                exitPos = PickFarthestPoint(mainCluster, playerSpawn);

            // Collect all doorway centers so UpgradeStation & QuietZone never block doors
            var doorCenters = new List<Vector3>();
            foreach (var d in area.GetComponentsInChildren<InteractiveDoor>(true))
                doorCenters.Add(d.transform.position);

            List<Vector3> enemySpawns = PickSpreadPoints(mainCluster, playerSpawn, 5, minDistFromPlayer: 4.8f);
            FindCleanStationPlacement(mainInteriorPts, playerSpawn, exitPos, doorCenters, envLayer, out Vector3 stationPos, out Quaternion stationRot);
            Vector3 quietPos = FindCleanOpenFloorSpot(mainInteriorPts, playerSpawn, doorCenters, envLayer, 3.6f, 8.5f, stationPos);
            Vector3? customPlayerLookTarget = null;

            // Level 1 atmospheric opening: Player wakes up INSIDE Dorm Room 101 facing the doorway,
            // while all 5 zombies roam freely out in the main Hostel Corridor!
            if (spec.LevelNumber == 1)
            {
                if (NavMesh.SamplePosition(new Vector3(-2.0f, 0.2f, -5.5f), out NavMeshHit dormHit, 1.5f, NavMesh.AllAreas))
                {
                    playerSpawn = dormHit.position;
                    customPlayerLookTarget = new Vector3(-2.0f, 0f, -3.5f); // Face straight toward Dorm 101 door!
                }

                // Keep all 5 Level 1 zombie spawn points strictly inside the main corridor (Z in [-3.4..-0.6], X <= -5.5)
                var corridorPts = new List<Vector3>();
                foreach (var p in mainCluster)
                {
                    if (p.z >= -3.5f && p.z <= -0.5f && p.x <= -5.2f)
                        corridorPts.Add(p);
                }
                if (corridorPts.Count >= 5)
                    enemySpawns = PickSpreadPoints(corridorPts, new Vector3(-2f, 0f, -2f), 5, minDistFromPlayer: 3.5f);

                // Keep UpgradeStation and QuietZone neatly in the corridor (never blocking Dorm 101's doorway!)
                if (NavMesh.SamplePosition(new Vector3(-4.2f, 0.2f, -0.75f), out NavMeshHit stHit, 1.5f, NavMesh.AllAreas))
                {
                    stationPos = stHit.position;
                    stationRot = Quaternion.identity;
                }
                if (NavMesh.SamplePosition(new Vector3(-6.4f, 0.2f, -3.1f), out NavMeshHit qzHit, 1.5f, NavMesh.AllAreas))
                    quietPos = qzHit.position;
            }

            // Level 3 atmospheric opening: Player wakes up INSIDE the attached Staff Entry Room (X=[-8..-4], Z=[0..+4])
            // facing South toward the [E] double doors leading out into the Cafeteria!
            if (spec.LevelNumber == 3)
            {
                if (NavMesh.SamplePosition(new Vector3(-6.0f, 0.2f, 2.2f), out NavMeshHit roomHit, 1.5f, NavMesh.AllAreas))
                {
                    playerSpawn = roomHit.position;
                    customPlayerLookTarget = new Vector3(-6.0f, 0f, -1.5f);
                }

                var hallPts = new List<Vector3>();
                foreach (var p in mainCluster)
                {
                    if (p.z <= -2.0f) hallPts.Add(p);
                }
                if (hallPts.Count >= 5)
                    enemySpawns = PickSpreadPoints(hallPts, new Vector3(-6f, 0f, 0f), 5, minDistFromPlayer: 3.5f);
            }

            // Levels 2, 4, 5, 6, 7, 10: Player spawns safely INSIDE the East Entry Room (2, -6) facing West toward the [E] door!
            if (spec.LevelNumber == 2 || spec.LevelNumber == 4 || spec.LevelNumber == 5 || spec.LevelNumber == 6 || spec.LevelNumber == 7 || spec.LevelNumber == 10)
            {
                if (NavMesh.SamplePosition(new Vector3(2.2f, 0.2f, -6.0f), out NavMeshHit eastRoomHit, 1.6f, NavMesh.AllAreas))
                {
                    playerSpawn = eastRoomHit.position;
                    customPlayerLookTarget = new Vector3(-1.5f, 0f, -6.0f);
                }
            }
            // Levels 8 & 9: Player spawns safely INSIDE the East Entry Room (2, -2) facing West toward the [E] door!
            if (spec.LevelNumber == 8 || spec.LevelNumber == 9)
            {
                if (NavMesh.SamplePosition(new Vector3(2.2f, 0.2f, -2.0f), out NavMeshHit eastTopHit, 1.6f, NavMesh.AllAreas))
                {
                    playerSpawn = eastTopHit.position;
                    customPlayerLookTarget = new Vector3(-1.5f, 0f, -2.0f);
                }
            }

            // 6. Atmospheric lighting + post-processing
            SetupLightingAndVolume(spec.AmbientHex, spec.FogHex, spec.FogDensity);

            // 7. Systems (Noise, Pool, Siren, Economy, Level, RoomSpawner, Audio, Leaderboard)
            var roomSpawnPoints = BuildRoomSpawnPointsForLevel(spec.LevelNumber, area.transform);
            var systems = SetupSystems(enemySpawns, roomSpawnPoints);

            // 8. Player_FPS + Cinemachine 3 FPS Camera
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player_FPS.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.name = "Player_FPS";
            player.transform.position = playerSpawn + Vector3.up * 0.05f;
            Vector3 lookTarget = customPlayerLookTarget ?? exitPos;
            Vector3 lookDir = lookTarget - playerSpawn; lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
                player.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            SetupFpsCamera(player);

            // 9. Gameplay Props (UpgradeStation flush against clean wall, QuietZone, ExitZone, Medkit, Ammo, Fuses, Clues)
            PlaceGameplayProps(spec.LevelNumber, stationPos, stationRot, quietPos, exitPos, mainCluster, playerSpawn, spec.PlaceFuses);
            AddCampusHorrorStorytelling(spec.LevelNumber, area.transform, GameObject.Find("GameplayProps")?.transform, overallFloorBounds, playerSpawn, exitPos);
            GroundAllSceneMedkits();

            // 9b. Atmospheric Nighttime Campus Exterior Diorama (dark asphalt road, trees, streetlamps & moon
            // outside every window and damaged wall hole so players never stare into empty black void!)
            AddNightCampusExteriorDiorama(overallFloorBounds);

            // 9c. Task 10 Optimization: Mark static architecture & exterior diorama meshes BatchingStatic
            // (skipping animated doors/pickups/lights) to slash URP Draw Calls & SetPass Calls!
            MarkStaticBatching(area.transform);
            var extVista = GameObject.Find("NightCampus_ExteriorVista");
            if (extVista != null) MarkStaticBatching(extVista.transform);

            // 10. Tactical FPS HUD (Bat Starter -> Pistol -> SMG -> Rifle) + Shop + Pause + Settings
            BuildTacticalHudCanvas(player, systems);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);

            var path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            NavMesh.CalculatePath(enemySpawns.Count > 0 ? enemySpawns[0] : exitPos, playerSpawn, filter, path);

            return $"{spec.SceneName}: Saved={saved} | Rooms={roomSpawnPoints.Count} | RoomDoors={roomDoors}, ExitDoors={exitDoors}, LockedOuter={lockedDoors} | Walk={mainCluster.Count} | Path={path.status}";
        }

        // =========================================================================================
        // 10 UNIQUE CAMPUS MAP BUILDERS (Every Level Has a Distinct Layout & Real Connected Rooms!)
        // =========================================================================================

        private static void BuildMap01_HostelCorridorAndDorms(Transform root)
        {
            // Main 16m x 4m Hostel Corridor (X=[-16..0], Z=[-4..0])
            InstantiateLayoutJson("Layout_HostelCorridor.json", root, Vector3.zero, 0f, skipSharedNorthDoor: false);

            // Remove the obvious corridor-end Emergency Exit sign so the corridor-end double doors
            // become a believable LOCKED DECOY door — the real exit is hidden inside Dorm 105 SW!
            var oldSigns = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("PF_SM_Sign_EmergencyExit")) oldSigns.Add(t.gameObject);
            foreach (var s in oldSigns) Object.DestroyImmediate(s);

            // Attach ALL 5 REAL furnished Hostel Dorm Rooms behind ALL 5 corridor doors
            // so EVERY dorm door in Level 1 opens into a real bedroom!
            InstantiateLayoutJson("Layout_HostelRoom.json", root, new Vector3(0f, 0f, -4f), 0f, skipSharedNorthDoor: true);      // Dorm 101 South-East (-2, -4)
            InstantiateLayoutJson("Layout_HostelRoom.json", root, new Vector3(-8f, 0f, -4f), 0f, skipSharedNorthDoor: true);     // Dorm 103 South-Mid  (-10, -4)
            InstantiateLayoutJson("Layout_HostelRoom.json", root, new Vector3(-12f, 0f, -4f), 0f, skipSharedNorthDoor: true);    // Dorm 105 South-West (-14, -4) -> HIDDEN EXIT!
            InstantiateLayoutJson("Layout_HostelRoom.json", root, new Vector3(-4f, 0f, 0f), 180f, skipSharedNorthDoor: true);    // Dorm 102 North-East (-2, 0)
            InstantiateLayoutJson("Layout_HostelRoom.json", root, new Vector3(-12f, 0f, 0f), 180f, skipSharedNorthDoor: true);   // Dorm 104 North-West (-10, 0)

            // Replace Dorm 105 SW's outer South wall (-14, -8) with the hidden Emergency Exit double doors!
            var dormExitRem = new List<GameObject>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("PF_MOD_Wall_4m_") && !t.name.Contains("PF_MOD_Window_4m_")) continue;
                var wb = GetHierarchyBounds(t);
                if (Vector2.Distance(new Vector2(wb.center.x, wb.center.z), new Vector2(-14f, -8f)) <= 0.95f)
                    dormExitRem.Add(t.gameObject);
            }
            foreach (var w in dormExitRem) Object.DestroyImmediate(w);

            PlaceEnvPiece(root, "MOD_Wall_4m_DoubleDoor", new Vector3(-12f, 0f, -8f), 0f);
            PlaceEnvPiece(root, "MOD_DoorFrame_Double", new Vector3(-12f, 0f, -8f), 0f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_L", new Vector3(-13.05f, 0f, -8f), 0f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_R", new Vector3(-14.96f, 0f, -8f), 0f);
            PlaceProp(root, "SM_Sign_EmergencyExit", new Vector3(-14.0f, 0f, -7.86f), 0f);
        }

        private static void BuildMap02_HostelEastWingLShape(Transform root)
        {
            // Spacious BIGGER Level 2 Hostel East Wing:
            // Wide 20m x 8m Main Wing & Common Lounge + South Cross-Wing + 3 Real Furnished Connected Dorm Rooms!
            var tiles = new HashSet<Vector2Int>
            {
                // Wide 20m x 8m East-West Wing (X=[-20..0], Z=[-8..0])
                new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(-2, 0), new Vector2Int(-3, 0), new Vector2Int(-4, 0),
                new Vector2Int(0,-1), new Vector2Int(-1,-1), new Vector2Int(-2,-1), new Vector2Int(-3,-1), new Vector2Int(-4,-1),
                // South Concrete Cross-Wing (X=[-20..-16], Z=[-16..-8])
                new Vector2Int(-4,-2), new Vector2Int(-4,-3),
                // 3 Connected Furnished Dorm Rooms (zombies & player can roam right into all 3!)
                new Vector2Int(0, -2),   // Dorm A South-East (X=[-4..0], Z=[-12..-8])
                new Vector2Int(-2,-2),   // Dorm B South-Mid  (X=[-12..-8], Z=[-12..-8])
                new Vector2Int(-2, 1),   // Dorm C North-Mid  (X=[-12..-8], Z=[0..4])
                // Safe Player Starting Room on East (X=[0..4], Z=[-8..-4])
                new Vector2Int(1, -1)
            };

            var floorOverride = new Dictionary<Vector2Int, string>
            {
                { new Vector2Int(-4, 0),  "MOD_Floor_4m_Concrete" },
                { new Vector2Int(-4, -1), "MOD_Floor_4m_Concrete" },
                { new Vector2Int(-4, -2), "MOD_Floor_4m_Concrete" },
                { new Vector2Int(-4, -3), "MOD_Floor_4m_Concrete" },
                { new Vector2Int(-1, -1), "MOD_Floor_4m_Carpet" },
                { new Vector2Int(-2, -1), "MOD_Floor_4m_Carpet" }
            };

            // Passable interior doorways into all 3 dorm rooms, the south concrete wing & Player's East Entry Room
            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(0, -1),  new Vector2Int(0, -2),  false),
                (new Vector2Int(-2, -1), new Vector2Int(-2, -2), false),
                (new Vector2Int(-2, 0),  new Vector2Int(-2, 1),  false),
                (new Vector2Int(-4, -1), new Vector2Int(-4, -2), false),
                (new Vector2Int(0, -1),  new Vector2Int(1, -1),  false)
            };

            BuildModularTileMap(root, tiles, "MOD_Floor_4m_Lino", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-4, -3), exitDir: Vector2Int.down);

            // Furnish Dorm A (0, -2)
            PlaceProp(root, "SM_Bed_Single", new Vector3(-0.9f, 0f, -10.8f), 0f);
            PlaceProp(root, "SM_Desk_Student", new Vector3(-3.1f, 0f, -10.9f), 0f);
            PlaceProp(root, "SM_Chair_Student", new Vector3(-3.1f, 0f, -10.0f), 180f);
            PlaceProp(root, "SM_Wardrobe", new Vector3(-0.55f, 0f, -8.8f), -90f);

            // Furnish Dorm B (-2, -2)
            PlaceProp(root, "SM_Bed_Single", new Vector3(-8.9f, 0f, -10.8f), 0f);
            PlaceProp(root, "SM_Desk_Student", new Vector3(-11.1f, 0f, -10.9f), 0f);
            PlaceProp(root, "SM_Wardrobe", new Vector3(-8.55f, 0f, -8.8f), -90f);

            // Furnish Dorm C (-2, 1) & Safe East Entry Room (1, -1)
            PlaceProp(root, "SM_Bed_Single", new Vector3(-11.0f, 0f, 2.8f), 180f);
            PlaceProp(root, "SM_Desk_Student", new Vector3(-8.9f, 0f, 2.8f), 180f);
            PlaceProp(root, "SM_Wardrobe", new Vector3(-11.4f, 0f, 0.9f), 90f);
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -6f), Vector2Int.left, "Hostel");

            // Spacious Wing & Common Lounge Props (plenty of room to maneuver!)
            PlaceProp(root, "MOD_Column_Square", new Vector3(-8.0f, 0f, -4.0f), 0f);
            PlaceProp(root, "MOD_Column_Square", new Vector3(-14.0f, 0f, -4.0f), 0f);
            PlaceProp(root, "SM_Locker_Bank_4", new Vector3(-5.8f, 0f, -0.45f), 0f);
            PlaceProp(root, "SM_Locker_Bank_4_Open", new Vector3(-19.5f, 0f, -6.0f), 90f);
            PlaceProp(root, "SM_Bench_Corridor", new Vector3(-5.8f, 0f, -7.4f), 180f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-10.5f, 0f, -5.6f), 0f);
            PlaceProp(root, "SM_NoticeBoard_University", new Vector3(-2.0f, 0f, -0.14f), 180f);
            PlaceProp(root, "SM_VendingMachine", new Vector3(-16.55f, 0f, -13.8f), -90f);
            PlaceProp(root, "SM_FireExtinguisher", new Vector3(-19.85f, 0f, -2.0f), 90f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-13.5f, 0f, -7.86f), 0f);
            PlaceProp(root, "SM_TrashBin", new Vector3(-19.4f, 0f, -15.4f), 0f);
        }

        private static void BuildMap03_CafeteriaWithPantry(Transform root)
        {
            // Base 12m x 8m University Cafeteria (X=[-12..0], Z=[-8..0])
            InstantiateLayoutJson("Layout_Cafeteria.json", root, Vector3.zero, 0f, skipSharedNorthDoor: false);

            // Remove the layout's old North exit sign (since the North double doors now connect to our Staff Entry spawn room)
            var oldSigns = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("PF_SM_Sign_EmergencyExit")) oldSigns.Add(t.gameObject);
            foreach (var s in oldSigns) Object.DestroyImmediate(s);

            // Attach a REAL furnished 4m x 4m Staff Entry Room behind Cafeteria's North double doors (X=[-8..-4], Z=[0..+4])
            // so the player spawns safely INSIDE this side room and presses [E] to step out into the Cafeteria!
            PlaceEnvPiece(root, "MOD_Floor_4m_CeramicTile", new Vector3(-4f, 0f, 4f), 0f);
            PlaceEnvPiece(root, "MOD_Ceiling_4m_Tiles", new Vector3(-4f, 0f, 4f), 0f);
            PlaceEnvPiece(root, "MOD_Wall_4m_Window", new Vector3(-4f, 0f, 4f), 0f);
            PlaceEnvPiece(root, "MOD_Window_4m_Insert", new Vector3(-4f, 0f, 4f), 0f);
            PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(-4f, 0f, 4f), -90f);
            PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(-8f, 0f, 4f), -90f);
            PlaceEnvPiece(root, "SM_Light_Ceiling_Fluorescent", new Vector3(-6f, 3.0f, 2f), 0f);
            PlaceProp(root, "SM_Desk_Student", new Vector3(-4.8f, 0f, 3.1f), 180f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-4.8f, 0f, 2.2f), 0f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-7.4f, 0f, 2.6f), 90f);
            PlaceProp(root, "SM_TrashBin", new Vector3(-7.5f, 0f, 0.7f), 0f);

            // Replace plain South-West wall (-12, -4) or leave solid; HIDE the Emergency Exit inside a newly
            // attached South-West Kitchen Loading Alcove (-2, -2) behind a swinging interior door at (-10, -8)!
            AttachJsonSideRoom(root, new Vector2Int(-2, -2), Vector2Int.up, "MOD_Floor_4m_Concrete", false, "Cafeteria");

            var exitWallRem = new List<GameObject>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("PF_MOD_Wall_4m_Plain") && Vector2.Distance(new Vector2(GetHierarchyBounds(t).center.x, GetHierarchyBounds(t).center.z), new Vector2(-10f, -12f)) < 0.9f)
                    exitWallRem.Add(t.gameObject);
            foreach (var w in exitWallRem) Object.DestroyImmediate(w);

            PlaceEnvPiece(root, "MOD_Wall_4m_DoubleDoor", new Vector3(-8f, 0f, -12f), 0f);
            PlaceEnvPiece(root, "MOD_DoorFrame_Double", new Vector3(-8f, 0f, -12f), 0f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_L", new Vector3(-9.05f, 0f, -12f), 0f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_R", new Vector3(-10.96f, 0f, -12f), 0f);
            PlaceProp(root, "SM_Sign_EmergencyExit", new Vector3(-10.0f, 0f, -11.86f), 0f);

            // Attach 4 richly furnished Cafeteria side rooms (Pantry, Kitchen, Storage, Service)!
            AttachJsonSideRoom(root, new Vector2Int(-2, 1), Vector2Int.down, "MOD_Floor_4m_Concrete",    false, "Cafeteria");
            AttachJsonSideRoom(root, new Vector2Int(0, 1),  Vector2Int.down, "MOD_Floor_4m_CeramicTile", false, "Cafeteria");
            AttachJsonSideRoom(root, new Vector2Int(1, -1), Vector2Int.left, "MOD_Floor_4m_Concrete",    false, "Cafeteria");
            AttachJsonSideRoom(root, new Vector2Int(1, 0),  Vector2Int.left, "MOD_Floor_4m_Concrete",    false, "Cafeteria");
        }

        private static void BuildMap04_KitchenAndStorageWing(Transform root)
        {
            // Twin-Zone 20m x 8m Kitchen (CeramicTile) + Supply Storage Warehouse (Concrete)
            var tiles = new HashSet<Vector2Int>();
            var floorOverride = new Dictionary<Vector2Int, string>();
            for (int gx = 0; gx >= -4; gx--)
            {
                for (int gz = 0; gz >= -1; gz--)
                {
                    var cell = new Vector2Int(gx, gz);
                    tiles.Add(cell);
                    if (gx <= -3) floorOverride[cell] = "MOD_Floor_4m_Concrete";
                }
            }

            // Add 2 enclosed North utility/cold-storage side rooms + Safe East Player Entry Room (1, -1)!
            tiles.Add(new Vector2Int(-2, 1)); floorOverride[new Vector2Int(-2, 1)] = "MOD_Floor_4m_Concrete";
            tiles.Add(new Vector2Int(-4, 1)); floorOverride[new Vector2Int(-4, 1)] = "MOD_Floor_4m_Concrete";
            tiles.Add(new Vector2Int(1, -1)); floorOverride[new Vector2Int(1, -1)] = "MOD_Floor_4m_CeramicTile";

            // Dividing wall between Kitchen (gx=-2) and Storage Warehouse (gx=-3) + side room doors + Player Entry door!
            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-2, 0), new Vector2Int(-3, 0), false),
                (new Vector2Int(-2, 0), new Vector2Int(-2, 1), false),
                (new Vector2Int(-4, 0), new Vector2Int(-4, 1), false),
                (new Vector2Int(0, -1), new Vector2Int(1, -1), false)
            };
            // Solid divider wall on the lower half (gx=-2, gz=-1) | (gx=-3, gz=-1)
            var solidDividers = new List<(Vector2Int a, Vector2Int b)>
            {
                (new Vector2Int(-2, -1), new Vector2Int(-3, -1))
            };

            // Hidden inside the North-West Loading Annex Room (-4, 1) behind the Warehouse divider & Annex door!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_CeramicTile", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-4, 1), exitDir: Vector2Int.up, solidDividers: solidDividers);

            // Kitchen & Serving Area props (X=[-12..0], Z=[-8..0])
            PlaceProp(root, "SM_Counter_Serving", new Vector3(-2.5f, 0f, -3.8f), 0f);
            PlaceProp(root, "SM_Counter_Serving", new Vector3(-6.2f, 0f, -3.8f), 0f);
            PlaceProp(root, "SM_Table_Cafeteria", new Vector3(-3.0f, 0f, -6.4f), 0f);
            PlaceProp(root, "SM_Bench_Cafeteria", new Vector3(-3.0f, 0f, -5.5f), 0f);
            PlaceProp(root, "SM_Table_Cafeteria", new Vector3(-8.5f, 0f, -6.4f), 0f);
            PlaceProp(root, "SM_VendingMachine", new Vector3(-0.6f, 0f, -1.2f), -90f);
            PlaceProp(root, "SM_VendingMachine", new Vector3(-0.6f, 0f, -2.5f), -90f);
            PlaceProp(root, "SM_Tray_Food", new Vector3(-2.5f, 0.92f, -3.8f), 15f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-6.0f, 0f, -0.14f), 180f);

            // Storage Warehouse props (X=[-20..-12], Z=[-8..0]) — kept well clear of West Exit Door (-20, -6)!
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-14.0f, 0f, -7.1f), 0f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-16.2f, 0f, -7.1f), 0f);
            PlaceProp(root, "SM_Cabinet_Filing", new Vector3(-14.5f, 0f, -3.6f), 90f);
            PlaceProp(root, "SM_Locker_Bank_4", new Vector3(-16.2f, 0f, -0.5f), 0f);
            PlaceProp(root, "SM_TrashBin", new Vector3(-12.6f, 0f, -7.2f), 0f);
            PlaceProp(root, "SM_FireExtinguisher", new Vector3(-12.2f, 0f, -4.5f), -90f);

            // Furnish extra North ColdStorage, LoadingAnnex & Safe East Entry Room!
            FurnishRoomByTheme(root, new Vector3(-10f, 0f, 2f), Vector2Int.down, "Cafeteria");
            FurnishRoomByTheme(root, new Vector3(-18f, 0f, 2f), Vector2Int.down, "Cafeteria");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -6f),  Vector2Int.left, "Cafeteria");
        }

        private static void BuildMap05_MainLibrary(Transform root)
        {
            // BIG Grand Silent Library (20m x 12m Reading Hall + 4 Furnished Study/Archive Rooms + Safe East Entry Foyer!)
            var tiles = new HashSet<Vector2Int>();
            var floorOverride = new Dictionary<Vector2Int, string>();
            for (int gx = 0; gx >= -4; gx--)
                for (int gz = 0; gz >= -2; gz--)
                    tiles.Add(new Vector2Int(gx, gz));

            // 4 enclosed Study/Archive Side Rooms + Safe East Entry Foyer (1, -1)
            tiles.Add(new Vector2Int(-1, 1));
            tiles.Add(new Vector2Int(-3, 1));
            tiles.Add(new Vector2Int(-1, -3));
            tiles.Add(new Vector2Int(-3, -3));
            tiles.Add(new Vector2Int(1, -1));
            floorOverride[new Vector2Int(1, -1)] = "MOD_Floor_4m_StageWood";

            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-1, 0),  new Vector2Int(-1, 1),  false),
                (new Vector2Int(-3, 0),  new Vector2Int(-3, 1),  false),
                (new Vector2Int(-1, -2), new Vector2Int(-1, -3), false),
                (new Vector2Int(-3, -2), new Vector2Int(-3, -3), false),
                (new Vector2Int(0, -1),  new Vector2Int(1, -1),  false)
            };

            // Hidden inside the South-West Secret Archive Vault (-3, -3) behind the vault doorway!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_Carpet", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-3, -3), exitDir: Vector2Int.down);

            // Wide breathable reading aisles & library furniture across the 20m x 12m Main Hall!
            PlaceProp(root, "MOD_Column_Square", new Vector3(-8.0f, 0f, -4.0f), 0f);
            PlaceProp(root, "MOD_Column_Square", new Vector3(-14.0f, 0f, -8.0f), 0f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-4.0f, 0f, -2.2f), 0f);
            PlaceProp(root, "SM_Lamp_Desk", new Vector3(-4.0f, 0.78f, -2.2f), 0f);
            PlaceProp(root, "SM_Chair_Student", new Vector3(-4.0f, 0f, -3.2f), 0f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-4.0f, 0f, -9.6f), 0f);
            PlaceProp(root, "SM_Lamp_Desk", new Vector3(-4.0f, 0.78f, -9.6f), 0f);
            PlaceProp(root, "SM_Chair_Student", new Vector3(-4.0f, 0f, -8.6f), 180f);

            PlaceProp(root, "SM_Bookshelf", new Vector3(-10.0f, 0f, -2.5f), 0f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-10.0f, 0f, -9.2f), 180f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-10.5f, 0f, -5.8f), 90f);
            PlaceProp(root, "SM_Lamp_Desk", new Vector3(-10.5f, 0.78f, -5.8f), 0f);

            PlaceProp(root, "SM_Bookshelf", new Vector3(-16.0f, 0f, -2.4f), 0f);
            PlaceProp(root, "SM_Bookshelf_Empty", new Vector3(-16.0f, 0f, -6.0f), 90f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-15.5f, 0f, -9.8f), 0f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-10.0f, 0f, -0.14f), 180f);

            // Richly furnish all 4 Study Rooms + Safe Entry Foyer!
            FurnishRoomByTheme(root, new Vector3(-6f, 0f, 2f),   Vector2Int.down, "Library");
            FurnishRoomByTheme(root, new Vector3(-14f, 0f, 2f),  Vector2Int.down, "Library");
            FurnishRoomByTheme(root, new Vector3(-6f, 0f, -14f), Vector2Int.up,   "Library");
            FurnishRoomByTheme(root, new Vector3(-14f, 0f, -14f),Vector2Int.up,   "Library");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -6f),   Vector2Int.left, "Library");
        }

        private static void BuildMap06_LibraryArchiveMaze(Transform root)
        {
            // Expanded 20m x 12m Bookshelf Labyrinth + Connected Private Reading Vault + 2 Study Rooms + Safe Entry!
            var tiles = new HashSet<Vector2Int>();
            var floorOverride = new Dictionary<Vector2Int, string>();
            for (int gx = 0; gx >= -4; gx--)
            {
                for (int gz = 0; gz >= -2; gz--)
                {
                    var cell = new Vector2Int(gx, gz);
                    tiles.Add(cell);
                    if (gx == -4) floorOverride[cell] = "MOD_Floor_4m_StageWood";
                }
            }

            tiles.Add(new Vector2Int(-1, 1));
            tiles.Add(new Vector2Int(-3, 1));
            tiles.Add(new Vector2Int(-4, 1)); floorOverride[new Vector2Int(-4, 1)] = "MOD_Floor_4m_StageWood";
            tiles.Add(new Vector2Int(1, -1));

            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-3, -1), new Vector2Int(-4, -1), false),
                (new Vector2Int(-1, 0),  new Vector2Int(-1, 1),  false),
                (new Vector2Int(-3, 0),  new Vector2Int(-3, 1),  false),
                (new Vector2Int(-4, 0),  new Vector2Int(-4, 1),  false),
                (new Vector2Int(0, -1),  new Vector2Int(1, -1),  false)
            };
            var solidDividers = new List<(Vector2Int a, Vector2Int b)>
            {
                (new Vector2Int(-3, 0),  new Vector2Int(-4, 0)),
                (new Vector2Int(-3, -2), new Vector2Int(-4, -2)),
                (new Vector2Int(-3, 1),  new Vector2Int(-4, 1))
            };

            // Hidden inside the North-West Rare Manuscripts Annex (-4, 1) reached ONLY through the Private Reading Vault!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_Carpet", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-4, 1), exitDir: Vector2Int.left, solidDividers: solidDividers);

            // Bookshelf Labyrinth rows across the 16m x 12m Main Archive (X=[-16..0], Z=[-12..0])
            PlaceProp(root, "SM_Bookshelf", new Vector3(-3.5f, 0f, -2.5f), 0f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-7.5f, 0f, -2.5f), 0f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-12.5f, 0f, -2.5f), 0f);

            PlaceProp(root, "SM_Bookshelf_Empty", new Vector3(-3.5f, 0f, -6.2f), 180f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-8.0f, 0f, -6.2f), 180f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-12.2f, 0f, -6.2f), 90f);

            PlaceProp(root, "SM_Bookshelf", new Vector3(-4.5f, 0f, -9.8f), 0f);
            PlaceProp(root, "SM_Table_Library", new Vector3(-9.5f, 0f, -9.6f), 0f);
            PlaceProp(root, "SM_Lamp_Desk", new Vector3(-9.5f, 0.78f, -9.6f), 0f);
            PlaceProp(root, "SM_Chair_Student", new Vector3(-9.5f, 0f, -8.5f), 180f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-8.0f, 0f, -0.14f), 180f);

            // Private Reading Vault (X=[-20..-16], Z=[-12..0])
            PlaceProp(root, "SM_Table_Library", new Vector3(-18.0f, 0f, -2.2f), 90f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-18.8f, 0f, -2.2f), 90f);
            PlaceProp(root, "SM_Lamp_Desk", new Vector3(-18.0f, 0.78f, -2.2f), 0f);
            PlaceProp(root, "SM_Bookshelf", new Vector3(-19.3f, 0f, -6.0f), 90f);
            PlaceProp(root, "SM_Cabinet_Filing", new Vector3(-17.5f, 0f, -11.2f), 0f);

            FurnishRoomByTheme(root, new Vector3(-6f, 0f, 2f),  Vector2Int.down, "Library");
            FurnishRoomByTheme(root, new Vector3(-14f, 0f, 2f), Vector2Int.down, "Library");
            FurnishRoomByTheme(root, new Vector3(-18f, 0f, 2f), Vector2Int.down, "Library");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -6f),  Vector2Int.left, "Library");
        }

        private static void BuildMap07_ComputerLabAndAnnex(Transform root)
        {
            // BIG 16m x 12m Dual-Wing Computer Lab Complex (East PC Lab + West Network Lab + 3 Side Rooms + Safe Entry!)
            var tiles = new HashSet<Vector2Int>();
            var floorOverride = new Dictionary<Vector2Int, string>();
            for (int gx = 0; gx >= -3; gx--)
                for (int gz = 0; gz >= -2; gz--)
                {
                    var cell = new Vector2Int(gx, gz);
                    tiles.Add(cell);
                    if (gx <= -2) floorOverride[cell] = "MOD_Floor_4m_Concrete";
                }

            // 3 Server/Prep Side Rooms + Safe East Entry Room (1, -1)
            tiles.Add(new Vector2Int(0, 1));   floorOverride[new Vector2Int(0, 1)] = "MOD_Floor_4m_Concrete";
            tiles.Add(new Vector2Int(-2, 1));  floorOverride[new Vector2Int(-2, 1)] = "MOD_Floor_4m_Concrete";
            tiles.Add(new Vector2Int(-2, -3)); floorOverride[new Vector2Int(-2, -3)] = "MOD_Floor_4m_Concrete";
            tiles.Add(new Vector2Int(1, -1));  floorOverride[new Vector2Int(1, -1)] = "MOD_Floor_4m_Lino";

            // Divider between East PC Lab (gx=-1) and West Hardware/Network Lab (gx=-2) with 2 passable doorways!
            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-1, 0),  new Vector2Int(-2, 0),  false),
                (new Vector2Int(-1, -2), new Vector2Int(-2, -2), false),
                (new Vector2Int(0, 0),   new Vector2Int(0, 1),   false),
                (new Vector2Int(-2, 0),  new Vector2Int(-2, 1),  false),
                (new Vector2Int(-2, -2), new Vector2Int(-2, -3), false),
                (new Vector2Int(0, -1),  new Vector2Int(1, -1),  false)
            };
            var solidDividers = new List<(Vector2Int a, Vector2Int b)>
            {
                (new Vector2Int(-1, -1), new Vector2Int(-2, -1))
            };

            // Hidden inside the South-West Server Storage Room (-2, -3) behind the Network Lab & Storage doors!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_Carpet", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-2, -3), exitDir: Vector2Int.down, solidDividers: solidDividers);

            // East Main Computer Lab Workstations (clean rows with wide walkable lanes!)
            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-3.0f, 0f, -2.4f), 0f);
            PlaceProp(root, "SM_Monitor", new Vector3(-3.0f, 0.78f, -2.4f), 0f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-3.0f, 0f, -3.5f), 0f);
            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-5.8f, 0f, -2.4f), 0f);
            PlaceProp(root, "SM_Monitor", new Vector3(-5.8f, 0.78f, -2.4f), 0f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-5.8f, 0f, -3.5f), 0f);

            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-3.2f, 0f, -9.2f), 180f);
            PlaceProp(root, "SM_Monitor", new Vector3(-3.2f, 0.78f, -9.2f), 180f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-3.2f, 0f, -8.1f), 180f);
            PlaceProp(root, "SM_FuseBox", new Vector3(-0.15f, 0f, -2.0f), -90f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-4.0f, 0f, -0.14f), 180f);

            // West Network & Hardware Lab (X=[-16..-8], Z=[-12..0])
            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-11.5f, 0f, -4.5f), 90f);
            PlaceProp(root, "SM_Monitor", new Vector3(-11.5f, 0.78f, -4.5f), 90f);
            PlaceProp(root, "SM_Cabinet_Filing", new Vector3(-14.6f, 0f, -1.8f), 0f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-14.6f, 0f, -5.8f), 90f);
            PlaceProp(root, "SM_Computer_Tower", new Vector3(-10.5f, 0f, -10.8f), 0f);
            PlaceProp(root, "SM_FuseBox", new Vector3(-15.85f, 0f, -2.0f), 90f);

            // Furnish all 3 Side Rooms + Safe East Entry Room!
            FurnishRoomByTheme(root, new Vector3(-2f, 0f, 2f),   Vector2Int.down, "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(-10f, 0f, 2f),  Vector2Int.down, "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(-10f, 0f, -14f),Vector2Int.up,   "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -6f),   Vector2Int.left, "ComputerLab");
        }

        private static void BuildMap08_ServerTwinChambers(Transform root)
        {
            // Expanded 20m x 12m Monitoring Center + Twin Server Vaults + 2 Server Closets + Safe Entry!
            var tiles = new HashSet<Vector2Int>();
            for (int gx = 0; gx >= -4; gx--)
                for (int gz = 0; gz >= -2; gz--)
                    tiles.Add(new Vector2Int(gx, gz));

            tiles.Add(new Vector2Int(-2, 1));
            tiles.Add(new Vector2Int(-1, -3));
            tiles.Add(new Vector2Int(-4, -3)); // South-West Cold Backup Chamber -> HIDDEN EXIT!
            tiles.Add(new Vector2Int(1, 0));

            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-1, 0),  new Vector2Int(-2, 0),  false),
                (new Vector2Int(-1, -2), new Vector2Int(-2, -2), false),
                (new Vector2Int(-2, 0),  new Vector2Int(-2, 1),  false),
                (new Vector2Int(-1, -2), new Vector2Int(-1, -3), false),
                (new Vector2Int(-4, -2), new Vector2Int(-4, -3), false),
                (new Vector2Int(0, 0),   new Vector2Int(1, 0),   false)
            };
            var solidDividers = new List<(Vector2Int a, Vector2Int b)>
            {
                (new Vector2Int(-1, -1), new Vector2Int(-2, -1))
            };

            // Hidden inside the South-West Cold Backup Chamber (-4, -3) behind the Twin Server Vault!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_Concrete", null, interiorDoors,
                exitTile: new Vector2Int(-4, -3), exitDir: Vector2Int.down, solidDividers: solidDividers);

            // Chamber 1: Monitoring Center (X=[-8..0], Z=[-12..0])
            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-3.0f, 0f, -2.4f), 0f);
            PlaceProp(root, "SM_Monitor", new Vector3(-3.0f, 0.78f, -2.4f), 0f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-3.0f, 0f, -3.5f), 0f);
            PlaceProp(root, "SM_Desk_ComputerLab", new Vector3(-4.5f, 0f, -7.2f), 180f);
            PlaceProp(root, "SM_Monitor", new Vector3(-4.5f, 0.78f, -7.2f), 180f);
            PlaceProp(root, "SM_FuseBox", new Vector3(-0.15f, 0f, -6.0f), -90f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-4.0f, 0f, -0.14f), 180f);

            // Chamber 2: Main Server Vault (X=[-20..-8], Z=[-12..0])
            PlaceProp(root, "SM_Cabinet_Filing", new Vector3(-11.0f, 0f, -2.5f), 0f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-14.0f, 0f, -2.5f), 0f);
            PlaceProp(root, "SM_Cabinet_Filing", new Vector3(-11.0f, 0f, -6.5f), 180f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-14.5f, 0f, -6.5f), 180f);
            PlaceProp(root, "SM_Computer_Tower", new Vector3(-17.8f, 0f, -2.0f), 90f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-17.8f, 0f, -6.0f), 90f);
            PlaceProp(root, "SM_FuseBox", new Vector3(-19.85f, 0f, -2.0f), 90f);
            PlaceProp(root, "SM_FireExtinguisher", new Vector3(-8.2f, 0f, -6.6f), -90f);

            FurnishRoomByTheme(root, new Vector3(-10f, 0f, 2f),   Vector2Int.down, "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(-6f, 0f, -14f),  Vector2Int.up,   "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(-18f, 0f, -14f), Vector2Int.up,   "ComputerLab");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -2f),    Vector2Int.left, "ComputerLab");
        }

        private static void BuildMap09_AuditoriumFoyerAndBackstage(Transform root)
        {
            // Expanded 20m x 12m Grand Foyer opening through double doors into Huge Backstage Complex + Dressing Rooms!
            var tiles = new HashSet<Vector2Int>();
            var floorOverride = new Dictionary<Vector2Int, string>();
            for (int gx = 0; gx >= -4; gx--)
            {
                for (int gz = 0; gz >= -2; gz--)
                {
                    var cell = new Vector2Int(gx, gz);
                    tiles.Add(cell);
                    if (gx <= -2) floorOverride[cell] = "MOD_Floor_4m_StageWood";
                }
            }

            tiles.Add(new Vector2Int(-2, 1));  floorOverride[new Vector2Int(-2, 1)] = "MOD_Floor_4m_StageWood";
            tiles.Add(new Vector2Int(-4, 1));  floorOverride[new Vector2Int(-4, 1)] = "MOD_Floor_4m_StageWood";
            tiles.Add(new Vector2Int(-2, -3)); floorOverride[new Vector2Int(-2, -3)] = "MOD_Floor_4m_StageWood";
            tiles.Add(new Vector2Int(1, 0));   floorOverride[new Vector2Int(1, 0)] = "MOD_Floor_4m_CeramicTile";

            var interiorDoors = new List<(Vector2Int a, Vector2Int b, bool isDouble)>
            {
                (new Vector2Int(-1, 0),  new Vector2Int(-2, 0),  true),
                (new Vector2Int(-1, -2), new Vector2Int(-2, -2), false),
                (new Vector2Int(-2, 0),  new Vector2Int(-2, 1),  false),
                (new Vector2Int(-4, 0),  new Vector2Int(-4, 1),  false),
                (new Vector2Int(-2, -2), new Vector2Int(-2, -3), false),
                (new Vector2Int(0, 0),   new Vector2Int(1, 0),   false)
            };
            var solidDividers = new List<(Vector2Int a, Vector2Int b)>
            {
                (new Vector2Int(-1, -1), new Vector2Int(-2, -1))
            };

            // Hidden inside the North-West Prop Storage Stairwell (-4, 1) behind the Backstage Wing!
            BuildModularTileMap(root, tiles, "MOD_Floor_4m_CeramicTile", floorOverride, interiorDoors,
                exitTile: new Vector2Int(-4, 1), exitDir: Vector2Int.up, solidDividers: solidDividers);

            // Grand Foyer (X=[-8..0], Z=[-12..0])
            PlaceProp(root, "MOD_Column_Square", new Vector3(-4.0f, 0f, -4.0f), 0f);
            PlaceProp(root, "MOD_Column_Square", new Vector3(-4.0f, 0f, -8.0f), 0f);
            PlaceProp(root, "SM_Bench_Corridor", new Vector3(-2.0f, 0f, -0.6f), 0f);
            PlaceProp(root, "SM_Bench_Corridor", new Vector3(-2.0f, 0f, -11.4f), 180f);
            PlaceProp(root, "SM_NoticeBoard_University", new Vector3(-5.5f, 0f, -11.86f), 0f);
            PlaceProp(root, "SM_VendingMachine", new Vector3(-0.6f, 0f, -6.2f), -90f);
            PlaceProp(root, "SM_Siren_Alarm", new Vector3(-4.0f, 0f, -0.14f), 180f);

            // Backstage Prep Complex (X=[-20..-8], Z=[-12..0])
            PlaceProp(root, "SM_Locker_Bank_4", new Vector3(-11.0f, 0f, -0.5f), 0f);
            PlaceProp(root, "SM_Wardrobe", new Vector3(-16.0f, 0f, -0.6f), 0f);
            PlaceProp(root, "SM_Desk_Student", new Vector3(-11.5f, 0f, -7.2f), 180f);
            PlaceProp(root, "SM_Chair_Office", new Vector3(-11.5f, 0f, -6.2f), 0f);
            PlaceProp(root, "SM_Lectern", new Vector3(-15.5f, 0f, -5.8f), 90f);
            PlaceProp(root, "SM_Cabinet_Storage", new Vector3(-18.5f, 0f, -2.5f), 90f);
            PlaceProp(root, "SM_FireExtinguisher", new Vector3(-19.85f, 0f, -4.0f), 90f);

            FurnishRoomByTheme(root, new Vector3(-10f, 0f, 2f),   Vector2Int.down, "Auditorium");
            FurnishRoomByTheme(root, new Vector3(-18f, 0f, 2f),   Vector2Int.down, "Auditorium");
            FurnishRoomByTheme(root, new Vector3(-10f, 0f, -14f), Vector2Int.up,   "Auditorium");
            FurnishRoomByTheme(root, new Vector3(2f, 0f, -2f),    Vector2Int.left, "Auditorium");
        }

        private static void BuildMap10_AuditoriumBossArena(Transform root)
        {
            InstantiateLayoutJson("Layout_Auditorium.json", root, Vector3.zero, 0f, skipSharedNorthDoor: false);

            // Remove old North exit sign (North double doors now connect into Auditorium_Lobby_North spawn room)
            var oldSigns = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("PF_SM_Sign_EmergencyExit")) oldSigns.Add(t.gameObject);
            foreach (var s in oldSigns) Object.DestroyImmediate(s);

            // Attach 4 richly furnished Auditorium side/backstage/lobby spawn rooms + Safe East Entry Prep Room (1, -1)!
            AttachJsonSideRoom(root, new Vector2Int(0, 1),   Vector2Int.down, "MOD_Floor_4m_StageWood", false, "Auditorium");
            AttachJsonSideRoom(root, new Vector2Int(-1, 1),  Vector2Int.down, "MOD_Floor_4m_Carpet",    true,  "Auditorium");
            AttachJsonSideRoom(root, new Vector2Int(-2, -3), Vector2Int.up,   "MOD_Floor_4m_StageWood", false, "Auditorium"); // SW Backstage Escape Room -> HIDDEN EXIT!
            AttachJsonSideRoom(root, new Vector2Int(0, -3),  Vector2Int.up,   "MOD_Floor_4m_StageWood", false, "Auditorium");
            AttachJsonSideRoom(root, new Vector2Int(1, -1),  Vector2Int.left, "MOD_Floor_4m_StageWood", true,  "Auditorium");

            // Hide Level 10's Emergency Exit inside the South-West Backstage Escape Room (-2, -3) on its West wall (-12, -14)!
            var audExitWallRem = new List<GameObject>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("PF_MOD_Wall_4m_Plain") && Vector2.Distance(new Vector2(GetHierarchyBounds(t).center.x, GetHierarchyBounds(t).center.z), new Vector2(-12f, -14f)) < 0.9f)
                    audExitWallRem.Add(t.gameObject);
            foreach (var w in audExitWallRem) Object.DestroyImmediate(w);

            PlaceEnvPiece(root, "MOD_Wall_4m_DoubleDoor", new Vector3(-12f, 0f, -12f), -90f);
            PlaceEnvPiece(root, "MOD_DoorFrame_Double", new Vector3(-12f, 0f, -12f), -90f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_L", new Vector3(-12f, 0f, -13.05f), -90f);
            PlaceEnvPiece(root, "SM_Door_Double_Leaf_R", new Vector3(-12f, 0f, -14.96f), -90f);
            PlaceProp(root, "SM_Sign_EmergencyExit", new Vector3(-11.86f, 0f, -14.0f), 90f);
        }

        /// <summary>
        /// Furnishes an attached 4m x 4m room with map-appropriate furniture tucked neatly against the
        /// non-doorway walls so every extra room looks inhabited while leaving a clean NavMesh center!
        /// </summary>
        private static void FurnishRoomByTheme(Transform root, Vector3 center, Vector2Int dirToMain, string theme)
        {
            // Back wall is opposite dirToMain; side wall is perpendicular to dirToMain
            Vector3 back = new Vector3(-dirToMain.x, 0f, -dirToMain.y);
            Vector3 side = new Vector3(-dirToMain.y, 0f, dirToMain.x);
            float backYaw = Mathf.Atan2(dirToMain.x, dirToMain.y) * Mathf.Rad2Deg;
            float sideYaw = Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg;

            Vector3 backLeft = center + back * 1.25f + side * 0.95f;
            Vector3 backRight = center + back * 1.25f - side * 0.95f;
            Vector3 sideSpot = center + side * 1.35f;

            switch (theme)
            {
                case "Hostel":
                    PlaceProp(root, "SM_Desk_Student", backLeft, backYaw);
                    PlaceProp(root, "SM_Chair_Student", backLeft - back * 0.7f, backYaw + 180f);
                    PlaceProp(root, "SM_Wardrobe", backRight, backYaw);
                    break;
                case "Cafeteria":
                    PlaceProp(root, "SM_Cabinet_Storage", backLeft, backYaw);
                    PlaceProp(root, "SM_Counter_Serving", backRight, backYaw);
                    PlaceProp(root, "SM_TrashBin", sideSpot, sideYaw);
                    break;
                case "Library":
                    PlaceProp(root, "SM_Bookshelf", backLeft, backYaw);
                    PlaceProp(root, "SM_Desk_Student", backRight, backYaw);
                    PlaceProp(root, "SM_Lamp_Desk", backRight + Vector3.up * 0.78f, backYaw);
                    PlaceProp(root, "SM_Chair_Student", backRight - back * 0.68f, backYaw + 180f);
                    break;
                case "ComputerLab":
                    PlaceProp(root, "SM_Desk_ComputerLab", backLeft, backYaw);
                    PlaceProp(root, "SM_Monitor", backLeft + Vector3.up * 0.78f, backYaw);
                    PlaceProp(root, "SM_Chair_Office", backLeft - back * 0.72f, backYaw + 180f);
                    PlaceProp(root, "SM_Cabinet_Filing", backRight, backYaw);
                    break;
                case "Auditorium":
                    PlaceProp(root, "SM_Wardrobe", backLeft, backYaw);
                    PlaceProp(root, "SM_Desk_Student", backRight, backYaw);
                    PlaceProp(root, "SM_Chair_Office", backRight - back * 0.7f, backYaw + 180f);
                    break;
                default:
                    PlaceProp(root, "SM_Cabinet_Storage", backLeft, backYaw);
                    PlaceProp(root, "SM_Desk_Student", backRight, backYaw);
                    break;
            }
        }

        /// <summary>
        /// Attaches a real furnished 4m x 4m side spawn room onto a JSON-layout campus area,
        /// cleanly opening the shared plain wall into a swinging doorway (or connecting behind an existing door).
        /// </summary>
        private static void AttachJsonSideRoom(Transform root, Vector2Int cell, Vector2Int dirToMain, string floorAsset, bool sharedEdgeAlreadyHasDoor, string propAsset)
        {
            float x = cell.x * 4f;
            float z = cell.y * 4f;

            // Floor, ceiling & subtle room fluorescent light
            PlaceEnvPiece(root, floorAsset, new Vector3(x, 0f, z), 0f);
            PlaceEnvPiece(root, "MOD_Ceiling_4m_Tiles", new Vector3(x, 0f, z), 0f);
            PlaceEnvPiece(root, "SM_Light_Ceiling_Fluorescent_Broken", new Vector3(x - 2f, 3.0f, z - 2f), 0f);

            // Outer 3 walls (skip the shared wall facing the main room!)
            if (dirToMain != Vector2Int.up)    PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(x, 0f, z), 0f);
            if (dirToMain != Vector2Int.down)  PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(x, 0f, z - 4f), 0f);
            if (dirToMain != Vector2Int.right) PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(x, 0f, z), -90f);
            if (dirToMain != Vector2Int.left)  PlaceEnvPiece(root, "MOD_Wall_4m_Plain", new Vector3(x - 4f, 0f, z), -90f);

            // If the shared edge was previously a solid plain wall, remove it and replace with a real swinging doorway!
            if (!sharedEdgeAlreadyHasDoor)
            {
                Vector3 edgeCenter;
                Vector3 wallPos;
                float wallYaw;

                if (dirToMain == Vector2Int.down)      { edgeCenter = new Vector3(x - 2f, 1.5f, z - 4f); wallPos = new Vector3(x, 0f, z - 4f); wallYaw = 0f; }
                else if (dirToMain == Vector2Int.up)   { edgeCenter = new Vector3(x - 2f, 1.5f, z);      wallPos = new Vector3(x, 0f, z);      wallYaw = 0f; }
                else if (dirToMain == Vector2Int.left) { edgeCenter = new Vector3(x - 4f, 1.5f, z - 2f); wallPos = new Vector3(x - 4f, 0f, z); wallYaw = -90f; }
                else                                   { edgeCenter = new Vector3(x, 1.5f, z - 2f);      wallPos = new Vector3(x, 0f, z);      wallYaw = -90f; }

                // Remove ANY existing wall or window (Plain, Window, Damaged, Window_Insert) occupying this shared edge!
                var toRemove = new List<GameObject>();
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.Contains("PF_MOD_Wall_4m_") && !t.name.Contains("PF_MOD_Window_4m_")) continue;
                    var wb = GetHierarchyBounds(t);
                    if (Vector2.Distance(new Vector2(wb.center.x, wb.center.z), new Vector2(edgeCenter.x, edgeCenter.z)) <= 0.95f)
                        toRemove.Add(t.gameObject);
                }
                foreach (var w in toRemove) Object.DestroyImmediate(w);

                PlaceEnvPiece(root, "MOD_Wall_4m_Door", wallPos, wallYaw);
                PlaceEnvPiece(root, "MOD_DoorFrame_Single", wallPos, wallYaw);
                Vector3 leafPos = Mathf.Abs(wallYaw) < 1f
                    ? wallPos + new Vector3(-1.545f, 0f, 0f)
                    : wallPos + new Vector3(0f, 0f, -1.545f);
                PlaceEnvPiece(root, "SM_Door_Hostel_Leaf", leafPos, wallYaw);
            }

            // Furnish the attached room cleanly using its map theme (3-4 props tucked away from the doorway!)
            if (!string.IsNullOrEmpty(propAsset))
            {
                FurnishRoomByTheme(root, new Vector3(x - 2f, 0f, z - 2f), dirToMain, propAsset);
            }
        }

        /// <summary>
        /// Automatically clears ANY furniture AND loose/tabletop props (chairs, monitors, lamps, alarm clocks,
        /// books, keyboards, trash bins, etc.) that sit too close to ANY Emergency Exit Door (<= 2.25m) or
        /// Passable Room Door (<= 1.20m), plus anything sitting atop a removed desk/table so ZERO props ever float!
        /// </summary>
        private static void ClearPropsBlockingAllDoorwaysAndExits(Transform areaRoot)
        {
            var exitDoors = new List<Vector3>();
            var roomDoors = new List<Vector3>();
            foreach (var d in areaRoot.GetComponentsInChildren<InteractiveDoor>(true))
            {
                var db = GetHierarchyBounds(d.transform);
                if (d.Behavior == DoorBehavior.LevelExitDoor) exitDoors.Add(db.center);
                else if (d.Behavior == DoorBehavior.PassableRoomDoor) roomDoors.Add(db.center);
            }

            string[] keepPrefixes = {
                "PF_SM_Door_", "PF_SM_Sign_", "PF_SM_Light_Ceiling", "PF_SM_Siren_",
                "PF_SM_FuseBox", "PF_SM_FireExtinguisher", "PF_SM_NoticeBoard", "PF_SM_Exit"
            };

            bool IsRemovableProp(Transform t)
            {
                if (!t.name.StartsWith("PF_SM_")) return false;
                for (int i = 0; i < keepPrefixes.Length; i++)
                    if (t.name.StartsWith(keepPrefixes[i])) return false;
                return true;
            }

            var toRemove = new HashSet<GameObject>();
            var removedBounds = new List<Bounds>();

            // Pass 1: remove any furniture or prop blocking an Exit Door (<= 2.25m) or Passable Room Door (<= 1.20m)
            foreach (Transform t in areaRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!IsRemovableProp(t)) continue;
                var pb = GetHierarchyBounds(t);
                bool blocked = false;
                for (int i = 0; i < exitDoors.Count; i++)
                {
                    if (Vector2.Distance(new Vector2(pb.center.x, pb.center.z), new Vector2(exitDoors[i].x, exitDoors[i].z)) <= 2.25f)
                    { blocked = true; break; }
                }
                if (!blocked)
                {
                    for (int i = 0; i < roomDoors.Count; i++)
                    {
                        if (Vector2.Distance(new Vector2(pb.center.x, pb.center.z), new Vector2(roomDoors[i].x, roomDoors[i].z)) <= 1.20f)
                        { blocked = true; break; }
                    }
                }
                if (blocked)
                {
                    toRemove.Add(t.gameObject);
                    var expanded = pb;
                    expanded.Expand(new Vector3(0.45f, 1.5f, 0.45f));
                    removedBounds.Add(expanded);
                }
            }

            // Pass 2: remove any tabletop/floating item that was resting on a removed desk/table/cabinet!
            foreach (Transform t in areaRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!IsRemovableProp(t) || toRemove.Contains(t.gameObject)) continue;
                var pb = GetHierarchyBounds(t);
                for (int i = 0; i < removedBounds.Count; i++)
                {
                    if (removedBounds[i].Intersects(pb))
                    {
                        toRemove.Add(t.gameObject);
                        break;
                    }
                }
            }

            foreach (var go in toRemove)
                if (go != null) Object.DestroyImmediate(go);
        }

        private static Vector3 SnapExitPointToDoorThreshold(Vector3 signPos, List<Vector3> mainCluster)
        {
            // Keep LevelExit_Zone tight right against the Exit Door threshold (only 0.35m inward) so it NEVER triggers early!
            Vector3 nearestWalk = PickClosestPoint(mainCluster, signPos);
            Vector3 inward = nearestWalk - signPos;
            inward.y = 0f;
            Vector3 threshold = inward.sqrMagnitude > 0.01f
                ? signPos + inward.normalized * 0.35f
                : signPos;
            threshold.y = nearestWalk.y;
            return threshold;
        }

        // =========================================================================================
        // MODULAR GRID COMPOSER & JSON LAYOUT LOADER (100% Exact Millimeter Snap)
        // =========================================================================================

        private static void InstantiateLayoutJson(string fileName, Transform parent, Vector3 rootOffset, float rootYaw, bool skipSharedNorthDoor)
        {
            string path = $"Assets/_Project/Art/Environment/Layouts/{fileName}";
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (ta == null) throw new System.Exception($"Layout not found: {path}");

            var layout = JsonUtility.FromJson<LayoutFile>(ta.text);
            var sub = new GameObject($"Layout_{layout.area}_{parent.childCount}");
            sub.transform.SetParent(parent, false);
            sub.transform.localPosition = rootOffset;
            sub.transform.localRotation = Quaternion.Euler(0f, rootYaw, 0f);

            // Pre-collect doorframes so any ajar door leaf aligns 100% flush with its own doorframe's exact rotation!
            var framePositions = new List<Vector3>();
            var frameRotations = new List<Quaternion>();
            foreach (var it in layout.items)
            {
                if (it.asset.Contains("DoorFrame"))
                {
                    framePositions.Add(new Vector3(it.position[0], it.position[1], it.position[2]));
                    frameRotations.Add(new Quaternion(it.rotation[0], it.rotation[1], it.rotation[2], it.rotation[3]));
                }
            }

            foreach (var it in layout.items)
            {
                if (skipSharedNorthDoor && Mathf.Abs(it.position[2]) < 0.15f &&
                    (it.asset.Contains("Wall_4m_Door") || it.asset.Contains("DoorFrame") || it.asset.Contains("Door_Hostel_Leaf") || it.asset.Contains("Wall_Corner")))
                {
                    continue;
                }

                var src = LoadEnvPrefab(it.asset);
                if (src == null) continue;

                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, sub.transform);
                Vector3 localPos = new Vector3(it.position[0], it.position[1], it.position[2]);
                go.transform.localPosition = localPos;
                var layoutRot = new Quaternion(it.rotation[0], it.rotation[1], it.rotation[2], it.rotation[3]);

                // Align any pre-ajar door leaf cleanly closed with its nearest doorframe's pure-Y rotation
                if (it.asset.Contains("Door_"))
                {
                    float bestD = 3.2f;
                    for (int f = 0; f < framePositions.Count; f++)
                    {
                        float d = Vector3.Distance(localPos, framePositions[f]);
                        if (d < bestD) { bestD = d; layoutRot = frameRotations[f]; }
                    }
                }
                go.transform.localRotation = layoutRot * FbxYFix * go.transform.localRotation;
            }
        }

        private static void BuildModularTileMap(
            Transform parent,
            HashSet<Vector2Int> tiles,
            string defaultFloorAsset,
            Dictionary<Vector2Int, string> floorOverrides,
            List<(Vector2Int a, Vector2Int b, bool isDouble)> interiorDoors,
            Vector2Int exitTile,
            Vector2Int exitDir,
            List<(Vector2Int a, Vector2Int b)> solidDividers = null)
        {
            int lightCounter = 0;

            foreach (var cell in tiles)
            {
                float x = cell.x * 4f;
                float z = cell.y * 4f;
                string floorAsset = (floorOverrides != null && floorOverrides.TryGetValue(cell, out var ov)) ? ov : defaultFloorAsset;

                PlaceEnvPiece(parent, floorAsset, new Vector3(x, 0f, z), 0f);
                PlaceEnvPiece(parent, "MOD_Ceiling_4m_Tiles", new Vector3(x, 0f, z), 0f);

                // Place ceiling fluorescent lights neatly in a checkerboard pattern
                if ((Mathf.Abs(cell.x) + Mathf.Abs(cell.y)) % 2 == 0)
                {
                    string lightAsset = (lightCounter++ % 4 == 1) ? "SM_Light_Ceiling_Fluorescent_Broken" : "SM_Light_Ceiling_Fluorescent";
                    PlaceEnvPiece(parent, lightAsset, new Vector3(x - 2f, 3.0f, z - 2f), 0f);
                }

                // North edge (Z = z, yaw = 0)
                if (!tiles.Contains(cell + Vector2Int.up))
                {
                    bool isExit = cell == exitTile && exitDir == Vector2Int.up;
                    PlacePerimeterWall(parent, new Vector3(x, 0f, z), 0f, isExit, (cell.x % 2 == 0), new Vector3(x - 2f, 0f, z - 0.14f), 180f);
                }
                // South edge (Z = z - 4, yaw = 0)
                if (!tiles.Contains(cell + Vector2Int.down))
                {
                    bool isExit = cell == exitTile && exitDir == Vector2Int.down;
                    PlacePerimeterWall(parent, new Vector3(x, 0f, z - 4f), 0f, isExit, (cell.x % 3 == 0), new Vector3(x - 2f, 0f, z - 3.86f), 0f);
                }
                // East edge (X = x, yaw = -90)
                if (!tiles.Contains(cell + Vector2Int.right))
                {
                    bool isExit = cell == exitTile && exitDir == Vector2Int.right;
                    PlacePerimeterWall(parent, new Vector3(x, 0f, z), -90f, isExit, (cell.y % 2 == 0), new Vector3(x - 0.14f, 0f, z - 2f), -90f);
                }
                // West edge (X = x - 4, yaw = -90)
                if (!tiles.Contains(cell + Vector2Int.left))
                {
                    bool isExit = cell == exitTile && exitDir == Vector2Int.left;
                    PlacePerimeterWall(parent, new Vector3(x - 4f, 0f, z), -90f, isExit, (cell.y % 2 != 0), new Vector3(x - 3.86f, 0f, z - 2f), 90f);
                }
            }

            // Interior passable doorways separating connected rooms
            if (interiorDoors != null)
            {
                foreach (var d in interiorDoors)
                    PlaceSharedWallBetween(parent, d.a, d.b, hasDoor: true, isDouble: d.isDouble);
            }

            // Solid interior partition walls
            if (solidDividers != null)
            {
                foreach (var s in solidDividers)
                    PlaceSharedWallBetween(parent, s.a, s.b, hasDoor: false, isDouble: false);
            }
        }

        private static void PlacePerimeterWall(Transform parent, Vector3 pos, float yaw, bool isExit, bool makeWindow, Vector3 exitSignPos, float exitSignYaw)
        {
            if (isExit)
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_DoubleDoor", pos, yaw);
                PlaceEnvPiece(parent, "MOD_DoorFrame_Double", pos, yaw);
                if (Mathf.Abs(yaw) < 1f)
                {
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_L", pos + new Vector3(-1.05f, 0f, 0f), 0f);
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_R", pos + new Vector3(-2.96f, 0f, 0f), 0f);
                }
                else
                {
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_L", pos + new Vector3(0f, 0f, -1.05f), -90f);
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_R", pos + new Vector3(0f, 0f, -2.96f), -90f);
                }
                PlaceEnvPiece(parent, "SM_Sign_EmergencyExit", exitSignPos, exitSignYaw);
            }
            else if (makeWindow)
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_Window", pos, yaw);
                PlaceEnvPiece(parent, "MOD_Window_4m_Insert", pos, yaw);
            }
            else
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_Plain", pos, yaw);
            }
        }

        private static void PlaceSharedWallBetween(Transform parent, Vector2Int a, Vector2Int b, bool hasDoor, bool isDouble)
        {
            Vector2Int diff = b - a;
            Vector3 pos;
            float yaw;

            if (diff == Vector2Int.up)        { pos = new Vector3(a.x * 4f, 0f, a.y * 4f); yaw = 0f; }
            else if (diff == Vector2Int.down) { pos = new Vector3(a.x * 4f, 0f, a.y * 4f - 4f); yaw = 0f; }
            else if (diff == Vector2Int.right){ pos = new Vector3(a.x * 4f, 0f, a.y * 4f); yaw = -90f; }
            else if (diff == Vector2Int.left) { pos = new Vector3(a.x * 4f - 4f, 0f, a.y * 4f); yaw = -90f; }
            else return;

            if (!hasDoor)
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_Plain", pos, yaw);
                return;
            }

            if (isDouble)
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_DoubleDoor", pos, yaw);
                PlaceEnvPiece(parent, "MOD_DoorFrame_Double", pos, yaw);
                if (Mathf.Abs(yaw) < 1f)
                {
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_L", pos + new Vector3(-1.05f, 0f, 0f), 0f);
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_R", pos + new Vector3(-2.96f, 0f, 0f), 0f);
                }
                else
                {
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_L", pos + new Vector3(0f, 0f, -1.05f), -90f);
                    PlaceEnvPiece(parent, "SM_Door_Double_Leaf_R", pos + new Vector3(0f, 0f, -2.96f), -90f);
                }
            }
            else
            {
                PlaceEnvPiece(parent, "MOD_Wall_4m_Door", pos, yaw);
                PlaceEnvPiece(parent, "MOD_DoorFrame_Single", pos, yaw);
                Vector3 leafPos = Mathf.Abs(yaw) < 1f
                    ? pos + new Vector3(-1.545f, 0f, 0f)
                    : pos + new Vector3(0f, 0f, -1.545f);
                PlaceEnvPiece(parent, "SM_Door_Hostel_Leaf", leafPos, yaw);
            }
        }

        private static void PlaceProp(Transform parent, string assetName, Vector3 pos, float yaw)
        {
            PlaceEnvPiece(parent, assetName, pos, yaw);
        }

        private static GameObject PlaceEnvPiece(Transform parent, string assetName, Vector3 pos, float yaw)
        {
            var src = LoadEnvPrefab(assetName);
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * FbxYFix * go.transform.localRotation;
            return go;
        }

        private static GameObject LoadEnvPrefab(string assetName)
        {
            if (PrefabCache.TryGetValue(assetName, out var cached)) return cached;
            string prefName = "PF_" + assetName;
            foreach (var g in AssetDatabase.FindAssets(prefName + " t:Prefab", new[] { "Assets/_Project/Art/Environment" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == prefName)
                {
                    var obj = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    PrefabCache[assetName] = obj;
                    return obj;
                }
            }
            PrefabCache[assetName] = null;
            return null;
        }

        // =========================================================================================
        // DOOR CLASSIFICATION & EXACT PER-TILE FLOOR/WALL COLLIDERS
        // =========================================================================================

        private static void CollectFloorBoundsRecursive(Transform t, List<Bounds> floorTiles, ref Bounds overall, ref bool hasFloor)
        {
            if (t.name.Contains("MOD_Floor") || t.name.Contains("Stage_Platform"))
            {
                var b = GetHierarchyBounds(t);
                if (b.size.x > 0.5f && b.size.z > 0.5f)
                {
                    floorTiles.Add(b);
                    if (!hasFloor) { overall = b; hasFloor = true; }
                    else overall.Encapsulate(b);
                }
                return;
            }
            foreach (Transform c in t) CollectFloorBoundsRecursive(c, floorTiles, ref overall, ref hasFloor);
        }

        private static Bounds GetHierarchyBounds(Transform root)
        {
            var b = new Bounds(root.position, Vector3.zero);
            bool hb = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!hb) { b = r.bounds; hb = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static bool HasFloorTileAt(List<Bounds> floorTiles, Vector3 worldPos)
        {
            for (int i = 0; i < floorTiles.Count; i++)
            {
                var b = floorTiles[i];
                if (worldPos.x >= b.min.x - 0.15f && worldPos.x <= b.max.x + 0.15f &&
                    worldPos.z >= b.min.z - 0.15f && worldPos.z <= b.max.z + 0.15f)
                    return true;
            }
            return false;
        }

        private static Vector3? FindEmergencyExitSignPosition(Transform areaRoot)
        {
            foreach (var t in areaRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("PF_SM_Sign_EmergencyExit"))
                    return t.position;
            }
            return null;
        }

        private static void SnapDoorLeafClosed(Transform doorTransform)
        {
            // Snap ajar doors cleanly to the nearest cardinal 90-deg angle so closed doors sit flush in their frame
            Vector3 e = doorTransform.localEulerAngles;
            float snappedY = Mathf.Round(e.y / 90f) * 90f;
            doorTransform.localEulerAngles = new Vector3(e.x, snappedY, e.z);
        }

        private static void BuildPerTileFloorAndPerimeterColliders(Transform parent, List<Bounds> floorTiles, int envLayer)
        {
            var safetyRoot = new GameObject("Safety_PerTileBounds");
            safetyRoot.layer = envLayer;
            safetyRoot.transform.SetParent(parent, false);

            int fIdx = 0;
            int wIdx = 0;
            Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

            foreach (var fb in floorTiles)
            {
                // Solid floor collider matching this tile exactly
                var fl = new GameObject($"SafeFloor_{++fIdx}");
                fl.layer = envLayer;
                fl.transform.SetParent(safetyRoot.transform, false);
                fl.transform.position = new Vector3(fb.center.x, fb.max.y - 0.16f, fb.center.z);
                fl.AddComponent<BoxCollider>().size = new Vector3(fb.size.x + 0.2f, 0.32f, fb.size.z + 0.2f);

                // Check all 4 cardinal edges of this tile: if NO neighboring floor tile exists, add a clean outer barrier!
                foreach (var d in dirs)
                {
                    Vector3 neighborCenter = fb.center + new Vector3(d.x * fb.size.x, 0f, d.z * fb.size.z);
                    if (HasFloorTileAt(floorTiles, neighborCenter)) continue;

                    var wall = new GameObject($"SafeOuterEdge_{++wIdx}");
                    wall.layer = envLayer;
                    wall.transform.SetParent(safetyRoot.transform, false);
                    wall.transform.position = new Vector3(
                        fb.center.x + d.x * (fb.size.x * 0.5f + 0.08f),
                        2.0f,
                        fb.center.z + d.z * (fb.size.z * 0.5f + 0.08f));
                    wall.AddComponent<BoxCollider>().size = Mathf.Abs(d.x) > 0.5f
                        ? new Vector3(0.22f, 4.8f, fb.size.z + 0.3f)
                        : new Vector3(fb.size.x + 0.3f, 4.8f, 0.22f);
                }
            }
        }

        // =========================================================================================
        // WALKABLE NAVMESH SAMPLING & SPAWN PLACEMENT
        // =========================================================================================

        private static List<Vector3> SampleWalkableInsideFloors(List<Bounds> floorTiles, float step)
        {
            var pts = new List<Vector3>();
            foreach (var fb in floorTiles)
            {
                for (float x = fb.min.x + 0.55f; x <= fb.max.x - 0.55f; x += step)
                {
                    for (float z = fb.min.z + 0.55f; z <= fb.max.z - 0.55f; z += step)
                    {
                        if (NavMesh.SamplePosition(new Vector3(x, fb.max.y + 0.25f, z), out NavMeshHit hit, 0.5f, NavMesh.AllAreas))
                        {
                            if (hit.position.y >= -0.25f && hit.position.y <= 1.6f)
                                pts.Add(hit.position);
                        }
                    }
                }
            }
            return pts;
        }

        private static List<Vector3> FindLargestConnectedWalkableCluster(List<Vector3> pts)
        {
            if (pts.Count == 0) return pts;
            var best = new List<Vector3>();
            var visited = new bool[pts.Count];
            var path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };

            for (int i = 0; i < pts.Count; i++)
            {
                if (visited[i]) continue;
                var cluster = new List<Vector3> { pts[i] };
                visited[i] = true;
                for (int j = i + 1; j < pts.Count; j++)
                {
                    if (visited[j]) continue;
                    if (NavMesh.CalculatePath(pts[i], pts[j], filter, path) && path.status == NavMeshPathStatus.PathComplete)
                    {
                        visited[j] = true;
                        cluster.Add(pts[j]);
                    }
                }
                if (cluster.Count > best.Count) best = cluster;
            }
            return best;
        }

        private static Vector3 PickExtremePoint(List<Vector3> pts, bool preferMaxX, float centerZ)
        {
            if (pts.Count == 0) return Vector3.zero;
            Vector3 best = pts[0];
            float bestScore = float.MinValue;
            foreach (var p in pts)
            {
                float xScore = preferMaxX ? p.x : -p.x;
                float zPenalty = Mathf.Abs(p.z - centerZ) * 0.55f;
                float score = xScore - zPenalty;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private static Vector3 PickClosestPoint(List<Vector3> pts, Vector3 target)
        {
            if (pts.Count == 0) return target;
            Vector3 best = pts[0]; float minD = float.MaxValue;
            foreach (var p in pts) { float d = (p - target).sqrMagnitude; if (d < minD) { minD = d; best = p; } }
            return best;
        }

        private static Vector3 PickFarthestPoint(List<Vector3> pts, Vector3 from)
        {
            if (pts.Count == 0) return from;
            Vector3 best = pts[0]; float maxD = -1f;
            foreach (var p in pts) { float d = (p - from).sqrMagnitude; if (d > maxD) { maxD = d; best = p; } }
            return best;
        }

        private static Vector3 PickPointAtDistance(List<Vector3> pts, Vector3 from, float minD, float maxD, Vector3? avoidPos = null)
        {
            if (pts.Count == 0) return from;
            Vector3 best = from; float bestScore = -1f;
            foreach (var p in pts)
            {
                float d = Vector3.Distance(p, from);
                if (d < minD || d > maxD) continue;
                float score = avoidPos.HasValue ? Vector3.Distance(p, avoidPos.Value) : d;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private static List<Vector3> PickSpreadPoints(List<Vector3> pts, Vector3 playerSpawn, int count, float minDistFromPlayer)
        {
            var result = new List<Vector3>();
            if (pts.Count == 0) return result;
            var candidates = new List<Vector3>();
            foreach (var p in pts) if (Vector3.Distance(p, playerSpawn) >= minDistFromPlayer) candidates.Add(p);
            if (candidates.Count == 0) candidates = pts;

            // Put the first spawn point at a visible mid-range distance (5.5..9.5m) so zombies are
            // immediately seen roaming down the hall instead of hiding exclusively at the far edge!
            Vector3 firstMid = PickPointAtDistance(candidates, playerSpawn, 5.5f, 9.5f);
            result.Add(firstMid);

            while (result.Count < count && result.Count < candidates.Count)
            {
                Vector3 next = candidates[0]; float bestMinD = -1f;
                foreach (var c in candidates)
                {
                    float minD = float.MaxValue;
                    foreach (var chosen in result) minD = Mathf.Min(minD, Vector3.Distance(c, chosen));
                    if (minD > bestMinD) { bestMinD = minD; next = c; }
                }
                result.Add(next);
            }
            return result;
        }

        // =========================================================================================
        // LIGHTING, SYSTEMS, PLAYER, PROPS, AND TACTICAL FPS HUD
        // =========================================================================================

        private static void SetupLightingAndVolume(string ambientHex, string fogHex, float fogDensity)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            ColorUtility.TryParseHtmlString(ambientHex, out var ambCol);
            RenderSettings.ambientLight = ambCol;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ColorUtility.TryParseHtmlString(fogHex, out var fogCol);
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = fogDensity;

            var dirLight = GameObject.Find("Directional Light");
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
                var dl = dirLight.GetComponent<Light>();
                ColorUtility.TryParseHtmlString("#7EA6E6", out var moonCol);
                dl.color = moonCol; dl.intensity = 0.24f;
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Art/Materials/Volume_NightCampus.asset");
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume");
                var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile;
            }
        }

        /// <summary>
        /// Realistic CoD Zombies / Black Ops campus lighting pass for each of the 10 levels:
        /// - Distinct color temperatures & intensities per campus wing (Hostel, Cafeteria, Library, Lab, Server, Auditorium)
        /// - Failing fluorescent flickers via SSLightFlicker
        /// - Theme accent lights (desk lamps, cyan PC monitors, cold server LEDs, emergency red beacons, stage spots)
        /// - Moonlight leaking through campus windows (MoonSpill_Light)
        /// - Box-projected URP ReflectionProbe for realistic PBR floor/metal/weapon response
        /// - Strictly LightShadows.None on all decorative/punctual lights (ZERO URP shadow-atlas warnings!)
        /// </summary>
        private static void ApplyRealisticCampusLighting(int levelNumber, Transform areaRoot, Bounds buildingBounds)
        {
            // Determine this level's fluorescent base palette & intensity range
            Color fluoColor = new Color(0.86f, 0.91f, 1.0f);
            float baseInt = 2.4f;
            float baseRange = 8.4f;
            float flickerProb = 0.24f;

            switch (levelNumber)
            {
                case 1: // Hostel Corridor: weak aged warm-sickly dorm fluorescents + dim bulbs
                    ColorUtility.TryParseHtmlString("#FFE2B8", out fluoColor);
                    baseInt = 2.15f; baseRange = 7.8f; flickerProb = 0.30f;
                    break;
                case 2: // Hostel Lockdown: cold institutional white + crimson lockdown beacons
                    ColorUtility.TryParseHtmlString("#D4DDF0", out fluoColor);
                    baseInt = 2.05f; baseRange = 7.6f; flickerProb = 0.34f;
                    break;
                case 3: // Cafeteria: pale institutional fluorescents + darker pantry/kitchen corners
                    ColorUtility.TryParseHtmlString("#E3EEFF", out fluoColor);
                    baseInt = 2.35f; baseRange = 8.5f; flickerProb = 0.22f;
                    break;
                case 4: // Cafeteria Rush: warm sodium kitchen & shadowy concrete warehouse
                    ColorUtility.TryParseHtmlString("#FFD3A3", out fluoColor);
                    baseInt = 2.25f; baseRange = 8.2f; flickerProb = 0.28f;
                    break;
                case 5: // Silent Library: low overhead light so desk reading lamps dominate & bookshelves cast dark pockets
                    ColorUtility.TryParseHtmlString("#C4D4EB", out fluoColor);
                    baseInt = 1.65f; baseRange = 7.6f; flickerProb = 0.24f;
                    break;
                case 6: // Library Archive Maze: deep dusty indigo shadows & sparse flickering tubes
                    ColorUtility.TryParseHtmlString("#B7C8E6", out fluoColor);
                    baseInt = 1.55f; baseRange = 7.4f; flickerProb = 0.34f;
                    break;
                case 7: // Computer Lab: dim cool overhead tubes contrasting with glowing cyan PC monitors
                    ColorUtility.TryParseHtmlString("#C5DCFF", out fluoColor);
                    baseInt = 1.85f; baseRange = 8.0f; flickerProb = 0.24f;
                    break;
                case 8: // Server Wing: cold cryogenic teal overheads + blinking server LED accents
                    ColorUtility.TryParseHtmlString("#9CE3FF", out fluoColor);
                    baseInt = 1.70f; baseRange = 7.8f; flickerProb = 0.32f;
                    break;
                case 9: // Auditorium Foyer & Backstage: warm foyer sconces & moody backstage shadows
                    ColorUtility.TryParseHtmlString("#FFC994", out fluoColor);
                    baseInt = 2.10f; baseRange = 8.2f; flickerProb = 0.26f;
                    break;
                case 10: // Proctor Boss Arena: shadowy seating perimeter + dramatic warm-gold/crimson stage spots
                    ColorUtility.TryParseHtmlString("#D9C8EE", out fluoColor);
                    baseInt = 1.75f; baseRange = 8.8f; flickerProb = 0.18f;
                    break;
            }

            int fluoIdx = 0;
            int flickerCount = 0;
            int shadowSpotCount = 0;
            var lightRoot = new GameObject("Level_AtmosphericLighting");
            lightRoot.transform.SetParent(areaRoot, false);

            foreach (var l in areaRoot.GetComponentsInChildren<Light>(true))
            {
                l.shadows = LightShadows.None;
                string n = l.gameObject.name;
                string pn = l.transform.parent != null ? l.transform.parent.name : "";

                if (n.Contains("Fluorescent") || pn.Contains("Fluorescent"))
                {
                    bool isBroken = n.Contains("Broken") || pn.Contains("Broken");
                    // Alternate brighter/dimmer pools so corridors have natural light-and-shadow rhythm
                    float poolScale = isBroken ? 0.50f : ((fluoIdx % 3 == 0) ? 1.12f : (fluoIdx % 3 == 1 ? 0.80f : 0.65f));
                    l.color = fluoColor;
                    l.intensity = baseInt * poolScale;
                    l.range = baseRange * (isBroken ? 0.78f : 1.0f);

                    // Give up to 2 primary non-broken corridor fluorescents a realistic downward shadow-casting Spot Light
                    // (Total shadow lights <= 4: Moon + Flashlight + 2 Overhead Spots = crisp shadows & 0 URP atlas warnings!)
                    if (!isBroken && shadowSpotCount < 2 && fluoIdx % 2 == 0)
                    {
                        var spGo = new GameObject($"HeroCeilingShadowSpot_{++shadowSpotCount}");
                        spGo.transform.SetParent(lightRoot.transform, false);
                        spGo.transform.position = l.transform.position + Vector3.down * 0.14f;
                        spGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        var sp = spGo.AddComponent<Light>();
                        sp.type = LightType.Spot;
                        sp.color = fluoColor;
                        sp.intensity = baseInt * 1.45f;
                        sp.range = 8.6f;
                        sp.spotAngle = 114f;
                        sp.innerSpotAngle = 46f;
                        sp.shadows = LightShadows.Soft;
                        sp.shadowStrength = 0.78f;
                        sp.shadowBias = 0.04f;
                        sp.shadowNormalBias = 0.35f;
                        l.intensity *= 0.42f; // let the shadow-casting Spot carry primary directional illumination!
                    }

                    if ((isBroken || (fluoIdx % 4 == 2 && flickerCount < 3)) && flickerCount < 4)
                    {
                        var fl = l.GetComponent<SSLightFlicker>() ?? l.gameObject.AddComponent<SSLightFlicker>();
                        fl.minIntensity = l.intensity * 0.10f;
                        fl.maxIntensity = l.intensity;
                        fl.flickerChance = isBroken ? 0.34f : flickerProb;
                        flickerCount++;
                    }
                    fluoIdx++;
                }
                else if (n.Contains("Lamp") || pn.Contains("Lamp_Desk"))
                {
                    l.color = (levelNumber == 5 || levelNumber == 6) ? new Color(0.95f, 0.74f, 0.44f) : new Color(0.95f, 0.80f, 0.56f);
                    l.intensity = (levelNumber == 5 || levelNumber == 6) ? 2.3f : 1.75f;
                    l.range = 5.2f;
                }
            }

            void AddAccentLight(string name, Vector3 pos, string hex, float intensity, float range, bool flicker = false, float fChance = 0.18f)
            {
                var go = new GameObject(name);
                go.transform.SetParent(lightRoot.transform, false);
                go.transform.position = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                ColorUtility.TryParseHtmlString(hex, out var col);
                l.color = col;
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.None;
                if (flicker)
                {
                    var fl = go.AddComponent<SSLightFlicker>();
                    fl.minIntensity = intensity * 0.15f;
                    fl.maxIntensity = intensity;
                    fl.flickerChance = fChance;
                }
            }

            // 1. Realistic Cool Steel-Blue Moonlight angled diagonally through campus windows onto floor tiles!
            int moonCount = 0;
            foreach (Transform t in areaRoot.GetComponentsInChildren<Transform>(true))
            {
                if (moonCount >= 6) break;
                if (!t.name.Contains("PF_MOD_Window_4m_Insert")) continue;
                var wb = GetHierarchyBounds(t);
                Vector3 toCenter = buildingBounds.center - wb.center;
                toCenter.y = 0f;
                Vector3 inward = toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : Vector3.zero;
                Vector3 spillPos = new Vector3(wb.center.x, 2.05f, wb.center.z) + inward * 0.75f;
                var mGo = new GameObject($"MoonSpill_Light_{++moonCount}");
                mGo.transform.SetParent(lightRoot.transform, false);
                mGo.transform.position = spillPos;
                mGo.transform.rotation = Quaternion.LookRotation((inward * 1.4f + Vector3.down * 1.0f).normalized, Vector3.up);
                var ml = mGo.AddComponent<Light>();
                ml.type = LightType.Spot;
                ColorUtility.TryParseHtmlString("#6F96CF", out var mCol);
                ml.color = mCol;
                ml.intensity = 3.2f;
                ml.range = 7.6f;
                ml.spotAngle = 78f;
                ml.innerSpotAngle = 28f;
                ml.shadows = LightShadows.None;
            }

            // 2. Theme-specific hero lights matching each campus wing
            switch (levelNumber)
            {
                case 1: // Hostel: dim warm dorm bedside glow + realistic muted crimson emergency wall glow at decoy corridor end
                    AddAccentLight("Accent_Dorm101Warm", new Vector3(-2.0f, 1.85f, -5.8f), "#E8A666", 1.55f, 4.8f);
                    AddAccentLight("EmergencyLamp_WestDecoy", new Vector3(-15.35f, 2.35f, -2.0f), "#B82220", 1.95f, 4.8f, flicker: true, fChance: 0.18f);
                    break;
                case 2: // Hostel Lockdown: tense crimson lockdown warning lights down main wing & cross-wing
                    AddAccentLight("EmergencyLamp_LockdownMid", new Vector3(-10.0f, 2.55f, -4.0f), "#FF2B2B", 2.4f, 6.8f, flicker: true, fChance: 0.20f);
                    AddAccentLight("EmergencyLamp_CrossWing", new Vector3(-18.0f, 2.55f, -11.5f), "#FF3824", 2.6f, 6.5f);
                    AddAccentLight("Accent_LoungeWarm", new Vector3(-4.5f, 2.2f, -4.0f), "#FFC785", 1.6f, 5.5f);
                    break;
                case 3: // Cafeteria: dining table overhead contrast + emergency red kitchen beacon
                    AddAccentLight("Accent_DiningWarm", new Vector3(-6.0f, 2.4f, -4.2f), "#FFE6C2", 2.1f, 6.8f);
                    AddAccentLight("EmergencyLamp_KitchenRed", new Vector3(-10.5f, 2.5f, -6.5f), "#FF3E29", 2.2f, 5.8f, flicker: true, fChance: 0.16f);
                    break;
                case 4: // Cafeteria Rush: warm kitchen serving glow + cold/amber storage emergency lamp
                    AddAccentLight("Accent_ServingWarm", new Vector3(-4.5f, 2.3f, -3.6f), "#FFC57A", 2.3f, 6.6f);
                    AddAccentLight("EmergencyLamp_WarehouseAmber", new Vector3(-15.5f, 2.6f, -4.0f), "#FF7A24", 2.4f, 6.8f, flicker: true, fChance: 0.22f);
                    break;
                case 5: // Silent Library: iconic emerald/amber reading table glows between dark bookshelves!
                    AddAccentLight("Accent_ReadingLamp_1", new Vector3(-4.0f, 1.45f, -2.2f), "#FFBE6B", 2.3f, 5.2f);
                    AddAccentLight("Accent_ReadingLamp_2", new Vector3(-4.0f, 1.45f, -9.6f), "#5CE094", 2.1f, 5.2f);
                    AddAccentLight("Accent_ReadingLamp_3", new Vector3(-10.5f, 1.45f, -5.8f), "#FFBE6B", 2.4f, 5.6f);
                    AddAccentLight("Accent_ReadingLamp_4", new Vector3(-15.5f, 1.45f, -9.8f), "#5CE094", 2.1f, 5.2f);
                    break;
                case 6: // Library Archive Maze: isolated warm reading lamps + eerie archive blue spill
                    AddAccentLight("Accent_ArchiveLamp_1", new Vector3(-9.5f, 1.45f, -9.6f), "#FFB966", 2.5f, 5.8f);
                    AddAccentLight("Accent_VaultLamp", new Vector3(-18.0f, 1.45f, -2.2f), "#5EE094", 2.3f, 5.6f);
                    AddAccentLight("EmergencyLamp_ArchiveRed", new Vector3(-15.5f, 2.55f, -6.0f), "#FF3C2B", 2.0f, 5.5f, flicker: true, fChance: 0.20f);
                    break;
                case 7: // Computer Lab: signature cool cyan PC monitor glow pools across workstations!
                    AddAccentLight("Accent_MonitorGlow_1", new Vector3(-3.0f, 1.35f, -2.8f), "#3BB8FF", 2.3f, 5.2f);
                    AddAccentLight("Accent_MonitorGlow_2", new Vector3(-5.8f, 1.35f, -2.8f), "#3BB8FF", 2.2f, 5.2f);
                    AddAccentLight("Accent_MonitorGlow_3", new Vector3(-3.2f, 1.35f, -8.8f), "#4AC8FF", 2.2f, 5.2f);
                    AddAccentLight("Accent_MonitorGlow_4", new Vector3(-11.2f, 1.35f, -4.5f), "#2FA8FF", 2.4f, 5.8f);
                    AddAccentLight("EmergencyLamp_LabFault", new Vector3(-14.5f, 2.55f, -2.2f), "#FF3232", 2.0f, 5.2f, flicker: true, fChance: 0.25f);
                    break;
                case 8: // Server Wing: cold cryogenic cyan server rack glow + crimson fault LEDs!
                    AddAccentLight("Accent_ServerLED_1", new Vector3(-3.0f, 1.45f, -2.8f), "#38C8FF", 2.2f, 5.4f);
                    AddAccentLight("Accent_ServerLED_2", new Vector3(-12.5f, 1.75f, -2.5f), "#1FD4FF", 2.5f, 6.2f);
                    AddAccentLight("Accent_ServerLED_3", new Vector3(-12.5f, 1.75f, -6.5f), "#1FD4FF", 2.5f, 6.2f);
                    AddAccentLight("EmergencyLamp_RackFault_1", new Vector3(-17.8f, 2.15f, -2.4f), "#FF2A38", 2.3f, 5.8f, flicker: true, fChance: 0.24f);
                    AddAccentLight("EmergencyLamp_RackFault_2", new Vector3(-17.8f, 2.15f, -6.5f), "#FF2A38", 2.2f, 5.8f);
                    break;
                case 9: // Auditorium Foyer & Backstage: dramatic warm theatre foyer + crimson backstage work lights
                    AddAccentLight("Accent_FoyerGold_1", new Vector3(-3.5f, 2.65f, -3.0f), "#FFBB6E", 2.8f, 7.2f);
                    AddAccentLight("Accent_FoyerGold_2", new Vector3(-3.5f, 2.65f, -9.0f), "#FFBB6E", 2.6f, 7.0f);
                    AddAccentLight("EmergencyLamp_BackstageRed", new Vector3(-14.0f, 2.60f, -5.8f), "#FF362E", 2.5f, 6.8f, flicker: true, fChance: 0.16f);
                    break;
                case 10: // Proctor Boss Arena: cinematic dramatic warm-gold & crimson overhead stage lighting!
                    AddAccentLight("Accent_StageKey_Center", new Vector3(-6.0f, 3.3f, -6.0f), "#FFCC88", 4.2f, 11.5f);
                    AddAccentLight("Accent_StageRim_North", new Vector3(-6.0f, 3.1f, -2.2f), "#FF5544", 3.0f, 9.0f);
                    AddAccentLight("Accent_StageRim_South", new Vector3(-6.0f, 3.1f, -9.8f), "#6E9CFF", 2.6f, 8.8f);
                    AddAccentLight("EmergencyLamp_ArenaWest", new Vector3(-10.8f, 2.5f, -6.0f), "#FF3030", 2.4f, 6.5f, flicker: true, fChance: 0.14f);
                    break;
            }

            // 3. Box-projected URP ReflectionProbe so metallic doors, floors, lockers & FPS weapons reflect campus light!
            var probeGo = new GameObject("Campus_ReflectionProbe");
            probeGo.transform.SetParent(lightRoot.transform, false);
            probeGo.transform.position = new Vector3(buildingBounds.center.x, 1.75f, buildingBounds.center.z);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.boxProjection = true;
            probe.intensity = 0.78f;
            probe.size = new Vector3(
                Mathf.Max(14f, buildingBounds.size.x + 4f),
                5.5f,
                Mathf.Max(12f, buildingBounds.size.z + 4f));
        }

        private struct RoomSpawnSpec
        {
            public string RoomId;
            public Vector3 RoomCenter;
            public Vector3 DoorwayExit;
            public Vector3 BoundsSize;
            public bool AllowBoss;
        }

        private static List<RoomSpawnPoint> BuildRoomSpawnPointsForLevel(int levelNumber, Transform areaRoot)
        {
            var specs = new List<RoomSpawnSpec>();
            Vector3 std = new Vector3(3.8f, 3.0f, 3.8f);

            switch (levelNumber)
            {
                case 1: // 3 non-player Hostel Dorm Rooms + Far West Corridor (Dorm 101 is player spawn, Dorm 105 SW is Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_102_NE",        RoomCenter = new Vector3(-2f, 0f, 2f),   DoorwayExit = new Vector3(-2f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_103_SM",        RoomCenter = new Vector3(-10f, 0f, -6f), DoorwayExit = new Vector3(-10f, 0f, -2.7f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_104_NW",        RoomCenter = new Vector3(-10f, 0f, 2f),  DoorwayExit = new Vector3(-10f, 0f, -1.3f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Corridor_WestEnd",   RoomCenter = new Vector3(-14.5f, 0f, -2f), DoorwayExit = new Vector3(-11.5f, 0f, -2f), BoundsSize = std });
                    break;
                case 2: // 3 Dorm Rooms + North-West Lounge (South Cross-Wing holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_A_SE",        RoomCenter = new Vector3(-2f, 0f, -10f),  DoorwayExit = new Vector3(-2f, 0f, -6.7f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_B_SM",        RoomCenter = new Vector3(-10f, 0f, -10f), DoorwayExit = new Vector3(-10f, 0f, -6.7f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Dorm_C_NM",        RoomCenter = new Vector3(-10f, 0f, 2f),   DoorwayExit = new Vector3(-10f, 0f, -1.3f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Lounge_FarNW",     RoomCenter = new Vector3(-18f, 0f, -2f),  DoorwayExit = new Vector3(-14.5f, 0f, -2f), BoundsSize = std });
                    break;
                case 3: // 4 attached Cafeteria Pantry/Kitchen/Storage/Service side rooms (Staff Entry (-6,2) is spawn, SW Loading Alcove is Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Cafeteria_Pantry_NW",   RoomCenter = new Vector3(-10f, 0f, 2f), DoorwayExit = new Vector3(-10f, 0f, -1.3f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Cafeteria_Kitchen_NE",  RoomCenter = new Vector3(-2f, 0f, 2f),  DoorwayExit = new Vector3(-2f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Cafeteria_Storage_SE",  RoomCenter = new Vector3(2f, 0f, -6f),  DoorwayExit = new Vector3(-1.3f, 0f, -6f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Cafeteria_Service_NE",  RoomCenter = new Vector3(2f, 0f, -2f),  DoorwayExit = new Vector3(-1.3f, 0f, -2f),  BoundsSize = std });
                    break;
                case 4: // ColdStorage North + 3 Warehouse zones (NW Loading Annex (-18,2) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "ColdStorage_North",   RoomCenter = new Vector3(-10f, 0f, 2f),  DoorwayExit = new Vector3(-10f, 0f, -1.3f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Warehouse_MidSouth",  RoomCenter = new Vector3(-14f, 0f, -6f), DoorwayExit = new Vector3(-14f, 0f, -2.5f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Warehouse_Entry",     RoomCenter = new Vector3(-14f, 0f, -2f), DoorwayExit = new Vector3(-10.7f, 0f, -2f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Warehouse_FarSW",     RoomCenter = new Vector3(-18f, 0f, -6f), DoorwayExit = new Vector3(-14f, 0f, -2f),   BoundsSize = std });
                    break;
                case 5: // 3 Study/Archive Side Rooms + West Reading Alcove (SW Archive Vault (-14,-14) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Library_Study_NE",      RoomCenter = new Vector3(-6f, 0f, 2f),   DoorwayExit = new Vector3(-6f, 0f, -1.3f),   BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Library_Study_NW",      RoomCenter = new Vector3(-14f, 0f, 2f),  DoorwayExit = new Vector3(-14f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Library_Archive_SE",    RoomCenter = new Vector3(-6f, 0f, -14f), DoorwayExit = new Vector3(-6f, 0f, -10.7f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Library_WestReading",   RoomCenter = new Vector3(-18f, 0f, -6f), DoorwayExit = new Vector3(-14.5f, 0f, -6f),  BoundsSize = std });
                    break;
                case 6: // 2 North Study Rooms + 2 Private Vault zones (NW Rare Manuscripts Annex (-18,2) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Archive_Study_NE",  RoomCenter = new Vector3(-6f, 0f, 2f),   DoorwayExit = new Vector3(-6f, 0f, -1.3f),   BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Archive_Study_NW",  RoomCenter = new Vector3(-14f, 0f, 2f),  DoorwayExit = new Vector3(-14f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "PrivateVault_Mid",  RoomCenter = new Vector3(-18f, 0f, -6f), DoorwayExit = new Vector3(-14.7f, 0f, -6f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "PrivateVault_South",RoomCenter = new Vector3(-18f, 0f, -10f),DoorwayExit = new Vector3(-14.7f, 0f, -6f),  BoundsSize = std });
                    break;
                case 7: // 2 North Prep/Closet Rooms + West Network Lab corners (SW Server Storage (-10,-14) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Lab_PrepRoom_NE",    RoomCenter = new Vector3(-2f, 0f, 2f),   DoorwayExit = new Vector3(-2f, 0f, -1.3f),   BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Lab_ServerCloset_NW",RoomCenter = new Vector3(-10f, 0f, 2f),  DoorwayExit = new Vector3(-10f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Lab_WestCorner",     RoomCenter = new Vector3(-14f, 0f, -10f),DoorwayExit = new Vector3(-10f, 0f, -10f),   BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Lab_NetworkWing_NW", RoomCenter = new Vector3(-14f, 0f, -2f), DoorwayExit = new Vector3(-10f, 0f, -2f),    BoundsSize = std });
                    break;
                case 8: // 2 Closets + 2 Server Vault chambers (SW Cold Backup Chamber (-18,-14) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "ServerAnnex_North",      RoomCenter = new Vector3(-10f, 0f, 2f),  DoorwayExit = new Vector3(-10f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "MonitoringCloset_South", RoomCenter = new Vector3(-6f, 0f, -14f), DoorwayExit = new Vector3(-6f, 0f, -10.7f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "ServerVault_North",      RoomCenter = new Vector3(-14f, 0f, -2f), DoorwayExit = new Vector3(-10f, 0f, -2f),    BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "ServerVault_FarSW",      RoomCenter = new Vector3(-18f, 0f, -6f), DoorwayExit = new Vector3(-14f, 0f, -6f),    BoundsSize = std });
                    break;
                case 9: // 2 Backstage Dressing Rooms + 2 Backstage Wing chambers (NW Prop Storage (-18,2) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "DressingRoom_North", RoomCenter = new Vector3(-10f, 0f, 2f),  DoorwayExit = new Vector3(-10f, 0f, -1.3f),  BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "GreenRoom_South",    RoomCenter = new Vector3(-10f, 0f, -14f),DoorwayExit = new Vector3(-10f, 0f, -10.7f), BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Backstage_North",    RoomCenter = new Vector3(-14f, 0f, -2f), DoorwayExit = new Vector3(-10f, 0f, -2f),    BoundsSize = std });
                    specs.Add(new RoomSpawnSpec { RoomId = "Backstage_FarWest",  RoomCenter = new Vector3(-18f, 0f, -6f), DoorwayExit = new Vector3(-14f, 0f, -6f),    BoundsSize = std });
                    break;
                case 10: // 3 Auditorium Side/Lobby Rooms + West Aisle (SW Backstage Escape Room (-10,-14) holds Hidden Exit!)
                    specs.Add(new RoomSpawnSpec { RoomId = "Auditorium_Backstage_NE",   RoomCenter = new Vector3(-2f, 0f, 2f),   DoorwayExit = new Vector3(-2f, 0f, -1.4f),  BoundsSize = std, AllowBoss = false });
                    specs.Add(new RoomSpawnSpec { RoomId = "Auditorium_Lobby_North",    RoomCenter = new Vector3(-6f, 0f, 2f),   DoorwayExit = new Vector3(-6f, 0f, -1.4f),  BoundsSize = std, AllowBoss = true });
                    specs.Add(new RoomSpawnSpec { RoomId = "Auditorium_WestAisle",      RoomCenter = new Vector3(-10f, 0f, -6f), DoorwayExit = new Vector3(-6.5f, 0f, -6f),  BoundsSize = std, AllowBoss = true });
                    specs.Add(new RoomSpawnSpec { RoomId = "Auditorium_ControlRoom_SE", RoomCenter = new Vector3(-2f, 0f, -14f), DoorwayExit = new Vector3(-2f, 0f, -10.6f), BoundsSize = std, AllowBoss = false });
                    break;
            }

            var root = new GameObject("RoomSpawnPoints");
            var created = new List<RoomSpawnPoint>();
            var allDoors = areaRoot != null ? areaRoot.GetComponentsInChildren<InteractiveDoor>(true) : new InteractiveDoor[0];

            foreach (var sp in specs)
            {
                Vector3 sampledCenter = sp.RoomCenter;
                if (NavMesh.SamplePosition(sp.RoomCenter + Vector3.up * 0.25f, out NavMeshHit hit, 1.8f, NavMesh.AllAreas))
                    sampledCenter = hit.position;

                Vector3 sampledExit = sp.DoorwayExit;
                if (NavMesh.SamplePosition(sp.DoorwayExit + Vector3.up * 0.25f, out NavMeshHit exitHit, 1.8f, NavMesh.AllAreas))
                    sampledExit = exitHit.position;

                var go = new GameObject($"RoomSpawn_{sp.RoomId}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = sampledCenter;
                Vector3 dir = sampledExit - sampledCenter; dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                    go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

                var exitGo = new GameObject("DoorwayExit");
                exitGo.transform.SetParent(go.transform, false);
                exitGo.transform.position = sampledExit;

                // Link to the closest PassableRoomDoor sitting near the midpoint between room center and exit
                Vector3 mid = (sampledCenter + sampledExit) * 0.5f;
                InteractiveDoor nearestDoor = null;
                float bestDoorDist = 2.6f;
                foreach (var d in allDoors)
                {
                    if (d == null || d.Behavior != DoorBehavior.PassableRoomDoor) continue;
                    float dd = Vector2.Distance(new Vector2(d.transform.position.x, d.transform.position.z), new Vector2(mid.x, mid.z));
                    if (dd < bestDoorDist) { bestDoorDist = dd; nearestDoor = d; }
                }

                var rsp = go.AddComponent<RoomSpawnPoint>();
                rsp.Configure(sp.RoomId, sampledCenter, sp.BoundsSize, exitGo.transform, nearestDoor,
                    walkers: true, runners: true, screamers: true, boss: sp.AllowBoss);
                created.Add(rsp);
            }

            return created;
        }

        private static GameObject SetupSystems(List<Vector3> enemySpawns, List<RoomSpawnPoint> roomSpawnPoints)
        {
            var spRoot = new GameObject("EnemySpawnPoints");
            var spTransforms = new Transform[enemySpawns.Count];
            for (int i = 0; i < enemySpawns.Count; i++)
            {
                var sp = new GameObject($"SpawnPoint_{i + 1}");
                sp.transform.SetParent(spRoot.transform, false);
                sp.transform.position = enemySpawns[i];
                spTransforms[i] = sp.transform;
            }

            var systems = new GameObject("Systems");
            systems.AddComponent<NoiseSystem>();
            systems.AddComponent<PoolManager>();
            var roomSpawner = systems.AddComponent<ZombieRoomSpawner>();
            var sirenImpulse = systems.AddComponent<CinemachineImpulseSource>();
            sirenImpulse.DefaultVelocity = new Vector3(0.25f, 0.25f, 0.25f);
            var sirenSys = systems.AddComponent<SirenSystem>();
            var econ = systems.AddComponent<EconomyManager>();
            var lvlMgr = systems.AddComponent<LevelManager>();
            systems.AddComponent<CampusAtmosphereController>();

            var rSo = new SerializedObject(roomSpawner);
            var rp = rSo.FindProperty("roomSpawnPoints");
            rp.arraySize = roomSpawnPoints != null ? roomSpawnPoints.Count : 0;
            for (int i = 0; i < rp.arraySize; i++) rp.GetArrayElementAtIndex(i).objectReferenceValue = roomSpawnPoints[i];
            rSo.ApplyModifiedPropertiesWithoutUndo();

            // Keep persistent DontDestroyOnLoad singletons on their OWN standalone GameObjects
            // so loading from MainMenu never destroys the scene's Systems object!
            new GameObject("AudioManager").AddComponent<AudioManager>();
            new GameObject("OnlineLeaderboardService").AddComponent<OnlineLeaderboardService>();

            var walkerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Walker.prefab");
            var runnerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Runner.prefab");
            var screamerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Screamer.prefab");
            var bossPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_ProctorBoss.prefab");
            var coinPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Coin.prefab");
            var ammoPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Ammo.prefab");

            var sSo = new SerializedObject(sirenSys);
            sSo.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab;
            sSo.FindProperty("runnersPerSiren").intValue = 6;
            sSo.FindProperty("sirenDuration").floatValue = 10f;
            sSo.FindProperty("sirenImpulse").objectReferenceValue = sirenImpulse;
            sSo.FindProperty("roomSpawner").objectReferenceValue = roomSpawner;
            var dp = sSo.FindProperty("doorSpawnPoints"); dp.arraySize = spTransforms.Length;
            for (int i = 0; i < spTransforms.Length; i++) dp.GetArrayElementAtIndex(i).objectReferenceValue = spTransforms[i];
            sSo.ApplyModifiedPropertiesWithoutUndo();

            string[] upgPaths =
            {
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_01_Damage.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_02_Health.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_03_Speed.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_04_FireRate.asset"
            };
            var eSo = new SerializedObject(econ);
            eSo.FindProperty("coinPickupPrefab").objectReferenceValue = coinPrefab;
            var ammoProp = eSo.FindProperty("ammoPickupPrefab");
            if (ammoProp != null) ammoProp.objectReferenceValue = ammoPrefab;
            var uProp = eSo.FindProperty("upgrades"); uProp.arraySize = upgPaths.Length;
            for (int i = 0; i < upgPaths.Length; i++) uProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<UpgradeData>(upgPaths[i]);
            eSo.ApplyModifiedPropertiesWithoutUndo();

            string[] lvlPaths =
            {
                "Assets/_Project/ScriptableObjects/Levels/LVL_01_HostelCorridor.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_02_HostelLockdown.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_03_Cafeteria.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_04_CafeteriaRush.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_05_Library.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_06_LibraryArchive.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_07_ComputerLab.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_08_ServerWing.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_09_AuditoriumHall.asset",
                "Assets/_Project/ScriptableObjects/Levels/LVL_10_ProctorBoss.asset"
            };
            var lSo = new SerializedObject(lvlMgr);
            var alProp = lSo.FindProperty("allLevels"); alProp.arraySize = lvlPaths.Length;
            for (int i = 0; i < lvlPaths.Length; i++) alProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<LevelData>(lvlPaths[i]);
            lSo.FindProperty("walkerPrefab").objectReferenceValue = walkerPrefab;
            lSo.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab;
            lSo.FindProperty("screamerPrefab").objectReferenceValue = screamerPrefab;
            lSo.FindProperty("bossProctorPrefab").objectReferenceValue = bossPrefab;
            lSo.FindProperty("roomSpawner").objectReferenceValue = roomSpawner;
            var esp = lSo.FindProperty("enemySpawnPoints"); esp.arraySize = spTransforms.Length;
            for (int i = 0; i < spTransforms.Length; i++) esp.GetArrayElementAtIndex(i).objectReferenceValue = spTransforms[i];
            lSo.ApplyModifiedPropertiesWithoutUndo();

            return systems;
        }

        private static void SetupFpsCamera(GameObject player)
        {
            var camPivot = player.transform.Find("CameraPivot");
            var mainCamGo = GameObject.Find("Main Camera");
            var mainCam = mainCamGo.GetComponent<Camera>();
            mainCam.fieldOfView = 68f; mainCam.nearClipPlane = 0.08f;
            ColorUtility.TryParseHtmlString("#0A0E17", out var bgCol);
            mainCam.clearFlags = CameraClearFlags.SolidColor; mainCam.backgroundColor = bgCol;

            var camData = mainCamGo.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null) camData.renderPostProcessing = true;
            if (mainCamGo.GetComponent<CinemachineBrain>() == null) mainCamGo.AddComponent<CinemachineBrain>();

            var fw = player.GetComponent<FirstPersonWeapon>();
            var fwSo = new SerializedObject(fw);
            fwSo.FindProperty("aimCamera").objectReferenceValue = mainCam;
            fwSo.ApplyModifiedPropertiesWithoutUndo();

            var cmGo = new GameObject("CM_FirstPersonCamera");
            cmGo.transform.SetPositionAndRotation(camPivot.position, camPivot.rotation);
            var cmCam = cmGo.AddComponent<CinemachineCamera>();
            cmCam.Lens.FieldOfView = 68f; cmCam.Lens.NearClipPlane = 0.08f;
            cmCam.Target.TrackingTarget = camPivot;
            cmGo.AddComponent<CinemachineHardLockToTarget>();
            cmGo.AddComponent<CinemachineRotateWithFollowTarget>();
            cmGo.AddComponent<CinemachineImpulseListener>().Gain = 1.0f;
        }

        /// <summary>
        /// Places UpgradeStation strictly on unobstructed open floor (ZERO overlap with tables/desks/counters/doorways!)
        /// backed neatly against a nearby interior wall so its front pegboard & laptop face into the room.
        /// </summary>
        private static void FindCleanStationPlacement(
            List<Vector3> candidates, Vector3 playerSpawn, Vector3 exitPos, List<Vector3> doorCenters, int envLayer,
            out Vector3 bestPos, out Quaternion bestRot)
        {
            bestPos = PickPointAtDistance(candidates, playerSpawn, 2.2f, 5.5f, avoidPos: exitPos);
            bestRot = Quaternion.identity;
            if (candidates == null || candidates.Count == 0) return;

            int mask = 1 << envLayer;
            Vector3[] cardinals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            float bestScore = float.NegativeInfinity;

            foreach (var p in candidates)
            {
                float distToPlayer = Vector3.Distance(p, playerSpawn);
                if (distToPlayer < 2.2f || distToPlayer > 11.0f) continue;

                // NEVER place UpgradeStation right next to the Emergency Exit Door!
                if (Vector3.Distance(p, exitPos) < 5.0f) continue;

                // Never block any doorway
                bool nearDoor = false;
                for (int d = 0; d < doorCenters.Count; d++)
                {
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(doorCenters[d].x, doorCenters[d].z)) < 2.15f)
                    {
                        nearDoor = true;
                        break;
                    }
                }
                if (nearDoor) continue;

                // Test all 4 cardinal orientations for a clean zero-collision fit!
                for (int dirIdx = 0; dirIdx < 4; dirIdx++)
                {
                    Vector3 backDir = cardinals[dirIdx];
                    Vector3 frontDir = -backDir;
                    // UpgradeStation visual front faces local -Z -> LookRotation(-frontDir) = LookRotation(backDir)
                    Quaternion rot = Quaternion.LookRotation(backDir, Vector3.up);

                    // Strict OverlapBox check (above floor y=0.22..1.95) against ALL furniture, tables, walls & props!
                    Vector3 boxCenter = p + Vector3.up * 1.05f;
                    Vector3 halfExt = new Vector3(0.92f, 0.78f, 0.56f);
                    if (Physics.CheckBox(boxCenter, halfExt, rot, mask, QueryTriggerInteraction.Ignore))
                        continue;

                    // Also ensure 1.0m of clear standing space in front of the workbench for the player!
                    Vector3 standCenter = p + frontDir * 0.95f + Vector3.up * 1.0f;
                    if (Physics.CheckBox(standCenter, new Vector3(0.45f, 0.75f, 0.45f), rot, mask, QueryTriggerInteraction.Ignore))
                        continue;

                    // Bonus if a solid wall sits cleanly right behind the pegboard (0.55..1.35m)
                    bool wallBehind = Physics.Raycast(p + Vector3.up * 1.1f, backDir, 1.35f, mask, QueryTriggerInteraction.Ignore);
                    float score = (wallBehind ? 30f : 0f) - Mathf.Abs(distToPlayer - 4.2f) * 2.5f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPos = p;
                        bestRot = rot;
                    }
                }
            }
        }

        private static Vector3 FindCleanOpenFloorSpot(
            List<Vector3> candidates, Vector3 playerSpawn, List<Vector3> doorCenters, int envLayer,
            float minD, float maxD, Vector3 avoidPos)
        {
            Vector3 best = PickPointAtDistance(candidates, playerSpawn, minD, maxD, avoidPos);
            int mask = 1 << envLayer;
            float bestScore = float.NegativeInfinity;

            foreach (var p in candidates)
            {
                float d = Vector3.Distance(p, playerSpawn);
                if (d < minD || d > maxD) continue;
                if (Vector3.Distance(p, avoidPos) < 2.6f) continue;

                bool nearDoor = false;
                for (int i = 0; i < doorCenters.Count; i++)
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(doorCenters[i].x, doorCenters[i].z)) < 1.9f)
                    { nearDoor = true; break; }
                if (nearDoor) continue;

                if (Physics.CheckBox(p + Vector3.up * 1.0f, new Vector3(0.95f, 0.75f, 0.95f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore))
                    continue;

                float score = Vector3.Distance(p, avoidPos);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private static void PlaceGameplayProps(int levelNumber, Vector3 stationPos, Quaternion stationRot, Vector3 quietPos, Vector3 exitPos, List<Vector3> walkable, Vector3 playerSpawn, bool placeFuses)
        {
            var propsRoot = new GameObject("GameplayProps");
            var matTeal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Player_Teal.mat");
            var matExitThreshold = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Exit_ThresholdDark.mat")
                                ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Zombie_Green.mat");

            var stPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/UpgradeStation.prefab");
            if (stPrefab != null)
            {
                var st = (GameObject)PrefabUtility.InstantiatePrefab(stPrefab, propsRoot.transform);
                st.name = "UpgradeStation";
                st.transform.SetPositionAndRotation(stationPos, stationRot);
            }

            var qz = new GameObject("QuietZone_Alcove"); qz.transform.SetParent(propsRoot.transform, false); qz.transform.position = quietPos;
            var qCol = qz.AddComponent<BoxCollider>(); qCol.isTrigger = true; qCol.size = new Vector3(2.4f, 2.4f, 2.4f); qCol.center = new Vector3(0f, 1.2f, 0f);
            qz.AddComponent<QuietZone>();
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.name = "QuietZone_FloorMarker"; pad.transform.SetParent(qz.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.02f, 0f); pad.transform.localScale = new Vector3(2.2f, 0.02f, 2.2f);
            Object.DestroyImmediate(pad.GetComponent<Collider>()); pad.GetComponent<Renderer>().sharedMaterial = matTeal;

            var exitGo = new GameObject("LevelExit_Zone"); exitGo.transform.SetParent(propsRoot.transform, false); exitGo.transform.position = exitPos;
            var exCol = exitGo.AddComponent<BoxCollider>(); exCol.isTrigger = true; exCol.size = new Vector3(1.35f, 2.4f, 1.35f); exCol.center = new Vector3(0f, 1.2f, 0f);
            exitGo.AddComponent<LevelExitZone>();
            var exMarker = GameObject.CreatePrimitive(PrimitiveType.Cube); exMarker.name = "Exit_FloorBeacon"; exMarker.transform.SetParent(exitGo.transform, false);
            exMarker.transform.localPosition = new Vector3(0f, 0.012f, 0f); exMarker.transform.localScale = new Vector3(1.05f, 0.015f, 0.55f);
            Object.DestroyImmediate(exMarker.GetComponent<Collider>()); exMarker.GetComponent<Renderer>().sharedMaterial = matExitThreshold;
            var exLightGo = new GameObject("Exit_GreenLight"); exLightGo.transform.SetParent(exitGo.transform, false); exLightGo.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            var exLight = exLightGo.AddComponent<Light>(); exLight.type = LightType.Point; exLight.color = new Color(0.22f, 0.85f, 0.42f); exLight.intensity = 2.3f; exLight.range = 2.8f; exLight.shadows = LightShadows.None;

            // Place subtle horror environmental clues (dried blood smears + dim flickering approach cue bulb)
            // guiding observant players toward this level's unique hidden exit room!
            PlaceEnvironmentalExitClues(levelNumber, propsRoot.transform);

            var medPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Health.prefab");
            if (medPrefab != null)
            {
                var med = (GameObject)PrefabUtility.InstantiatePrefab(medPrefab, propsRoot.transform);
                med.transform.position = PickPointAtDistance(walkable, playerSpawn, 4.5f, 10.0f, avoidPos: quietPos) + Vector3.up * 0.02f;
            }

            // Place 2 collectible Campus Ammo Crates per level (balances finite magazines & reload gameplay!)
            var ammoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Ammo.prefab");
            if (ammoPrefab != null)
            {
                var ammoPts = PickSpreadPoints(walkable, playerSpawn, 2, minDistFromPlayer: 3.5f);
                for (int i = 0; i < ammoPts.Count; i++)
                {
                    var ab = (GameObject)PrefabUtility.InstantiatePrefab(ammoPrefab, propsRoot.transform);
                    ab.name = $"Pickup_Ammo_{i + 1}";
                    ab.transform.position = ammoPts[i] + Vector3.up * 0.02f;
                }
            }

            if (placeFuses)
            {
                var fusePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Fuse.prefab");
                var fusePts = PickSpreadPoints(walkable, playerSpawn, 3, minDistFromPlayer: 3.0f);
                for (int i = 0; i < fusePts.Count && fusePrefab != null; i++)
                {
                    var f = (GameObject)PrefabUtility.InstantiatePrefab(fusePrefab, propsRoot.transform);
                    f.name = $"Pickup_Fuse_{i + 1}"; f.transform.position = fusePts[i] + Vector3.up * 0.02f;
                }
            }
        }

        /// <summary>
        /// Places subtle survival-horror environmental clues (dried blood smears + a dim flickering approach cue light)
        /// guiding observant players toward each level's hidden exit room without spoiling it from across the map!
        /// </summary>
        private static void PlaceEnvironmentalExitClues(int levelNumber, Transform propsRoot)
        {
            var bloodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Clue_BloodSmear.mat");
            var clueRoot = new GameObject("Exit_EnvironmentalClues");
            clueRoot.transform.SetParent(propsRoot, false);

            Vector3[] bloodTrail = null;
            Vector3 cueLightPos = Vector3.zero;
            string cueHex = "#FF6A38";

            switch (levelNumber)
            {
                case 1: // Dorm 105 SW hidden exit
                    bloodTrail = new[] { new Vector3(-11.4f, 0f, -2.6f), new Vector3(-13.4f, 0f, -3.2f), new Vector3(-14.0f, 0f, -4.7f) };
                    cueLightPos = new Vector3(-14.0f, 2.68f, -3.45f); cueHex = "#FF7B42";
                    break;
                case 2: // Deep South Concrete Cross-Wing hidden exit
                    bloodTrail = new[] { new Vector3(-15.5f, 0f, -6.2f), new Vector3(-17.8f, 0f, -7.2f), new Vector3(-18.0f, 0f, -9.4f), new Vector3(-18.0f, 0f, -12.6f) };
                    cueLightPos = new Vector3(-18.0f, 2.68f, -7.45f); cueHex = "#FF3A2E";
                    break;
                case 3: // SW Kitchen Loading Alcove hidden exit
                    bloodTrail = new[] { new Vector3(-8.4f, 0f, -5.8f), new Vector3(-10.0f, 0f, -7.3f), new Vector3(-10.0f, 0f, -9.2f) };
                    cueLightPos = new Vector3(-10.0f, 2.68f, -7.45f); cueHex = "#FF5A33";
                    break;
                case 4: // NW Loading Annex Room hidden exit
                    bloodTrail = new[] { new Vector3(-12.2f, 0f, -2.0f), new Vector3(-15.6f, 0f, -1.8f), new Vector3(-18.0f, 0f, -0.65f), new Vector3(-18.0f, 0f, 1.1f) };
                    cueLightPos = new Vector3(-18.0f, 2.68f, -0.65f); cueHex = "#FF8833";
                    break;
                case 5: // SW Secret Archive Vault hidden exit
                    bloodTrail = new[] { new Vector3(-11.6f, 0f, -8.8f), new Vector3(-13.8f, 0f, -11.2f), new Vector3(-14.0f, 0f, -12.9f) };
                    cueLightPos = new Vector3(-14.0f, 2.68f, -11.35f); cueHex = "#FFAA4C";
                    break;
                case 6: // NW Rare Manuscripts Annex (through Private Vault) hidden exit
                    bloodTrail = new[] { new Vector3(-15.2f, 0f, -6.0f), new Vector3(-17.8f, 0f, -3.4f), new Vector3(-18.0f, 0f, -0.65f), new Vector3(-18.0f, 0f, 1.1f) };
                    cueLightPos = new Vector3(-18.0f, 2.68f, -0.65f); cueHex = "#FF9642";
                    break;
                case 7: // SW Server Storage Room hidden exit
                    bloodTrail = new[] { new Vector3(-9.5f, 0f, -8.8f), new Vector3(-10.0f, 0f, -11.2f), new Vector3(-10.0f, 0f, -12.9f) };
                    cueLightPos = new Vector3(-10.0f, 2.68f, -11.35f); cueHex = "#42C6FF";
                    break;
                case 8: // SW Cold Backup Chamber hidden exit
                    bloodTrail = new[] { new Vector3(-15.0f, 0f, -9.8f), new Vector3(-17.8f, 0f, -11.2f), new Vector3(-18.0f, 0f, -12.9f) };
                    cueLightPos = new Vector3(-18.0f, 2.68f, -11.35f); cueHex = "#FF323E";
                    break;
                case 9: // NW Prop Storage Stairwell hidden exit
                    bloodTrail = new[] { new Vector3(-15.0f, 0f, -2.0f), new Vector3(-17.8f, 0f, -0.65f), new Vector3(-18.0f, 0f, 1.1f) };
                    cueLightPos = new Vector3(-18.0f, 2.68f, -0.65f); cueHex = "#FF9E44";
                    break;
                case 10: // SW Backstage Escape Room hidden exit
                    bloodTrail = new[] { new Vector3(-9.4f, 0f, -10.2f), new Vector3(-10.0f, 0f, -11.55f), new Vector3(-10.0f, 0f, -13.1f) };
                    cueLightPos = new Vector3(-10.0f, 2.68f, -11.35f); cueHex = "#FF3E36";
                    break;
            }

            if (bloodTrail != null && bloodMat != null)
            {
                for (int i = 0; i < bloodTrail.Length; i++)
                {
                    Vector3 p = bloodTrail[i];
                    var smear = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    smear.name = $"Clue_BloodSmear_{i + 1}";
                    smear.transform.SetParent(clueRoot.transform, false);
                    smear.transform.position = new Vector3(p.x, 0.008f, p.z);
                    float rx = 0.34f + (i % 2) * 0.14f;
                    float rz = 0.56f + ((i + 1) % 2) * 0.18f;
                    smear.transform.localScale = new Vector3(rx, 0.006f, rz);
                    float yaw = (i + 1 < bloodTrail.Length)
                        ? Mathf.Atan2(bloodTrail[i + 1].x - p.x, bloodTrail[i + 1].z - p.z) * Mathf.Rad2Deg
                        : (i * 37f);
                    smear.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    Object.DestroyImmediate(smear.GetComponent<Collider>());
                    smear.GetComponent<Renderer>().sharedMaterial = bloodMat;
                }
            }

            if (cueLightPos != Vector3.zero)
            {
                var cueGo = new GameObject("Clue_ExitApproachLight");
                cueGo.transform.SetParent(clueRoot.transform, false);
                cueGo.transform.position = cueLightPos;
                var l = cueGo.AddComponent<Light>();
                l.type = LightType.Point;
                ColorUtility.TryParseHtmlString(cueHex, out var col);
                l.color = col;
                l.intensity = 1.65f;
                l.range = 4.2f;
                l.shadows = LightShadows.None;
                var fl = cueGo.AddComponent<SSLightFlicker>();
                fl.minIntensity = 0.25f;
                fl.maxIntensity = 1.65f;
                fl.flickerChance = 0.28f;
            }
        }

        /// <summary>
        /// Adds realistic abandoned-university horror storytelling details across ALL 10 levels
        /// without touching NavMesh lanes or existing door interactions:
        /// - Subtle floating airborne dust motes (Ambient_DustMotes)
        /// - Warm under-door light leaks beneath selected closed dorm/side doors
        /// - Crooked damaged wall noticeboards
        /// - Dark wall blood smears near tense corridors & locked decoy exits
        /// - Overturned chair / knocked-over trash bin + scattered corridor debris tucked safely along walls
        /// </summary>
        private static void AddCampusHorrorStorytelling(int levelNumber, Transform areaRoot, Transform propsRoot, Bounds buildingBounds, Vector3 playerSpawn, Vector3 exitPos)
        {
            Transform parent = propsRoot != null ? propsRoot : areaRoot;
            var horrorRoot = new GameObject("Campus_HorrorStorytelling");
            horrorRoot.transform.SetParent(parent, false);

            var dustMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Horror_DustMote.mat");
            var leakMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Horror_UnderDoorGlow.mat");
            var wallBloodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Clue_WallBlood.mat");

            // 1. Subtle Airborne Dust Motes drifting lazily through moonlight & flashlight beams
            if (dustMat != null)
            {
                var dustGo = new GameObject("Ambient_DustMotes");
                dustGo.transform.SetParent(horrorRoot.transform, false);
                dustGo.transform.position = new Vector3(buildingBounds.center.x, 1.55f, buildingBounds.center.z);
                var ps = dustGo.AddComponent<ParticleSystem>();
                var m = ps.main;
                m.loop = true;
                m.maxParticles = 32;
                m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.042f);
                m.startColor = new Color(0.86f, 0.90f, 0.96f, 0.28f);
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.prewarm = true;
                var em = ps.emission;
                em.rateOverTime = 4.5f;
                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(Mathf.Min(20f, buildingBounds.size.x * 0.85f), 2.2f, Mathf.Min(16f, buildingBounds.size.z * 0.85f));
                var pr = dustGo.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = dustMat;
            }

            // 2. Under-Door Light Leaks beneath up to 3 closed non-spawn, non-exit interior doors
            int leakCount = 0;
            foreach (var d in areaRoot.GetComponentsInChildren<InteractiveDoor>(true))
            {
                if (leakCount >= 3) break;
                if (d.Behavior != DoorBehavior.PassableRoomDoor || d.RequireInteractKey) continue;
                var db = GetHierarchyBounds(d.transform);
                // Place a whisper-thin glowing strip right along the door floor gap + tiny 1.5m warm light
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = $"UnderDoor_LightLeak_{++leakCount}";
                strip.transform.SetParent(horrorRoot.transform, false);
                strip.transform.position = new Vector3(db.center.x, 0.012f, db.center.z);
                bool wideX = db.size.x >= db.size.z;
                strip.transform.localScale = wideX ? new Vector3(0.82f, 0.014f, 0.07f) : new Vector3(0.07f, 0.014f, 0.82f);
                Object.DestroyImmediate(strip.GetComponent<Collider>());
                if (leakMat != null) strip.GetComponent<Renderer>().sharedMaterial = leakMat;

                var lg = new GameObject($"UnderDoor_Glow_{leakCount}");
                lg.transform.SetParent(horrorRoot.transform, false);
                lg.transform.position = new Vector3(db.center.x, 0.16f, db.center.z);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.95f, 0.66f, 0.34f);
                l.intensity = 0.85f;
                l.range = 1.9f;
                l.shadows = LightShadows.None;
            }

            // 3. Slightly tilt existing NoticeBoards for abandoned campus realism
            int tiltedIdx = 0;
            foreach (Transform t in areaRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("PF_SM_NoticeBoard"))
                {
                    float tilt = (tiltedIdx++ % 2 == 0) ? 7.5f : -8.5f;
                    t.localRotation *= Quaternion.Euler(0f, 0f, tilt);
                }
            }

            // 4. Subtle wall blood streak near locked exterior decoy doors (or corridor end)
            if (wallBloodMat != null)
            {
                int streakCount = 0;
                foreach (var d in areaRoot.GetComponentsInChildren<InteractiveDoor>(true))
                {
                    if (streakCount >= 2) break;
                    if (d.Behavior != DoorBehavior.LockedExteriorDoor && d.Behavior != DoorBehavior.PassableRoomDoor) continue;
                    if (d.RequireInteractKey) continue;
                    var db = GetHierarchyBounds(d.transform);
                    if (Vector2.Distance(new Vector2(db.center.x, db.center.z), new Vector2(exitPos.x, exitPos.z)) < 3f) continue;

                    var streak = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    streak.name = $"Wall_BloodSmear_{++streakCount}";
                    streak.transform.SetParent(horrorRoot.transform, false);
                    bool wideX = db.size.x >= db.size.z;
                    streak.transform.position = db.center + (wideX ? new Vector3(0.68f, -0.05f, 0.14f) : new Vector3(0.14f, -0.05f, 0.68f));
                    streak.transform.localScale = wideX ? new Vector3(0.28f, 0.58f, 0.012f) : new Vector3(0.012f, 0.58f, 0.28f);
                    Object.DestroyImmediate(streak.GetComponent<Collider>());
                    streak.GetComponent<Renderer>().sharedMaterial = wallBloodMat;
                }
            }

            // 5. Fallen / overturned small furniture (no colliders so NavMesh & walking stay 100% clear!)
            var chairSrc = LoadEnvPrefab("SM_Chair_Student");
            var binSrc = LoadEnvPrefab("SM_TrashBin");
            if (levelNumber == 1)
            {
                // Hostel Corridor overturned chair & knocked-over trash bin tucked neatly along wall edges
                if (chairSrc != null)
                {
                    var ch = (GameObject)PrefabUtility.InstantiatePrefab(chairSrc, horrorRoot.transform);
                    ch.name = "Fallen_Chair_Corridor";
                    ch.transform.position = new Vector3(-7.6f, 0.22f, -3.55f);
                    ch.transform.rotation = Quaternion.Euler(82f, 34f, 12f);
                    foreach (var c in ch.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
                if (binSrc != null)
                {
                    var bn = (GameObject)PrefabUtility.InstantiatePrefab(binSrc, horrorRoot.transform);
                    bn.name = "Fallen_TrashBin_Corridor";
                    bn.transform.position = new Vector3(-12.4f, 0.18f, -0.42f);
                    bn.transform.rotation = Quaternion.Euler(78f, -25f, 18f);
                    foreach (var c in bn.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
            }
            else if (chairSrc != null)
            {
                // Place one realistic overturned chair tucked near a quiet hall corner in Levels 2-10
                Vector3 spot = Vector3.Lerp(playerSpawn, exitPos, 0.42f);
                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    var ch = (GameObject)PrefabUtility.InstantiatePrefab(chairSrc, horrorRoot.transform);
                    ch.name = "Fallen_Chair_HorrorProp";
                    ch.transform.position = hit.position + Vector3.up * 0.22f;
                    ch.transform.rotation = Quaternion.Euler(84f, levelNumber * 47f, 15f);
                    foreach (var c in ch.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
            }
        }

        /// <summary>
        /// Grounds every medkit in the scene onto the floor/bed/desk surface beneath it (no mid-air levitation!)
        /// and ensures decorative layout medkits are actually collectible for +25 HP.
        /// </summary>
        private static void GroundAllSceneMedkits()
        {
            Physics.SyncTransforms();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                // Skip child UCX trigger/mesh sub-objects so we NEVER create duplicate PickupItem components!
                if (!t.name.Contains("Pickup_Health") || t.name.StartsWith("UCX_") || (t.parent != null && t.parent.name.Contains("Pickup_Health")))
                    continue;

                // Stop medkits from floating or spinning sideways in mid-air
                foreach (var bob in t.GetComponentsInChildren<SSBobber>(true)) Object.DestroyImmediate(bob);
                foreach (var rot in t.GetComponentsInChildren<SSRotator>(true)) Object.DestroyImmediate(rot);

                // Raycast straight down from above the medkit to sit it cleanly on the bed, desk, or floor
                Vector3 pos = t.position;
                Vector3 rayStart = new Vector3(pos.x, Mathf.Max(pos.y + 0.35f, 1.0f), pos.z);
                if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    t.position = new Vector3(pos.x, hit.point.y + 0.02f, pos.z);
                }
                else
                {
                    t.position = new Vector3(pos.x, 0.02f, pos.z);
                }

                // Make decorative layout medkits genuinely collectible too!
                if (t.GetComponentInParent<PickupItem>() == null && t.GetComponent<PickupItem>() == null)
                {
                    var col = t.gameObject.AddComponent<SphereCollider>();
                    col.isTrigger = true;
                    col.radius = 0.7f;
                    var item = t.gameObject.AddComponent<PickupItem>();
                    var so = new SerializedObject(item);
                    so.FindProperty("pickupKind").enumValueIndex = (int)PickupKind.HealthMedkit;
                    so.FindProperty("amount").intValue = 25;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        /// <summary>
        /// Builds a moody nighttime exterior campus vista (dark asphalt road, sidewalks, lane markings,
        /// layered dark pine trees, flickering warm streetlamps, and full moon) completely outside the
        /// building footprint so looking through ANY window or damaged wall shows a dark campus road & trees.
        /// </summary>
        private static void AddNightCampusExteriorDiorama(Bounds buildingFloorBounds)
        {
            var extRoot = new GameObject("NightCampus_ExteriorVista");
            // Keep on Default layer (not Environment) so it never affects NavMesh baking!

            Material GetOrCreateExtMat(string matName, string hex, float smoothness = 0.15f, string emissionHex = null, float emissionIntensity = 0f)
            {
                string path = $"Assets/_Project/Art/Materials/{matName}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    m = new Material(shader);
                    ColorUtility.TryParseHtmlString(hex, out var col);
                    m.SetColor("_BaseColor", col);
                    m.SetFloat("_Smoothness", smoothness);
                    if (!string.IsNullOrEmpty(emissionHex))
                    {
                        ColorUtility.TryParseHtmlString(emissionHex, out var em);
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", em * emissionIntensity);
                    }
                    AssetDatabase.CreateAsset(m, path);
                }
                return m;
            }

            var matGrass    = GetOrCreateExtMat("Mat_Ext_NightGrass",   "#0E1B14", 0.08f);
            var matAsphalt  = GetOrCreateExtMat("Mat_Ext_DarkRoad",     "#181D26", 0.28f);
            var matStripe   = GetOrCreateExtMat("Mat_Ext_RoadStripe",   "#6E6648", 0.10f);
            var matSidewalk = GetOrCreateExtMat("Mat_Ext_Sidewalk",     "#272E3A", 0.14f);
            var matBark     = GetOrCreateExtMat("Mat_Ext_TreeBark",     "#1E1612", 0.05f);
            var matPineDark = GetOrCreateExtMat("Mat_Ext_PineFoliage",  "#0E2419", 0.06f);
            var matPole     = GetOrCreateExtMat("Mat_Ext_LampPole",     "#1A1E26", 0.45f);
            var matLampGlow = GetOrCreateExtMat("Mat_Ext_LampGlow",     "#FFCE80", 0.8f, "#FFAE42", 3.5f);
            var matMoon     = GetOrCreateExtMat("Mat_Ext_NightMoon",    "#D8E8FF", 0.2f, "#B8D4FF", 2.2f);

            GameObject MakeBox(string name, Transform p, Vector3 pos, Vector3 scale, Material mat)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name;
                g.transform.SetParent(p, false);
                g.transform.position = pos;
                g.transform.localScale = scale;
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial = mat;
                return g;
            }

            void SpawnNightTree(Transform p, Vector3 basePos, float scale)
            {
                var tree = new GameObject("CampusTree");
                tree.transform.SetParent(p, false);
                tree.transform.position = basePos;

                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.35f * scale, 0f);
                trunk.transform.localScale = new Vector3(0.32f * scale, 1.4f * scale, 0.32f * scale);
                Object.DestroyImmediate(trunk.GetComponent<Collider>());
                trunk.GetComponent<Renderer>().sharedMaterial = matBark;

                // 3 layered irregular dark foliage tiers so silhouettes look lush & eerie through windows
                float[] tierY = { 2.6f, 3.7f, 4.7f };
                float[] tierW = { 2.4f, 1.85f, 1.2f };
                for (int i = 0; i < 3; i++)
                {
                    var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    canopy.name = $"Canopy_{i}";
                    canopy.transform.SetParent(tree.transform, false);
                    canopy.transform.localPosition = new Vector3(0f, tierY[i] * scale, 0f);
                    canopy.transform.localScale = new Vector3(tierW[i] * scale, 1.35f * scale, tierW[i] * scale);
                    Object.DestroyImmediate(canopy.GetComponent<Collider>());
                    canopy.GetComponent<Renderer>().sharedMaterial = matPineDark;
                }
            }

            void SpawnStreetLamp(Transform p, Vector3 basePos, Vector3 armDir, bool withLight)
            {
                var lamp = new GameObject("StreetLamp");
                lamp.transform.SetParent(p, false);
                lamp.transform.position = basePos;

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.transform.SetParent(lamp.transform, false);
                pole.transform.localPosition = new Vector3(0f, 2.5f, 0f);
                pole.transform.localScale = new Vector3(0.11f, 2.5f, 0.11f);
                Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = matPole;

                Vector3 headLocal = new Vector3(armDir.x * 0.65f, 4.9f, armDir.z * 0.65f);
                var arm = MakeBox("Arm", lamp.transform, basePos + headLocal * 0.5f + new Vector3(0f, 2.45f, 0f),
                    Mathf.Abs(armDir.x) > 0.5f ? new Vector3(0.7f, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, 0.7f), matPole);
                arm.transform.localPosition = new Vector3(armDir.x * 0.35f, 4.95f, armDir.z * 0.35f);

                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "LampHead";
                bulb.transform.SetParent(lamp.transform, false);
                bulb.transform.localPosition = headLocal;
                bulb.transform.localScale = new Vector3(0.32f, 0.18f, 0.32f);
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.GetComponent<Renderer>().sharedMaterial = matLampGlow;

                if (withLight)
                {
                    var lg = new GameObject("LampLight");
                    lg.transform.SetParent(lamp.transform, false);
                    lg.transform.localPosition = headLocal + Vector3.down * 0.35f;
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.0f, 0.74f, 0.42f);
                    l.intensity = 10f;
                    l.range = 15f;
                    l.shadows = LightShadows.None;
                }
            }

            Vector3 c = buildingFloorBounds.center;
            float minX = buildingFloorBounds.min.x;
            float maxX = buildingFloorBounds.max.x;
            float minZ = buildingFloorBounds.min.z;
            float maxZ = buildingFloorBounds.max.z;
            float groundY = -0.35f;

            // 1. Wide night campus grass ground plane underneath everything
            MakeBox("NightGround_Lawn", extRoot.transform, new Vector3(c.x, groundY - 0.15f, c.z),
                new Vector3(buildingFloorBounds.size.x + 70f, 0.2f, buildingFloorBounds.size.z + 70f), matGrass);

            // 2. Dark asphalt campus ring road + concrete sidewalks outside all 4 sides of the building
            float roadWidth = 6.0f;
            float roadGap = 2.6f; // Sidewalk strip between building wall and road

            // Sidewalk apron around perimeter
            MakeBox("Sidewalk_East",  extRoot.transform, new Vector3(maxX + 1.3f, groundY + 0.04f, c.z), new Vector3(2.6f, 0.12f, buildingFloorBounds.size.z + 10f), matSidewalk);
            MakeBox("Sidewalk_West",  extRoot.transform, new Vector3(minX - 1.3f, groundY + 0.04f, c.z), new Vector3(2.6f, 0.12f, buildingFloorBounds.size.z + 10f), matSidewalk);
            MakeBox("Sidewalk_North", extRoot.transform, new Vector3(c.x, groundY + 0.04f, maxZ + 1.3f), new Vector3(buildingFloorBounds.size.x + 10f, 0.12f, 2.6f), matSidewalk);
            MakeBox("Sidewalk_South", extRoot.transform, new Vector3(c.x, groundY + 0.04f, minZ - 1.3f), new Vector3(buildingFloorBounds.size.x + 10f, 0.12f, 2.6f), matSidewalk);

            // East & West Asphalt Roads
            float eastRoadX = maxX + roadGap + roadWidth * 0.5f;
            float westRoadX = minX - roadGap - roadWidth * 0.5f;
            float northRoadZ = maxZ + roadGap + roadWidth * 0.5f;
            float southRoadZ = minZ - roadGap - roadWidth * 0.5f;
            float spanZ = buildingFloorBounds.size.z + 36f;
            float spanX = buildingFloorBounds.size.x + 36f;

            MakeBox("DarkRoad_East",  extRoot.transform, new Vector3(eastRoadX, groundY, c.z),  new Vector3(roadWidth, 0.08f, spanZ), matAsphalt);
            MakeBox("DarkRoad_West",  extRoot.transform, new Vector3(westRoadX, groundY, c.z),  new Vector3(roadWidth, 0.08f, spanZ), matAsphalt);
            MakeBox("DarkRoad_North", extRoot.transform, new Vector3(c.x, groundY, northRoadZ), new Vector3(spanX, 0.08f, roadWidth), matAsphalt);
            MakeBox("DarkRoad_South", extRoot.transform, new Vector3(c.x, groundY, southRoadZ), new Vector3(spanX, 0.08f, roadWidth), matAsphalt);

            // Dashed road center markings (clearly readable as a real campus road through windows!)
            for (float z = minZ - 10f; z <= maxZ + 10f; z += 4.0f)
            {
                MakeBox("Stripe_E", extRoot.transform, new Vector3(eastRoadX, groundY + 0.045f, z), new Vector3(0.18f, 0.02f, 1.8f), matStripe);
                MakeBox("Stripe_W", extRoot.transform, new Vector3(westRoadX, groundY + 0.045f, z), new Vector3(0.18f, 0.02f, 1.8f), matStripe);
            }
            for (float x = minX - 10f; x <= maxX + 10f; x += 4.0f)
            {
                MakeBox("Stripe_N", extRoot.transform, new Vector3(x, groundY + 0.045f, northRoadZ), new Vector3(1.8f, 0.02f, 0.18f), matStripe);
                MakeBox("Stripe_S", extRoot.transform, new Vector3(x, groundY + 0.045f, southRoadZ), new Vector3(1.8f, 0.02f, 0.18f), matStripe);
            }

            // 3. Campus Trees & Warm Night Streetlamps lining the far side of every road!
            float eastTreeX = eastRoadX + roadWidth * 0.5f + 2.2f;
            float westTreeX = westRoadX - roadWidth * 0.5f - 2.2f;
            float northTreeZ = northRoadZ + roadWidth * 0.5f + 2.2f;
            float southTreeZ = southRoadZ - roadWidth * 0.5f - 2.2f;

            var rng = new System.Random(buildingFloorBounds.size.GetHashCode() ^ 77);
            for (float z = minZ - 8f; z <= maxZ + 8f; z += 5.2f)
            {
                SpawnNightTree(extRoot.transform, new Vector3(eastTreeX + (float)(rng.NextDouble() * 2.0), groundY, z), 0.9f + (float)(rng.NextDouble() * 0.45));
                SpawnNightTree(extRoot.transform, new Vector3(westTreeX - (float)(rng.NextDouble() * 2.0), groundY, z), 0.9f + (float)(rng.NextDouble() * 0.45));
            }
            for (float x = minX - 8f; x <= maxX + 8f; x += 5.2f)
            {
                SpawnNightTree(extRoot.transform, new Vector3(x, groundY, northTreeZ + (float)(rng.NextDouble() * 2.0)), 0.9f + (float)(rng.NextDouble() * 0.45));
                SpawnNightTree(extRoot.transform, new Vector3(x, groundY, southTreeZ - (float)(rng.NextDouble() * 2.0)), 0.9f + (float)(rng.NextDouble() * 0.45));
            }

            // Streetlamps along each road so you see warm amber light pooling on the dark asphalt & trees outside windows!
            SpawnStreetLamp(extRoot.transform, new Vector3(eastRoadX - 2.5f, groundY, c.z - 2.0f), Vector3.right, true);
            SpawnStreetLamp(extRoot.transform, new Vector3(eastRoadX + 2.5f, groundY, c.z + 3.0f), Vector3.left, true);
            SpawnStreetLamp(extRoot.transform, new Vector3(c.x, groundY, northRoadZ - 2.5f), Vector3.forward, true);
            SpawnStreetLamp(extRoot.transform, new Vector3(c.x + 2.0f, groundY, southRoadZ + 2.5f), Vector3.back, true);
            SpawnStreetLamp(extRoot.transform, new Vector3(westRoadX + 2.5f, groundY, c.z), Vector3.left, true);

            // Distant glowing full moon in the night sky
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "NightMoon";
            moon.transform.SetParent(extRoot.transform, false);
            moon.transform.position = new Vector3(maxX + 28f, 16f, c.z + 6f);
            moon.transform.localScale = Vector3.one * 3.8f;
            Object.DestroyImmediate(moon.GetComponent<Collider>());
            moon.GetComponent<Renderer>().sharedMaterial = matMoon;
        }

        private static void MarkStaticBatching(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<InteractiveDoor>() != null) continue;
                if (r.GetComponentInParent<SSRotator>() != null) continue;
                if (r.GetComponentInParent<SSBobber>() != null) continue;
                if (r.GetComponentInParent<PickupItem>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
        }

        private static void BuildTacticalHudCanvas(GameObject player, GameObject systems)
        {
            var whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/UI_White.png");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Color Hex(string h, float a = 1f) { ColorUtility.TryParseHtmlString(h, out var c); c.a = a; return c; }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("HUD_Canvas");
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<PrototypeHUD>();
            var shopCtrl = canvasGo.AddComponent<ShopUIController>();
            var pauseCtrl = canvasGo.AddComponent<PauseMenuController>();
            canvasGo.AddComponent<SettingsUIController>();

            Image MakeImg(string n, Transform p, Color c)
            {
                var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
                var img = g.AddComponent<Image>(); img.sprite = whiteSprite; img.color = c; return img;
            }
            Text MakeTxt(string n, Transform p, string txt, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, FontStyle st = FontStyle.Bold)
            {
                var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
                var t = g.AddComponent<Text>(); t.font = font; t.text = txt; t.fontSize = size; t.fontStyle = st;
                t.color = c; t.alignment = align; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                return t;
            }

            Color cardDark = Hex("#0D1118", 0.86f);

            // 0. FULL-SCREEN PLAYER DAMAGE VIGNETTE & DIRECTIONAL HIT ARROWS (Behind HUD cards, non-blocking)
            var dmgVignetteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/Sprites/UI_DamageVignette.png");
            var dmgVigGo = new GameObject("HUD_DamageVignette"); dmgVigGo.layer = LayerMask.NameToLayer("UI"); dmgVigGo.transform.SetParent(canvasGo.transform, false);
            var dmgVigImg = dmgVigGo.AddComponent<Image>();
            dmgVigImg.sprite = dmgVignetteSprite != null ? dmgVignetteSprite : whiteSprite;
            dmgVigImg.color = new Color(0.85f, 0.08f, 0.10f, 0f);
            dmgVigImg.raycastTarget = false;
            dmgVigImg.rectTransform.anchorMin = Vector2.zero; dmgVigImg.rectTransform.anchorMax = Vector2.one;
            dmgVigImg.rectTransform.offsetMin = dmgVigImg.rectTransform.offsetMax = Vector2.zero;

            Image MakeDmgArrow(string n, Vector2 pos, Vector2 size)
            {
                var img = MakeImg(n, canvasGo.transform, new Color(0.95f, 0.16f, 0.18f, 0f));
                img.raycastTarget = false;
                img.rectTransform.anchoredPosition = pos;
                img.rectTransform.sizeDelta = size;
                return img;
            }
            var dmgArrowTop = MakeDmgArrow("DmgArrow_Top", new Vector2(0f, 165f), new Vector2(88f, 10f));
            var dmgArrowBot = MakeDmgArrow("DmgArrow_Bottom", new Vector2(0f, -165f), new Vector2(88f, 10f));
            var dmgArrowLft = MakeDmgArrow("DmgArrow_Left", new Vector2(-185f, 0f), new Vector2(10f, 88f));
            var dmgArrowRgt = MakeDmgArrow("DmgArrow_Right", new Vector2(185f, 0f), new Vector2(10f, 88f));

            // 1. TOP-LEFT OBJECTIVE CARD
            var objCard = MakeImg("HUD_ObjectiveCard", canvasGo.transform, cardDark);
            objCard.rectTransform.anchorMin = objCard.rectTransform.anchorMax = objCard.rectTransform.pivot = new Vector2(0f, 1f);
            objCard.rectTransform.anchoredPosition = new Vector2(28f, -24f); objCard.rectTransform.sizeDelta = new Vector2(390f, 152f);
            var objStripe = MakeImg("LeftAccent", objCard.transform, Hex("#F5A623"));
            objStripe.rectTransform.anchorMin = new Vector2(0f, 0f); objStripe.rectTransform.anchorMax = new Vector2(0f, 1f); objStripe.rectTransform.pivot = new Vector2(0f, 0.5f);
            objStripe.rectTransform.sizeDelta = new Vector2(4f, 0f);

            var lvlHeader = MakeTxt("Level_Header", objCard.transform, "LEVEL 01 / 10 — HOSTEL CORRIDOR", 17, Hex("#F5A623"));
            lvlHeader.rectTransform.anchorMin = new Vector2(0f, 1f); lvlHeader.rectTransform.anchorMax = new Vector2(1f, 1f); lvlHeader.rectTransform.pivot = new Vector2(0f, 1f);
            lvlHeader.rectTransform.anchoredPosition = new Vector2(18f, -14f); lvlHeader.rectTransform.sizeDelta = new Vector2(-32f, 26f);

            var objDetail = MakeTxt("Objective_Detail", objCard.transform, "CLEAR ZOMBIES (0/7)", 19, Hex("#F3F4F6"));
            objDetail.rectTransform.anchorMin = new Vector2(0f, 1f); objDetail.rectTransform.anchorMax = new Vector2(1f, 1f); objDetail.rectTransform.pivot = new Vector2(0f, 1f);
            objDetail.rectTransform.anchoredPosition = new Vector2(18f, -52f); objDetail.rectTransform.sizeDelta = new Vector2(-32f, 30f);

            var exitObjTxt = MakeTxt("Exit_Objective", objCard.transform, "[LOCKED]  Reach the Emergency Exit", 16, Hex("#9CA3AF"), TextAnchor.MiddleLeft, FontStyle.Normal);
            exitObjTxt.rectTransform.anchorMin = new Vector2(0f, 1f); exitObjTxt.rectTransform.anchorMax = new Vector2(1f, 1f); exitObjTxt.rectTransform.pivot = new Vector2(0f, 1f);
            exitObjTxt.rectTransform.anchoredPosition = new Vector2(18f, -100f); exitObjTxt.rectTransform.sizeDelta = new Vector2(-32f, 28f);

            var qzTxt = MakeTxt("QuietZone_Badge", canvasGo.transform, "QUIET ZONE  —  2x NOISE DECAY", 17, Hex("#2AA89B"));
            qzTxt.rectTransform.anchorMin = qzTxt.rectTransform.anchorMax = qzTxt.rectTransform.pivot = new Vector2(0f, 1f);
            qzTxt.rectTransform.anchoredPosition = new Vector2(32f, -186f); qzTxt.rectTransform.sizeDelta = new Vector2(360f, 26f);
            qzTxt.gameObject.SetActive(false);

            // 2. TOP-CENTER COMPASS BAR
            var compBar = MakeImg("HUD_CompassBar", canvasGo.transform, cardDark);
            compBar.rectTransform.anchorMin = compBar.rectTransform.anchorMax = compBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            compBar.rectTransform.anchoredPosition = new Vector2(0f, -20f); compBar.rectTransform.sizeDelta = new Vector2(540f, 44f);
            var exitDistTxt = MakeTxt("Exit_Distance", compBar.transform, "EXIT  14 m", 15, Hex("#38D98E"), TextAnchor.UpperCenter);
            exitDistTxt.rectTransform.anchorMin = new Vector2(0f, 0.52f); exitDistTxt.rectTransform.anchorMax = new Vector2(1f, 1f); exitDistTxt.rectTransform.offsetMin = exitDistTxt.rectTransform.offsetMax = Vector2.zero;
            var compassTxt = MakeTxt("Compass_Heading", compBar.transform, "NW        |        N        |        NE", 16, Hex("#D1D5DB"), TextAnchor.LowerCenter, FontStyle.Normal);
            compassTxt.rectTransform.anchorMin = new Vector2(0f, 0.04f); compassTxt.rectTransform.anchorMax = new Vector2(1f, 0.52f); compassTxt.rectTransform.offsetMin = compassTxt.rectTransform.offsetMax = Vector2.zero;

            var banner = MakeImg("Siren_AlertBanner", canvasGo.transform, Hex("#C82828", 0.94f));
            banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = banner.rectTransform.pivot = new Vector2(0.5f, 1f);
            banner.rectTransform.anchoredPosition = new Vector2(0f, -74f); banner.rectTransform.sizeDelta = new Vector2(620f, 44f);
            var bTxt = MakeTxt("Banner_Text", banner.transform, "!  CAMPUS SIREN TRIGGERED  —  6 RUNNERS INCOMING  !", 19, Hex("#FFF4E6"), TextAnchor.MiddleCenter);
            bTxt.rectTransform.anchorMin = Vector2.zero; bTxt.rectTransform.anchorMax = Vector2.one; bTxt.rectTransform.offsetMin = bTxt.rectTransform.offsetMax = Vector2.zero;
            banner.gameObject.SetActive(false);

            // 2b. TOP-CENTER BOSS PROCTOR HEALTH BAR (Hidden until Boss activates on Level 10)
            var bossBar = MakeImg("HUD_BossBar", canvasGo.transform, Hex("#0D1118", 0.92f));
            bossBar.rectTransform.anchorMin = bossBar.rectTransform.anchorMax = bossBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            bossBar.rectTransform.anchoredPosition = new Vector2(0f, -76f); bossBar.rectTransform.sizeDelta = new Vector2(560f, 56f);
            var bossNameTxt = MakeTxt("Boss_Name", bossBar.transform, "THE PROCTOR  —  PHASE I", 16, Hex("#F5C249"), TextAnchor.MiddleLeft);
            bossNameTxt.rectTransform.anchorMin = bossNameTxt.rectTransform.anchorMax = bossNameTxt.rectTransform.pivot = new Vector2(0f, 1f);
            bossNameTxt.rectTransform.anchoredPosition = new Vector2(14f, -6f); bossNameTxt.rectTransform.sizeDelta = new Vector2(360f, 22f);
            var bossHpTxt = MakeTxt("Boss_HP", bossBar.transform, "450 / 450 HP", 15, Hex("#F3F4F6"), TextAnchor.MiddleRight);
            bossHpTxt.rectTransform.anchorMin = bossHpTxt.rectTransform.anchorMax = bossHpTxt.rectTransform.pivot = new Vector2(1f, 1f);
            bossHpTxt.rectTransform.anchoredPosition = new Vector2(-14f, -6f); bossHpTxt.rectTransform.sizeDelta = new Vector2(160f, 22f);
            var bossTrack = MakeImg("Boss_Track", bossBar.transform, Hex("#241926"));
            bossTrack.rectTransform.anchorMin = new Vector2(0f, 0f); bossTrack.rectTransform.anchorMax = new Vector2(1f, 0f); bossTrack.rectTransform.pivot = new Vector2(0.5f, 0f);
            bossTrack.rectTransform.anchoredPosition = new Vector2(0f, 10f); bossTrack.rectTransform.sizeDelta = new Vector2(-28f, 14f);
            var bossFill = MakeImg("Boss_Fill", bossTrack.transform, Hex("#D9383E"));
            bossFill.type = Image.Type.Filled; bossFill.fillMethod = Image.FillMethod.Horizontal; bossFill.fillAmount = 1f;
            bossFill.rectTransform.anchorMin = Vector2.zero; bossFill.rectTransform.anchorMax = Vector2.one; bossFill.rectTransform.offsetMin = bossFill.rectTransform.offsetMax = Vector2.zero;
            bossBar.gameObject.SetActive(false);

            // 3. TOP-RIGHT COINS & KILLS PILLS
            var coinsPill = MakeImg("HUD_CoinsPill", canvasGo.transform, cardDark);
            coinsPill.rectTransform.anchorMin = coinsPill.rectTransform.anchorMax = coinsPill.rectTransform.pivot = new Vector2(1f, 1f);
            coinsPill.rectTransform.anchoredPosition = new Vector2(-180f, -24f); coinsPill.rectTransform.sizeDelta = new Vector2(148f, 46f);
            var coinsTxt = MakeTxt("Coins_Txt", coinsPill.transform, "0  COINS", 18, Hex("#F5C249"), TextAnchor.MiddleCenter);
            coinsTxt.rectTransform.anchorMin = Vector2.zero; coinsTxt.rectTransform.anchorMax = Vector2.one; coinsTxt.rectTransform.offsetMin = coinsTxt.rectTransform.offsetMax = Vector2.zero;

            var killsPill = MakeImg("HUD_KillsPill", canvasGo.transform, cardDark);
            killsPill.rectTransform.anchorMin = killsPill.rectTransform.anchorMax = killsPill.rectTransform.pivot = new Vector2(1f, 1f);
            killsPill.rectTransform.anchoredPosition = new Vector2(-24f, -24f); killsPill.rectTransform.sizeDelta = new Vector2(144f, 46f);
            var killsTxt = MakeTxt("Kills_Txt", killsPill.transform, "0  KILLS", 18, Hex("#E5E7EB"), TextAnchor.MiddleCenter);
            killsTxt.rectTransform.anchorMin = Vector2.zero; killsTxt.rectTransform.anchorMax = Vector2.one; killsTxt.rectTransform.offsetMin = killsTxt.rectTransform.offsetMax = Vector2.zero;

            // 4. BOTTOM-LEFT SEGMENTED HEALTH & STAMINA CARD
            var hpCard = MakeImg("HUD_HealthCard", canvasGo.transform, cardDark);
            hpCard.rectTransform.anchorMin = hpCard.rectTransform.anchorMax = hpCard.rectTransform.pivot = new Vector2(0f, 0f);
            hpCard.rectTransform.anchoredPosition = new Vector2(28f, 24f); hpCard.rectTransform.sizeDelta = new Vector2(380f, 134f);

            var hpLbl = MakeTxt("HP_Lbl", hpCard.transform, "HEALTH", 14, Hex("#9CA3AF"));
            hpLbl.rectTransform.anchorMin = hpLbl.rectTransform.anchorMax = hpLbl.rectTransform.pivot = new Vector2(0f, 1f);
            hpLbl.rectTransform.anchoredPosition = new Vector2(18f, -12f); hpLbl.rectTransform.sizeDelta = new Vector2(120f, 20f);

            var hpStat = MakeTxt("HP_Status", hpCard.transform, "STABLE", 14, Hex("#38D98E"), TextAnchor.MiddleRight);
            hpStat.rectTransform.anchorMin = hpStat.rectTransform.anchorMax = hpStat.rectTransform.pivot = new Vector2(1f, 1f);
            hpStat.rectTransform.anchoredPosition = new Vector2(-18f, -12f); hpStat.rectTransform.sizeDelta = new Vector2(120f, 20f);

            var hpVal = MakeTxt("HP_Value", hpCard.transform, "+ 100  / 100", 30, Hex("#F9FAFB"));
            hpVal.rectTransform.anchorMin = hpVal.rectTransform.anchorMax = hpVal.rectTransform.pivot = new Vector2(0f, 1f);
            hpVal.rectTransform.anchoredPosition = new Vector2(18f, -34f); hpVal.rectTransform.sizeDelta = new Vector2(260f, 38f);

            var hpSegs = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                var seg = MakeImg($"HPSeg_{i}", hpCard.transform, Hex("#38D98E"));
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = seg.rectTransform.pivot = new Vector2(0f, 1f);
                seg.rectTransform.anchoredPosition = new Vector2(18f + i * 34.8f, -82f); seg.rectTransform.sizeDelta = new Vector2(30f, 12f);
                hpSegs[i] = seg;
            }

            var stamLbl = MakeTxt("Stam_Lbl", hpCard.transform, "STAMINA", 12, Hex("#9CA3AF"));
            stamLbl.rectTransform.anchorMin = stamLbl.rectTransform.anchorMax = stamLbl.rectTransform.pivot = new Vector2(0f, 0f);
            stamLbl.rectTransform.anchoredPosition = new Vector2(18f, 12f); stamLbl.rectTransform.sizeDelta = new Vector2(90f, 18f);

            var stamBg = MakeImg("Stam_BG", hpCard.transform, Hex("#243044"));
            stamBg.rectTransform.anchorMin = stamBg.rectTransform.anchorMax = stamBg.rectTransform.pivot = new Vector2(0f, 0f);
            stamBg.rectTransform.anchoredPosition = new Vector2(102f, 18f); stamBg.rectTransform.sizeDelta = new Vector2(260f, 6f);
            var stamFill = MakeImg("Stam_Fill", stamBg.transform, Hex("#38BDF8"));
            stamFill.type = Image.Type.Filled; stamFill.fillMethod = Image.FillMethod.Horizontal; stamFill.fillAmount = 1f;
            stamFill.rectTransform.anchorMin = Vector2.zero; stamFill.rectTransform.anchorMax = Vector2.one; stamFill.rectTransform.offsetMin = stamFill.rectTransform.offsetMax = Vector2.zero;

            // 5. BOTTOM-CENTER SEGMENTED NOISE EQ CARD
            var noiseCard = MakeImg("HUD_NoiseCard", canvasGo.transform, cardDark);
            noiseCard.rectTransform.anchorMin = noiseCard.rectTransform.anchorMax = noiseCard.rectTransform.pivot = new Vector2(0.5f, 0f);
            noiseCard.rectTransform.anchoredPosition = new Vector2(0f, 44f); noiseCard.rectTransform.sizeDelta = new Vector2(450f, 92f);

            var nLbl = MakeTxt("N_Lbl", noiseCard.transform, "NOISE", 14, Hex("#9CA3AF"));
            nLbl.rectTransform.anchorMin = nLbl.rectTransform.anchorMax = nLbl.rectTransform.pivot = new Vector2(0f, 1f);
            nLbl.rectTransform.anchoredPosition = new Vector2(18f, -12f); nLbl.rectTransform.sizeDelta = new Vector2(90f, 22f);

            var nState = MakeTxt("N_State", noiseCard.transform, "SILENT", 22, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            nState.rectTransform.anchorMin = nState.rectTransform.anchorMax = nState.rectTransform.pivot = new Vector2(0.5f, 1f);
            nState.rectTransform.anchoredPosition = new Vector2(0f, -8f); nState.rectTransform.sizeDelta = new Vector2(180f, 28f);

            var nVal = MakeTxt("N_Pct", noiseCard.transform, "0%", 16, Hex("#9CA3AF"), TextAnchor.MiddleRight);
            nVal.rectTransform.anchorMin = nVal.rectTransform.anchorMax = nVal.rectTransform.pivot = new Vector2(1f, 1f);
            nVal.rectTransform.anchoredPosition = new Vector2(-18f, -12f); nVal.rectTransform.sizeDelta = new Vector2(80f, 22f);

            var noiseSegs = new Image[20];
            for (int i = 0; i < 20; i++)
            {
                float hBar = Mathf.Lerp(10f, 26f, i / 19f);
                var seg = MakeImg($"NSeg_{i}", noiseCard.transform, Hex("#242A36"));
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = seg.rectTransform.pivot = new Vector2(0f, 0f);
                seg.rectTransform.anchoredPosition = new Vector2(18f + i * 20.8f, 26f); seg.rectTransform.sizeDelta = new Vector2(15f, hBar);
                noiseSegs[i] = seg;
            }

            var nAxis = MakeTxt("N_Axis", noiseCard.transform, "SILENT               QUIET               LOUD               ALERT", 11, Hex("#6B7280"), TextAnchor.MiddleCenter);
            nAxis.rectTransform.anchorMin = new Vector2(0f, 0f); nAxis.rectTransform.anchorMax = new Vector2(1f, 0f); nAxis.rectTransform.pivot = new Vector2(0.5f, 0f);
            nAxis.rectTransform.anchoredPosition = new Vector2(0f, 6f); nAxis.rectTransform.sizeDelta = new Vector2(0f, 16f);

            var keybar = MakeTxt("HUD_Keybar", canvasGo.transform, "[B] SHOP     [ESC] PAUSE     [TAB] CONTROLS", 14, Hex("#D1D5DB"), TextAnchor.MiddleCenter);
            keybar.rectTransform.anchorMin = keybar.rectTransform.anchorMax = keybar.rectTransform.pivot = new Vector2(0.5f, 0f);
            keybar.rectTransform.anchoredPosition = new Vector2(0f, 14f); keybar.rectTransform.sizeDelta = new Vector2(460f, 24f);

            // 6. BOTTOM-RIGHT 4-TAB WEAPON CARD (Start with Cricket Bat [1], unlock Pistol/SMG/Rifle by kills!)
            var wCard = MakeImg("HUD_WeaponCard", canvasGo.transform, cardDark);
            wCard.rectTransform.anchorMin = wCard.rectTransform.anchorMax = wCard.rectTransform.pivot = new Vector2(1f, 0f);
            wCard.rectTransform.anchoredPosition = new Vector2(-28f, 24f); wCard.rectTransform.sizeDelta = new Vector2(420f, 148f);

            string[] tabLabels = { "1 BAT", "2 PISTOL", "3 SMG", "4 RIFLE" };
            var tabBgs = new Image[4];
            var tabTxts = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var tb = MakeImg($"WTab_{i}", wCard.transform, i == 0 ? Hex("#D98C38") : Hex("#181D26"));
                tb.rectTransform.anchorMin = tb.rectTransform.anchorMax = tb.rectTransform.pivot = new Vector2(0f, 1f);
                tb.rectTransform.anchoredPosition = new Vector2(16f + i * 98f, -12f); tb.rectTransform.sizeDelta = new Vector2(92f, 26f);
                var tt = MakeTxt("T", tb.transform, tabLabels[i], 13, i == 0 ? Hex("#10141C") : Hex("#9CA3AF"), TextAnchor.MiddleCenter);
                tt.rectTransform.anchorMin = Vector2.zero; tt.rectTransform.anchorMax = Vector2.one; tt.rectTransform.offsetMin = tt.rectTransform.offsetMax = Vector2.zero;
                tabBgs[i] = tb; tabTxts[i] = tt;
            }

            var wName = MakeTxt("Weapon_Name", wCard.transform, "CRICKET BAT", 24, Hex("#F9FAFB"));
            wName.rectTransform.anchorMin = wName.rectTransform.anchorMax = wName.rectTransform.pivot = new Vector2(0f, 1f);
            wName.rectTransform.anchoredPosition = new Vector2(18f, -48f); wName.rectTransform.sizeDelta = new Vector2(235f, 34f);

            var wAmmo = MakeTxt("Weapon_Ammo", wCard.transform, "MELEE  ∞", 22, Hex("#38D98E"), TextAnchor.MiddleRight);
            wAmmo.rectTransform.anchorMin = wAmmo.rectTransform.anchorMax = wAmmo.rectTransform.pivot = new Vector2(1f, 1f);
            wAmmo.rectTransform.anchoredPosition = new Vector2(-18f, -48f); wAmmo.rectTransform.sizeDelta = new Vector2(160f, 34f);

            var wNoise = MakeTxt("Weapon_Noise", wCard.transform, "25 DMG   |   0 NOISE   |   SILENT", 14, Hex("#38D98E"));
            wNoise.rectTransform.anchorMin = wNoise.rectTransform.anchorMax = wNoise.rectTransform.pivot = new Vector2(0f, 1f);
            wNoise.rectTransform.anchoredPosition = new Vector2(18f, -84f); wNoise.rectTransform.sizeDelta = new Vector2(380f, 24f);

            var decoyTxt = MakeTxt("Decoy_Status", wCard.transform, "[G] DECOY  READY", 14, Hex("#F5C249"));
            decoyTxt.rectTransform.anchorMin = decoyTxt.rectTransform.anchorMax = decoyTxt.rectTransform.pivot = new Vector2(0f, 0f);
            decoyTxt.rectTransform.anchoredPosition = new Vector2(18f, 14f); decoyTxt.rectTransform.sizeDelta = new Vector2(190f, 24f);

            var torchTxt = MakeTxt("Torch_Status", wCard.transform, "[F] TORCH  ON", 14, Hex("#D1D5DB"), TextAnchor.MiddleRight);
            torchTxt.rectTransform.anchorMin = torchTxt.rectTransform.anchorMax = torchTxt.rectTransform.pivot = new Vector2(1f, 0f);
            torchTxt.rectTransform.anchoredPosition = new Vector2(-18f, 14f); torchTxt.rectTransform.sizeDelta = new Vector2(170f, 24f);

            // Crosshair
            var chGo = new GameObject("Crosshair"); chGo.layer = LayerMask.NameToLayer("UI"); chGo.transform.SetParent(canvasGo.transform, false);
            var chRt = chGo.AddComponent<RectTransform>(); chRt.sizeDelta = new Vector2(36f, 36f);
            void Tick(string n, Vector2 pos, Vector2 sz) { var img = MakeImg(n, chGo.transform, Hex("#F2E9D8", 0.92f)); img.raycastTarget = false; img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = sz; }
            Tick("Dot", Vector2.zero, new Vector2(3f, 3f));
            Tick("Top", new Vector2(0f, 10f), new Vector2(2f, 8f));
            Tick("Bot", new Vector2(0f, -10f), new Vector2(2f, 8f));
            Tick("Lft", new Vector2(-10f, 0f), new Vector2(8f, 2f));
            Tick("Rgt", new Vector2(10f, 0f), new Vector2(8f, 2f));

            // Crosshair Hitmarker X (flashes white on hit, gold on 2x headshot!)
            var hmGo = new GameObject("Hitmarker"); hmGo.layer = LayerMask.NameToLayer("UI"); hmGo.transform.SetParent(canvasGo.transform, false);
            var hmRt = hmGo.AddComponent<RectTransform>(); hmRt.sizeDelta = new Vector2(36f, 36f);
            var hmImgs = new Image[4];
            Vector2[] hmPos = { new Vector2(8f, 8f), new Vector2(-8f, 8f), new Vector2(8f, -8f), new Vector2(-8f, -8f) };
            float[] hmRot = { -45f, 45f, 45f, -45f };
            for (int i = 0; i < 4; i++)
            {
                var h = MakeImg($"HM_{i}", hmGo.transform, new Color(1f, 1f, 1f, 0f));
                h.raycastTarget = false;
                h.rectTransform.anchoredPosition = hmPos[i];
                h.rectTransform.sizeDelta = new Vector2(11f, 2.5f);
                h.rectTransform.localRotation = Quaternion.Euler(0f, 0f, hmRot[i]);
                hmImgs[i] = h;
            }

            // Floating Toast + Station Prompt + Controls
            var toastTxt = MakeTxt("Toast_Text", canvasGo.transform, "", 22, Hex("#F5C249"), TextAnchor.MiddleCenter);
            toastTxt.rectTransform.anchorMin = toastTxt.rectTransform.anchorMax = toastTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            toastTxt.rectTransform.anchoredPosition = new Vector2(0f, 165f); toastTxt.rectTransform.sizeDelta = new Vector2(920f, 36f);
            toastTxt.gameObject.SetActive(false);

            var promptPill = MakeImg("Station_PromptPill", canvasGo.transform, cardDark);
            promptPill.rectTransform.anchorMin = promptPill.rectTransform.anchorMax = promptPill.rectTransform.pivot = new Vector2(0.5f, 0f);
            promptPill.rectTransform.anchoredPosition = new Vector2(0f, 206f); promptPill.rectTransform.sizeDelta = new Vector2(280f, 40f);
            var promptTxt = MakeTxt("Station_Prompt", promptPill.transform, "[E]  OPEN UPGRADE SHOP", 16, Hex("#F9FAFB"), TextAnchor.MiddleCenter);
            promptTxt.rectTransform.anchorMin = Vector2.zero; promptTxt.rectTransform.anchorMax = Vector2.one; promptTxt.rectTransform.offsetMin = promptTxt.rectTransform.offsetMax = Vector2.zero;
            promptPill.gameObject.SetActive(false);

            var ctrlOv = MakeImg("Controls_Overlay", canvasGo.transform, Hex("#0A0E16", 0.92f));
            ctrlOv.rectTransform.sizeDelta = new Vector2(540f, 360f);
            var ctrlTxt = MakeTxt("Txt", ctrlOv.transform,
                "CONTROLS\n\nWASD / Arrows : Move  |  Shift : Sprint  |  C / Ctrl : Crouch\nMouse + LMB : Swing Bat / Shoot Gun  |  R : Reload\n1-4 / Scroll : Switch Weapons  |  I : Inspect Weapon\nG : Throw Alarm-Clock Decoy  |  F : Toggle Flashlight\nE : Open Doors / Shop Station  |  B : Upgrade Shop\nESC : Pause & Settings",
                17, Hex("#E5E7EB"), TextAnchor.MiddleCenter, FontStyle.Normal);
            ctrlTxt.rectTransform.anchorMin = Vector2.zero; ctrlTxt.rectTransform.anchorMax = Vector2.one; ctrlTxt.rectTransform.offsetMin = ctrlTxt.rectTransform.offsetMax = Vector2.zero;
            ctrlOv.gameObject.SetActive(false);

            // UPGRADE SHOP PANEL
            var shopOverlay = MakeImg("Shop_Panel", canvasGo.transform, Hex("#05070C", 0.88f));
            shopOverlay.rectTransform.anchorMin = Vector2.zero; shopOverlay.rectTransform.anchorMax = Vector2.one; shopOverlay.rectTransform.offsetMin = shopOverlay.rectTransform.offsetMax = Vector2.zero;
            var shopCard = MakeImg("Shop_Card", shopOverlay.transform, Hex("#0D121D", 0.98f));
            shopCard.rectTransform.sizeDelta = new Vector2(680f, 600f);
            var shopTitle = MakeTxt("Shop_Title", shopCard.transform, "CAMPUS UPGRADE SHOP", 34, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            shopTitle.rectTransform.anchorMin = new Vector2(0f, 1f); shopTitle.rectTransform.anchorMax = new Vector2(1f, 1f); shopTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            shopTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f); shopTitle.rectTransform.sizeDelta = new Vector2(0f, 46f);
            var shopCoins = MakeTxt("Shop_Coins", shopCard.transform, "COINS: 0   |   KILLS: 0", 21, Hex("#F5C249"), TextAnchor.MiddleCenter);
            shopCoins.rectTransform.anchorMin = new Vector2(0f, 1f); shopCoins.rectTransform.anchorMax = new Vector2(1f, 1f); shopCoins.rectTransform.pivot = new Vector2(0.5f, 1f);
            shopCoins.rectTransform.anchoredPosition = new Vector2(0f, -66f); shopCoins.rectTransform.sizeDelta = new Vector2(0f, 32f);
            var rowsGo = new GameObject("UpgradeRows"); rowsGo.layer = LayerMask.NameToLayer("UI"); rowsGo.transform.SetParent(shopCard.transform, false);
            var rowsRt = rowsGo.AddComponent<RectTransform>(); rowsRt.anchorMin = Vector2.zero; rowsRt.anchorMax = Vector2.one;
            rowsRt.offsetMin = new Vector2(20f, 82f); rowsRt.offsetMax = new Vector2(-20f, -104f);
            var closeImg = MakeImg("Close_Button", shopCard.transform, Hex("#E87B35"));
            closeImg.rectTransform.anchorMin = closeImg.rectTransform.anchorMax = closeImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            closeImg.rectTransform.anchoredPosition = new Vector2(0f, 20f); closeImg.rectTransform.sizeDelta = new Vector2(220f, 46f);
            var closeBtn = closeImg.gameObject.AddComponent<Button>();
            var closeLbl = MakeTxt("Close_Txt", closeImg.transform, "RESUME  (B)", 20, Hex("#141C2B"), TextAnchor.MiddleCenter);
            closeLbl.rectTransform.anchorMin = Vector2.zero; closeLbl.rectTransform.anchorMax = Vector2.one; closeLbl.rectTransform.offsetMin = closeLbl.rectTransform.offsetMax = Vector2.zero;
            shopOverlay.gameObject.SetActive(false);

            var shopSo = new SerializedObject(shopCtrl);
            shopSo.FindProperty("shopPanel").objectReferenceValue = shopOverlay.gameObject;
            shopSo.FindProperty("shopCoinsText").objectReferenceValue = shopCoins;
            shopSo.FindProperty("upgradeRowsContainer").objectReferenceValue = rowsRt;
            shopSo.FindProperty("closeButton").objectReferenceValue = closeBtn;
            shopSo.ApplyModifiedPropertiesWithoutUndo();

            // PAUSE MENU PANEL
            var pausePanel = MakeImg("Pause_Panel", canvasGo.transform, Hex("#05070C", 0.88f));
            pausePanel.rectTransform.anchorMin = Vector2.zero; pausePanel.rectTransform.anchorMax = Vector2.one; pausePanel.rectTransform.offsetMin = pausePanel.rectTransform.offsetMax = Vector2.zero;
            var pauseCard = MakeImg("Pause_Card", pausePanel.transform, Hex("#0D121D", 0.98f));
            pauseCard.rectTransform.sizeDelta = new Vector2(420f, 460f);
            var pTitle = MakeTxt("Title", pauseCard.transform, "PAUSED", 40, Hex("#F3F4F6"), TextAnchor.MiddleCenter);
            pTitle.rectTransform.anchorMin = new Vector2(0f, 1f); pTitle.rectTransform.anchorMax = new Vector2(1f, 1f); pTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            pTitle.rectTransform.anchoredPosition = new Vector2(0f, -24f); pTitle.rectTransform.sizeDelta = new Vector2(0f, 50f);

            Button MakePauseBtn(string label, float yOff, Color col)
            {
                var bi = MakeImg("Btn_" + label, pauseCard.transform, col);
                bi.rectTransform.anchorMin = bi.rectTransform.anchorMax = bi.rectTransform.pivot = new Vector2(0.5f, 1f);
                bi.rectTransform.anchoredPosition = new Vector2(0f, yOff); bi.rectTransform.sizeDelta = new Vector2(300f, 52f);
                var b = bi.gameObject.AddComponent<Button>();
                var t = MakeTxt("T", bi.transform, label, 20, Hex("#10141C"), TextAnchor.MiddleCenter);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
                return b;
            }
            var pRes = MakePauseBtn("RESUME", -100f, Hex("#2AA89B"));
            var pSet = MakePauseBtn("SETTINGS", -166f, Hex("#E5E7EB"));
            var pShp = MakePauseBtn("UPGRADE SHOP (B)", -232f, Hex("#F5C249"));
            var pRst = MakePauseBtn("RESTART LEVEL", -298f, Hex("#E87B35"));
            var pMnu = MakePauseBtn("MAIN MENU", -364f, Hex("#9CA3AF"));
            pausePanel.gameObject.SetActive(false);

            var pSo = new SerializedObject(pauseCtrl);
            pSo.FindProperty("pausePanel").objectReferenceValue = pausePanel.gameObject;
            pSo.FindProperty("resumeButton").objectReferenceValue = pRes;
            pSo.FindProperty("settingsButton").objectReferenceValue = pSet;
            pSo.FindProperty("shopButton").objectReferenceValue = pShp;
            pSo.FindProperty("restartButton").objectReferenceValue = pRst;
            pSo.FindProperty("mainMenuButton").objectReferenceValue = pMnu;
            pSo.ApplyModifiedPropertiesWithoutUndo();

            // VICTORY & GAME OVER PANELS
            var vicPanel = MakeImg("Victory_Panel", canvasGo.transform, Hex("#05070C", 0.88f));
            vicPanel.rectTransform.anchorMin = Vector2.zero; vicPanel.rectTransform.anchorMax = Vector2.one; vicPanel.rectTransform.offsetMin = vicPanel.rectTransform.offsetMax = Vector2.zero;
            var vicCard = MakeImg("Victory_Card", vicPanel.transform, Hex("#0D121D", 0.98f)); vicCard.rectTransform.sizeDelta = new Vector2(560f, 290f);
            var vicTitle = MakeTxt("Victory_Title", vicCard.transform, "LEVEL COMPLETE!", 40, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            vicTitle.rectTransform.anchorMin = new Vector2(0f, 1f); vicTitle.rectTransform.anchorMax = new Vector2(1f, 1f); vicTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            vicTitle.rectTransform.anchoredPosition = new Vector2(0f, -26f); vicTitle.rectTransform.sizeDelta = new Vector2(0f, 52f);
            var vicSum = MakeTxt("Victory_Summary", vicCard.transform, "", 21, Hex("#F2E9D8"), TextAnchor.MiddleCenter, FontStyle.Normal);
            vicSum.rectTransform.anchorMin = new Vector2(0f, 0.35f); vicSum.rectTransform.anchorMax = new Vector2(1f, 0.72f); vicSum.rectTransform.offsetMin = vicSum.rectTransform.offsetMax = Vector2.zero;
            var nextImg = MakeImg("NextLevel_Button", vicCard.transform, Hex("#2AA89B"));
            nextImg.rectTransform.anchorMin = nextImg.rectTransform.anchorMax = nextImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            nextImg.rectTransform.anchoredPosition = new Vector2(-120f, 28f); nextImg.rectTransform.sizeDelta = new Vector2(210f, 52f);
            var nextBtn = nextImg.gameObject.AddComponent<Button>();
            var nL = MakeTxt("T", nextImg.transform, "NEXT LEVEL", 21, Hex("#141C2B"), TextAnchor.MiddleCenter); nL.rectTransform.anchorMin = Vector2.zero; nL.rectTransform.anchorMax = Vector2.one; nL.rectTransform.offsetMin = nL.rectTransform.offsetMax = Vector2.zero;
            var repImg = MakeImg("Replay_Button", vicCard.transform, Hex("#E87B35"));
            repImg.rectTransform.anchorMin = repImg.rectTransform.anchorMax = repImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            repImg.rectTransform.anchoredPosition = new Vector2(120f, 28f); repImg.rectTransform.sizeDelta = new Vector2(210f, 52f);
            var repBtn = repImg.gameObject.AddComponent<Button>();
            var rL = MakeTxt("T", repImg.transform, "REPLAY", 21, Hex("#141C2B"), TextAnchor.MiddleCenter); rL.rectTransform.anchorMin = Vector2.zero; rL.rectTransform.anchorMax = Vector2.one; rL.rectTransform.offsetMin = rL.rectTransform.offsetMax = Vector2.zero;
            vicPanel.gameObject.SetActive(false);

            var goPanel = MakeImg("GameOver_Panel", canvasGo.transform, Hex("#05070C", 0.88f));
            goPanel.rectTransform.anchorMin = Vector2.zero; goPanel.rectTransform.anchorMax = Vector2.one; goPanel.rectTransform.offsetMin = goPanel.rectTransform.offsetMax = Vector2.zero;
            var goCard = MakeImg("GameOver_Card", goPanel.transform, Hex("#0D121D", 0.98f)); goCard.rectTransform.sizeDelta = new Vector2(480f, 240f);
            var goTitle = MakeTxt("GameOver_Title", goCard.transform, "YOU DIED", 46, Hex("#D93B3B"), TextAnchor.MiddleCenter);
            goTitle.rectTransform.anchorMin = new Vector2(0f, 1f); goTitle.rectTransform.anchorMax = new Vector2(1f, 1f); goTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            goTitle.rectTransform.anchoredPosition = new Vector2(0f, -34f); goTitle.rectTransform.sizeDelta = new Vector2(0f, 60f);
            var btnImg = MakeImg("Restart_Button", goCard.transform, Hex("#2AA89B"));
            btnImg.rectTransform.anchorMin = btnImg.rectTransform.anchorMax = btnImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            btnImg.rectTransform.anchoredPosition = new Vector2(0f, 28f); btnImg.rectTransform.sizeDelta = new Vector2(260f, 54f);
            var restartBtn = btnImg.gameObject.AddComponent<Button>();
            var btnLbl = MakeTxt("T", btnImg.transform, "RESTART  (R)", 24, Hex("#141C2B"), TextAnchor.MiddleCenter); btnLbl.rectTransform.anchorMin = Vector2.zero; btnLbl.rectTransform.anchorMax = Vector2.one; btnLbl.rectTransform.offsetMin = btnLbl.rectTransform.offsetMax = Vector2.zero;
            goPanel.gameObject.SetActive(false);

            // Wire PrototypeHUD
            var hSo = new SerializedObject(hud);
            hSo.FindProperty("playerHealth").objectReferenceValue = player.GetComponent<Health>();
            hSo.FindProperty("playerController").objectReferenceValue = player.GetComponent<FirstPersonController>();
            hSo.FindProperty("noiseSystem").objectReferenceValue = systems.GetComponent<NoiseSystem>();
            hSo.FindProperty("sirenSystem").objectReferenceValue = systems.GetComponent<SirenSystem>();
            hSo.FindProperty("fpsWeapon").objectReferenceValue = player.GetComponent<FirstPersonWeapon>();
            hSo.FindProperty("healthValueText").objectReferenceValue = hpVal;
            hSo.FindProperty("healthStatusText").objectReferenceValue = hpStat;
            hSo.FindProperty("staminaFillImage").objectReferenceValue = stamFill;
            var hsProp = hSo.FindProperty("healthSegments"); hsProp.arraySize = hpSegs.Length;
            for (int i = 0; i < hpSegs.Length; i++) hsProp.GetArrayElementAtIndex(i).objectReferenceValue = hpSegs[i];
            var nsProp = hSo.FindProperty("noiseSegments"); nsProp.arraySize = noiseSegs.Length;
            for (int i = 0; i < noiseSegs.Length; i++) nsProp.GetArrayElementAtIndex(i).objectReferenceValue = noiseSegs[i];
            hSo.FindProperty("noiseValueText").objectReferenceValue = nVal;
            hSo.FindProperty("noiseStateText").objectReferenceValue = nState;
            hSo.FindProperty("compassHeadingText").objectReferenceValue = compassTxt;
            hSo.FindProperty("exitDistanceText").objectReferenceValue = exitDistTxt;
            hSo.FindProperty("crosshairRect").objectReferenceValue = chRt;
            hSo.FindProperty("hitmarkerRect").objectReferenceValue = hmRt;
            var hmProp = hSo.FindProperty("hitmarkerImages"); hmProp.arraySize = hmImgs.Length;
            for (int i = 0; i < hmImgs.Length; i++) hmProp.GetArrayElementAtIndex(i).objectReferenceValue = hmImgs[i];
            hSo.FindProperty("damageVignetteImage").objectReferenceValue = dmgVigImg;
            hSo.FindProperty("dmgArrowTop").objectReferenceValue = dmgArrowTop;
            hSo.FindProperty("dmgArrowBottom").objectReferenceValue = dmgArrowBot;
            hSo.FindProperty("dmgArrowLeft").objectReferenceValue = dmgArrowLft;
            hSo.FindProperty("dmgArrowRight").objectReferenceValue = dmgArrowRgt;
            hSo.FindProperty("bossBarRoot").objectReferenceValue = bossBar.gameObject;
            hSo.FindProperty("bossBarFill").objectReferenceValue = bossFill;
            hSo.FindProperty("bossNameText").objectReferenceValue = bossNameTxt;
            hSo.FindProperty("bossHpText").objectReferenceValue = bossHpTxt;
            var tbProp = hSo.FindProperty("weaponTabBgs"); tbProp.arraySize = tabBgs.Length;
            var ttProp = hSo.FindProperty("weaponTabTexts"); ttProp.arraySize = tabTxts.Length;
            for (int i = 0; i < 4; i++) { tbProp.GetArrayElementAtIndex(i).objectReferenceValue = tabBgs[i]; ttProp.GetArrayElementAtIndex(i).objectReferenceValue = tabTxts[i]; }
            hSo.FindProperty("weaponNameText").objectReferenceValue = wName;
            hSo.FindProperty("weaponAmmoText").objectReferenceValue = wAmmo;
            hSo.FindProperty("weaponNoiseText").objectReferenceValue = wNoise;
            hSo.FindProperty("decoyStatusText").objectReferenceValue = decoyTxt;
            hSo.FindProperty("torchStatusText").objectReferenceValue = torchTxt;
            hSo.FindProperty("sirenAlertBanner").objectReferenceValue = banner.gameObject;
            hSo.FindProperty("quietZoneText").objectReferenceValue = qzTxt;
            hSo.FindProperty("coinsText").objectReferenceValue = coinsTxt;
            hSo.FindProperty("killsText").objectReferenceValue = killsTxt;
            hSo.FindProperty("levelHeaderText").objectReferenceValue = lvlHeader;
            hSo.FindProperty("objectiveDetailText").objectReferenceValue = objDetail;
            hSo.FindProperty("exitObjectiveText").objectReferenceValue = exitObjTxt;
            hSo.FindProperty("toastText").objectReferenceValue = toastTxt;
            hSo.FindProperty("stationPromptText").objectReferenceValue = promptPill.gameObject.GetComponentInChildren<Text>();
            hSo.FindProperty("controlsOverlay").objectReferenceValue = ctrlOv.gameObject;
            hSo.FindProperty("victoryPanel").objectReferenceValue = vicPanel.gameObject;
            hSo.FindProperty("victoryTitleText").objectReferenceValue = vicTitle;
            hSo.FindProperty("victorySummaryText").objectReferenceValue = vicSum;
            hSo.FindProperty("nextLevelButton").objectReferenceValue = nextBtn;
            hSo.FindProperty("replayLevelButton").objectReferenceValue = repBtn;
            hSo.FindProperty("gameOverPanel").objectReferenceValue = goPanel.gameObject;
            hSo.FindProperty("restartButton").objectReferenceValue = restartBtn;
            hSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
