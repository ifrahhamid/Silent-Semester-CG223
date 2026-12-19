using System.Collections.Generic;
using System.IO;
using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Environment;
using SilentSemester.Player;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
using SilentSemester.Systems.Online;
using SilentSemester.Systems.Pooling;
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
    /// Assembles all 5 themed Silent Semester campus scenes (powering all 10 LevelData levels)
    /// with passable swinging doors (InteractiveDoor), full-building safety floor + exterior perimeter
    /// bounds (no falling into void), baked NavMesh flowing through doorways, Tactical FPS HUD
    /// (matching reference), Live Shop [B]/[E], Pause Menu [ESC], and Horror Tabbed Settings.
    /// </summary>
    public static class SilentSemesterLevelBuilder
    {
        private struct CampusSpec
        {
            public string SceneName;
            public string LayoutFile;
            public string AreaName;
            public bool PlaceFuses;
            public string AmbientHex;
        }

        private static readonly CampusSpec[] CampusSpecs =
        {
            new CampusSpec { SceneName = "Level_01_HostelCorridor", LayoutFile = "Layout_HostelCorridor.json", AreaName = "Area_HostelCorridor", PlaceFuses = false, AmbientHex = "#1F2A40" },
            new CampusSpec { SceneName = "Level_02_Cafeteria",      LayoutFile = "Layout_Cafeteria.json",      AreaName = "Area_Cafeteria",      PlaceFuses = false, AmbientHex = "#242D3E" },
            new CampusSpec { SceneName = "Level_03_Library",        LayoutFile = "Layout_Library.json",        AreaName = "Area_Library",        PlaceFuses = false, AmbientHex = "#1B2438" },
            new CampusSpec { SceneName = "Level_04_ComputerLab",    LayoutFile = "Layout_ComputerLab.json",    AreaName = "Area_ComputerLab",    PlaceFuses = true,  AmbientHex = "#18253A" },
            new CampusSpec { SceneName = "Level_05_Auditorium",     LayoutFile = "Layout_Auditorium.json",     AreaName = "Area_Auditorium",     PlaceFuses = false, AmbientHex = "#221E33" }
        };

        [MenuItem("Tools/Silent Semester/Build All 5 Campus Level Scenes")]
        public static string BuildAllCampusScenes()
        {
            var report = new System.Text.StringBuilder();
            var buildList = new List<EditorBuildSettingsScene>();

            // MainMenu MUST be Build Index 0!
            string menuPath = "Assets/_Project/Scenes/MainMenu.unity";
            if (File.Exists(menuPath))
                buildList.Add(new EditorBuildSettingsScene(menuPath, true));

            foreach (var spec in CampusSpecs)
            {
                string scenePath = $"Assets/_Project/Scenes/Levels/{spec.SceneName}.unity";
                string res = BuildSingleCampusScene(spec, scenePath);
                report.AppendLine(res);
                buildList.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            string protoPath = "Assets/_Project/Scenes/Levels/Prototype_Corridor.unity";
            if (File.Exists(protoPath))
                buildList.Add(new EditorBuildSettingsScene(protoPath, true));

            EditorBuildSettings.scenes = buildList.ToArray();
            AssetDatabase.SaveAssets();

            // Open MainMenu so user sees their custom Main Menu right away (or can jump to any level!)
            if (File.Exists(menuPath))
                EditorSceneManager.OpenScene(menuPath);
            else
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/Levels/Level_01_HostelCorridor.unity");

            Debug.Log("[Silent Semester] Built all 5 Campus Scenes + Build Settings:\n" + report);
            return report.ToString();
        }

        private static string BuildSingleCampusScene(CampusSpec spec, string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");

            // 1. Build real campus area from Layout JSON
            string layoutPath = $"Assets/_Project/Art/Environment/Layouts/{spec.LayoutFile}";
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(layoutPath);
            EditorApplication.ExecuteMenuItem("Tools/Silent Semester/Environment/Build Area From Selected Layout");
            Selection.activeObject = null;

            var area = GameObject.Find(spec.AreaName);
            if (area == null) throw new System.Exception($"Failed to build {spec.AreaName}");

            var bounds = new Bounds();
            bool hasBounds = false;
            var floorBounds = new Bounds();
            bool hasFloorBounds = false;
            foreach (var t in area.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            foreach (Transform child in area.transform)
            {
                bool isFloor = child.name.Contains("MOD_Floor") || child.name.Contains("Stage");
                foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                    else bounds.Encapsulate(r.bounds);
                    if (isFloor)
                    {
                        if (!hasFloorBounds) { floorBounds = r.bounds; hasFloorBounds = true; }
                        else floorBounds.Encapsulate(r.bounds);
                    }
                }
            }
            if (!hasFloorBounds) floorBounds = bounds;

            // Keep environment lights shadowless so URP's 2048x2048 punctual shadow atlas is never exceeded
            // (Flashlight + Directional moon keep crisp shadows while ceiling fluorescents stay fast & moody).
            foreach (var l in area.GetComponentsInChildren<Light>(true))
            {
                l.shadows = LightShadows.None;
                if (l.gameObject.name.Contains("Fluorescent")) { l.intensity = 4.2f; l.range = 9.5f; }
            }

            // 2. Make door leaves smoothly swing open on approach & place dark room-backing slabs
            // just behind perimeter doorways so open/ajar doors never reveal empty void outside the building.
            var doorColliders = new List<Collider>();
            int doorCount = 0;
            foreach (var t in area.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("PF_SM_Door_"))
                {
                    if (t.GetComponent<InteractiveDoor>() == null)
                        t.gameObject.AddComponent<InteractiveDoor>();
                    doorCount++;
                    foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    {
                        c.enabled = false;
                        doorColliders.Add(c);
                    }
                }
            }
            AddDoorwayDarkBackings(area.transform, floorBounds, envLayer);

            // Continuous floor collider matching the exact interior footprint so player/zombies never fall.
            AddFullBuildingSafetyFloor(area.transform, floorBounds, envLayer);
            // Tight perimeter collision bounds right along the exterior walls BEFORE NavMesh bake
            // so NavMesh & walkable sampling stay 100% inside the building interior.
            AddExteriorPerimeterBounds(area.transform, floorBounds, envLayer);
            Physics.SyncTransforms();

            // 3. Bake NavMeshSurface with doorways open!
            var navSurface = area.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.layerMask = 1 << envLayer;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();

            // Re-enable door colliders so closed doors feel physical until InteractiveDoor swings them open!
            foreach (var c in doorColliders) c.enabled = true;
            Physics.SyncTransforms();

            // 4. Sample walkable NavMesh cluster strictly inside the interior floor footprint
            var interiorSampleBounds = new Bounds(floorBounds.center, new Vector3(
                Mathf.Max(1.5f, floorBounds.size.x - 1.4f),
                floorBounds.size.y,
                Mathf.Max(1.5f, floorBounds.size.z - 1.4f)));
            var walkable = SampleWalkableGrid(interiorSampleBounds, 0.85f);
            var mainCluster = FindLargestConnectedWalkableCluster(walkable);
            Vector3 playerSpawn = PickExtremePoint(mainCluster, preferMaxX: true, centerZ: floorBounds.center.z);
            Vector3 exitPos = PickFarthestPoint(mainCluster, playerSpawn);
            List<Vector3> enemySpawns = PickSpreadPoints(mainCluster, playerSpawn, 4, minDistFromPlayer: 5.0f);
            Vector3 stationPos = PickPointAtDistance(mainCluster, playerSpawn, 2.2f, 4.0f);
            Vector3 quietPos = PickPointAtDistance(mainCluster, playerSpawn, 3.5f, 6.5f, avoidPos: stationPos);

            // 5. Nighttime lighting + Post-Processing
            SetupLightingAndVolume(spec.AmbientHex);

            // 6. Systems (Noise, Pool, Siren, Economy, Level, Audio, Leaderboard)
            var systems = SetupSystems(enemySpawns);

            // 7. Player_FPS + Cinemachine 3 FPS Camera
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player_FPS.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.name = "Player_FPS";
            player.transform.position = playerSpawn + Vector3.up * 0.05f;
            Vector3 lookDir = exitPos - playerSpawn; lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
                player.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            SetupFpsCamera(player);

            // 8. Gameplay Props (UpgradeStation, QuietZone, ExitZone, Medkit, Fuses)
            PlaceGameplayProps(stationPos, quietPos, exitPos, mainCluster, playerSpawn, spec.PlaceFuses);

            // 9. Tactical FPS HUD (Reference Image 2) + Shop + Pause Menu + Horror Settings (Reference Image 1)
            BuildTacticalHudCanvas(player, systems);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);

            var path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            NavMesh.CalculatePath(enemySpawns.Count > 0 ? enemySpawns[0] : exitPos, playerSpawn, filter, path);

            return $"{spec.SceneName}: Saved={saved} | Doors={doorCount} | WalkCells={mainCluster.Count} | Path={path.status}";
        }

        private static void AddDoorwayDarkBackings(Transform parent, Bounds floorB, int envLayer)
        {
            var root = new GameObject("Perimeter_DoorBackings");
            root.layer = envLayer;
            root.transform.SetParent(parent, false);

            var darkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_DarkRoomBackdrop.mat");
            if (darkMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                darkMat = new Material(shader);
                darkMat.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.045f, 1f));
                darkMat.SetFloat("_Smoothness", 0.05f);
                AssetDatabase.CreateAsset(darkMat, "Assets/_Project/Art/Materials/Mat_DarkRoomBackdrop.mat");
            }

            int idx = 0;
            foreach (Transform child in parent)
            {
                if (!child.name.Contains("PF_MOD_DoorFrame_")) continue;
                var b = new Bounds(); bool hb = false;
                foreach (var r in child.GetComponentsInChildren<Renderer>())
                {
                    if (!hb) { b = r.bounds; hb = true; } else b.Encapsulate(r.bounds);
                }
                if (!hb) continue;

                // Determine which outer wall this doorway sits on, and place a dark room-shadow wall 0.45m outside it.
                Vector3 c = b.center;
                Vector3 outward = Vector3.zero;
                bool alignedAlongX = b.size.x > b.size.z;
                if (alignedAlongX)
                    outward = (Mathf.Abs(c.z - floorB.max.z) < Mathf.Abs(c.z - floorB.min.z)) ? Vector3.forward : Vector3.back;
                else
                    outward = (Mathf.Abs(c.x - floorB.max.x) < Mathf.Abs(c.x - floorB.min.x)) ? Vector3.right : Vector3.left;

                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = $"DoorBackdrop_{++idx}";
                panel.layer = envLayer;
                panel.transform.SetParent(root.transform, false);
                panel.transform.position = c + outward * 0.42f;
                panel.transform.localScale = alignedAlongX
                    ? new Vector3(b.size.x + 0.6f, b.size.y + 0.4f, 0.08f)
                    : new Vector3(0.08f, b.size.y + 0.4f, b.size.z + 0.6f);
                Object.DestroyImmediate(panel.GetComponent<Collider>());
                panel.GetComponent<Renderer>().sharedMaterial = darkMat;
            }
        }

        private static void AddFullBuildingSafetyFloor(Transform parent, Bounds b, int envLayer)
        {
            var f = new GameObject("SafetyFloor_FullBuilding");
            f.layer = envLayer;
            f.transform.SetParent(parent, false);
            f.transform.position = new Vector3(b.center.x, -0.18f, b.center.z);
            var bc = f.AddComponent<BoxCollider>();
            bc.size = new Vector3(b.size.x + 1.0f, 0.32f, b.size.z + 1.0f);
        }

        private static void AddExteriorPerimeterBounds(Transform parent, Bounds b, int envLayer)
        {
            var root = new GameObject("SafetyBounds_Exterior");
            root.layer = envLayer;
            root.transform.SetParent(parent, false);

            // Sit flush on the outer perimeter wall planes so players/zombies never clip outside into void.
            float pad = 0.06f;
            float w = b.size.x + pad * 2f;
            float d = b.size.z + pad * 2f;
            float h = 5f;
            float y = 2.0f;

            void Wall(string n, Vector3 pos, Vector3 sz)
            {
                var g = new GameObject(n); g.layer = envLayer; g.transform.SetParent(root.transform, false);
                g.transform.position = pos; g.AddComponent<BoxCollider>().size = sz;
            }
            Wall("ExtBound_East",  new Vector3(b.max.x + pad, y, b.center.z), new Vector3(0.24f, h, d + 0.8f));
            Wall("ExtBound_West",  new Vector3(b.min.x - pad, y, b.center.z), new Vector3(0.24f, h, d + 0.8f));
            Wall("ExtBound_North", new Vector3(b.center.x, y, b.max.z + pad), new Vector3(w + 0.8f, h, 0.24f));
            Wall("ExtBound_South", new Vector3(b.center.x, y, b.min.z - pad), new Vector3(w + 0.8f, h, 0.24f));
        }

        private static List<Vector3> SampleWalkableGrid(Bounds b, float step)
        {
            var pts = new List<Vector3>();
            for (float x = Mathf.Floor(b.min.x); x <= Mathf.Ceil(b.max.x); x += step)
            {
                for (float z = Mathf.Floor(b.min.z); z <= Mathf.Ceil(b.max.z); z += step)
                {
                    if (NavMesh.SamplePosition(new Vector3(x, 0.25f, z), out NavMeshHit hit, 0.55f, NavMesh.AllAreas))
                    {
                        if (hit.position.y >= -0.2f && hit.position.y <= 1.2f)
                            pts.Add(hit.position);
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
            // Prefer the requested X end while staying close to the room/corridor Z midline
            // so the player spawns cleanly centered rather than nose-first into a side wall.
            Vector3 best = pts[0];
            float bestScore = float.MinValue;
            foreach (var p in pts)
            {
                float xScore = preferMaxX ? p.x : -p.x;
                float zPenalty = Mathf.Abs(p.z - centerZ) * 0.65f;
                float score = xScore - zPenalty;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private static Vector3 PickFarthestPoint(List<Vector3> pts, Vector3 from)
        {
            Vector3 best = pts[0]; float maxD = -1f;
            foreach (var p in pts) { float d = (p - from).sqrMagnitude; if (d > maxD) { maxD = d; best = p; } }
            return best;
        }

        private static Vector3 PickPointAtDistance(List<Vector3> pts, Vector3 from, float minD, float maxD, Vector3? avoidPos = null)
        {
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
            var candidates = new List<Vector3>();
            foreach (var p in pts) if (Vector3.Distance(p, playerSpawn) >= minDistFromPlayer) candidates.Add(p);
            if (candidates.Count == 0) candidates = pts;
            result.Add(PickFarthestPoint(candidates, playerSpawn));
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

        private static void SetupLightingAndVolume(string ambientHex)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            ColorUtility.TryParseHtmlString(ambientHex, out var ambCol);
            RenderSettings.ambientLight = ambCol;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ColorUtility.TryParseHtmlString("#0C111C", out var fogCol);
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = 0.025f;

            var dirLight = GameObject.Find("Directional Light");
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                var dl = dirLight.GetComponent<Light>();
                ColorUtility.TryParseHtmlString("#7FA1D9", out var moonCol);
                dl.color = moonCol; dl.intensity = 0.38f;
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Art/Materials/Volume_NightCampus.asset");
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume");
                var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile;
            }
        }

        private static GameObject SetupSystems(List<Vector3> enemySpawns)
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
            var sirenImpulse = systems.AddComponent<CinemachineImpulseSource>();
            sirenImpulse.DefaultVelocity = new Vector3(0.25f, 0.25f, 0.25f);
            var sirenSys = systems.AddComponent<SirenSystem>();
            var econ = systems.AddComponent<EconomyManager>();
            var lvlMgr = systems.AddComponent<LevelManager>();
            systems.AddComponent<AudioManager>();
            systems.AddComponent<OnlineLeaderboardService>();

            var walkerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Walker.prefab");
            var runnerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Runner.prefab");
            var screamerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Screamer.prefab");
            var bossPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_ProctorBoss.prefab");
            var coinPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Coin.prefab");

            var sSo = new SerializedObject(sirenSys);
            sSo.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab;
            sSo.FindProperty("runnersPerSiren").intValue = 6;
            sSo.FindProperty("sirenDuration").floatValue = 10f;
            sSo.FindProperty("sirenImpulse").objectReferenceValue = sirenImpulse;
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

        private static void PlaceGameplayProps(Vector3 stationPos, Vector3 quietPos, Vector3 exitPos, List<Vector3> walkable, Vector3 playerSpawn, bool placeFuses)
        {
            var propsRoot = new GameObject("GameplayProps");
            var matTeal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Player_Teal.mat");
            var matGreen = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Zombie_Green.mat");

            var stPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/UpgradeStation.prefab");
            if (stPrefab != null)
            {
                var st = (GameObject)PrefabUtility.InstantiatePrefab(stPrefab, propsRoot.transform);
                st.name = "UpgradeStation"; st.transform.position = stationPos;
            }

            var qz = new GameObject("QuietZone_Alcove"); qz.transform.SetParent(propsRoot.transform, false); qz.transform.position = quietPos;
            var qCol = qz.AddComponent<BoxCollider>(); qCol.isTrigger = true; qCol.size = new Vector3(2.4f, 2.4f, 2.4f); qCol.center = new Vector3(0f, 1.2f, 0f);
            qz.AddComponent<QuietZone>();
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.name = "QuietZone_FloorMarker"; pad.transform.SetParent(qz.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.02f, 0f); pad.transform.localScale = new Vector3(2.2f, 0.02f, 2.2f);
            Object.DestroyImmediate(pad.GetComponent<Collider>()); pad.GetComponent<Renderer>().sharedMaterial = matTeal;

            var exitGo = new GameObject("LevelExit_Zone"); exitGo.transform.SetParent(propsRoot.transform, false); exitGo.transform.position = exitPos;
            var exCol = exitGo.AddComponent<BoxCollider>(); exCol.isTrigger = true; exCol.size = new Vector3(2.4f, 2.6f, 2.4f); exCol.center = new Vector3(0f, 1.3f, 0f);
            exitGo.AddComponent<LevelExitZone>();
            var exMarker = GameObject.CreatePrimitive(PrimitiveType.Cube); exMarker.name = "Exit_FloorBeacon"; exMarker.transform.SetParent(exitGo.transform, false);
            exMarker.transform.localPosition = new Vector3(0f, 0.03f, 0f); exMarker.transform.localScale = new Vector3(2.0f, 0.04f, 2.0f);
            Object.DestroyImmediate(exMarker.GetComponent<Collider>()); exMarker.GetComponent<Renderer>().sharedMaterial = matGreen;
            var exLightGo = new GameObject("Exit_GreenLight"); exLightGo.transform.SetParent(exitGo.transform, false); exLightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var exLight = exLightGo.AddComponent<Light>(); exLight.type = LightType.Point; exLight.color = new Color(0.25f, 0.9f, 0.45f); exLight.intensity = 4.5f; exLight.range = 6f; exLight.shadows = LightShadows.None;

            var medPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Health.prefab");
            if (medPrefab != null)
            {
                var med = (GameObject)PrefabUtility.InstantiatePrefab(medPrefab, propsRoot.transform);
                med.transform.position = PickPointAtDistance(walkable, playerSpawn, 4.5f, 9.0f, avoidPos: quietPos) + Vector3.up * 0.1f;
            }

            if (placeFuses)
            {
                var fusePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Fuse.prefab");
                var fusePts = PickSpreadPoints(walkable, playerSpawn, 3, minDistFromPlayer: 3.0f);
                for (int i = 0; i < fusePts.Count && fusePrefab != null; i++)
                {
                    var f = (GameObject)PrefabUtility.InstantiatePrefab(fusePrefab, propsRoot.transform);
                    f.name = $"Pickup_Fuse_{i + 1}"; f.transform.position = fusePts[i] + Vector3.up * 0.1f;
                }
            }
        }

        /// <summary>
        /// Builds the sleek Tactical FPS HUD matching the user's reference screenshot!
        /// </summary>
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

            // === 1. TOP-LEFT OBJECTIVE CARD (Reference Image 2) ===
            var objCard = MakeImg("HUD_ObjectiveCard", canvasGo.transform, cardDark);
            objCard.rectTransform.anchorMin = objCard.rectTransform.anchorMax = objCard.rectTransform.pivot = new Vector2(0f, 1f);
            objCard.rectTransform.anchoredPosition = new Vector2(28f, -24f);
            objCard.rectTransform.sizeDelta = new Vector2(390f, 152f);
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

            // Quiet zone indicator under Objective Card
            var qzTxt = MakeTxt("QuietZone_Badge", canvasGo.transform, "QUIET ZONE  —  2x NOISE DECAY", 17, Hex("#2AA89B"));
            qzTxt.rectTransform.anchorMin = qzTxt.rectTransform.anchorMax = qzTxt.rectTransform.pivot = new Vector2(0f, 1f);
            qzTxt.rectTransform.anchoredPosition = new Vector2(32f, -186f); qzTxt.rectTransform.sizeDelta = new Vector2(360f, 26f);
            qzTxt.gameObject.SetActive(false);

            // === 2. TOP-CENTER COMPASS BAR + EXIT DISTANCE (Reference Image 2) ===
            var compBar = MakeImg("HUD_CompassBar", canvasGo.transform, cardDark);
            compBar.rectTransform.anchorMin = compBar.rectTransform.anchorMax = compBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            compBar.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            compBar.rectTransform.sizeDelta = new Vector2(540f, 44f);
            var exitDistTxt = MakeTxt("Exit_Distance", compBar.transform, "EXIT  14 m", 15, Hex("#38D98E"), TextAnchor.UpperCenter);
            exitDistTxt.rectTransform.anchorMin = new Vector2(0f, 0.52f); exitDistTxt.rectTransform.anchorMax = new Vector2(1f, 1f); exitDistTxt.rectTransform.offsetMin = exitDistTxt.rectTransform.offsetMax = Vector2.zero;
            var compassTxt = MakeTxt("Compass_Heading", compBar.transform, "NW        |        N        |        NE", 16, Hex("#D1D5DB"), TextAnchor.LowerCenter, FontStyle.Normal);
            compassTxt.rectTransform.anchorMin = new Vector2(0f, 0.04f); compassTxt.rectTransform.anchorMax = new Vector2(1f, 0.52f); compassTxt.rectTransform.offsetMin = compassTxt.rectTransform.offsetMax = Vector2.zero;

            // Siren Alert Banner below Compass
            var banner = MakeImg("Siren_AlertBanner", canvasGo.transform, Hex("#C82828", 0.94f));
            banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = banner.rectTransform.pivot = new Vector2(0.5f, 1f);
            banner.rectTransform.anchoredPosition = new Vector2(0f, -74f); banner.rectTransform.sizeDelta = new Vector2(620f, 44f);
            var bTxt = MakeTxt("Banner_Text", banner.transform, "!  CAMPUS SIREN TRIGGERED  —  6 RUNNERS INCOMING  !", 19, Hex("#FFF4E6"), TextAnchor.MiddleCenter);
            bTxt.rectTransform.anchorMin = Vector2.zero; bTxt.rectTransform.anchorMax = Vector2.one; bTxt.rectTransform.offsetMin = bTxt.rectTransform.offsetMax = Vector2.zero;
            banner.gameObject.SetActive(false);

            // === 3. TOP-RIGHT COINS & KILLS PILLS (Reference Image 2) ===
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

            // === 4. BOTTOM-LEFT SEGMENTED HEALTH & STAMINA CARD (Reference Image 2) ===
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

            // 10 segmented emerald health blocks
            var hpSegs = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                var seg = MakeImg($"HPSeg_{i}", hpCard.transform, Hex("#38D98E"));
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = seg.rectTransform.pivot = new Vector2(0f, 1f);
                seg.rectTransform.anchoredPosition = new Vector2(18f + i * 34.8f, -82f);
                seg.rectTransform.sizeDelta = new Vector2(30f, 12f);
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

            // === 5. BOTTOM-CENTER SEGMENTED NOISE EQ CARD + KEYBAR (Reference Image 2) ===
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

            // 20 rising EQ bars (taller toward ALERT right end, just like Image 2!)
            var noiseSegs = new Image[20];
            for (int i = 0; i < 20; i++)
            {
                float hBar = Mathf.Lerp(10f, 26f, i / 19f);
                var seg = MakeImg($"NSeg_{i}", noiseCard.transform, Hex("#242A36"));
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = seg.rectTransform.pivot = new Vector2(0f, 0f);
                seg.rectTransform.anchoredPosition = new Vector2(18f + i * 20.8f, 26f);
                seg.rectTransform.sizeDelta = new Vector2(15f, hBar);
                noiseSegs[i] = seg;
            }

            var nAxis = MakeTxt("N_Axis", noiseCard.transform, "SILENT               QUIET               LOUD               ALERT", 11, Hex("#6B7280"), TextAnchor.MiddleCenter);
            nAxis.rectTransform.anchorMin = new Vector2(0f, 0f); nAxis.rectTransform.anchorMax = new Vector2(1f, 0f); nAxis.rectTransform.pivot = new Vector2(0.5f, 0f);
            nAxis.rectTransform.anchoredPosition = new Vector2(0f, 6f); nAxis.rectTransform.sizeDelta = new Vector2(0f, 16f);

            var keybar = MakeTxt("HUD_Keybar", canvasGo.transform, "[B] SHOP     [ESC] PAUSE     [TAB] CONTROLS", 14, Hex("#D1D5DB"), TextAnchor.MiddleCenter);
            keybar.rectTransform.anchorMin = keybar.rectTransform.anchorMax = keybar.rectTransform.pivot = new Vector2(0.5f, 0f);
            keybar.rectTransform.anchoredPosition = new Vector2(0f, 14f); keybar.rectTransform.sizeDelta = new Vector2(460f, 24f);

            // === 6. BOTTOM-RIGHT 4-TAB WEAPON CARD (Reference Image 2) ===
            var wCard = MakeImg("HUD_WeaponCard", canvasGo.transform, cardDark);
            wCard.rectTransform.anchorMin = wCard.rectTransform.anchorMax = wCard.rectTransform.pivot = new Vector2(1f, 0f);
            wCard.rectTransform.anchoredPosition = new Vector2(-28f, 24f); wCard.rectTransform.sizeDelta = new Vector2(420f, 148f);

            string[] tabLabels = { "1 PISTOL", "2 BAT", "3 SMG", "4 RIFLE" };
            var tabBgs = new Image[4];
            var tabTxts = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var tb = MakeImg($"WTab_{i}", wCard.transform, i == 0 ? Hex("#D98C38") : Hex("#181D26"));
                tb.rectTransform.anchorMin = tb.rectTransform.anchorMax = tb.rectTransform.pivot = new Vector2(0f, 1f);
                tb.rectTransform.anchoredPosition = new Vector2(16f + i * 98f, -12f);
                tb.rectTransform.sizeDelta = new Vector2(92f, 26f);
                var tt = MakeTxt("T", tb.transform, tabLabels[i], 13, i == 0 ? Hex("#10141C") : Hex("#9CA3AF"), TextAnchor.MiddleCenter);
                tt.rectTransform.anchorMin = Vector2.zero; tt.rectTransform.anchorMax = Vector2.one; tt.rectTransform.offsetMin = tt.rectTransform.offsetMax = Vector2.zero;
                tabBgs[i] = tb; tabTxts[i] = tt;
            }

            var wName = MakeTxt("Weapon_Name", wCard.transform, "CAMPUS PISTOL", 26, Hex("#F9FAFB"));
            wName.rectTransform.anchorMin = wName.rectTransform.anchorMax = wName.rectTransform.pivot = new Vector2(0f, 1f);
            wName.rectTransform.anchoredPosition = new Vector2(18f, -48f); wName.rectTransform.sizeDelta = new Vector2(360f, 34f);

            var wNoise = MakeTxt("Weapon_Noise", wCard.transform, "10 DMG   |   +2 NOISE / SHOT   |   SEMI", 14, Hex("#E87B35"));
            wNoise.rectTransform.anchorMin = wNoise.rectTransform.anchorMax = wNoise.rectTransform.pivot = new Vector2(0f, 1f);
            wNoise.rectTransform.anchoredPosition = new Vector2(18f, -84f); wNoise.rectTransform.sizeDelta = new Vector2(380f, 24f);

            var decoyTxt = MakeTxt("Decoy_Status", wCard.transform, "[G] DECOY  READY", 14, Hex("#F5C249"));
            decoyTxt.rectTransform.anchorMin = decoyTxt.rectTransform.anchorMax = decoyTxt.rectTransform.pivot = new Vector2(0f, 0f);
            decoyTxt.rectTransform.anchoredPosition = new Vector2(18f, 14f); decoyTxt.rectTransform.sizeDelta = new Vector2(190f, 24f);

            var torchTxt = MakeTxt("Torch_Status", wCard.transform, "[F] TORCH  ON", 14, Hex("#D1D5DB"), TextAnchor.MiddleRight);
            torchTxt.rectTransform.anchorMin = torchTxt.rectTransform.anchorMax = torchTxt.rectTransform.pivot = new Vector2(1f, 0f);
            torchTxt.rectTransform.anchoredPosition = new Vector2(-18f, 14f); torchTxt.rectTransform.sizeDelta = new Vector2(170f, 24f);

            // Center Crosshair
            var chGo = new GameObject("Crosshair"); chGo.layer = LayerMask.NameToLayer("UI"); chGo.transform.SetParent(canvasGo.transform, false);
            var chRt = chGo.AddComponent<RectTransform>(); chRt.sizeDelta = new Vector2(36f, 36f);
            void Tick(string n, Vector2 pos, Vector2 sz) { var img = MakeImg(n, chGo.transform, Hex("#F2E9D8", 0.92f)); img.raycastTarget = false; img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = sz; }
            Tick("Dot", Vector2.zero, new Vector2(3f, 3f));
            Tick("Top", new Vector2(0f, 10f), new Vector2(2f, 8f));
            Tick("Bot", new Vector2(0f, -10f), new Vector2(2f, 8f));
            Tick("Lft", new Vector2(-10f, 0f), new Vector2(8f, 2f));
            Tick("Rgt", new Vector2(10f, 0f), new Vector2(8f, 2f));

            // Floating Toast + [E] Station Prompt (styled like Reference Image 2's [E] SEARCH DESK pill!)
            var toastTxt = MakeTxt("Toast_Text", canvasGo.transform, "", 22, Hex("#F5C249"), TextAnchor.MiddleCenter);
            toastTxt.rectTransform.anchorMin = toastTxt.rectTransform.anchorMax = toastTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            toastTxt.rectTransform.anchoredPosition = new Vector2(0f, 165f); toastTxt.rectTransform.sizeDelta = new Vector2(900f, 36f);
            toastTxt.gameObject.SetActive(false);

            var promptPill = MakeImg("Station_PromptPill", canvasGo.transform, cardDark);
            promptPill.rectTransform.anchorMin = promptPill.rectTransform.anchorMax = promptPill.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            promptPill.rectTransform.anchoredPosition = new Vector2(180f, -40f); promptPill.rectTransform.sizeDelta = new Vector2(280f, 44f);
            var promptTxt = MakeTxt("Station_Prompt", promptPill.transform, "[E]  OPEN UPGRADE SHOP", 16, Hex("#F9FAFB"), TextAnchor.MiddleCenter);
            promptTxt.rectTransform.anchorMin = Vector2.zero; promptTxt.rectTransform.anchorMax = Vector2.one; promptTxt.rectTransform.offsetMin = promptTxt.rectTransform.offsetMax = Vector2.zero;
            promptPill.gameObject.SetActive(false);

            // Quick [TAB] Controls Overlay
            var ctrlOv = MakeImg("Controls_Overlay", canvasGo.transform, Hex("#0A0E16", 0.92f));
            ctrlOv.rectTransform.sizeDelta = new Vector2(540f, 360f);
            var ctrlTxt = MakeTxt("Txt", ctrlOv.transform,
                "CONTROLS\n\nWASD / Arrows : Move\nShift : Sprint (Uses Stamina)\nMouse + LMB : Aim & Fire / Melee\n1 - 4 / Scroll : Switch Unlocked Weapons\nG : Throw Alarm-Clock Decoy\nF : Toggle Flashlight\nB / E : Open Upgrade Shop\nESC : Pause & Settings",
                19, Hex("#E5E7EB"), TextAnchor.MiddleCenter, FontStyle.Normal);
            ctrlTxt.rectTransform.anchorMin = Vector2.zero; ctrlTxt.rectTransform.anchorMax = Vector2.one; ctrlTxt.rectTransform.offsetMin = ctrlTxt.rectTransform.offsetMax = Vector2.zero;
            ctrlOv.gameObject.SetActive(false);

            // === LIVE UPGRADE SHOP PANEL ===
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

            // === PAUSE MENU PANEL ([ESC]) ===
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

            // === VICTORY & GAME OVER PANELS ===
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
            var tbProp = hSo.FindProperty("weaponTabBgs"); tbProp.arraySize = tabBgs.Length;
            var ttProp = hSo.FindProperty("weaponTabTexts"); ttProp.arraySize = tabTxts.Length;
            for (int i = 0; i < 4; i++) { tbProp.GetArrayElementAtIndex(i).objectReferenceValue = tabBgs[i]; ttProp.GetArrayElementAtIndex(i).objectReferenceValue = tabTxts[i]; }
            hSo.FindProperty("weaponNameText").objectReferenceValue = wName;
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
