using System.Collections.Generic;
using GoapSandbox.Agents;
using UnityEngine;

namespace GoapSandbox.Core
{
    public struct WallDef
    {
        public string Name;
        public Vector3 Position;
        public Vector3 Scale;
        public bool IsMagenta;
        public bool IsCoverBlock;
    }

    public struct DoorDef
    {
        public Vector3 Position;
        public float Yaw;
        public float Width;
    }

    public struct TurretDef
    {
        public Vector3 Position;
        public float Yaw;
    }

    public struct AgentSpawnDef
    {
        public string Id;
        public AgentArchetype Archetype;
        public Vector3 Position;
    }

    public struct CameraDef
    {
        public Vector3 Position;
        public float BaseYaw;
        public float SweepAngle;
        public float Range;
    }

    public struct VentPairDef
    {
        public Vector3 PointA;
        public Vector3 PointB;
    }

    public sealed class SectorBlueprint
    {
        public int SectorNumber;
        public string SectorTitle;
        public bool IsBossSector;
        public List<WallDef> Walls = new List<WallDef>();
        public List<DoorDef> Doors = new List<DoorDef>();
        public List<Vector3> TerminalPositions = new List<Vector3>();
        public List<TurretDef> Turrets = new List<TurretDef>();
        public List<AgentSpawnDef> Agents = new List<AgentSpawnDef>();
        public List<Vector3> PatrolWaypoints = new List<Vector3>();
        public List<CameraDef> Cameras = new List<CameraDef>();
        public List<VentPairDef> Vents = new List<VentPairDef>();
    }

    /// <summary>
    /// Architectural room, corridor, laser-door, camera, vent, and encounter blueprints for Sectors 1-5 + Endless Grid.
    /// Arena bounds: X/Z in [-14, +14] with minimum 2.4m corridor clearances for NavMesh navigation.
    /// </summary>
    public static class SectorLayouts
    {
        public static SectorBlueprint GetSector(int sector)
        {
            switch (sector)
            {
                case 2: return BuildSector02();
                case 3: return BuildSector03();
                case 4: return BuildSector04();
                case 5: return BuildSector05();
                default: return BuildSector01();
            }
        }

        private static SectorBlueprint BuildSector01()
        {
            var bp = new SectorBlueprint { SectorNumber = 1, SectorTitle = "SECTOR 01 // RECON GRID" };

            // Central server island + East/West wing dividers forming clear stealth lanes
            bp.Walls.Add(new WallDef { Name = "ServerIsland", Position = new Vector3(0f, 1.1f, 2f), Scale = new Vector3(4.4f, 2.2f, 1.4f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "WestWingWall", Position = new Vector3(-7.0f, 1.1f, -2.5f), Scale = new Vector3(1.2f, 2.2f, 6.0f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "EastWingWall", Position = new Vector3(7.0f, 1.1f, -2.5f), Scale = new Vector3(1.2f, 2.2f, 6.0f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "NorthPartition", Position = new Vector3(-5.0f, 1.1f, 6.2f), Scale = new Vector3(4.0f, 2.2f, 1.1f), IsMagenta = true, IsCoverBlock = true });

            // East shortcut corridor gated by a hackable laser security door
            bp.Doors.Add(new DoorDef { Position = new Vector3(10.8f, 0f, -2.5f), Yaw = 0f, Width = 5.4f });

            bp.TerminalPositions.Add(new Vector3(-10.5f, 0.75f, 0f));
            bp.TerminalPositions.Add(new Vector3(10.5f, 0.75f, 2.5f));

            bp.Turrets.Add(new TurretDef { Position = new Vector3(-2.8f, 0f, 7.6f), Yaw = 180f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(4.2f, 0f, 9.2f), BaseYaw = 195f, SweepAngle = 70f, Range = 10.5f });
            bp.Vents.Add(new VentPairDef { PointA = new Vector3(-10.8f, 0.05f, -9.2f), PointB = new Vector3(-10.8f, 0.05f, 4.8f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-8.5f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(8.5f, 1f, 8.2f) });

            bp.PatrolWaypoints.Add(new Vector3(-10f, 0f, 7.5f));
            bp.PatrolWaypoints.Add(new Vector3(4f, 0f, 7.5f));
            bp.PatrolWaypoints.Add(new Vector3(4f, 0f, -7.0f));
            bp.PatrolWaypoints.Add(new Vector3(-10f, 0f, -7.0f));

            return bp;
        }

        private static SectorBlueprint BuildSector02()
        {
            var bp = new SectorBlueprint { SectorNumber = 2, SectorTitle = "SECTOR 02 // FIREWALL NEXUS" };

            // Full East-West Firewall wall dividing South entry from North core with 3 choke gates
            bp.Walls.Add(new WallDef { Name = "Firewall_West", Position = new Vector3(-7.5f, 1.1f, 0.5f), Scale = new Vector3(6.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Firewall_East", Position = new Vector3(7.5f, 1.1f, 0.5f), Scale = new Vector3(6.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "SouthCover_L", Position = new Vector3(-4.5f, 1.1f, -5.5f), Scale = new Vector3(3.2f, 2.2f, 1.2f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "SouthCover_R", Position = new Vector3(4.5f, 1.1f, -5.5f), Scale = new Vector3(3.2f, 2.2f, 1.2f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "NorthPillar", Position = new Vector3(0f, 1.1f, 5.2f), Scale = new Vector3(3.6f, 2.2f, 1.2f), IsCoverBlock = true });

            // Central Firewall Laser Gate
            bp.Doors.Add(new DoorDef { Position = new Vector3(0f, 0f, 0.5f), Yaw = 0f, Width = 8.4f });

            bp.TerminalPositions.Add(new Vector3(-10.8f, 0.75f, -3.5f));
            bp.TerminalPositions.Add(new Vector3(10.8f, 0.75f, -3.5f));
            bp.TerminalPositions.Add(new Vector3(0f, 0.75f, 8.2f));

            bp.Turrets.Add(new TurretDef { Position = new Vector3(-10.5f, 0f, 6.2f), Yaw = 150f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(10.5f, 0f, 6.2f), Yaw = 210f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(-4.2f, 0f, 0.0f), BaseYaw = 180f, SweepAngle = 80f, Range = 10f });
            bp.Vents.Add(new VentPairDef { PointA = new Vector3(11.4f, 0.05f, -9.2f), PointB = new Vector3(7.2f, 0.05f, 3.6f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-8f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(8f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SCOUT-DRONE-01", Archetype = AgentArchetype.DroneScout, Position = new Vector3(0f, 1f, -3.0f) });

            bp.PatrolWaypoints.Add(new Vector3(-11.5f, 0f, 7.5f));
            bp.PatrolWaypoints.Add(new Vector3(11.5f, 0f, 7.5f));
            bp.PatrolWaypoints.Add(new Vector3(11.5f, 0f, -6.5f));
            bp.PatrolWaypoints.Add(new Vector3(-11.5f, 0f, -6.5f));

            return bp;
        }

        private static SectorBlueprint BuildSector03()
        {
            var bp = new SectorBlueprint { SectorNumber = 3, SectorTitle = "SECTOR 03 // CORE LOCKDOWN" };

            // U-shaped fortified inner vault + twin flanking corridor walls
            bp.Walls.Add(new WallDef { Name = "Vault_West", Position = new Vector3(-5.5f, 1.1f, 2.5f), Scale = new Vector3(1.2f, 2.2f, 6.5f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Vault_East", Position = new Vector3(5.5f, 1.1f, 2.5f), Scale = new Vector3(1.2f, 2.2f, 6.5f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Vault_North", Position = new Vector3(0f, 1.1f, 6.2f), Scale = new Vector3(12.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "SouthBunker", Position = new Vector3(0f, 1.1f, -6.0f), Scale = new Vector3(5.2f, 2.2f, 1.2f), IsCoverBlock = true });

            // Twin flanking laser security doors gating West & East corridors
            bp.Doors.Add(new DoorDef { Position = new Vector3(-9.8f, 0f, 2.5f), Yaw = 0f, Width = 7.4f });
            bp.Doors.Add(new DoorDef { Position = new Vector3(9.8f, 0f, 2.5f), Yaw = 0f, Width = 7.4f });

            bp.TerminalPositions.Add(new Vector3(-10.5f, 0.75f, -3.2f));
            bp.TerminalPositions.Add(new Vector3(10.5f, 0.75f, -3.2f));
            bp.TerminalPositions.Add(new Vector3(0f, 0.75f, 3.2f));

            bp.Turrets.Add(new TurretDef { Position = new Vector3(-2.6f, 0f, 0.5f), Yaw = 180f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(10.6f, 0f, -6.5f), Yaw = 230f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(-10.6f, 0f, -6.5f), Yaw = 130f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(-3.2f, 0f, 5.2f), BaseYaw = 150f, SweepAngle = 70f, Range = 10f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(3.2f, 0f, 5.2f), BaseYaw = 210f, SweepAngle = 70f, Range = 10f });
            bp.Vents.Add(new VentPairDef { PointA = new Vector3(-7.4f, 0.05f, -9.0f), PointB = new Vector3(-2.5f, 0.05f, 3.6f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-8.2f, 1f, 8.6f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(8.2f, 1f, 8.6f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SCOUT-DRONE-01", Archetype = AgentArchetype.DroneScout, Position = new Vector3(0f, 1f, 9.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "HEAVY-ENF-01", Archetype = AgentArchetype.HeavyEnforcer, Position = new Vector3(2.2f, 1f, 2.2f) });

            bp.PatrolWaypoints.Add(new Vector3(0f, 0f, -2.5f));
            bp.PatrolWaypoints.Add(new Vector3(8.0f, 0f, -2.5f));
            bp.PatrolWaypoints.Add(new Vector3(8.0f, 0f, 8.8f));
            bp.PatrolWaypoints.Add(new Vector3(-8.0f, 0f, 8.8f));
            bp.PatrolWaypoints.Add(new Vector3(-8.0f, 0f, -2.5f));

            return bp;
        }

        private static SectorBlueprint BuildSector04()
        {
            var bp = new SectorBlueprint { SectorNumber = 4, SectorTitle = "SECTOR 04 // OMEGA VAULT" };

            // 4-Room Corporate Omega Vault cross-corridor layout
            bp.Walls.Add(new WallDef { Name = "Cross_NW", Position = new Vector3(-5.8f, 1.1f, 4.5f), Scale = new Vector3(4.5f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Cross_NE", Position = new Vector3(5.8f, 1.1f, 4.5f), Scale = new Vector3(4.5f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Cross_SW", Position = new Vector3(-5.8f, 1.1f, -4.5f), Scale = new Vector3(4.5f, 2.2f, 1.2f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Cross_SE", Position = new Vector3(5.8f, 1.1f, -4.5f), Scale = new Vector3(4.5f, 2.2f, 1.2f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "CenterCore", Position = new Vector3(0f, 1.1f, 0f), Scale = new Vector3(3.4f, 2.2f, 3.4f), IsMagenta = true, IsCoverBlock = true });

            // Dual Laser Security Doors guarding inner North wings
            bp.Doors.Add(new DoorDef { Position = new Vector3(-11.0f, 0f, 4.5f), Yaw = 0f, Width = 5.4f });
            bp.Doors.Add(new DoorDef { Position = new Vector3(11.0f, 0f, 4.5f), Yaw = 0f, Width = 5.4f });

            bp.TerminalPositions.Add(new Vector3(-10.6f, 0.75f, -7.8f));
            bp.TerminalPositions.Add(new Vector3(10.6f, 0.75f, -7.8f));
            bp.TerminalPositions.Add(new Vector3(-10.6f, 0.75f, 7.6f));
            bp.TerminalPositions.Add(new Vector3(10.6f, 0.75f, 7.6f));

            bp.Turrets.Add(new TurretDef { Position = new Vector3(0f, 0f, 6.2f), Yaw = 180f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(-7.2f, 0f, -1.5f), Yaw = 140f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(7.2f, 0f, -1.5f), Yaw = 220f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(-4.0f, 0f, 3.6f), BaseYaw = 135f, SweepAngle = 75f, Range = 10f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(4.0f, 0f, 3.6f), BaseYaw = 225f, SweepAngle = 75f, Range = 10f });
            bp.Vents.Add(new VentPairDef { PointA = new Vector3(-11.4f, 0.05f, -10.5f), PointB = new Vector3(11.4f, 0.05f, 1.5f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-6.2f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SEC-UNIT-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(6.2f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SCOUT-DRONE-01", Archetype = AgentArchetype.DroneScout, Position = new Vector3(-6.0f, 1f, 0f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "SCOUT-DRONE-02", Archetype = AgentArchetype.DroneScout, Position = new Vector3(6.0f, 1f, 0f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "HEAVY-ENF-01", Archetype = AgentArchetype.HeavyEnforcer, Position = new Vector3(0f, 1f, -5.2f) });

            bp.PatrolWaypoints.Add(new Vector3(-8.5f, 0f, 1.5f));
            bp.PatrolWaypoints.Add(new Vector3(-8.5f, 0f, 8.5f));
            bp.PatrolWaypoints.Add(new Vector3(8.5f, 0f, 8.5f));
            bp.PatrolWaypoints.Add(new Vector3(8.5f, 0f, -7.2f));
            bp.PatrolWaypoints.Add(new Vector3(-8.5f, 0f, -7.2f));

            return bp;
        }

        private static SectorBlueprint BuildSector05()
        {
            var bp = new SectorBlueprint
            {
                SectorNumber = 5,
                SectorTitle = "SECTOR 05 // OMEGA CITADEL",
                IsBossSector = true
            };

            // Symmetrical Boss Sanctum Bastions
            bp.Walls.Add(new WallDef { Name = "Bastion_SW", Position = new Vector3(-5.8f, 1.1f, -5.0f), Scale = new Vector3(2.8f, 2.2f, 2.4f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Bastion_SE", Position = new Vector3(5.8f, 1.1f, -5.0f), Scale = new Vector3(2.8f, 2.2f, 2.4f), IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Bastion_NW", Position = new Vector3(-6.6f, 1.1f, 3.8f), Scale = new Vector3(2.4f, 2.2f, 3.0f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Bastion_NE", Position = new Vector3(6.6f, 1.1f, 3.8f), Scale = new Vector3(2.4f, 2.2f, 3.0f), IsMagenta = true, IsCoverBlock = true });
            bp.Walls.Add(new WallDef { Name = "Citadel_Altar", Position = new Vector3(0f, 1.1f, 1.2f), Scale = new Vector3(4.2f, 2.2f, 1.4f), IsMagenta = true, IsCoverBlock = true });

            bp.Doors.Add(new DoorDef { Position = new Vector3(-10.8f, 0f, 1.2f), Yaw = 0f, Width = 5.4f });
            bp.Doors.Add(new DoorDef { Position = new Vector3(10.8f, 0f, 1.2f), Yaw = 0f, Width = 5.4f });

            bp.TerminalPositions.Add(new Vector3(-10.6f, 0.75f, 7.6f));
            bp.TerminalPositions.Add(new Vector3(10.6f, 0.75f, 7.6f));
            bp.TerminalPositions.Add(new Vector3(0f, 0.75f, 9.2f));

            bp.Turrets.Add(new TurretDef { Position = new Vector3(-9.6f, 0f, -2.5f), Yaw = 135f });
            bp.Turrets.Add(new TurretDef { Position = new Vector3(9.6f, 0f, -2.5f), Yaw = 225f });

            bp.Cameras.Add(new CameraDef { Position = new Vector3(-3.6f, 0f, 7.2f), BaseYaw = 155f, SweepAngle = 70f, Range = 11f });
            bp.Cameras.Add(new CameraDef { Position = new Vector3(3.6f, 0f, 7.2f), BaseYaw = 205f, SweepAngle = 70f, Range = 11f });
            bp.Vents.Add(new VentPairDef { PointA = new Vector3(-11.2f, 0.05f, -9.6f), PointB = new Vector3(11.2f, 0.05f, -9.6f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "OMEGA-WARDEN", Archetype = AgentArchetype.OmegaWardenBoss, Position = new Vector3(0f, 1f, 5.5f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "CITADEL-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-8.2f, 1f, 7.8f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "CITADEL-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(8.2f, 1f, 7.8f) });

            bp.PatrolWaypoints.Add(new Vector3(-9.0f, 0f, 8.2f));
            bp.PatrolWaypoints.Add(new Vector3(9.0f, 0f, 8.2f));
            bp.PatrolWaypoints.Add(new Vector3(9.0f, 0f, -3.5f));
            bp.PatrolWaypoints.Add(new Vector3(-9.0f, 0f, -3.5f));

            return bp;
        }

        public static SectorBlueprint BuildEndlessWave(int wave, int seed)
        {
            var rng = new System.Random(seed + wave * 7919);
            int templateIdx = rng.Next(0, 4);
            bool bossWave = wave > 0 && wave % 3 == 0;

            var bp = new SectorBlueprint
            {
                SectorNumber = wave,
                SectorTitle = bossWave
                    ? $"ENDLESS WAVE {wave:00} // BOSS SURGE"
                    : $"ENDLESS WAVE {wave:00} // PROCEDURAL GRID",
                IsBossSector = bossWave
            };

            // Pick from 4 guaranteed navigable architectural wall templates
            if (templateIdx == 0)
            {
                bp.Walls.Add(new WallDef { Name = "Grid_Core", Position = new Vector3(0f, 1.1f, 0f), Scale = new Vector3(4.2f, 2.2f, 2.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Wing_W", Position = new Vector3(-6.8f, 1.1f, -3.5f), Scale = new Vector3(1.2f, 2.2f, 5.4f), IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Wing_E", Position = new Vector3(6.8f, 1.1f, 3.5f), Scale = new Vector3(1.2f, 2.2f, 5.4f), IsCoverBlock = true });
                bp.Doors.Add(new DoorDef { Position = new Vector3(10.8f, 0f, 3.5f), Yaw = 0f, Width = 5.4f });
            }
            else if (templateIdx == 1)
            {
                bp.Walls.Add(new WallDef { Name = "Gate_W", Position = new Vector3(-7.4f, 1.1f, 1.0f), Scale = new Vector3(6.0f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Gate_E", Position = new Vector3(7.4f, 1.1f, 1.0f), Scale = new Vector3(6.0f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "SouthPod", Position = new Vector3(0f, 1.1f, -5.8f), Scale = new Vector3(4.2f, 2.2f, 1.2f), IsCoverBlock = true });
                bp.Doors.Add(new DoorDef { Position = new Vector3(0f, 0f, 1.0f), Yaw = 0f, Width = 8.4f });
            }
            else if (templateIdx == 2)
            {
                bp.Walls.Add(new WallDef { Name = "Vault_W", Position = new Vector3(-5.6f, 1.1f, 2.2f), Scale = new Vector3(1.2f, 2.2f, 6.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Vault_E", Position = new Vector3(5.6f, 1.1f, 2.2f), Scale = new Vector3(1.2f, 2.2f, 6.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Vault_N", Position = new Vector3(0f, 1.1f, 5.8f), Scale = new Vector3(12.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Doors.Add(new DoorDef { Position = new Vector3(-9.8f, 0f, 2.2f), Yaw = 0f, Width = 7.4f });
                bp.Doors.Add(new DoorDef { Position = new Vector3(9.8f, 0f, 2.2f), Yaw = 0f, Width = 7.4f });
            }
            else
            {
                bp.Walls.Add(new WallDef { Name = "Cross_NW", Position = new Vector3(-5.6f, 1.1f, 4.4f), Scale = new Vector3(4.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Cross_NE", Position = new Vector3(5.6f, 1.1f, 4.4f), Scale = new Vector3(4.2f, 2.2f, 1.2f), IsMagenta = true, IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Cross_SW", Position = new Vector3(-5.6f, 1.1f, -4.4f), Scale = new Vector3(4.2f, 2.2f, 1.2f), IsCoverBlock = true });
                bp.Walls.Add(new WallDef { Name = "Cross_SE", Position = new Vector3(5.6f, 1.1f, -4.4f), Scale = new Vector3(4.2f, 2.2f, 1.2f), IsCoverBlock = true });
                bp.Doors.Add(new DoorDef { Position = new Vector3(0f, 0f, 4.4f), Yaw = 0f, Width = 6.6f });
            }

            Vector3[] termPool = new Vector3[]
            {
                new Vector3(-10.8f, 0.75f, -2.5f),
                new Vector3(10.8f, 0.75f, -2.5f),
                new Vector3(-10.8f, 0.75f, 7.6f),
                new Vector3(10.8f, 0.75f, 7.6f)
            };
            int termCount = Mathf.Clamp(2 + wave / 2, 2, 4);
            for (int i = 0; i < termCount; i++)
            {
                bp.TerminalPositions.Add(termPool[i]);
            }

            TurretDef[] turretPool = new TurretDef[]
            {
                new TurretDef { Position = new Vector3(0f, 0f, 7.8f), Yaw = 180f },
                new TurretDef { Position = new Vector3(-9.8f, 0f, -6.5f), Yaw = 135f },
                new TurretDef { Position = new Vector3(9.8f, 0f, -6.5f), Yaw = 225f }
            };
            int turretCount = Mathf.Clamp(1 + wave / 2, 1, 3);
            for (int i = 0; i < turretCount; i++)
            {
                bp.Turrets.Add(turretPool[i]);
            }

            bp.Cameras.Add(new CameraDef { Position = new Vector3(-4.0f, 0f, 8.6f), BaseYaw = 155f, SweepAngle = 75f, Range = 10.5f });
            if (wave % 2 == 0 || wave >= 3)
            {
                bp.Cameras.Add(new CameraDef { Position = new Vector3(4.0f, 0f, 8.6f), BaseYaw = 205f, SweepAngle = 75f, Range = 10.5f });
            }

            bp.Vents.Add(new VentPairDef { PointA = new Vector3(-11.2f, 0.05f, -9.6f), PointB = new Vector3(11.2f, 0.05f, 0.2f) });

            bp.Agents.Add(new AgentSpawnDef { Id = "WAVE-SEC-01", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(-8.2f, 1f, 8.2f) });
            bp.Agents.Add(new AgentSpawnDef { Id = "WAVE-SEC-02", Archetype = AgentArchetype.StandardGuard, Position = new Vector3(8.2f, 1f, 8.2f) });
            if (wave >= 2)
            {
                bp.Agents.Add(new AgentSpawnDef { Id = "WAVE-DRONE-01", Archetype = AgentArchetype.DroneScout, Position = new Vector3(-3.5f, 1f, 9.0f) });
            }
            if (wave >= 3 && !bossWave)
            {
                bp.Agents.Add(new AgentSpawnDef { Id = "WAVE-HEAVY-01", Archetype = AgentArchetype.HeavyEnforcer, Position = new Vector3(0f, 1f, 4.0f) });
            }
            if (wave >= 5)
            {
                bp.Agents.Add(new AgentSpawnDef { Id = "WAVE-DRONE-02", Archetype = AgentArchetype.DroneScout, Position = new Vector3(4.5f, 1f, 0f) });
            }
            if (bossWave)
            {
                bp.Agents.Add(new AgentSpawnDef { Id = "OMEGA-WARDEN", Archetype = AgentArchetype.OmegaWardenBoss, Position = new Vector3(0f, 1f, 4.2f) });
            }

            bp.PatrolWaypoints.Add(new Vector3(-9.5f, 0f, 8.0f));
            bp.PatrolWaypoints.Add(new Vector3(9.5f, 0f, 8.0f));
            bp.PatrolWaypoints.Add(new Vector3(9.5f, 0f, -6.5f));
            bp.PatrolWaypoints.Add(new Vector3(-9.5f, 0f, -6.5f));

            return bp;
        }
    }
}
