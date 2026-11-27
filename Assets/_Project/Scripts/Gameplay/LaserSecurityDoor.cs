using System;
using GoapSandbox.Audio;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Hackable & EMP-vulnerable Cyberpunk Laser Security Door.
    /// Blocks corridor movement & carves NavMesh while locked; opens permanently on [E] hack
    /// or temporarily (6.0s) when hit by an EMP blast [Q].
    /// </summary>
    public sealed class LaserSecurityDoor : MonoBehaviour
    {
        [SerializeField] private float hackRange = 2.6f;
        [SerializeField] private float hackDuration = 1.6f;

        public bool IsOpen { get; private set; }
        public bool IsEmpDisabled => _empTimer > 0f;
        public float EmpRemaining => Mathf.Max(0f, _empTimer);
        public bool IsPlayerInHackRange { get; private set; }
        public float HackProgressNormalized => Mathf.Clamp01(_hackProgress / hackDuration);

        public event Action OnOpened;

        private Transform _intruder;
        private BoxCollider _blockingCollider;
        private NavMeshObstacle _navObstacle;
        private GameObject _beamsRoot;
        private Material _beamMat;
        private Material _consoleMat;
        private float _empTimer;
        private float _hackProgress;

        private static readonly Color LockedBeamColor = new Color(1f, 0.14f, 0.28f, 0.9f);
        private static readonly Color EmpBeamColor = new Color(0.15f, 0.85f, 1f, 0.35f);
        private static readonly Color OpenConsoleColor = new Color(0.15f, 1f, 0.45f);
        private static readonly Color LockedConsoleColor = new Color(1f, 0.55f, 0.1f);

        public void Initialize(Transform intruder, float doorWidth, Material pylonMat)
        {
            _intruder = intruder;

            _blockingCollider = gameObject.AddComponent<BoxCollider>();
            _blockingCollider.center = new Vector3(0f, 1.1f, 0f);
            _blockingCollider.size = new Vector3(doorWidth, 2.2f, 0.45f);

            _navObstacle = gameObject.AddComponent<NavMeshObstacle>();
            _navObstacle.shape = NavMeshObstacleShape.Box;
            _navObstacle.center = new Vector3(0f, 1.1f, 0f);
            _navObstacle.size = new Vector3(doorWidth, 2.2f, 0.6f);
            _navObstacle.carving = true;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _consoleMat = new Material(litShader);
            SetEmission(_consoleMat, LockedConsoleColor, 1.8f);

            _beamMat = new Material(Shader.Find("Sprites/Default"));
            _beamMat.color = LockedBeamColor;

            // Left & Right Emitters
            float halfW = doorWidth * 0.5f;
            CreatePylon("Pylon_Left", new Vector3(-halfW, 1.1f, 0f), pylonMat);
            CreatePylon("Pylon_Right", new Vector3(halfW, 1.1f, 0f), pylonMat);

            // Side Console
            GameObject console = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            console.name = "DoorConsole";
            console.transform.SetParent(transform, false);
            console.transform.localPosition = new Vector3(-halfW - 0.55f, 0.65f, 0f);
            console.transform.localScale = new Vector3(0.42f, 0.65f, 0.42f);
            Destroy(console.GetComponent<Collider>());
            console.GetComponent<Renderer>().sharedMaterial = _consoleMat;

            // 3 Horizontal Laser Beams
            _beamsRoot = new GameObject("LaserBeams");
            _beamsRoot.transform.SetParent(transform, false);
            float[] heights = new float[] { 0.55f, 1.1f, 1.65f };
            for (int i = 0; i < heights.Length; i++)
            {
                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = "Beam_" + i;
                beam.transform.SetParent(_beamsRoot.transform, false);
                beam.transform.localPosition = new Vector3(0f, heights[i], 0f);
                beam.transform.localScale = new Vector3(doorWidth - 0.2f, 0.08f, 0.08f);
                Destroy(beam.GetComponent<Collider>());
                beam.GetComponent<Renderer>().sharedMaterial = _beamMat;
            }
        }

        private void OnDestroy()
        {
            if (_beamMat != null) Destroy(_beamMat);
            if (_consoleMat != null) Destroy(_consoleMat);
        }

        public void ApplyEmpStun(float duration)
        {
            if (IsOpen) return;
            _empTimer = Mathf.Max(_empTimer, duration);
            SetBarrierActive(false);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 1.1f, EmpBeamColor, 14);
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive || IsOpen) return;

            float dt = Time.deltaTime;

            if (_empTimer > 0f)
            {
                _empTimer -= dt;
                if (_empTimer <= 0f)
                {
                    SetBarrierActive(true);
                }
            }

            UpdateHacking(dt);
        }

        private void UpdateHacking(float dt)
        {
            IsPlayerInHackRange = false;
            if (_intruder == null) return;

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(_intruder.position.x, 0f, _intruder.position.z));

            if (dist > hackRange) return;

            IsPlayerInHackRange = true;
            if (Keyboard.current != null && Keyboard.current.eKey.isPressed)
            {
                _hackProgress += dt;
                CyberpunkAudioSynth.Instance?.PlayHackTick();

                if (_hackProgress >= hackDuration)
                {
                    IsOpen = true;
                    _empTimer = 0f;
                    SetBarrierActive(false);
                    SetEmission(_consoleMat, OpenConsoleColor, 2.3f);
                    CyberpunkAudioSynth.Instance?.PlayHackComplete();
                    CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, OpenConsoleColor, 4.5f, 0.45f);
                    OnOpened?.Invoke();
                }
            }
        }

        private void SetBarrierActive(bool active)
        {
            if (_blockingCollider != null) _blockingCollider.enabled = active;
            if (_navObstacle != null) _navObstacle.enabled = active;
            if (_beamsRoot != null) _beamsRoot.SetActive(active);
        }

        private void CreatePylon(string name, Vector3 localPos, Material mat)
        {
            GameObject pylon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pylon.name = name;
            pylon.transform.SetParent(transform, false);
            pylon.transform.localPosition = localPos;
            pylon.transform.localScale = new Vector3(0.45f, 2.2f, 0.55f);
            Destroy(pylon.GetComponent<Collider>());
            if (mat != null) pylon.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void SetEmission(Material mat, Color c, float intensity)
        {
            if (mat == null) return;
            mat.color = c;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * intensity);
        }
    }
}
