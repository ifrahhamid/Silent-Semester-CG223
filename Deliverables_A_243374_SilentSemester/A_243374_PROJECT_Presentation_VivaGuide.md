# SILENT SEMESTER — WEEK 15 PRESENTATION & VIVA GUIDE

> **CG223: Game Programming · Section 8 Presentation Plan (10 Minutes) & Code Defense**  
> **Student Roll No. / Section:** 243374 / Section A · **Live Demo Build:** `Builds/SilentSemester_Win64/SilentSemester.exe`

# 1. Exact 10-Minute Presentation Script

| Time | Segment | Exactly What to Say & Demonstrate |
| :--- | :--- | :--- |
| **0:00 – 2:00** | **Pitch & Trailer** | Introduce **Silent Semester** (inspired by *Walkers Attack*, evolved into a 3D first-person campus survival-horror FPS). Explain the **Noise & Campus Siren** twist (`0–100` noise → `6` armored Runners from real doors). Play your 30–60s real-gameplay trailer. |
| **2:00 – 6:00** | **Live Demo of BUILD (`SilentSemester.exe`)** | Launch **SilentSemester.exe** (never the Editor!). Show **Main Menu**, **Leaderboard** (offline fallback banner), and **Credits**. Play **Level 1 (Hostel Corridor)**: open Dorm 101 with `[E]`, fight with Cricket Bat (`1`) & Campus Pistol (`2` + `[R]` reload + headshots), toss Alarm-Clock Decoy (`G`), toggle Flashlight (`F`), step in Quiet Zone, buy an upgrade in Shop (`B` or `E`), and follow blood clues past the locked decoy end-door into Dorm 105 SW to clear the level. (Optionally open Level 7 or 10 via Level Select to show Green-Head Screamer Toxic Burst or Boss Proctor.) |
| **6:00 – 8:00** | **Technical Deep Dive** | Explain your hardest system (**Room-Based Spawning + 11-State NavMesh FSM** in `ZombieRoomSpawner.cs` + `EnemyStateMachine.cs`) and one real problem solved (**Unity Profiler pass**: fixed 64-map URP shadow-atlas overflow + static batching + zero-GC `ActiveEnemies` → **-67% Draw Calls** & **-37.9% Frame Time**). |
| **8:00 – 10:00** | **Viva Q&A** | Defend any script using the Code Defense table below. |

> **Demo Day Warning (Avoid -5 Mark Deduction):** Copy `Builds/SilentSemester_Win64` onto a USB drive, test `SilentSemester.exe` on another PC beforehand, and run the compiled `.exe` — NOT the Unity Editor — during your demo.

---PAGEBREAK---

# 2. Viva Code-Defense Cheat Sheet (Line-by-Line Confidence)

| Likely Instructor Question | Exact Answer & Script Reference |
| :--- | :--- |
| **How does your Enemy AI State Machine work?** | `EnemyStateMachine.cs` holds one active `IEnemyState` (`Enter`, `Tick`, `Exit`). `EnemyController.cs` pre-allocates all 11 state instances once (zero GC) — `Idle`, `Emerge`, `Patrol`, `Investigate`, `Chase`, `Attack`, `Scream`, `ScreamerToxicBurst`, `BossCharge`, `BossSlam`, `Dead` — and delegates `Update()` cleanly to `FSM.Tick()`. |
| **How do headshots & bullet armor work on Runners & Screamers?** | Each zombie has a child `ZombieHitbox` sphere collider on `mixamorig:Head`. `FirstPersonWeapon` checks if the raycast hit `ZombieHitbox` (`isHeadshot = true`) and calls `EnemyController.ApplyHitImpact()`. Body shots multiply by `(1 - bodyDamageResistance)` (`30%` Runner, `45%` Screamer), while headshots **bypass body armor** and multiply by `headshotMultiplier` (`2.6×` Runner, `2.4×` Screamer). |
| **How does Object Pooling work?** | `PoolManager.cs` keeps a `Dictionary<GameObject, Queue<GameObject>>` keyed by prefab. `Spawn()` dequeues an inactive instance and calls `IPoolable.OnSpawnFromPool()` to reset HP, NavMeshAgent, cooldowns, and FSM state; `Despawn()` disables and returns it instead of calling `Destroy()`. |
| **How do Noise, Siren & Quiet Zone communicate?** | `NoiseSystem.cs` exposes C# events (`OnNoiseChanged`, `OnSirenTriggered`). Firearms and Screamers call `AddNoise()`; `QuietZone` doubles decay (`12/s`); at `100`, `SirenSystem` catches `OnSirenTriggered`, calls `ZombieRoomSpawner.SpawnSirenRunnersFromRooms(6)`, pulses red hall lighting via `CampusAtmosphereController`, and resets noise to `50`. |
| **How do ScriptableObjects drive your content?** | 22 ScriptableObject assets decouple data from code: `WeaponData` (4), `EnemyData` (4), `UpgradeData` (4), and `LevelData` (10). Balancing HP, armor, noise, wave counts, or upgrade prices requires zero C# edits. |
| **How does your online feature handle no internet?** | `OnlineLeaderboardService.cs` uses `UnityWebRequest` with a `5s` timeout to POST/GET JSON (supports Firebase Realtime DB & REST JSON). On network failure or missing URL, it catches the error cleanly, saves/sorts Top 10 locally in `PlayerPrefs`, and shows an offline status banner. |
| **How do zombies emerge from rooms without jamming doors?** | `ZombieRoomSpawner` picks `RoomSpawnPoint`s that are unoccupied by the player and out of camera sight, checks NavMesh validity, spawns a pooled zombie inside, and enters `EnemyEmergeState`. Each doorway has a bidirectional `NavMeshLink`, and chasing zombies use ring-flanking offsets around the player with a max-8 active cap. |
| **What did the Unity Profiler actually improve?** | In Level 10, 20+ punctual lights overflowed URP's `2048×2048` shadow atlas (`2,669` draw calls, `64` shadow maps). Capping shadow lights to `≤4`, marking modular architecture `BatchingStatic`, and replacing `FindObjectsByType` with static `EnemyController.ActiveEnemies` cut draw calls by **67.0%** (`2,669 → 881`) and frame time by **37.9%** (`3.01 → 1.87 ms`). |
