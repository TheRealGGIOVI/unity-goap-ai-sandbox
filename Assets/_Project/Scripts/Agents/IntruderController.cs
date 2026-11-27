using System;
using System.Collections.Generic;
using GoapSandbox.Audio;
using GoapSandbox.Gameplay;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.Agents
{
    /// <summary>
    /// Controllable Cyber-Intruder with Netrunner abilities: Dash (Shift), EMP (Q),
    /// Optical Cloak (C), and Stealth Takedown (F), plus WASD movement or Auto-Wander.
    /// </summary>
    public sealed class IntruderController : MonoBehaviour
    {
        [Header("Movement & Survival")]
        [SerializeField] private float moveSpeed = 7.0f;
        [SerializeField] private float dashSpeedMultiplier = 2.5f;
        [SerializeField] private float dashDuration = 0.22f;
        [SerializeField] private float dashCooldown = 2.0f;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float arenaHalfExtent = 13.5f;

        [Header("Netrunner Energy & Abilities")]
        [SerializeField] private float maxEnergy = 100f;
        [SerializeField] private float energyRegenPerSec = 15f;
        [SerializeField] private float empCooldown = 6.0f;
        [SerializeField] private float empEnergyCost = 35f;
        [SerializeField] private float empRadius = 7.5f;
        [SerializeField] private float empStunDuration = 4.5f;
        [SerializeField] private float cloakDrainPerSec = 26f;
        [SerializeField] private float cloakCooldown = 5.5f;
        [SerializeField] private float takedownRange = 2.3f;

        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public float Energy { get; private set; }
        public float MaxEnergy => maxEnergy;

        public bool AutoWander { get; set; }
        public bool CanMove { get; set; } = true;
        public bool IsBreaching { get; set; }
        public bool IsCloaked { get; private set; }

        public float DashCooldownRemaining => Mathf.Max(0f, _dashCooldownTimer);
        public float DashCooldownNormalized => Mathf.Clamp01(_dashCooldownTimer / dashCooldown);
        public bool IsDashReady => _dashCooldownTimer <= 0f;

        public float EmpCooldownRemaining => Mathf.Max(0f, _empCooldownTimer);
        public float EmpCooldownNormalized => Mathf.Clamp01(_empCooldownTimer / empCooldown);
        public bool IsEmpReady => _empCooldownTimer <= 0f && Energy >= empEnergyCost;

        public float CloakCooldownRemaining => Mathf.Max(0f, _cloakCooldownTimer);
        public float CloakCooldownNormalized => Mathf.Clamp01(_cloakCooldownTimer / cloakCooldown);
        public bool IsCloakReady => IsCloaked || (_cloakCooldownTimer <= 0f && Energy >= 15f);

        public float MineCooldownRemaining => Mathf.Max(0f, _mineCooldownTimer);
        public float MineCooldownNormalized => Mathf.Clamp01(_mineCooldownTimer / 6f);
        public bool IsMineReady => _mineCooldownTimer <= 0f && Energy >= 25f;
        public CyberMine ActiveMine { get; private set; }

        public TacticalGoapAgent TakedownCandidate { get; private set; }

        public event Action OnDefeated;
        public event Action<float> OnDamageTaken;
        public event Action OnTakedownPerformed;

        private readonly List<TacticalGoapAgent> _sectorAgents = new List<TacticalGoapAgent>();
        private readonly List<SecurityTurret> _sectorTurrets = new List<SecurityTurret>();
        private readonly List<LaserSecurityDoor> _sectorDoors = new List<LaserSecurityDoor>();
        private readonly List<SecurityCamera> _sectorCameras = new List<SecurityCamera>();

        private Vector3 _wanderTarget;
        private float _wanderTimer;
        private float _dashActiveTimer;
        private float _dashCooldownTimer;
        private float _empCooldownTimer;
        private float _cloakCooldownTimer;
        private float _mineCooldownTimer;

        private Renderer[] _visualRenderers;
        private Material _opaqueMat;
        private Material _cloakMat;
        private static readonly Color BaseColor = new Color(0.95f, 0.15f, 0.55f);
        private static readonly Color CloakColor = new Color(0.15f, 0.95f, 1f, 0.42f);

        private void Awake()
        {
            Health = maxHealth;
            Energy = maxEnergy;
            Renderer selfRenderer = GetComponent<Renderer>();
            if (selfRenderer != null) _visualRenderers = new Renderer[] { selfRenderer };
            InitMaterials();
            PickNewWanderPoint();
        }

        private void OnDestroy()
        {
            if (_opaqueMat != null) Destroy(_opaqueMat);
            if (_cloakMat != null) Destroy(_cloakMat);
        }

        public void SetVisualRenderers(Renderer[] renderers)
        {
            if (renderers != null && renderers.Length > 0)
            {
                _visualRenderers = renderers;
            }
        }

        private void InitMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _opaqueMat = new Material(litShader);
            _opaqueMat.color = BaseColor;
            _opaqueMat.EnableKeyword("_EMISSION");
            _opaqueMat.SetColor("_EmissionColor", BaseColor * 1.8f);

            Shader holoShader = Resources.Load<Shader>("Shaders/CyberpunkHologram");
            if (holoShader != null)
            {
                _cloakMat = new Material(holoShader);
                _cloakMat.SetColor("_BaseColor", CloakColor);
                _cloakMat.SetColor("_RimColor", new Color(0.25f, 1f, 0.85f, 1f));
                _cloakMat.SetFloat("_Alpha", 0.35f);
            }
            else
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _cloakMat = new Material(unlitShader);
                _cloakMat.SetFloat("_Surface", 1f);
                _cloakMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _cloakMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _cloakMat.SetInt("_ZWrite", 0);
                _cloakMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _cloakMat.renderQueue = 3000;
                _cloakMat.color = CloakColor;
            }
        }

        public void SetSectorEntities(
            IReadOnlyList<TacticalGoapAgent> agents,
            IReadOnlyList<SecurityTurret> turrets,
            IReadOnlyList<LaserSecurityDoor> doors = null,
            IReadOnlyList<SecurityCamera> cameras = null)
        {
            _sectorAgents.Clear();
            if (agents != null) _sectorAgents.AddRange(agents);
            _sectorTurrets.Clear();
            if (turrets != null) _sectorTurrets.AddRange(turrets);
            _sectorDoors.Clear();
            if (doors != null) _sectorDoors.AddRange(doors);
            _sectorCameras.Clear();
            if (cameras != null) _sectorCameras.AddRange(cameras);
        }

        public void RegisterDynamicAgent(TacticalGoapAgent agent)
        {
            if (agent != null && !_sectorAgents.Contains(agent))
            {
                _sectorAgents.Add(agent);
            }
        }

        public void ResetIntruder(Vector3 spawnPosition)
        {
            Health = maxHealth;
            Energy = maxEnergy;
            CanMove = true;
            SetCloak(false);
            transform.position = spawnPosition;
        }

        public void TakeDamage(float amount)
        {
            if (!LevelManager.IsMatchActive || Health <= 0f) return;

            Health = Mathf.Max(0f, Health - amount);
            OnDamageTaken?.Invoke(amount);
            CyberpunkVFXManager.Instance?.TriggerChromaticPulse(0.42f);
            CyberpunkVFXManager.Instance?.TriggerCameraShake(0.28f);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 0.9f, new Color(1f, 0.2f, 0.4f), 10);

            if (Health <= 0f)
            {
                SetCloak(false);
                CanMove = false;
                OnDefeated?.Invoke();
            }
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive || !CanMove) return;

            float dt = Time.deltaTime;

            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_dashActiveTimer > 0f) _dashActiveTimer -= dt;
            if (_empCooldownTimer > 0f) _empCooldownTimer -= dt;
            if (_cloakCooldownTimer > 0f) _cloakCooldownTimer -= dt;
            if (_mineCooldownTimer > 0f) _mineCooldownTimer -= dt;

            UpdateCloakAndEnergy(dt);
            UpdateTakedownCandidate();
            if (IsBreaching) return;

            HandleAbilityInputs();

            float currentSpeed = _dashActiveTimer > 0f ? moveSpeed * dashSpeedMultiplier : moveSpeed;

            Vector2 input = ReadMoveInput();
            if (input.sqrMagnitude > 0.01f)
            {
                AutoWander = false;
                Vector3 move = new Vector3(input.x, 0f, input.y).normalized * (currentSpeed * dt);
                MoveClamped(move);
                return;
            }

            if (AutoWander)
            {
                _wanderTimer -= dt;
                Vector3 toPoint = _wanderTarget - transform.position;
                toPoint.y = 0f;

                if (toPoint.magnitude < 0.8f || _wanderTimer <= 0f)
                {
                    PickNewWanderPoint();
                }
                else
                {
                    MoveClamped(toPoint.normalized * (moveSpeed * 0.75f * dt));
                }
            }
        }

        private void UpdateCloakAndEnergy(float dt)
        {
            if (IsCloaked)
            {
                Energy = Mathf.Max(0f, Energy - cloakDrainPerSec * dt);
                if (Energy <= 0f)
                {
                    SetCloak(false);
                    _cloakCooldownTimer = cloakCooldown;
                }
            }
            else
            {
                Energy = Mathf.Min(maxEnergy, Energy + energyRegenPerSec * dt);
            }
        }

        private void HandleAbilityInputs()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // Dash
            if (kb.leftShiftKey.wasPressedThisFrame && IsDashReady)
            {
                _dashActiveTimer = dashDuration;
                _dashCooldownTimer = dashCooldown;
                CyberpunkAudioSynth.Instance?.PlayDash();
                CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 0.4f, new Color(0.1f, 0.9f, 1f), 10);
            }

            // EMP Blast
            if (kb.qKey.wasPressedThisFrame && IsEmpReady)
            {
                TriggerEmp();
            }

            // Optical Cloak toggle
            if (kb.cKey.wasPressedThisFrame && IsCloakReady)
            {
                if (IsCloaked)
                {
                    SetCloak(false);
                    _cloakCooldownTimer = cloakCooldown * 0.5f;
                }
                else
                {
                    SetCloak(true);
                }
            }

            // Deploy Tactical EMP Decoy Mine
            if (kb.gKey.wasPressedThisFrame && IsMineReady)
            {
                Energy = Mathf.Max(0f, Energy - 25f);
                _mineCooldownTimer = 6.0f;
                if (ActiveMine != null) Destroy(ActiveMine.gameObject);

                GameObject mineObj = new GameObject("CyberMine");
                mineObj.transform.position = new Vector3(transform.position.x, 0.05f, transform.position.z);
                ActiveMine = mineObj.AddComponent<CyberMine>();
                ActiveMine.Initialize(_sectorAgents, _sectorTurrets, _sectorCameras);
                CyberpunkAudioSynth.Instance?.PlayHackTick();
            }

            // Stealth Takedown / Boss Backdoor Strike
            if (kb.fKey.wasPressedThisFrame && TakedownCandidate != null)
            {
                if (TakedownCandidate.Archetype == AgentArchetype.OmegaWardenBoss)
                {
                    TakedownCandidate.ApplyBossBackdoorStrike();
                }
                else
                {
                    TakedownCandidate.NeutralizeByTakedown();
                    OnTakedownPerformed?.Invoke();
                }
                CyberpunkAudioSynth.Instance?.PlayTakedown();
                CyberpunkVFXManager.Instance?.SpawnSparks(TakedownCandidate.transform.position + Vector3.up * 0.8f, new Color(0.2f, 1f, 0.6f), 16);
                TakedownCandidate = null;
            }
        }

        private void TriggerEmp()
        {
            Energy = Mathf.Max(0f, Energy - empEnergyCost);
            _empCooldownTimer = empCooldown;

            CyberpunkAudioSynth.Instance?.PlayEmp();
            CyberpunkVFXManager.Instance?.TriggerChromaticPulse(0.35f);
            CyberpunkVFXManager.Instance?.TriggerCameraShake(0.22f);
            CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, new Color(0.1f, 0.9f, 1f), empRadius, 0.55f);

            for (int i = 0; i < _sectorAgents.Count; i++)
            {
                TacticalGoapAgent agent = _sectorAgents[i];
                if (agent == null || agent.IsNeutralized) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(agent.transform.position)) <= empRadius)
                {
                    agent.ApplyEmpStun(empStunDuration);
                }
            }

            for (int i = 0; i < _sectorTurrets.Count; i++)
            {
                SecurityTurret turret = _sectorTurrets[i];
                if (turret == null) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(turret.transform.position)) <= empRadius)
                {
                    turret.ApplyEmpStun(empStunDuration);
                }
            }

            for (int i = 0; i < _sectorDoors.Count; i++)
            {
                LaserSecurityDoor door = _sectorDoors[i];
                if (door == null) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(door.transform.position)) <= empRadius)
                {
                    door.ApplyEmpStun(6.0f);
                }
            }

            for (int i = 0; i < _sectorCameras.Count; i++)
            {
                SecurityCamera cam = _sectorCameras[i];
                if (cam == null) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(cam.transform.position)) <= empRadius)
                {
                    cam.ApplyEmpStun(6.0f);
                }
            }
        }

        private Material[] _savedOpaqueMaterials;

        private void SetCloak(bool active)
        {
            if (IsCloaked == active) return;
            IsCloaked = active;
            CyberpunkAudioSynth.Instance?.PlayCloak(active);

            if (_visualRenderers == null || _visualRenderers.Length == 0) return;

            if (active)
            {
                if (_savedOpaqueMaterials == null || _savedOpaqueMaterials.Length != _visualRenderers.Length)
                {
                    _savedOpaqueMaterials = new Material[_visualRenderers.Length];
                }
                for (int i = 0; i < _visualRenderers.Length; i++)
                {
                    if (_visualRenderers[i] == null) continue;
                    _savedOpaqueMaterials[i] = _visualRenderers[i].sharedMaterial;
                    _visualRenderers[i].sharedMaterial = _cloakMat;
                }
            }
            else if (_savedOpaqueMaterials != null)
            {
                for (int i = 0; i < _visualRenderers.Length; i++)
                {
                    if (_visualRenderers[i] == null) continue;
                    _visualRenderers[i].sharedMaterial = _savedOpaqueMaterials[i] ?? _opaqueMat;
                }
            }
        }

        private void UpdateTakedownCandidate()
        {
            TacticalGoapAgent best = null;
            float bestDist = takedownRange;

            for (int i = 0; i < _sectorAgents.Count; i++)
            {
                TacticalGoapAgent agent = _sectorAgents[i];
                if (agent == null || agent.IsNeutralized) continue;
                if (agent.Archetype == AgentArchetype.DroneScout && !agent.IsEmpStunned) continue;
                if (agent.Archetype == AgentArchetype.OmegaWardenBoss && !agent.IsEmpStunned) continue;

                float d = Vector3.Distance(Flatten(transform.position), Flatten(agent.transform.position));
                if (d > bestDist) continue;

                Vector3 guardToPlayer = (Flatten(transform.position) - Flatten(agent.transform.position)).normalized;
                float facingDot = Vector3.Dot(Flatten(agent.transform.forward).normalized, guardToPlayer);

                if (agent.IsEmpStunned || (!agent.CanSeeIntruder && facingDot < 0.35f))
                {
                    best = agent;
                    bestDist = d;
                }
            }

            TakedownCandidate = best;
        }

        private void MoveClamped(Vector3 delta)
        {
            if (delta.sqrMagnitude < 0.000001f) return;

            const float radius = 0.52f;
            Vector3 origin = new Vector3(transform.position.x, 1.0f, transform.position.z);
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;

            Vector3 resolvedDelta = delta;
            if (Physics.SphereCast(origin, radius, dir, out RaycastHit hit, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!IsCharacterCollider(hit.collider))
                {
                    Vector3 slideDir = Vector3.ProjectOnPlane(dir, new Vector3(hit.normal.x, 0f, hit.normal.z)).normalized;
                    float safeDist = Mathf.Max(0f, hit.distance - 0.05f);
                    Vector3 slideDelta = slideDir * (dist - safeDist);

                    if (slideDelta.sqrMagnitude > 0.000001f &&
                        Physics.SphereCast(origin + dir * safeDist, radius, slideDir, out RaycastHit slideHit, slideDelta.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore) &&
                        !IsCharacterCollider(slideHit.collider))
                    {
                        slideDelta = Vector3.zero;
                    }

                    resolvedDelta = dir * safeDist + slideDelta;
                }
            }

            Vector3 next = transform.position + resolvedDelta;
            next.x = Mathf.Clamp(next.x, -arenaHalfExtent, arenaHalfExtent);
            next.z = Mathf.Clamp(next.z, -arenaHalfExtent, arenaHalfExtent);
            transform.position = next;

            if (resolvedDelta.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(resolvedDelta.normalized, Vector3.up),
                    12f * Time.deltaTime);
            }
        }

        private static bool IsCharacterCollider(Collider col) =>
            col.GetComponent<TacticalGoapAgent>() != null ||
            col.GetComponent<IntruderController>() != null ||
            col.name == "ArenaFloor";

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void PickNewWanderPoint()
        {
            _wanderTarget = new Vector3(
                UnityEngine.Random.Range(-arenaHalfExtent + 2f, arenaHalfExtent - 2f),
                transform.position.y,
                UnityEngine.Random.Range(-arenaHalfExtent + 2f, arenaHalfExtent - 2f));
            _wanderTimer = UnityEngine.Random.Range(2.5f, 5f);
        }

        private static Vector2 ReadMoveInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y);
        }
    }
}
