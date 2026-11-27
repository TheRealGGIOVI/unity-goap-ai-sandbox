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

    public sealed class SectorBlueprint
    {
        public int SectorNumber;
        public List<WallDef> Walls = new List<WallDef>();
        public List<DoorDef> Doors = new List<DoorDef>();
        public List<Vector3> TerminalPositions = new List<Vector3>();
        public List<TurretDef> Turrets = new List<TurretDef>();
        public List<AgentSpawnDef> Agents = new List<AgentSpawnDef>();
        public List<Vector3> PatrolWaypoints = new List<Vector3>();
    }

    /// <summary>
    /// Architectural room, corridor, laser-door, and encounter blueprints for all 4 Cyberpunk sectors.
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
                default: return BuildSector01();
            }
        }

        private static SectorBlueprint BuildSector01()
        {
            var bp = new SectorBlueprint { SectorNumber = 1 };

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
            var bp = new SectorBlueprint { SectorNumber = 2 };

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
            var bp = new SectorBlueprint { SectorNumber = 3 };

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
            var bp = new SectorBlueprint { SectorNumber = 4 };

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
    }
}
