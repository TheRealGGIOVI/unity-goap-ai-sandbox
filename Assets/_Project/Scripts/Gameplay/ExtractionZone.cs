using System;
using UnityEngine;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Extraction pad that unlocks once all HackTerminals in the sector are completed.
    /// </summary>
    public sealed class ExtractionZone : MonoBehaviour
    {
        [SerializeField] private float triggerRadius = 2.0f;

        public bool IsUnlocked { get; private set; }
        public event Action OnExtracted;

        private Transform _intruder;
        private Material _mat;
        private bool _triggered;

        private static readonly Color LockedColor = new Color(0.45f, 0.12f, 0.18f);
        private static readonly Color UnlockedColor = new Color(0.1f, 1f, 0.55f);

        public void Initialize(Transform intruder)
        {
            _intruder = intruder;
            Renderer r = GetComponent<Renderer>();
            if (r != null)
            {
                _mat = r.material;
                SetUnlocked(false);
            }
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }

        public void SetUnlocked(bool unlocked)
        {
            IsUnlocked = unlocked;
            if (_mat == null) return;

            Color c = unlocked ? UnlockedColor : LockedColor;
            _mat.color = c;
            _mat.EnableKeyword("_EMISSION");
            _mat.SetColor("_EmissionColor", c * (unlocked ? 2.5f : 0.6f));
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive || !IsUnlocked || _triggered || _intruder == null) return;

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(_intruder.position.x, 0f, _intruder.position.z));

            if (dist <= triggerRadius)
            {
                _triggered = true;
                OnExtracted?.Invoke();
            }
        }
    }
}
