using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoapSandbox.Agents
{
    /// <summary>
    /// Perception module for tactical agents: vision cone with line-of-sight raycast,
    /// stealth cloak & sighting grace period, acoustic ping memory, and fallen-ally detection.
    /// </summary>
    public sealed class AgentSensors : MonoBehaviour
    {
        [Header("Vision")]
        [SerializeField] private float viewDistance = 12.5f;
        [SerializeField, Range(10f, 180f)] private float viewAngle = 100f;
        [SerializeField] private LayerMask occlusionMask = ~0;
        [SerializeField] private float sightingGraceSeconds = 0.35f;

        [Header("Memory")]
        [SerializeField] private float targetMemorySeconds = 4f;
        [SerializeField] private float pingMemorySeconds = 8f;

        public float ViewDistance => viewDistance;
        public float ViewAngle => viewAngle;
        public LayerMask OcclusionMask => occlusionMask;

        public Transform TargetTransform { get; private set; }
        public IntruderController TargetIntruder { get; private set; }
        public Vector3 LastKnownTargetPosition { get; private set; }
        public bool RawCanSeeTarget { get; private set; }
        public bool CanSeeTarget { get; private set; }
        public float SightExposureNormalized => Mathf.Clamp01(_sightExposureTimer / Mathf.Max(0.05f, sightingGraceSeconds));
        public bool HasTargetMemory => TargetTransform != null && (CanSeeTarget || _targetMemoryTimer > 0f);

        public bool HasPendingPing { get; private set; }
        public Vector3 LastPingPosition { get; private set; }
        public bool WasTargetSeenLastFrame { get; private set; }

        public event Action OnIntruderDetected;

        private float _targetMemoryTimer;
        private float _pingMemoryTimer;
        private float _sightExposureTimer;
        private readonly HashSet<TacticalGoapAgent> _reportedFallenAgents = new HashSet<TacticalGoapAgent>();

        public void ConfigureVision(float distance, float angle, float graceSeconds = 0.35f)
        {
            viewDistance = distance;
            viewAngle = angle;
            sightingGraceSeconds = graceSeconds;
        }

        public void SetTarget(Transform target)
        {
            TargetTransform = target;
            TargetIntruder = target != null ? target.GetComponent<IntruderController>() : null;
        }

        public void ReceiveAcousticPing(Vector3 worldPosition)
        {
            LastPingPosition = worldPosition;
            HasPendingPing = true;
            _pingMemoryTimer = pingMemorySeconds;
        }

        public void ReceiveSquadAlert(Vector3 intruderPosition)
        {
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

        public void TickSensors(float deltaTime, bool isDisabled)
        {
            if (isDisabled)
            {
                RawCanSeeTarget = false;
                CanSeeTarget = false;
                _sightExposureTimer = 0f;
                return;
            }

            WasTargetSeenLastFrame = CanSeeTarget;
            RawCanSeeTarget = EvaluateVision();

            if (RawCanSeeTarget)
            {
                _sightExposureTimer = Mathf.Min(sightingGraceSeconds, _sightExposureTimer + deltaTime);
                CanSeeTarget = _sightExposureTimer >= sightingGraceSeconds;
            }
            else
            {
                _sightExposureTimer = Mathf.Max(0f, _sightExposureTimer - deltaTime * 1.5f);
                CanSeeTarget = false;
            }

            if (CanSeeTarget)
            {
                if (!WasTargetSeenLastFrame)
                {
                    OnIntruderDetected?.Invoke();
                }
                LastKnownTargetPosition = TargetTransform.position;
                _targetMemoryTimer = targetMemorySeconds;
            }
            else if (_targetMemoryTimer > 0f)
            {
                _targetMemoryTimer -= deltaTime;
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

        public bool CheckForFallenAllies(IReadOnlyList<TacticalGoapAgent> agents, out Vector3 bodyPos)
        {
            bodyPos = Vector3.zero;
            if (agents == null) return false;

            for (int i = 0; i < agents.Count; i++)
            {
                TacticalGoapAgent ally = agents[i];
                if (ally == null || !ally.IsNeutralized) continue;
                if (_reportedFallenAgents.Contains(ally)) continue;

                if (CanSeePoint(ally.transform.position, ally.transform))
                {
                    _reportedFallenAgents.Add(ally);
                    bodyPos = ally.transform.position;
                    ReceiveAcousticPing(bodyPos);
                    return true;
                }
            }

            return false;
        }

        private bool EvaluateVision()
        {
            if (TargetTransform == null || !TargetTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (TargetIntruder != null && TargetIntruder.IsCloaked)
            {
                return false;
            }

            return CanSeePoint(TargetTransform.position, TargetTransform);
        }

        private bool CanSeePoint(Vector3 targetPoint, Transform expectedRoot)
        {
            Vector3 eyePos = new Vector3(transform.position.x, 1.0f, transform.position.z);
            Vector3 targetPos = new Vector3(targetPoint.x, 1.0f, targetPoint.z);
            Vector3 toTarget = targetPos - eyePos;
            float distance = toTarget.magnitude;

            if (distance > viewDistance) return false;

            Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
            if (Vector3.Angle(flatForward, flatDir) > viewAngle * 0.5f) return false;

            if (Physics.Raycast(eyePos, toTarget.normalized, out RaycastHit hit, distance, occlusionMask, QueryTriggerInteraction.Ignore))
            {
                if (expectedRoot != null && (hit.transform == expectedRoot || hit.transform.IsChildOf(expectedRoot)))
                {
                    return true;
                }
                return hit.transform.GetComponent<TacticalGoapAgent>() != null && expectedRoot == hit.transform;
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
