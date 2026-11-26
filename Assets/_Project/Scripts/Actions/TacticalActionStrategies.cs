using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.GOAP;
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

            // If target hid behind cover, arrive at last known position and sweep left/right before giving up.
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

        // Range/vision are modeled via WorldState preconditions (TargetInRange) so A* can chain ChaseTarget -> AttackTarget.
        public bool CanPerform => _agent.Ammo > 0;
        public bool IsComplete { get; private set; }

        public AttackTargetStrategy(TacticalGoapAgent agent, AgentMotor motor, AgentSensors sensors, float attackRange, float fireInterval = 0.65f)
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
            _cooldown = 0.15f;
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
