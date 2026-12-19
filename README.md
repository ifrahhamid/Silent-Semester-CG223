# SILENT SEMESTER

> **3D First-Person Zombie Survival Horror — CG223 Semester Project (Air University, Islamabad)**  
> Built in **Unity 6000.3.24f1 (URP 17.3)** for Windows PC.

---

## 1. Game Identity & Core Twist

**Silent Semester** is a 3D first-person horde-survival game set inside an abandoned university campus during a midnight zombie outbreak. Every level takes place inside a distinct campus building or wing with real connected rooms, flickering fluorescent lighting, and nighttime campus vistas outside every window.

### Core Gameplay Loop
1. **Explore & Survive:** Wake up inside a safe campus entry room (e.g., Hostel Dorm 101) armed with your silent **Cricket Bat `[1]`** and semi-auto **Campus Pistol `[2]`**, press `[E]` to open the door, and survive roaming infected across 10 unique campus wings.
2. **Manage the Noise & Siren System (Core Twist):**
   - Noise scales from **0 to 100**:
     - **Cricket Bat `[1]`:** `0` noise (silent melee starter, `1.45m` close reach)
     - **Campus Pistol `[2]`:** `+2` noise/shot (default semi-auto sidearm)
     - **Micro SMG `[3]`:** `+3` noise/shot (unlockable in Upgrade Shop for `60 Coins`)
     - **Assault Rifle `[4]`:** `+5` noise/shot (unlockable in Upgrade Shop for `120 Coins`)
   - Noise decays at **6/sec** while silent, and **12/sec (2×)** inside teal **Quiet Zones**.
   - Reaching **100 Noise** triggers the **Campus Siren**: pulsing red emergency lighting & alarm audio activate, **6 armored Red-Shorts Runners** emerge from nearby campus rooms, and noise resets to **50**.
   - **Green-Head Screamers** (`75 HP`, `45%` body armor) actively stalk while emitting **+4 noise/sec** and unleash a telegraphed **Toxic Spore Burst** AoE (`24` dmg + `+12` noise) at close range.
   - Throw an **Alarm-Clock Decoy (`[G]`)** using `Rigidbody` physics to lure nearby zombies away from your position.
3. **Economy & Upgrade Shop (`[B]` or `[E]` at Upgrade Station):** Collect dropped coins and purchase **4 ScriptableObject upgrades** (Damage, Max Health, Move Speed, Fire Rate) plus the **Micro SMG** and **Assault Rifle**, persisted via `PlayerPrefs`.
4. **Discover Hidden Exits & Defeat The Proctor:** Clear each level's waves or collect 3 Fuses (`Levels 7 & 8`) and follow environmental horror clues (dried blood smears, flickering approach lights, locked decoy doors) to locate each level's unique hidden Emergency Exit — culminating in a 3-phase boss fight against **The Proctor (450 HP)** in the Grand Auditorium (`Level 10`).

---

## 2. Controls

| Input | Action |
| :--- | :--- |
| **W A S D / Arrow Keys** | Move |
| **Left Shift** | Sprint (uses Stamina bar) |
| **C (toggle) / Left Ctrl (hold)** | Crouch (stealth movement & low headroom check) |
| **Mouse** | First-person look |
| **Left Click (LMB)** | Swing Cricket Bat / Shoot firearm (Semi-auto Pistol, Full-auto SMG/Rifle) |
| **R** | Reload current firearm (finite magazines & reserve ammo) |
| **I** | Inspect equipped weapon |
| **1 – 4 / Mouse Scroll** | Switch unlocked weapons (`1 Bat`, `2 Pistol`, `3 SMG`, `4 Rifle`) |
| **E** | Open Dorm Spawn Door / Open Upgrade Station Shop |
| **B** | Open Upgrade Shop anywhere |
| **G** | Throw Alarm-Clock Decoy (`Rigidbody`) |
| **F** | Toggle Flashlight |
| **ESC** | Pause Menu & 4-Tab Settings (`Gameplay`, `Controls`, `Audio`, `Visuals`) |
| **TAB** | Toggle Quick Controls Overlay |

---

## 3. All 10 Unique Playable Levels

Every level has its own dedicated Unity scene, distinct 3D architecture, NavMesh, lighting palette, waves, and rewards (`Assets/_Project/ScriptableObjects/Levels/LVL_01..10`):

| # | Scene Name | Title | Layout & Objective |
| :-: | :--- | :--- | :--- |
| 01 | `Level_01_HostelCorridor` | Hostel Corridor | Spawn inside Dorm 101 (`[E]` door) + 5 connected dorm rooms; Bat → Pistol only; 5 roaming walkers (staggered) |
| 02 | `Level_02_HostelLockdown` | Hostel East Wing | Expanded 20m × 8m East Wing & Lounge + 3 connected dorms; first 3 weapons max; 7 staggered zombies |
| 03 | `Level_03_Cafeteria` | University Cafeteria | Spawn inside Staff Entry Room (`[E]` double doors) leading into dining hall; 8 staggered zombies |
| 04 | `Level_04_CafeteriaRush` | Kitchen & Supply Storage | 20m × 8m twin-zone Ceramic Kitchen + Concrete Storage Pantry linked by a swinging door; 9 zombies |
| 05 | `Level_05_Library` | Silent Library | Carpeted main university library with oak bookshelves & first Screamer encounters; 9 zombies |
| 06 | `Level_06_LibraryArchive` | Library Archive | 16m × 12m bookshelf labyrinth + connected Private Reading Vault; 10 zombies |
| 07 | `Level_07_ComputerLab` | Computer Lab Fuses | Computer workstation lab; collect **3 Fuses** while fighting 8 zombies |
| 08 | `Level_08_ServerWing` | Server Wing Blackout | Twin-chamber Monitoring Room + cyan-lit Server Vault; collect **3 Fuses** across both rooms; 10 zombies |
| 09 | `Level_09_AuditoriumHall` | Auditorium Vanguard | 16m × 8m Grand Ceramic Foyer opening through double doors into StageWood Backstage Wing; 12 zombies |
| 10 | `Level_10_ProctorBoss` | Auditorium: The Proctor | 12m × 12m Grand Auditorium Boss Arena — multi-phase showdown vs **The Proctor (450 HP)** + 6 minions |

---

## 4. Course Topics & Technical Architecture

| CG223 Topic | Implementation in Silent Semester |
| :--- | :--- |
| **Physics / Collisions & Triggers** | `AlarmClockDecoy` (`Rigidbody` ballistic throw & bounce), `PickupItem` (`OnTriggerEnter` for Coins/Medkits/Fuses/Ammo Crates), `ZombieHitbox` (headshot collider on `mixamorig:Head`), `QuietZone`, `LevelExitZone`, `UpgradeStationTrigger` |
| **Responsive FPS Controller** | [FirstPersonController.cs](Assets/_Project/Scripts/Player/FirstPersonController.cs) (`CharacterController`, sprint stamina, smooth Crouch with ceiling SphereCast clearance, headbob, surface-aware footsteps, 0.45s hurt i-frames, Mouse Sensitivity/FOV hooks, fall-recovery safety) |
| **First-Person Arms & Combat** | [FirstPersonWeapon.cs](Assets/_Project/Scripts/Combat/FirstPersonWeapon.cs) (`SK_FP_Arms` + `AC_FP_Weapons` / `AOC_*` overrides for Idle/Run/Shoot/Reload/Inspect/Death, weapon sway/bob, finite magazines & `[R]` reload, 2× headshot multiplier, crosshair hitmarker, knockback & stagger, blood/muzzle flash/tracer VFX) |
| **Cinemachine 3 Follow & Shake** | `CinemachineCamera` + `CinemachineHardLockToTarget` + `CinemachineRotateWithFollowTarget` + `CinemachineImpulseListener` driven by weapon recoil, player hurt punch, Boss slam, & Siren blasts |
| **FSM + NavMesh Enemy AI** | Modular `IEnemyState` FSM ([EnemyStateMachine.cs](Assets/_Project/Scripts/Enemies/FSM/EnemyStateMachine.cs), [EnemyStates.cs](Assets/_Project/Scripts/Enemies/FSM/EnemyStates.cs)): `Idle`, `Patrol` (free NavMesh roaming), `Investigate` (Decoy/Gunshot), `Chase` (Proctor speed = `base * (1 + noise/100) * phase`), `Attack`, `Scream` (`+4 noise/s`), `BossChargeState` (Phase 2+ telegraph + rush + wall-stun window), `BossSlamState` (Phase 3 shockwave AoE + noise burst), `Dead` |
| **Animator (3+ States)** | Rigged Humanoid `AnimatorController`s for all 4 zombies (`Idle`, `Walk`/`Run`, `Attack`/`Scream`, `Hit`, `Death`) and player arms |
| **ScriptableObjects** | `WeaponData` (`WPN_01..04`), `EnemyData` (`ENEMY_01..04`), `UpgradeData` (`UPG_01..04`), `LevelData` (`LVL_01..10`) |
| **Object Pooling** | [PoolManager.cs](Assets/_Project/Scripts/Systems/Pooling/PoolManager.cs) + `IPoolable` prewarming and recycling enemies, projectiles, hit sparks, decoys, and coins |
| **UI & PlayerPrefs** | Signpost Main Menu, 4-Tab Horror Settings, Tactical FPS HUD (compass, segmented HP/Noise EQ, 4-slot weapon card), Live Upgrade Shop, Pause, Victory/Defeat, Credits, persistent [SaveManager.cs](Assets/_Project/Scripts/Systems/Persistence/SaveManager.cs) |
| **Online Feature + Offline Fallback** | [OnlineLeaderboardService.cs](Assets/_Project/Scripts/Systems/Online/OnlineLeaderboardService.cs) using `UnityWebRequest` (Firebase Realtime DB / REST JSON) with seamless `PlayerPrefs` offline leaderboard fallback & status banner |
| **Profiler Optimization** | Documented before-and-after Unity Profiler pass (see Section 5 below) |

---

## 5. Unity Profiler Optimization Pass (Before vs After)

Captured live in Play Mode on the heaviest scene (**Level 10 — Grand Auditorium Boss Arena** with Boss Proctor + active wave + full interior/exterior geometry) using `Unity.Profiling.ProfilerRecorder` (RTX 5060 / Ryzen 5 7600, 1920×1080 URP):

### Issues Identified
1. **Punctual Shadow Atlas Overflow:** All 20+ environment ceiling/streetlamp punctual lights had soft shadows enabled, triggering URP's `2048×2048 shadow atlas` overflow warning (`64 shadow maps`, resolution cut by 4×) and tripling geometry draw calls.
2. **Unbatched Static Architecture:** Modular walls, floors, ceilings, and exterior vista geometry were rendered individually without static batching.
3. **Per-Frame Managed Allocations:** `InteractiveDoor` and `LevelManager` called `FindObjectsByType<EnemyController>()` repeatedly during gameplay.

### Optimizations Applied
1. Disabled shadow casting on environment ceiling/exterior lights (`LightShadows.None`), keeping soft shadows exclusively on the Player Flashlight and Directional Moon (`1` punctual shadow map).
2. Marked all non-animated modular architecture and exterior vista meshes `StaticEditorFlags.BatchingStatic | OccluderStatic | OccludeeStatic` in [SilentSemesterLevelBuilder.cs](Assets/_Project/Scripts/Editor/SilentSemesterLevelBuilder.cs).
3. Added a zero-allocation static `EnemyController.ActiveEnemies` registry in [EnemyController.cs](Assets/_Project/Scripts/Enemies/EnemyController.cs) replacing all runtime `FindObjectsByType<EnemyController>()` scans in [InteractiveDoor.cs](Assets/_Project/Scripts/Environment/InteractiveDoor.cs) and [LevelManager.cs](Assets/_Project/Scripts/Core/LevelManager.cs).

### Measured Before vs After Results (Level 10 Boss Arena)

| Unity Profiler Metric | Before Optimization | After Optimization | Improvement |
| :--- | :---: | :---: | :---: |
| **Draw Calls / Frame** | `2,669` | **`881`** | **−67.0%** |
| **SetPass Calls / Frame** | `109` | **`49`** | **−55.0%** |
| **Rendered Triangles** | `1,931,310` | **`591,554`** | **−69.4%** |
| **Main Thread Frame Time** | `3.01 ms` | **`1.87 ms`** | **−37.9% faster** |
| **URP Shadow Atlas Warnings** | `1 (64 maps overflow)` | **`0 warnings`** | **Eliminated** |
| **Enemy Registry Scan GC** | Array alloc per scan | **`0 B / frame`** | **Zero-GC** |

---

## 6. Running & Building

- **Standalone Windows PC Build:** Run `Builds/SilentSemester_Win64/SilentSemester.exe` (includes `MainMenu` + all 10 unique campus levels).
- **Unity Editor:** Open `D:\unityprojects\SemesterprojectGP` in **Unity 6000.3.24f1**, open `Assets/_Project/Scenes/MainMenu.unity`, and press **Play**.
- **Editor Utilities:**
  - `Tools → Silent Semester → Build All 10 Unique Campus Levels` — Rebuilds all 10 unique campus scenes, NavMesh, static batching, and Build Settings.
  - `Tools → Silent Semester → Reset Saved Progress (Fresh Bat-Only Run)` — Clears `PlayerPrefs` for a fresh Level 1 demonstration.
- **Configuring a Live Online Leaderboard (Optional):**
  - By default, `OnlineLeaderboardService.cs` runs cleanly in **Offline Fallback (`PlayerPrefs`)** mode with zero hardcoded credentials.
  - To enable live cloud scores, create a free Firebase Realtime Database, set `leaderboardEndpointUrl` on `OnlineLeaderboardService` to `https://<your-project-id>-default-rtdb.firebaseio.com/leaderboard.json`, and configure database read/write rules. Both Firebase keyed-object JSON and `{"entries":[...]}` REST JSON payloads are supported automatically.

---

## 7. Credits

- **Developer / Designer:** Air University CG223 Student (Individual Semester Project)
- **Engine & Packages:** Unity 6000.3.24f1, URP 17.3, Cinemachine 3.1.8, AI Navigation 2.0.14, Input System 1.20.0, uGUI
- **AI Assistance Disclosure:** See [AI_USE_LOG.md](AI_USE_LOG.md) for a complete, transparent log of AI tools used during development.
