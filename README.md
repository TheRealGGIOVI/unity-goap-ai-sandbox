# Unity GOAP AI Sandbox

> **Goal-Oriented Action Planning (GOAP) from scratch in Unity 6 (C#)** — a 4-sector Cyberpunk stealth-tactical infiltration game & AI engineering sandbox featuring a custom Binary Min-Heap A\* planner, runtime-baked NavMesh pathfinding, 3 distinct AI archetypes, Netrunner abilities, a live 3D-backdrop Main Menu, A\* Benchmark Lab, Codex, Pause/Settings, procedural SFX/ambient synth, URP Post-Processing, and NUnit test coverage.

[![Engine](https://img.shields.io/badge/Unity-6.6%20(URP)-000000?style=flat&logo=unity)](https://unity.com/)
[![Language](https://img.shields.io/badge/Language-C%23%209.0-239120?style=flat&logo=csharp)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![AI Architecture](https://img.shields.io/badge/AI-GOAP%20%2B%20A*-blue?style=flat)](#architecture)
[![Tests](https://img.shields.io/badge/Unit%20Tests-10%2F10%20Passing-brightgreen?style=flat)](#unit-tests--empirical-benchmarks)

---

## Key Features

### AI & Game Technology
- **Pure C# GOAP Core (`GoapSandbox.GOAP`):** Zero `MonoBehaviour` coupling in `WorldState`, `GoapAction`, `GoapGoal`, and the Forward A\* `GoapPlanner`, enabling standalone unit testing and microsecond-level profiling.
- **Runtime NavMesh Baking (`RuntimeNavMeshBaker`):** Dynamically collects procedural arena colliders and marks obstacles as non-walkable via `UnityEngine.AI.NavMeshBuilder`, so agents navigate around cover blocks and stations via `NavMeshAgent`.
- **Three Distinct AI Archetypes:**
  - **Standard Guard (`SEC-UNIT`):** Patrols sectors, investigates acoustic pings, chases & engages with ranged laser fire, and dynamically chains `ResupplyAmmo`, `RechargeShield`, or `UseMedInjector`.
  - **Cyber-Drone Scout (`SCOUT-DRONE`):** Fast-hovering aerial unit with a wide `130°` vision cone; does not fire, instead prioritizes `BroadcastIntruderAlert` (`BroadcastGlobalAlarm`) to alert all active units across the sector.
  - **Heavy Enforcer (`HEAVY-ENF`):** High-armor suppressive unit whose survival GOAP rules require claiming occluded cover (`TakeCover`) before recharging shield or healing.
- **Tactical Perception & Squad Coordination:**
  - Raycast-occluded 3D ground vision cones (`VisionConeVisualizer`) with sighting grace period (`0.35s`) and color-coded alert states (Cyan = Patrol, Amber = Investigating/Sighting, Red = Combat).
  - Squad radio alerts with visual shockwaves + fallen-ally discovery (`CheckForFallenAllies`).

### Cyberpunk Gameplay & Polish
- **Pre-Game Main Menu & Pause System (`NEON PROTOCOL`):** Live orbiting 3D Cyberpunk arena backdrop with patrolling guards, 4-sector briefing cards with persisted Best Rank/Score (`PlayerPrefs`), 3 Difficulty modes (`Scout`, `Operative`, `Netrunner`), Interactive A\* Benchmark Lab with live bar charts, Controls & AI Codex, and ESC Pause/Settings.
- **4 Progressive Sectors:** Hack all Orange Data Terminals (`E` for speed boost) to unlock the Green Extraction Zone, escalating up to **Sector 04 // Omega Vault** with dual Scout Drones, Heavy Enforcers, and crossfire Security Turrets.
- **Netrunner Toolkit:**
  - **Dash (`Left Shift`):** Burst evasion with cooldown.
  - **EMP Blast (`Q`):** Disables nearby guards, drones, and turrets for `4.5s`.
  - **Optical Cloak (`C`):** Temporary holographic invisibility draining Netrunner energy.
  - **Stealth Takedown (`F`):** Silent neutralization from behind or on EMP-stunned units.
  - **Hackable Security Turrets (`Hold E`):** Flip hostile turrets to allied green units that fire on corporate security.
  - **Acoustic Decoy Ping (`Left Click`):** Lure patrolling units away from objectives.
- **uGUI Cyberpunk HUD & Live Inspector (`[TAB]`):** Real-time goal, action, plan queue, A\* metrics (`Nodes`, `ms`), stress-test triggers (`-45 DMG`, `0 AMMO`, `REPLAN`), in-game benchmark modal, and `S / A / B / C` stealth ranking.
- **Procedural Audio & URP Post-Processing:** Synthesized WebGL-friendly SFX (`CyberpunkAudioSynth`) and runtime ACES Tonemapping + Bloom + Vignette + Chromatic Aberration pulses (`CyberpunkVFXManager`).

---

## Controls

| Input | Action |
|---|---|
| `W A S D` / Arrows | Move Cyber-Intruder |
| `Left Shift` | Cyber-Dash |
| `Q` | EMP Blast (35 Energy, stuns units & turrets) |
| `C` | Toggle Optical Cloak (drains Energy, hides from vision) |
| `F` | Stealth Takedown (behind unaware unit or on EMP'd unit) |
| `Hold E` | Fast-hack Data Terminal / Hack Security Turret |
| `Left Click` (arena) | Emit Acoustic Decoy Ping |
| `Tab` | Toggle Live GOAP A\* Inspector |
| `Esc` | Pause / Settings / Codex Menu |

---

## Architecture

```text
Assets/
└── _Project/
    ├── Scripts/
    │   ├── GOAP/                 # Pure C# assembly (GoapSandbox.GOAP.asmdef)
    │   │   ├── WorldState.cs
    │   │   ├── GoapAction.cs
    │   │   ├── GoapGoal.cs
    │   │   ├── GoapPlanner.cs
    │   │   └── GoapBenchmarkRunner.cs
    │   ├── Core/                 # Arena bootstrapper, runtime NavMesh baker, belief keys
    │   ├── Agents/               # TacticalGoapAgent, AgentMotor, AgentSensors, IntruderController, Archetypes
    │   ├── Actions/              # Modular IActionStrategy implementations (Patrol, Chase, Attack, TakeCover, Alarm...)
    │   ├── Gameplay/             # HackTerminal, ExtractionZone, SecurityTurret, LevelManager (Scoring/Rank)
    │   ├── Audio/                # Procedural SFX synthesizer (CyberpunkAudioSynth)
    │   ├── VFX/                  # URP Post-Processing Volume & shockwaves/sparks (CyberpunkVFXManager)
    │   ├── UI/                   # uGUI Cyberpunk HUD & live GOAP inspector (CyberpunkHUDController)
    │   ├── Debug/                # Raycast-clipped 3D ground vision cone visualizer
    │   └── Editor/               # WebGL release settings & build pipeline (WebGLBuildPipeline)
    └── Tests/
        └── EditMode/             # NUnit EditMode test suite (GoapPlannerTests.cs)
```

---

## Unit Tests & Empirical Benchmarks

### NUnit EditMode Test Suite
Located in [`GoapPlannerTests.cs`](Assets/_Project/Tests/EditMode/GoapPlannerTests.cs) (`10 / 10` passing):
- Order-independent `WorldState` equality & hashing, non-mutating effect application
- Multi-step A\* chaining (`ResupplyAmmo -> ChaseTarget -> AttackTarget`)
- Lowest-cost route selection & unreachable goal handling
- Dynamic goal preemption (`Survive` overriding `EliminateThreat`)
- Procedural precondition filtering
- Archetype-specific plans (`DroneScout` global alarm, `HeavyEnforcer` `TakeCover -> RechargeShield`)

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

## WebGL Export (itch.io)

1. Open `Assets/Scenes/CyberpunkSandbox.unity` in Unity 6.6.
2. From the top menu run **Tools → GOAP Sandbox → Build WebGL (Builds/WebGL)** (automatically configures Gzip compression, Decompression Fallback, and engine/managed code stripping).
3. Zip the contents of `Builds/WebGL/` and upload to itch.io with **Embed in page** enabled.

---

## Author

Built as part of an **AI & Game Technology** portfolio (BSc in AI & Computing).
