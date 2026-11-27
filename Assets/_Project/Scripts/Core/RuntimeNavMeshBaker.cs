using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GoapSandbox.Core
{
    /// <summary>
    /// Builds and registers a runtime NavMesh from procedural arena geometry using built-in UnityEngine.AI.NavMeshBuilder.
    /// </summary>
    public sealed class RuntimeNavMeshBaker : MonoBehaviour
    {
        private NavMeshData _navMeshData;
        private NavMeshDataInstance _navMeshInstance;

        public bool HasValidNavMesh => _navMeshData != null && _navMeshInstance.valid;

        public void Bake(Transform navGeometryRoot, IReadOnlyList<Transform> nonWalkableObstacles)
        {
            CleanupNavMesh();

            if (navGeometryRoot == null) return;

            var markups = new List<NavMeshBuildMarkup>();
            if (nonWalkableObstacles != null)
            {
                for (int i = 0; i < nonWalkableObstacles.Count; i++)
                {
                    Transform obs = nonWalkableObstacles[i];
                    if (obs == null) continue;
                    markups.Add(new NavMeshBuildMarkup
                    {
                        root = obs,
                        overrideArea = true,
                        area = 1, // Built-in Not Walkable area
                        applyToChildren = true
                    });
                }
            }

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                navGeometryRoot,
                ~0,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                false,
                markups,
                false,
                sources);

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.55f;
            settings.agentHeight = 2.0f;
            settings.agentClimb = 0.4f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.16f;

            Bounds localBounds = new Bounds(Vector3.zero, new Vector3(36f, 8f, 36f));
            _navMeshData = NavMeshBuilder.BuildNavMeshData(settings, sources, localBounds, Vector3.zero, Quaternion.identity);
            if (_navMeshData != null)
            {
                _navMeshInstance = NavMesh.AddNavMeshData(_navMeshData);
            }
        }

        private void OnDestroy()
        {
            CleanupNavMesh();
        }

        private void CleanupNavMesh()
        {
            if (_navMeshInstance.valid)
            {
                _navMeshInstance.Remove();
            }
            if (_navMeshData != null)
            {
                Destroy(_navMeshData);
                _navMeshData = null;
            }
        }
    }
}
