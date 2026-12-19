# AI-Use Log — Silent Semester (CG223 Semester Project)

In accordance with the CG223 Semester Project Academic Integrity & AI-Use Disclosure policy, this document records all AI tools used during the design, asset creation, programming, debugging, and testing of **Silent Semester**.

---

## 1. AI Tools Used

| Tool | Role in Project |
| :--- | :--- |
| **Antigravity (Google DeepMind Agentic Coding Assistant)** | Connected to the Unity 6 Editor via MCP (`com.ivanmurzak.unity.mcp`) to assist with C# gameplay architecture, FSM AI, Object Pooling, ScriptableObjects, UI systems, modular level assembly, Profiler optimization, bug diagnosis, and standalone build verification. |
| **Claude + Blender Python Scripts** | Assisted in generating modular 3D environment assets (`PF_MOD_*`, `PF_SM_*`, `Layout_*.json`), rigged Humanoid zombie characters (`Walker`, `Runner`, `Screamer`, `Proctor`), first-person weapon models (`Pistol`, `MicroSMG`, `AssaultRifle`), and player animations imported into Unity. |
| **AI Image Generation (Reference & Menu Art)** | Generated the haunted university signpost Main Menu background artwork (`BG_MainMenu_University.jpg`) and UI layout inspiration references. |

---

## 2. Chronological Development & AI Collaboration Log

1. **Environment Audit & Architecture Setup**
   - Used Antigravity to audit Unity Hub, Unity `6000.3.24f1`, URP `17.3.0`, Cinemachine `3.1.8`, AI Navigation `2.0.14`, Input System `1.20.0`, and Git configuration.
   - Created the structured `Assets/_Project/` folder hierarchy and Unity `.gitignore` + Git LFS `.gitattributes`.
2. **Prototype & First-Person Core Mechanics**
   - Built an initial playable greybox corridor prototype (`Prototype_Corridor.unity`), then transitioned to First-Person controls (`FirstPersonController.cs`, `FirstPersonWeapon.cs`, Cinemachine 3 FPS camera & impulse shake) based on user playtesting decisions.
3. **3D Asset Integration & Orientation Debugging**
   - Imported Blender FBX packages generated via Claude for the Player, 4 Zombies, 3 Firearms, and 72 modular campus props.
   - Diagnosed and resolved several real 3D integration issues with student testing feedback:
     - Fixed zombie facing direction (`180°` Y offset on `Model` child) and weapon barrel orientation (`180°` Y offset).
     - Fixed Blender-to-Unity modular environment rotation offset (`layoutRot * Quaternion.Euler(0, 180, 0) * prefabRot`) that originally shifted walls and props out of alignment.
     - Split multi-class runtime helpers into `SSRotator.cs`, `SSBobber.cs`, and `SSLightFlicker.cs` so all 72 prefabs serialized with zero missing scripts.
4. **Core Gameplay Systems (GDD Implementation)**
   - Implemented `NoiseSystem.cs`, `SirenSystem.cs` (100 noise → 6 pooled Runners + reset to 50), `QuietZone.cs` (2× decay), `AlarmClockDecoy.cs` (`Rigidbody` throw lure), and `PoolManager.cs` (`IPoolable`).
   - Built the modular FSM enemy AI (`EnemyStateMachine.cs`, `EnemyStates.cs`, `EnemyController.cs`) supporting all 4 GDD enemy archetypes including multi-phase Boss **The Proctor (600 HP)**.
   - Implemented kill-based weapon progression starting with **Cricket Bat `[1]`** and unlocking **Campus Pistol `[2]`**, **Micro SMG `[3]`**, and **Assault Rifle `[4]`**, plus 4 ScriptableObject shop upgrades persisted in `SaveManager.cs`.
5. **10 Unique Campus Levels, Connected Rooms & Exterior Vistas**
   - Expanded the 5 campus areas into **10 distinct playable Unity scenes** (`Level_01_HostelCorridor` through `Level_10_ProctorBoss`) via `SilentSemesterLevelBuilder.cs`.
   - Attached real furnished Hostel Dorm Rooms behind Level 1's doors (with `[E]` manual spawn-room door interaction), grounded all medkits, added nighttime campus roads/trees/streetlamps outside windows, and fixed a `DontDestroyOnLoad` singleton bug where `AudioManager` previously destroyed the level's `Systems` GameObject when transitioning from `MainMenu`.
6. **UI, Online/Offline Leaderboard & Procedural Audio**
   - Built the signpost Main Menu, 4-tab Settings menu, Tactical FPS HUD, Upgrade Shop, Pause/Victory/Defeat/Credits panels, and `OnlineLeaderboardService.cs` (`UnityWebRequest` with `PlayerPrefs` offline fallback).
   - Replaced harsh synthetic zombie audio with organic breathy horror snarls and low ambient groans in `ProceduralSfx.cs`.
7. **Unity Profiler Optimization & Final Windows Build**
   - Used `ProfilerRecorder` on Level 10 to identify URP shadow-atlas overflow (`2,669` draw calls, `64` shadow maps) and per-frame `FindObjectsByType` allocations.
   - Reduced draw calls by **67.0%** (`2,669 → 881`), SetPass calls by **55.0%** (`109 → 49`), triangles by **69.4%**, and frame time by **37.9%** (`3.01 ms → 1.87 ms`) with zero shadow-atlas warnings.
8. **Complete Mechanics Audit & 6-Phase FPS Polish Pass**
   - Produced a full read-only audit ([Silent_Semester_Existing_Mechanics_Audit.md](Silent_Semester_Existing_Mechanics_Audit.md)) and executed a 6-phase in-place upgrade preserving all 10 existing levels and core GDD rules:
     - **Phase 1 (Bug Fixes):** Fixed Pistol semi-auto input, Shop weapon level-tier sync, full `SFX` volume slider routing, dynamic Boss HP objective string (`450 HP`), Siren Runner kill-counter separation, missing Siren props (L5/L7), physical exit double doors (L3/L5/L7), medkit trigger deduplication, Dorm 101 dynamic `NavMeshLink`, and Firebase RTDB JSON parsing.
     - **Phase 2 (FPS Arms & Combat):** Integrated `SK_FP_Arms` with `AC_FP_Weapons` / `AOC_*` overrides (fixed Blender 180° Y rig orientation + verified all 4 weapons visually in Play Mode), finite magazines & `[R]` reload, `Pickup_Ammo` crates + 38% zombie ammo drops, `ZombieHitbox` 2× headshots, crosshair hitmarkers, and NavMesh-safe knockback + stagger.
     - **Phase 3 (Player Experience):** Added red damage vignette + 4-way directional damage arrows, `0.45s` player i-frames, smooth `[C]`/`Left Ctrl` crouch with ceiling clearance check, surface-aware player footsteps, zombie footsteps, door creaks, and pickup/hurt/death SFX.
     - **Phase 4 (Boss Proctor):** Added top-center Boss Health Bar (`PHASE I / II / III`), Phase 2 `BossChargeState` (telegraph + charge + wall-stun window), and Phase 3 `BossSlamState` (shockwave AoE + noise burst).
     - **Phase 5 & 6 (Visual Polish & QA):** Repaired URP `Volume_NightCampus.asset` (`ACES` + `Bloom` + `Vignette` + `ColorAdjustments`), added pooled `BloodImpactVFX`, `MuzzleFlashVFX`, `BossShockwaveVFX`, and bullet tracer `TrailRenderer`, added subtle *Zombieland*-inspired survival rule toasts, verified all 10 levels (`MissingScripts=0`), and rebuilt `SilentSemester.exe`.

---

## 3. Student Verification & Ownership Statement

Every gameplay rule, visual adjustment, weapon progression order, map layout, door behavior, zombie AI tuning, and UI design decision was directed, playtested in the Unity Editor, and approved by the student. All C# scripts are cleanly commented and organized so the student can explain and defend every system during the CG223 viva.
