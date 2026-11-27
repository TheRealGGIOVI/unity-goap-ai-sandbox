using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace GoapSandbox.GOAP
{
    /// <summary>
    /// Aggregated empirical metrics for a single agent-count tier in the GOAP A* benchmark suite.
    /// </summary>
    public sealed class BenchmarkTierResult
    {
        public int AgentCount { get; }
        public int TotalPlans { get; }
        public double AvgMs { get; }
        public double P95Ms { get; }
        public double MaxMs { get; }
        public double AvgNodesExpanded { get; }
        public double PlansPerSecond { get; }

        public BenchmarkTierResult(
            int agentCount,
            int totalPlans,
            double avgMs,
            double p95Ms,
            double maxMs,
            double avgNodesExpanded,
            double plansPerSecond)
        {
            AgentCount = agentCount;
            TotalPlans = totalPlans;
            AvgMs = avgMs;
            P95Ms = p95Ms;
            MaxMs = maxMs;
            AvgNodesExpanded = avgNodesExpanded;
            PlansPerSecond = plansPerSecond;
        }
    }

    /// <summary>
    /// Pure C# benchmark suite measuring A* GOAP planning latency and node expansion across agent counts.
    /// </summary>
    public static class GoapBenchmarkRunner
    {
        private static readonly int[] DefaultAgentCounts = new int[] { 5, 10, 25, 50 };

        public static List<BenchmarkTierResult> RunSuite(int[] agentCounts = null, int ticksPerAgent = 50)
        {
            int[] tiers = agentCounts ?? DefaultAgentCounts;
            var results = new List<BenchmarkTierResult>(tiers.Length);
            var planner = new GoapPlanner();

            // Warm up JIT once before measuring.
            RunWarmup(planner);

            for (int t = 0; t < tiers.Length; t++)
            {
                int count = tiers[t];
                results.Add(RunTier(planner, count, ticksPerAgent));
            }

            return results;
        }

        private static void RunWarmup(GoapPlanner planner)
        {
            var scenarios = BuildArchetypeTemplates();
            for (int i = 0; i < scenarios.Count; i++)
            {
                ArchetypeTemplate tpl = scenarios[i];
                planner.PlanBestGoal(tpl.States[0], tpl.Goals, tpl.Actions);
            }
        }

        private static BenchmarkTierResult RunTier(GoapPlanner planner, int agentCount, int ticksPerAgent)
        {
            var templates = BuildArchetypeTemplates();
            int totalPlans = agentCount * ticksPerAgent;
            var latenciesMs = new List<double>(totalPlans);
            long totalNodes = 0;

            var totalWatch = Stopwatch.StartNew();

            for (int tick = 0; tick < ticksPerAgent; tick++)
            {
                for (int a = 0; a < agentCount; a++)
                {
                    ArchetypeTemplate tpl = templates[a % templates.Count];
                    WorldState state = tpl.States[(a + tick) % tpl.States.Count];

                    PlanResult res = planner.PlanBestGoal(state, tpl.Goals, tpl.Actions);
                    latenciesMs.Add(res.ElapsedMilliseconds);
                    totalNodes += res.NodesExpanded;
                }
            }

            totalWatch.Stop();

            latenciesMs.Sort();
            double sumMs = 0.0;
            double maxMs = 0.0;
            for (int i = 0; i < latenciesMs.Count; i++)
            {
                double val = latenciesMs[i];
                sumMs += val;
                if (val > maxMs) maxMs = val;
            }

            double avgMs = totalPlans > 0 ? sumMs / totalPlans : 0.0;
            int p95Idx = totalPlans > 0 ? Math.Min(totalPlans - 1, (int)Math.Floor(totalPlans * 0.95)) : 0;
            double p95Ms = totalPlans > 0 ? latenciesMs[p95Idx] : 0.0;
            double avgNodes = totalPlans > 0 ? (double)totalNodes / totalPlans : 0.0;
            double totalSec = Math.Max(0.000001, totalWatch.Elapsed.TotalSeconds);
            double plansPerSec = totalPlans / totalSec;

            return new BenchmarkTierResult(agentCount, totalPlans, avgMs, p95Ms, maxMs, avgNodes, plansPerSec);
        }

        public static string FormatMarkdownTable(IReadOnlyList<BenchmarkTierResult> results)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| Agents | Total Plans | Avg (ms) | P95 (ms) | Max (ms) | Avg Nodes | Throughput (plans/s) |");
            sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
            for (int i = 0; i < results.Count; i++)
            {
                BenchmarkTierResult r = results[i];
                sb.AppendLine(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "| {0} | {1} | {2:0.0000} | {3:0.0000} | {4:0.0000} | {5:0.0} | {6:0} |",
                    r.AgentCount, r.TotalPlans, r.AvgMs, r.P95Ms, r.MaxMs, r.AvgNodesExpanded, r.PlansPerSecond));
            }
            return sb.ToString();
        }

        public static string FormatCompactSummary(IReadOnlyList<BenchmarkTierResult> results)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < results.Count; i++)
            {
                BenchmarkTierResult r = results[i];
                sb.AppendLine(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "{0,2} agents ({1,4} plans): Avg {2:0.0000} ms | P95 {3:0.0000} ms | Max {4:0.0000} ms | {5:0.0} nodes | {6:0} plans/s",
                    r.AgentCount, r.TotalPlans, r.AvgMs, r.P95Ms, r.MaxMs, r.AvgNodesExpanded, r.PlansPerSecond));
            }
            return sb.ToString();
        }

        public static string ExportCsv(IReadOnlyList<BenchmarkTierResult> results)
        {
            var sb = new StringBuilder();
            sb.AppendLine("AgentCount,TotalPlans,AvgMs,P95Ms,MaxMs,AvgNodesExpanded,PlansPerSecond");
            if (results == null) return sb.ToString();

            for (int i = 0; i < results.Count; i++)
            {
                BenchmarkTierResult r = results[i];
                sb.AppendLine(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "{0},{1},{2:0.0000},{3:0.0000},{4:0.0000},{5:0.00},{6:0.0}",
                    r.AgentCount, r.TotalPlans, r.AvgMs, r.P95Ms, r.MaxMs, r.AvgNodesExpanded, r.PlansPerSecond));
            }
            return sb.ToString();
        }

        public static string ExportJson(IReadOnlyList<BenchmarkTierResult> results)
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "  \"generatedUtc\": \"{0:O}\",",
                DateTime.UtcNow));
            sb.AppendLine("  \"tiers\": [");

            int count = results != null ? results.Count : 0;
            for (int i = 0; i < count; i++)
            {
                BenchmarkTierResult r = results[i];
                string comma = i < count - 1 ? "," : string.Empty;
                sb.AppendLine(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "    {{ \"agentCount\": {0}, \"totalPlans\": {1}, \"avgMs\": {2:0.0000}, \"p95Ms\": {3:0.0000}, \"maxMs\": {4:0.0000}, \"avgNodesExpanded\": {5:0.00}, \"plansPerSecond\": {6:0.0} }}{7}",
                    r.AgentCount, r.TotalPlans, r.AvgMs, r.P95Ms, r.MaxMs, r.AvgNodesExpanded, r.PlansPerSecond, comma));
            }

            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private sealed class ArchetypeTemplate
        {
            public List<GoapGoal> Goals;
            public List<GoapAction> Actions;
            public List<WorldState> States;
        }

        private static List<ArchetypeTemplate> BuildArchetypeTemplates()
        {
            var list = new List<ArchetypeTemplate>(3);

            // 1. Standard Guard
            list.Add(new ArchetypeTemplate
            {
                Goals = new List<GoapGoal>
                {
                    new GoapGoal("Survive", new WorldState().Set("LowHealth", false).Set("LowShield", false), 100f),
                    new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), 75f),
                    new GoapGoal("InvestigatePing", new WorldState().Set("HasPendingPing", false), 45f),
                    new GoapGoal("PatrolSector", new WorldState().Set("AreaSecured", true), 10f)
                },
                Actions = new List<GoapAction>
                {
                    new GoapAction("Patrol", new WorldState(), new WorldState().Set("AreaSecured", true), 2f),
                    new GoapAction("InvestigateAcousticPing", new WorldState().Set("HasPendingPing", true), new WorldState().Set("HasPendingPing", false), 1f),
                    new GoapAction("ChaseTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetInRange", true), 2f),
                    new GoapAction("AttackTarget", new WorldState().Set("TargetInRange", true).Set("HasAmmo", true), new WorldState().Set("TargetEliminated", true), 1f),
                    new GoapAction("ResupplyAmmo", new WorldState(), new WorldState().Set("HasAmmo", true), 2.5f),
                    new GoapAction("RechargeShield", new WorldState(), new WorldState().Set("LowShield", false), 2.5f),
                    new GoapAction("UseMedInjector", new WorldState(), new WorldState().Set("LowHealth", false), 2.5f)
                },
                States = BuildVariedStates(includeCover: false, includeAlarm: false)
            });

            // 2. Drone Scout
            list.Add(new ArchetypeTemplate
            {
                Goals = new List<GoapGoal>
                {
                    new GoapGoal("Survive", new WorldState().Set("LowShield", false), 100f),
                    new GoapGoal("BroadcastIntruderAlert", new WorldState().Set("AlarmBroadcasted", true), 85f),
                    new GoapGoal("InvestigatePing", new WorldState().Set("HasPendingPing", false), 45f),
                    new GoapGoal("PatrolSector", new WorldState().Set("AreaSecured", true), 10f)
                },
                Actions = new List<GoapAction>
                {
                    new GoapAction("Patrol", new WorldState(), new WorldState().Set("AreaSecured", true), 2f),
                    new GoapAction("InvestigateAcousticPing", new WorldState().Set("HasPendingPing", true), new WorldState().Set("HasPendingPing", false), 1f),
                    new GoapAction("BroadcastGlobalAlarm", new WorldState().Set("HasTarget", true), new WorldState().Set("AlarmBroadcasted", true), 1f),
                    new GoapAction("RechargeShield", new WorldState(), new WorldState().Set("LowShield", false), 2.5f)
                },
                States = BuildVariedStates(includeCover: false, includeAlarm: true)
            });

            // 3. Heavy Enforcer (TakeCover before survival stations when exposed)
            list.Add(new ArchetypeTemplate
            {
                Goals = new List<GoapGoal>
                {
                    new GoapGoal("Survive", new WorldState().Set("LowHealth", false).Set("LowShield", false), 100f),
                    new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), 75f),
                    new GoapGoal("InvestigatePing", new WorldState().Set("HasPendingPing", false), 45f),
                    new GoapGoal("PatrolSector", new WorldState().Set("AreaSecured", true), 10f)
                },
                Actions = new List<GoapAction>
                {
                    new GoapAction("Patrol", new WorldState(), new WorldState().Set("AreaSecured", true), 2f),
                    new GoapAction("InvestigateAcousticPing", new WorldState().Set("HasPendingPing", true), new WorldState().Set("HasPendingPing", false), 1f),
                    new GoapAction("TakeCover", new WorldState(), new WorldState().Set("InCover", true), 1.5f),
                    new GoapAction("ChaseTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetInRange", true), 2f),
                    new GoapAction("AttackTarget", new WorldState().Set("TargetInRange", true).Set("HasAmmo", true), new WorldState().Set("TargetEliminated", true), 1f),
                    new GoapAction("ResupplyAmmo", new WorldState(), new WorldState().Set("HasAmmo", true), 2.5f),
                    new GoapAction("RechargeShield", new WorldState().Set("InCover", true), new WorldState().Set("LowShield", false), 2.5f),
                    new GoapAction("UseMedInjector", new WorldState().Set("InCover", true), new WorldState().Set("LowHealth", false), 2.5f)
                },
                States = BuildVariedStates(includeCover: true, includeAlarm: false)
            });

            return list;
        }

        private static List<WorldState> BuildVariedStates(bool includeCover, bool includeAlarm)
        {
            var states = new List<WorldState>(5);

            // State 0: Low health + low shield (multi-step survival)
            states.Add(new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", false)
                .Set("TargetEliminated", false)
                .Set("HasAmmo", false)
                .Set("LowHealth", true)
                .Set("LowShield", true)
                .Set("InCover", false)
                .Set("HasPendingPing", false)
                .Set("AreaSecured", false)
                .Set("AlarmBroadcasted", false));

            // State 1: Target spotted, out of ammo (ResupplyAmmo -> ChaseTarget -> AttackTarget)
            states.Add(new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", false)
                .Set("TargetEliminated", false)
                .Set("HasAmmo", false)
                .Set("LowHealth", false)
                .Set("LowShield", false)
                .Set("InCover", includeCover ? false : true)
                .Set("HasPendingPing", false)
                .Set("AreaSecured", false)
                .Set("AlarmBroadcasted", includeAlarm ? false : true));

            // State 2: Target in range with ammo
            states.Add(new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", true)
                .Set("TargetEliminated", false)
                .Set("HasAmmo", true)
                .Set("LowHealth", false)
                .Set("LowShield", false)
                .Set("InCover", false)
                .Set("HasPendingPing", false)
                .Set("AreaSecured", false)
                .Set("AlarmBroadcasted", false));

            // State 3: Acoustic ping / fallen ally alert
            states.Add(new WorldState()
                .Set("HasTarget", false)
                .Set("TargetInRange", false)
                .Set("TargetEliminated", false)
                .Set("HasAmmo", true)
                .Set("LowHealth", false)
                .Set("LowShield", false)
                .Set("InCover", false)
                .Set("HasPendingPing", true)
                .Set("AreaSecured", false)
                .Set("AlarmBroadcasted", false));

            // State 4: Calm patrol
            states.Add(new WorldState()
                .Set("HasTarget", false)
                .Set("TargetInRange", false)
                .Set("TargetEliminated", false)
                .Set("HasAmmo", true)
                .Set("LowHealth", false)
                .Set("LowShield", false)
                .Set("InCover", false)
                .Set("HasPendingPing", false)
                .Set("AreaSecured", false)
                .Set("AlarmBroadcasted", false));

            return states;
        }
    }
}
