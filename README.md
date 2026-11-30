# Unity GOAP AI Sandbox

> **Goal-Oriented Action Planning (GOAP) from scratch in Unity 6 (C#)** — a 5-sector + Procedural Endless Grid Cyberpunk stealth-tactical infiltration game & AI engineering sandbox featuring a custom Binary Min-Heap A\* planner with live Search Graph visualization, live AI Sandbox Lab, runtime-baked NavMesh pathfinding, 4 AI archetypes (including a multi-phase Boss), Netrunner abilities & Breach Protocol minigame, Tactical Radar, Mutators, CSV/JSON telemetry export, and 14 NUnit tests.

[![Engine](https://img.shields.io/badge/Unity-6.6%20(URP)-000000?style=flat&logo=unity)](https://unity.com/)
[![Language](https://img.shields.io/badge/Language-C%23%209.0-239120?style=flat&logo=csharp)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![AI Architecture](https://img.shields.io/badge/AI-GOAP%20%2B%20A*-blue?style=flat)](#architecture)
[![Tests](https://img.shields.io/badge/Unit%20Tests-14%2F14%20Passing-brightgreen?style=flat)](#unit-tests--empirical-benchmarks)
[![Play Live on itch.io](https://img.shields.io/badge/%E2%96%B6%20Play%20Live-itch.io-FA5C5C?style=flat&logo=itch.io&logoColor=white)](https://therealggiovi.itch.io/neon-protocol)

> **▶ Play instantly in your browser or download Windows (.exe):** [therealggiovi.itch.io/neon-protocol](https://therealggiovi.itch.io/neon-protocol)

---

## Key Features

### AI & Game Technology
- **Pure C# GOAP Core (`GoapSandbox.GOAP`):** Zero `MonoBehaviour` coupling in `WorldState`, `GoapAction`, `GoapGoal`, and the Forward A\* `GoapPlanner`, enabling standalone unit testing and microsecond-level profiling.
- **Runtime NavMesh Baking (`RuntimeNavMeshBaker`):** Dynamically collects procedural arena colliders and marks obstacles as non-walkable via `UnityEngine.AI.NavMeshBuilder`, so agents navigate around cover blocks and stations via `NavMeshAgent`.
- **Four Distinct AI Archetypes (incl. Multi-Phase Boss):**
  - **Standard Guard (`SEC-UNIT`):** Patrols sectors, investigates acoustic pings, chases & engages with ranged laser fire, and dynamically chains `ResupplyAmmo`, `RechargeShield`, or `UseMedInjector`.
  - **Cyber-Drone Scout (`SCOUT-DRONE`):** Fast-hovering aerial unit with a wide `130°` vision cone; prioritizes `BroadcastIntruderAlert` (`BroadcastGlobalAlarm`) to alert all active units across the sector.
  - **Heavy Enforcer (`HEAVY-ENF`):** High-armor suppressive unit whose survival GOAP rules require claiming occluded cover (`TakeCover`) before recharging shield or healing.
  - **Omega-Warden Boss (`OMEGA-WARDEN`, Sector 05 & Endless Wave 3x):** Multi-phase cyber-mech with dedicated top Shield/HP bar; transitions to Phase 2 Overdrive below 55% HP or 0 Shield, plans `DeployReinforcements -> SummonScoutDrones`, and is vulnerable to EMP + `[F]` Backdoor Strike (`-120 HP`).
- **Live A\* Search Graph (`[H]`) & AI Sandbox Lab (`[L]`):** Inspect the planner's expanded `SearchTraceNode`s (`g`, `h`, `f` costs and winning action chain) in real time, spawn any archetype directly into the live arena, and tune `Survive / Combat / Investigate` goal weights via sliders.
- **CSV & JSON Telemetry Export:** Export A\* benchmark scaling runs (`5 / 10 / 25 / 50` agents) directly from the Main Menu or in-game modal to clipboard and disk (`goap_benchmark.csv` / `.json`).
- **Tactical Perception & Squad Coordination:**
  - Raycast-occluded 3D ground vision cones (`VisionConeVisualizer`) with sighting grace period (`0.35s`) and color-coded alert states (Cyan = Patrol, Amber = Investigating/Sighting, Red = Combat).
  - Squad radio alerts with visual shockwaves + fallen-ally discovery (`CheckForFallenAllies`).

### Cyberpunk Gameplay, Rendering & Visual Upgrade
- **Custom URP 17.6 HLSL Shaders (`Resources/Shaders/`):**
  - `CyberpunkGridFloor.shader`: Anti-aliased screen-space derivative (`fwidth`) dual-scale world grid with circuit node intersections, radial radar sweep pulse, perimeter vignette, and Unity exponential fog.
  - `CyberpunkHologram.shader`: Transparent Fresnel rim-glow + animated vertical scanlines + subtle flicker used on Optical Cloak stealth, Data Terminal halo rings, and Extraction beacons.
- **Stylized Multi-Part Cyber-Rigs (`CyberCharacterBuilder`) & Prefab Override Slots:** Custom articulated Netrunner, Tactical Guard, Hover-Drone, and Heavy Enforcer silhouettes with procedural gait/hover bobbing and banking lean (`CyberBobMotion`), plus Inspector override fields in `CyberpunkArenaBootstrapper` for drop-in FBX/GLB character prefabs.
- **Pre-Game Main Menu & Pause System (`NEON PROTOCOL`):** Live orbiting 3D Cyberpunk arena backdrop with patrolling guards, AI-generated Cyberpunk hero banner (`Art/menu_hero`) & 5 skill icons (`icon_dash`, `icon_emp`, `icon_cloak`, `icon_takedown`, `icon_ping`), 4-sector briefing cards with persisted Best Rank/Score (`PlayerPrefs`), 3 Difficulty modes (`Scout`, `Operative`, `Netrunner`), Interactive A\* Benchmark Lab with live bar charts, Controls & AI Codex, and ESC Pause/Settings.
- **5 Architectural Campaign Sectors + Procedural Endless Grid (`SectorLayouts` + `BuildEndlessWave`):** Distinct room/corridor layouts culminating in **Sector 05 // Omega Citadel (Boss)** plus an infinite seeded wave mode with Boss Surge every 3 waves and toggleable Mutators (**Blackout**, **Ghost Protocol 1-Hit**, **Speedrun Timer & PB**).
- **Security Infrastructure (`LaserSecurityDoor`, `SecurityCamera`, `CyberVent`):** Physical NavMesh-carving laser doors (`Hold E` or EMP), sweeping raycast-occluded security cameras (`Hold E` or EMP), and paired bidirectional Cyber-Vent floor grates (`[V]`) for flanking.
- **Netrunner Toolkit & Minigames:**
  - **Dash (`Left Shift`):** Burst evasion with cooldown.
  - **EMP Blast (`Q`):** Disables nearby guards, drones, turrets, cameras, and laser doors.
  - **Optical Cloak (`C`):** Holographic shader stealth (`CyberpunkHologram`) invisible to vision cones.
  - **Stealth Takedown / Backdoor Strike (`F`):** Instant neutralization on unaware/EMP'd guards or `-120 HP` strike on EMP'd Boss.
  - **Tactical EMP Decoy Mine (`G`):** Lures patrolling units with an acoustic ping before detonating in an EMP stun blast.
  - **Breach Protocol (`R` near Terminal):** Fast 4-key directional minigame (`WASD`/Arrows) for instant hack completion and `+150` score bonus.
  - **Tactical Holographic Radar (`[M]`) & Operative Medals:** Real-time minimap (`[M]`), 2x supersampled crisp uGUI HUD, and post-mission medals (`GHOST`, `PACIFIST`, `UNTOUCHABLE`, `SABOTEUR`, `NETRUNNER ACE`, `SPEED DEMON`).
- **uGUI Cyberpunk HUD & Live Inspector (`[TAB]`):** Icon-backed bottom ability bar, real-time goal/action/plan queue/A\* metrics (`Nodes`, `ms`), stress-test triggers (`-45 DMG`, `0 AMMO`, `REPLAN`), in-game benchmark modal, and `S / A / B / C` stealth ranking.
- **Procedural Audio & URP Post-Processing:** Synthesized WebGL-friendly SFX (`CyberpunkAudioSynth`) and runtime ACES Tonemapping + Bloom + Vignette + Chromatic Aberration + Dark-Indigo Exponential Fog (`CyberpunkVFXManager`).

---

## Controls

| Input | Action |
|---|---|
| `W A S D` / Arrows | Move Cyber-Intruder |
| `Left Shift` | Cyber-Dash |
| `Q` | EMP Blast (35 Energy, stuns units & turrets) |
| `C` | Toggle Optical Cloak (drains Energy, hides from vision) |
| `F` | Stealth Takedown (behind unaware unit or on EMP'd unit) |
| `G` | Deploy Tactical EMP Decoy Mine (25 Energy) |
| `Hold E` | Hack Data Terminal / Flip Turret / Disable Camera / Open Laser Door |
| `R` (near Terminal) | Launch Breach Protocol 4-Key Instant Hack |
| `V` (on Cyber-Vent) | Teleport through paired Vent Grate |
| `Left Click` (arena) | Emit Acoustic Decoy Ping |
| `M` | Toggle Tactical Holographic Minimap |
| `H` | Toggle Live A\* Search Tree Visualizer |
| `L` | Toggle AI Sandbox Lab (Spawn Units & Tune Weights) |
| `Tab` | Toggle Live GOAP A\* Inspector |
| `Esc` | Pause / Settings / Codex Menu |

---

## Architecture

```text
Assets/
└── _Project/
    ├── Resources/
    │   ├── Art/                  # AI-generated Cyberpunk skill icons & hero banner (PNG)
    │   └── Shaders/              # Custom URP HLSL shaders (CyberpunkGridFloor, CyberpunkHologram)
    ├── Scripts/
    │   ├── GOAP/                 # Pure C# assembly (GoapSandbox.GOAP.asmdef)
    │   │   ├── WorldState.cs
    │   │   ├── GoapAction.cs
    │   │   ├── GoapGoal.cs
    │   │   ├── GoapPlanner.cs
    │   │   └── GoapBenchmarkRunner.cs
    │   ├── Core/                 # Arena bootstrapper, SectorLayouts, runtime NavMesh baker, belief keys
    │   ├── Visuals/              # Procedural stylized Cyber-Rigs & gait/banking animation (CyberCharacterBuilder)
    │   ├── Agents/               # TacticalGoapAgent, AgentMotor, AgentSensors, IntruderController, Archetypes
    │   ├── Actions/              # Modular IActionStrategy implementations (Patrol, Chase, Attack, TakeCover, Alarm...)
    │   ├── Gameplay/             # HackTerminal, LaserSecurityDoor, SecurityCamera, CyberVent, CyberMine, ExtractionZone, LevelManager
    │   ├── Audio/                # Procedural SFX synthesizer (CyberpunkAudioSynth)
    │   ├── VFX/                  # URP Post-Processing Volume & shockwaves/sparks (CyberpunkVFXManager)
    │   ├── UI/                   # Menu, HUD, TacticalMinimapUI, GoapSearchGraphUI, BreachProtocolUI
    │   ├── Debug/                # Raycast-clipped 3D ground vision cone visualizer
    │   └── Editor/               # Shader-safe 1-click Windows 64-bit & WebGL build pipeline (WebGLBuildPipeline)
    └── Tests/
        └── EditMode/             # NUnit EditMode test suite (GoapPlannerTests.cs)
```

---

## Unit Tests & Empirical Benchmarks

### NUnit EditMode Test Suite
Located in [`GoapPlannerTests.cs`](Assets/_Project/Tests/EditMode/GoapPlannerTests.cs) (`14 / 14` passing):
- Order-independent `WorldState` equality & hashing, non-mutating effect application
- Multi-step A\* chaining (`ResupplyAmmo -> ChaseTarget -> AttackTarget`)
- Lowest-cost route selection & unreachable goal handling
- Dynamic goal preemption & live goal priority weight shifts
- Procedural precondition filtering
- Archetype-specific plans (`DroneScout` global alarm, `HeavyEnforcer` `TakeCover -> RechargeShield`, `OmegaWardenBoss` Phase 2 reinforcement deployment)
- Optional A\* `SearchTrace` node capture & winning-path marking
- Empirical CSV & JSON benchmark export formatting

Run inside Unity via **Window → General → Test Runner → EditMode → Run All**.

### Empirical A\* Planner Benchmarks
Measured across mixed Guard, DroneScout, and HeavyEnforcer belief snapshots (`50` planning ticks per agent, Intel Core i5-1334U, .NET 8):

| Agents | Total Plans | Avg (ms) | P95 (ms) | Max (ms) | Avg Nodes | Throughput (plans/s) |
|---:|---:|---:|---:|---:|---:|---:|
| 5 | 250 | 0.0543 | 0.2268 | 0.4720 | 3.7 | 12745 |
| 10 | 500 | 0.0504 | 0.1977 | 0.7300 | 4.1 | 13224 |
| 25 | 1250 | 0.1290 | 0.4565 | 6.6711 | 4.1 | 5590 |
| 50 | 2500 | 0.0364 | 0.1652 | 0.7666 | 4.0 | 19232 |

You can also click **`RUN A* BENCHMARK`** directly inside the game's GOAP Inspector panel to measure performance live on your hardware.

---

## Windows (.exe) & WebGL (itch.io) Export

1. Open `Assets/Scenes/CyberpunkSandbox.unity` in Unity 6.6.
2. **Windows 64-bit (`NEON_PROTOCOL.exe`):** From the top menu run **Tools → GOAP Sandbox → Build Windows 64-bit (Builds/Windows)** and zip the `Builds/Windows/` folder to share with friends or publish on GitHub Releases.
3. **WebGL (itch.io):** Run **Tools → GOAP Sandbox → Build WebGL (Builds/WebGL)** (automatically configures Gzip compression, Decompression Fallback, code stripping, and Always Included URP shaders), then zip the contents of `Builds/WebGL/` and upload as an HTML project on itch.io.

---

## Author

Built as part of an **AI & Game Technology** portfolio (BSc in AI & Computing).


---

## License & Copyright

Copyright © 2026 **Gio (`TheRealGGIOVI`)**. All Rights Reserved.  
This repository is published strictly for academic and portfolio evaluation. See [LICENSE](LICENSE) for full terms.
