using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.Agents
{
    /// <summary>
    /// Controllable Cyber-Intruder for stealth/tactical infiltration.
    /// Supports WASD manual movement or optional autonomous wandering.
    /// </summary>
    public sealed class IntruderController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 6.8f;
        [SerializeField] private float dashSpeedMultiplier = 2.4f;
        [SerializeField] private float dashDuration = 0.22f;
        [SerializeField] private float dashCooldown = 2.2f;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float arenaHalfExtent = 13.5f;

        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public bool AutoWander { get; set; }
        public bool CanMove { get; set; } = true;
        public float DashCooldownNormalized => Mathf.Clamp01(_dashCooldownTimer / dashCooldown);
        public bool IsDashReady => _dashCooldownTimer <= 0f;

        public event Action OnDefeated;

        private Vector3 _wanderTarget;
        private float _wanderTimer;
        private float _dashActiveTimer;
        private float _dashCooldownTimer;

        private void Awake()
        {
            Health = maxHealth;
            PickNewWanderPoint();
        }

        public void ResetIntruder(Vector3 spawnPosition)
        {
            Health = maxHealth;
            CanMove = true;
            transform.position = spawnPosition;
        }

        public void TakeDamage(float amount)
        {
            if (Health <= 0f) return;

            Health = Mathf.Max(0f, Health - amount);
            if (Health <= 0f)
            {
                CanMove = false;
                OnDefeated?.Invoke();
            }
        }

        private void Update()
        {
            if (!CanMove) return;

            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= Time.deltaTime;
            if (_dashActiveTimer > 0f) _dashActiveTimer -= Time.deltaTime;

            if (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame && IsDashReady)
            {
                _dashActiveTimer = dashDuration;
                _dashCooldownTimer = dashCooldown;
            }

            float currentSpeed = _dashActiveTimer > 0f ? moveSpeed * dashSpeedMultiplier : moveSpeed;

            Vector2 input = ReadMoveInput();
            if (input.sqrMagnitude > 0.01f)
            {
                AutoWander = false;
                Vector3 move = new Vector3(input.x, 0f, input.y).normalized * (currentSpeed * Time.deltaTime);
                MoveClamped(move);
                return;
            }

            if (AutoWander)
            {
                _wanderTimer -= Time.deltaTime;
                Vector3 toPoint = _wanderTarget - transform.position;
                toPoint.y = 0f;

                if (toPoint.magnitude < 0.8f || _wanderTimer <= 0f)
                {
                    PickNewWanderPoint();
                }
                else
                {
                    MoveClamped(toPoint.normalized * (moveSpeed * 0.75f * Time.deltaTime));
                }
            }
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
