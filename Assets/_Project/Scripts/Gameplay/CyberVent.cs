using GoapSandbox.Audio;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Bidirectional glowing Cyberpunk floor vent grate enabling rapid stealth traversal [V].
    /// </summary>
    public sealed class CyberVent : MonoBehaviour
    {
        public bool IsPlayerInRange { get; private set; }
        public bool IsOnCooldown => _cooldownTimer > 0f;
        public float CooldownRemaining => Mathf.Max(0f, _cooldownTimer);

        private Transform _intruder;
        private CyberVent _partner;
        private Material _coreMat;
        private float _cooldownTimer;

        private static readonly Color ReadyColor = new Color(0.08f, 0.92f, 1f);
        private static readonly Color CooldownColor = new Color(0.24f, 0.32f, 0.42f);

        public void Initialize(Transform intruder, CyberVent partner)
        {
            _intruder = intruder;
            _partner = partner;
            BuildVisuals();
        }

        public void SetPartner(CyberVent partner) => _partner = partner;

        private void BuildVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "VentFrame";
            frame.transform.SetParent(transform, false);
            frame.transform.localScale = new Vector3(1.5f, 0.08f, 1.5f);
            Destroy(frame.GetComponent<Collider>());
            frame.GetComponent<Renderer>().sharedMaterial = new Material(litShader) { color = new Color(0.10f, 0.13f, 0.20f) };

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "VentCore";
            core.transform.SetParent(transform, false);
            core.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            core.transform.localScale = new Vector3(1.1f, 0.06f, 1.1f);
            Destroy(core.GetComponent<Collider>());
            _coreMat = new Material(litShader);
            ApplyGlow(ReadyColor, 1.9f);
            core.GetComponent<Renderer>().sharedMaterial = _coreMat;
        }

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
        }

        private void TriggerSharedCooldown(float seconds)
        {
            _cooldownTimer = Mathf.Max(_cooldownTimer, seconds);
            ApplyGlow(CooldownColor, 0.3f);
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive) return;

            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer <= 0f)
                {
                    ApplyGlow(ReadyColor, 1.9f);
                }
            }

            IsPlayerInRange = false;
            if (_intruder == null || _partner == null) return;

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(_intruder.position.x, 0f, _intruder.position.z));

            if (dist > 1.9f) return;
            IsPlayerInRange = true;

            if (!IsOnCooldown && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
            {
                Vector3 dest = new Vector3(_partner.transform.position.x, _intruder.position.y, _partner.transform.position.z);
                CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, ReadyColor, 3.5f, 0.4f);
                _intruder.position = dest;
                CyberpunkVFXManager.Instance?.SpawnShockwave(dest, ReadyColor, 3.8f, 0.45f);
                CyberpunkAudioSynth.Instance?.PlayDash();
                CyberpunkAudioSynth.Instance?.PlayCloak(true);

                TriggerSharedCooldown(2.0f);
                _partner.TriggerSharedCooldown(2.0f);
            }
        }

        private void ApplyGlow(Color c, float intensity)
        {
            if (_coreMat == null) return;
            _coreMat.color = c;
            _coreMat.EnableKeyword("_EMISSION");
            _coreMat.SetColor("_EmissionColor", c * intensity);
        }
    }
}
