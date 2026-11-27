using System;
using System.Collections.Generic;
using GoapSandbox.Actions;
using GoapSandbox.Audio;
using GoapSandbox.Core;
using GoapSandbox.Gameplay;
using GoapSandbox.GOAP;
using GoapSandbox.VFX;
using UnityEngine;

namespace GoapSandbox.Agents
{
    [RequireComponent(typeof(AgentMotor))]
    [RequireComponent(typeof(AgentSensors))]
    public sealed class TacticalGoapAgent : MonoBehaviour
    {
        [Header("Agent Stats")]
        [SerializeField] private string agentId = "SEC-UNIT-01";
        [SerializeField] private AgentArchetype archetype = AgentArchetype.StandardGuard;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float maxShield = 100f;
        [SerializeField] private int maxAmmo = 6;
        [SerializeField] private float attackRange = 7f;
        [SerializeField] private float damagePerShot = 14f;
        [SerializeField] private float fireInterval = 0.85f;

        [Header("Scene References")]
        [SerializeField] private Transform ammoStation;
        [SerializeField] private Transform shieldStation;
        [SerializeField] private Transform medStation;
        [SerializeField] private List<Transform> coverBlocks = new List<Transform>();
        [SerializeField] private List<Transform> patrolWaypoints = new List<Transform>();

        public string AgentId => agentId;
        public AgentArchetype Archetype => archetype;
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public float Shield { get; private set; }
        public float MaxShield => maxShield;
        public int Ammo { get; private set; }
        public int MaxAmmo => maxAmmo;

        public bool IsNeutralized { get; private set; }
        public bool IsEmpStunned => _empStunTimer > 0f;
        public float EmpStunRemaining => Mathf.Max(0f, _empStunTimer);
        public bool CanSeeIntruder => !IsNeutralized && !IsEmpStunned && _sensors != null && _sensors.CanSeeTarget;
        public bool IsBossPhaseTwo { get; private set; }

        public WorldState CurrentBeliefs { get; private set; } = new WorldState();
        public PlanResult LastPlan { get; private set; }
        public GoapAction CurrentAction { get; private set; }
        public Queue<GoapAction> RemainingPlan => _planQueue;

        private AgentMotor _motor;
        private AgentSensors _sensors;
        private GoapPlanner _planner;
        private readonly List<GoapGoal> _goals = new List<GoapGoal>();
        private readonly List<GoapAction> _actions = new List<GoapAction>();
        private readonly Queue<GoapAction> _planQueue = new Queue<GoapAction>();

        private float _replanCooldown;
        private float _radioCooldown;
        private float _empStunTimer;
        private bool _tacticalCoverClaimed;
        private bool _bossReinforcementsCalled;
        private LineRenderer _laserBeam;
        private Material _laserMat;
        private Material _neutralizedMat;
        private Transform _droneRing;
        private Transform _muzzlePoint;
        private float _laserTimer;
        private static readonly List<TacticalGoapAgent> ActiveAgents = new List<TacticalGoapAgent>();

        public event Action OnIntruderDetected;
        public event Action<TacticalGoapAgent> OnBossSummonDrones;

        public void Configure(
            string id,
            AgentArchetype unitArchetype,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            List<Transform> covers,
            List<Transform> waypoints,
            Transform muzzlePoint = null)
        {
            agentId = id;
            archetype = unitArchetype;
            ammoStation = ammo;
            shieldStation = shield;
            medStation = med;
            coverBlocks = covers ?? new List<Transform>();
            patrolWaypoints = waypoints ?? new List<Transform>();
            _muzzlePoint = muzzlePoint;

            if (_motor == null) _motor = GetComponent<AgentMotor>();
            if (_sensors == null) _sensors = GetComponent<AgentSensors>();
            _droneRing = transform.Find("DroneRing");

            ApplyArchetypeStats();
            _sensors.SetTarget(target);
            _sensors.OnIntruderDetected -= HandleSensorDetection;
            _sensors.OnIntruderDetected += HandleSensorDetection;

            BuildGoalsAndActions();
            ForceReplan();
        }

        private void ApplyArchetypeStats()
        {
            float speed = 5.4f;
            float baseOffset = 0f;
            float visionDist = 12.5f;
            float visionAngle = 100f;

            switch (archetype)
            {
                case AgentArchetype.DroneScout:
                    maxHealth = 65f;
                    maxShield = 55f;
                    maxAmmo = 0;
                    attackRange = 8.5f;
                    damagePerShot = 0f;
                    speed = 7.4f;
                    baseOffset = 1.0f;
                    visionDist = 14.0f;
                    visionAngle = 130f;
                    break;

                case AgentArchetype.HeavyEnforcer:
                    maxHealth = 150f;
                    maxShield = 140f;
                    maxAmmo = 10;
                    attackRange = 8.5f;
                    damagePerShot = 16f;
                    fireInterval = 1.05f;
                    speed = 4.1f;
                    visionDist = 13.0f;
                    visionAngle = 95f;
                    break;

                case AgentArchetype.OmegaWardenBoss:
                    maxHealth = 280f;
                    maxShield = 220f;
                    maxAmmo = 14;
                    attackRange = 10.0f;
                    damagePerShot = 18f;
                    fireInterval = 0.85f;
                    speed = 4.2f;
                    visionDist = 14.5f;
                    visionAngle = 115f;
                    break;

                default:
                    maxHealth = 100f;
                    maxShield = 90f;
                    maxAmmo = 6;
                    attackRange = 7.0f;
                    damagePerShot = 14f;
                    fireInterval = 0.88f;
                    speed = 5.4f;
                    visionDist = 12.5f;
                    visionAngle = 100f;
                    break;
            }

            float dmgMult = GameSettings.GetEnemyDamageMultiplier();
            float spdMult = GameSettings.GetEnemySpeedMultiplier();
            float grace = GameSettings.GetSightGraceSeconds();

            Health = maxHealth;
            Shield = maxShield;
            Ammo = maxAmmo;
            damagePerShot *= dmgMult;

            _sensors.ConfigureVision(visionDist, visionAngle, grace);
            _motor.Configure(speed * spdMult, baseOffset, transform.position);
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

        private void OnDestroy()
        {
            if (_sensors != null) _sensors.OnIntruderDetected -= HandleSensorDetection;
            if (_laserMat != null) Destroy(_laserMat);
            if (_neutralizedMat != null) Destroy(_neutralizedMat);
        }

        private void Update()
        {
            if (IsNeutralized) return;

            float dt = Time.deltaTime;

            if (_laserTimer > 0f)
            {
                _laserTimer -= dt;
                if (_laserTimer <= 0f && _laserBeam != null)
                {
                    _laserBeam.enabled = false;
                }
            }

            if (LevelManager.IsMenuShowcase)
            {
                if (_droneRing != null)
                {
                    _droneRing.Rotate(Vector3.up, 180f * dt, Space.Self);
                }
                TickCurrentAction(dt);
                return;
            }

            if (!LevelManager.IsMatchActive)
            {
                _motor.Stop();
                return;
            }

            if (_empStunTimer > 0f)
            {
                _empStunTimer -= dt;
                if (_empStunTimer <= 0f)
                {
                    _motor.SetStunned(false);
                    ForceReplan();
                }
                return;
            }

            if (_droneRing != null)
            {
                _droneRing.Rotate(Vector3.up, 180f * dt, Space.Self);
            }

            _sensors.TickSensors(dt, false);

            if (_sensors.CheckForFallenAllies(ActiveAgents, out Vector3 fallenPos))
            {
                BroadcastSquadAlert(fallenPos);
            }

            RefreshBeliefs();

            if (_radioCooldown > 0f) _radioCooldown -= dt;
            if (_sensors.CanSeeTarget && _radioCooldown <= 0f && archetype != AgentArchetype.DroneScout)
            {
                BroadcastSquadAlert(_sensors.TargetTransform.position);
                _radioCooldown = 2.8f;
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
            if (IsNeutralized) return;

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

            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 0.9f, new Color(0.2f, 0.85f, 1f), 10);

            if (Health <= 0f)
            {
                NeutralizeByTakedown();
            }
        }

        public void ApplyBossBackdoorStrike()
        {
            if (IsNeutralized) return;

            Shield = 0f;
            Health = Mathf.Max(0f, Health - 120f);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 1.1f, new Color(1f, 0.16f, 0.52f), 20);
            CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, new Color(0.1f, 0.92f, 1f), 5.5f, 0.45f);

            if (Health <= 0f)
            {
                NeutralizeByTakedown();
                return;
            }

            if (!IsBossPhaseTwo)
            {
                IsBossPhaseTwo = true;
                fireInterval = 0.62f;
            }
            ForceReplan();
        }

        public void ApplyEmpStun(float duration)
        {
            if (IsNeutralized) return;

            _empStunTimer = Mathf.Max(_empStunTimer, duration);
            if (CurrentAction != null)
            {
                CurrentAction.Strategy?.Stop();
                CurrentAction = null;
            }
            _planQueue.Clear();
            _motor.SetStunned(true);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 1.0f, new Color(0.1f, 0.9f, 1f), 14);
        }

        public void NeutralizeByTakedown()
        {
            if (IsNeutralized) return;

            IsNeutralized = true;
            _empStunTimer = 0f;

            if (CurrentAction != null)
            {
                CurrentAction.Strategy?.Stop();
                CurrentAction = null;
            }
            _planQueue.Clear();
            _motor.DisableNavigation();

            if (_laserBeam != null) _laserBeam.enabled = false;

            // Tilt body flat on floor & dim emissive color so fallen unit is unmistakable
            transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);
            transform.position = new Vector3(transform.position.x, 0.35f, transform.position.z);

            if (_neutralizedMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _neutralizedMat = new Material(lit);
                _neutralizedMat.color = new Color(0.2f, 0.22f, 0.26f);
            }

            Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (allRenderers[i] == null || allRenderers[i] is LineRenderer) continue;
                allRenderers[i].sharedMaterial = _neutralizedMat;
            }
        }

        public void DrainAmmo()
        {
            Ammo = 0;
            ForceReplan();
        }

        public void FireAtTarget(Transform target)
        {
            if (Ammo <= 0 || target == null || IsNeutralized || IsEmpStunned) return;
            Ammo--;

            CyberpunkAudioSynth.Instance?.PlayLaser();

            if (_laserBeam != null)
            {
                _laserBeam.enabled = true;
                Vector3 origin = _muzzlePoint != null ? _muzzlePoint.position : (transform.position + Vector3.up * 1.0f);
                _laserBeam.SetPosition(0, origin);
                _laserBeam.SetPosition(1, target.position + Vector3.up * 0.9f);
                _laserTimer = 0.22f;
            }

            IntruderController intruder = target.GetComponent<IntruderController>();
            if (intruder != null)
            {
                intruder.TakeDamage(damagePerShot);
            }
        }

        public void BroadcastGlobalAlarm(Vector3 intruderPosition)
        {
            for (int i = 0; i < ActiveAgents.Count; i++)
            {
                TacticalGoapAgent ally = ActiveAgents[i];
                if (ally == null || ally == this || ally.IsNeutralized) continue;
                ally._sensors.ReceiveSquadAlert(intruderPosition);
            }
        }

        public void ForceReplan()
        {
            if (IsNeutralized) return;

            if (CurrentAction != null)
            {
                CurrentAction.Strategy?.Stop();
                CurrentAction = null;
            }

            _planQueue.Clear();
            RefreshBeliefs();

            LastPlan = _planner.PlanBestGoal(CurrentBeliefs, _goals, _actions, captureTrace: true);
            if (LastPlan.Success)
            {
                foreach (GoapAction action in LastPlan.Actions)
                {
                    _planQueue.Enqueue(action);
                }
            }

            _replanCooldown = 0.4f;
        }

        private void HandleSensorDetection()
        {
            CyberpunkAudioSynth.Instance?.PlayAlert();
            OnIntruderDetected?.Invoke();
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

            if (Health >= maxHealth * 0.45f && Shield >= maxShield * 0.35f)
            {
                _tacticalCoverClaimed = false;
            }

            if (archetype == AgentArchetype.OmegaWardenBoss && !IsBossPhaseTwo &&
                (Health < maxHealth * 0.55f || Shield <= 0f))
            {
                IsBossPhaseTwo = true;
                fireInterval = 0.62f;
                CyberpunkAudioSynth.Instance?.PlayAlert();
                CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, new Color(1f, 0.16f, 0.55f), 8.5f, 0.65f);
            }

            CurrentBeliefs
                .Set(BeliefKeys.HasTarget, hasTarget)
                .Set(BeliefKeys.TargetInRange, inRange)
                .Set(BeliefKeys.TargetEliminated, false)
                .Set(BeliefKeys.HasAmmo, Ammo > 0)
                .Set(BeliefKeys.LowHealth, Health < maxHealth * 0.45f)
                .Set(BeliefKeys.LowShield, Shield < maxShield * 0.35f)
                .Set(BeliefKeys.InCover, _tacticalCoverClaimed)
                .Set(BeliefKeys.HasPendingPing, _sensors.HasPendingPing)
                .Set(BeliefKeys.AreaSecured, false)
                .Set(BeliefKeys.AlarmBroadcasted, false)
                .Set(BeliefKeys.BossPhaseTwo, IsBossPhaseTwo)
                .Set(BeliefKeys.ReinforcementsCalled, _bossReinforcementsCalled);
        }

        private void BuildGoalsAndActions()
        {
            _goals.Clear();
            _actions.Clear();

            if (archetype == AgentArchetype.DroneScout)
            {
                BuildDroneGoalsAndActions();
                return;
            }

            bool requireCoverToRecover = archetype == AgentArchetype.HeavyEnforcer || archetype == AgentArchetype.OmegaWardenBoss;

            _goals.Add(new GoapGoal(
                "Survive",
                new WorldState().Set(BeliefKeys.LowHealth, false).Set(BeliefKeys.LowShield, false),
                priorityEvaluator: () => (Health < maxHealth * 0.45f || Shield < maxShield * 0.35f) ? 100f * GoapWeightConfig.SurviveWeight : 0f));

            _goals.Add(new GoapGoal(
                "EliminateThreat",
                new WorldState().Set(BeliefKeys.TargetEliminated, true),
                priorityEvaluator: () => _sensors.HasTargetMemory ? 75f * GoapWeightConfig.CombatWeight : 0f));

            _goals.Add(new GoapGoal(
                "InvestigatePing",
                new WorldState().Set(BeliefKeys.HasPendingPing, false),
                priorityEvaluator: () => _sensors.HasPendingPing ? 45f * GoapWeightConfig.InvestigateWeight : 0f));

            _goals.Add(new GoapGoal(
                "PatrolSector",
                new WorldState().Set(BeliefKeys.AreaSecured, true),
                staticPriority: 10f));

            if (archetype == AgentArchetype.OmegaWardenBoss)
            {
                _goals.Add(new GoapGoal(
                    "DeployReinforcements",
                    new WorldState().Set(BeliefKeys.ReinforcementsCalled, true),
                    priorityEvaluator: () => (IsBossPhaseTwo && !_bossReinforcementsCalled) ? 115f : 0f));

                _actions.Add(new GoapAction(
                    "SummonScoutDrones",
                    new WorldState().Set(BeliefKeys.BossPhaseTwo, true),
                    new WorldState().Set(BeliefKeys.ReinforcementsCalled, true),
                    baseCost: 0.8f,
                    strategy: new BossSummonStrategy(_motor, () =>
                    {
                        _bossReinforcementsCalled = true;
                        OnBossSummonDrones?.Invoke(this);
                    })));
            }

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

            if (requireCoverToRecover)
            {
                _actions.Add(new GoapAction(
                    "TakeCover",
                    new WorldState(),
                    new WorldState().Set(BeliefKeys.InCover, true),
                    baseCost: 1.2f,
                    strategy: new TakeCoverStrategy(_motor, _sensors, coverBlocks, () => _tacticalCoverClaimed = true)));
            }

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
                strategy: new AttackTargetStrategy(this, _motor, _sensors, attackRange, fireInterval)));

            _actions.Add(new GoapAction(
                "ResupplyAmmo",
                new WorldState(),
                new WorldState().Set(BeliefKeys.HasAmmo, true),
                costEvaluator: () => DistanceCost(ammoStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, ammoStation, 1.2f, () => Ammo = maxAmmo)));

            WorldState recoverPre = requireCoverToRecover
                ? new WorldState().Set(BeliefKeys.InCover, true)
                : new WorldState();

            _actions.Add(new GoapAction(
                "RechargeShield",
                recoverPre,
                new WorldState().Set(BeliefKeys.LowShield, false),
                costEvaluator: () => DistanceCost(shieldStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, shieldStation, 1.5f, () => Shield = maxShield)));

            _actions.Add(new GoapAction(
                "UseMedInjector",
                recoverPre,
                new WorldState().Set(BeliefKeys.LowHealth, false),
                costEvaluator: () => DistanceCost(medStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, medStation, 1.5f, () => Health = maxHealth)));
        }

        private void BuildDroneGoalsAndActions()
        {
            _goals.Add(new GoapGoal(
                "Survive",
                new WorldState().Set(BeliefKeys.LowShield, false),
                priorityEvaluator: () => Shield < maxShield * 0.35f ? 100f * GoapWeightConfig.SurviveWeight : 0f));

            _goals.Add(new GoapGoal(
                "BroadcastIntruderAlert",
                new WorldState().Set(BeliefKeys.AlarmBroadcasted, true),
                priorityEvaluator: () => _sensors.HasTargetMemory ? 85f * GoapWeightConfig.CombatWeight : 0f));

            _goals.Add(new GoapGoal(
                "InvestigatePing",
                new WorldState().Set(BeliefKeys.HasPendingPing, false),
                priorityEvaluator: () => _sensors.HasPendingPing ? 45f * GoapWeightConfig.InvestigateWeight : 0f));

            _goals.Add(new GoapGoal(
                "PatrolSector",
                new WorldState().Set(BeliefKeys.AreaSecured, true),
                staticPriority: 10f));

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
                "BroadcastGlobalAlarm",
                new WorldState().Set(BeliefKeys.HasTarget, true),
                new WorldState().Set(BeliefKeys.AlarmBroadcasted, true),
                baseCost: 1f,
                strategy: new BroadcastGlobalAlarmStrategy(this, _motor, _sensors)));

            _actions.Add(new GoapAction(
                "RechargeShield",
                new WorldState(),
                new WorldState().Set(BeliefKeys.LowShield, false),
                costEvaluator: () => DistanceCost(shieldStation, 1.5f),
                strategy: new MoveAndInteractStationStrategy(_motor, shieldStation, 1.4f, () => Shield = maxShield)));
        }

        private void BroadcastSquadAlert(Vector3 intruderPosition)
        {
            const float radioRange = 16f;
            bool alertedAny = false;
            for (int i = 0; i < ActiveAgents.Count; i++)
            {
                TacticalGoapAgent ally = ActiveAgents[i];
                if (ally == null || ally == this || ally.IsNeutralized) continue;
                if (Vector3.Distance(transform.position, ally.transform.position) <= radioRange)
                {
                    ally._sensors.ReceiveSquadAlert(intruderPosition);
                    alertedAny = true;
                }
            }

            if (alertedAny)
            {
                CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, new Color(1f, 0.55f, 0.1f), radioRange, 0.65f);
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
            _laserMat = new Material(Shader.Find("Sprites/Default"));
            _laserBeam.sharedMaterial = _laserMat;
            _laserBeam.startColor = new Color(1f, 0.2f, 0.45f, 1f);
            _laserBeam.endColor = new Color(1f, 0.7f, 0.2f, 1f);
        }

        private sealed class BossSummonStrategy : IActionStrategy
        {
            private readonly AgentMotor _motor;
            private readonly Action _onSummon;
            private float _timer;

            public bool CanPerform => true;
            public bool IsComplete { get; private set; }

            public BossSummonStrategy(AgentMotor motor, Action onSummon)
            {
                _motor = motor;
                _onSummon = onSummon;
            }

            public void Start()
            {
                IsComplete = false;
                _timer = 0.35f;
                _motor.Stop();
            }

            public void Tick(float deltaTime)
            {
                _timer -= deltaTime;
                if (_timer <= 0f && !IsComplete)
                {
                    _onSummon?.Invoke();
                    IsComplete = true;
                }
            }

            public void Stop() { }
        }
    }
}
