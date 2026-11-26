using System;
using System.Collections.Generic;
using System.Text;

namespace GoapSandbox.GOAP
{
    /// <summary>
    /// Represents a set of boolean world/agent beliefs used as preconditions, effects, and goal targets.
    /// </summary>
    public sealed class WorldState : IEquatable<WorldState>
    {
        private readonly Dictionary<string, bool> _facts;

        public IReadOnlyDictionary<string, bool> Facts => _facts;

        public WorldState()
        {
            _facts = new Dictionary<string, bool>(StringComparer.Ordinal);
        }

        private WorldState(Dictionary<string, bool> facts)
        {
            _facts = new Dictionary<string, bool>(facts, StringComparer.Ordinal);
        }

        public WorldState Set(string key, bool value)
        {
            _facts[key] = value;
            return this;
        }

        public bool TryGet(string key, out bool value) => _facts.TryGetValue(key, out value);

        public bool Get(string key, bool defaultValue = false) =>
            _facts.TryGetValue(key, out bool value) ? value : defaultValue;

        /// <summary>
        /// Returns true if every key/value pair in <paramref name="required"/> is present and equal in this state.
        /// </summary>
        public bool Satisfies(WorldState required)
        {
            foreach (var kvp in required._facts)
            {
                if (!_facts.TryGetValue(kvp.Key, out bool current) || current != kvp.Value)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Counts how many conditions in <paramref name="target"/> are not yet satisfied by this state.
        /// Used as an admissible heuristic for A* when all action costs >= 1.
        /// </summary>
        public int CountUnsatisfied(WorldState target)
        {
            int missing = 0;
            foreach (var kvp in target._facts)
            {
                if (!_facts.TryGetValue(kvp.Key, out bool current) || current != kvp.Value)
                {
                    missing++;
                }
            }
            return missing;
        }

        /// <summary>
        /// Returns a new <see cref="WorldState"/> with all <paramref name="effects"/> applied.
        /// </summary>
        public WorldState WithApplied(WorldState effects)
        {
            var next = new WorldState(_facts);
            foreach (var kvp in effects._facts)
            {
                next._facts[kvp.Key] = kvp.Value;
            }
            return next;
        }

        public WorldState Clone() => new WorldState(_facts);

        public bool Equals(WorldState other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (_facts.Count != other._facts.Count) return false;

            foreach (var kvp in _facts)
            {
                if (!other._facts.TryGetValue(kvp.Key, out bool otherVal) || otherVal != kvp.Value)
                {
                    return false;
                }
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as WorldState);

        public override int GetHashCode()
        {
            // Order-independent hash so identical dictionaries hash equally regardless of insertion order.
            int hash = 0;
            foreach (var kvp in _facts)
            {
                int entryHash = HashCode.Combine(StringComparer.Ordinal.GetHashCode(kvp.Key), kvp.Value);
                hash ^= entryHash;
            }
            return hash;
        }

        public override string ToString()
        {
            if (_facts.Count == 0) return "{}";
            var sb = new StringBuilder("{ ");
            bool first = true;
            foreach (var kvp in _facts)
            {
                if (!first) sb.Append(", ");
                sb.Append(kvp.Key).Append('=').Append(kvp.Value);
                first = false;
            }
            sb.Append(" }");
            return sb.ToString();
        }
    }
}
