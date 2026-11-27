using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.VFX;
using UnityEngine;

namespace GoapSandbox.Gameplay
{
    /// <summary>
    /// Player-deployed Tactical EMP Decoy Mine [G]: lures up to 2 nearby units via an acoustic ping,
    /// then detonates in a 4.6m blast stunning agents, turrets, and cameras while dealing armor damage.
    /// </summary>
    public sealed class CyberMine : MonoBehaviour
    {
        private IReadOnlyList<TacticalGoapAgent> _agents;
        private IReadOnlyList<SecurityTurret> _turrets;
        private IReadOnlyList<SecurityCamera> _cameras;

        private float _age;
        private bool _lureSent;
        private bool _detonated;
        private Material _beaconMat;
        private Transform _beaconDome;

        private const float ArmTime = 0.8f;
        private const float TriggerRadius = 2.6f;
        private const float BlastRadius = 4.6f;
        private const float StunDuration = 4.5f;
        private const float BlastDamage = 35f;
        private const float MaxLifetime = 14f;

        public void Initialize(
            IReadOnlyList<TacticalGoapAgent> agents,
            IReadOnlyList<SecurityTurret> turrets,
            IReadOnlyList<SecurityCamera> cameras)
        {
            _agents = agents;
            _turrets = turrets;
            _cameras = cameras;
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "MineDisc";
            disc.transform.SetParent(transform, false);
            disc.transform.localScale = new Vector3(0.65f, 0.06f, 0.65f);
            Destroy(disc.GetComponent<Collider>());
            disc.GetComponent<Renderer>().sharedMaterial = new Material(litShader) { color = new Color(0.14f, 0.16f, 0.22f) };

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "MineBeacon";
            dome.transform.SetParent(transform, false);
            dome.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            dome.transform.localScale = new Vector3(0.28f, 0.18f, 0.28f);
            Destroy(dome.GetComponent<Collider>());
            _beaconDome = dome.transform;
            _beaconMat = new Material(litShader);
            Color c = new Color(1f, 0.65f, 0.12f);
            _beaconMat.color = c;
            _beaconMat.EnableKeyword("_EMISSION");
            _beaconMat.SetColor("_EmissionColor", c * 2.2f);
            dome.GetComponent<Renderer>().sharedMaterial = _beaconMat;
        }

        private void OnDestroy()
        {
            if (_beaconMat != null) Destroy(_beaconMat);
        }

        private void Update()
        {
            if (!LevelManager.IsMatchActive || _detonated) return;

            _age += Time.deltaTime;
            if (_beaconDome != null)
            {
                float s = 0.28f + Mathf.Sin(_age * 10f) * 0.04f;
                _beaconDome.localScale = new Vector3(s, 0.18f, s);
            }

            if (!_lureSent && _age >= 1.0f)
            {
                _lureSent = true;
                EmitDecoyLure();
            }

            if (_age >= ArmTime && _agents != null)
            {
                for (int i = 0; i < _agents.Count; i++)
                {
                    TacticalGoapAgent ag = _agents[i];
                    if (ag == null || ag.IsNeutralized) continue;
                    float dist = Vector3.Distance(Flatten(transform.position), Flatten(ag.transform.position));
                    if (dist <= TriggerRadius)
                    {
                        Detonate();
                        return;
                    }
                }
            }

            if (_age >= MaxLifetime)
            {
                Detonate();
            }
        }

        private void EmitDecoyLure()
        {
            CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, new Color(1f, 0.68f, 0.12f), 5.5f, 0.45f);
            if (_agents == null) return;

            int lured = 0;
            for (int i = 0; i < _agents.Count && lured < 2; i++)
            {
                TacticalGoapAgent ag = _agents[i];
                if (ag == null || ag.IsNeutralized) continue;
                if (Vector3.Distance(Flatten(transform.position), Flatten(ag.transform.position)) <= 11.5f)
                {
                    AgentSensors sensors = ag.GetComponent<AgentSensors>();
                    sensors?.ReceiveAcousticPing(transform.position);
                    lured++;
                }
            }
        }

        private void Detonate()
        {
            if (_detonated) return;
            _detonated = true;

            Color cyan = new Color(0.1f, 0.92f, 1f);
            Color amber = new Color(1f, 0.68f, 0.12f);

            CyberpunkAudioSynth.Instance?.PlayEmp();
            CyberpunkVFXManager.Instance?.TriggerCameraShake(0.28f);
            CyberpunkVFXManager.Instance?.TriggerChromaticPulse(0.4f);
            CyberpunkVFXManager.Instance?.SpawnShockwave(transform.position, cyan, BlastRadius, 0.55f);
            CyberpunkVFXManager.Instance?.SpawnSparks(transform.position + Vector3.up * 0.4f, amber, 18);

            if (_agents != null)
            {
                for (int i = 0; i < _agents.Count; i++)
                {
                    TacticalGoapAgent ag = _agents[i];
                    if (ag == null || ag.IsNeutralized) continue;
                    if (Vector3.Distance(Flatten(transform.position), Flatten(ag.transform.position)) <= BlastRadius)
                    {
                        ag.ApplyEmpStun(StunDuration);
                        ag.ApplyDamage(BlastDamage);
                    }
                }
            }

            if (_turrets != null)
            {
                for (int i = 0; i < _turrets.Count; i++)
                {
                    SecurityTurret t = _turrets[i];
                    if (t == null) continue;
                    if (Vector3.Distance(Flatten(transform.position), Flatten(t.transform.position)) <= BlastRadius)
                    {
                        t.ApplyEmpStun(StunDuration);
                    }
                }
            }

            if (_cameras != null)
            {
                for (int i = 0; i < _cameras.Count; i++)
                {
                    SecurityCamera cam = _cameras[i];
                    if (cam == null) continue;
                    if (Vector3.Distance(Flatten(transform.position), Flatten(cam.transform.position)) <= BlastRadius)
                    {
                        cam.ApplyEmpStun(StunDuration);
                    }
                }
            }

            Destroy(gameObject);
        }

        private static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
