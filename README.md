# Unity GOAP AI Sandbox

> **Goal-Oriented Action Planning (GOAP) from scratch in Unity (C#)** — a real-time tactical AI simulation built with a Cyberpunk / Sci-Fi security theme, featuring custom A* action planning, dynamic world-state sensors, and live visual debugging.

[![Engine](https://img.shields.io/badge/Unity-6%20(URP)-000000?style=flat&logo=unity)](https://unity.com/)
[![Language](https://img.shields.io/badge/Language-C%23-239120?style=flat&logo=csharp)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![AI Architecture](https://img.shields.io/badge/AI-GOAP%20%2B%20A*-blue?style=flat)](#architecture)
[![Status](https://img.shields.io/badge/Status-In%20Development-yellow?style=flat)](#roadmap)

---

## Overview

This project is an engineering-focused sandbox exploring **Goal-Oriented Action Planning (GOAP)** in a 3D real-time environment. Rather than relying on rigid Finite State Machines (FSMs) or third-party AI packages, every agent dynamically synthesizes action sequences at runtime based on its current **beliefs**, **world state**, and **goal priorities**.

### Why GOAP?
In complex tactical scenarios (such as Cyberpunk/Sci-Fi security facilities), hardcoding transitions between *Patrol*, *Investigate*, *Take Cover*, *Recharge*, *Heal*, and *Flank* quickly leads to unmaintainable state explosions. GOAP decouples **what an agent wants** (*Goals*) from **how it achieves it** (*Actions*), allowing emergent behavior when the environment changes mid-plan.

---

## Planned Architecture

```text
Assets/
└── _Project/
    ├── Scripts/
    │   ├── Core/               # WorldState, Belief keys, Agent blackboards
    │   ├── GOAP/               # Planner (A*), Goal, Action, PlanNode, Cost heuristics
    │   ├── Agents/             # TacticalAgent, Sensors (Vision / Acoustic), Motor (NavMesh)
    │   ├── Actions/            # Modular actions (Patrol, Investigate, TakeCover, Attack, Recharge...)
    │   └── Debug/              # Runtime World-Space HUD, Plan Inspector, Gizmos
    ├── Scenes/                 # Tactical Sandbox Arena
    └── Materials/              # URP Neon / Sci-Fi prototyping materials
```

### Core Components
- **Custom GOAP Planner (A\*):** Searches backward/forward over available `GoapAction` preconditions and effects to find the minimum-cost valid plan.
- **Dynamic Cost & Utility Hooks:** Action costs scale with context (e.g., distance, remaining energy/ammo, threat level, cover availability).
- **Sensor & Belief System:** Agents update local beliefs from vision cones, acoustic pings, and squad alerts without coupling sensors directly to actions.
- **Real-Time AI Debugger:** In-game overlay displaying each agent's active goal, current plan queue, world-state beliefs, and replanning triggers.
- **Empirical Profiling:** Benchmarks comparing planning time, replan frequency, and scalability across multiple concurrent agents.

---

## Tech Stack

- **Engine:** Unity 6 (Universal Render Pipeline - URP)
- **Language:** C# (.NET)
- **Navigation:** Unity AI Navigation (`NavMeshAgent`)
- **Version Control:** Git + GitHub

---

## Roadmap

- [x] Repository & project setup
- [ ] Core `WorldState` & `GoapAction` / `GoapGoal` abstractions
- [ ] A* GOAP Planner + unit tests
- [ ] Tactical Sci-Fi Arena (NavMesh, cover nodes, energy/med stations, patrol waypoints)
- [ ] Agent sensors (vision cone, sound/ping detection) & modular actions
- [ ] Runtime Debug HUD (live plan & belief visualizer)
- [ ] Performance benchmarks & playable build (Windows / WebGL)

---

## Author

Built as part of an **AI & Game Technology** portfolio (BSc in AI & Computing).
