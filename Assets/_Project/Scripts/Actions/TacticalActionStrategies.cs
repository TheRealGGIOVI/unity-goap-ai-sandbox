using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.GOAP;
using GoapSandbox.VFX;
using UnityEngine;

namespace GoapSandbox.Actions
{
    public sealed class PatrolStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly IReadOnlyList<Transform> _waypoints;
        private int _index;
        private float _waitTimer;

        public bool CanPerform => _waypoints != null && _waypoints.Count > 0;
        public bool IsComplete { get; private set; }

        public PatrolStrategy(AgentMotor motor, IReadOnlyList<Transform> waypoints)
        {
            _motor = motor;
            _waypoints = waypoints;
        }

        public void Start()
        {
            IsComplete = false;
            _waitTimer = 0.8f;
            _motor.SetDestination(_waypoints[_index].position);
        }

        public void Tick(float deltaTime)
        {
            if (!_motor.HasArrived) return;

            _waitTimer -= deltaTime;
            if (_waitTimer <= 0f)
            {
                _index = (_index + 1) % _waypoints.Count;
                IsComplete = true;
            }
        }

        public void Stop() => _motor.Stop();
    }

    public sealed class InvestigatePingStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly AgentSensors _sensors;
        private float _scanTimer;

        public bool CanPerform => _sensors.HasPendingPing;
        public bool IsComplete { get; private set; }

        public InvestigatePingStrategy(AgentMotor motor, AgentSensors sensors)
        {
            _motor = motor;
            _sensors = sensors;
        }

        public void Start()
        {
            IsComplete = false;
            _scanTimer = 1.4f;
            _motor.SetDestination(_sensors.LastPingPosition);
        }

        public void Tick(float deltaTime)
        {
            if (!_motor.HasArrived) return;

            _scanTimer -= deltaTime;
            _motor.transform.Rotate(Vector3.up, 120f * deltaTime);

            if (_scanTimer <= 0f)
            {
                _sensors.ClearPing();
                IsComplete = true;
            }
        }

        public void Stop() => _motor.Stop();
    }

    public sealed class ChaseTargetStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly AgentSensors _sensors;
        private readonly float _attackRange;
        private float _searchSweepTimer;

        public bool CanPerform => _sensors.HasTargetMemory;
        public bool IsComplete { get; private set; }

        public ChaseTargetStrategy(AgentMotor motor, AgentSensors sensors, float attackRange)
        {
            _motor = motor;
            _sensors = sensors;
            _attackRange = attackRange;
        }

        public void Start()
        {
            IsComplete = false;
            _searchSweepTimer = 2.0f;
            UpdateDestination();
        }

        public void Tick(float deltaTime)
        {
            if (!_sensors.HasTargetMemory)
            {
                IsComplete = true;
                return;
            }

            UpdateDestination();

            if (_sensors.CanSeeTarget && _sensors.DistanceToTarget() <= _attackRange)
            {
                _motor.Stop();
                IsComplete = true;
                return;
            }

            if (!_sensors.CanSeeTarget && _motor.HasArrived)
            {
                _searchSweepTimer -= deltaTime;
                float sweepAngle = Mathf.Sin(Time.time * 4f) * 140f;
                _motor.transform.Rotate(Vector3.up, sweepAngle * deltaTime);

                if (_searchSweepTimer <= 0f)
                {
                    IsComplete = true;
                }
            }
        }

        private void UpdateDestination()
        {
            Vector3 dest = _sensors.CanSeeTarget
                ? _sensors.TargetTransform.position
                : _sensors.LastKnownTargetPosition;
            _motor.SetDestination(dest);
        }

        public void Stop() => _motor.Stop();
    }

    public sealed class AttackTargetStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly AgentSensors _sensors;
        private readonly TacticalGoapAgent _agent;
        private readonly float _attackRange;
        private readonly float _fireInterval;
        private float _cooldown;

        public bool CanPerform => _agent.Ammo > 0;
        public bool IsComplete { get; private set; }

        public AttackTargetStrategy(TacticalGoapAgent agent, AgentMotor motor, AgentSensors sensors, float attackRange, float fireInterval = 0.85f)
        {
            _agent = agent;
            _motor = motor;
            _sensors = sensors;
            _attackRange = attackRange;
            _fireInterval = fireInterval;
        }

        public void Start()
        {
            IsComplete = false;
            _cooldown = 0.2f;
            _motor.Stop();
        }

        public void Tick(float deltaTime)
        {
            if (!_sensors.CanSeeTarget || _sensors.DistanceToTarget() > _attackRange || _agent.Ammo <= 0)
            {
                IsComplete = true;
                return;
            }

            _motor.FacePosition(_sensors.TargetTransform.position, deltaTime);
            _cooldown -= deltaTime;

            if (_cooldown <= 0f)
            {
                _cooldown = _fireInterval;
                _agent.FireAtTarget(_sensors.TargetTransform);
                IsComplete = true;
            }
        }

        public void Stop() { }
    }

    /// <summary>
    /// DroneScout strategy: tracks the intruder from a safe hover distance and broadcasts a global squad alarm.
    /// </summary>
    public sealed class BroadcastGlobalAlarmStrategy : IActionStrategy
    {
        private readonly TacticalGoapAgent _agent;
        private readonly AgentMotor _motor;
        private readonly AgentSensors _sensors;
        private float _broadcastCooldown;
        private bool _hasBroadcastedOnce;

        public bool CanPerform => _sensors.HasTargetMemory;
        public bool IsComplete { get; private set; }

        public BroadcastGlobalAlarmStrategy(TacticalGoapAgent agent, AgentMotor motor, AgentSensors sensors)
        {
            _agent = agent;
            _motor = motor;
            _sensors = sensors;
        }

        public void Start()
        {
            IsComplete = false;
            _broadcastCooldown = 0.25f;
            _hasBroadcastedOnce = false;
            _motor.Stop();
        }

        public void Tick(float deltaTime)
        {
            if (!_sensors.HasTargetMemory)
            {
                IsComplete = true;
                return;
            }

            Vector3 targetPos = _sensors.CanSeeTarget
                ? _sensors.TargetTransform.position
                : _sensors.LastKnownTargetPosition;

            _motor.FacePosition(targetPos, deltaTime);

            float dist = Vector3.Distance(_motor.transform.position, targetPos);
            if (dist > 8.5f)
            {
                _motor.SetDestination(targetPos);
            }
            else if (dist < 4.5f)
            {
                Vector3 away = (_motor.transform.position - targetPos).normalized;
                _motor.SetDestination(_motor.transform.position + away * 3f);
            }
            else
            {
                _motor.Stop();
            }

            _broadcastCooldown -= deltaTime;
            if (_broadcastCooldown <= 0f)
            {
                _agent.BroadcastGlobalAlarm(targetPos);
                CyberpunkAudioSynth.Instance?.PlayAlert();
                CyberpunkVFXManager.Instance?.SpawnShockwave(_agent.transform.position, new Color(1f, 0.2f, 0.65f), 26f, 0.85f);

                if (_hasBroadcastedOnce)
                {
                    IsComplete = true;
                    return;
                }
                _hasBroadcastedOnce = true;
                _broadcastCooldown = 3.2f;
            }
        }

        public void Stop() => _motor.Stop();
    }

    /// <summary>
    /// HeavyEnforcer tactical cover strategy: computes an occluded position behind cover blocks relative to the intruder.
    /// </summary>
    public sealed class TakeCoverStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly AgentSensors _sensors;
        private readonly IReadOnlyList<Transform> _coverBlocks;
        private readonly Action _onCovered;
        private float _hunkerTimer;
        private bool _arrived;

        public bool CanPerform => _coverBlocks != null && _coverBlocks.Count > 0;
        public bool IsComplete { get; private set; }

        public TakeCoverStrategy(AgentMotor motor, AgentSensors sensors, IReadOnlyList<Transform> coverBlocks, Action onCovered = null)
        {
            _motor = motor;
            _sensors = sensors;
            _coverBlocks = coverBlocks;
            _onCovered = onCovered;
        }

        public void Start()
        {
            IsComplete = false;
            _arrived = false;
            _hunkerTimer = 1.2f;
            Vector3 bestSpot = FindBestCoverPoint();
            _motor.SetDestination(bestSpot);
        }

        public void Tick(float deltaTime)
        {
            if (!_arrived)
            {
                if (_motor.HasArrived)
                {
                    _arrived = true;
                    _motor.Stop();
                }
                return;
            }

            _hunkerTimer -= deltaTime;
            if (_hunkerTimer <= 0f)
            {
                _onCovered?.Invoke();
                IsComplete = true;
            }
        }

        public void Stop() => _motor.Stop();

        private Vector3 FindBestCoverPoint()
        {
            Vector3 threatPos = _sensors.TargetTransform != null
                ? _sensors.TargetTransform.position
                : _sensors.LastKnownTargetPosition;

            Vector3 bestPoint = _motor.transform.position;
            float bestScore = float.MaxValue;

            Vector3[] offsets = new Vector3[]
            {
                new Vector3(0f, 0f, 2.2f),
                new Vector3(0f, 0f, -2.2f),
                new Vector3(2.2f, 0f, 0f),
                new Vector3(-2.2f, 0f, 0f)
            };

            for (int i = 0; i < _coverBlocks.Count; i++)
            {
                Transform block = _coverBlocks[i];
                if (block == null) continue;

                for (int o = 0; o < offsets.Length; o++)
                {
                    Vector3 candidate = new Vector3(block.position.x, 0f, block.position.z) + offsets[o];
                    Vector3 fromThreat = new Vector3(candidate.x, 1.0f, candidate.z) - new Vector3(threatPos.x, 1.0f, threatPos.z);
                    float distThreat = fromThreat.magnitude;
                    bool occluded = distThreat > 0.5f &&
                        Physics.Raycast(new Vector3(threatPos.x, 1.0f, threatPos.z), fromThreat.normalized, out RaycastHit hit, distThreat, ~0, QueryTriggerInteraction.Ignore) &&
                        (hit.transform == block || hit.transform.IsChildOf(block));

                    float distSelf = Vector3.Distance(_motor.transform.position, candidate);
                    float score = distSelf + (occluded ? 0f : 25f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPoint = candidate;
                    }
                }
            }

            return bestPoint;
        }
    }

    public sealed class MoveAndInteractStationStrategy : IActionStrategy
    {
        private readonly AgentMotor _motor;
        private readonly Transform _station;
        private readonly float _duration;
        private readonly Action _onCompleted;
        private float _timer;

        public bool CanPerform => _station != null;
        public bool IsComplete { get; private set; }

        public MoveAndInteractStationStrategy(AgentMotor motor, Transform station, float duration, Action onCompleted)
        {
            _motor = motor;
            _station = station;
            _duration = duration;
            _onCompleted = onCompleted;
        }

        public void Start()
        {
            IsComplete = false;
            _timer = _duration;
            _motor.SetDestination(_station.position);
        }

        public void Tick(float deltaTime)
        {
            if (!_motor.HasArrived) return;

            _motor.FacePosition(_station.position, deltaTime);
            _timer -= deltaTime;

            if (_timer <= 0f)
            {
                _onCompleted?.Invoke();
                IsComplete = true;
            }
        }

        public void Stop() => _motor.Stop();
    }
}
