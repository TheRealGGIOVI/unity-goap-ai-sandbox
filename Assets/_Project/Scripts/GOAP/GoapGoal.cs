using System;

namespace GoapSandbox.GOAP
{
    /// <summary>
    /// Represents a desired world state that an agent strives to achieve, with dynamic priority.
    /// </summary>
    public sealed class GoapGoal
    {
        public string Name { get; }
        public WorldState DesiredState { get; }

        private readonly Func<float> _priorityEvaluator;

        public GoapGoal(string name, WorldState desiredState, float staticPriority = 1f, Func<float> priorityEvaluator = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Goal name cannot be null or empty.", nameof(name));

            Name = name;
            DesiredState = desiredState ?? throw new ArgumentNullException(nameof(desiredState));
            _priorityEvaluator = priorityEvaluator ?? (() => staticPriority);
        }

        public float GetPriority() => _priorityEvaluator();

        public override string ToString() => $"{Name} (Priority: {GetPriority():0.##})";
    }
}
