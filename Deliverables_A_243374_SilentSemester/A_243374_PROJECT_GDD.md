# SILENT SEMESTER — FINAL GAME DESIGN DOCUMENT (GDD)

> **CG223: Game Programming · Fall 2026 · BSCGD-V · Air University, Islamabad**  
> **Student Roll No. / Section:** 243374 / Section A (Individual) · **Instructor:** Muhammad Saqib Raza  
> **Inspired by:** Walkers Attack (VOODOO) → Reimagined as a 3D First-Person Campus Survival Horror FPS  
> **Engine & Build:** Unity 6000.3.24f1 (URP 17.3) · Windows 64-bit PC (`SilentSemester.exe`)

---PAGEBREAK---

# 1. Executive Summary & High Concept

**Silent Semester** is a 3D first-person zombie survival-horror game set inside an abandoned university campus during a midnight zombie outbreak. Evolved directly from the Assignment 2 deconstruction of **Walkers Attack (VOODOO)**, the finished game transforms the top-down horde-clearing formula into an atmospheric, high-tension first-person escape across **10 unique campus levels**.

> **Core Pitch:** Trapped in a darkened university overrun by special infected, every gunshot fills a **0–100 Noise Meter**. Fire recklessly and you wake the **Campus Siren** — unleashing six armored Red-Shorts Runners from real dormitory and classroom doorways. Balance silent melee strikes, tactical firearm headshots, Quiet Zones, Alarm-Clock Decoys, and hidden-exit exploration until you defeat **The Proctor** in the Grand Auditorium.

## 1.1 Evolution from Assignment 2 (Walkers Attack → Silent Semester)

| Design Dimension | Original Reference (Walkers Attack) | Finished Game (Silent Semester) |
| :--- | :--- | :--- |
| **Perspective & Controls** | Top-down drag movement with passive auto-fire. | First-Person 3D FPS with responsive WASD, Sprint/Stamina, Crouch, Mouse Look, Flashlight (`F`), Manual Aim/Shoot, Reload (`R`), and `[E]` Door/Shop interaction. |
| **Core Twist** | None — constant firing has zero penalty. | **Noise & Campus Siren System (0–100):** Loud firearms build noise; hitting 100 triggers the Campus Siren and spawns 6 armored Red-Shorts Runners from real doorways, resetting noise to 50. |
| **World Identity** | Repeating flat pink rooms with identical tiles. | 10 distinct nighttime campus wings (Hostel, Lockdown Wing, Cafeteria, Kitchen Storage, Silent Library, Archive Maze, Computer Lab, Server Wing, Auditorium Foyer, Boss Arena) with realistic URP SSAO lighting, under-door leaks, ajar doors, dust motes, and hidden exits. |
| **Enemy Variety** | Basic melee walkers with color swaps. | 4 distinct NavMesh FSM archetypes: Walkers, armored Red-Shorts Berserker Runners, Toxic Spore-bursting Green-Head Screamers, and a 3-phase Proctor Boss. |
| **Progression & Economy** | Linear stage grinding with mobile ad offers. | Start with Cricket Bat + Campus Pistol; earn coins from kills & level clears to buy 4 ScriptableObject upgrades and unlock Micro SMG & Assault Rifle in the Upgrade Shop. |

---PAGEBREAK---

# 2. Core Gameplay Loop & The Noise/Siren Twist

## 2.1 Micro-Loop (30–90 Seconds per Encounter)

- **Step 1 — Step Out of the Safe Room:** Every level spawns the player safely inside an entry room (e.g., Hostel Dorm 101). Pressing `[E]` opens the door and activates its `NavMeshLink` into the infected campus wing.
- **Step 2 — Fight & Manage Noise:** Engage roaming zombies emerging from real dorms, classrooms, and storage rooms using the silent **Cricket Bat (`1`)** or semi-auto **Campus Pistol (`2`)**, watching both finite magazine ammo (`[R]` to reload) and the 20-segment Noise Meter.
- **Step 3 — Scavenge & Upgrade:** Collect dropped coins, scarce ammo drops, medkits, and fuses; interact with the campus **Upgrade Station** (`[E]` or `[B]`) to upgrade Damage, Max Health, Speed, or Fire Rate, or unlock the Micro SMG & Assault Rifle.
- **Step 4 — Discover the Hidden Emergency Exit:** After completing the kill target, 3-Fuse blackout objective, or Boss fight, follow subtle horror clues (dried blood smears, flickering approach lights, locked decoy doors) to find the wing's hidden Emergency Exit room.

## 2.2 Noise & Siren Rules (Exact Implemented Values)

| Rule / Trigger | Exact Value | Gameplay Consequence |
| :--- | :--- | :--- |
| **Noise Meter Range** | `0` to `100` | Live 20-segment tactical EQ bar (`SILENT` / `QUIET` / `LOUD` / `ALERT`). |
| **Noise per Attack** | Bat `0` · Pistol `+2` · SMG `+3` · Rifle `+5` | Rewards silent melee kills and precise semi-auto headshots over spraying. |
| **Noise Decay** | `-6 / sec` (normal) · `-12 / sec` (Quiet Zone) | Stepping into teal Quiet Zone alcoves rapidly cools heat between skirmishes. |
| **Siren Trigger (100)** | Spawns `6 Runners` across rooms; resets noise to `50` | Activates pulsing crimson hall lighting, siren audio, camera shake, and a multi-room Runner surge (kept separate from the level's wave kill counter). |
| **Screamer Noise** | `+4 / sec` passive + `+12` on Toxic Spore Burst | Forces players to prioritize Green-Head Screamers before they trigger a Siren. |
| **Alarm-Clock Decoy (`G`)** | `Rigidbody` throw · `14m` lure · `6s` ring | Draws chasing and roaming zombies away from doorways or tight choke points. |

## 2.3 MDA Framework Table

| Mechanic | Dynamic It Creates | Aesthetic (Player Fun) |
| :--- | :--- | :--- |
| **Noise Meter & 100-Point Siren** | Weapon discipline: deciding when to fight silently with the Bat vs risking loud SMG/Rifle fire. | **Tension & Challenge** — every bullet carries real risk. |
| **Room-Based Spawning & Ajar Doors** | Spatial caution: checking cracked-open doors and listening for distant banging/groans before advancing. | **Horror & Immersion** — the university feels genuinely infected. |
| **Armored Special Infected + Headshots** | Precision aiming under pressure: body bullets lose 30%–45% damage on Runners/Screamers while headshots bypass armor for 2.4×–2.6× damage. | **Skill Mastery & Sensation** — crisp hitmarkers and lethal headshots feel rewarding. |
| **Hidden Exits + Environmental Clues** | Active observation: tracking blood trails, flickering approach lights, and locked decoy doors across rooms. | **Discovery & Relief** — escaping each wing feels earned. |

---PAGEBREAK---

# 3. Controls, Weapons & Upgrade Economy

## 3.1 First-Person Controls

| Input | Action | Input | Action |
| :--- | :--- | :--- | :--- |
| **W A S D / Arrows** | Move (headbob + surface footsteps) | **Left Click (LMB)** | Swing Bat / Shoot Firearm |
| **Left Shift** | Sprint (Stamina bar) | **R / I** | Reload Magazine / Inspect Weapon |
| **C / Left Ctrl** | Crouch (ceiling SphereCast check) | **1 – 4 / Scroll** | Switch Unlocked Weapons |
| **Mouse** | First-Person Look (Sensitivity/FOV) | **E / B** | Open Spawn Door or Shop / Quick Shop |
| **F / G** | Toggle Flashlight / Throw Alarm Decoy | **ESC / TAB** | Pause & 4-Tab Settings / Controls Overlay |

## 3.2 Weapon Arsenal (`WPN_01..04` ScriptableObjects)

| Slot | Weapon | Fire Mode & Unlock | Damage | Fire Rate | Mag / Reserve | Noise | Range |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `[1]` | **Cricket Bat** | Silent Melee · Default | `25` | `1.6/s` | Infinite | `0` | `1.45m` |
| `[2]` | **Campus Pistol** | Semi-Auto · Default | `10` | `3.2/s` | `12 / 72` | `+2` | `26m` |
| `[3]` | **Micro SMG** | Full-Auto · Shop (`60 Coins`) | `8` | `9.5/s` | `28 / 140` | `+3` | `22m` |
| `[4]` | **Assault Rifle** | Full-Auto · Shop (`120 Coins`) | `18` | `6.0/s` | `30 / 150` | `+5` | `34m` |

## 3.3 Upgrade Shop (`UPG_01..04` ScriptableObjects)

| Upgrade Asset | Bonus per Level | Max Lv | Base Cost | Cost Scaling | Persistence |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `UPG_01_Damage` | `+20%` weapon damage | 5 | 20 Coins | `+15` / level | `PlayerPrefs` (`SaveManager`) |
| `UPG_02_Health` | `+25` Max HP (+ instant heal) | 5 | 20 Coins | `+15` / level | `PlayerPrefs` (`SaveManager`) |
| `UPG_03_Speed` | `+10%` move speed | 5 | 25 Coins | `+20` / level | `PlayerPrefs` (`SaveManager`) |
| `UPG_04_FireRate` | `+15%` fire / swing speed | 5 | 25 Coins | `+20` / level | `PlayerPrefs` (`SaveManager`) |

---PAGEBREAK---

# 4. Enemy Roster & Boss Design (4 Archetypes)

All four enemy types run on a modular NavMesh Finite State Machine (`Idle`, `Emerge`, `Patrol`, `Investigate`, `Chase`, `Attack`, `Scream`, `ScreamerToxicBurst`, `BossCharge`, `BossSlam`, `Dead`) driven by ScriptableObjects (`ENEMY_01..04`).

| Enemy Archetype | HP | Damage | Chase Speed | Body Armor / Headshot | Distinct Combat Behaviour |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Walker** (`ENEMY_01_Walker`) | `25` | `12` | `1.75 m/s` | `0%` / `2.0×` | Roaming infected emerging from side rooms; flanks around furniture; drops `3 Coins`. |
| **Runner — Red Shorts** (`ENEMY_02_Runner`) | `55` | `22` | `3.55 m/s` | `30%` / `2.6×` | **Berserker Sprinter:** Aggressive `3.2×` leash, `65%` knockback resistance, `0.08s` stagger, heavy forward lunge strike (`0.42m`) + heavy hit SFX + camera impulse punch. Drops `8 Coins`. |
| **Screamer — Green Head** (`ENEMY_03_Screamer`) | `75` | `16` melee / `24` burst | `2.05 m/s` | `45%` / `2.4×` | **Bile Spore Screamer:** Bioluminescent green head + continuous spore drip; actively stalks while emitting `+4 noise/s`. Within `3.8m`, charges for `1.1s` (pulsing green glow + shriek + warning toast) then detonates a pooled `ToxicSporeBurstVFX` acid nova (`24` AoE dmg + `+12` noise). Drops `12 Coins`. |
| **The Proctor — Boss** (`ENEMY_04_ProctorBoss`) | `450` | `28` melee / `36` charge / `32` slam | Scales with Noise | `0%` / `1.8×` (`85%` KB res) | **3-Phase Final Boss (Level 10):** Speed = `base × (1 + noise/100) × phase`. Phase II (`<66% HP`) unlocks telegraphed **Charge Attack** (wall-stun punish window). Phase III (`<33% HP`) unlocks **Ground Slam Shockwave** (`4.5m` AoE + `+15` noise). Live top-center Boss Health Bar. |

---PAGEBREAK---

# 5. All 10 Unique Playable Campus Levels

Every level is an independent Unity scene with distinct modular architecture, NavMesh, 4 designated `RoomSpawnPoint` rooms, a unique lighting palette, abandoned-campus horror details, and a **unique hidden Emergency Exit** guaranteed out of sight from the spawn room door (`HiddenLOS = True`).

| # | Scene & Wing | Objective & Enemies | Hidden Exit Discovery Route | Lighting & Horror Palette |
| :--- | :--- | :--- | :--- | :--- |
| **01** | **Hostel Corridor** (`Level_01_HostelCorridor`) | Clear 5 Walkers | Corridor-end double door is a **locked decoy**; follow blood trail & flickering bulb into **Dorm 105 SW**. | Weak warm dorm fluorescents, under-door light leaks, crooked noticeboard, muted crimson decoy end. |
| **02** | **Hostel Lockdown** (`Level_02_HostelLockdown`) | Clear 8 (Walkers + Red-Shorts Runners) | Explore 3 dorms & open swinging fire door down the dark **South Concrete Cross-Wing**. | Cold institutional white + crimson lockdown emergency beacons. |
| **03** | **University Cafeteria** (`Level_03_Cafeteria`) | Clear 10 (Walkers + Runners) | Step out of Staff Room, cross dining hall & follow kitchen red flicker into **SW Kitchen Loading Alcove**. | Partially lit dining tables, dark pantry wings, red kitchen beacon. |
| **04** | **Cafeteria Rush Hour** (`Level_04_CafeteriaRush`) | Clear 12 (Walkers + Runners) | Cross Kitchen → Warehouse divider door → open **NW Loading Annex Room**. | Warm sodium kitchen lamps vs shadowy concrete warehouse & amber flasher. |
| **05** | **Silent Library** (`Level_05_Library`) | Clear 13 (Introduces Green-Head Screamer) | Weave through 20m × 12m bookshelf aisles into the **SW Secret Archive Vault**. | Low overhead lighting; glowing emerald & amber desk reading lamps + blue window moonlight. |
| **06** | **Library Archive Maze** (`Level_06_LibraryArchive`) | Clear 15 (Full infected mix) | Navigate bookshelf labyrinth → Private Reading Vault → **NW Rare Manuscripts Annex**. | Deep indigo shadows, sparse flickering tubes, isolated reading lamps. |
| **07** | **Computer Lab Fuses** (`Level_07_ComputerLab`) | Collect **3 Fuses** + 14 Zombies | Search East PC Lab & West Network Lab, then escape via **SW Server Storage Room**. | Cool cyan workstation monitor glow pools + dark corners + fault LED. |
| **08** | **Server Wing Blackout** (`Level_08_ServerWing`) | Collect **3 Fuses** + 16 Zombies | Cross Monitoring Center into Twin Server Vault → **SW Cold Backup Chamber**. | Cold cryogenic teal strips, cyan server rack glow, crimson fault LEDs. |
| **09** | **Auditorium Hall** (`Level_09_AuditoriumHall`) | Clear 18 (Heavy Special Infected) | Cross Grand Foyer double doors into Backstage → **NW Prop Storage Stairwell**. | Warm golden theatre foyer sconces transitioning into shadowy crimson backstage. |
| **10** | **Auditorium: The Proctor** (`Level_10_ProctorBoss`) | Defeat **The Proctor (450 HP)** + 6 Minions | Survive all 3 Boss phases, then escape via **SW Backstage Escape Room**. | Dramatic warm-gold & crimson overhead stage spotlights with dark seating aisles. |

---PAGEBREAK---

# 6. Course Topic Integration Matrix (Section 5.2)

| CG223 Topic | Course Requirement | Silent Semester Implementation |
| :--- | :--- | :--- |
| **Physics (Week 8)** | Rigidbody forces/collisions or trigger pickups | `AlarmClockDecoy` (`Rigidbody` ballistic throw & bounce) + trigger pickups (`PickupItem`), `QuietZone`, `LevelExitZone`, `UpgradeStationTrigger`, and `ZombieHitbox`. |
| **Controllers & Camera (Week 9)** | Responsive controller + Cinemachine follow/shake | `FirstPersonController` (WASD, Sprint/Stamina, Crouch, headbob, i-frames) + Cinemachine 3 (`HardLockToTarget`, `RotateWithFollowTarget`, `ImpulseListener` shake). |
| **UI & PlayerPrefs (Week 10)** | Full screen flow + saved settings & progression | Signpost Main Menu, 10-Level Select, 4-Tab Settings, Tactical FPS HUD, Upgrade Shop, Pause, Victory/Defeat, Credits, Leaderboard; persisted safely in `SaveManager`. |
| **AI & NavMesh (Weeks 11–12)** | Enemies with FSM + NavMesh | `NavMeshSurface` + doorway `NavMeshLink`s + 11-state `EnemyStateMachine` + `ZombieRoomSpawner` with anti-jam flanking. |
| **Animation (Week 13)** | Animator with 3+ states | Humanoid Animator Controllers on all 4 Zombies (5+ states) AND First-Person Arms (`SK_FP_Arms` with 6 states via `AnimatorOverrideController`s). |
| **ScriptableObjects (Week 14)** | Data-driven assets | 22 ScriptableObject assets (`WeaponData` ×4, `EnemyData` ×4, `UpgradeData` ×4, `LevelData` ×10). |
| **Optimization (Week 15)** | Object pooling + Profiler-guided fix | `PoolManager` (`IPoolable`) + Unity Profiler pass reducing Draw Calls by **67.0%** and Frame Time by **37.9%**. |
| **Online API (Week 9 Theory)** | One online feature with offline fallback | `OnlineLeaderboardService` (`UnityWebRequest` REST/Firebase JSON) with automatic `PlayerPrefs` offline fallback & UI status banner. |

# 7. Art Direction, Lighting, Audio & UI Flow

- **Visual & Lighting Direction:** Inspired by *Call of Duty: Black Ops Zombies*, using ACES Filmic tonemapping, restrained Bloom (`0.16 @ 1.25`), gritty muted saturation (`-18`), full-resolution URP SSAO contact shadows, 2 shadow-casting overhead spotlights per wing (total ≤4 shadow lights, zero shadow-atlas warnings), angled steel-blue window moonlight, box-projected `ReflectionProbe`s, airborne dust motes, under-door light leaks, and cracked-open doors.
- **Audio Design:** 100% original runtime synthesized audio in `ProceduralSfx.cs` (gunshots, melee whooshes/thumps, reload clicks, headshot pops, Runner heavy hits, Screamer Toxic Spore bursts, breathy zombie snarls, surface-aware footsteps, door creaks, Campus Siren) plus 3D distant door banging, faint footsteps, and fluorescent buzzing in `CampusAtmosphereController.cs` — all routed through the Settings SFX volume slider.
- **Complete UI Screen Flow:** Main Menu (`LEVELS` · `PLAY` · `SETTINGS` · `QUIT` + `LEADERBOARD` & `CREDITS`) → Level Select → Gameplay HUD (compass, hidden-exit objective, segmented HP/Stamina, 20-segment Noise EQ, 4-slot Weapon & Ammo card, hitmarkers, red damage vignette + 4-way directional arrows, Boss Health Bar) → Upgrade Shop / Pause / 4-Tab Settings → Victory / Defeat.
