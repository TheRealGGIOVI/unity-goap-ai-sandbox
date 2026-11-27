using System.Collections.Generic;
using UnityEngine;

namespace GoapSandbox.Visuals
{
    /// <summary>
    /// Lightweight procedural locomotion bob & forward-tilt animation for stylized multi-part rigs.
    /// </summary>
    public sealed class CyberBobMotion : MonoBehaviour
    {
        [SerializeField] private float bobAmplitude = 0.055f;
        [SerializeField] private float bobFrequency = 9.5f;
        [SerializeField] private float hoverBaseOffset = 0f;
        [SerializeField] private bool alwaysHover = false;

        private Vector3 _baseLocalPos;
        private Vector3 _lastParentPos;
        private float _phase;

        public void Configure(float amplitude, float frequency, float baseOffset, bool hoverAlways)
        {
            bobAmplitude = amplitude;
            bobFrequency = frequency;
            hoverBaseOffset = baseOffset;
            alwaysHover = hoverAlways;
        }

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            if (transform.parent != null) _lastParentPos = transform.parent.position;
        }

        private void LateUpdate()
        {
            if (transform.parent == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            Vector3 curPos = transform.parent.position;
            Vector3 delta = curPos - _lastParentPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            _lastParentPos = curPos;

            bool moving = speed > 0.35f;
            if (moving || alwaysHover)
            {
                _phase += dt * (moving ? bobFrequency : bobFrequency * 0.45f);
            }

            float yOffset = hoverBaseOffset + ((moving || alwaysHover) ? Mathf.Sin(_phase) * bobAmplitude : 0f);
            transform.localPosition = Vector3.Lerp(transform.localPosition, _baseLocalPos + new Vector3(0f, yOffset, 0f), dt * 14f);

            float tiltDeg = Mathf.Clamp(speed * 1.4f, 0f, 10f);
            Quaternion targetRot = Quaternion.Euler(tiltDeg, 0f, 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, dt * 10f);
        }
    }

    /// <summary>
    /// Procedural multi-part stylized Cyberpunk character rig builder.
    /// Keeps physics/NavMesh on the parent root while rendering crisp, low-poly sci-fi silhouettes.
    /// </summary>
    public static class CyberCharacterBuilder
    {
        public static GameObject BuildIntruderVisual(
            Transform parent,
            Material bodyMat,
            Material accentMat,
            Material visorMat,
            out Renderer[] cloakRenderers)
        {
            DisableParentPrimitiveRenderer(parent);

            GameObject rig = CreateRigRoot("IntruderRig", parent, new Vector3(0f, -0.95f, 0f));
            var motion = rig.AddComponent<CyberBobMotion>();
            motion.Configure(0.06f, 11f, 0f, false);

            var list = new List<Renderer>(8);
            list.Add(AddPart(PrimitiveType.Cube, "Torso", rig.transform, new Vector3(0f, 0.92f, 0f), new Vector3(0.56f, 0.72f, 0.36f), bodyMat));
            list.Add(AddPart(PrimitiveType.Cube, "Collar", rig.transform, new Vector3(0f, 1.32f, -0.04f), new Vector3(0.62f, 0.16f, 0.44f), accentMat));
            list.Add(AddPart(PrimitiveType.Sphere, "Head", rig.transform, new Vector3(0f, 1.56f, 0.02f), new Vector3(0.38f, 0.42f, 0.40f), bodyMat));
            list.Add(AddPart(PrimitiveType.Cube, "Visor", rig.transform, new Vector3(0f, 1.58f, 0.20f), new Vector3(0.34f, 0.10f, 0.12f), visorMat));
            list.Add(AddPart(PrimitiveType.Cube, "CyberDeck", rig.transform, new Vector3(-0.36f, 0.92f, 0.14f), new Vector3(0.14f, 0.16f, 0.34f), visorMat));
            list.Add(AddPart(PrimitiveType.Cube, "LegLeft", rig.transform, new Vector3(-0.15f, 0.32f, 0f), new Vector3(0.18f, 0.60f, 0.22f), bodyMat));
            list.Add(AddPart(PrimitiveType.Cube, "LegRight", rig.transform, new Vector3(0.15f, 0.32f, 0f), new Vector3(0.18f, 0.60f, 0.22f), bodyMat));

            // Ground locator ring (stays uncloaked slightly for player readability)
            AddPart(PrimitiveType.Cylinder, "BaseRing", parent, new Vector3(0f, -0.94f, 0f), new Vector3(1.15f, 0.02f, 1.15f), accentMat);

            cloakRenderers = list.ToArray();
            return rig;
        }

        public static GameObject BuildGuardVisual(
            Transform parent,
            Material chassisMat,
            Material armorMat,
            Material visorMat,
            out Transform muzzlePoint)
        {
            DisableParentPrimitiveRenderer(parent);

            GameObject rig = CreateRigRoot("GuardRig", parent, new Vector3(0f, -0.95f, 0f));
            var motion = rig.AddComponent<CyberBobMotion>();
            motion.Configure(0.05f, 9.5f, 0f, false);

            AddPart(PrimitiveType.Cube, "Torso", rig.transform, new Vector3(0f, 0.92f, 0f), new Vector3(0.60f, 0.72f, 0.38f), chassisMat);
            AddPart(PrimitiveType.Cube, "ChestPlate", rig.transform, new Vector3(0f, 1.00f, 0.08f), new Vector3(0.54f, 0.42f, 0.32f), armorMat);
            AddPart(PrimitiveType.Cube, "ShoulderL", rig.transform, new Vector3(-0.40f, 1.18f, 0f), new Vector3(0.22f, 0.22f, 0.34f), armorMat);
            AddPart(PrimitiveType.Cube, "ShoulderR", rig.transform, new Vector3(0.40f, 1.18f, 0f), new Vector3(0.22f, 0.22f, 0.34f), armorMat);
            AddPart(PrimitiveType.Cube, "Helmet", rig.transform, new Vector3(0f, 1.54f, 0f), new Vector3(0.38f, 0.36f, 0.38f), chassisMat);
            AddPart(PrimitiveType.Cube, "Visor", rig.transform, new Vector3(0f, 1.56f, 0.19f), new Vector3(0.36f, 0.10f, 0.10f), visorMat);
            AddPart(PrimitiveType.Cube, "LegL", rig.transform, new Vector3(-0.16f, 0.32f, 0f), new Vector3(0.20f, 0.60f, 0.24f), chassisMat);
            AddPart(PrimitiveType.Cube, "LegR", rig.transform, new Vector3(0.16f, 0.32f, 0f), new Vector3(0.20f, 0.60f, 0.24f), chassisMat);
            AddPart(PrimitiveType.Cube, "PulseRifle", rig.transform, new Vector3(0.38f, 0.95f, 0.36f), new Vector3(0.14f, 0.16f, 0.68f), armorMat);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(rig.transform, false);
            muzzle.transform.localPosition = new Vector3(0.38f, 0.95f, 0.72f);
            muzzlePoint = muzzle.transform;
            return rig;
        }

        public static GameObject BuildDroneVisual(
            Transform parent,
            Material coreMat,
            Material ringMat,
            Material visorMat)
        {
            DisableParentPrimitiveRenderer(parent);

            GameObject rig = CreateRigRoot("DroneRig", parent, Vector3.zero);
            var motion = rig.AddComponent<CyberBobMotion>();
            motion.Configure(0.12f, 4.2f, 0f, true);

            AddPart(PrimitiveType.Sphere, "CoreHull", rig.transform, Vector3.zero, new Vector3(0.88f, 0.44f, 0.98f), coreMat);
            AddPart(PrimitiveType.Cube, "SensorEye", rig.transform, new Vector3(0f, -0.02f, 0.45f), new Vector3(0.42f, 0.14f, 0.16f), visorMat);

            // Keep "DroneRing" child directly under parent so TacticalGoapAgent rotates it cleanly
            GameObject ringHost = new GameObject("DroneRing");
            ringHost.transform.SetParent(parent, false);
            AddPart(PrimitiveType.Cube, "RotorBarA", ringHost.transform, Vector3.zero, new Vector3(1.50f, 0.06f, 0.14f), ringMat);
            AddPart(PrimitiveType.Cube, "RotorBarB", ringHost.transform, Vector3.zero, new Vector3(0.14f, 0.06f, 1.50f), ringMat);

            return rig;
        }

        public static GameObject BuildHeavyVisual(
            Transform parent,
            Material armorMat,
            Material darkMat,
            Material visorMat,
            out Transform muzzlePoint)
        {
            DisableParentPrimitiveRenderer(parent);

            GameObject rig = CreateRigRoot("HeavyRig", parent, new Vector3(0f, -0.95f, 0f));
            var motion = rig.AddComponent<CyberBobMotion>();
            motion.Configure(0.04f, 7.0f, 0f, false);

            AddPart(PrimitiveType.Cube, "JuggernautTorso", rig.transform, new Vector3(0f, 1.02f, 0f), new Vector3(0.88f, 0.86f, 0.56f), armorMat);
            AddPart(PrimitiveType.Cube, "CorePlate", rig.transform, new Vector3(0f, 1.06f, 0.24f), new Vector3(0.58f, 0.52f, 0.18f), darkMat);
            AddPart(PrimitiveType.Cube, "PauldronL", rig.transform, new Vector3(-0.58f, 1.32f, 0f), new Vector3(0.34f, 0.34f, 0.48f), darkMat);
            AddPart(PrimitiveType.Cube, "PauldronR", rig.transform, new Vector3(0.58f, 1.32f, 0f), new Vector3(0.34f, 0.34f, 0.48f), darkMat);
            AddPart(PrimitiveType.Cube, "Helmet", rig.transform, new Vector3(0f, 1.66f, 0f), new Vector3(0.46f, 0.38f, 0.44f), armorMat);
            AddPart(PrimitiveType.Cube, "Visor", rig.transform, new Vector3(0f, 1.66f, 0.23f), new Vector3(0.42f, 0.11f, 0.10f), visorMat);
            AddPart(PrimitiveType.Cube, "LegL", rig.transform, new Vector3(-0.24f, 0.34f, 0f), new Vector3(0.28f, 0.64f, 0.32f), darkMat);
            AddPart(PrimitiveType.Cube, "LegR", rig.transform, new Vector3(0.24f, 0.34f, 0f), new Vector3(0.28f, 0.64f, 0.32f), darkMat);
            AddPart(PrimitiveType.Cube, "HeavyCannon", rig.transform, new Vector3(0.54f, 1.02f, 0.42f), new Vector3(0.24f, 0.24f, 0.88f), darkMat);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(rig.transform, false);
            muzzle.transform.localPosition = new Vector3(0.54f, 1.02f, 0.88f);
            muzzlePoint = muzzle.transform;
            return rig;
        }

        public static GameObject BuildBossVisual(
            Transform parent,
            Material chassisMat,
            Material accentMat,
            Material coreMat,
            out Transform muzzlePoint)
        {
            DisableParentPrimitiveRenderer(parent);

            GameObject rig = CreateRigRoot("BossRig", parent, new Vector3(0f, -0.95f, 0f));
            var motion = rig.AddComponent<CyberBobMotion>();
            motion.Configure(0.045f, 6.2f, 0f, false);

            AddPart(PrimitiveType.Cube, "BossTorso", rig.transform, new Vector3(0f, 1.18f, 0f), new Vector3(1.18f, 1.05f, 0.72f), chassisMat);
            AddPart(PrimitiveType.Cube, "ReactorCore", rig.transform, new Vector3(0f, 1.22f, 0.34f), new Vector3(0.48f, 0.48f, 0.16f), coreMat);
            AddPart(PrimitiveType.Cube, "PodL", rig.transform, new Vector3(-0.78f, 1.56f, 0f), new Vector3(0.42f, 0.42f, 0.62f), accentMat);
            AddPart(PrimitiveType.Cube, "PodR", rig.transform, new Vector3(0.78f, 1.56f, 0f), new Vector3(0.42f, 0.42f, 0.62f), accentMat);
            AddPart(PrimitiveType.Cube, "HornHelm", rig.transform, new Vector3(0f, 1.92f, 0f), new Vector3(0.56f, 0.44f, 0.52f), chassisMat);
            AddPart(PrimitiveType.Cube, "CrownCrest", rig.transform, new Vector3(0f, 2.20f, -0.02f), new Vector3(0.66f, 0.16f, 0.22f), coreMat);
            AddPart(PrimitiveType.Cube, "Visor", rig.transform, new Vector3(0f, 1.90f, 0.27f), new Vector3(0.50f, 0.14f, 0.10f), coreMat);
            AddPart(PrimitiveType.Cube, "LegL", rig.transform, new Vector3(-0.34f, 0.42f, 0f), new Vector3(0.34f, 0.78f, 0.38f), chassisMat);
            AddPart(PrimitiveType.Cube, "LegR", rig.transform, new Vector3(0.34f, 0.42f, 0f), new Vector3(0.34f, 0.78f, 0.38f), chassisMat);
            AddPart(PrimitiveType.Cube, "TwinCannonL", rig.transform, new Vector3(-0.72f, 1.12f, 0.52f), new Vector3(0.24f, 0.24f, 0.96f), accentMat);
            AddPart(PrimitiveType.Cube, "TwinCannonR", rig.transform, new Vector3(0.72f, 1.12f, 0.52f), new Vector3(0.24f, 0.24f, 0.96f), accentMat);

            // Rotating halo crown kept on parent ("DroneRing") so TacticalGoapAgent spins it automatically
            GameObject ringHost = new GameObject("DroneRing");
            ringHost.transform.SetParent(parent, false);
            ringHost.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            AddPart(PrimitiveType.Cube, "HaloA", ringHost.transform, Vector3.zero, new Vector3(1.95f, 0.06f, 0.12f), coreMat);
            AddPart(PrimitiveType.Cube, "HaloB", ringHost.transform, Vector3.zero, new Vector3(0.12f, 0.06f, 1.95f), coreMat);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(rig.transform, false);
            muzzle.transform.localPosition = new Vector3(0.72f, 1.12f, 1.02f);
            muzzlePoint = muzzle.transform;
            return rig;
        }

        private static GameObject CreateRigRoot(string name, Transform parent, Vector3 localPos)
        {
            GameObject rig = new GameObject(name);
            rig.transform.SetParent(parent, false);
            rig.transform.localPosition = localPos;
            return rig;
        }

        private static void DisableParentPrimitiveRenderer(Transform parent)
        {
            Renderer r = parent.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }

        private static Renderer AddPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            Collider col = part.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            Renderer r = part.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return r;
        }
    }
}
