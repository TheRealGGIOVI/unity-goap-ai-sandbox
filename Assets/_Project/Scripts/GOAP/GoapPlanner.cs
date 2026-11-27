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
    /// Forward A* GOAP Planner using a binary min-heap open set to synthesize
    /// minimum-cost action sequences from current beliefs to a goal.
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
            public float F { get; }

            public PlanNode(WorldState state, GoapAction action, PlanNode parent, float g, float h)
            {
                State = state;
                Action = action;
                Parent = parent;
                G = g;
                H = h;
                F = g + h;
            }
        }

        private readonly struct UsableAction
        {
            public readonly GoapAction Action;
            public readonly float Cost;

            public UsableAction(GoapAction action, float cost)
            {
                Action = action;
                Cost = cost;
            }
        }

        private sealed class PlanNodeMinHeap
        {
            private readonly List<PlanNode> _items = new List<PlanNode>(32);

            public int Count => _items.Count;

            public void Push(PlanNode node)
            {
                _items.Add(node);
                SiftUp(_items.Count - 1);
            }

            public PlanNode Pop()
            {
                PlanNode root = _items[0];
                int lastIdx = _items.Count - 1;
                _items[0] = _items[lastIdx];
                _items.RemoveAt(lastIdx);
                if (_items.Count > 0)
                {
                    SiftDown(0);
                }
                return root;
            }

            private void SiftUp(int index)
            {
                PlanNode item = _items[index];
                while (index > 0)
                {
                    int parentIdx = (index - 1) >> 1;
                    PlanNode parent = _items[parentIdx];
                    if (Compare(item, parent) >= 0) break;
                    _items[index] = parent;
                    index = parentIdx;
                }
                _items[index] = item;
            }

            private void SiftDown(int index)
            {
                int count = _items.Count;
                PlanNode item = _items[index];
                while (true)
                {
                    int left = (index << 1) + 1;
                    if (left >= count) break;

                    int smallest = left;
                    int right = left + 1;
                    if (right < count && Compare(_items[right], _items[left]) < 0)
                    {
                        smallest = right;
                    }

                    if (Compare(_items[smallest], item) >= 0) break;
                    _items[index] = _items[smallest];
                    index = smallest;
                }
                _items[index] = item;
            }

            private static int Compare(PlanNode a, PlanNode b)
            {
                int fCmp = a.F.CompareTo(b.F);
                return fCmp != 0 ? fCmp : a.H.CompareTo(b.H);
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

            for (int i = 0; i < sortedGoals.Count; i++)
            {
                GoapGoal goal = sortedGoals[i];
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

            // Filter usable actions and cache dynamic costs once per planning query.
            var usableActions = new List<UsableAction>(availableActions.Count);
            for (int i = 0; i < availableActions.Count; i++)
            {
                GoapAction action = availableActions[i];
                if (action.IsAvailable())
                {
                    usableActions.Add(new UsableAction(action, action.GetCost()));
                }
            }

            var openHeap = new PlanNodeMinHeap();
            var bestCostByState = new Dictionary<WorldState, float>();

            var startNode = new PlanNode(
                currentState.Clone(),
                null,
                null,
                0f,
                currentState.CountUnsatisfied(goal.DesiredState));

            openHeap.Push(startNode);
            bestCostByState[startNode.State] = 0f;

            int nodesExpanded = 0;

            while (openHeap.Count > 0 && nodesExpanded < _maxIterations)
            {
                PlanNode current = openHeap.Pop();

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
                    UsableAction entry = usableActions[i];
                    if (!current.State.Satisfies(entry.Action.Preconditions))
                    {
                        continue;
                    }

                    WorldState nextState = current.State.WithApplied(entry.Action.Effects);
                    float nextG = current.G + entry.Cost;

                    if (bestCostByState.TryGetValue(nextState, out float existingG) && nextG >= existingG)
                    {
                        continue;
                    }

                    bestCostByState[nextState] = nextG;
                    float h = nextState.CountUnsatisfied(goal.DesiredState);
                    openHeap.Push(new PlanNode(nextState, entry.Action, current, nextG, h));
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
