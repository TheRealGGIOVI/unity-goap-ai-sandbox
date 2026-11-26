using System.Collections.Generic;
using GoapSandbox.Actions;
using GoapSandbox.Core;
using GoapSandbox.GOAP;
using UnityEngine;

namespace GoapSandbox.Agents
{
    [RequireComponent(typeof(AgentMotor))]
    [RequireComponent(typeof(AgentSensors))]
    public sealed class TacticalGoapAgent : MonoBehaviour
    {
        [Header("Agent Stats")]
        [SerializeField] private string agentId = "SEC-UNIT-01";
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float maxShield = 100f;
        [SerializeField] private int maxAmmo = 6;
        [SerializeField] private float attackRange = 7f;
        [SerializeField] private float damagePerShot = 18f;

        [Header("Scene References")]
        [SerializeField] private Transform ammoStation;
        [SerializeField] private Transform shieldStation;
        [SerializeField] private Transform medStation;
        [SerializeField] private Transform coverPoint;
        [SerializeField] private List<Transform> patrolWaypoints = new List<Transform>();

        public string AgentId => agentId;
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public float Shield { get; private set; }
        public float MaxShield => maxShield;
        public int Ammo { get; private set; }
        public int MaxAmmo => maxAmmo;

        public WorldState CurrentBeliefs { get; private set; } = new WorldState();
        public PlanResult LastPlan { get; private set; }
        public GoapAction CurrentAction { get; private set; }
        public IReadOnlyList<GoapAction> RemainingPlan => _planQueue.ToArray();

        private AgentMotor _motor;
        private AgentSensors _sensors;
        private GoapPlanner _planner;
        private readonly List<GoapGoal> _goals = new List<GoapGoal>();
        private readonly List<GoapAction> _actions = new List<GoapAction>();
        private readonly Queue<GoapAction> _planQueue = new Queue<GoapAction>();

        private float _replanCooldown;
        private float _radioCooldown;
        private LineRenderer _laserBeam;
        private float _laserTimer;
        private static readonly List<TacticalGoapAgent> ActiveAgents = new List<TacticalGoapAgent>();

        public void Configure(
            string id,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            Transform cover,
            List<Transform> waypoints)
        {
            agentId = id;
            ammoStation = ammo;
            shieldStation = shield;
            medStation = med;
            coverPoint = cover;
            patrolWaypoints = waypoints;

            if (_sensors == null) _sensors = GetComponent<AgentSensors>();
            _sensors.SetTarget(target);

            BuildGoalsAndActions();
            ForceReplan();
        }

        private void Awake()
        {
            _motor = GetComponent<AgentMotor>();
            _sensors = GetComponent<AgentSensors>();
            _planner = new GoapPlanner();

            Health = maxHealth;
            Shield = maxShield;
            Ammo = maxAmmo;

            SetupLaserVisual();
        }

        private void Start()
        {
            if (_goals.Count == 0)
            {
                BuildGoalsAndActions();
                ForceReplan();
            }
        }

        private void OnEnable() => ActiveAgents.Add(this);

        private void OnDisable() => ActiveAgents.Remove(this);

        private void Update()
        {
            float dt = Time.deltaTime;
            _sensors.TickSensors(dt);
            RefreshBeliefs();

            if (_radioCooldown > 0f) _radioCooldown -= dt;
            if (_sensors.CanSeeTarget && _radioCooldown <= 0f)
            {
                BroadcastSquadAlert(_sensors.TargetTransform.position);
                _radioCooldown = 2.5f;
            }

            if (_laserTimer > 0f)
            {
                _laserTimer -= dt;
                if (_laserTimer <= 0f && _laserBeam != null)
                {
                    _laserBeam.enabled = false;
                }
            }

            _replanCooldown -= dt;
            if (ShouldInterruptForHigherPriorityGoal())
            {
                ForceReplan();
            }

            TickCurrentAction(dt);
        }

        public void ApplyDamage(float amount)
        {
            if (Shield > 0f)
            {
                float absorbed = Mathf.Min(Shield, amount);
                Shield -= absorbed;
                amount -= absorbed;
            }

            if (amount > 0f)
            {
                Health = Mathf.Max(0f, Health - amount);
            }
        }

        public void DrainAmmo()
        {
            Ammo = 0;
            ForceReplan();
        }

        public void FireAtTarget(Transform target)
        {
            if (Ammo <= 0 || target == null) return;
            Ammo--;

            if (_laserBeam != null)
            {
                _laserBeam.enabled = true;
                _laserBeam.SetPosition(0, transform.position + Vector3.up * 1.0f);
                _laserBeam.SetPosition(1, target.position + Vector3.up * 0.9f);
                _laserTimer = 0.22f;
            }

            var intruder = target.GetComponent<IntruderController>();
            if (intruder != null)
            {
                intruder.TakeDamage(damagePerShot);
            }
        }

        public void ForceReplan()
        {
            if (CurrentAction != null)
            {
                CurrentAction.Strategy?.Stop();
                CurrentAction = null;
            }

            _planQueue.Clear();
            RefreshBeliefs();

            LastPlan = _planner.PlanBestGoal(CurrentBeliefs, _goals, _actions);
            if (LastPlan.Success)
            {
                foreach (GoapAction action in LastPlan.Actions)
                {
                    _planQueue.Enqueue(action);
                }
            }

            _replanCooldown = 0.4f;
        }

        private void TickCurrentAction(float dt)
        {
            if (CurrentAction == null)
            {
                if (_planQueue.Count == 0)
                {
                    if (_replanCooldown <= 0f) ForceReplan();
                    return;
                }

                CurrentAction = _planQueue.Dequeue();
                if (!CurrentAction.IsAvailable())
                {
                    CurrentAction = null;
                    ForceReplan();
                    return;
                }

                CurrentAction.Strategy?.Start();
            }

            CurrentAction.Strategy?.Tick(dt);

            if (CurrentAction.Strategy == null || CurrentAction.Strategy.IsComplete)
            {
                CurrentAction.Strategy?.Stop();
                CurrentAction = null;
            }
        }

        private bool ShouldInterruptForHigherPriorityGoal()
        {
            if (_replanCooldown > 0f || LastPlan == null || !LastPlan.Success || LastPlan.Goal == null)
                return false;

            float currentPriority = LastPlan.Goal.GetPriority();
            foreach (GoapGoal goal in _goals)
            {
                if (goal == LastPlan.Goal) continue;
                if (goal.GetPriority() > currentPriority + 0.5f && !CurrentBeliefs.Satisfies(goal.DesiredState))
                {
                    return true;
                }
            }
            return false;
        }

        private void RefreshBeliefs()
        {
            bool hasTarget = _sensors.HasTargetMemory;
            bool inRange = _sensors.CanSeeTarget && _sensors.DistanceToTarget() <= attackRange;

            CurrentBeliefs
                .Set(BeliefKeys.HasTarget, hasTarget)
                .Set(BeliefKeys.TargetInRange, inRange)
                .Set(BeliefKeys.TargetEliminated, false)
                .Set(BeliefKeys.HasAmmo, Ammo > 0)
                .Set(BeliefKeys.LowHealth, Health < maxHealth * 0.45f)
                .Set(BeliefKeys.LowShield, Shield < maxShield * 0.35f)
                .Set(BeliefKeys.InCover, coverPoint != null && Vector3.Distance(transform.position, coverPoint.position) < 1.5f)
                .Set(BeliefKeys.HasPendingPing, _sensors.HasPendingPing)
                .Set(BeliefKeys.AreaSecured, false);
        }

        private void BuildGoalsAndActions()
        {
            _goals.Clear();
            _actions.Clear();

            // Goals with dynamic priorities
            _goals.Add(new GoapGoal(
                "Survive",
                new WorldState().Set(BeliefKeys.LowHealth, false).Set(BeliefKeys.LowShield, false),
                priorityEvaluator: () => (Health < maxHealth * 0.45f || Shield < maxShield * 0.35f) ? 100f : 0f));

            _goals.Add(new GoapGoal(
                "EliminateThreat",
                new WorldState().Set(BeliefKeys.TargetEliminated, true),
                priorityEvaluator: () => _sensors.HasTargetMemory ? 75f : 0f));

            _goals.Add(new GoapGoal(
                "InvestigatePing",
                new WorldState().Set(BeliefKeys.HasPendingPing, false),
                priorityEvaluator: () => _sensors.HasPendingPing ? 45f : 0f));

            _goals.Add(new GoapGoal(
                "PatrolSector",
                new WorldState().Set(BeliefKeys.AreaSecured, true),
                staticPriority: 10f));

            // Modular Actions
            _actions.Add(new GoapAction(
                "Patrol",
                new WorldState(),
                new WorldState().Set(BeliefKeys.AreaSecured, true),
                baseCost: 2f,
                strategy: new PatrolStrategy(_motor, patrolWaypoints)));

            _actions.Add(new GoapAction(
                "InvestigateAcousticPing",
                new WorldState().Set(BeliefKeys.HasPendingPing, true),
                new WorldState().Set(BeliefKeys.HasPendingPing, false),
                baseCost: 1f,
                strategy: new InvestigatePingStrategy(_motor, _sensors)));

            _actions.Add(new GoapAction(
                "ChaseTarget",
                new WorldState().Set(BeliefKeys.HasTarget, true),
                new WorldState().Set(BeliefKeys.TargetInRange, true),
                baseCost: 2f,
                strategy: new ChaseTargetStrategy(_motor, _sensors, attackRange)));

            _actions.Add(new GoapAction(
                "AttackTarget",
                new WorldState().Set(BeliefKeys.TargetInRange, true).Set(BeliefKeys.HasAmmo, true),
                new WorldState().Set(BeliefKeys.TargetEliminated, true),
                baseCost: 1f,
                strategy: new AttackTargetStrategy(this, _motor, _sensors, attackRange)));

            _actions.Add(new GoapAction(
                "ResupplyAmmo",
                new WorldState(),
                new WorldState().Set(BeliefKeys.HasAmmo, true),
                costEvaluator: () => DistanceCost(ammoStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, ammoStation, 1.2f, () => Ammo = maxAmmo)));

            _actions.Add(new GoapAction(
                "RechargeShield",
                new WorldState(),
                new WorldState().Set(BeliefKeys.LowShield, false),
                costEvaluator: () => DistanceCost(shieldStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, shieldStation, 1.5f, () => Shield = maxShield)));

            _actions.Add(new GoapAction(
                "UseMedInjector",
                new WorldState(),
                new WorldState().Set(BeliefKeys.LowHealth, false),
                costEvaluator: () => DistanceCost(medStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, medStation, 1.5f, () => Health = maxHealth)));
        }

        private void BroadcastSquadAlert(Vector3 intruderPosition)
        {
            const float radioRange = 16f;
            for (int i = 0; i < ActiveAgents.Count; i++)
            {
                TacticalGoapAgent ally = ActiveAgents[i];
                if (ally == null || ally == this) continue;
                if (Vector3.Distance(transform.position, ally.transform.position) <= radioRange)
                {
                    ally._sensors.ReceiveSquadAlert(intruderPosition);
                }
            }
        }

        private float DistanceCost(Transform target, float baseWeight)
        {
            if (target == null) return 99f;
            return baseWeight + Vector3.Distance(transform.position, target.position) * 0.1f;
        }

        private void SetupLaserVisual()
        {
            _laserBeam = gameObject.AddComponent<LineRenderer>();
            _laserBeam.enabled = false;
            _laserBeam.positionCount = 2;
            _laserBeam.startWidth = 0.16f;
            _laserBeam.endWidth = 0.06f;
            _laserBeam.material = new Material(Shader.Find("Sprites/Default"));
            _laserBeam.startColor = new Color(1f, 0.2f, 0.45f, 1f);
            _laserBeam.endColor = new Color(1f, 0.7f, 0.2f, 1f);
        }
    }
}
