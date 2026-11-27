using UnityEngine;
using UnityEngine.AI;

namespace GoapSandbox.Agents
{
    /// <summary>
    /// Handles agent locomotion and rotation using Unity NavMeshAgent with runtime NavMesh,
    /// plus a smooth SphereCast steering fallback when no NavMesh is present.
    /// </summary>
    public sealed class AgentMotor : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float rotationSpeed = 10f;
        [SerializeField] private float stoppingDistance = 0.6f;
        [SerializeField] private float obstacleAvoidDistance = 1.6f;
        [SerializeField] private LayerMask obstacleMask = ~0;

        private NavMeshAgent _navAgent;
        private Vector3 _targetPosition;
        private bool _hasDestination;
        private bool _isStunned;

        public bool HasArrived
        {
            get
            {
                if (!_hasDestination) return true;
                if (CanUseNavMesh())
                {
                    if (_navAgent.pathPending) return false;
                    return _navAgent.remainingDistance <= _navAgent.stoppingDistance + 0.22f;
                }
                return Vector3.Distance(Flatten(transform.position), Flatten(_targetPosition)) <= stoppingDistance;
            }
        }

        public Vector3 CurrentDestination => _targetPosition;

        private void Awake()
        {
            EnsureNavAgent();
        }

        public void Configure(float speed, float baseOffset = 0f, Vector3? warpPosition = null)
        {
            moveSpeed = speed;
            EnsureNavAgent();

            _navAgent.speed = moveSpeed;
            _navAgent.angularSpeed = 420f;
            _navAgent.acceleration = 18f;
            _navAgent.stoppingDistance = stoppingDistance;
            _navAgent.radius = 0.45f;
            _navAgent.height = 2.0f;
            _navAgent.baseOffset = baseOffset;
            _navAgent.autoBraking = true;
            _navAgent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

            if (warpPosition.HasValue && NavMesh.SamplePosition(warpPosition.Value, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                _navAgent.Warp(hit.position);
            }
        }

        public void SetStunned(bool stunned)
        {
            _isStunned = stunned;
            if (stunned)
            {
                Stop();
            }
        }

        public void DisableNavigation()
        {
            _hasDestination = false;
            if (_navAgent != null)
            {
                if (_navAgent.enabled && _navAgent.isOnNavMesh)
                {
                    _navAgent.isStopped = true;
                    _navAgent.ResetPath();
                }
                _navAgent.enabled = false;
            }
        }

        public void SetDestination(Vector3 worldPosition)
        {
            if (_isStunned) return;

            _targetPosition = worldPosition;
            _hasDestination = true;

            if (CanUseNavMesh())
            {
                Vector3 dest = worldPosition;
                if (NavMesh.SamplePosition(worldPosition, out NavMeshHit hit, 3.0f, NavMesh.AllAreas))
                {
                    dest = hit.position;
                }
                _navAgent.isStopped = false;
                _navAgent.SetDestination(dest);
            }
        }

        public void Stop()
        {
            _hasDestination = false;
            if (CanUseNavMesh())
            {
                _navAgent.isStopped = true;
                _navAgent.ResetPath();
            }
        }

        public void FacePosition(Vector3 worldPosition, float deltaTime)
        {
            Vector3 dir = Flatten(worldPosition - transform.position);
            if (dir.sqrMagnitude < 0.001f) return;

            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * deltaTime);
        }

        private void EnsureNavAgent()
        {
            if (_navAgent == null)
            {
                _navAgent = GetComponent<NavMeshAgent>();
                if (_navAgent == null)
                {
                    _navAgent = gameObject.AddComponent<NavMeshAgent>();
                }
            }
        }

        private void Update()
        {
            if (_isStunned || !_hasDestination || CanUseNavMesh()) return;

            Vector3 toTarget = Flatten(_targetPosition - transform.position);
            float dist = toTarget.magnitude;
            if (dist <= stoppingDistance)
            {
                _hasDestination = false;
                return;
            }

            Vector3 desiredDir = toTarget / dist;
            Vector3 steerDir = ApplyObstacleAvoidance(desiredDir);
            float stepDist = moveSpeed * Time.deltaTime;

            Vector3 origin = new Vector3(transform.position.x, 1.0f, transform.position.z);
            if (Physics.SphereCast(origin, 0.5f, steerDir, out RaycastHit hit, stepDist + 0.05f, obstacleMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponent<TacticalGoapAgent>() == null &&
                hit.collider.GetComponent<IntruderController>() == null &&
                hit.collider.name != "ArenaFloor")
            {
                Vector3 slide = Vector3.ProjectOnPlane(steerDir, new Vector3(hit.normal.x, 0f, hit.normal.z)).normalized;
                if (slide.sqrMagnitude > 0.01f)
                {
                    steerDir = slide;
                }
                else
                {
                    stepDist = 0f;
                }
            }

            transform.position += steerDir * stepDist;
            FacePosition(transform.position + steerDir, Time.deltaTime);
        }

        private Vector3 ApplyObstacleAvoidance(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            if (!Physics.SphereCast(origin, 0.4f, desiredDir, out RaycastHit hit, obstacleAvoidDistance, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                return desiredDir;
            }

            if (hit.collider.GetComponent<TacticalGoapAgent>() != null || hit.collider.GetComponent<IntruderController>() != null)
            {
                return desiredDir;
            }

            Vector3 slide = Vector3.Cross(Vector3.up, hit.normal).normalized;
            if (Vector3.Dot(slide, desiredDir) < 0f)
            {
                slide = -slide;
            }
            return (desiredDir * 0.35f + slide * 0.65f).normalized;
        }

        private bool CanUseNavMesh() => _navAgent != null && _navAgent.enabled && _navAgent.isOnNavMesh;

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
