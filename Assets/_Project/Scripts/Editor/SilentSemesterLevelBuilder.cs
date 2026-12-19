using System.Collections.Generic;
using System.IO;
using SilentSemester.Combat;
using SilentSemester.Core;
using SilentSemester.Systems;
using SilentSemester.Systems.Economy;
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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentSemester.EditorTools
{
    /// <summary>
    /// Assembles all 5 themed Silent Semester campus scenes (powering all 10 LevelData levels)
    /// from the imported Area Layout JSONs with baked NavMesh, solid safety floor + perimeter
    /// collision blockers (preventing falling out of bounds), Upgrade Station, Quiet Zone,
    /// Exit Zone, Medkits/Fuses, and full HUD + Live Upgrade Shop + Victory UI.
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

            foreach (var spec in CampusSpecs)
            {
                string scenePath = $"Assets/_Project/Scenes/Levels/{spec.SceneName}.unity";
                string res = BuildSingleCampusScene(spec, scenePath);
                report.AppendLine(res);
                buildList.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            // Keep Prototype_Corridor at the end for reference
            string protoPath = "Assets/_Project/Scenes/Levels/Prototype_Corridor.unity";
            if (File.Exists(protoPath))
                buildList.Add(new EditorBuildSettingsScene(protoPath, true));

            EditorBuildSettings.scenes = buildList.ToArray();
            AssetDatabase.SaveAssets();

            // Reopen Level 1 so the user can press Play immediately
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Levels/Level_01_HostelCorridor.unity");
            Debug.Log("[Silent Semester] Built all 5 Campus Scenes:\n" + report);
            return report.ToString();
        }

        private static string BuildSingleCampusScene(CampusSpec spec, string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            int envLayer = LayerMask.NameToLayer("Environment");

            // 1. Build real imported campus geometry from Layout JSON
            string layoutPath = $"Assets/_Project/Art/Environment/Layouts/{spec.LayoutFile}";
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(layoutPath);
            EditorApplication.ExecuteMenuItem("Tools/Silent Semester/Environment/Build Area From Selected Layout");
            Selection.activeObject = null;

            var area = GameObject.Find(spec.AreaName);
            if (area == null) throw new System.Exception($"Failed to build {spec.AreaName} from {layoutPath}");

            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (var t in area.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;
            foreach (var r in area.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            foreach (var l in area.GetComponentsInChildren<Light>(true))
            {
                if (l.gameObject.name.Contains("Fluorescent")) { l.intensity = 6.5f; l.range = 11f; }
            }

            // Close decorative open single-door leaves so player never walks out of bounds through side rooms
            foreach (var t in area.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("PF_MOD_DoorFrame_Single"))
                {
                    var blocker = new GameObject("DoorBlocker");
                    blocker.layer = envLayer;
                    blocker.transform.SetParent(t, false);
                    blocker.transform.localPosition = new Vector3(0f, 0f, 1.15f);
                    var bc = blocker.AddComponent<BoxCollider>();
                    bc.size = new Vector3(1.25f, 0.35f, 2.3f);
                }
            }

            Physics.SyncTransforms();

            // 2. Bake NavMeshSurface on the real geometry first
            var navSurface = area.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.layerMask = 1 << envLayer;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();

            // 3. Scan actual walkable NavMesh points to find the largest connected playable component
            var walkable = SampleWalkableGrid(bounds, 1.0f);
            var mainComponent = FindLargestConnectedWalkableCluster(walkable);
            if (mainComponent.Count < 4)
            {
                // Fallback: add solid floor plane under bounds and re-bake if layout had thin floor colliders
                AddSafetyFloor(area.transform, bounds, envLayer);
                Physics.SyncTransforms();
                navSurface.BuildNavMesh();
                walkable = SampleWalkableGrid(bounds, 1.0f);
                mainComponent = FindLargestConnectedWalkableCluster(walkable);
            }

            // Always add solid Safety Floor + 4 Perimeter Invisible Walls around the playable cluster
            // so the player can NEVER fall into the void anywhere!
            Bounds walkBounds = ComputePointsBounds(mainComponent);
            AddSafetyFloorAndPerimeterWalls(area.transform, walkBounds, envLayer);

            // Pick clean spread-out gameplay points inside mainComponent
            Vector3 playerSpawn = PickExtremePoint(mainComponent, preferMaxX: true);
            Vector3 exitPos = PickFarthestPoint(mainComponent, playerSpawn);
            List<Vector3> enemySpawns = PickSpreadPoints(mainComponent, playerSpawn, 4, minDistFromPlayer: 5.5f);
            Vector3 stationPos = PickPointAtDistance(mainComponent, playerSpawn, 2.2f, 3.8f);
            Vector3 quietPos = PickPointAtDistance(mainComponent, playerSpawn, 3.5f, 6.5f, avoidPos: stationPos);

            // 4. Atmospheric nighttime lighting + URP Global Volume
            SetupLightingAndVolume(spec.AmbientHex);

            // 5. Systems (NoiseSystem, PoolManager, SirenSystem, EconomyManager, LevelManager)
            var systems = SetupSystems(enemySpawns);

            // 6. Player_FPS + Cinemachine 3 FPS Camera
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player_FPS.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.name = "Player_FPS";
            player.transform.position = playerSpawn + Vector3.up * 0.05f;
            Vector3 lookDir = exitPos - playerSpawn; lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.01f)
                player.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            SetupFpsCamera(player);

            // 7. Upgrade Station, Quiet Zone, Exit Zone, Medkit, and Fuses (Computer Lab)
            PlaceGameplayProps(stationPos, quietPos, exitPos, mainComponent, playerSpawn, spec.PlaceFuses);

            // 8. Full Production HUD + Shop Panel + Victory Panel + Game Over Panel
            BuildFullHudCanvas(player, systems);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);

            // Verify NavMesh path from first enemy spawn to player!
            var path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            NavMesh.CalculatePath(enemySpawns.Count > 0 ? enemySpawns[0] : exitPos, playerSpawn, filter, path);

            return $"{spec.SceneName}: Saved={saved} | WalkCells={mainComponent.Count} | Path={path.status} | Player={playerSpawn} | Exit={exitPos}";
        }

        private static List<Vector3> SampleWalkableGrid(Bounds b, float step)
        {
            var pts = new List<Vector3>();
            for (float x = Mathf.Floor(b.min.x); x <= Mathf.Ceil(b.max.x); x += step)
            {
                for (float z = Mathf.Floor(b.min.z); z <= Mathf.Ceil(b.max.z); z += step)
                {
                    if (NavMesh.SamplePosition(new Vector3(x, b.min.y + 0.35f, z), out NavMeshHit hit, 0.55f, NavMesh.AllAreas))
                    {
                        if (hit.position.y < b.min.y + 1.5f)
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

        private static Bounds ComputePointsBounds(List<Vector3> pts)
        {
            if (pts.Count == 0) return new Bounds(Vector3.zero, new Vector3(10, 1, 10));
            var b = new Bounds(pts[0], Vector3.zero);
            for (int i = 1; i < pts.Count; i++) b.Encapsulate(pts[i]);
            return b;
        }

        private static void AddSafetyFloor(Transform parent, Bounds b, int envLayer)
        {
            var f = new GameObject("SafetyFloor_Solid");
            f.layer = envLayer;
            f.transform.SetParent(parent, false);
            f.transform.position = new Vector3(b.center.x, b.min.y - 0.1f, b.center.z);
            var bc = f.AddComponent<BoxCollider>();
            bc.size = new Vector3(b.size.x + 2f, 0.3f, b.size.z + 2f);
        }

        private static void AddSafetyFloorAndPerimeterWalls(Transform parent, Bounds wb, int envLayer)
        {
            var root = new GameObject("SafetyBounds_NoFall");
            root.layer = envLayer;
            root.transform.SetParent(parent, false);

            // Continuous floor slab underneath the playable NavMesh so zero seam drops can occur
            var floor = new GameObject("SafetyFloor_Collider");
            floor.layer = envLayer;
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(wb.center.x, wb.min.y - 0.18f, wb.center.z);
            var fc = floor.AddComponent<BoxCollider>();
            fc.size = new Vector3(wb.size.x + 4f, 0.3f, wb.size.z + 4f);

            // 4 invisible perimeter walls snug outside walkable bounds (pad = 0.85m)
            float pad = 0.85f;
            float w = wb.size.x + pad * 2f;
            float d = wb.size.z + pad * 2f;
            float h = 4.0f;
            float y = wb.min.y + h * 0.5f;

            void MakeWall(string n, Vector3 pos, Vector3 size)
            {
                var go = new GameObject(n);
                go.layer = envLayer;
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                var bc = go.AddComponent<BoxCollider>();
                bc.size = size;
            }

            MakeWall("Bound_East",  new Vector3(wb.max.x + pad, y, wb.center.z), new Vector3(0.4f, h, d + 1f));
            MakeWall("Bound_West",  new Vector3(wb.min.x - pad, y, wb.center.z), new Vector3(0.4f, h, d + 1f));
            MakeWall("Bound_North", new Vector3(wb.center.x, y, wb.max.z + pad), new Vector3(w + 1f, h, 0.4f));
            MakeWall("Bound_South", new Vector3(wb.center.x, y, wb.min.z - pad), new Vector3(w + 1f, h, 0.4f));
        }

        private static Vector3 PickExtremePoint(List<Vector3> pts, bool preferMaxX)
        {
            Vector3 best = pts[0];
            foreach (var p in pts)
            {
                if (preferMaxX ? p.x > best.x : p.x < best.x) best = p;
            }
            // Pull slightly inward from extreme edge if possible
            Vector3 inward = best;
            float bestDist = 0f;
            foreach (var p in pts)
            {
                float d = Vector3.Distance(p, best);
                if (d >= 0.8f && d <= 1.8f && d > bestDist) { inward = p; bestDist = d; }
            }
            return inward;
        }

        private static Vector3 PickFarthestPoint(List<Vector3> pts, Vector3 from)
        {
            Vector3 best = pts[0];
            float maxD = -1f;
            foreach (var p in pts)
            {
                float d = (p - from).sqrMagnitude;
                if (d > maxD) { maxD = d; best = p; }
            }
            return best;
        }

        private static Vector3 PickPointAtDistance(List<Vector3> pts, Vector3 from, float minD, float maxD, Vector3? avoidPos = null)
        {
            Vector3 best = from;
            float bestScore = -1f;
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
            foreach (var p in pts)
            {
                if (Vector3.Distance(p, playerSpawn) >= minDistFromPlayer)
                    candidates.Add(p);
            }
            if (candidates.Count == 0) candidates = pts;

            // Pick well-spaced points greedily
            Vector3 first = PickFarthestPoint(candidates, playerSpawn);
            result.Add(first);
            while (result.Count < count && result.Count < candidates.Count)
            {
                Vector3 next = candidates[0];
                float bestMinD = -1f;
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
            RenderSettings.fogDensity = 0.026f;

            var dirLight = GameObject.Find("Directional Light");
            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                var dl = dirLight.GetComponent<Light>();
                ColorUtility.TryParseHtmlString("#7FA1D9", out var moonCol);
                dl.color = moonCol;
                dl.intensity = 0.38f;
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Art/Materials/Volume_NightCampus.asset");
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume");
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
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

            var walkerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Walker.prefab");
            var runnerPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Runner.prefab");
            var screamerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Screamer.prefab");
            var bossPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_ProctorBoss.prefab");
            var coinPrefab     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Coin.prefab");

            // Wire SirenSystem
            var sSo = new SerializedObject(sirenSys);
            sSo.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab;
            sSo.FindProperty("runnersPerSiren").intValue = 6;
            sSo.FindProperty("sirenDuration").floatValue = 10f;
            sSo.FindProperty("sirenImpulse").objectReferenceValue = sirenImpulse;
            var dp = sSo.FindProperty("doorSpawnPoints");
            dp.arraySize = spTransforms.Length;
            for (int i = 0; i < spTransforms.Length; i++) dp.GetArrayElementAtIndex(i).objectReferenceValue = spTransforms[i];
            sSo.ApplyModifiedPropertiesWithoutUndo();

            // Wire EconomyManager (4 UpgradeData SOs + Coin drop prefab)
            string[] upgPaths =
            {
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_01_Damage.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_02_Health.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_03_Speed.asset",
                "Assets/_Project/ScriptableObjects/Upgrades/UPG_04_FireRate.asset"
            };
            var eSo = new SerializedObject(econ);
            eSo.FindProperty("coinPickupPrefab").objectReferenceValue = coinPrefab;
            var uProp = eSo.FindProperty("upgrades");
            uProp.arraySize = upgPaths.Length;
            for (int i = 0; i < upgPaths.Length; i++)
                uProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<UpgradeData>(upgPaths[i]);
            eSo.ApplyModifiedPropertiesWithoutUndo();

            // Wire LevelManager (All 10 LevelData SOs + Enemy Prefabs + SpawnPoints)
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
            var alProp = lSo.FindProperty("allLevels");
            alProp.arraySize = lvlPaths.Length;
            for (int i = 0; i < lvlPaths.Length; i++)
                alProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<LevelData>(lvlPaths[i]);
            lSo.FindProperty("walkerPrefab").objectReferenceValue = walkerPrefab;
            lSo.FindProperty("runnerPrefab").objectReferenceValue = runnerPrefab;
            lSo.FindProperty("screamerPrefab").objectReferenceValue = screamerPrefab;
            lSo.FindProperty("bossProctorPrefab").objectReferenceValue = bossPrefab;
            var esp = lSo.FindProperty("enemySpawnPoints");
            esp.arraySize = spTransforms.Length;
            for (int i = 0; i < spTransforms.Length; i++) esp.GetArrayElementAtIndex(i).objectReferenceValue = spTransforms[i];
            lSo.ApplyModifiedPropertiesWithoutUndo();

            return systems;
        }

        private static void SetupFpsCamera(GameObject player)
        {
            var camPivot = player.transform.Find("CameraPivot");
            var mainCamGo = GameObject.Find("Main Camera");
            var mainCam = mainCamGo.GetComponent<Camera>();
            mainCam.fieldOfView = 68f;
            mainCam.nearClipPlane = 0.08f;
            ColorUtility.TryParseHtmlString("#0A0E17", out var bgCol);
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = bgCol;

            var camData = mainCamGo.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null) camData.renderPostProcessing = true;
            if (mainCamGo.GetComponent<CinemachineBrain>() == null)
                mainCamGo.AddComponent<CinemachineBrain>();

            // Bind aimCamera on Player's FirstPersonWeapon
            var fw = player.GetComponent<FirstPersonWeapon>();
            var fwSo = new SerializedObject(fw);
            fwSo.FindProperty("aimCamera").objectReferenceValue = mainCam;
            fwSo.ApplyModifiedPropertiesWithoutUndo();

            var cmGo = new GameObject("CM_FirstPersonCamera");
            cmGo.transform.SetPositionAndRotation(camPivot.position, camPivot.rotation);
            var cmCam = cmGo.AddComponent<CinemachineCamera>();
            cmCam.Lens.FieldOfView = 68f;
            cmCam.Lens.NearClipPlane = 0.08f;
            cmCam.Target.TrackingTarget = camPivot;
            cmGo.AddComponent<CinemachineHardLockToTarget>();
            cmGo.AddComponent<CinemachineRotateWithFollowTarget>();
            var listener = cmGo.AddComponent<CinemachineImpulseListener>();
            listener.Gain = 1.0f;
        }

        private static void PlaceGameplayProps(Vector3 stationPos, Vector3 quietPos, Vector3 exitPos, List<Vector3> walkable, Vector3 playerSpawn, bool placeFuses)
        {
            var propsRoot = new GameObject("GameplayProps");
            var matTeal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Player_Teal.mat");
            var matGreen = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Mat_Zombie_Green.mat");

            // 1. Upgrade Station near start
            var stPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/UpgradeStation.prefab");
            if (stPrefab != null)
            {
                var st = (GameObject)PrefabUtility.InstantiatePrefab(stPrefab, propsRoot.transform);
                st.name = "UpgradeStation";
                st.transform.position = stationPos;
            }

            // 2. Quiet Zone (2x noise decay)
            var qz = new GameObject("QuietZone_Alcove");
            qz.transform.SetParent(propsRoot.transform, false);
            qz.transform.position = quietPos;
            var qCol = qz.AddComponent<BoxCollider>();
            qCol.isTrigger = true;
            qCol.size = new Vector3(2.4f, 2.4f, 2.4f);
            qCol.center = new Vector3(0f, 1.2f, 0f);
            qz.AddComponent<QuietZone>();
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "QuietZone_FloorMarker";
            pad.transform.SetParent(qz.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            pad.transform.localScale = new Vector3(2.2f, 0.02f, 2.2f);
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.GetComponent<Renderer>().sharedMaterial = matTeal;

            // 3. Emergency Exit Zone at far end of level
            var exitGo = new GameObject("LevelExit_Zone");
            exitGo.transform.SetParent(propsRoot.transform, false);
            exitGo.transform.position = exitPos;
            var exCol = exitGo.AddComponent<BoxCollider>();
            exCol.isTrigger = true;
            exCol.size = new Vector3(2.4f, 2.6f, 2.4f);
            exCol.center = new Vector3(0f, 1.3f, 0f);
            exitGo.AddComponent<LevelExitZone>();

            var exMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            exMarker.name = "Exit_FloorBeacon";
            exMarker.transform.SetParent(exitGo.transform, false);
            exMarker.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            exMarker.transform.localScale = new Vector3(2.0f, 0.04f, 2.0f);
            Object.DestroyImmediate(exMarker.GetComponent<Collider>());
            exMarker.GetComponent<Renderer>().sharedMaterial = matGreen;

            var exLightGo = new GameObject("Exit_GreenLight");
            exLightGo.transform.SetParent(exitGo.transform, false);
            exLightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var exLight = exLightGo.AddComponent<Light>();
            exLight.type = LightType.Point;
            exLight.color = new Color(0.25f, 0.9f, 0.45f);
            exLight.intensity = 6f;
            exLight.range = 6f;

            // 4. Medkit pickup mid-level
            var medPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Health.prefab");
            if (medPrefab != null)
            {
                var med = (GameObject)PrefabUtility.InstantiatePrefab(medPrefab, propsRoot.transform);
                med.transform.position = PickPointAtDistance(walkable, playerSpawn, 4.5f, 9.0f, avoidPos: quietPos) + Vector3.up * 0.1f;
            }

            // 5. Three Fuse pickups for Computer Lab levels (Levels 7 & 8)
            if (placeFuses)
            {
                var fusePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Pickup_Fuse.prefab");
                var fusePts = PickSpreadPoints(walkable, playerSpawn, 3, minDistFromPlayer: 3.0f);
                for (int i = 0; i < fusePts.Count && fusePrefab != null; i++)
                {
                    var f = (GameObject)PrefabUtility.InstantiatePrefab(fusePrefab, propsRoot.transform);
                    f.name = $"Pickup_Fuse_{i + 1}";
                    f.transform.position = fusePts[i] + Vector3.up * 0.1f;
                }
            }
        }

        private static void BuildFullHudCanvas(GameObject player, GameObject systems)
        {
            var whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/UI_White.png");
            var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Color Hex(string h, float a = 1f) { ColorUtility.TryParseHtmlString(h, out var c); c.a = a; return c; }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("HUD_Canvas");
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<PrototypeHUD>();
            var shopCtrl = canvasGo.AddComponent<ShopUIController>();

            Image MakeImg(string n, Transform p, Color c)
            {
                var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
                var img = g.AddComponent<Image>(); img.sprite = whiteSprite; img.color = c; return img;
            }
            Text MakeTxt(string n, Transform p, string txt, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, FontStyle st = FontStyle.Bold)
            {
                var g = new GameObject(n); g.layer = LayerMask.NameToLayer("UI"); g.transform.SetParent(p, false);
                var t = g.AddComponent<Text>(); t.font = defaultFont; t.text = txt; t.fontSize = size; t.fontStyle = st;
                t.color = c; t.alignment = align; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                return t;
            }

            // Top-Left: Health + Noise Panel
            var hudCard = MakeImg("HUD_StatusPanel", canvasGo.transform, Hex("#141C2B", 0.88f));
            hudCard.rectTransform.anchorMin = hudCard.rectTransform.anchorMax = hudCard.rectTransform.pivot = new Vector2(0f, 1f);
            hudCard.rectTransform.anchoredPosition = new Vector2(32f, -32f);
            hudCard.rectTransform.sizeDelta = new Vector2(380f, 152f);

            var hpText = MakeTxt("Health_Text", hudCard.transform, "HEALTH  100 / 100", 22, Hex("#F2E9D8"));
            hpText.rectTransform.anchorMin = new Vector2(0f, 1f); hpText.rectTransform.anchorMax = new Vector2(1f, 1f); hpText.rectTransform.pivot = new Vector2(0f, 1f);
            hpText.rectTransform.anchoredPosition = new Vector2(20f, -16f); hpText.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            var hpBg = MakeImg("Health_BarBG", hudCard.transform, Hex("#24314A"));
            hpBg.rectTransform.anchorMin = new Vector2(0f, 1f); hpBg.rectTransform.anchorMax = new Vector2(1f, 1f); hpBg.rectTransform.pivot = new Vector2(0f, 1f);
            hpBg.rectTransform.anchoredPosition = new Vector2(20f, -48f); hpBg.rectTransform.sizeDelta = new Vector2(-40f, 22f);
            var hpFill = MakeImg("Health_BarFill", hpBg.transform, Hex("#2AA89B"));
            hpFill.type = Image.Type.Filled; hpFill.fillMethod = Image.FillMethod.Horizontal; hpFill.fillAmount = 1f;
            hpFill.rectTransform.anchorMin = Vector2.zero; hpFill.rectTransform.anchorMax = Vector2.one; hpFill.rectTransform.offsetMin = hpFill.rectTransform.offsetMax = Vector2.zero;

            var noiseText = MakeTxt("Noise_Text", hudCard.transform, "NOISE  0%", 22, Hex("#F2E9D8"));
            noiseText.rectTransform.anchorMin = new Vector2(0f, 1f); noiseText.rectTransform.anchorMax = new Vector2(1f, 1f); noiseText.rectTransform.pivot = new Vector2(0f, 1f);
            noiseText.rectTransform.anchoredPosition = new Vector2(20f, -84f); noiseText.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            var noiseBg = MakeImg("Noise_BarBG", hudCard.transform, Hex("#24314A"));
            noiseBg.rectTransform.anchorMin = new Vector2(0f, 1f); noiseBg.rectTransform.anchorMax = new Vector2(1f, 1f); noiseBg.rectTransform.pivot = new Vector2(0f, 1f);
            noiseBg.rectTransform.anchoredPosition = new Vector2(20f, -116f); noiseBg.rectTransform.sizeDelta = new Vector2(-40f, 22f);
            var noiseFill = MakeImg("Noise_BarFill", noiseBg.transform, Hex("#E87B35"));
            noiseFill.type = Image.Type.Filled; noiseFill.fillMethod = Image.FillMethod.Horizontal; noiseFill.fillAmount = 0f;
            noiseFill.rectTransform.anchorMin = Vector2.zero; noiseFill.rectTransform.anchorMax = Vector2.one; noiseFill.rectTransform.offsetMin = noiseFill.rectTransform.offsetMax = Vector2.zero;

            // Quiet Zone badge under status panel
            var qzTxt = MakeTxt("QuietZone_Badge", canvasGo.transform, "QUIET ZONE  —  2x NOISE DECAY", 19, Hex("#2AA89B"));
            qzTxt.rectTransform.anchorMin = qzTxt.rectTransform.anchorMax = qzTxt.rectTransform.pivot = new Vector2(0f, 1f);
            qzTxt.rectTransform.anchoredPosition = new Vector2(36f, -194f); qzTxt.rectTransform.sizeDelta = new Vector2(420f, 28f);
            qzTxt.gameObject.SetActive(false);

            // Top-Center: Level & Objective Card
            var objCard = MakeImg("HUD_ObjectivePanel", canvasGo.transform, Hex("#141C2B", 0.86f));
            objCard.rectTransform.anchorMin = objCard.rectTransform.anchorMax = objCard.rectTransform.pivot = new Vector2(0.5f, 1f);
            objCard.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            objCard.rectTransform.sizeDelta = new Vector2(620f, 74f);
            var lvlHeader = MakeTxt("Level_Header", objCard.transform, "LEVEL 1/10 — HOSTEL CORRIDOR", 21, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            lvlHeader.rectTransform.anchorMin = new Vector2(0f, 0.5f); lvlHeader.rectTransform.anchorMax = new Vector2(1f, 1f); lvlHeader.rectTransform.offsetMin = lvlHeader.rectTransform.offsetMax = Vector2.zero;
            var objDetail = MakeTxt("Objective_Detail", objCard.transform, "CLEAR ZOMBIES → REACH EXIT", 18, Hex("#F2E9D8"), TextAnchor.MiddleCenter, FontStyle.Normal);
            objDetail.rectTransform.anchorMin = new Vector2(0f, 0f); objDetail.rectTransform.anchorMax = new Vector2(1f, 0.52f); objDetail.rectTransform.offsetMin = objDetail.rectTransform.offsetMax = Vector2.zero;

            // Siren Alert Banner (below objective card)
            var banner = MakeImg("Siren_AlertBanner", canvasGo.transform, Hex("#C82828", 0.94f));
            banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = banner.rectTransform.pivot = new Vector2(0.5f, 1f);
            banner.rectTransform.anchoredPosition = new Vector2(0f, -108f);
            banner.rectTransform.sizeDelta = new Vector2(640f, 48f);
            var bTxt = MakeTxt("Banner_Text", banner.transform, "!  CAMPUS SIREN TRIGGERED  —  6 RUNNERS INCOMING  !", 20, Hex("#FFF4E6"), TextAnchor.MiddleCenter);
            bTxt.rectTransform.anchorMin = Vector2.zero; bTxt.rectTransform.anchorMax = Vector2.one; bTxt.rectTransform.offsetMin = bTxt.rectTransform.offsetMax = Vector2.zero;
            banner.gameObject.SetActive(false);

            // Top-Right: Coins & Kills Card
            var coinCard = MakeImg("HUD_CoinsPanel", canvasGo.transform, Hex("#141C2B", 0.88f));
            coinCard.rectTransform.anchorMin = coinCard.rectTransform.anchorMax = coinCard.rectTransform.pivot = new Vector2(1f, 1f);
            coinCard.rectTransform.anchoredPosition = new Vector2(-32f, -32f);
            coinCard.rectTransform.sizeDelta = new Vector2(360f, 54f);
            var coinsTxt = MakeTxt("Coins_Text", coinCard.transform, "COINS: 0   |   KILLS: 0", 22, Hex("#F5C249"), TextAnchor.MiddleCenter);
            coinsTxt.rectTransform.anchorMin = Vector2.zero; coinsTxt.rectTransform.anchorMax = Vector2.one; coinsTxt.rectTransform.offsetMin = coinsTxt.rectTransform.offsetMax = Vector2.zero;

            // Bottom-Right: Weapon & Decoy Card
            var wCard = MakeImg("HUD_WeaponPanel", canvasGo.transform, Hex("#141C2B", 0.88f));
            wCard.rectTransform.anchorMin = wCard.rectTransform.anchorMax = wCard.rectTransform.pivot = new Vector2(1f, 0f);
            wCard.rectTransform.anchoredPosition = new Vector2(-32f, 32f);
            wCard.rectTransform.sizeDelta = new Vector2(410f, 118f);
            var wName = MakeTxt("Weapon_Name", wCard.transform, "[1] CAMPUS PISTOL", 23, Hex("#F2E9D8"), TextAnchor.MiddleRight);
            wName.rectTransform.anchorMin = new Vector2(0f, 1f); wName.rectTransform.anchorMax = new Vector2(1f, 1f); wName.rectTransform.pivot = new Vector2(1f, 1f);
            wName.rectTransform.anchoredPosition = new Vector2(-20f, -14f); wName.rectTransform.sizeDelta = new Vector2(-40f, 30f);
            var wNoise = MakeTxt("Weapon_Noise", wCard.transform, "+2 NOISE / SHOT   |   10 DMG", 17, Hex("#E87B35"), TextAnchor.MiddleRight);
            wNoise.rectTransform.anchorMin = new Vector2(0f, 1f); wNoise.rectTransform.anchorMax = new Vector2(1f, 1f); wNoise.rectTransform.pivot = new Vector2(1f, 1f);
            wNoise.rectTransform.anchoredPosition = new Vector2(-20f, -48f); wNoise.rectTransform.sizeDelta = new Vector2(-40f, 28f);
            var decoyTxt = MakeTxt("Decoy_Status", wCard.transform, "[G] DECOY: READY", 17, Hex("#2AA89B"), TextAnchor.MiddleRight);
            decoyTxt.rectTransform.anchorMin = new Vector2(0f, 1f); decoyTxt.rectTransform.anchorMax = new Vector2(1f, 1f); decoyTxt.rectTransform.pivot = new Vector2(1f, 1f);
            decoyTxt.rectTransform.anchoredPosition = new Vector2(-20f, -78f); decoyTxt.rectTransform.sizeDelta = new Vector2(-40f, 28f);

            // Center Crosshair
            var chGo = new GameObject("Crosshair"); chGo.layer = LayerMask.NameToLayer("UI"); chGo.transform.SetParent(canvasGo.transform, false);
            var chRt = chGo.AddComponent<RectTransform>(); chRt.sizeDelta = new Vector2(36f, 36f);
            void Tick(string n, Vector2 pos, Vector2 sz) { var img = MakeImg(n, chGo.transform, Hex("#F2E9D8", 0.92f)); img.raycastTarget = false; img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = sz; }
            Tick("Dot", Vector2.zero, new Vector2(3f, 3f));
            Tick("Top", new Vector2(0f, 10f), new Vector2(2f, 8f));
            Tick("Bot", new Vector2(0f, -10f), new Vector2(2f, 8f));
            Tick("Lft", new Vector2(-10f, 0f), new Vector2(8f, 2f));
            Tick("Rgt", new Vector2(10f, 0f), new Vector2(8f, 2f));

            // Toast Notification & Upgrade Station Prompt
            var toastTxt = MakeTxt("Toast_Text", canvasGo.transform, "", 24, Hex("#F5C249"), TextAnchor.MiddleCenter);
            toastTxt.rectTransform.anchorMin = toastTxt.rectTransform.anchorMax = toastTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            toastTxt.rectTransform.anchoredPosition = new Vector2(0f, 155f); toastTxt.rectTransform.sizeDelta = new Vector2(900f, 40f);
            toastTxt.gameObject.SetActive(false);

            var promptTxt = MakeTxt("Station_Prompt", canvasGo.transform, "PRESS [E] TO OPEN UPGRADE SHOP", 22, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            promptTxt.rectTransform.anchorMin = promptTxt.rectTransform.anchorMax = promptTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            promptTxt.rectTransform.anchoredPosition = new Vector2(0f, 105f); promptTxt.rectTransform.sizeDelta = new Vector2(600f, 36f);
            promptTxt.gameObject.SetActive(false);

            // Controls Hint
            var hint = MakeTxt("Controls_Hint", canvasGo.transform, "WASD: Move | Shift: Sprint | LMB: Fire | 1-4: Weapons | G: Decoy | B/E: Shop | F: Flashlight", 18, Hex("#F2E9D8", 0.85f));
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(0f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(32f, 26f); hint.rectTransform.sizeDelta = new Vector2(1150f, 30f);

            // Live Upgrade Shop Panel (hidden by default; opened with [B] or [E])
            var shopOverlay = MakeImg("Shop_Panel", canvasGo.transform, Hex("#0A0F1A", 0.84f));
            shopOverlay.rectTransform.anchorMin = Vector2.zero; shopOverlay.rectTransform.anchorMax = Vector2.one; shopOverlay.rectTransform.offsetMin = shopOverlay.rectTransform.offsetMax = Vector2.zero;
            var shopCard = MakeImg("Shop_Card", shopOverlay.transform, Hex("#161F33", 0.98f));
            shopCard.rectTransform.sizeDelta = new Vector2(680f, 600f);
            var shopTitle = MakeTxt("Shop_Title", shopCard.transform, "CAMPUS UPGRADE SHOP", 34, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            shopTitle.rectTransform.anchorMin = new Vector2(0f, 1f); shopTitle.rectTransform.anchorMax = new Vector2(1f, 1f); shopTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            shopTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f); shopTitle.rectTransform.sizeDelta = new Vector2(0f, 46f);
            var shopCoins = MakeTxt("Shop_Coins", shopCard.transform, "COINS: 0   |   KILLS: 0", 21, Hex("#F5C249"), TextAnchor.MiddleCenter);
            shopCoins.rectTransform.anchorMin = new Vector2(0f, 1f); shopCoins.rectTransform.anchorMax = new Vector2(1f, 1f); shopCoins.rectTransform.pivot = new Vector2(0.5f, 1f);
            shopCoins.rectTransform.anchoredPosition = new Vector2(0f, -66f); shopCoins.rectTransform.sizeDelta = new Vector2(0f, 32f);

            var rowsGo = new GameObject("UpgradeRows"); rowsGo.layer = LayerMask.NameToLayer("UI"); rowsGo.transform.SetParent(shopCard.transform, false);
            var rowsRt = rowsGo.AddComponent<RectTransform>();
            rowsRt.anchorMin = new Vector2(0f, 0f); rowsRt.anchorMax = new Vector2(1f, 1f);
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

            // Victory Panel
            var vicPanel = MakeImg("Victory_Panel", canvasGo.transform, Hex("#0A0F1A", 0.85f));
            vicPanel.rectTransform.anchorMin = Vector2.zero; vicPanel.rectTransform.anchorMax = Vector2.one; vicPanel.rectTransform.offsetMin = vicPanel.rectTransform.offsetMax = Vector2.zero;
            var vicCard = MakeImg("Victory_Card", vicPanel.transform, Hex("#161F33", 0.98f));
            vicCard.rectTransform.sizeDelta = new Vector2(560f, 290f);
            var vicTitle = MakeTxt("Victory_Title", vicCard.transform, "LEVEL COMPLETE!", 40, Hex("#2AA89B"), TextAnchor.MiddleCenter);
            vicTitle.rectTransform.anchorMin = new Vector2(0f, 1f); vicTitle.rectTransform.anchorMax = new Vector2(1f, 1f); vicTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            vicTitle.rectTransform.anchoredPosition = new Vector2(0f, -26f); vicTitle.rectTransform.sizeDelta = new Vector2(0f, 52f);
            var vicSum = MakeTxt("Victory_Summary", vicCard.transform, "", 21, Hex("#F2E9D8"), TextAnchor.MiddleCenter, FontStyle.Normal);
            vicSum.rectTransform.anchorMin = new Vector2(0f, 0.35f); vicSum.rectTransform.anchorMax = new Vector2(1f, 0.72f); vicSum.rectTransform.offsetMin = vicSum.rectTransform.offsetMax = Vector2.zero;

            var nextImg = MakeImg("NextLevel_Button", vicCard.transform, Hex("#2AA89B"));
            nextImg.rectTransform.anchorMin = nextImg.rectTransform.anchorMax = nextImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            nextImg.rectTransform.anchoredPosition = new Vector2(-120f, 28f); nextImg.rectTransform.sizeDelta = new Vector2(210f, 52f);
            var nextBtn = nextImg.gameObject.AddComponent<Button>();
            var nLbl = MakeTxt("Next_Txt", nextImg.transform, "NEXT LEVEL", 21, Hex("#141C2B"), TextAnchor.MiddleCenter);
            nLbl.rectTransform.anchorMin = Vector2.zero; nLbl.rectTransform.anchorMax = Vector2.one; nLbl.rectTransform.offsetMin = nLbl.rectTransform.offsetMax = Vector2.zero;

            var repImg = MakeImg("Replay_Button", vicCard.transform, Hex("#E87B35"));
            repImg.rectTransform.anchorMin = repImg.rectTransform.anchorMax = repImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            repImg.rectTransform.anchoredPosition = new Vector2(120f, 28f); repImg.rectTransform.sizeDelta = new Vector2(210f, 52f);
            var repBtn = repImg.gameObject.AddComponent<Button>();
            var rLbl = MakeTxt("Rep_Txt", repImg.transform, "REPLAY", 21, Hex("#141C2B"), TextAnchor.MiddleCenter);
            rLbl.rectTransform.anchorMin = Vector2.zero; rLbl.rectTransform.anchorMax = Vector2.one; rLbl.rectTransform.offsetMin = rLbl.rectTransform.offsetMax = Vector2.zero;
            vicPanel.gameObject.SetActive(false);

            // Game Over Panel
            var goPanel = MakeImg("GameOver_Panel", canvasGo.transform, Hex("#0A0F1A", 0.84f));
            goPanel.rectTransform.anchorMin = Vector2.zero; goPanel.rectTransform.anchorMax = Vector2.one; goPanel.rectTransform.offsetMin = goPanel.rectTransform.offsetMax = Vector2.zero;
            var goCard = MakeImg("GameOver_Card", goPanel.transform, Hex("#161F33", 0.96f));
            goCard.rectTransform.sizeDelta = new Vector2(480f, 240f);
            var goTitle = MakeTxt("GameOver_Title", goCard.transform, "YOU DIED", 46, Hex("#D93B3B"), TextAnchor.MiddleCenter);
            goTitle.rectTransform.anchorMin = new Vector2(0f, 1f); goTitle.rectTransform.anchorMax = new Vector2(1f, 1f); goTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            goTitle.rectTransform.anchoredPosition = new Vector2(0f, -34f); goTitle.rectTransform.sizeDelta = new Vector2(0f, 60f);
            var btnImg = MakeImg("Restart_Button", goCard.transform, Hex("#2AA89B"));
            btnImg.rectTransform.anchorMin = btnImg.rectTransform.anchorMax = btnImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            btnImg.rectTransform.anchoredPosition = new Vector2(0f, 28f); btnImg.rectTransform.sizeDelta = new Vector2(260f, 54f);
            var restartBtn = btnImg.gameObject.AddComponent<Button>();
            var btnLbl = MakeTxt("Restart_Text", btnImg.transform, "RESTART  (R)", 24, Hex("#141C2B"), TextAnchor.MiddleCenter);
            btnLbl.rectTransform.anchorMin = Vector2.zero; btnLbl.rectTransform.anchorMax = Vector2.one; btnLbl.rectTransform.offsetMin = btnLbl.rectTransform.offsetMax = Vector2.zero;
            goPanel.gameObject.SetActive(false);

            // Wire PrototypeHUD
            var hSo = new SerializedObject(hud);
            hSo.FindProperty("playerHealth").objectReferenceValue = player.GetComponent<Health>();
            hSo.FindProperty("noiseSystem").objectReferenceValue = systems.GetComponent<NoiseSystem>();
            hSo.FindProperty("sirenSystem").objectReferenceValue = systems.GetComponent<SirenSystem>();
            hSo.FindProperty("fpsWeapon").objectReferenceValue = player.GetComponent<FirstPersonWeapon>();
            hSo.FindProperty("crosshairRect").objectReferenceValue = chRt;
            hSo.FindProperty("healthFillImage").objectReferenceValue = hpFill;
            hSo.FindProperty("healthValueText").objectReferenceValue = hpText;
            hSo.FindProperty("noiseFillImage").objectReferenceValue = noiseFill;
            hSo.FindProperty("noiseValueText").objectReferenceValue = noiseText;
            hSo.FindProperty("weaponNameText").objectReferenceValue = wName;
            hSo.FindProperty("weaponNoiseText").objectReferenceValue = wNoise;
            hSo.FindProperty("decoyStatusText").objectReferenceValue = decoyTxt;
            hSo.FindProperty("sirenAlertBanner").objectReferenceValue = banner.gameObject;
            hSo.FindProperty("quietZoneText").objectReferenceValue = qzTxt;
            hSo.FindProperty("coinsKillsText").objectReferenceValue = coinsTxt;
            hSo.FindProperty("levelHeaderText").objectReferenceValue = lvlHeader;
            hSo.FindProperty("objectiveDetailText").objectReferenceValue = objDetail;
            hSo.FindProperty("toastText").objectReferenceValue = toastTxt;
            hSo.FindProperty("stationPromptText").objectReferenceValue = promptTxt;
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
