using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.Gameplay
{
    public enum TurretState
    {
        Hostile,
        EmpDisabled,
        AlliedHacked
    }

    /// <summary>
    /// Stationary Cyberpunk security turret that sweeps, targets the intruder when hostile,
    /// can be EMP-stunned (Q), or hacked (E) to fight for the player against security units.
    /// </summary>
    public sealed class SecurityTurret : MonoBehaviour
    {
        [SerializeField] private float detectRange = 9.5f;
        [SerializeField] private float allyRange = 11.5f;
        [SerializeField] private float fireInterval = 0.95f;
        [SerializeField] private float hostileDamage = 8f;
        [SerializeField] private float allyDamage = 15f;
        [SerializeField] private float hackRange = 2.6f;
        [SerializeField] private float hackDuration = 2.0f;

        public TurretState State { get; private set; } = TurretState.Hostile;
        public float HackProgressNormalized => Mathf.Clamp01(_hackProgress / hackDuration);
        public bool IsPlayerInHackRange { get; private set; }

        public event Action<SecurityTurret> OnHacked;

        private Transform _intruderTransform;
        private IntruderController _intruder;
        private readonly List<TacticalGoapAgent> _agents = new List<TacticalGoapAgent>();
        private Transform _headTransform;
        private Material _headMat;
        private Material _beamMat;
        private LineRenderer _laserBeam;
        private LineRenderer _sightBeam;

        private float _baseYaw;
        private float _fireTimer;
        private float _laserTimer;
        private float _empTimer;
        private float _hackProgress;

        private static readonly Color HostileColor = new Color(1f, 0.18f, 0.35f);
        private static readonly Color EmpColor = new Color(0.15f, 0.75f, 1f);
        private static readonly Color AlliedColor = new Color(0.15f, 1f, 0.45f);

        public void Initialize(Transform headTransform, Transform intruderTransform, IReadOnlyList<TacticalGoapAgent> agents, float baseYaw)
        {
            _headTransform = headTransform;
            _intruderTransform = intruderTransform;
            _intruder = intruderTransform != null ? intruderTransform.GetComponent<IntruderController>() : null;
            _agents.Clear();
            if (agents != null) _agents.AddRange(agents);
            _baseYaw = baseYaw;

            if (_headTransform != null)
            {
                Renderer r = _headTransform.GetComponent<Renderer>();
                if (r != null) _headMat = r.material;
            }

            SetupBeams();
            ApplyVisualState();
        }

        public void ApplyEmpStun(float duration)
        {
            if (State == TurretState.AlliedHacked) return;
            State = TurretState.EmpDisabled;
            _empTimer = Mathf.Max(_empTimer, duration);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 1.1f, EmpColor, 12);
            ApplyVisualState();
        }

        private void OnDestroy()
        {
            if (_headMat != null) Destroy(_headMat);
            if (_beamMat != null) Destroy(_beamMat);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_laserTimer > 0f)
            {
                _laserTimer -= dt;
                if (_laserTimer <= 0f && _laserBeam != null) _laserBeam.enabled = false;
            }

            if (!LevelManager.IsMatchActive) return;

            UpdateHacking(dt);

            if (State == TurretState.EmpDisabled)
            {
                if (_sightBeam != null) _sightBeam.enabled = false;
                _empTimer -= dt;
                if (_empTimer <= 0f)
                {
                    State = TurretState.Hostile;
                    ApplyVisualState();
                }
                return;
            }

            if (_fireTimer > 0f) _fireTimer -= dt;

            if (State == TurretState.Hostile)
            {
                UpdateHostileBehavior(dt);
            }
            else
            {
                UpdateAlliedBehavior(dt);
            }
        }

        private void UpdateHacking(float dt)
        {
            IsPlayerInHackRange = false;
            if (State == TurretState.AlliedHacked || _intruderTransform == null) return;

            float dist = Vector3.Distance(Flatten(transform.position), Flatten(_intruderTransform.position));
            if (dist > hackRange) return;

            IsPlayerInHackRange = true;
            if (Keyboard.current != null && Keyboard.current.eKey.isPressed)
            {
                _hackProgress += dt;
                CyberpunkAudioSynth.Instance?.PlayHackTick();

                if (_hackProgress >= hackDuration)
                {
                    State = TurretState.AlliedHacked;
                    ApplyVisualState();
                    CyberpunkAudioSynth.Instance?.PlayHackComplete();
                    CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, AlliedColor, 5f, 0.45f);
                    OnHacked?.Invoke(this);
                }
            }
        }

        private void UpdateHostileBehavior(float dt)
        {
            bool canSeePlayer = CanSeeIntruder();
            if (canSeePlayer && _headTransform != null)
            {
                FaceTarget(_intruderTransform.position, dt);
                UpdateSightBeam(HostileColor);

                if (_fireTimer <= 0f)
                {
                    _fireTimer = fireInterval;
                    FireLaser(_intruderTransform.position + Vector3.up * 0.9f, HostileColor);
                    _intruder?.TakeDamage(hostileDamage);
                }
                return;
            }

            SweepIdle(dt);
            UpdateSightBeam(new Color(1f, 0.35f, 0.25f, 0.65f));
        }

        private void UpdateAlliedBehavior(float dt)
        {
            TacticalGoapAgent targetAgent = FindNearestVisibleEnemyAgent();
            if (targetAgent != null)
            {
                FaceTarget(targetAgent.transform.position, dt);
                UpdateSightBeam(AlliedColor);

                if (_fireTimer <= 0f)
                {
                    _fireTimer = fireInterval;
                    FireLaser(targetAgent.transform.position + Vector3.up * 1.0f, AlliedColor);
                    targetAgent.ApplyDamage(allyDamage);
                }
                return;
            }

            SweepIdle(dt);
            UpdateSightBeam(new Color(0.15f, 1f, 0.45f, 0.55f));
        }

        private bool CanSeeIntruder()
        {
            if (_intruderTransform == null || (_intruder != null && (_intruder.IsCloaked || _intruder.Health <= 0f)))
                return false;

            Vector3 origin = transform.position + Vector3.up * 1.0f;
            Vector3 target = new Vector3(_intruderTransform.position.x, 1.0f, _intruderTransform.position.z);
            Vector3 toTarget = target - origin;
            float dist = toTarget.magnitude;
            if (dist > detectRange) return false;

            if (_headTransform != null)
            {
                Vector3 fwd = Flatten(_headTransform.forward).normalized;
                Vector3 dir = Flatten(toTarget).normalized;
                if (Vector3.Angle(fwd, dir) > 48f) return false;
            }

            if (Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == _intruderTransform || hit.transform.IsChildOf(_intruderTransform);
            }
            return true;
        }

        private TacticalGoapAgent FindNearestVisibleEnemyAgent()
        {
            TacticalGoapAgent best = null;
            float bestDist = allyRange;
            Vector3 origin = transform.position + Vector3.up * 1.0f;

            for (int i = 0; i < _agents.Count; i++)
            {
                TacticalGoapAgent agent = _agents[i];
                if (agent == null || agent.IsNeutralized) continue;

                Vector3 target = new Vector3(agent.transform.position.x, 1.0f, agent.transform.position.z);
                Vector3 toTarget = target - origin;
                float dist = toTarget.magnitude;
                if (dist > bestDist) continue;

                if (Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform == agent.transform || hit.transform.IsChildOf(agent.transform))
                    {
                        best = agent;
                        bestDist = dist;
                    }
                }
            }

            return best;
        }

        private void SweepIdle(float dt)
        {
            if (_headTransform == null) return;
            float yaw = _baseYaw + Mathf.Sin(Time.time * 1.15f) * 55f;
            Quaternion targetRot = Quaternion.Euler(0f, yaw, 0f);
            _headTransform.rotation = Quaternion.Slerp(_headTransform.rotation, targetRot, 4f * dt);
        }

        private void FaceTarget(Vector3 worldPos, float dt)
        {
            if (_headTransform == null) return;
            Vector3 dir = Flatten(worldPos - _headTransform.position);
            if (dir.sqrMagnitude < 0.001f) return;
            _headTransform.rotation = Quaternion.Slerp(_headTransform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 10f * dt);
        }

        private void FireLaser(Vector3 targetPos, Color color)
        {
            CyberpunkAudioSynth.Instance?.PlayLaser();
            if (_laserBeam == null) return;

            _laserBeam.enabled = true;
            _laserBeam.startColor = color;
            _laserBeam.endColor = color;
            _laserBeam.SetPosition(0, transform.position + Vector3.up * 1.05f);
            _laserBeam.SetPosition(1, targetPos);
            _laserTimer = 0.16f;
        }

        private void UpdateSightBeam(Color color)
        {
            if (_sightBeam == null || _headTransform == null) return;
            _sightBeam.enabled = true;
            _sightBeam.startColor = color;
            _sightBeam.endColor = new Color(color.r, color.g, color.b, 0.1f);

            Vector3 origin = transform.position + Vector3.up * 1.0f;
            Vector3 dir = Flatten(_headTransform.forward).normalized;
            float range = State == TurretState.AlliedHacked ? allyRange : detectRange;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Ignore))
            {
                range = hit.distance;
            }

            _sightBeam.SetPosition(0, origin);
            _sightBeam.SetPosition(1, origin + dir * range);
        }

        private void ApplyVisualState()
        {
            if (_headMat == null) return;
            Color c = State == TurretState.AlliedHacked ? AlliedColor : (State == TurretState.EmpDisabled ? EmpColor : HostileColor);
            _headMat.color = c;
            _headMat.EnableKeyword("_EMISSION");
            _headMat.SetColor("_EmissionColor", c * 2.2f);
        }

        private void SetupBeams()
        {
            _beamMat = new Material(Shader.Find("Sprites/Default"));

            _laserBeam = gameObject.AddComponent<LineRenderer>();
            _laserBeam.enabled = false;
            _laserBeam.positionCount = 2;
            _laserBeam.startWidth = 0.14f;
            _laserBeam.endWidth = 0.05f;
            _laserBeam.sharedMaterial = _beamMat;

            GameObject sightObj = new GameObject("TurretSightLaser");
            sightObj.transform.SetParent(transform, false);
            _sightBeam = sightObj.AddComponent<LineRenderer>();
            _sightBeam.positionCount = 2;
            _sightBeam.startWidth = 0.04f;
            _sightBeam.endWidth = 0.02f;
            _sightBeam.sharedMaterial = _beamMat;
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
