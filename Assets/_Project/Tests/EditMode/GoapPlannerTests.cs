using System.Collections.Generic;
using GoapSandbox.GOAP;
using NUnit.Framework;

namespace GoapSandbox.Tests
{
    public sealed class GoapPlannerTests
    {
        [Test]
        public void WorldState_EqualityAndHashCode_AreOrderIndependent()
        {
            WorldState a = new WorldState().Set("HasAmmo", true).Set("HasTarget", false).Set("InCover", true);
            WorldState b = new WorldState().Set("InCover", true).Set("HasTarget", false).Set("HasAmmo", true);

            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        public void WorldState_WithApplied_DoesNotMutateOriginal()
        {
            WorldState original = new WorldState().Set("HasAmmo", false).Set("InCover", false);
            WorldState effects = new WorldState().Set("HasAmmo", true);

            WorldState applied = original.WithApplied(effects);

            Assert.IsFalse(original.Get("HasAmmo"));
            Assert.IsTrue(applied.Get("HasAmmo"));
            Assert.IsFalse(applied.Get("InCover"));
        }

        [Test]
        public void Plan_ChainsThreeActions_WhenOutOfAmmoAndOutOfRange()
        {
            WorldState current = new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", false)
                .Set("HasAmmo", false)
                .Set("TargetEliminated", false);

            GoapGoal goal = new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), 75f);

            var actions = new List<GoapAction>
            {
                new GoapAction("ResupplyAmmo", new WorldState(), new WorldState().Set("HasAmmo", true), 2f),
                new GoapAction("ChaseTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetInRange", true), 2f),
                new GoapAction("AttackTarget", new WorldState().Set("TargetInRange", true).Set("HasAmmo", true), new WorldState().Set("TargetEliminated", true), 1f)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(3, result.Actions.Count);
            Assert.AreEqual("AttackTarget", result.Actions[2].Name);
            Assert.AreEqual(5f, result.TotalCost, 0.001f);
        }

        [Test]
        public void Plan_ChoosesLowestCostRoute_BetweenCompetingChains()
        {
            WorldState current = new WorldState().Set("HasTarget", true).Set("TargetEliminated", false);
            GoapGoal goal = new GoapGoal("Eliminate", new WorldState().Set("TargetEliminated", true), 50f);

            var actions = new List<GoapAction>
            {
                new GoapAction("ExpensiveDirect", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetEliminated", true), 12f),
                new GoapAction("Flank", new WorldState().Set("HasTarget", true), new WorldState().Set("Flanked", true), 2f),
                new GoapAction("Ambush", new WorldState().Set("Flanked", true), new WorldState().Set("TargetEliminated", true), 3f)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.Actions.Count);
            Assert.AreEqual("Flank", result.Actions[0].Name);
            Assert.AreEqual("Ambush", result.Actions[1].Name);
            Assert.AreEqual(5f, result.TotalCost, 0.001f);
        }

        [Test]
        public void PlanBestGoal_PreemptsCombatWithSurvive_WhenHealthLow()
        {
            bool lowHealth = true;
            WorldState current = new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", true)
                .Set("HasAmmo", true)
                .Set("LowHealth", true)
                .Set("TargetEliminated", false);

            var goals = new List<GoapGoal>
            {
                new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), priorityEvaluator: () => 75f),
                new GoapGoal("Survive", new WorldState().Set("LowHealth", false), priorityEvaluator: () => lowHealth ? 100f : 0f)
            };

            var actions = new List<GoapAction>
            {
                new GoapAction("AttackTarget", new WorldState().Set("TargetInRange", true).Set("HasAmmo", true), new WorldState().Set("TargetEliminated", true), 1f),
                new GoapAction("UseMedInjector", new WorldState(), new WorldState().Set("LowHealth", false), 2f)
            };

            PlanResult result = new GoapPlanner().PlanBestGoal(current, goals, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("Survive", result.Goal.Name);
            Assert.AreEqual(1, result.Actions.Count);
            Assert.AreEqual("UseMedInjector", result.Actions[0].Name);
        }

        [Test]
        public void Plan_ReturnsFailure_WhenGoalIsUnreachable()
        {
            WorldState current = new WorldState().Set("HasKeycard", false);
            GoapGoal goal = new GoapGoal("OpenVault", new WorldState().Set("VaultOpen", true), 50f);

            var actions = new List<GoapAction>
            {
                new GoapAction("UnlockVault", new WorldState().Set("HasKeycard", true), new WorldState().Set("VaultOpen", true), 1f)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, result.Actions.Count);
        }

        [Test]
        public void Plan_RespectsProceduralPreconditionFiltering()
        {
            WorldState current = new WorldState().Set("TargetEliminated", false);
            GoapGoal goal = new GoapGoal("Eliminate", new WorldState().Set("TargetEliminated", true), 50f);

            var actions = new List<GoapAction>
            {
                new GoapAction("DisabledShortCut", new WorldState(), new WorldState().Set("TargetEliminated", true), 1f, proceduralPrecondition: () => false),
                new GoapAction("FallbackStrike", new WorldState(), new WorldState().Set("TargetEliminated", true), 6f, proceduralPrecondition: () => true)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("FallbackStrike", result.Actions[0].Name);
        }

        [Test]
        public void Plan_DroneScout_SelectsBroadcastAlarm_WhenTargetVisible()
        {
            WorldState current = new WorldState()
                .Set("HasTarget", true)
                .Set("AlarmBroadcasted", false)
                .Set("AreaSecured", false);

            var goals = new List<GoapGoal>
            {
                new GoapGoal("BroadcastIntruderAlert", new WorldState().Set("AlarmBroadcasted", true), 85f),
                new GoapGoal("PatrolSector", new WorldState().Set("AreaSecured", true), 10f)
            };

            var actions = new List<GoapAction>
            {
                new GoapAction("Patrol", new WorldState(), new WorldState().Set("AreaSecured", true), 2f),
                new GoapAction("BroadcastGlobalAlarm", new WorldState().Set("HasTarget", true), new WorldState().Set("AlarmBroadcasted", true), 1f)
            };

            PlanResult result = new GoapPlanner().PlanBestGoal(current, goals, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("BroadcastIntruderAlert", result.Goal.Name);
            Assert.AreEqual("BroadcastGlobalAlarm", result.Actions[0].Name);
        }

        [Test]
        public void Plan_HeavyEnforcer_TakesCoverBeforeRechargingShield()
        {
            WorldState current = new WorldState()
                .Set("InCover", false)
                .Set("LowShield", true);

            GoapGoal goal = new GoapGoal("Survive", new WorldState().Set("LowShield", false), 100f);

            var actions = new List<GoapAction>
            {
                new GoapAction("TakeCover", new WorldState(), new WorldState().Set("InCover", true), 1.2f),
                new GoapAction("RechargeShield", new WorldState().Set("InCover", true), new WorldState().Set("LowShield", false), 2.5f)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.Actions.Count);
            Assert.AreEqual("TakeCover", result.Actions[0].Name);
            Assert.AreEqual("RechargeShield", result.Actions[1].Name);
        }

        [Test]
        public void BenchmarkRunner_ExecutesAllTiers_WithValidMetrics()
        {
            List<BenchmarkTierResult> tiers = GoapBenchmarkRunner.RunSuite(new int[] { 5, 10 }, 10);

            Assert.AreEqual(2, tiers.Count);
            Assert.AreEqual(50, tiers[0].TotalPlans);
            Assert.AreEqual(100, tiers[1].TotalPlans);
            Assert.Greater(tiers[0].PlansPerSecond, 0.0);
            Assert.GreaterOrEqual(tiers[1].MaxMs, tiers[1].AvgMs);
        }

        [Test]
        public void Plan_CaptureTrace_RecordsExpandedNodesAndMarksWinningPath()
        {
            WorldState current = new WorldState()
                .Set("HasTarget", true)
                .Set("TargetInRange", false)
                .Set("HasAmmo", false)
                .Set("TargetEliminated", false);

            GoapGoal goal = new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), 75f);
            var actions = new List<GoapAction>
            {
                new GoapAction("ResupplyAmmo", new WorldState(), new WorldState().Set("HasAmmo", true), 2f),
                new GoapAction("ChaseTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetInRange", true), 2f),
                new GoapAction("AttackTarget", new WorldState().Set("TargetInRange", true).Set("HasAmmo", true), new WorldState().Set("TargetEliminated", true), 1f)
            };

            PlanResult result = new GoapPlanner().Plan(current, goal, actions, captureTrace: true);

            Assert.IsTrue(result.Success);
            Assert.IsNotNull(result.SearchTrace);
            Assert.GreaterOrEqual(result.SearchTrace.Count, 4);
            Assert.AreEqual("START", result.SearchTrace[0].ActionName);
            Assert.IsTrue(result.SearchTrace[0].IsOnWinningPath);
            Assert.IsTrue(result.SearchTrace[result.SearchTrace.Count - 1].IsOnWinningPath);
        }

        [Test]
        public void Plan_OmegaBoss_DeploysReinforcements_WhenInPhaseTwo()
        {
            WorldState current = new WorldState()
                .Set("BossPhaseTwo", true)
                .Set("ReinforcementsCalled", false)
                .Set("HasTarget", true)
                .Set("TargetEliminated", false);

            var goals = new List<GoapGoal>
            {
                new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), 75f),
                new GoapGoal("DeployReinforcements", new WorldState().Set("ReinforcementsCalled", true), 115f)
            };

            var actions = new List<GoapAction>
            {
                new GoapAction("SummonScoutDrones", new WorldState().Set("BossPhaseTwo", true), new WorldState().Set("ReinforcementsCalled", true), 0.8f),
                new GoapAction("AttackTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetEliminated", true), 1f)
            };

            PlanResult result = new GoapPlanner().PlanBestGoal(current, goals, actions);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("DeployReinforcements", result.Goal.Name);
            Assert.AreEqual("SummonScoutDrones", result.Actions[0].Name);
        }

        [Test]
        public void BenchmarkRunner_ExportCsvAndJson_ContainsAllTiers()
        {
            List<BenchmarkTierResult> tiers = GoapBenchmarkRunner.RunSuite(new int[] { 5, 10 }, 5);
            string csv = GoapBenchmarkRunner.ExportCsv(tiers);
            string json = GoapBenchmarkRunner.ExportJson(tiers);

            Assert.IsTrue(csv.Contains("AgentCount,TotalPlans,AvgMs"));
            Assert.IsTrue(csv.Contains("5,25,"));
            Assert.IsTrue(csv.Contains("10,50,"));
            Assert.IsTrue(json.Contains("\"tiers\":"));
            Assert.IsTrue(json.Contains("\"agentCount\": 10"));
        }

        [Test]
        public void Plan_DynamicGoalWeights_ChangesSelectedGoal()
        {
            float surviveWeight = 0.4f;
            float combatWeight = 1.6f;

            WorldState current = new WorldState()
                .Set("LowHealth", true)
                .Set("HasTarget", true)
                .Set("TargetEliminated", false);

            var goals = new List<GoapGoal>
            {
                new GoapGoal("Survive", new WorldState().Set("LowHealth", false), priorityEvaluator: () => 100f * surviveWeight),
                new GoapGoal("EliminateThreat", new WorldState().Set("TargetEliminated", true), priorityEvaluator: () => 75f * combatWeight)
            };

            var actions = new List<GoapAction>
            {
                new GoapAction("UseMedInjector", new WorldState(), new WorldState().Set("LowHealth", false), 1f),
                new GoapAction("StrikeTarget", new WorldState().Set("HasTarget", true), new WorldState().Set("TargetEliminated", true), 1f)
            };

            PlanResult first = new GoapPlanner().PlanBestGoal(current, goals, actions);
            Assert.AreEqual("EliminateThreat", first.Goal.Name);

            surviveWeight = 2.0f;
            PlanResult second = new GoapPlanner().PlanBestGoal(current, goals, actions);
            Assert.AreEqual("Survive", second.Goal.Name);
        }
    }
}
