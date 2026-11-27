using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.Core;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Sweeping Cyberpunk security camera with raycast-occluded cone, EMP stun vulnerability,
    /// [E] hack override, and global squad alert dispatch.
    /// </summary>
    public sealed class SecurityCamera : MonoBehaviour
    {
        public bool IsHacked { get; private set; }
        public bool IsEmpDisabled => _empTimer > 0f;
        public bool IsDisabled => IsHacked || IsEmpDisabled;
        public float EmpRemaining => Mathf.Max(0f, _empTimer);
        public bool IsPlayerInHackRange { get; private set; }
        public float HackProgressNormalized => Mathf.Clamp01(_hackProgress / 1.4f);
        public bool IsAlerting { get; private set; }

        public event Action<SecurityCamera> OnHacked;
        public event Action OnIntruderSpotted;

        private Transform _intruderTransform;
        private IntruderController _intruderController;
        private IReadOnlyList<TacticalGoapAgent> _agents;
        private float _baseYaw;
        private float _sweepAngle;
        private float _range;
        private float _sweepTime;
        private float _empTimer;
        private float _hackProgress;
        private float _sightExposure;
        private float _alertCooldown;

        private Transform _headPivot;
        private Material _lensMat;
        private Mesh _coneMesh;
        private MeshRenderer _coneRenderer;
        private Material _coneMat;
        private const int ConeSegments = 12;

        private static readonly Color ActiveLensColor = new Color(1f, 0.16f, 0.36f);
        private static readonly Color EmpLensColor = new Color(0.15f, 0.85f, 1f);
        private static readonly Color HackedLensColor = new Color(0.15f, 1f, 0.48f);

        public void Initialize(
            Transform intruder,
            IReadOnlyList<TacticalGoapAgent> agents,
            float baseYaw,
            float sweepAngle,
            float range)
        {
            _intruderTransform = intruder;
            _intruderController = intruder != null ? intruder.GetComponent<IntruderController>() : null;
            _agents = agents;
            _baseYaw = baseYaw;
            _sweepAngle = sweepAngle;
            _range = range;

            BuildVisuals();
        }

        private void BuildVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "CameraMount";
            pole.transform.SetParent(transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            pole.transform.localScale = new Vector3(0.24f, 1.3f, 0.24f);
            Destroy(pole.GetComponent<Collider>());
            Material mountMat = new Material(litShader) { color = new Color(0.12f, 0.15f, 0.22f) };
            pole.GetComponent<Renderer>().sharedMaterial = mountMat;

            _headPivot = new GameObject("CameraPivot").transform;
            _headPivot.SetParent(transform, false);
            _headPivot.localPosition = new Vector3(0f, 2.45f, 0f);
            _headPivot.localRotation = Quaternion.Euler(0f, _baseYaw, 0f);

            GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            housing.name = "Housing";
            housing.transform.SetParent(_headPivot, false);
            housing.transform.localPosition = new Vector3(0f, 0f, 0.18f);
            housing.transform.localScale = new Vector3(0.36f, 0.28f, 0.62f);
            Destroy(housing.GetComponent<Collider>());
            housing.GetComponent<Renderer>().sharedMaterial = mountMat;

            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lens.name = "Lens";
            lens.transform.SetParent(_headPivot, false);
            lens.transform.localPosition = new Vector3(0f, 0f, 0.50f);
            lens.transform.localScale = new Vector3(0.18f, 0.18f, 0.14f);
            Destroy(lens.GetComponent<Collider>());
            _lensMat = new Material(litShader);
            SetEmission(_lensMat, ActiveLensColor, 2.2f);
            lens.GetComponent<Renderer>().sharedMaterial = _lensMat;

            GameObject coneObj = new GameObject("CameraCone");
            coneObj.transform.SetParent(_headPivot, false);
            coneObj.transform.localPosition = new Vector3(0f, -2.38f, 0f);
            MeshFilter mf = coneObj.AddComponent<MeshFilter>();
            _coneRenderer = coneObj.AddComponent<MeshRenderer>();
            _coneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _coneRenderer.receiveShadows = false;
            _coneMat = new Material(Shader.Find("Sprites/Default"));
            _coneRenderer.sharedMaterial = _coneMat;
            _coneMesh = new Mesh { name = "SecurityCameraConeMesh" };
            _coneMesh.MarkDynamic();
            mf.sharedMesh = _coneMesh;
        }

        private void OnDestroy()
        {
            if (_lensMat != null) Destroy(_lensMat);
            if (_coneMat != null) Destroy(_coneMat);
            if (_coneMesh != null) Destroy(_coneMesh);
        }

        public void ApplyEmpStun(float duration)
        {
            if (IsHacked) return;
            _empTimer = Mathf.Max(_empTimer, duration);
            _sightExposure = 0f;
            IsAlerting = false;
            SetEmission(_lensMat, EmpLensColor, 1.4f);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 2.2f, EmpLensColor, 10);
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive && !LevelManager.IsMenuShowcase) return;

            float dt = Time.deltaTime;
            if (_alertCooldown > 0f) _alertCooldown -= dt;

            if (IsHacked)
            {
                if (_coneRenderer != null) _coneRenderer.enabled = false;
                IsPlayerInHackRange = false;
                IsAlerting = false;
                return;
            }

            if (_empTimer > 0f)
            {
                _empTimer -= dt;
                if (_coneRenderer != null) _coneRenderer.enabled = false;
                if (_empTimer <= 0f)
                {
                    SetEmission(_lensMat, ActiveLensColor, 2.2f);
                }
            }
            else
            {
                _sweepTime += dt;
                float yaw = _baseYaw + Mathf.Sin(_sweepTime * 1.15f) * (_sweepAngle * 0.5f);
                if (_headPivot != null)
                {
                    _headPivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
                if (_coneRenderer != null)
                {
                    _coneRenderer.enabled = true;
                    RebuildConeMesh();
                }

                if (LevelManager.IsMatchActive)
                {
                    EvaluateVision(dt);
                }
            }

            if (LevelManager.IsMatchActive)
            {
                UpdateHacking(dt);
            }
        }

        private void EvaluateVision(float dt)
        {
            if (_intruderTransform == null || !_intruderTransform.gameObject.activeInHierarchy ||
                (_intruderController != null && _intruderController.IsCloaked))
            {
                _sightExposure = 0f;
                IsAlerting = false;
                return;
            }

            Vector3 camFlat = new Vector3(transform.position.x, 1.0f, transform.position.z);
            Vector3 tgtFlat = new Vector3(_intruderTransform.position.x, 1.0f, _intruderTransform.position.z);
            Vector3 toTarget = tgtFlat - camFlat;
            float dist = toTarget.magnitude;

            bool rawSeen = false;
            if (dist <= _range && _headPivot != null)
            {
                Vector3 fwd = new Vector3(_headPivot.forward.x, 0f, _headPivot.forward.z).normalized;
                if (Vector3.Angle(fwd, toTarget.normalized) <= 28f)
                {
                    if (Physics.Raycast(camFlat, toTarget.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                    {
                        rawSeen = hit.transform == _intruderTransform || hit.transform.IsChildOf(_intruderTransform);
                    }
                    else
                    {
                        rawSeen = true;
                    }
                }
            }

            float grace = GameSettings.GetSightGraceSeconds();
            _sightExposure = rawSeen ? Mathf.Min(grace, _sightExposure + dt) : Mathf.Max(0f, _sightExposure - dt * 1.5f);
            IsAlerting = _sightExposure > 0.05f;

            if (_sightExposure >= grace && _alertCooldown <= 0f)
            {
                _alertCooldown = 3.5f;
                CyberpunkAudioSynth.Instance?.PlayAlert();
                CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, ActiveLensColor, 9f, 0.6f);

                if (_agents != null)
                {
                    for (int i = 0; i < _agents.Count; i++)
                    {
                        TacticalGoapAgent ag = _agents[i];
                        if (ag == null || ag.IsNeutralized) continue;
                        AgentSensors sensors = ag.GetComponent<AgentSensors>();
                        sensors?.ReceiveSquadAlert(_intruderTransform.position);
                    }
                }

                OnIntruderSpotted?.Invoke();
            }
        }

        private void UpdateHacking(float dt)
        {
            IsPlayerInHackRange = false;
            if (_intruderTransform == null) return;

            float dist = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(_intruderTransform.position.x, 0f, _intruderTransform.position.z));

            if (dist > 2.6f) return;
            IsPlayerInHackRange = true;

            if (Keyboard.current != null && Keyboard.current.eKey.isPressed)
            {
                _hackProgress += dt;
                CyberpunkAudioSynth.Instance?.PlayHackTick();

                if (_hackProgress >= 1.4f)
                {
                    IsHacked = true;
                    _empTimer = 0f;
                    IsAlerting = false;
                    SetEmission(_lensMat, HackedLensColor, 2.2f);
                    CyberpunkAudioSynth.Instance?.PlayHackComplete();
                    CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, HackedLensColor, 4.2f, 0.45f);
                    OnHacked?.Invoke(this);
                }
            }
        }

        private void RebuildConeMesh()
        {
            if (_coneMesh == null || _headPivot == null) return;

            const float halfFov = 28f;
            int vertCount = ConeSegments + 2;
            Vector3[] verts = new Vector3[vertCount];
            Color[] cols = new Color[vertCount];
            int[] tris = new int[ConeSegments * 3];

            Color c = IsAlerting ? new Color(1f, 0.14f, 0.30f, 0.32f) : new Color(1f, 0.52f, 0.12f, 0.16f);
            verts[0] = Vector3.zero;
            cols[0] = c;

            Vector3 worldOrigin = new Vector3(transform.position.x, 0.9f, transform.position.z);
            for (int i = 0; i <= ConeSegments; i++)
            {
                float t = (float)i / ConeSegments;
                float angle = Mathf.Lerp(-halfFov, halfFov, t);
                Vector3 localDir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 worldDir = _headPivot.TransformDirection(localDir);
                worldDir.y = 0f;
                worldDir.Normalize();

                float d = _range;
                if (Physics.Raycast(worldOrigin, worldDir, out RaycastHit hit, _range, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != _intruderTransform && !hit.transform.IsChildOf(_intruderTransform))
                    {
                        d = hit.distance;
                    }
                }

                verts[i + 1] = localDir * d;
                cols[i + 1] = new Color(c.r, c.g, c.b, c.a * 0.3f);

                if (i < ConeSegments)
                {
                    int ti = i * 3;
                    tris[ti] = 0;
                    tris[ti + 1] = i + 1;
                    tris[ti + 2] = i + 2;
                }
            }

            _coneMesh.Clear();
            _coneMesh.vertices = verts;
            _coneMesh.colors = cols;
            _coneMesh.triangles = tris;
            _coneMesh.RecalculateBounds();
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
