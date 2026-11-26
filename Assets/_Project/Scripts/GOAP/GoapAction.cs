using System;

namespace GoapSandbox.GOAP
{
    /// <summary>
    /// Execution strategy for a <see cref="GoapAction"/> at runtime, decoupled from planning data.
    /// </summary>
    public interface IActionStrategy
    {
        bool CanPerform { get; }
        bool IsComplete { get; }
        void Start();
        void Tick(float deltaTime);
        void Stop();
    }

    /// <summary>
    /// Represents a modular action that an agent can plan and execute.
    /// </summary>
    public sealed class GoapAction
    {
        public string Name { get; }
        public WorldState Preconditions { get; }
        public WorldState Effects { get; }
        public IActionStrategy Strategy { get; }

        private readonly Func<float> _costEvaluator;
        private readonly Func<bool> _proceduralPrecondition;

        public GoapAction(
            string name,
            WorldState preconditions,
            WorldState effects,
            float baseCost = 1f,
            IActionStrategy strategy = null,
            Func<float> costEvaluator = null,
            Func<bool> proceduralPrecondition = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Action name cannot be null or empty.", nameof(name));
            if (baseCost < 0f)
                throw new ArgumentOutOfRangeException(nameof(baseCost), "Action cost cannot be negative.");

            Name = name;
            Preconditions = preconditions ?? new WorldState();
            Effects = effects ?? new WorldState();
            Strategy = strategy;
            _costEvaluator = costEvaluator ?? (() => baseCost);
            _proceduralPrecondition = proceduralPrecondition;
        }

        public float GetCost() => Math.Max(0f, _costEvaluator());

        public bool IsAvailable() =>
            (_proceduralPrecondition == null || _proceduralPrecondition()) &&
            (Strategy == null || Strategy.CanPerform);

        public override string ToString() => $"{Name} (Cost: {GetCost():0.##})";
    }
}
