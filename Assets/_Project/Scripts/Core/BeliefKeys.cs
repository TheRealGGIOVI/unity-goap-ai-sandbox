namespace GoapSandbox.Core
{
    /// <summary>
    /// Centralized WorldState belief keys used across GOAP goals, actions, and sensors.
    /// </summary>
    public static class BeliefKeys
    {
        public const string HasTarget = "HasTarget";
        public const string TargetInRange = "TargetInRange";
        public const string TargetEliminated = "TargetEliminated";
        public const string HasAmmo = "HasAmmo";
        public const string LowHealth = "LowHealth";
        public const string LowShield = "LowShield";
        public const string InCover = "InCover";
        public const string HasPendingPing = "HasPendingPing";
        public const string AreaSecured = "AreaSecured";
        public const string AlarmBroadcasted = "AlarmBroadcasted";
        public const string FallenAllyFound = "FallenAllyFound";
        public const string TurretThreat = "TurretThreat";
    }
}
