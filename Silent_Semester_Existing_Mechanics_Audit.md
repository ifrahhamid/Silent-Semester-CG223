# SILENT SEMESTER — COMPLETE EXISTING GAME MECHANICS AUDIT

**Project Path:** `D:\unityprojects\SemesterprojectGP`  
**Engine & Render Pipeline:** Unity `6000.3.24f1` (URP `17.3.0`), Cinemachine `3.1.8`, AI Navigation `2.0.14`, Input System `1.20.0`, uGUI `2.0.0`  
**Audit Date:** December 19, 2026 (Post-Polish Audit, Git HEAD `7b23624`)  
**Audit Scope:** Complete read-only inspection and live Unity Play Mode verification of every implemented mechanic, script, ScriptableObject, Animator, prefab, scene, UI screen, audio/VFX system, and standalone build. Zero project assets, prefabs, scenes, or scripts were modified during this audit.

### Status Legend
- **WORKING** — Implemented and verified functioning via code inspection, prefab/scene wiring, and live Play Mode execution.
- **PARTIALLY WORKING** — Implemented and functional, but with documented gaps, approximations, or incomplete polish.
- **BROKEN** — Present in project but does not function as intended.
- **NOT IMPLEMENTED** — No functional implementation exists.
- **NOT TESTED** — Present in project, could not be fully verified interactively.

---

## 1. Game Overview

**Silent Semester** is a 3D First-Person Zombie Survival FPS set across an abandoned university campus at night during a zombie outbreak. The player begins inside Hostel Dorm 101 armed only with a silent **Cricket Bat (`[1]`)**, unlocks firearms progressively through kills or the Upgrade Shop (**Campus Pistol `[2]`**, **Micro SMG `[3]`**, **Assault Rifle `[4]`**), manages finite magazines and a central **Noise & Campus Siren** stealth-versus-chaos system, explores 10 distinct multi-room campus levels, collects coins/medkits/ammo crates/fuses, upgrades player stats persistently via `PlayerPrefs`, and confronts the multi-phase final boss **The Proctor (`450 HP`)** in the Grand Auditorium (`Level 10`).

### Current Project Snapshot
- **Playable Campaign:** `MainMenu.unity` + **10 unique playable levels** (`Level_01_HostelCorridor` through `Level_10_ProctorBoss`), all registered in `EditorBuildSettings` and compiled into a verified Windows 64-bit build (`Builds/SilentSemester_Win64/SilentSemester.exe`).
- **Codebase Health:** **51 C# scripts** under `Assets/_Project/Scripts/`, **`CompileFailed = False`**, **`0` missing script references** across all 10 campaign scenes and `MainMenu.unity`.
- **Legacy Unused Artifacts:** 4 earlier 5-area scene files (`Level_02_Cafeteria`, `Level_03_Library`, `Level_04_ComputerLab`, `Level_05_Auditorium`), 1 legacy greybox scene (`Prototype_Corridor.unity`), and 5 unused external helper scripts (`ExternalHelpers/SS*.cs` + legacy prototype `PlayerMovement.cs`, `AutoWeapon.cs`, `ZombieAI.cs`) remain on disk for backwards safety without impacting active gameplay.

---

## 2. Complete List of Existing Mechanics

| # | Category | Feature | Status |
| :-: | :--- | :--- | :--- |
| 1 | Player | WASD / Arrow Keys First-Person Movement (`CharacterController`) | **WORKING** |
| 2 | Player | Sprinting + Stamina Bar (`Left Shift`) | **WORKING** |
| 3 | Player | Smooth Crouching (`[C]` toggle / `Left Ctrl` hold) + Ceiling Check | **WORKING** |
| 4 | Player | Jumping | **NOT IMPLEMENTED** |
| 5 | Player | First-Person Mouse Look + Cinemachine 3 Follow & Impulse Shake | **WORKING** |
| 6 | Player | Headbob, Weapon Sway, FOV & Mouse Sensitivity Settings | **WORKING** |
| 7 | Player | Player Health, `0.45s` Invulnerability Frames, Damage Vignette & Directional Hit Arrows | **WORKING** |
| 8 | Player | Player Death & Scene Restart (`[R]` / Restart Button) | **WORKING** |
| 9 | Player | Fall-Recovery Safety Net (`Y < -1.5m`) | **WORKING** |
| 10 | Player | First-Person Arms (`SK_FP_Arms`) & Weapon Animations (`AC_FP_Weapons` / `AOC_*`) | **WORKING** |
| 11 | Player | Surface-Aware Player Footsteps (Carpet / Wood / Tile) | **WORKING** |
| 12 | Player | Flashlight Toggle (`[F]`) | **WORKING** |
| 13 | Player | Door Interaction (`[E]` Spawn Doors, Auto Interior Doors, Locked Exit/Exterior Doors) | **WORKING** |
| 14 | Combat | Cricket Bat Silent Melee (`[1]`, `1.45m` reach, forearm swing, hit impact) | **WORKING** |
| 15 | Combat | Campus Pistol Semi-Auto (`[2]`, `12/48` mag/reserve, `+2` noise) | **WORKING** |
| 16 | Combat | Micro SMG Full-Auto (`[3]`, `28/84` mag/reserve, `+3` noise) | **WORKING** |
| 17 | Combat | Assault Rifle Full-Auto (`[4]`, `30/90` mag/reserve, `+5` noise) | **WORKING** |
| 18 | Combat | Finite Magazines, `[R]` Reload, Auto-Reload on Empty, Dry-Fire Click & `[I]` Inspect | **WORKING** |
| 19 | Combat | Crosshair Recoil Pulse & White / Gold (`2×` Headshot) Hitmarkers | **WORKING** |
| 20 | Combat | Pooled Projectiles + Bullet Tracer `TrailRenderer` + Muzzle Flash + Blood / Spark VFX | **WORKING** |
| 21 | Combat | Weapon Switching (`1–4` / Scroll Wheel) & Level-Tier Weapon Caps | **WORKING** |
| 22 | Combat | Aim-Down-Sights (ADS / Right-Click Zoom) | **NOT IMPLEMENTED** |
| 23 | Enemies | Modular FSM AI (`Idle`, `Patrol`, `Investigate`, `Chase`, `Attack`, `Scream`, `Dead`) | **WORKING** |
| 24 | Enemies | 4 Distinct Enemy Archetypes (`Walker`, `Runner`, `Screamer`, `ProctorBoss`) | **WORKING** |
| 25 | Enemies | Headshot Detection (`ZombieHitbox` on `mixamorig:Head`, `2×` / `1.5×` multiplier) | **WORKING** |
| 26 | Enemies | Physical Knockback (`NavMeshAgent.Move`) & Brief Hit Stagger with Cooldown | **WORKING** |
| 27 | Enemies | Boss Proctor 3-Phase Scaling, Noise-Scaled Speed, Charge (`P2+`) & Ground Slam (`P3`) | **WORKING** |
| 28 | Enemies | Boss Proctor Top-Center HUD Health & Phase Bar | **WORKING** |
| 29 | Enemies | NavMesh Pathfinding + Bidirectional `NavMeshLink` Doorways | **WORKING** |
| 30 | Enemies | Staggered Wave Spawning via `PoolManager` | **WORKING** |
| 31 | Noise | Gunshot & Screamer Noise Accumulation (`0..100`) & Decay (`6/s`) | **WORKING** |
| 32 | Noise | Campus Siren Activation at `100` → 6 Staggered Pooled Runners + Reset to `50` | **WORKING** |
| 33 | Noise | Quiet Zones (`2×` Decay = `12/s`) | **WORKING** |
| 34 | Noise | Alarm-Clock Decoy (`[G]` `Rigidbody` Throw + Zombie Lure) | **WORKING** |
| 35 | Progression | 10 Unique Playable Campus Levels (`ClearWaves`, `CollectFuses`, `DefeatBoss`) | **WORKING** |
| 36 | Progression | 3-Star Level Scoring, Unlocking & `PlayerPrefs` Persistence (`SaveManager`) | **WORKING** |
| 37 | Progression | Coins, Medkits, Fuses & Ammo Box Pickups (Trigger-based + 38% Zombie Ammo Drops) | **WORKING** |
| 38 | Progression | Live Upgrade Shop (`[B]` / `[E]` Station) with 4 ScriptableObject Upgrades & Weapon Unlocks | **WORKING** |
| 39 | UI / Flow | Signpost Main Menu, Level Select, 4-Tab Settings, Pause, Victory, Defeat, Credits, Controls | **WORKING** |
| 40 | UI / Flow | Survival Rule Onboarding Toasts (1 unique tip per level on load) | **WORKING** |
| 41 | Audio / VFX | Procedural SFX Library, Dark Ambient Music, URP Post-Processing (`ACES`, `Bloom`, `Vignette`) | **WORKING** |
| 42 | Online | `OnlineLeaderboardService` (`UnityWebRequest` + Firebase RTDB Parser + `PlayerPrefs` Offline Fallback) | **PARTIALLY WORKING** |
| 43 | Platform | Standalone Windows 64-bit Build (`Builds/SilentSemester_Win64/SilentSemester.exe`) | **WORKING** |
| 44 | Platform | Android Mobile Build & Touch Controls | **NOT IMPLEMENTED** |

---

## 3. Player Systems

### 3.1 Movement, Sprinting & Crouching
- **Feature name:** First-Person Character Movement, Sprint Stamina & Smooth Crouch
- **Description:** Uses Unity `CharacterController` with New Input System `WASD`/Arrow bindings (`walkSpeed = 4.2 m/s`, `sprintSpeed = 6.5 m/s`, `crouchSpeed = 2.4 m/s`, `gravity = -20 m/s²`) plus Shop Speed upgrade bonus (`+0.45 m/s` per tier). Sprinting requires moving forward with `Left Shift` and drains normalized stamina (`-0.28/s`, regens `+0.22/s`). Pressing `[C]` (toggle) or holding `Left Ctrl` smoothly lerps `CharacterController.height` (`1.8m → 1.15m`) and `CameraPivot` Y (`1.62m → 1.02m`), with a `Physics.SphereCast` ceiling check (`CanStandUp()`) preventing uncrouching under low obstacles. Jumping is intentionally omitted so players cannot climb furniture and break zombie NavMesh reach. Includes a fall-recovery guard if `y < -1.5m`.
- **Scripts / Prefabs / Scenes:** `FirstPersonController.cs`, `Player_FPS.prefab`, all 10 campaign scenes.
- **Current status:** **WORKING**
- **Problems or limitations:** No jump or mantle mechanic (intentional for NavMesh safety); crouching reduces footstep loudness (`0.16` vs `0.28`) but does not alter zombie sight range.

### 3.2 First-Person Camera, Mouse Look & Feedback
- **Feature name:** Cinemachine 3 First-Person Camera, Headbob & Weapon Sway
- **Description:** `CameraPivot` rotates in pitch (`±80°`) while player root rotates in yaw (`mouseSensitivity` loaded live from `SaveManager`, default `0.14`). `CM_FirstPersonCamera` uses `CinemachineHardLockToTarget`, `CinemachineRotateWithFollowTarget`, and `CinemachineImpulseListener` (`Gain = 1.0`) for weapon recoil, hurt punch, Boss slam, and Siren screen shake. `UpdateHeadbob()` applies subtle sinusoidal eye bob (toggleable in Settings), and `FirstPersonWeapon` applies smooth mouse-look lag sway + walk/sprint bob to `FP_ArmsRig`.
- **Scripts / Prefabs / Scenes:** `FirstPersonController.cs`, `FirstPersonWeapon.cs`, `Player_FPS.prefab`, `CM_FirstPersonCamera` in all 10 scenes.
- **Current status:** **WORKING**
- **Problems or limitations:** `Escape` unlocks the cursor (and pauses via `PauseMenuController`), requiring a left-click to re-lock if unlocked outside menus.

### 3.3 Player Health, Damage Feedback & Death
- **Feature name:** Health, Invulnerability Frames, Damage Vignette, Directional Arrows & Death
- **Description:** `Health.cs` starts at `100 HP` (expandable via `UPG_02_Health` up to `200 HP`) with `invulnerabilitySeconds = 0.45s` on `Player_FPS.prefab` to prevent instantaneous multi-zombie deletion when surrounded. Tested live in Play Mode: back-to-back hits within `0.45s` reduced HP `100 → 90 → 90` (`iFrameBlocked = True`), flashed `HUD_DamageVignette` (`alpha = 0.40`), lit the matching directional indicator (`DmgArrow_Top` `alpha = 0.88`), played hurt SFX, and triggered a Cinemachine impulse punch. Below `25% HP`, the red vignette softly pulses. On death (`HP == 0`), plays death SFX, sets `AnimDead = true` on `FP_ArmsRig`, unlocks cursor, and opens `GameOver_Panel` (`[R]` or button reloads active scene).
- **Scripts / Prefabs / Scenes:** `Health.cs`, `FirstPersonController.cs`, `PrototypeHUD.cs`, `Player_FPS.prefab`, `UI_DamageVignette.png`.
- **Current status:** **WORKING**
- **Problems or limitations:** No mid-level checkpoints; dying restarts the current level cleanly (preserving coins/upgrades saved in `PlayerPrefs`).

### 3.4 First-Person Arms & Player Animations
- **Feature name:** Rigged First-Person Arms & Weapon State Machine
- **Description:** `Player_FPS.prefab` embeds `SK_FP_Arms.fbx` under `CameraPivot/FP_ArmsRig` (oriented `(0, 180, 0)` with `SkinnedMeshRenderer.updateWhenOffscreen = true` and `ShadowCastingMode.Off`) driven by `AC_FP_Weapons.controller` (`Idle`, `Run`, `Shoot`, `Reload`, `Equip`, `Unequip`, `Inspect`, `Death`). Switching firearms hot-swaps `AOC_Pistol`, `AOC_MicroSMG`, and `AOC_AssaultRifle` overrides and parents each weapon to `Weapon_R` aligned via `Weapon_Muzzle` and `Weapon_Slide` bones. Cricket Bat uses additive `LateUpdate` forearm swing rotation so both hands visibly grip and swing the bat. Visually verified via Play Mode screenshots for all 4 weapons.
- **Scripts / Prefabs / Scenes:** `FirstPersonWeapon.cs`, `Player_FPS.prefab`, `SK_FP_Arms.fbx`, `AC_FP_Weapons.controller`, `AOC_*.overrideController`.
- **Current status:** **WORKING**
- **Problems or limitations:** Cricket Bat reuses `AOC_Pistol` idle hand pose with a procedural `LateUpdate` forearm swing rather than a bespoke Blender melee clip, and weapon switching swaps immediately without playing a timed `Unequip` delay. Full-body third-person meshes (`AC_Player_TP.controller`) are unused because the game is strictly First-Person.

### 3.5 Interaction (Doors, Pickups, Stations & Flashlight)
- **Feature name:** Campus Doors, Triggers & Flashlight
- **Description:** `InteractiveDoor.cs` classifies doors into `PassableRoomDoor` (auto-swings at `1.75m` for player/zombies, or `[E]` manual toggle on Level 1 Dorm 101 and Level 3 Staff Entry doors), `LevelExitDoor` (stays locked with toast warning until level objective is complete), and `LockedExteriorDoor` (stays firmly shut). Opening a manual spawn door enables its `NavMeshLink` and plays 3D door-creak audio. `PickupItem.cs` collects Coins, Health Medkits (`+25 HP`), Fuses (`+1`), and Ammo Boxes (`+55%` max reserve refill) on trigger overlap with distinct SFX. `[F]` toggles `CameraPivot/Flashlight` (positioned at `Z = +0.58m` to prevent hand overexposure).
- **Scripts / Prefabs / Scenes:** `InteractiveDoor.cs`, `PickupItem.cs`, `UpgradeStationTrigger.cs`, `LevelExitZone.cs`, `FirstPersonWeapon.cs`.
- **Current status:** **WORKING**
- **Problems or limitations:** No generic physics prop pickup/throw interaction beyond the Alarm-Clock Decoy (`[G]`).

---

## 4. Weapon and Combat Systems

### 4.1 Implemented Weapon Roster (Verified from `WPN_01..04.asset`)

| Slot | Weapon Name (`weaponId`) | Kind & Fire Mode | Damage | Rate (`/s`) | Range | Spread | Mag / Reserve (Max) | Reload | Noise / Hearing | Knockback | Unlock Rule |
| :-: | :--- | :--- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :--- |
| **1** | **Cricket Bat** (`cricket_bat`) | Melee / Manual | `25` | `1.65` | `1.45m` (`r=0.30m`) | — | Infinite (`MELEE ∞`) | — | `0` / `0m` | `4.5` | Default Starter (`minLvl 1`) |
| **2** | **Campus Pistol** (`pistol`) | Firearm / **Semi-Auto** | `10` | `2.50` | `60m` | `0.4°` | `12 / 48` (`72`) | `1.4s` | `+2` / `7.5m` | `2.6` | 2 Kills or 35 Coins (`minLvl 1`) |
| **3** | **Micro SMG** (`micro_smg`) | Firearm / **Full-Auto** | `8` | `6.00` | `45m` | `2.2°` | `28 / 84` (`140`) | `1.7s` | `+3` / `9.5m` | `1.6` | 5 Kills or 150 Coins (`minLvl 2`) |
| **4** | **Assault Rifle** (`assault_rifle`) | Firearm / **Full-Auto** | `18` | `4.00` | `75m` | `0.9°` | `30 / 90` (`150`) | `2.0s` | `+5` / `12.0m` | `3.4` | 9 Kills or 300 Coins (`minLvl 3`) |

### 4.2 Shooting, Hit Detection & Melee Mechanics
- **Feature name:** Center-Screen Aimed Pooled Projectiles & Close-Range SphereCast Melee
- **Description:** Firearms raycast from viewport center (`0.5, 0.5`) to resolve aim point, spawn a pooled `Projectile` from `Socket_Muzzle` with angular spread, and advance via swept segment `Physics.Raycast` each frame so high-speed bullets never tunnel through thin walls or `ZombieHitbox` spheres. Hitting a `ZombieHitbox` (`isHead = true`) applies `headshotMultiplier` (`2.0×` regular, `1.5×` Boss) and spawns pooled `BloodImpactVFX`; hitting walls spawns `HitSparkVFX`. Melee performs a short `1.45m` (`radius 0.30m`) `SphereCast` with headshot detection, impact sound (`GetBatImpact`), and knockback.
- **Scripts / Prefabs / Scenes:** `FirstPersonWeapon.cs`, `Projectile.cs`, `WeaponData.cs`, `ZombieHitbox.cs`, `Projectile.prefab`, `BloodImpactVFX.prefab`, `MuzzleFlashVFX.prefab`, `HitSparkVFX.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** No Aim-Down-Sights (RMB zoom), no bullet penetration through multiple zombies, and no ejected shell casings or physical dropped magazines.

### 4.3 Reloading, Ammo Economy & Switching
- **Feature name:** Finite Magazines, `[R]` Reload & Level-Tier Weapon Switching
- **Description:** Verified live in Play Mode: firing Pistol decrements magazine (`12 → 11`), pressing `[R]` enters `IsReloading = True` (blocking fire until `reloadDuration` completes), clicking with an empty mag auto-reloads if reserve ammo exists or plays a dry-fire click + toast if empty, and collecting `Pickup_Ammo` refills reserve (`48 → 72`). Keys `1–4` and Mouse Scroll switch unlocked weapons; Level 1 caps slots to Bat + Pistol, Level 2 caps to Bat + Pistol + SMG, and Level 3+ allows all 4 weapons.
- **Scripts / Prefabs / Scenes:** `FirstPersonWeapon.cs`, `EconomyManager.cs`, `PickupItem.cs`, `Pickup_Ammo.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** Switching weapons mid-reload cancels the reload cleanly without partial ammo loss; no ammo purchase button inside the Upgrade Shop (ammo comes from level crates + 38% zombie drops).

---

## 5. Zombie AI and Enemy Systems

### 5.1 Enemy Archetypes (Verified from `ENEMY_01..04.asset`)

| Enemy | HP | Chase / Patrol Speed | Sight | Damage / Range / Cooldown | Special Behavior | Headshot / KB Res / Stagger | Coin Drop |
| :--- | :-: | :-: | :-: | :-: | :--- | :-: | :-: |
| **Walker** | `20` | `1.55 / 1.05 m/s` | `5.2m` | `10` / `1.90m` / `1.25s` | Freely patrols rooms & corridors (`12m` radius) | `2.0×` / `0%` / `0.22s` | `2` |
| **Runner** | `12` | `3.00 / 1.45 m/s` | `6.5m` | `12` / `1.85m` / `0.95s` | Fast chaser; 6 spawn on Campus Siren | `2.0×` / `0%` / `0.18s` | `3` |
| **Screamer** | `15` | `0.00 / 0.00 m/s` | `16.0m` | `0` / `1.50m` | Stationary; emits **`+4 noise/sec`** while alive | `2.0×` / `25%` / `0.25s` | `5` |
| **The Proctor (Boss)** | `450` | `1.75 m/s` × noise × phase | `20.0m` | `18` / `2.35m` / `1.35s` | 3 Phases (`66%`, `33%`), speed scales `(1 + noise/100)`, **Charge (`P2+`, `24 dmg`)**, **Ground Slam (`P3`, `4.2m`, `22 dmg`, `+15` noise)** | `1.5×` / `85%` / `0.0s` | `50` |

### 5.2 FSM Behavior, Detection, Attacks & Boss Specials
- **Feature name:** Modular `IEnemyState` FSM + Boss Proctor Multi-Phase AI
- **Description:** Pre-allocated state objects (`Idle`, `Patrol`, `Investigate`, `Chase`, `Attack`, `Scream`, `BossChargeState`, `BossSlamState`, `Dead`) execute with zero per-transition GC allocations. Regular zombies roam freely via `NavMesh.SamplePosition`, investigate gunshots/decoys within hearing range, detect players via distance + line-of-sight raycast, and deal damage on the attack impact frame (`0.34s–0.48s` delay) synced to Animator `Attack` trigger + snarl audio. On Level 10, verified live in Play Mode: **The Proctor** spawns with `HUD_BossBar` active (`450 / 450 HP`), shifts to Phase 2 at `≤ 66%` (`297 HP`, unlocking `BossChargeState` with `0.85s` telegraph, `2.4×` rush, and `1.2s` wall-stun counter window), and Phase 3 at `≤ 33%` (`148 HP`, unlocking `BossSlamState` with `1.0s` telegraph, `4.2m` radial shockwave VFX, camera shake, and `+15` noise burst).
- **Scripts / Prefabs / Scenes:** `EnemyController.cs`, `EnemyStateMachine.cs`, `EnemyStates.cs`, `EnemyData.cs`, `Enemy_*.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** Zombies chase straight toward the player's position via NavMesh without explicit flanking/slot-reservation steering (though NavMesh obstacle avoidance + differing spawn rooms naturally allow zombies to surround the player from multiple doorways). Boss Charge/Slam telegraphs use HUD toast alerts, roar audio, and speed/pause cues rather than projected ground decal rings.

### 5.3 Hit Reactions, Knockback, Headshots & Animations
- **Feature name:** `ZombieHitbox` Headshots, Knockback, Stagger & Animator Transitions
- **Description:** All 4 enemy prefabs have Humanoid Animators (`Idle`, `Walk`, `Run`/`Scream`, `Attack`, `Hit`, `Death`) and a child `HeadHitbox` (`SphereCollider` on `mixamorig:Head`, layer `Enemy`). Verified live in Play Mode: a `15 dmg` headshot on a `20 HP` Walker dealt `30 dmg` (one-shot kill), triggered `OnAnyHitConfirmed(isHeadshot = true)`, applied `NavMeshAgent.Move` knockback impulse, and triggered `Hit` animation + brief stagger (`0.95s` anti-stunlock cooldown). On death, disables colliders/agent, plays `Death`, drops a pooled Coin (and 38% chance pooled AmmoBox), and returns to `PoolManager` after `2.5s–4.0s`.
- **Scripts / Prefabs / Scenes:** `ZombieHitbox.cs`, `EnemyController.cs`, `AC_Zombie_*.controller`, `Enemy_*.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** No limb dismemberment or ragdoll physics on death (uses authored `Death` animation clips).

### 5.4 Spawning & Navigation
- **Feature name:** Staggered Wave Spawner & Baked `NavMeshSurface` + `NavMeshLink`
- **Description:** Every campaign level has a baked `NavMeshSurface` and bidirectional `NavMeshLink` bridges across every interior doorway (with `[E]` spawn doors keeping their link disabled until opened). `LevelManager.RunWavesRoutine()` spawns waves via `PoolManager` across 5 spread spawn points, waiting until `≤ 1` enemy remains (or 35s max) before launching wave 2 so zombies never overwhelm the player on frame 1.
- **Scripts / Prefabs / Scenes:** `LevelManager.cs`, `PoolManager.cs`, `InteractiveDoor.cs`, `SilentSemesterLevelBuilder.cs`.
- **Current status:** **WORKING**
- **Problems or limitations:** `Level_01_HostelCorridor` reports `PathPartial` in Edit Mode strictly because Dorm 101's spawn door `NavMeshLink` starts disabled by design until the player presses `[E]`.

---

## 6. Noise and Siren System

### 6.1 Noise Accumulation, Decay & Quiet Zones
- **Feature name:** Core Noise Meter (`0..100`) & Quiet Zone `2×` Decay
- **Description:** `NoiseSystem.cs` tracks `CurrentNoise` (`0..100`). Every firearm shot adds `weapon.noisePerShot` (`+2` Pistol, `+3` SMG, `+5` Rifle) and broadcasts `OnNoiseEmitted(origin, radius)` to alert nearby zombies; Cricket Bat adds `0` noise (verified live: noise remained `50.0 → 50.0`). Living Screamers add `+4/sec` continuously. When not generating noise, noise decays at `6/sec` normally and **`12/sec` (`2×`)** inside any teal `QuietZone_Alcove` trigger (present in all 10 levels), displaying the `QUIET ZONE — 2x NOISE DECAY` HUD badge.
- **Scripts / Prefabs / Scenes:** `NoiseSystem.cs`, `QuietZone.cs`, `PrototypeHUD.cs`, all 10 campaign scenes.
- **Current status:** **WORKING**
- **Problems or limitations:** Level 1 disables the Siren (`sirenEnabled = false` in `LVL_01_HostelCorridor.asset`) as an onboarding level while still displaying and training the noise meter; Levels 2–10 all have `sirenEnabled = true`.

### 6.2 Campus Siren & 6-Runner Spawn
- **Feature name:** Threshold `100` Campus Siren Penalty
- **Description:** Verified live in Play Mode: pushing noise to `100` fires `OnSirenTriggered`, resets noise immediately to **`50.0`**, activates `Siren_AlertBanner`, plays looping campus alarm audio + rotating red siren light + Cinemachine impulse shake for `10s`, and invokes `SirenSystem.SpawnRunnersStaggeredRoutine()` which spawns **6 pooled `Runner` zombies** (`0.25s` apart so they do not stack) from the nearest `doorSpawnPoints` tagged `IsSirenBonusEnemy = true`. `SirenSystem` alerts active zombies via zero-GC `EnemyController.ActiveEnemies`.
- **Scripts / Prefabs / Scenes:** `SirenSystem.cs`, `NoiseSystem.cs`, `PF_SM_Siren_Alarm` (present in all 10 levels).
- **Current status:** **WORKING**
- **Problems or limitations:** Siren spawns Runners at the nearest pre-placed `EnemySpawnPoints` door marker rather than physically opening closed exterior door leaves.

### 6.3 Alarm-Clock Decoy
- **Feature name:** `[G]` Throwable `Rigidbody` Alarm-Clock Decoy
- **Description:** Verified live in Play Mode: pressing `[G]` spawns a pooled `AlarmClockDecoy` (`Rigidbody`, non-kinematic, `10s` cooldown displayed on HUD), launches it forward along camera aim, rings loudly on landing, and attracts zombies within lure radius into `EnemyInvestigateState` before returning to `PoolManager`.
- **Scripts / Prefabs / Scenes:** `AlarmClockDecoy.cs`, `FirstPersonWeapon.cs`, `AlarmClockDecoy.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** Unlimited decoy uses gated only by the `10s` cooldown (no consumable decoy inventory count).

---

## 7. Levels and Environment

### 7.1 All 10 Active Campaign Levels (Verified Read-Only & Build Settings)

All 10 campaign scenes feature baked `NavMeshSurface`, `Global Volume` (`Volume_NightCampus` with 4 valid URP overrides), `NightCampus_ExteriorVista` (dark asphalt road, trees, streetlamps, moon outside windows), `QuietZone_Alcove`, `UpgradeStation`, `PF_SM_Siren_Alarm`, `2` `Pickup_Ammo` crates, grounded `Pickup_Health` medkits, `2` physical `LevelExitDoor` double doors, `2` shadow-casting lights max (Moon + Flashlight), and **`0` missing scripts**.

| Lvl | Scene | Layout & Architecture | Player Spawn / Exit | Doors (`Pass[Manual] / Exit / Locked`) | Objective & Waves | Special Mechanics / Pickups | Status |
| :-: | :--- | :--- | :--- | :-: | :--- | :--- | :--- |
| **1** | `Level_01_HostelCorridor` | 16m×4m Hostel Corridor + **5 furnished Dorm Rooms** | Inside Dorm 101 facing `[E]` door → West Exit | `5[1] / 2 / 0` (`5` NavLinks) | Clear `5` zombies (2 waves) → Exit | Bat + Pistol cap; Siren off; `7` Medkits, `2` Ammo | **WORKING** |
| **2** | `Level_02_HostelLockdown` | 20m×8m East Wing + South Cross-Wing + **3 connected Dorms** | East Wing → South Cross-Wing Exit | `4[0] / 2 / 0` (`4` NavLinks) | Clear `7` zombies (2 waves) → Exit | Bat/Pistol/SMG cap; Siren active; `1` Med, `2` Ammo | **WORKING** |
| **3** | `Level_03_Cafeteria` | 12m×8m Cafeteria + attached **Staff Entry Room** | Inside Staff Room facing `[E]` double doors → SW Exit | `2[2] / 2 / 0` (`2` NavLinks) | Clear `8` zombies (2 waves) → Exit | All 4 weapons eligible; Siren active; `1` Med, `2` Ammo | **WORKING** |
| **4** | `Level_04_CafeteriaRush` | 20m×8m Ceramic Kitchen + Concrete Storage Pantry | East Kitchen → West Storage Exit | `1[0] / 2 / 0` (`1` NavLink) | Clear `9` zombies (2 waves) → Exit | Twin-zone divider door; Siren active; `1` Med, `2` Ammo | **WORKING** |
| **5** | `Level_05_Library` | Carpeted Main University Library with oak bookshelves | East Hall → West Exit | `0[0] / 2 / 1` | Clear `9` zombies (2 waves) → Exit | First Screamer encounters; Siren active; `1` Med, `2` Ammo | **WORKING** |
| **6** | `Level_06_LibraryArchive` | 16m×12m Bookshelf Labyrinth + Private Reading Vault | East Archive → SW Vault Exit | `1[0] / 2 / 0` (`1` NavLink) | Clear `10` zombies (2 waves) → Exit | Narrow sightlines; Siren active; `1` Med, `2` Ammo | **WORKING** |
| **7** | `Level_07_ComputerLab` | 8m×8m Computer Workstation Lab | East Lab → West Exit | `0[0] / 2 / 1` | **Collect `3` Fuses** + `8` zombies → Exit | Verified live: 3 Fuse triggers unlock Exit; `2` Ammo | **WORKING** |
| **8** | `Level_08_ServerWing` | 16m×8m Twin-Chamber Monitoring Room + Server Vault | Monitoring Room → West Vault Exit | `1[0] / 2 / 0` (`1` NavLink) | **Collect `3` Fuses** + `10` zombies → Exit | Dual-chamber Fuse hunt; Siren active; `2` Ammo | **WORKING** |
| **9** | `Level_09_AuditoriumHall` | 16m×8m Grand Foyer + StageWood Backstage Wing | Grand Foyer → West Backstage Exit | `2[0] / 2 / 0` (`2` NavLinks) | Clear `12` zombies (2 waves) → Exit | Double doors connecting Foyer & Backstage; `2` Ammo | **WORKING** |
| **10** | `Level_10_ProctorBoss` | 12m×12m Grand Auditorium Stage & Boss Arena | Rear Auditorium → Stage Exit | `0[0] / 2 / 1` | **Defeat Boss: The Proctor (`450 HP`)** + `6` minions | Boss HUD Bar, Charge (`P2+`), Ground Slam (`P3`), `2` Ammo | **WORKING** |

### 7.2 Other Scenes Present on Disk
- **`MainMenu.unity` (Build Index 0):** Haunted university signpost Main Menu with Level Select, 4-Tab Settings, Leaderboard, Credits, and Quit. (**WORKING**)
- **`Prototype_Corridor.unity` (Build Index 11, excluded from `.exe` build):** Early greybox corridor test scene preserved on disk. (**PARTIALLY WORKING** — legacy prototype, not part of campaign)
- **4 Legacy Unused 5-Area Scenes (NOT in Build Settings):** `Level_02_Cafeteria.unity`, `Level_03_Library.unity`, `Level_04_ComputerLab.unity`, `Level_05_Auditorium.unity` remain in `Assets/_Project/Scenes/Levels/` from an earlier 5-level iteration (lacking ammo crates, exit doors, and NavLinks). Safe to ignore or archive later; never loaded by the game.

---

## 8. Progression, Shop, and Upgrades

### 8.1 Level Unlocking, 3-Star Rating & Persistence (`SaveManager`)
- **Feature name:** `PlayerPrefs` Persistent Progression & 3-Star Scoring
- **Description:** Completing a level awards 1 star (clear) + 1 star (under `targetTimeSeconds`) + 1 star (`0` Sirens triggered), grants `clearCoinReward` (`20–100` coins), unlocks the next level (`HighestUnlockedLevel`), submits run score to `OnlineLeaderboardService`, and saves coins, kills, unlocked weapons, upgrade tiers, stars, best times, settings, and player name safely via `SaveManager.cs` with clamped fallbacks against missing/corrupt keys.
- **Scripts / Prefabs / Scenes:** `SaveManager.cs`, `LevelManager.cs`, `LVL_01..10.asset`.
- **Current status:** **WORKING**
- **Problems or limitations:** Uses unencrypted local `PlayerPrefs` (appropriate for semester project scope, not tamper-proof).

### 8.2 Upgrade Shop & ScriptableObject Upgrades
- **Feature name:** Campus Upgrade Shop (`[B]` / `[E]` Station)
- **Description:** Verified live in Play Mode: purchasing `UPG_01_Damage` deducted `60` coins (`369 → 309`) and persisted `damage = 1` in `SaveManager`. All 4 ScriptableObject upgrades (`UPG_01_Damage +20%/lvl`, `UPG_02_Health +20 HP/lvl`, `UPG_03_Speed +0.45 m/s/lvl`, `UPG_04_FireRate +15%/lvl`; max level `5`, cost scales `×1.5`) apply immediately to player stats. Weapon unlock rows in the shop respect `minUnlockLevel` (`LVL 2+` for SMG, `LVL 3+` for Rifle) so players cannot bypass per-level weapon caps.
- **Scripts / Prefabs / Scenes:** `ShopUIController.cs`, `EconomyManager.cs`, `UpgradeData.cs`, `UPG_01..04.asset`.
- **Current status:** **WORKING**
- **Problems or limitations:** Opening Shop pauses `Time.timeScale = 0f` cleanly; weapon stats themselves are upgraded globally via the 4 stat upgrades rather than per-weapon attachment trees.

---

## 9. UI, Audio, and Visual Effects

### 9.1 User Interface & Game Flow
- **Feature name:** Full Screen Suite & Tactical FPS HUD
- **Description:**
  - **Main Menu (`MainMenuController.cs`):** Custom haunted campus signpost artwork with `LEVELS`, `PLAY`, `SETTINGS`, `QUIT`, plus `LEADERBOARD` and `CREDITS` overlays (`23` verified UI buttons).
  - **Settings (`SettingsUIController.cs`):** 4-tab horror-styled modal (`GAMEPLAY`, `CONTROLS`, `AUDIO`, `VISUALS`) controlling Master/Music/SFX volume, Mouse Sensitivity, FOV, Headbob, and Reset.
  - **Gameplay HUD (`PrototypeHUD.cs`):** Top-left Objective Card + Quiet Zone badge; Top-center rotating Compass + Exit distance (`EXIT X m`), Siren Alert Banner, and Boss Proctor Health Bar (`HUD_BossBar`); Top-right Coins & Kills pills; Center Crosshair + White/Gold Hitmarker X + Full-screen Red Damage Vignette + 4 Directional Hit Arrows; Bottom-left 10-segment Health Bar + Status + Stamina Bar; Bottom-center 20-segment Noise EQ Bar (`SILENT/QUIET/LOUD/ALERT`); Bottom-right 4-tab Weapon Card with live Ammo readout (`MELEE ∞` / `12 / 48` / `RELOADING...`), Damage/Noise/Mode line, Decoy cooldown, and Flashlight status; Floating Toasts (including 1 unique *Zombieland*-inspired survival rule tip per level) & `[TAB]` Controls overlay.
  - **Pause, Victory & Defeat (`PauseMenuController.cs`, `PrototypeHUD.cs`):** Full pause flow (Resume, Settings, Shop, Restart, Main Menu), Victory summary (Stars, Clear Time, Coins, Next Level / Replay), and Game Over (`[R]` Restart).
- **Scripts / Prefabs / Scenes:** `MainMenuController.cs`, `SettingsUIController.cs`, `PauseMenuController.cs`, `ShopUIController.cs`, `PrototypeHUD.cs`.
- **Current status:** **WORKING**
- **Problems or limitations:** Uses Unity legacy `UI.Text` with `LegacyRuntime.ttf` (readable and functional at 1920×1080 `ScaleWithScreenSize`, though TextMeshPro SDF fonts would be sharper at 4K). No dedicated interactive tutorial level (onboarding relies on Level 1's Dorm 101 opening, `[E]` door prompt, survival rule toasts, and `[TAB]` Controls overlay).

### 9.2 Audio System
- **Feature name:** Procedural SFX Synthesizer & Dark Ambient Music
- **Description:** `AudioManager.cs` (`DontDestroyOnLoad`) plays synthesized dark horror ambient music (`MusicVolume`) and UI/pickup clicks (`SfxVolume`). `ProceduralSfx.cs` generates cached runtime `AudioClip`s for gunshots (pitched per weapon), Cricket Bat impact, dry-fire click, reload start/finish, headshot pop, organic zombie snarls/groans/footsteps, surface-aware player footsteps (Carpet/Wood/Tile), player hurt/death, door creaks, Campus Siren wail, Boss Ground Slam, and Coin/Medkit/Fuse/Ammo pickups. Every gameplay sound multiplies by `SaveManager.SfxVolume`.
- **Scripts / Prefabs / Scenes:** `AudioManager.cs`, `ProceduralSfx.cs`.
- **Current status:** **WORKING**
- **Problems or limitations:** Relies on procedural/synthesized `AudioClip`s rather than studio-recorded `.wav`/`.ogg` Foley libraries (though all `WeaponData.fireClip` slots support drop-in studio clips without code changes).

### 9.3 Visual Effects, Lighting & Post-Processing
- **Feature name:** URP Nighttime Atmosphere, Post-Processing & Pooled Combat VFX
- **Description:** All 10 campaign scenes use tuned flat ambient lighting, exponential night fog, exterior moonlit streetlamp dioramas outside every window, and a valid `Global Volume` (`Volume_NightCampus.asset` with **4 active URP overrides**: `Tonemapping [ACES]`, `Bloom`, `Vignette`, `ColorAdjustments`). Combat VFX are pooled via `PoolManager` (`HitSparkVFX.cs`): `BloodImpactVFX` (crimson droplets on zombie hits), `HitSparkVFX` (sparks on wall hits), `MuzzleFlashVFX` + dynamic muzzle point light, `BossShockwaveVFX` (radial shockwave burst), and fast warm-amber `TrailRenderer` bullet tracers on `Projectile.prefab`.
- **Scripts / Prefabs / Scenes:** `Volume_NightCampus.asset`, `HitSparkVFX.cs`, `Prefabs/VFX/*.prefab`, `Projectile.prefab`.
- **Current status:** **WORKING**
- **Problems or limitations:** No persistent bullet-hole decals on walls or blood decals on floors; shadows are intentionally limited to `2` lights per scene (Directional Moon + Player Flashlight) to maintain zero URP shadow-atlas warnings and sub-2ms render times.

---

## 10. Technical Architecture

- **Namespace & Script Organization (`51` C# files in `Assets/_Project/Scripts/`):**
  - `SilentSemester.Core`: `LevelManager`, `LevelData`, `LevelExitZone`
  - `SilentSemester.Player`: `FirstPersonController` (+ legacy `PlayerMovement`)
  - `SilentSemester.Combat`: `FirstPersonWeapon`, `WeaponData`, `Projectile`, `Health`, `HitSparkVFX`, `AlarmClockDecoy` (+ legacy `AutoWeapon`)
  - `SilentSemester.Enemies` / `.FSM`: `EnemyController`, `EnemyData`, `ZombieHitbox`, `EnemyStateMachine`, `EnemyStates`, `IEnemyState` (+ legacy `ZombieAI`)
  - `SilentSemester.Environment`: `InteractiveDoor`, `SSBobber`, `SSRotator`, `SSLightFlicker`
  - `SilentSemester.Systems` / `.Economy` / `.Pooling` / `.Persistence` / `.Online`: `NoiseSystem`, `SirenSystem`, `QuietZone`, `AudioManager`, `ProceduralSfx`, `EconomyManager`, `PickupItem`, `UpgradeData`, `UpgradeStationTrigger`, `PoolManager`, `IPoolable`, `SaveManager`, `OnlineLeaderboardService`
  - `SilentSemester.UI`: `MainMenuController`, `PrototypeHUD`, `ShopUIController`, `PauseMenuController`, `SettingsUIController`
  - `SilentSemester.EditorTools`: `SilentSemesterLevelBuilder` + 4 asset import tools
- **ScriptableObjects:** `4` `WeaponData`, `4` `EnemyData`, `4` `UpgradeData`, `10` `LevelData` (`22` total data assets).
- **Object Pooling:** `PoolManager.cs` (`IPoolable`) prewarms and recycles Walkers, Runners, Screamers, Projectiles, Blood VFX, Hit Sparks, Muzzle Flashes, Boss Shockwaves, Decoys, Coins, and Ammo Boxes.
- **Physics & Colliders:** `CharacterController` on Player; `NavMeshAgent` + body `CapsuleCollider` + head `SphereCollider` (`ZombieHitbox`) on all 4 Zombies; non-kinematic `Rigidbody` on `AlarmClockDecoy`; trigger colliders on Pickups, QuietZone, UpgradeStation, and LevelExitZone; per-tile floor + outer perimeter `BoxCollider`s on all 10 maps.
- **Performance & Profiler:** Previously verified on Level 10 Boss Arena (`DrawCalls 2669 → 881`, `SetPass 109 → 49`, `Triangles 1.93M → 591K`, `MainThread 3.01ms → 1.87ms`, `0` URP shadow-atlas warnings, zero-GC `EnemyController.ActiveEnemies` registry, static batching on all modular architecture).
- **Online Feature (`OnlineLeaderboardService.cs`):** Uses `UnityWebRequest` supporting both REST `{"entries":[...]}` and Firebase RTDB keyed-object JSON with automatic `PlayerPrefs` offline fallback. Currently `restEndpointUrl` is intentionally blank (no hardcoded credentials), so it runs cleanly in Offline Fallback mode until a Firebase RTDB URL is pasted into the Inspector.
- **Errors / Warnings:** `0` C# compile errors (`CompileFailed = False`), `0` missing scripts across all 10 campaign levels and `MainMenu`, standalone Windows 64-bit build succeeds cleanly (`Build Finished, Result: Success`).

---

## 11. Bugs and Incomplete Features

No game-breaking (`BROKEN`) bugs remain in the 10-level playable campaign or standalone `.exe`. The following minor limitations / partially complete areas exist:

1. **Online Leaderboard Endpoint Unconfigured (`PARTIALLY WORKING`):** `OnlineLeaderboardService.restEndpointUrl` is empty by default (by design, to avoid invented credentials). Until pointed at a live Firebase Realtime Database URL, the leaderboard displays local `PlayerPrefs` scores with an offline fallback status banner.
2. **Legacy Unused Files Still on Disk:** 4 obsolete 5-area scenes (`Level_02_Cafeteria.unity`, `Level_03_Library.unity`, `Level_04_ComputerLab.unity`, `Level_05_Auditorium.unity`), `Prototype_Corridor.unity` (still enabled at Build Index 11 in `EditorBuildSettings`, though excluded from the `.exe`), and legacy scripts (`PlayerMovement.cs`, `AutoWeapon.cs`, `ZombieAI.cs`, `ExternalHelpers/SS*.cs`) remain in the repo and could confuse someone inspecting the folders if not archived.
3. **Audio Uses Synthesized Procedural Clips:** While every gameplay action has distinct, volume-controlled audio, studio-recorded `.wav`/`.ogg` SFX and music tracks have not been imported yet.
4. **Boss Special Attack Visual Telegraphs:** Boss Charge (`P2+`) and Ground Slam (`P3`) communicate warnings via HUD toast banners, roar SFX, and animation/movement pauses, but lack projected floor danger-zone rings/decals.
5. **Cricket Bat Animation:** Uses the `AOC_Pistol` arms hold with a procedural `LateUpdate` forearm swing rather than a dedicated Blender melee swing animation clip.

---

## 12. Features That Are Completely Missing

The following features are **NOT IMPLEMENTED** in the current project:
1. **Jumping / Mantling** (intentionally omitted to protect NavMesh balance on tabletops/counters).
2. **Aim-Down-Sights (ADS / Right-Click Zoom)** and scope overlays.
3. **Wall Bullet-Hole Decals, Floor Blood Decals & Ragdoll Physics / Dismemberment.**
4. **Physical Shell Ejection & Dropped Magazine Physics.**
5. **Consumable Decoy / Grenade Inventory** (Alarm-Clock Decoy uses a `10s` recharge cooldown instead).
6. **In-Shop Ammo Purchase Option** (ammo is replenished exclusively via level Ammo Crates and 38% zombie drops).
7. **Mid-Level Checkpoints / Mid-Run Save-State Resume** (saves persist between levels, not mid-wave coordinates).
8. **Android APK Build & Mobile Touch / Virtual Joystick Controls.**
9. **True Online Multiplayer / Co-op** (online scope is leaderboard only, matching CG223 requirements).
10. **TextMeshPro (TMP) Typography Across Gameplay HUD** (currently uses crisp uGUI `Text`).

---

## 13. Overall Prototype Completion Assessment

| Assessment Area | Rating | Summary |
| :--- | :---: | :--- |
| **Core Gameplay Loop & Noise/Siren Twist** | **98%** | Fully functional, tested live, and faithful to the GDD across all 10 levels. |
| **FPS Combat, Arms & Weapons** | **92%** | All 4 weapons visibly held in rigged `SK_FP_Arms`, finite ammo/reload, `2×` headshots, knockback, hitmarkers, tracers, blood & muzzle flash VFX all working. |
| **Zombie AI, NavMesh & Boss Proctor** | **94%** | All 4 archetypes, modular FSM, free roaming, `NavMeshLink` doors, Boss HUD Bar, Charge & Ground Slam phases all verified in Play Mode. |
| **Levels, Environment & Visual Polish** | **93%** | 10 genuinely distinct multi-room scenes, exterior night campus vistas, valid URP ACES/Bloom/Vignette post-processing, `0` missing scripts, `0` shadow warnings. |
| **UI, Persistence, Audio & Delivery** | **91%** | Complete screen suite, `PlayerPrefs` save/load, full SFX slider routing, Profiler optimization documented, standalone Win64 `.exe` built cleanly. |

**Overall Completion Verdict: ~94% — Production-Ready Semester Release (Polished Playable Game).**  
The project has progressed far beyond an early prototype into a complete, stable, playable 10-level 3D FPS ready for university submission and viva demonstration. Any further work is strictly optional polish (e.g., connecting a live Firebase RTDB URL for cloud leaderboards, importing studio `.wav` SFX, adding ADS zoom or Boss floor-decal warnings, or archiving the 4 unused legacy scenes).
