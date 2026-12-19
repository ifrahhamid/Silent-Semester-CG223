# SILENT SEMESTER — TECHNICAL REPORT

> **CG223: Game Programming · Fall 2026 · BSCGD-V · Air University, Islamabad**  
> **Student Roll No. / Section:** 243374 / Section A (Individual) · **Instructor:** Muhammad Saqib Raza  
> **Engine & Build:** Unity 6000.3.24f1 (URP 17.3) · Standalone Build: `Builds/SilentSemester_Win64/SilentSemester.exe`

---PAGEBREAK---

# 1. Systems Architecture & Script Responsibilities

**Silent Semester** uses an event-driven C# architecture combining ScriptableObjects, generic Object Pooling, a decoupled interface-based Enemy Finite State Machine, and centralized persistence so gameplay systems communicate cleanly without tight coupling or per-frame scene searches.

```
                         +----------------------------------------+
                         |       SaveManager (PlayerPrefs)        |
                         | Coins, Upgrades, Unlocks, Stars, Audio |
                         +-------------------+--------------------+
                                             |
+----------------------+   events   +--------v----------+   events   +--------------------+
| FirstPersonController+----------->|  EconomyManager   |<---------->|  ShopUIController  |
| + FirstPersonWeapon  |            | Coins/Kills/Upg   |            | (4 Upg + 2 Guns)   |
+----------+-----------+            +--------+----------+            +--------------------+
           | Shot Noise / Decoy              |
           v                                 v
+----------------------+  100 Noise +-------------------+   Spawn    +--------------------+
|     NoiseSystem      +----------->|    SirenSystem    +----------->| ZombieRoomSpawner  |
|  + QuietZone (2x)    |            | (6 Pooled Runners)|            | (4 RoomSpawnPoints)|
+----------------------+            +-------------------+            +---------+----------+
                                                                               | PoolManager
+----------------------+  Waves/Exit+-------------------+  ActiveEnemies       v
|    PrototypeHUD      |<---------->|   LevelManager    |<-----------+--------------------+
| Compass/Boss/Vignette|            | (10 LevelData SO) |            |  EnemyController   |
+----------+-----------+            +--------+----------+            | + EnemyStateMachine|
           | Score Submit                    |                       +--------------------+
           v                                 v
+----------------------+            +-------------------+
| OnlineLeaderboard    |            | CampusAtmosphere  |
| UnityWebRequest +    |            | Flicker, 3D Bangs |
| Offline Fallback     |            | Siren Red Lights  |
+----------------------+            +-------------------+
```

## 1.1 Core Script Inventory (`Assets/_Project/Scripts/`)

| Module | Scripts | Responsibility |
| :--- | :--- | :--- |
| **Player** | `FirstPersonController.cs`, `PlayerHealth.cs` | WASD, sprint stamina, crouch with overhead SphereCast check, Cinemachine pitch/yaw, surface-aware footsteps, 0.45s hurt i-frames, directional damage events. |
| **Combat** | `FirstPersonWeapon.cs`, `WeaponData.cs`, `AlarmClockDecoy.cs`, `HitSparkVFX.cs` | `SK_FP_Arms` animator overrides, semi/full-auto hitscan & melee bat arc, finite magazines & reload, headshot detection via `ZombieHitbox`, blood/muzzle/tracer VFX, `Rigidbody` decoy. |
| **Enemy AI** | `EnemyController.cs`, `EnemyData.cs`, `EnemyStateMachine.cs`, `EnemyStates.cs` | 11-state NavMesh FSM, static zero-GC `ActiveEnemies` list, body bullet armor + headshot bypass, Red-Shorts lunge, Green-Head `ScreamerToxicBurstState`, 3-phase Proctor Charge & Slam. |
| **Spawning & Pooling** | `LevelManager.cs`, `ZombieRoomSpawner.cs`, `RoomSpawnPoint.cs`, `PoolManager.cs` | 10-level wave controller (max 8 active cap), LOS/occupancy-safe room spawning, multi-room Siren surge, and generic `IPoolable` pool. |
| **Noise & Atmosphere** | `NoiseSystem.cs`, `SirenSystem.cs`, `QuietZone.cs`, `CampusAtmosphereController.cs`, `ProceduralSfx.cs` | 0–100 noise tracking, 2× Quiet Zone decay, 6-Runner Siren outbreak, room flickers, siren red pulses, and 100% original procedural SFX & 3D horror ambiance. |
| **Economy, UI & Online** | `EconomyManager.cs`, `SaveManager.cs`, `PrototypeHUD.cs`, `ShopUIController.cs`, `OnlineLeaderboardService.cs` | Coins/kills/upgrades, Shop unlocks, HUD overlays, 4-tab Settings, Pause/Credits, and REST/Firebase leaderboard with offline fallback. |

---PAGEBREAK---

# 2. Economy & Combat Balance Tables

## 2.1 Campaign Economy Progression (Levels 1–10)

| Lvl | Wing Name | Objective | Wave / Boss | Clear Bonus | Est. Kill Coins | Cumulative Coins |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 01 | Hostel Corridor | Clear → Hidden Exit | 5 Walkers | +20 | ~15 | ~35 (1st Upgrade) |
| 02 | Hostel Lockdown | Clear → Hidden Exit | 8 (Walkers/Runners) | +25 | ~39 | ~99 (Afford Micro SMG) |
| 03 | University Cafeteria | Clear → Hidden Exit | 10 (Walkers/Runners) | +30 | ~50 | ~179 (2–3 Upgrades) |
| 04 | Cafeteria Rush Hour | Clear → Hidden Exit | 12 (Walkers/Runners) | +35 | ~60 | ~274 (Afford Assault Rifle) |
| 05 | Silent Library | Clear → Hidden Exit | 13 (+ Screamers) | +40 | ~75 | ~389 |
| 06 | Library Archive Maze | Clear → Hidden Exit | 15 (+ Screamers) | +45 | ~90 | ~524 |
| 07 | Computer Lab Fuses | 3 Fuses → Hidden Exit | 14 Zombies | +50 | ~85 | ~659 |
| 08 | Server Wing Blackout | 3 Fuses → Hidden Exit | 16 Zombies | +55 | ~100 | ~814 |
| 09 | Auditorium Hall | Clear → Hidden Exit | 18 Zombies | +60 | ~115 | ~989 |
| 10 | Auditorium: The Proctor | Boss → Hidden Exit | 450 HP Boss + 6 | +100 | ~140 | ~1,229 (Maxed Build) |

## 2.2 Special Infected Effective Damage Table (10 Raw Pistol Damage)

| Enemy | Max HP | Body Resistance | Body Hit | Headshot Mult (Bypasses Armor) | Headshot Hit | Shots to Kill (Body / Head) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Walker** | 25 | 0% | `10.0` | `2.0×` | `20.0` | 3 body / 2 head |
| **Runner (Red Shorts)** | 55 | **30%** | `7.0` | **2.6×** | `26.0` | 8 body / 3 head |
| **Screamer (Green Head)** | 75 | **45%** | `5.5` | **2.4×** | `24.0` | 14 body / 4 head |
| **The Proctor (Boss)** | 450 | 0% | `10.0` | `1.8×` | `18.0` | Upgraded Rifle + Headshots |

# 3. Online Feature Architecture (`OnlineLeaderboardService.cs`)

- **Chosen Option (Section 5.3):** REST / Firebase Realtime Database Leaderboard via `UnityWebRequest` with graceful `PlayerPrefs` offline fallback.
- **Online Flow:** When `leaderboardEndpointUrl` is set to a Firebase Realtime DB URL (`https://<project>-default-rtdb.firebaseio.com/leaderboard.json`) or JSON REST endpoint, `SubmitScore()` posts JSON (`playerName`, `score`, `highestLevel`, `totalKills`) and `FetchLeaderboard()` parses both Firebase keyed-object JSON and `{"entries":[...]}` payloads to render the Top 10 rankings.
- **Offline Fallback & Error Handling:** If offline, timed out (`5s`), or unconfigured, the game continues smoothly without errors, stores and sorts the Top 10 locally in `PlayerPrefs`, and shows a friendly banner: *"Offline Mode — Showing Local High Scores (Online service unavailable)"*. No hardcoded credentials or open test-mode secrets are committed.

---PAGEBREAK---

# 4. Unity Profiler Optimization Pass (Before vs After)

Measured live in Play Mode on the heaviest scene — **Level 10: Grand Auditorium Boss Arena** (`1920×1080` URP) using `Unity.Profiling.ProfilerRecorder`.

## 4.1 Bottlenecks Found & Fixed

- **URP Shadow Atlas Overflow:** 20+ environment ceiling and exterior punctual lights had soft shadows enabled, creating `64` shadow maps and overflowing URP's `2048×2048` shadow atlas. Fixed by disabling shadows on decorative lights and capping real-time shadow casters to `≤4` per level (Moon + Flashlight + 2 hero overhead spots).
- **Unbatched Modular Architecture:** Modular walls, floors, ceilings, and exterior vista props were rendered individually. Fixed by marking non-animated environment geometry `StaticEditorFlags.BatchingStatic | OccluderStatic | OccludeeStatic` in `SilentSemesterLevelBuilder.cs`.
- **Per-Frame Managed Allocations:** Replaced repeated `FindObjectsByType<EnemyController>()` scans in `InteractiveDoor` and `LevelManager` with a zero-allocation static `EnemyController.ActiveEnemies` registry.

## 4.2 Before vs After Metrics (Level 10 Boss Arena)

| Unity Profiler Metric | Before Optimization | After Optimization | Improvement |
| :--- | :--- | :--- | :--- |
| **Draw Calls / Frame** | `2,669` | **`881`** | **-67.0%** |
| **SetPass Calls / Frame** | `109` | **`49`** | **-55.0%** |
| **Rendered Triangles** | `1,931,310` | **`591,554`** | **-69.4%** |
| **Main Thread Frame Time** | `3.01 ms` | **`1.87 ms`** | **-37.9% faster** |
| **URP Shadow Atlas Warnings** | `1 (64-map overflow)` | **`0 warnings`** | **100% eliminated** |
| **Enemy Registry Scan GC** | Managed array per scan | **`0 B / frame`** | **Zero-GC** |

> **Object Pooling:** `PoolManager.cs` prewarms and recycles all zombies, projectiles, coins, ammo crates, blood sparks, muzzle flashes, Boss shockwaves, and Screamer Toxic Spore Bursts — preventing GC spikes during 6-Runner Siren surges.

# 5. Bug Log & Verified Fixes

| # | Bug Observed | Root Cause | Verified Fix |
| :--- | :--- | :--- | :--- |
| 01 | MainMenu → Level 1 spawned 0 zombies. | `AudioManager` (`DontDestroyOnLoad`) sat on `Systems`, destroying the new scene's `Systems`. | Separated persistent singletons onto standalone GameObjects. |
| 02 | Zombies walked backwards & guns faced backwards. | Blender FBX `-Z` vs Unity `+Z` forward axis (`180°`). | Added `180°` Y fix on zombie `Model` child & weapon mounts. |
| 03 | Pistol fired full-auto despite Semi-Auto label. | Weapon checked `isPressed` for semi-auto weapons. | Separated `wasPressedThisFrame` (semi-auto) from `isPressed` (auto). |
| 04 | Siren Runners inflated level kill counter past target. | Siren Runners incremented main objective kills on death. | Added `IsSirenSpawned` flag excluding Siren Runners from wave count. |
| 05 | Zombies jammed in doorways and stacked together. | All agents targeted exact player center with no active cap. | Added ring-flanking offsets, max-8 active cap & wider `NavMeshLink`s. |
| 06 | Level 1 medkits floated & had duplicate triggers. | Decorative medkits kept bobbers and `UCX_` child colliders. | Grounded via downward raycast & skipped `UCX_` child sub-objects. |
| 07 | Furniture and floating monitor/alarm blocked Dorm 105 exit. | Cleanup only checked large furniture prefixes, leaving tabletop items floating. | Two-pass `ClearPropsBlockingAllDoorwaysAndExits` clearing all non-structural `PF_SM_` props within `2.25m` + items atop removed desks (`0` props near exits across all 10 levels). |
| 08 | Settings SFX slider didn't affect zombie/door/gun audio. | One-shot clips played at fixed volume ignoring `SaveManager.SfxVolume`. | Routed all gameplay AudioSources through `SaveManager.SfxVolume`. |
| 09 | Cricket Bat hit zombies from too far away. | Melee SphereCast range (`2.4m`) felt unrealistic. | Tightened Cricket Bat reach to `1.45m + 0.30m` radius. |
| 10 | Outer doors opened into void causing player falls. | Perimeter doors without rooms behind were passable. | Locked outer doors (`LockedExteriorDoor`) + exact per-tile perimeter colliders. |

---PAGEBREAK---

# 6. Playtest Rounds & Changes Made

## Playtest Round 1 (Core Mechanics & Levels 1–5)
- **Zombies rushing on spawn & Level 3 overwhelming:** Added dedicated `[E]` safe starting rooms on all 10 levels (disabled `NavMeshLink` until opened), enforced max-8 active cap, and tuned Level 3–10 staggered wave budgets.
- **Bat reach & weapon progression:** Reduced Bat range to `1.45m`, made Campus Pistol default alongside Bat, and locked Micro SMG (`60 Coins`) & Assault Rifle (`120 Coins`) strictly to Upgrade Shop purchases.
- **Random-feeling spawns:** Built `RoomSpawnPoint` + `ZombieRoomSpawner` so zombies physically emerge from out-of-sight rooms through real doorways.

## Playtest Round 2 (Final Polish & All 10 Levels)
- **Obvious exits:** Moved all 10 exits into distinct hidden rooms/alcoves (`HiddenLOS = True`), hid compass distance spoilers, and added blood trails, flickering approach bulbs, and locked decoy doors.
- **Special infected difficulty:** Upgraded Red-Shorts Runner (`55 HP / 22 dmg / 30% armor / lunge`) and Green-Head Screamer (`75 HP / 45% armor / mobile stalking / telegraphed Toxic Spore Burst AoE`).
- **Visual & horror polish:** Fixed floating Dorm 105 exit props, tuned full-res URP SSAO, ACES filmic grading, 2 overhead shadow spots per level, under-door light leaks, ajar dorm doors, floating dust motes, and 3D horror ambiance audio.

# 7. Honest AI-Use Log (CG223 Academic Integrity Table)

| Date | Tool | What I Asked | What I Kept | What I Changed / Directed |
| :--- | :--- | :--- | :--- | :--- |
| Week 11 | Antigravity (MCP) | Audit Unity 6 environment, set up project folders, `.gitignore`, and initial playable corridor prototype. | Clean `Assets/_Project/` structure, URP/Cinemachine/NavMesh config, starter scripts. | Pivoted game from third-person to First-Person FPS after testing feel. |
| Week 12 | Claude + Blender | Create modular campus rooms/furniture, rigged zombies (`Walker`, `Runner`, `Screamer`, `Proctor`), FPS arms & firearms. | Modular FBX campus assets, 4 zombie rigs, FPS arms, weapon models & animations. | Fixed 180° Blender-to-Unity offsets, cleared blocking props, tuned PBR smoothness & glowing Screamer emission. |
| Week 12–13 | Antigravity (MCP) | Implement Noise/Siren system, Quiet Zone, Alarm-Clock Decoy, FSM AI, Object Pooling, and Shop/Save persistence. | Event-driven managers, `PoolManager`, `EnemyStateMachine`, `SaveManager`. | Made Bat + Pistol default and SMG/Rifle Shop-only; shortened Bat swing reach; tuned ammo scarcity. |
| Week 14 | Antigravity (MCP) | Expand into 10 unique campus scenes, room-based spawning, finite magazines/reloading, Boss Proctor phases, and online leaderboard. | 10 distinct scenes, `ZombieRoomSpawner`, reload loop, Boss Charge/Slam, REST leaderboard with offline fallback. | Required `[E]` safe starting rooms on every level, enlarged Library & Level 2, balanced zombie wave pacing. |
| Week 15 | Antigravity (MCP) | Run Profiler pass, upgrade Red-Shorts & Green-Head zombies, hide all 10 exits, apply Black Ops URP lighting & horror details, build EXE & docs. | Static batching (`-67%` draw calls), special infected armor & Toxic Burst, 10 hidden exits, SSAO/moonlight/dust/leaks, `SilentSemester.exe`. | Caught floating monitor in Dorm 105 during playtest and requested fix; inspected all renders and builds. |

> **Ownership Statement:** Every gameplay rule, weapon progression adjustment, difficulty balance, exit placement, and visual direction decision was directed and playtested by the student. Every C# script is commented and understood for full defense in the Week 15 viva.
