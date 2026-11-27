using GoapSandbox.Agents;
using UnityEngine;

namespace GoapSandbox.DebugTools
{
    /// <summary>
    /// Renders a real-time raycast-clipped 3D vision cone on the ground for a TacticalGoapAgent
    /// using pre-allocated mesh buffers (zero per-frame heap allocations).
    /// </summary>
    [RequireComponent(typeof(AgentSensors))]
    public sealed class VisionConeVisualizer : MonoBehaviour
    {
        [SerializeField] private int rayCount = 36;
        [SerializeField] private float heightOffset = 0.08f;

        private AgentSensors _sensors;
        private TacticalGoapAgent _agent;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private Material _material;

        private Vector3[] _vertices;
        private Vector3[] _normals;
        private int[] _triangles;

        private static readonly Color PatrolColor = new Color(0.05f, 0.85f, 1f, 0.22f);
        private static readonly Color DronePatrolColor = new Color(1f, 0.72f, 0.15f, 0.22f);
        private static readonly Color AlertColor = new Color(1f, 0.78f, 0.1f, 0.32f);
        private static readonly Color CombatColor = new Color(1f, 0.15f, 0.32f, 0.38f);

        private void Awake()
        {
            _sensors = GetComponent<AgentSensors>();
            _agent = GetComponent<TacticalGoapAgent>();

            var coneObj = new GameObject("VisionConeMesh");
            coneObj.transform.SetParent(transform, false);
            coneObj.transform.localPosition = new Vector3(0f, heightOffset, 0f);

            _meshFilter = coneObj.AddComponent<MeshFilter>();
            _meshRenderer = coneObj.AddComponent<MeshRenderer>();

            int vertexCount = rayCount + 2;
            _vertices = new Vector3[vertexCount];
            _normals = new Vector3[vertexCount];
            _triangles = new int[rayCount * 3];

            for (int i = 0; i < vertexCount; i++)
            {
                _normals[i] = Vector3.up;
            }
            for (int i = 0; i < rayCount; i++)
            {
                int triIdx = i * 3;
                _triangles[triIdx] = 0;
                _triangles[triIdx + 1] = i + 1;
                _triangles[triIdx + 2] = i + 2;
            }

            _mesh = new Mesh { name = "VisionCone" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.normals = _normals;
            _mesh.triangles = _triangles;
            _meshFilter.mesh = _mesh;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _material = new Material(shader);
            ConfigureTransparentMaterial(_material);
            _material.color = PatrolColor;
            _meshRenderer.material = _material;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            if (_sensors == null) return;

            if (_agent != null && (_agent.IsNeutralized || _agent.IsEmpStunned))
            {
                if (_meshRenderer.enabled) _meshRenderer.enabled = false;
                return;
            }

            if (!_meshRenderer.enabled) _meshRenderer.enabled = true;

            float coneLocalY = -transform.position.y + heightOffset;
            _meshFilter.transform.localPosition = new Vector3(0f, coneLocalY, 0f);

            UpdateConeColor();
            RebuildConeMesh();
        }

        private void UpdateConeColor()
        {
            if (_sensors.CanSeeTarget || _sensors.HasTargetMemory)
            {
                _material.color = CombatColor;
            }
            else if (_sensors.SightExposureNormalized > 0.05f || _sensors.HasPendingPing)
            {
                _material.color = AlertColor;
            }
            else
            {
                bool isDrone = _agent != null && _agent.Archetype == AgentArchetype.DroneScout;
                _material.color = isDrone ? DronePatrolColor : PatrolColor;
            }
        }

        private void RebuildConeMesh()
        {
            float viewAngle = _sensors.ViewAngle;
            float viewDist = _sensors.ViewDistance;
            LayerMask mask = _sensors.OcclusionMask;

            _vertices[0] = Vector3.zero;
            float startAngle = -viewAngle * 0.5f;
            float angleStep = viewAngle / rayCount;
            Vector3 rayOrigin = new Vector3(transform.position.x, 1.0f, transform.position.z);

            for (int i = 0; i <= rayCount; i++)
            {
                float localAngle = startAngle + angleStep * i;
                Quaternion rot = Quaternion.Euler(0f, localAngle, 0f);
                Vector3 worldDir = rot * transform.forward;
                float hitDist = viewDist;

                if (Physics.Raycast(rayOrigin, worldDir, out RaycastHit hit, viewDist, mask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.GetComponent<IntruderController>() == null &&
                        hit.transform.GetComponent<TacticalGoapAgent>() == null)
                    {
                        hitDist = hit.distance;
                    }
                }

                _vertices[i + 1] = (rot * Vector3.forward) * hitDist;
            }

            _mesh.vertices = _vertices;
            _mesh.RecalculateBounds();
        }

        private static void ConfigureTransparentMaterial(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }
    }
}
