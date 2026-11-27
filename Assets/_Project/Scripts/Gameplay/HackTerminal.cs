using System;
using GoapSandbox.Audio;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Cyberpunk Data Terminal that the intruder hacks by standing nearby (faster when holding E).
    /// </summary>
    public sealed class HackTerminal : MonoBehaviour
    {
        [SerializeField] private float hackRadius = 2.4f;
        [SerializeField] private float hackDuration = 2.4f;

        public bool IsHacked { get; private set; }
        public bool IsPlayerInRange { get; private set; }
        public float ProgressNormalized => Mathf.Clamp01(_progress / hackDuration);

        public event Action<HackTerminal> OnHacked;

        private Transform _intruder;
        private Renderer _renderer;
        private Material _mat;
        private float _progress;

        private static readonly Color LockedColor = new Color(1f, 0.55f, 0.05f);
        private static readonly Color HackedColor = new Color(0.15f, 1f, 0.45f);

        public void Initialize(Transform intruder)
        {
            _intruder = intruder;
            _renderer = GetComponent<Renderer>();
            if (_renderer != null)
            {
                _mat = _renderer.material;
                ApplyColor(LockedColor, 1.8f);
            }
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        private void Update()
        {
            IsPlayerInRange = false;
            if (!LevelManager.IsMatchActive || IsHacked || _intruder == null) return;

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(_intruder.position.x, 0f, _intruder.position.z));

            if (dist <= hackRadius)
            {
                IsPlayerInRange = true;
                float speedMultiplier = (Keyboard.current != null && Keyboard.current.eKey.isPressed) ? 1.6f : 1.0f;
                _progress += Time.deltaTime * speedMultiplier;
                CyberpunkAudioSynth.Instance?.PlayHackTick();

                if (_progress >= hackDuration)
                {
                    CompleteHackInternal();
                }
            }
        }

        public void CompleteInstantHack()
        {
            if (IsHacked) return;
            _progress = hackDuration;
            CompleteHackInternal();
        }

        private void CompleteHackInternal()
        {
            IsHacked = true;
            IsPlayerInRange = false;
            ApplyColor(HackedColor, 2.4f);
            CyberpunkAudioSynth.Instance?.PlayHackComplete();
            CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, HackedColor, 5.2f, 0.45f);
            OnHacked?.Invoke(this);
        }

        private void ApplyColor(Color color, float emission)
        {
            if (_mat == null) return;
            _mat.color = color;
            _mat.EnableKeyword("_EMISSION");
            _mat.SetColor("_EmissionColor", color * emission);
        }
    }
}
