using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace GoapSandbox.GOAP
{
    /// <summary>
    /// Result of a GOAP planning query, including empirical metrics for profiling.
    /// </summary>
    public sealed class PlanResult
    {
        public bool Success { get; }
        public GoapGoal Goal { get; }
        public IReadOnlyList<GoapAction> Actions { get; }
        public float TotalCost { get; }
        public int NodesExpanded { get; }
        public double ElapsedMilliseconds { get; }

        public PlanResult(
            bool success,
            GoapGoal goal,
            IReadOnlyList<GoapAction> actions,
            float totalCost,
            int nodesExpanded,
            double elapsedMilliseconds)
        {
            Success = success;
            Goal = goal;
            Actions = actions;
            TotalCost = totalCost;
            NodesExpanded = nodesExpanded;
            ElapsedMilliseconds = elapsedMilliseconds;
        }
    }

    /// <summary>
    /// Forward A* GOAP Planner that synthesizes minimum-cost action sequences from current beliefs to a goal.
    /// </summary>
    public sealed class GoapPlanner
    {
        private sealed class PlanNode
        {
            public WorldState State { get; }
            public GoapAction Action { get; }
            public PlanNode Parent { get; }
            public float G { get; }
            public float H { get; }
            public float F => G + H;

            public PlanNode(WorldState state, GoapAction action, PlanNode parent, float g, float h)
            {
                State = state;
                Action = action;
                Parent = parent;
                G = g;
                H = h;
            }
        }

        private readonly int _maxIterations;

        public GoapPlanner(int maxIterations = 2048)
        {
            _maxIterations = maxIterations;
        }

        /// <summary>
        /// Evaluates goals in descending priority order and returns the first valid plan found.
        /// </summary>
        public PlanResult PlanBestGoal(
            WorldState currentState,
            IEnumerable<GoapGoal> goals,
            IReadOnlyList<GoapAction> availableActions)
        {
            var sortedGoals = new List<GoapGoal>(goals);
            sortedGoals.Sort((a, b) => b.GetPriority().CompareTo(a.GetPriority()));

            foreach (GoapGoal goal in sortedGoals)
            {
                if (goal.GetPriority() <= 0f) continue;
                if (currentState.Satisfies(goal.DesiredState)) continue;

                PlanResult result = Plan(currentState, goal, availableActions);
                if (result.Success)
                {
                    return result;
                }
            }

            return new PlanResult(false, null, Array.Empty<GoapAction>(), 0f, 0, 0.0);
        }

        /// <summary>
        /// Finds a minimum-cost sequence of actions from <paramref name="currentState"/> to <paramref name="goal"/>.
        /// </summary>
        public PlanResult Plan(
            WorldState currentState,
            GoapGoal goal,
            IReadOnlyList<GoapAction> availableActions)
        {
            var stopwatch = Stopwatch.StartNew();

            if (currentState.Satisfies(goal.DesiredState))
            {
                stopwatch.Stop();
                return new PlanResult(true, goal, Array.Empty<GoapAction>(), 0f, 0, stopwatch.Elapsed.TotalMilliseconds);
            }

            // Filter usable actions once per planning query.
            var usableActions = new List<GoapAction>(availableActions.Count);
            for (int i = 0; i < availableActions.Count; i++)
            {
                if (availableActions[i].IsAvailable())
                {
                    usableActions.Add(availableActions[i]);
                }
            }

            var openList = new List<PlanNode>();
            var bestCostByState = new Dictionary<WorldState, float>();

            var startNode = new PlanNode(
                currentState.Clone(),
                null,
                null,
                0f,
                currentState.CountUnsatisfied(goal.DesiredState));

            openList.Add(startNode);
            bestCostByState[startNode.State] = 0f;

            int nodesExpanded = 0;

            while (openList.Count > 0 && nodesExpanded < _maxIterations)
            {
                int bestIndex = 0;
                for (int i = 1; i < openList.Count; i++)
                {
                    if (openList[i].F < openList[bestIndex].F)
                    {
                        bestIndex = i;
                    }
                }

                PlanNode current = openList[bestIndex];
                openList.RemoveAt(bestIndex);

                if (bestCostByState.TryGetValue(current.State, out float recordedG) && current.G > recordedG)
                {
                    continue;
                }

                nodesExpanded++;

                if (current.State.Satisfies(goal.DesiredState))
                {
                    stopwatch.Stop();
                    List<GoapAction> plan = ReconstructPlan(current);
                    return new PlanResult(
                        true,
                        goal,
                        plan,
                        current.G,
                        nodesExpanded,
                        stopwatch.Elapsed.TotalMilliseconds);
                }

                for (int i = 0; i < usableActions.Count; i++)
                {
                    GoapAction action = usableActions[i];
                    if (!current.State.Satisfies(action.Preconditions))
                    {
                        continue;
                    }

                    WorldState nextState = current.State.WithApplied(action.Effects);
                    float nextG = current.G + action.GetCost();

                    if (bestCostByState.TryGetValue(nextState, out float existingG) && nextG >= existingG)
                    {
                        continue;
                    }

                    bestCostByState[nextState] = nextG;
                    float h = nextState.CountUnsatisfied(goal.DesiredState);
                    openList.Add(new PlanNode(nextState, action, current, nextG, h));
                }
            }

            stopwatch.Stop();
            return new PlanResult(false, goal, Array.Empty<GoapAction>(), 0f, nodesExpanded, stopwatch.Elapsed.TotalMilliseconds);
        }

        private static List<GoapAction> ReconstructPlan(PlanNode goalNode)
        {
            var actions = new List<GoapAction>();
            PlanNode cursor = goalNode;
            while (cursor != null && cursor.Action != null)
            {
                actions.Add(cursor.Action);
                cursor = cursor.Parent;
            }
            actions.Reverse();
            return actions;
        }
    }
}
