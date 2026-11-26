using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.DebugTools;
using GoapSandbox.Gameplay;
using UnityEngine;

namespace GoapSandbox.Core
{
    /// <summary>
    /// Procedurally builds a Cyberpunk Tactical Arena across 3 progressive sectors,
    /// including grid-textured floor, neon cover, hack terminals, extraction pad, and GOAP agents.
    /// </summary>
    public sealed class CyberpunkArenaBootstrapper : MonoBehaviour
    {
        private Shader _urpLit;
        private GameObject _levelRoot;
        private LevelManager _levelManager;
        private GoapDebugHUD _hud;
        private Texture2D _gridTexture;

        private void Awake()
        {
            _urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _gridTexture = CreateCyberpunkGridTexture();

            SetupCamera();

            _levelManager = gameObject.AddComponent<LevelManager>();
            _levelManager.OnLoadSectorRequested += BuildSector;

            _hud = gameObject.AddComponent<GoapDebugHUD>();
            BuildSector(1);
        }

        private void BuildSector(int sector)
        {
            if (_levelRoot != null)
            {
                Destroy(_levelRoot);
            }

            _levelRoot = new GameObject($"Sector_{sector:00}");

            BuildArenaFloorAndWalls();

            Transform ammoStation = CreateStation("AmmoCrate", new Vector3(-11f, 0.5f, 11f), new Color(1f, 0.65f, 0.1f));
            Transform shieldStation = CreateStation("ShieldCharger", new Vector3(11f, 0.5f, 11f), new Color(0.1f, 0.85f, 1f));
            Transform medStation = CreateStation("MedInjectorStation", new Vector3(0f, 0.5f, 12f), new Color(0.2f, 1f, 0.45f));
            Transform coverPoint = CreateNeonBlock("TacticalCover_Center", new Vector3(0f, 1.1f, 2f), new Vector3(4.2f, 2.2f, 1.2f), new Color(0.14f, 0.16f, 0.24f), new Color(0.05f, 0.8f, 1f));

            BuildSectorObstacles(sector);

            IntruderController intruder = CreateIntruder(new Vector3(0f, 1f, -12f));
            List<HackTerminal> terminals = BuildSectorTerminals(sector, intruder.transform);
            ExtractionZone extraction = CreateExtractionZone(new Vector3(0f, 0.08f, -12f), intruder.transform);

            List<Transform> waypoints = CreatePatrolWaypoints(sector);
            List<TacticalGoapAgent> agents = SpawnSectorAgents(sector, intruder.transform, ammoStation, shieldStation, medStation, coverPoint, waypoints);

            _levelManager.BeginSector(sector, terminals, extraction, intruder);
            _hud.Initialize(agents, intruder, _levelManager, terminals);
        }

        private void SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            cam.transform.position = new Vector3(0f, 23f, -18f);
            cam.transform.LookAt(new Vector3(0f, 0f, 0.5f));
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f);
        }

        private void BuildArenaFloorAndWalls()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ArenaFloor";
            floor.transform.SetParent(_levelRoot.transform, false);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);

            var floorMat = new Material(_urpLit);
            floorMat.mainTexture = _gridTexture;
            floorMat.mainTextureScale = new Vector2(15f, 15f);
            floorMat.color = Color.white;
            floor.GetComponent<Renderer>().material = floorMat;

            Color wallColor = new Color(0.09f, 0.11f, 0.17f);
            Color wallTrim = new Color(0.2f, 0.45f, 0.9f);
            CreateNeonBlock("Wall_North", new Vector3(0f, 1f, 14.5f), new Vector3(30f, 2f, 1f), wallColor, wallTrim);
            CreateNeonBlock("Wall_South", new Vector3(0f, 1f, -14.5f), new Vector3(30f, 2f, 1f), wallColor, wallTrim);
            CreateNeonBlock("Wall_East", new Vector3(14.5f, 1f, 0f), new Vector3(1f, 2f, 30f), wallColor, wallTrim);
            CreateNeonBlock("Wall_West", new Vector3(-14.5f, 1f, 0f), new Vector3(1f, 2f, 30f), wallColor, wallTrim);
        }

        private void BuildSectorObstacles(int sector)
        {
            Color blockColor = new Color(0.14f, 0.16f, 0.24f);
            Color cyanTrim = new Color(0.05f, 0.8f, 1f);
            Color magentaTrim = new Color(0.95f, 0.15f, 0.55f);

            CreateNeonBlock("Cover_Left", new Vector3(-6.5f, 1.1f, -2.5f), new Vector3(1.5f, 2.2f, 5f), blockColor, cyanTrim);
            CreateNeonBlock("Cover_Right", new Vector3(6.5f, 1.1f, -2.5f), new Vector3(1.5f, 2.2f, 5f), blockColor, cyanTrim);

            if (sector >= 2)
            {
                CreateNeonBlock("Cover_MidLeft", new Vector3(-4.5f, 1.1f, 5.5f), new Vector3(3.5f, 2.2f, 1.2f), blockColor, magentaTrim);
                CreateNeonBlock("Cover_MidRight", new Vector3(4.5f, 1.1f, 5.5f), new Vector3(3.5f, 2.2f, 1.2f), blockColor, magentaTrim);
            }

            if (sector >= 3)
            {
                CreateNeonBlock("Cover_ChokeSouth", new Vector3(0f, 1.1f, -6.5f), new Vector3(5f, 2.2f, 1.2f), blockColor, magentaTrim);
            }
        }

        private List<HackTerminal> BuildSectorTerminals(int sector, Transform intruder)
        {
            var coords = new List<Vector3>
            {
                new Vector3(-10f, 0.75f, 0f),
                new Vector3(10f, 0.75f, 0f)
            };

            if (sector >= 2)
            {
                coords.Add(new Vector3(0f, 0.75f, 7.5f));
            }

            var list = new List<HackTerminal>(coords.Count);
            for (int i = 0; i < coords.Count; i++)
            {
                GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                obj.name = $"HackTerminal_{i + 1}";
                obj.transform.SetParent(_levelRoot.transform, false);
                obj.transform.position = coords[i];
                obj.transform.localScale = new Vector3(1.1f, 0.75f, 1.1f);

                var terminal = obj.AddComponent<HackTerminal>();
                terminal.Initialize(intruder);
                list.Add(terminal);
            }
            return list;
        }

        private ExtractionZone CreateExtractionZone(Vector3 pos, Transform intruder)
        {
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "ExtractionZone";
            pad.transform.SetParent(_levelRoot.transform, false);
            pad.transform.position = pos;
            pad.transform.localScale = new Vector3(2.8f, 0.06f, 2.8f);
            Destroy(pad.GetComponent<Collider>());

            var zone = pad.AddComponent<ExtractionZone>();
            zone.Initialize(intruder);
            return zone;
        }

        private List<TacticalGoapAgent> SpawnSectorAgents(
            int sector,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            Transform cover,
            List<Transform> waypoints)
        {
            int count = sector == 1 ? 2 : (sector == 2 ? 3 : 4);
            Vector3[] spawns =
            {
                new Vector3(-8f, 1f, 8f),
                new Vector3(8f, 1f, 8f),
                new Vector3(0f, 1f, 9f),
                new Vector3(-9f, 1f, -4f)
            };

            var agents = new List<TacticalGoapAgent>(count);
            for (int i = 0; i < count; i++)
            {
                agents.Add(CreateAgent($"SEC-UNIT-0{i + 1}", spawns[i], target, ammo, shield, med, cover, waypoints));
            }
            return agents;
        }

        private Transform CreateStation(string name, Vector3 pos, Color neonColor)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = pos;
            obj.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
            obj.GetComponent<Renderer>().material = CreateMaterial(neonColor, emissionIntensity: 1.8f);

            var lightObj = new GameObject("NeonLight");
            lightObj.transform.SetParent(obj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var pointLight = lightObj.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = neonColor;
            pointLight.range = 7f;
            pointLight.intensity = 3.5f;

            return obj.transform;
        }

        private Transform CreateNeonBlock(string name, Vector3 pos, Vector3 scale, Color color, Color trimColor)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = pos;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().material = CreateMaterial(color);

            // Top neon trim strip for Cyberpunk readability
            GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "NeonTrim";
            trim.transform.SetParent(obj.transform, false);
            trim.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            trim.transform.localScale = new Vector3(1.01f, 0.06f, 1.01f);
            Destroy(trim.GetComponent<Collider>());
            trim.GetComponent<Renderer>().material = CreateMaterial(trimColor, emissionIntensity: 2.0f);

            return obj.transform;
        }

        private List<Transform> CreatePatrolWaypoints(int sector)
        {
            var coords = new List<Vector3>
            {
                new Vector3(-9.5f, 0f, 7f),
                new Vector3(9.5f, 0f, 7f),
                new Vector3(9.5f, 0f, -6f),
                new Vector3(-9.5f, 0f, -6f)
            };

            if (sector >= 2)
            {
                coords.Insert(2, new Vector3(0f, 0f, 0f));
            }

            var list = new List<Transform>(coords.Count);
            for (int i = 0; i < coords.Count; i++)
            {
                var wp = new GameObject($"Waypoint_{i + 1}").transform;
                wp.SetParent(_levelRoot.transform, false);
                wp.position = coords[i];
                list.Add(wp);
            }
            return list;
        }

        private IntruderController CreateIntruder(Vector3 spawnPos)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            obj.name = "CyberIntruder";
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = spawnPos;
            obj.GetComponent<Renderer>().material = CreateMaterial(new Color(0.95f, 0.15f, 0.55f), emissionIntensity: 2.0f);

            var controller = obj.AddComponent<IntruderController>();
            controller.AutoWander = false;
            return controller;
        }

        private TacticalGoapAgent CreateAgent(
            string id,
            Vector3 pos,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            Transform cover,
            List<Transform> waypoints)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            obj.name = id;
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = pos;
            obj.GetComponent<Renderer>().material = CreateMaterial(new Color(0.05f, 0.85f, 0.95f), emissionIntensity: 1.4f);

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(obj.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.35f, 0.4f);
            visor.transform.localScale = new Vector3(0.6f, 0.18f, 0.25f);
            Destroy(visor.GetComponent<Collider>());
            visor.GetComponent<Renderer>().material = CreateMaterial(new Color(1f, 0.9f, 0.2f), emissionIntensity: 2.5f);

            var agent = obj.AddComponent<TacticalGoapAgent>();
            obj.AddComponent<VisionConeVisualizer>();
            agent.Configure(id, target, ammo, shield, med, cover, waypoints);
            return agent;
        }

        private Material CreateMaterial(Color baseColor, float emissionIntensity = 0f)
        {
            var mat = new Material(_urpLit);
            mat.color = baseColor;
            if (emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseColor * emissionIntensity);
            }
            return mat;
        }

        private static Texture2D CreateCyberpunkGridTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            Color bg = new Color(0.05f, 0.06f, 0.10f);
            Color line = new Color(0.08f, 0.28f, 0.42f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 3 || y < 3;
                    tex.SetPixel(x, y, isBorder ? line : bg);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
