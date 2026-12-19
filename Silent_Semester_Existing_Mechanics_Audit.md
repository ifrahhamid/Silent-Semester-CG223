# SILENT SEMESTER — COMPLETE EXISTING GAME MECHANICS AUDIT

- **Project Path:** `D:\unityprojects\SemesterprojectGP`
- **Unity Version:** `6000.3.24f1` (URP `17.3.0`, Cinemachine `3.1.8`, AI Navigation `2.0.14`, Input System `1.20.0`, uGUI `2.0.0`)
- **Audit Mode:** Strictly Read-Only Inspection + Live Play Mode Functional Testing (zero files modified, deleted, or rebuilt)
- **Status Legend:**
  - **WORKING** — Implemented and verified live in Play Mode.
  - **PARTIALLY WORKING** — Implemented, but incomplete, inconsistent, or has documented caveats.
  - **BROKEN** — Exists, but fails to function as intended.
  - **NOT IMPLEMENTED** — No functional implementation exists in the active gameplay project.
  - **NOT TESTED** — Cannot be verified directly in this audit session.

---

## 1. Game Overview

**Silent Semester** is a 3D first-person zombie survival horror game set across an abandoned university campus at night. The current project has progressed well beyond a greybox prototype into a playable 10-level build (plus a standalone Windows 64-bit executable at `Builds/SilentSemester_Win64/SilentSemester.exe`).

The player starts inside Hostel Dorm 101 holding a silent **Cricket Bat**, opens the door (`[E]`), fights roaming zombies across 10 separate campus scenes, manages the **Campus Noise Meter (0–100)** to avoid triggering the **Campus Siren** (which spawns 6 fast Runners), collects coins/medkits/fuses, upgrades stats in an in-game shop, unlocks stronger firearms through kills, and confronts **The Proctor** boss in Level 10.

At the same time, this audit reveals several important polish gaps, legacy leftovers, and missing FPS features (such as finite ammo/reloading, first-person animated hands/arms, jumping/crouching, player footsteps, damage screen vignette, blood VFX, and live backend leaderboard configuration) that are documented transparently below.

---

## 2. Complete List of Existing Mechanics

| Category | Feature Name | Status | Primary Script / Prefab / Scene |
| :--- | :--- | :---: | :--- |
| **Player** | WASD / Arrow Walking & Sprinting + Stamina | **WORKING** | `FirstPersonController.cs`, `Player_FPS.prefab` |
| **Player** | First-Person Mouse Look & Cinemachine 3 Follow | **WORKING** | `FirstPersonController.cs`, `CM_FirstPersonCamera` |
| **Player** | Camera Headbob & FOV / Sensitivity Settings | **WORKING** | `FirstPersonController.cs`, `SettingsUIController.cs` |
| **Player** | Fall-Recovery Safety Net (`Y < -1.5m`) | **WORKING** | `FirstPersonController.cs` |
| **Player** | Player Health, Damage, Death & Restart | **WORKING** | `Health.cs`, `PrototypeHUD.cs` |
| **Player** | Jumping, Crouching, Weapon Sway | **NOT IMPLEMENTED** | — |
| **Player** | First-Person Arms / Player Animations | **NOT IMPLEMENTED** | Unused `AC_Player_FP.controller` & `AC_FP_Weapons.controller` on disk |
| **Player** | Interactive Doors (`PassableRoomDoor`, `[E]` Spawn Door, `LevelExitDoor`, `LockedExteriorDoor`) | **WORKING** | `InteractiveDoor.cs` |
| **Player** | Flashlight Toggle (`[F]`) | **WORKING** | `FirstPersonWeapon.cs`, `Player_FPS.prefab` |
| **Combat** | Cricket Bat Silent Melee (`[1]`, `1.45m` reach, `0` noise) | **WORKING** | `FirstPersonWeapon.cs`, `WPN_02_CricketBat.asset` |
| **Combat** | Campus Pistol (`[2]`), Micro SMG (`[3]`), Assault Rifle (`[4]`) | **WORKING** | `FirstPersonWeapon.cs`, `Projectile.cs`, `WPN_01/03/04.asset` |
| **Combat** | Weapon Switching (`1–4` / Scroll) & Level-Tier Gating | **WORKING** | `FirstPersonWeapon.cs`, `EconomyManager.cs` |
| **Combat** | Pooled Projectiles, Muzzle Flash, Recoil Kick, Cinemachine Shake | **WORKING** | `FirstPersonWeapon.cs`, `Projectile.cs`, `HitSparkVFX.cs` |
| **Combat** | Finite Ammo, Magazines, Reloading, ADS, Ground Weapon Pickups | **NOT IMPLEMENTED** | Infinite ammo; no reload input |
| **AI** | 4 Zombie Archetypes (`Walker`, `Runner`, `Screamer`, `ProctorBoss`) | **WORKING** | `EnemyController.cs`, `EnemyData.cs`, `ENEMY_01..04.asset` |
| **AI** | Modular 7-State FSM (`Idle`, `Patrol`, `Investigate`, `Chase`, `Attack`, `Scream`, `Dead`) | **WORKING** | `EnemyStateMachine.cs`, `EnemyStates.cs` |
| **AI** | Continuous NavMesh Roaming + Cross-Room `NavMeshLink` Traversal | **WORKING** | `EnemyStates.cs`, `SilentSemesterLevelBuilder.cs` |
| **AI** | Zombie Humanoid Animator Controllers (4–6 States Each) | **WORKING** | `AC_Zombie_{Walker,Runner,Screamer,Proctor}.controller` |
| **AI** | Boss Proctor 3-Phase Scaling & Noise-Linked Speed | **WORKING** | `EnemyController.cs`, `ENEMY_04_ProctorBoss.asset` |
| **AI** | Hit Stagger / Physical Knockback on Zombies | **PARTIALLY WORKING** | Plays `Hit` anim trigger only; no velocity knockback or movement stun |
| **Noise** | Noise Meter (`0–100`), Gunshot Noise, `6/s` Decay | **WORKING** | `NoiseSystem.cs` |
| **Noise** | Quiet Zone (`2×` Decay = `12/s`) | **WORKING** | `QuietZone.cs`, `NoiseSystem.cs` |
| **Noise** | Campus Siren (`100→50`, Spawns 6 Runners, Red Lights, Alarm) | **PARTIALLY WORKING** | `SirenSystem.cs` (no wall siren light prop in L5/L7; spawns at `EnemySpawnPoints`) |
| **Noise** | Alarm-Clock Decoy (`[G]` `Rigidbody` Throw & Zombie Lure) | **WORKING** | `AlarmClockDecoy.cs`, `FirstPersonWeapon.cs` |
| **Levels** | 10 Distinct Campus Scenes (`Level_01` – `Level_10`) + Night Exterior Vistas | **WORKING** | `Assets/_Project/Scenes/Levels/Level_01..10_*.unity` |
| **Levels** | Wave Spawning, Fuse Objectives (L7/L8), Boss Objective (L10), Exit Trigger | **WORKING** | `LevelManager.cs`, `LevelExitZone.cs`, `LVL_01..10.asset` |
| **Progression** | Coins, Medkits, Fuses, 4 ScriptableObject Shop Upgrades, `PlayerPrefs` Save | **WORKING** | `EconomyManager.cs`, `SaveManager.cs`, `UpgradeData.cs`, `ShopUIController.cs` |
| **Progression** | Shop Weapon Unlock vs Level-Tier Gating Sync | **PARTIALLY WORKING** | Shop allows buying SMG/Rifle early on L1/L2 even though `CanEquip` locks them until L2/L3 |
| **UI** | Main Menu, Level Select (1–10), Tactical HUD, Pause, Shop, Victory, Game Over, Credits | **WORKING** | `MainMenuController.cs`, `PrototypeHUD.cs`, `PauseMenuController.cs`, `ShopUIController.cs` |
| **UI** | 4-Tab Settings Menu (`Gameplay`, `Controls`, `Audio`, `Visuals`) | **PARTIALLY WORKING** | `SettingsUIController.cs` (Subtitles toggle has no subtitle display; SFX slider does not scale world SFX; Controls tab read-only) |
| **Audio/VFX** | Procedural Weapons, Zombies, Siren, Decoy, Night Wind Ambience | **WORKING** | `ProceduralSfx.cs`, `AudioManager.cs` |
| **Audio/VFX** | Player Footsteps, Damage Screen Flash/Vignette, Blood Particles | **NOT IMPLEMENTED** | — |
| **Online** | Online Leaderboard (`UnityWebRequest`) + Offline `PlayerPrefs` Fallback | **PARTIALLY WORKING** | `OnlineLeaderboardService.cs` (offline fallback verified; `restEndpointUrl` blank so live cloud sync is unconfigured) |
| **Tech** | Object Pooling (`PoolManager`) & Zero-GC `ActiveEnemies` Registry | **WORKING** | `PoolManager.cs`, `IPoolable.cs`, `EnemyController.cs` |

---

## 3. Player Systems

### 3.1 Movement, Sprinting & Stamina
- **How it works:** Uses Unity's `CharacterController` (`height = 1.8m`, `radius = 0.35m`, `stepOffset = 0.35m`, `slopeLimit = 45°`) driven by a self-contained New Input System `InputAction` (`WASD` + Arrow keys). Walking speed is `4.2 m/s`, sprinting (`Left Shift` while moving forward) is `6.5 m/s`, plus Shop Speed upgrade bonus (`+0.45 m/s` per tier). Stamina ranges `0..1`, drains at `0.28/s` while sprinting, regenerates at `0.22/s` when not sprinting, and requires `> 0.05` to sprint. Gravity is `-20 m/s²`. A fall-recovery safety net teleports the player back to `_lastSafeGroundedPos` if `Y < -1.5m`.
- **Responsible:** `Assets/_Project/Scripts/Player/FirstPersonController.cs`, `Assets/_Project/Prefabs/Player/Player_FPS.prefab`.
- **Status:** **WORKING**
- **Problems / Limitations:** No jumping, no crouching, no sliding/dodging, and no footstep sounds or movement-generated noise.

### 3.2 First-Person Camera, Mouse Look & Headbob
- **How it works:** Mouse delta rotates the player root horizontally (yaw) and `CameraPivot` (`Y = 1.62m`) vertically (`±80°` pitch). `CM_FirstPersonCamera` (`CinemachineCamera`) tracks `CameraPivot` via `CinemachineHardLockToTarget`, `CinemachineRotateWithFollowTarget`, and `CinemachineImpulseListener` (`Gain = 1.0`). Sinusoidal vertical headbob (`freq = 9`, `amp = 0.04`, `1.35×` while sprinting) is toggleable via Settings. Mouse sensitivity (`0.03–0.6`, default `0.14`) and FOV (`55°–90°`, default `68°`) load from `SaveManager`. Cursor locks on start, unlocks on `Esc` or death, and re-locks on left-click.
- **Responsible:** `FirstPersonController.cs`, `SilentSemesterLevelBuilder.cs` (`SetupFpsCamera`).
- **Status:** **WORKING**
- **Problems / Limitations:** No mouse-lag weapon sway; no camera lean or tilt on strafing.

### 3.3 Player Health, Damage, Death & Respawn
- **How it works:** `Health` component (`maxHealth = 100`, increased `+20/level` by Max Health upgrade) exposes `TakeDamage`, `Heal`, `SetMaxHealth`, and C# events `OnHealthChanged`, `OnDamaged`, `OnDied`. On death, `FirstPersonController` unlocks the cursor and stops movement; `PrototypeHUD` hides the crosshair and opens `GameOver_Panel` with a `RESTART (R)` button (or `[R]` key) that reloads the active scene with `Time.timeScale = 1f`.
- **Responsible:** `Assets/_Project/Scripts/Combat/Health.cs`, `FirstPersonController.cs`, `PrototypeHUD.cs`.
- **Status:** **WORKING**
- **Problems / Limitations:** No player damage sound, no hit-direction indicator, no red screen flash/vignette when hit, no invulnerability frames (i-frames) if surrounded by multiple zombies, and no mid-level checkpointing (death restarts the entire level).

### 3.4 Player Animations
- **How it works:** `Player_FPS.prefab` has **no `Animator` component and no first-person arms mesh attached**. Instead, `FirstPersonWeapon` instantiates the bare 3D weapon prefab under `CameraPivot/WeaponHolder` and applies procedural Z-kickback (firearms) or X-axis rotation tilt (Cricket Bat). Imported assets `AC_Player_FP.controller`, `AC_Player_TP.controller`, `AC_FP_Weapons.controller`, `SK_Player_FP_Arms.fbx`, and `SSPlayerAnimDriver.cs` exist in `Assets/_Project/Art/` and `Scripts/ExternalHelpers/`, but are completely unwired.
- **Responsible:** `FirstPersonWeapon.cs` (procedural); unused assets under `Assets/_Project/Art/Characters/PlayerAnimations/` and `Assets/_Project/Art/Weapons/Shared/`.
- **Status:** **NOT IMPLEMENTED** (animated player/FP hands); **WORKING** (procedural weapon recoil/bat swing).
- **Problems / Limitations:** Weapons float without visible player hands holding them, and all 24 imported FP weapon/arm animation clips are unused.

### 3.5 World Interactions (Doors, Pickups, Upgrade Station, Flashlight)
- **How it works:**
  - **Doors (`InteractiveDoor.cs`):** 3 modes — `PassableRoomDoor` (auto-opens at `1.75m` for player/zombies, or requires `[E]` at `2.15m` on Level 1 Dorm 101 & Level 3 Staff Entry spawn doors), `LevelExitDoor` (locked until `LevelManager.IsObjectiveReadyForExit()`, then swings open), and `LockedExteriorDoor` (permanently closed). Disables door leaf colliders while swinging open.
  - **Pickups (`PickupItem.cs`):** Trigger-based `OnTriggerEnter` for Coins (with `2.4m` magnetic pull at `7.5 m/s`), Health Medkits (`+25 HP`), and Computer Lab Fuses (`NotifyFuseCollected`).
  - **Upgrade Station (`UpgradeStationTrigger.cs`):** Trigger zone shows `[E] OPEN UPGRADE SHOP` pill and toggles shop on `[E]`.
  - **Flashlight:** `[F]` toggles `CameraPivot/Flashlight` (`Spot`, `intensity = 6.5`, `range = 20m`, `inner = 32°`, `outer = 58°`, Soft shadows).
- **Responsible:** `InteractiveDoor.cs`, `PickupItem.cs`, `UpgradeStationTrigger.cs`, `FirstPersonWeapon.cs`.
- **Status:** **WORKING**
- **Problems / Limitations:** No key-press prompt icon on non-spawn doors; `[E]` on spawn doors shows a transient toast rather than a persistent contextual prompt pill; `Level_01_HostelCorridor` has `11` medkit `PickupItem` components (some overlapping decorative medkit triggers inside dorm rooms).

---

## 4. Weapon and Combat Systems

### 4.1 Implemented Weapons Table

| Slot | Weapon Name (`weaponId`) | Asset | Kind | Damage | Fire Rate | Range | Spread / Radius | Noise / Shot | Hearing Radius | Unlock Rule | Viewmodel |
| :-: | :--- | :--- | :--- | :-: | :-: | :-: | :-: | :-: | :-: | :--- | :--- |
| **1** | **Cricket Bat** (`cricket_bat`) | `WPN_02_CricketBat.asset` | Melee | `25` | `1.65/s` | `1.45m` | `0.30m` radius | `0` (Silent) | `0m` | Starter (Default) | `PF_SM_Weapon_CricketBat` |
| **2** | **Campus Pistol** (`pistol`) | `WPN_01_Pistol.asset` | Firearm | `10` | `2.5/s` | `60m` | `0.4°` | `+2` | `7.5m` | 2 kills (or 35c Shop) | `SK_Pistol` |
| **3** | **Micro SMG** (`micro_smg`) | `WPN_03_MicroSMG.asset` | Firearm | `8` | `6.0/s` | `45m` | `2.2°` | `+3` | `9.5m` | 6 kills & Level ≥ 2 (or 150c Shop) | `SK_MicroSMG` |
| **4** | **Assault Rifle** (`assault_rifle`) | `WPN_04_AssaultRifle.asset` | Firearm | `18` | `4.0/s` | `75m` | `0.9°` | `+5` | `12.0m` | 12 kills & Level ≥ 3 (or 300c Shop) | `SK_AssaultRifle` |

### 4.2 Shooting Mechanics, Hit Detection & Projectiles
- **How it works:** Holding Left Mouse Button (`isPressed`) fires continuously at `fireRate * _fireRateMultiplier` (so even the Pistol auto-fires if LMB is held, despite its HUD label saying `SEMI`). `PerformFirearmShot()` raycasts from screen center (`0.5, 0.5`) against `hitLayers` (`Environment` + `Enemy`), calculates aim direction from `MuzzlePoint` to hit point, applies random `spreadDegrees`, and spawns a pooled `Projectile` (`speed = 34 m/s`, `lifetime = 2s`). Each frame `Projectile.Update()` performs a segment raycast (`speed * deltaTime`) so bullets never tunnel, deals `damage * _damageMultiplier` via `Health.TakeDamage()`, spawns pooled `HitSparkVFX`, and returns to `PoolManager`.
- **Responsible:** `FirstPersonWeapon.cs`, `Projectile.cs`, `HitSparkVFX.cs`, `PoolManager.cs`.
- **Status:** **WORKING**
- **Problems / Limitations:**
  - **No headshots / critical hit zones:** All zombies use a single `CapsuleCollider`, so headshots deal identical damage to body shots.
  - **Pistol fires full-auto if LMB is held** because `HandleFireInput` uses `Mouse.current.leftButton.isPressed` for all weapons rather than `wasPressedThisFrame` for semi-auto.

### 4.3 Melee Combat (Cricket Bat)
- **How it works:** `PerformMeleeSwing()` tilts `WeaponHolder` (`_swingOffsetAngle = 58°` returning smoothly via `Lerp`), plays procedural whoosh SFX, and runs a `Physics.SphereCast(ray, 0.30f, out hit, 1.45f, enemyLayer)`. Deals `25 * _damageMultiplier` damage (1-shots `20 HP` Walkers), spawns `HitSparkVFX`, and generates **0 noise** (verified live: `NoiseBefore=0.0 → NoiseAfter=0.0`).
- **Responsible:** `FirstPersonWeapon.cs`, `WPN_02_CricketBat.asset`.
- **Status:** **WORKING**
- **Problems / Limitations:** Only hits a single target (`SphereCast` rather than `SphereCastAll`), has no dedicated meaty wooden-bat impact sound distinct from the air whoosh, and swings immediately on click with no animation wind-up.

### 4.4 Weapon Switching, Recoil, Muzzle Flash & Audio
- **How it works:** Keys `1–4` or mouse scroll wheel switch between weapons permitted by `IsWeaponAvailableInCurrentLevel(index)` (Level 1 caps at slots 1–2; Level 2 caps at slots 1–3; Level 3+ allows all 4). Newly unlocked weapons auto-equip via `EconomyManager.OnWeaponUnlocked`. Each shot triggers `CinemachineImpulseSource` shake (`0.11–0.24`), `WeaponHolder` Z-axis kickback (`0.045–0.085`), a `0.045s` `MuzzleFlashLight` point light tinted by `muzzleColor`, crosshair scale pulse (`1.45×`), and procedural gunshot audio (`ProceduralSfx.GetGunshot`).
- **Responsible:** `FirstPersonWeapon.cs`, `ProceduralSfx.cs`.
- **Status:** **WORKING**
- **Problems / Limitations:** No 3D muzzle flash mesh/particle cone (light flash only); no shell casings; no equip/unequip transition animation (instant mesh swap).

### 4.5 Ammunition, Reloading & Ground Weapon Pickups
- **How it works:** Not implemented. `WeaponData` has no magazine size, reserve ammo, or reload duration fields. Firearms fire indefinitely without reloading. `SSWeaponPickup.cs` exists in `Scripts/ExternalHelpers/` but is not used in any scene.
- **Status:** **NOT IMPLEMENTED**

---

## 5. Zombie AI and Enemy Systems

### 5.1 Implemented Enemy Archetypes

| Enemy | ScriptableObject & Prefab | HP | Chase Speed | Patrol Speed | Sight Range | Attack Damage | Attack Range / Impact Delay / Cooldown | Coin Reward | Special Behavior |
| :--- | :--- | :-: | :-: | :-: | :-: | :-: | :--- | :-: | :--- |
| **Walker** | `ENEMY_01_Walker.asset`, `Enemy_Walker.prefab` | `20` | `1.55 m/s` | `1.05 m/s` | `5.2m` | `10` | `1.9m` / `0.42s` / `1.25s` | `2` | Free-roaming standard undead |
| **Runner** | `ENEMY_02_Runner.asset`, `Enemy_Runner.prefab` | `12` | `3.00 m/s` | `1.45 m/s` | `6.5m` | `12` | `1.85m` / `0.34s` / `0.95s` | `3` | Fast sprinter; spawned in packs of 6 by Siren |
| **Screamer** | `ENEMY_03_Screamer.asset`, `Enemy_Screamer.prefab` | `15` | `0 m/s` | `0 m/s` | `16.0m` | `0` | Stationary scream (`2.6s` interval) | `5` | Emits `+4 noise/sec` continuously while alive |
| **The Proctor (Boss)** | `ENEMY_04_ProctorBoss.asset`, `Enemy_ProctorBoss.prefab` | `450` | `1.75 m/s` base | `1.00 m/s` | `20.0m` | `18` (`24.3` P3) | `2.35m` / `0.48s` / `1.35s` | `50` | Speed scales `base * (1 + noise/100) * phase`; Phase 2 (`≤66%` HP, `1.2×`), Phase 3 (`≤33%` HP, `1.4×`, faster attacks & `1.35×` dmg), `+15` noise burst on phase change |

### 5.2 FSM Architecture & Detection
- **How it works:** Zero-GC pre-allocated 7-state FSM (`EnemyStateMachine` + `IEnemyState`):
  - `IdleState`: Waits `idleWaitSeconds`, checks sight / Screamer trigger, transitions to `PatrolState`.
  - `PatrolState`: Active immediately on spawn for Walkers/Runners; continuously picks random `NavMesh.SamplePosition` destinations up to `12–14m` from current position across corridors and through `NavMeshLink` room doors, playing occasional 3D ambient groans (`7–14s`).
  - `InvestigateState`: Triggered by Alarm-Clock Decoy (`NoiseSystem.OnDecoyEmitted`), runs to decoy position for `duration`.
  - `ChaseState`: Plays throttled aggro snarl (`1.2s` global cooldown), repaths to player every `0.15s`. Non-boss zombies de-aggro back to `PatrolState` if player exceeds `sightRange * 1.9` out of sight.
  - `AttackState`: Stops movement, faces player (`12 rad/s`), triggers `Attack` animation + growl SFX, deals damage at `attackImpactDelay` if player remains within `attackRange + 0.6m` + hit impact SFX.
  - `ScreamState` (Screamer only): Stationary, faces player, continuously calls `NoiseSystem.AddContinuousNoise(4 * dt)`, plays `Scream` animation & wail SFX every `2.6s`.
  - `DeadState`: Disables `NavMeshAgent` & `Collider`, sets `Dead = true` on Animator, fires `OnAnyEnemyKilled` (drops pooled coin, increments kills), returns to `PoolManager` after `deathDespawnDelay` (`2.5–4.0s`).
- **Detection (`CanSeePlayer`):** Checks distance `<= sightRange`, raycasts against `Environment` layer (blocks sight through walls & closed doors!), allows 360° sense within `3.6m` unobstructed, and requires forward vision cone (`Dot >= 0.15`, ~162° total arc) beyond `3.6m`. Gunshots within `hearingRadius` force `Idle`/`Patrol` zombies into `ChaseState`.
- **Responsible:** `EnemyController.cs`, `EnemyStateMachine.cs`, `EnemyStates.cs`, `IEnemyState.cs`, `EnemyData.cs`.
- **Status:** **WORKING** (all states & Boss 3-phase speed scaling verified live in Play Mode).
- **Problems / Limitations:**
  - **No distinct boss attack patterns beyond stat scaling:** The Proctor has 3 phases with speed, attack speed, damage multipliers, and `+15` noise bursts, but uses the same single melee swing animation/attack rather than distinct ranged/AoE/charge attack patterns.
  - **No physical knockback or stagger stun:** Taking damage triggers the Animator `Hit` parameter, but does not interrupt movement or push the zombie backward.
  - **Basic surrounding behavior:** Zombies use randomized `NavMeshAgent.avoidancePriority` (`30–75`) so they spread moderately around doorways/halls rather than stacking on one point, but there is no tactical flanking/slot-reservation AI.

### 5.3 Zombie Animations & NavMesh Pathfinding
- **How it works:** All 4 zombie prefabs (`Enemy_Walker`, `Enemy_Runner`, `Enemy_Screamer`, `Enemy_ProctorBoss`) have rigged Humanoid `Animator` components with verified non-null animation clips:
  - `AC_Zombie_Walker`: `Idle`, `Walk`, `Attack`, `Hit`, `Death` (`Speed`, `Attack`, `Hit`, `Dead`).
  - `AC_Zombie_Runner`: `Idle`, `Walk`, `Run`, `Attack`, `Hit`, `Death`.
  - `AC_Zombie_Screamer`: `Idle`, `Scream`, `Hit`, `Death`.
  - `AC_Zombie_Proctor`: `Idle`, `Walk`, `Run`, `Attack`, `Hit`, `Death`.
  - Navigation uses baked `NavMeshSurface` (`PhysicsColliders` on `Environment` layer) plus bidirectional `NavMeshLink` bridges (`width = 0.85m`) across non-spawn interior room doorways. `EnemyController.InitializeRuntimeState()` calls `_agent.Warp()` on spawn.
- **Status:** **WORKING**
- **Problems / Limitations:** Level 1's Dorm 101 spawn door intentionally has no `NavMeshLink` (so zombies don't path into your room before you open it), meaning once you open Dorm 101, zombies can get stopped at Dorm 101's narrow `0.9m` doorframe threshold (`PathPartial` reported on L1 between Dorm 101 and corridor).

---

## 6. Noise and Siren System

### 6.1 Noise Generation, Accumulation & Decay
- **How it works:** `NoiseSystem` tracks `CurrentNoise` (`0..100`). Firearms call `NoiseSystem.AddNoise(noisePerShot, pos, hearingRadius)`: Pistol `+2`, Micro SMG `+3`, Assault Rifle `+5`. Screamers add `+4/sec` continuously via `AddContinuousNoise()`. Cricket Bat adds `0`. After `0.6s` (`decayDelay`) without new noise, `CurrentNoise` decays at `6/sec` (`12/sec` in Quiet Zones). On Level 1 (`sirenEnabled = false`), noise caps at `95` so the tutorial level cannot trigger the Siren.
- **Responsible:** `Assets/_Project/Scripts/Systems/NoiseSystem.cs`, `FirstPersonWeapon.cs`.
- **Status:** **WORKING** (verified live: normal decay `40→34` in 1s = `6.0/s`).

### 6.2 Quiet Zones
- **How it works:** `QuietZone` trigger volumes (`BoxCollider`, teal floor pad marker) exist in all 10 levels. Entering calls `NoiseSystem.EnterQuietZone()`, doubling decay rate (`2×` = `12/sec`) and displaying the `QUIET ZONE — 2x NOISE DECAY` HUD badge.
- **Responsible:** `Assets/_Project/Scripts/Systems/QuietZone.cs`, `NoiseSystem.cs`, `PrototypeHUD.cs`.
- **Status:** **WORKING** (verified live: `34.0→22.0` in 1s = exact `12.0/s`).

### 6.3 Campus Siren & 6-Runner Spawn
- **How it works:** When `sirenEnabled == true` and `CurrentNoise >= 100` (with `4s` retrigger cooldown), `NoiseSystem` resets `CurrentNoise` to `50` and fires `OnSirenTriggered`. `SirenSystem` activates all `LIGHT_Siren` lights in the scene, fires a `CinemachineImpulseSource` tremor (`0.35`), forces all active zombies to `ChaseState`, plays the siren klaxon loop for `10s`, displays the red HUD banner (`! CAMPUS SIREN TRIGGERED — 6 RUNNERS INCOMING !`), and spawns **6 fast Runners** (staggered `0.25s` apart) via `PoolManager` at the nearest `doorSpawnPoints` transform (`> 2.5m` from player).
- **Responsible:** `Assets/_Project/Scripts/Systems/SirenSystem.cs`, `NoiseSystem.cs`, `PrototypeHUD.cs`.
- **Status:** **PARTIALLY WORKING** (core logic verified live on Level 2: `IsActive=True`, `Noise` reset to `50`, `SpawnedRunners=6`, `ActiveEnemies 3→9`, `LitSirenLights=1`).
- **Problems / Limitations:**
  - `Level_05_Library` and `Level_07_ComputerLab` contain **`0` `PF_SM_Siren_Alarm` props** (`Sirens=0`), so Siren events in those 2 scenes lack rotating red wall lights (audio, banner, and 6-Runner spawn still work).
  - `doorSpawnPoints` is wired to the scene's general `EnemySpawnPoints` transforms rather than specifically physical doorway transforms.
  - Siren-spawned Runners add extra enemies to the scene; `LevelManager.IsObjectiveReadyForExit()` requires `CountLivingEnemies() == 0`, so Siren Runners must also be killed to exit, which can make `EnemiesKilledInLevel` exceed `TargetEnemyCount` on the HUD counter (e.g., `9/7 KILLED`).

### 6.4 Alarm-Clock Decoy (`[G]`)
- **How it works:** Pressing `[G]` (`10s` cooldown) spawns a pooled `AlarmClockDecoy` (`Rigidbody`) and launches it forward (`9.5 m/s` forward + `2.2 m/s` up + random torque). After `0.8s` arm delay, it flashes an amber light, plays procedural bell rings every `0.8s` for `6.0s`, and calls `NoiseSystem.EmitDecoyNoise(pos, 20f, 2.5f)` without raising the Noise Meter. Non-Screamer zombies within `20m` enter `InvestigateState` and walk to the decoy.
- **Responsible:** `Assets/_Project/Scripts/Combat/AlarmClockDecoy.cs`, `FirstPersonWeapon.cs`, `EnemyController.cs`.
- **Status:** **WORKING** (verified live: `Thrown=True`, `ZombiesInvestigating=3/3`).

### 6.5 Silent Cricket Bat Melee
- **How it works:** `WPN_02_CricketBat.asset` has `noisePerShot = 0` and `hearingRadius = 0`. Swinging never calls `NoiseSystem.AddNoise()`.
- **Status:** **WORKING** (verified live: `0.0 → 0.0` noise).

---

## 7. Levels and Environment

### 7.1 Scene Inventory
- **Active Build Settings Scenes (`12` entries, `0` missing scripts in all 11 production scenes):**
  - `Build[0]`: `MainMenu.unity`
  - `Build[1..10]`: `Level_01_HostelCorridor.unity` through `Level_10_ProctorBoss.unity`
  - `Build[11]`: `Prototype_Corridor.unity` (legacy greybox prototype; excluded from Windows `.exe` build)
- **Unused Legacy Scenes Still on Disk (NOT in Build Settings):** `Level_02_Cafeteria.unity`, `Level_03_Library.unity`, `Level_04_ComputerLab.unity`, `Level_05_Auditorium.unity`.

### 7.2 Detailed Level-by-Level Breakdown

| # | Scene & Title | Layout & Environment | Player Spawn | Enemy Spawns & Waves | Doors & NavLinks | Objectives, Interactables & Hazards | Status |
| :-: | :--- | :--- | :--- | :--- | :--- | :--- | :-: |
| **1** | `Level_01_HostelCorridor` (*Hostel Corridor*) | 16m × 4m Lino corridor + **5 furnished Dorm Rooms** + night exterior road/trees/moon | `(-2.0, 0.1, -5.5)` inside Dorm 101 facing door | 5 corridor spawns; `5` Walkers (`3+2`), Siren OFF | `5` Room doors (`1` `[E]` spawn door), `2` Exit doors, `4` NavLinks | Clear 5 zombies → Exit `(-15.3, 0, -1.8)`. UpgradeStation, QuietZone, `11` medkits, `1` wall siren prop | **WORKING** (playable; excess duplicate medkits) |
| **2** | `Level_02_HostelLockdown` (*Hostel Lockdown*) | Expanded 20m × 8m East Wing & Carpet Lounge + South Concrete Wing + **3 furnished Dorms** + night vista | `(-0.9, 0.1, -5.8)` | 5 spawns; `7` enemies (`3W`, then `3W+1R`), Siren ON | `4` Room doors, `2` Exit doors, `4` NavLinks | Clear 7 zombies → Exit `(-17.8, 0.1, -15.3)`. UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (complete & playable) |
| **3** | `Level_03_Cafeteria` (*University Cafeteria*) | 12m × 8m Cafeteria dining hall + attached **4m × 4m Staff Entry Room** + night vista | `(-6.0, 0.1, 2.2)` inside Staff Entry Room | 5 hall spawns; `8` enemies (`4W`, then `3W+1R`), Siren ON | `2` `[E]` double doors at spawn, `0` Exit doors, `0` NavLinks | Clear 8 zombies → Exit `(-10.5, 0, -6.5)`. UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (playable; no physical exit door leaf behind exit beacon) |
| **4** | `Level_04_CafeteriaRush` (*Cafeteria Rush Hour*) | 20m × 8m Twin-Zone Ceramic Kitchen + Concrete Storage Warehouse + night vista | `(-0.9, 0.1, -4.9)` | 5 spawns; `9` enemies (`4W+1R`, then `3W+1R`), Siren ON | `1` Room door (Kitchen↔Storage), `2` Exit doors, `1` NavLink | Clear 9 zombies → Exit `(-19.3, 0, -5.8)`. UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (complete & playable) |
| **5** | `Level_05_Library` (*Silent Library*) | 12m × 8m Carpeted main library with oak bookshelves & study tables + night vista | `(-4.9, 0.1, -3.5)` | 5 spawns; `9` enemies (`4W+1S`, then `3W+1R`), Siren ON | `0` Room doors, `0` Exit doors, `1` Locked outer door | Clear 9 zombies → Exit `(-11.3, 0, -3.5)`. First Screamer hazard. UpgradeStation, QuietZone, `1` medkit, **`0` wall sirens** | **PARTIALLY WORKING** (playable; missing wall siren light & physical exit door) |
| **6** | `Level_06_LibraryArchive` (*Library Archive*) | 16m × 12m Bookshelf Labyrinth + connected StageWood Private Reading Vault + night vista | `(-0.9, 0.1, -5.8)` | 5 spawns; `10` enemies (`4W+1R`, then `4W+1S`), Siren ON | `1` Room door (Archive↔Vault), `2` Exit doors, `1` NavLink | Clear 10 zombies → Exit `(-15.3, 0, -9.7)`. UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (complete & playable) |
| **7** | `Level_07_ComputerLab` (*Computer Lab Fuses*) | 8m × 8m Computer Lab with workstation rows & monitors + night vista | `(-1.2, 0.1, -6.0)` | 5 spawns; `8` enemies (`4W+1R`, then `2W+1S`), Siren ON | `0` Room doors, `0` Exit doors, `1` Locked outer door | **Collect 3 Fuses** → Exit `(-7.3, 0, -3.5)`. UpgradeStation, QuietZone, `1` medkit, `3` Fuses, **`0` wall sirens** | **PARTIALLY WORKING** (playable; missing wall siren light & physical exit door) |
| **8** | `Level_08_ServerWing` (*Server Wing Blackout*) | 16m × 8m Twin-Chamber Monitoring Room + cyan-lit Server Vault + night vista | `(-0.9, 0.1, -3.5)` | 5 spawns; `10` enemies (`4W+1R`, then `4W+1S`), Siren ON | `1` Room door (Monitoring↔Vault), `2` Exit doors, `1` NavLink | **Collect 3 Fuses** → Exit `(-15.3, 0, -5.8)`. UpgradeStation, QuietZone, `1` medkit, `3` Fuses, `1` wall siren | **WORKING** (complete & playable) |
| **9** | `Level_09_AuditoriumHall` (*Auditorium Vanguard*) | 16m × 8m Ceramic Grand Foyer + StageWood Backstage Wing + night vista | `(-0.9, 0.1, -3.5)` | 5 spawns; `12` enemies (`5W+1R`, then `4W+1R+1S`), Siren ON | `2` interior double doors (Foyer↔Backstage), `2` Exit doors, `2` NavLinks | Clear 12 zombies → Exit `(-15.3, 0, -5.8)`. UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (complete & playable) |
| **10** | `Level_10_ProctorBoss` (*Auditorium: The Proctor*) | 12m × 12m Grand Auditorium with tiered seats, stage, lectern, projector screen + night vista | `(-0.9, 0.1, -6.6)` | 5 spawns; **Boss Proctor (450 HP)** + `6` support zombies (`3W`, then `2W+1R`), Siren ON | `0` Room doors, `2` Exit doors, `1` Locked outer door | **Defeat Boss Proctor** (auto-completes level on Boss death). UpgradeStation, QuietZone, `1` medkit, `1` wall siren | **WORKING** (complete & playable; HUD objective text still prints `(600 HP)` instead of `450 HP`) |

---

## 8. Progression, Shop, and Upgrades

### 8.1 Level Unlocking & 3-Star Scoring
- **How it works:** `SaveManager.HighestUnlockedLevel` starts at `1` and increments up to `10` via `SaveManager.RecordLevelCompletion()` when a level is cleared. Stars (`1–3`) are awarded: `1` for completion, `+1` if `ElapsedTime <= targetTimeSeconds`, `+1` if `SirenTriggerCount == 0`. Run score = `(levelNumber * 120) + (stars * 100) + (EnemiesKilledInLevel * 15)` and is automatically submitted to `OnlineLeaderboardService`. Level Select also provides an `UNLOCK ALL (DEMO)` button for grading/testing.
- **Responsible:** `LevelManager.cs`, `SaveManager.cs`, `MainMenuController.cs`.
- **Status:** **WORKING**

### 8.2 Currency & Economy
- **How it works:** Killing enemies drops pooled `Pickup_Coin` pickups (`2c` Walker, `3c` Runner, `5c` Screamer, `50c` Boss). Clearing a level awards `clearCoinReward` (`20c`–`100c`). Coins persist immediately in `SaveManager.Coins`.
- **Responsible:** `EconomyManager.cs`, `PickupItem.cs`, `SaveManager.cs`.
- **Status:** **WORKING**

### 8.3 Upgrade Shop & 4 ScriptableObject Upgrades
- **How it works:** Openable anywhere with `[B]` or at an Upgrade Station with `[E]`. Pauses gameplay (`Time.timeScale = 0`), unlocks cursor, and builds live purchase rows for all 4 `UpgradeData` ScriptableObjects (exponential cost `round(baseCost * 1.5^level)`, max level `5`) plus weapon unlocks:
  - `UPG_01_Damage.asset`: `+20%` damage/tier (base `60c`)
  - `UPG_02_Health.asset`: `+20` max HP/tier (base `55c`)
  - `UPG_03_Speed.asset`: `+0.45 m/s` speed/tier (base `50c`)
  - `UPG_04_FireRate.asset`: `+15%` fire rate/tier (base `65c`)
- **Responsible:** `ShopUIController.cs`, `EconomyManager.cs`, `UpgradeData.cs`, `UPG_01..04.asset`.
- **Status:** **PARTIALLY WORKING** (stat upgrades verified live: `Coins 188→128`, `DamageLvl=1`, multipliers apply immediately).
- **Problems / Limitations:** Weapon unlock rows in the Shop allow purchasing `Micro SMG` (`150c`) or `Assault Rifle` (`300c`) on Level 1/2 even though `FirstPersonWeapon.IsWeaponAvailableInCurrentLevel()` prevents equipping SMG until Level 2 and Rifle until Level 3, creating a confusing mismatch if bought early. Also, `UpgradeData` has no separate per-weapon upgrade trees (upgrades apply globally to all weapons).

### 8.4 Saving & Loading (`PlayerPrefs`)
- **How it works:** `SaveManager` wraps `PlayerPrefs` safely with `Mathf.Clamp`/`Max` guards for: Coins, TotalKills, HighestUnlockedLevel, SelectedLevelNumber, Master/Music/SFX volumes, Subtitles, Headbob, FOV, QualityLevel, MouseSensitivity, PlayerName, LocalLeaderboardJson, per-upgrade levels (`SS_Upgrade_*`), weapon unlocks (`SS_WeaponUnlocked_*`), level stars (`SS_LevelStars_*`), and best clear times (`SS_LevelBestTime_*`). Settings include a `RESET CAMPAIGN PROGRESS` button.
- **Responsible:** `Assets/_Project/Scripts/Systems/Persistence/SaveManager.cs`.
- **Status:** **WORKING**
- **Problems / Limitations:** No cloud save sync; no multiple save slots; no mid-level checkpoint saving.

---

## 9. UI, Audio, and Visual Effects

### 9.1 UI Screens & HUD
- **Main Menu (`MainMenu.unity`, `MainMenuController.cs`):** Custom haunted university signpost artwork with wood-carved Algerian font buttons (`LEVELS`, `PLAY`, `SETTINGS`, `QUIT`) and bottom-left `LEADERBOARD` and `CREDITS` pills, plus 10-level grid overlay, Leaderboard overlay, and Credits overlay. **Status: WORKING**
- **Gameplay Tactical HUD (`PrototypeHUD.cs`):**
  - Top-Left: Level header, kill/fuse/boss objective text, `[LOCKED]/[OPEN]` Exit badge, Quiet Zone badge.
  - Top-Center: Live rotating 8-direction Compass (`NW | N | NE`) + live `EXIT X m` distance + red Siren Alert banner.
  - Top-Right: `COINS` and `KILLS` dark pills.
  - Bottom-Left: `+ HP / Max` numeric readout, `STABLE/INJURED/CRITICAL` badge, 10-segment color-coded Health bar, Stamina fill bar.
  - Bottom-Center: 20-segment rising Noise EQ meter (`SILENT/QUIET/LOUD/ALERT` + `%`) + `[B] SHOP  [ESC] PAUSE  [TAB] CONTROLS` hint bar.
  - Bottom-Right: 4-tab Weapon selector (`1 BAT`, `2 PISTOL`, `3 SMG`, `4 RIFLE`), weapon name, DMG/Noise/Mode line, `[G] DECOY` cooldown timer, `[F] TORCH ON/OFF`.
  - Center: Dynamic crosshair (pulses on shot), floating Toast notifications, contextual `[E] OPEN UPGRADE SHOP` pill (hidden until near station).
  - **Status: WORKING**
  - **Missing HUD elements:** **No Ammo / Magazine display** (infinite ammo), **no Boss HP bar** (Proctor HP is not shown on HUD), **no Minimap**, **no Damage Indicator**.
- **Pause Menu (`PauseMenuController.cs`):** `[ESC]` pauses (`Time.timeScale = 0`), offers `RESUME`, `SETTINGS`, `UPGRADE SHOP (B)`, `RESTART LEVEL`, `MAIN MENU`. **Status: WORKING**
- **Victory & Game Over Overlays (`PrototypeHUD.cs`):** Victory displays stars (`*`), clear time, coin reward, `NEXT LEVEL` and `REPLAY` buttons; Game Over displays `YOU DIED` and `RESTART (R)`. **Status: WORKING**
- **Settings Menu (`SettingsUIController.cs`):** 4 tabs (`GAMEPLAY`, `CONTROLS`, `AUDIO`, `VISUALS`) + `RESET` & `BACK`. **Status: PARTIALLY WORKING** (`ENABLE SUBTITLES` toggle is unconsumed; `SFX VOLUME` slider only scales `AudioManager.PlayUiClick()`, not weapon/zombie/siren AudioSources; `CONTROLS` tab is read-only).
- **Tutorial / Onboarding:** **PARTIALLY WORKING** — `[TAB]` Controls overlay exists, Level 1 disables the Siren as a safe starter level, and Dorm 101 shows `PRESS [E] TO OPEN DOOR`, but there is no step-by-step interactive tutorial sequence.

### 9.2 Audio Systems
- **Background Ambience (`AudioManager.cs`):** Persistent `DontDestroyOnLoad` singleton playing a procedural 6-second looping filtered night-wind ambience clip (`BGM_NightCampusWind`). **Status: WORKING**
- **Procedural Combat, Zombie & Siren Audio (`ProceduralSfx.cs`):** Runtime-synthesized `AudioClip`s for Pistol, Micro SMG, Assault Rifle, Cricket Bat whoosh, Alarm-Clock bell ring, muffled two-tone Campus Siren horn, Screamer ghostly wail, organic breathy Zombie attack snarl, fleshy hit impact, and 3D spatial ambient zombie groans. **Status: WORKING**
- **Missing Audio:** **Player Footsteps (`NOT IMPLEMENTED`)**, **Zombie Footsteps (`NOT IMPLEMENTED`)**, **Door creak/open SFX (`NOT IMPLEMENTED` — spawn `[E]` door uses a soft UI whoosh click)**, **Pickup chime SFX (`NOT IMPLEMENTED`)**, **Player Hurt/Death vocal SFX (`NOT IMPLEMENTED`)**, **No imported `.wav`/`.ogg` audio clips** (100% procedural synthesis).

### 9.3 Visual Effects & Lighting
- **Lighting & Atmosphere:** Flat moody nighttime ambient colors unique per level, exponential-squared fog, directional moonlight, shadowless interior fluorescent lights (some flickering via `SSLightFlicker.cs`), rotating red `LIGHT_Siren` spotlights, Soft-shadow player Flashlight, and a complete outside-the-window nighttime campus diorama (asphalt roads, lane stripes, sidewalks, layered pine trees, warm streetlamps, full moon). **Status: WORKING**
- **Particle / Hit Effects:** Pooled `HitSparkVFX` particle burst on bullet/bat impacts. **Status: WORKING**
- **Missing Visual Feedback:** **Blood splatter / zombie gore VFX (`NOT IMPLEMENTED`)**, **Player damage red screen vignette / camera punch (`NOT IMPLEMENTED`)**, **3D muzzle flash cone / bullet tracer trails (`NOT IMPLEMENTED` — bullets are small solid meshes + point light flash)**, **Post-Processing `Volume_NightCampus.asset` (`NOT IMPLEMENTED` / missing — `SetupLightingAndVolume` tries to load `Assets/_Project/Art/Materials/Volume_NightCampus.asset`, which does not exist on disk!)**.

---

## 10. Technical Architecture

### 10.1 Script Inventory (`50` C# scripts total)
- **Active Production Gameplay (`28` scripts):**
  - `Player/`: `FirstPersonController.cs`
  - `Combat/`: `FirstPersonWeapon.cs`, `WeaponData.cs`, `Projectile.cs`, `HitSparkVFX.cs`, `AlarmClockDecoy.cs`, `Health.cs`
  - `Enemies/`: `EnemyController.cs`, `EnemyData.cs`, `FSM/IEnemyState.cs`, `FSM/EnemyStateMachine.cs`, `FSM/EnemyStates.cs`
  - `Core/`: `LevelData.cs`, `LevelManager.cs`, `LevelExitZone.cs`
  - `Systems/`: `NoiseSystem.cs`, `SirenSystem.cs`, `QuietZone.cs`, `AudioManager.cs`, `ProceduralSfx.cs`, `Pooling/IPoolable.cs`, `Pooling/PoolManager.cs`, `Persistence/SaveManager.cs`, `Economy/UpgradeData.cs`, `Economy/EconomyManager.cs`, `Economy/PickupItem.cs`, `Economy/UpgradeStationTrigger.cs`, `Online/OnlineLeaderboardService.cs`
  - `Environment/`: `InteractiveDoor.cs`, `SSBobber.cs`, `SSLightFlicker.cs`, `SSRotator.cs`
  - `UI/`: `MainMenuController.cs`, `PrototypeHUD.cs`, `ShopUIController.cs`, `PauseMenuController.cs`, `SettingsUIController.cs`
- **Editor Build & Asset Pipeline (`5` scripts):** `SilentSemesterLevelBuilder.cs`, `SilentSemesterAssetTools.cs`, `SilentSemesterEnvTools.cs`, `SilentSemesterPlayerAnimTools.cs`, `SilentSemesterWeaponTools.cs`.
- **Legacy / Unused Scripts (`8` scripts):** `PlayerMovement.cs`, `AutoWeapon.cs`, `ZombieAI.cs` (used only by `Prototype_Corridor.unity`); `ExternalHelpers/SSFPCameraFollow.cs`, `SSPlayerAnimDriver.cs`, `SSWeapon.cs`, `SSWeaponManager.cs`, `SSWeaponPickup.cs` (unwired imports).

### 10.2 Physics, Pooling, Cinemachine & Performance
- **Rigidbody & Colliders:** `AlarmClockDecoy.prefab` uses non-kinematic `Rigidbody` (`AddForce`/`AddTorque`); `Player_FPS` uses `CharacterController`; enemies use `NavMeshAgent` + `CapsuleCollider`; pickups/zones/exits use trigger `BoxCollider`/`SphereCollider`; architecture uses mesh/box colliders on `Environment` layer + per-tile safety bounds.
- **Object Pooling (`PoolManager.cs`):** Dictionary-backed `Queue<GameObject>` prewarming and recycling `Projectile` (`24`), `HitSparkVFX` (`16`), `AlarmClockDecoy` (`3`), `Pickup_Coin` (`20`), `Enemy_Walker` (`10`), `Enemy_Runner` (`8`), and `Enemy_Screamer` (`3`).
- **Cinemachine 3:** Used across all 10 levels (`CinemachineBrain` on `Main Camera`, `CinemachineCamera` + `HardLockToTarget` + `RotateWithFollowTarget` + `ImpulseListener`).
- **Performance & Errors:** Zero missing scripts across all 11 scenes; zero Console errors across all 10 levels in live Play Mode; zero URP shadow-atlas warnings (`1` punctual shadow map per level); `StaticEditorFlags.BatchingStatic` enabled on architecture and exterior vistas; zero-GC `EnemyController.ActiveEnemies` registry used by `InteractiveDoor` and `LevelManager` (Level 10 measured `881` draw calls, `49` SetPass calls, `1.87 ms` Main Thread).
- **Online Feature:** `OnlineLeaderboardService.cs` implements `UnityWebRequest` `POST`/`GET` JSON calls with timeout and `PlayerPrefs` offline fallback, but `restEndpointUrl` is empty (`""`) by default so live cloud sync is inactive unless configured.

---

## 11. Bugs and Incomplete Features

1. **SFX Volume Slider Incomplete:** `SettingsUIController` updates `SaveManager.SfxVolume` and `AudioManager._sfxSource.volume`, but `FirstPersonWeapon`, `EnemyController`, `SirenSystem`, and `AlarmClockDecoy` use separate `AudioSource` components that ignore `SaveManager.SfxVolume` (only `MasterVolume` affects them).
2. **Shop vs Level-Tier Weapon Unlock Mismatch:** `ShopUIController` lets players buy `Micro SMG` or `Assault Rifle` on Level 1/2, even though `FirstPersonWeapon.IsWeaponAvailableInCurrentLevel()` blocks equipping SMG on Level 1 and Rifle on Levels 1–2.
3. **Hardcoded Boss HP Label (`LevelManager.cs` line 321):** HUD objective text displays `"DEFEAT BOSS: THE PROCTOR (600 HP)"` even though `ENEMY_04_ProctorBoss.asset` has `maxHealth: 450`.
4. **Missing Post-Processing Profile (`Volume_NightCampus.asset`):** `SilentSemesterLevelBuilder.SetupLightingAndVolume()` attempts to load `Assets/_Project/Art/Materials/Volume_NightCampus.asset`, which does not exist, so no `Global Volume` (Bloom/Vignette/Color Grading) is added to scenes.
5. **Subtitles Setting Has No Effect:** `ENABLE SUBTITLES` saves to `PlayerPrefs`, but no subtitle display component exists.
6. **Level 5 & Level 7 Lack Wall Siren Props (`Sirens = 0`):** Triggering the Siren on `Level_05_Library` or `Level_07_ComputerLab` spawns 6 Runners and plays audio/banner, but has no rotating red wall light.
7. **Level 3, Level 5, Level 7 Lack Physical Exit Doors (`ExitDoors = 0`):** Reaching the green floor beacon completes the level, but there is no physical swinging exit door behind the beacon.
8. **Duplicate Medkits in Level 1 (`Meds = 11`):** `Level_01_HostelCorridor` has extra overlapping `PickupItem(HealthMedkit)` components created on decorative dorm medkits.
9. **Kill Counter Can Exceed Target After Siren:** Siren-spawned Runners count toward `EnemiesKilledInLevel`, allowing the HUD to show values like `9/7 KILLED` while waiting for all living enemies to reach `0`.
10. **Pistol Fires Full-Auto When Holding LMB:** `FirstPersonWeapon.HandleFireInput()` checks `isPressed` instead of `wasPressedThisFrame` for semi-auto weapons, even though the HUD labels Pistol `SEMI`.
11. **Online Leaderboard Unconfigured:** `OnlineLeaderboardService.restEndpointUrl` is blank (`""`), so it always runs in Offline Mode until a Firebase/REST URL is entered.
12. **Dorm 101 Narrow Doorway NavMesh Gap (`Level_01`):** Because Dorm 101's `[E]` spawn door has no `NavMeshLink`, zombies chasing the player back into Dorm 101 stop at the threshold (`PathPartial`).
13. **Legacy Orphan Files on Disk:** 4 unused old scene files (`Level_02_Cafeteria`, `Level_03_Library`, `Level_04_ComputerLab`, `Level_05_Auditorium`), 5 unused `ExternalHelpers` scripts, and 3 unused FP/TP Animator Controllers remain in `Assets/_Project/`.

---

## 12. Features That Are Completely Missing

1. **Finite Ammunition, Magazine Capacity & Reload Mechanic** (and HUD ammo counter)
2. **First-Person Animated Hands / Arms** (imported `SK_Player_FP_Arms` & `AC_FP_Weapons` are unwired)
3. **Player Jumping & Crouching** (and stealth crouch noise/visibility modifiers)
4. **Player & Zombie Footstep Audio**
5. **Player Damage Visual/Audio Feedback** (red screen vignette/flash, directional hit indicator, hurt sound, brief i-frames)
6. **Blood / Gore Impact Particles** (currently uses generic spark particles for both walls and zombies)
7. **Zombie Physical Knockback / Hit Stagger Stun & Headshot Multiplier**
8. **Boss Proctor Health Bar on HUD & Distinct Multi-Phase Attack Patterns** (e.g., charge/slam/shockwave beyond melee stat scaling)
9. **Aim Down Sights (ADS) & Mouse-Lag Weapon Sway**
10. **Custom Key Rebinding** (`Controls` settings tab is read-only)
11. **Live Subtitle Display System**
12. **Door Creak / Pickup / UI Feedback Audio Clips** (external `.wav`/`.ogg` SFX & music tracks)
13. **Interactive Step-by-Step Onboarding Tutorial**
14. **Cloud Save / Live Configured Firebase Leaderboard Backend**

---

## 13. Overall Prototype Completion Assessment

| Domain | Completion | Summary |
| :--- | :---: | :--- |
| **Core Loop & Playability (10 Levels)** | **90%** | All 10 unique scenes load cleanly with `0` Console errors, working objectives, exits, victory/defeat flow, and standalone Windows `.exe` build. |
| **Player Movement & Camera** | **70%** | Smooth FPS walk/sprint/stamina/mouse look/headbob/Cinemachine shake; missing jump, crouch, footsteps, and animated FP arms. |
| **Weapons & Combat Feel** | **65%** | 4 working weapons with silent bat melee, pooled projectiles, recoil, and level-gated kill unlocks; missing ammo/reload, headshots, blood VFX, and semi-auto enforcement. |
| **Zombie AI & Boss** | **85%** | All 4 GDD archetypes, 7-state FSM, continuous cross-room roaming, NavMesh, and 3-phase noise-scaled Boss Proctor work reliably; needs boss HP bar, knockback, and distinct boss attacks. |
| **Noise, Siren, Quiet Zone & Decoy** | **90%** | Exact GDD math (`0–100`, `6/s`, `12/s` Quiet Zone, `100→50` + 6 Runners, silent Bat, Rigidbody Alarm-Clock Decoy) verified live; minor prop gaps in L5/L7. |
| **Progression, Shop, UI & Persistence** | **85%** | Complete Main Menu, Level Select, Tactical HUD, Shop, Pause, Settings, Credits, and `PlayerPrefs`; minor Shop/tier sync & SFX slider/subtitle wiring fixes needed. |
| **Audio & Visual Polish** | **60%** | Atmospheric campus lighting, night exterior vistas, and clean procedural SFX; missing `Volume_NightCampus` post-processing, footsteps, damage screen flash, and blood particles. |
| **Technical Architecture & Performance** | **92%** | Clean modular C#, ScriptableObjects, `PoolManager`, zero-GC `ActiveEnemies`, Static Batching (`1.87 ms` Main Thread on L10), `0` missing scripts. |

### Overall Assessment: **~80% Production-Complete Vertical Slice / Beta**
**Silent Semester** is already a genuinely playable, stable, well-architected 10-level Unity 6 game that satisfies all core semester engineering requirements (FSM + NavMesh, Cinemachine, Object Pooling, ScriptableObjects, `PlayerPrefs`, Profiler optimization, standalone Windows build). The highest-impact upgrades to push it from "strong semester project" to "polished indie release" are:
1. Wiring **FPS weapon/arm animations + Ammo & Reloading** (the assets are already imported!).
2. Adding **Player Damage Flash/Sound, Blood VFX, Footsteps, and Boss HP Bar**.
3. Fixing the small bugs listed in Section 11 (**SFX Volume routing**, **Shop vs Level-tier sync**, **Boss `450 HP` label**, **`Volume_NightCampus.asset`**, and **L5/L7 wall siren props**).
