using UnityEngine;

namespace GoapSandbox.Agents
{
    /// <summary>
    /// Perception module for tactical agents: vision cone with line-of-sight raycast and acoustic ping memory.
    /// </summary>
    public sealed class AgentSensors : MonoBehaviour
    {
        [Header("Vision")]
        [SerializeField] private float viewDistance = 14f;
        [SerializeField, Range(10f, 180f)] private float viewAngle = 110f;
        [SerializeField] private LayerMask occlusionMask = ~0;

        [Header("Memory")]
        [SerializeField] private float targetMemorySeconds = 4f;
        [SerializeField] private float pingMemorySeconds = 8f;

        public float ViewDistance => viewDistance;
        public float ViewAngle => viewAngle;
        public LayerMask OcclusionMask => occlusionMask;

        public Transform TargetTransform { get; private set; }
        public Vector3 LastKnownTargetPosition { get; private set; }
        public bool CanSeeTarget { get; private set; }
        public bool HasTargetMemory => TargetTransform != null && (CanSeeTarget || _targetMemoryTimer > 0f);

        public bool HasPendingPing { get; private set; }
        public Vector3 LastPingPosition { get; private set; }
        public bool WasTargetSeenLastFrame { get; private set; }

        private float _targetMemoryTimer;
        private float _pingMemoryTimer;

        public void SetTarget(Transform target)
        {
            TargetTransform = target;
        }

        public void ReceiveAcousticPing(Vector3 worldPosition)
        {
            LastPingPosition = worldPosition;
            HasPendingPing = true;
            _pingMemoryTimer = pingMemorySeconds;
        }

        public void ReceiveSquadAlert(Vector3 intruderPosition)
        {
            // Squad radio updates ping/search position unless we already have direct line of sight.
            if (CanSeeTarget) return;
            LastPingPosition = intruderPosition;
            HasPendingPing = true;
            _pingMemoryTimer = pingMemorySeconds;
        }

        public void ClearPing()
        {
            HasPendingPing = false;
            _pingMemoryTimer = 0f;
        }

        public float DistanceToTarget()
        {
            if (TargetTransform == null) return float.MaxValue;
            return Vector3.Distance(transform.position, TargetTransform.position);
        }

        public void TickSensors(float deltaTime)
        {
            WasTargetSeenLastFrame = CanSeeTarget;
            CanSeeTarget = EvaluateVision();

            if (CanSeeTarget)
            {
                LastKnownTargetPosition = TargetTransform.position;
                _targetMemoryTimer = targetMemorySeconds;
            }
            else if (_targetMemoryTimer > 0f)
            {
                _targetMemoryTimer -= deltaTime;
                // When direct sight breaks, keep a ping at LastKnownTargetPosition so the agent searches behind cover.
                if (WasTargetSeenLastFrame)
                {
                    ReceiveAcousticPing(LastKnownTargetPosition);
                }
            }

            if (HasPendingPing)
            {
                _pingMemoryTimer -= deltaTime;
                if (_pingMemoryTimer <= 0f)
                {
                    HasPendingPing = false;
                }
            }
        }

        private bool EvaluateVision()
        {
            if (TargetTransform == null || !TargetTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            Vector3 eyePos = new Vector3(transform.position.x, 1.0f, transform.position.z);
            Vector3 targetPos = new Vector3(TargetTransform.position.x, 1.0f, TargetTransform.position.z);
            Vector3 toTarget = targetPos - eyePos;
            float distance = toTarget.magnitude;

            if (distance > viewDistance) return false;

            Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
            if (Vector3.Angle(flatForward, flatDir) > viewAngle * 0.5f) return false;

            if (Physics.Raycast(eyePos, toTarget.normalized, out RaycastHit hit, distance, occlusionMask, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == TargetTransform || hit.transform.IsChildOf(TargetTransform);
            }

            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = CanSeeTarget ? new Color(1f, 0.2f, 0.3f, 0.8f) : new Color(0f, 0.9f, 1f, 0.5f);
            Vector3 origin = transform.position + Vector3.up * 0.2f;

            Vector3 leftRay = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * transform.forward * viewDistance;
            Vector3 rightRay = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * transform.forward * viewDistance;

            Gizmos.DrawLine(origin, origin + leftRay);
            Gizmos.DrawLine(origin, origin + rightRay);
            Gizmos.DrawWireSphere(origin, viewDistance);

            if (HasPendingPing)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(LastPingPosition, 0.8f);
            }
        }
    }
}
