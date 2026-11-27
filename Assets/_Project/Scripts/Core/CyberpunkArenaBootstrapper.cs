using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.DebugTools;
using GoapSandbox.Gameplay;
using GoapSandbox.UI;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.AI;

namespace GoapSandbox.Core
{
    /// <summary>
    /// Procedurally builds a 3-sector Cyberpunk Tactical Arena with runtime-baked NavMesh,
    /// URP Post-Processing, procedural SFX, hackable turrets, and distinct GOAP archetypes.
    /// </summary>
    public sealed class CyberpunkArenaBootstrapper : MonoBehaviour
    {
        [SerializeField] private int agentCount = 2;

        private Shader _urpLit;
        private GameObject _levelRoot;
        private RuntimeNavMeshBaker _navBaker;
        private LevelManager _levelManager;
        private CyberpunkHUDController _hud;
        private CyberpunkMenuController _menu;
        private CyberpunkVFXManager _vfx;
        private Texture2D _gridTexture;
        private Transform _intruderTransform;
        private Camera _mainCam;
        private Vector3 _baseCameraPos = new Vector3(0f, 23f, -18f);
        private Quaternion _baseCameraRot;
        private Vector3 _cameraCurrentOffset;
        private float _orbitAngleDeg = 22f;

        private readonly List<Material> _cachedMaterials = new List<Material>();
        private Material _floorMat;
        private Material _wallMat;
        private Material _wallTrimMat;
        private Material _coverMat;
        private Material _cyanTrimMat;
        private Material _magentaTrimMat;
        private Material _pedestalMat;
        private Material _droneRingMat;
        private Material _heavyVisorMat;
        private Material _guardVisorMat;

        private void Awake()
        {
            Application.targetFrameRate = -1;
            _urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _gridTexture = CreateCyberpunkGridTexture();
            InitSharedMaterials();

            SetupCamera();

            gameObject.AddComponent<CyberpunkAudioSynth>();
            _vfx = gameObject.AddComponent<CyberpunkVFXManager>();
            _vfx.SetupPostProcessing(_mainCam);
            _vfx.ApplySettings(GameSettings.BloomPreset, GameSettings.CameraShakeEnabled);

            _navBaker = gameObject.AddComponent<RuntimeNavMeshBaker>();

            _levelManager = gameObject.AddComponent<LevelManager>();
            _levelManager.OnLoadSectorRequested += StartPlayableSector;
            _levelManager.OnReturnToMenuRequested += EnterMainMenuShowcase;

            _hud = gameObject.AddComponent<CyberpunkHUDController>();
            _menu = gameObject.AddComponent<CyberpunkMenuController>();
            _menu.Initialize(_levelManager, _vfx);

            EnterMainMenuShowcase();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _cachedMaterials.Count; i++)
            {
                if (_cachedMaterials[i] != null) Destroy(_cachedMaterials[i]);
            }
            _cachedMaterials.Clear();

            if (_gridTexture != null) Destroy(_gridTexture);
        }

        private void LateUpdate()
        {
            if (_mainCam == null) return;

            if (LevelManager.IsMenuShowcase)
            {
                _orbitAngleDeg += Time.unscaledDeltaTime * 7.5f;
                float rad = _orbitAngleDeg * Mathf.Deg2Rad;
                Vector3 orbitPos = new Vector3(Mathf.Sin(rad) * 22f, 17f, Mathf.Cos(rad) * 22f);
                _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, orbitPos, Time.unscaledDeltaTime * 3.5f);
                _mainCam.transform.LookAt(new Vector3(0f, 0.5f, 0f));
                return;
            }

            Vector3 desiredOffset = Vector3.zero;
            if (_intruderTransform != null)
            {
                desiredOffset = new Vector3(
                    Mathf.Clamp(_intruderTransform.position.x * 0.16f, -2.2f, 2.2f),
                    0f,
                    Mathf.Clamp(_intruderTransform.position.z * 0.16f, -2.2f, 2.2f));
            }

            _cameraCurrentOffset = Vector3.Lerp(_cameraCurrentOffset, desiredOffset, Time.deltaTime * 5f);
            Vector3 shake = _vfx != null ? _vfx.SampleCameraShakeOffset(Time.deltaTime) : Vector3.zero;
            _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, _baseCameraPos + _cameraCurrentOffset + shake, Time.unscaledDeltaTime * 8f);
            _mainCam.transform.rotation = Quaternion.Slerp(_mainCam.transform.rotation, _baseCameraRot, Time.unscaledDeltaTime * 8f);
        }

        private void InitSharedMaterials()
        {
            _floorMat = new Material(_urpLit);
            _floorMat.mainTexture = _gridTexture;
            _floorMat.mainTextureScale = new Vector2(15f, 15f);
            _floorMat.color = Color.white;
            _cachedMaterials.Add(_floorMat);

            _wallMat = CreateMaterial(new Color(0.09f, 0.11f, 0.17f));
            _wallTrimMat = CreateMaterial(new Color(0.2f, 0.45f, 0.9f), 2.0f);
            _coverMat = CreateMaterial(new Color(0.14f, 0.16f, 0.24f));
            _cyanTrimMat = CreateMaterial(new Color(0.05f, 0.8f, 1f), 2.0f);
            _magentaTrimMat = CreateMaterial(new Color(0.95f, 0.15f, 0.55f), 2.0f);
            _pedestalMat = CreateMaterial(new Color(0.14f, 0.16f, 0.22f));
            _droneRingMat = CreateMaterial(new Color(0.15f, 0.9f, 1f), 2.0f);
            _heavyVisorMat = CreateMaterial(new Color(1f, 0.2f, 0.32f), 2.8f);
            _guardVisorMat = CreateMaterial(new Color(1f, 0.9f, 0.2f), 2.5f);
        }

        private void EnterMainMenuShowcase()
        {
            BuildSectorInternal(1, showcaseMode: true);
            _levelManager.EnterMainMenuShowcase();
            _hud.SetHudVisible(false);
            _menu.ShowMainMenu();
        }

        private void StartPlayableSector(int sector)
        {
            _menu.HideAllMenus();
            _hud.SetHudVisible(true);
            BuildSectorInternal(sector, showcaseMode: false);
        }

        private void BuildSectorInternal(int sector, bool showcaseMode)
        {
            if (_levelRoot != null)
            {
                // Disable synchronously so old colliders & ActiveAgents clear before NavMesh bake & spawn.
                _levelRoot.SetActive(false);
                Destroy(_levelRoot);
            }

            _levelRoot = new GameObject($"Sector_{sector:00}");

            // Static geometry parent for runtime NavMesh baking
            GameObject navRoot = new GameObject("NavGeometryRoot");
            navRoot.transform.SetParent(_levelRoot.transform, false);

            var obstacles = new List<Transform>();
            var coverBlocks = new List<Transform>();

            BuildArenaFloorAndWalls(navRoot.transform, obstacles);

            Transform ammoStation = CreateStation("AmmoCrate", navRoot.transform, new Vector3(-11f, 0.5f, 11f), new Color(1f, 0.65f, 0.1f));
            Transform shieldStation = CreateStation("ShieldCharger", navRoot.transform, new Vector3(11f, 0.5f, 11f), new Color(0.1f, 0.85f, 1f));
            Transform medStation = CreateStation("MedInjectorStation", navRoot.transform, new Vector3(0f, 0.5f, 12f), new Color(0.2f, 1f, 0.45f));
            obstacles.Add(ammoStation);
            obstacles.Add(shieldStation);
            obstacles.Add(medStation);

            Transform centerCover = CreateNeonBlock("TacticalCover_Center", navRoot.transform, new Vector3(0f, 1.1f, 2f), new Vector3(4.2f, 2.2f, 1.2f), _coverMat, _cyanTrimMat);
            obstacles.Add(centerCover);
            coverBlocks.Add(centerCover);

            BuildSectorObstacles(sector, navRoot.transform, obstacles, coverBlocks);

            // Bake runtime NavMesh BEFORE spawning NavMeshAgents
            _navBaker.Bake(navRoot.transform, obstacles);

            IntruderController intruder = CreateIntruder(new Vector3(0f, 1f, -12f));
            _intruderTransform = intruder.transform;
            if (showcaseMode)
            {
                intruder.gameObject.SetActive(false);
            }

            List<HackTerminal> terminals = BuildSectorTerminals(sector, intruder.transform);
            ExtractionZone extraction = CreateExtractionZone(new Vector3(0f, 0.08f, -12f), intruder.transform);

            List<Transform> waypoints = CreatePatrolWaypoints(sector);
            List<TacticalGoapAgent> agents = SpawnSectorAgents(sector, intruder.transform, ammoStation, shieldStation, medStation, coverBlocks, waypoints);
            List<SecurityTurret> turrets = SpawnSectorTurrets(sector, intruder.transform, agents);

            intruder.SetSectorEntities(agents, turrets);

            if (!showcaseMode)
            {
                _levelManager.BeginSector(sector, terminals, extraction, intruder, agents, turrets);
                _hud.Initialize(agents, intruder, _levelManager, terminals, turrets);
            }
        }

        private void SetupCamera()
        {
            _mainCam = Camera.main;
            if (_mainCam == null) return;

            _mainCam.transform.position = _baseCameraPos;
            _mainCam.transform.LookAt(new Vector3(0f, 0f, 0.5f));
            _baseCameraRot = _mainCam.transform.rotation;
            _mainCam.backgroundColor = new Color(0.02f, 0.03f, 0.07f);
        }

        private void BuildArenaFloorAndWalls(Transform navRoot, List<Transform> obstacles)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ArenaFloor";
            floor.transform.SetParent(navRoot, false);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.GetComponent<Renderer>().sharedMaterial = _floorMat;

            obstacles.Add(CreateNeonBlock("Wall_North", navRoot, new Vector3(0f, 1f, 14.5f), new Vector3(30f, 2f, 1f), _wallMat, _wallTrimMat));
            obstacles.Add(CreateNeonBlock("Wall_South", navRoot, new Vector3(0f, 1f, -14.5f), new Vector3(30f, 2f, 1f), _wallMat, _wallTrimMat));
            obstacles.Add(CreateNeonBlock("Wall_East", navRoot, new Vector3(14.5f, 1f, 0f), new Vector3(1f, 2f, 30f), _wallMat, _wallTrimMat));
            obstacles.Add(CreateNeonBlock("Wall_West", navRoot, new Vector3(-14.5f, 1f, 0f), new Vector3(1f, 2f, 30f), _wallMat, _wallTrimMat));
        }

        private void BuildSectorObstacles(int sector, Transform navRoot, List<Transform> obstacles, List<Transform> coverBlocks)
        {
            Transform left = CreateNeonBlock("Cover_Left", navRoot, new Vector3(-6.5f, 1.1f, -2.5f), new Vector3(1.5f, 2.2f, 5f), _coverMat, _cyanTrimMat);
            Transform right = CreateNeonBlock("Cover_Right", navRoot, new Vector3(6.5f, 1.1f, -2.5f), new Vector3(1.5f, 2.2f, 5f), _coverMat, _cyanTrimMat);
            obstacles.Add(left);
            obstacles.Add(right);
            coverBlocks.Add(left);
            coverBlocks.Add(right);

            if (sector >= 2)
            {
                Transform midLeft = CreateNeonBlock("Cover_MidLeft", navRoot, new Vector3(-4.5f, 1.1f, 5.5f), new Vector3(3.5f, 2.2f, 1.2f), _coverMat, _magentaTrimMat);
                Transform midRight = CreateNeonBlock("Cover_MidRight", navRoot, new Vector3(4.5f, 1.1f, 5.5f), new Vector3(3.5f, 2.2f, 1.2f), _coverMat, _magentaTrimMat);
                obstacles.Add(midLeft);
                obstacles.Add(midRight);
                coverBlocks.Add(midLeft);
                coverBlocks.Add(midRight);
            }

            if (sector >= 3)
            {
                Transform choke = CreateNeonBlock("Cover_ChokeSouth", navRoot, new Vector3(0f, 1.1f, -6.5f), new Vector3(5f, 2.2f, 1.2f), _coverMat, _magentaTrimMat);
                obstacles.Add(choke);
                coverBlocks.Add(choke);
            }

            if (sector >= 4)
            {
                Transform vaultWest = CreateNeonBlock("Cover_VaultWest", navRoot, new Vector3(-9.5f, 1.1f, 3.5f), new Vector3(2.4f, 2.2f, 1.4f), _coverMat, _cyanTrimMat);
                Transform vaultEast = CreateNeonBlock("Cover_VaultEast", navRoot, new Vector3(9.5f, 1.1f, 3.5f), new Vector3(2.4f, 2.2f, 1.4f), _coverMat, _cyanTrimMat);
                obstacles.Add(vaultWest);
                obstacles.Add(vaultEast);
                coverBlocks.Add(vaultWest);
                coverBlocks.Add(vaultEast);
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
            if (sector >= 4)
            {
                coords.Add(new Vector3(0f, 0.75f, -3.5f));
            }

            var list = new List<HackTerminal>(coords.Count);
            for (int i = 0; i < coords.Count; i++)
            {
                GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                obj.name = $"HackTerminal_{i + 1}";
                obj.transform.SetParent(_levelRoot.transform, false);
                obj.transform.position = coords[i];
                obj.transform.localScale = new Vector3(1.1f, 0.75f, 1.1f);

                HackTerminal terminal = obj.AddComponent<HackTerminal>();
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

            ExtractionZone zone = pad.AddComponent<ExtractionZone>();
            zone.Initialize(intruder);
            return zone;
        }

        private List<TacticalGoapAgent> SpawnSectorAgents(
            int sector,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            List<Transform> covers,
            List<Transform> waypoints)
        {
            var agents = new List<TacticalGoapAgent>();

            if (sector == 1)
            {
                int guardCount = Mathf.Max(2, agentCount);
                agents.Add(CreateAgent("SEC-UNIT-01", AgentArchetype.StandardGuard, new Vector3(-8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                if (guardCount >= 2)
                    agents.Add(CreateAgent("SEC-UNIT-02", AgentArchetype.StandardGuard, new Vector3(8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
            }
            else if (sector == 2)
            {
                agents.Add(CreateAgent("SEC-UNIT-01", AgentArchetype.StandardGuard, new Vector3(-8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SEC-UNIT-02", AgentArchetype.StandardGuard, new Vector3(8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SCOUT-DRONE-01", AgentArchetype.DroneScout, new Vector3(0f, 1f, 9f), target, ammo, shield, med, covers, waypoints));
            }
            else if (sector == 3)
            {
                agents.Add(CreateAgent("SEC-UNIT-01", AgentArchetype.StandardGuard, new Vector3(-8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SEC-UNIT-02", AgentArchetype.StandardGuard, new Vector3(8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SCOUT-DRONE-01", AgentArchetype.DroneScout, new Vector3(0f, 1f, 9f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("HEAVY-ENF-01", AgentArchetype.HeavyEnforcer, new Vector3(0f, 1f, 4f), target, ammo, shield, med, covers, waypoints));
            }
            else
            {
                agents.Add(CreateAgent("SEC-UNIT-01", AgentArchetype.StandardGuard, new Vector3(-8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SEC-UNIT-02", AgentArchetype.StandardGuard, new Vector3(8f, 1f, 8f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SCOUT-DRONE-01", AgentArchetype.DroneScout, new Vector3(-5f, 1f, 9f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("SCOUT-DRONE-02", AgentArchetype.DroneScout, new Vector3(5f, 1f, 9f), target, ammo, shield, med, covers, waypoints));
                agents.Add(CreateAgent("HEAVY-ENF-01", AgentArchetype.HeavyEnforcer, new Vector3(0f, 1f, 4f), target, ammo, shield, med, covers, waypoints));
            }

            return agents;
        }

        private List<SecurityTurret> SpawnSectorTurrets(int sector, Transform intruder, List<TacticalGoapAgent> agents)
        {
            var turrets = new List<SecurityTurret>();

            var positions = new List<(Vector3 pos, float yaw)>
            {
                (new Vector3(-3.5f, 0f, 7.5f), 180f)
            };

            if (sector >= 2)
            {
                positions.Add((new Vector3(10.5f, 0f, -6.5f), 225f));
            }
            if (sector >= 3)
            {
                positions.Add((new Vector3(-10.5f, 0f, -6.5f), 135f));
            }

            for (int i = 0; i < positions.Count; i++)
            {
                GameObject root = new GameObject($"SecurityTurret_{i + 1}");
                root.transform.SetParent(_levelRoot.transform, false);
                root.transform.position = positions[i].pos;

                GameObject basePedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                basePedestal.name = "Pedestal";
                basePedestal.transform.SetParent(root.transform, false);
                basePedestal.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                basePedestal.transform.localScale = new Vector3(0.95f, 0.45f, 0.95f);
                basePedestal.GetComponent<Renderer>().sharedMaterial = _pedestalMat;

                NavMeshObstacle obstacle = root.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Capsule;
                obstacle.radius = 0.6f;
                obstacle.height = 1.6f;
                obstacle.carving = true;

                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.name = "TurretHead";
                head.transform.SetParent(root.transform, false);
                head.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                head.transform.localScale = new Vector3(0.75f, 0.45f, 0.95f);
                Destroy(head.GetComponent<Collider>());

                SecurityTurret turret = root.AddComponent<SecurityTurret>();
                turret.Initialize(head.transform, intruder, agents, positions[i].yaw);
                turrets.Add(turret);
            }

            return turrets;
        }

        private Transform CreateStation(string name, Transform parent, Vector3 pos, Color neonColor)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
            obj.GetComponent<Renderer>().sharedMaterial = CreateMaterial(neonColor, emissionIntensity: 1.8f);

            GameObject lightObj = new GameObject("NeonLight");
            lightObj.transform.SetParent(obj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            Light pointLight = lightObj.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = neonColor;
            pointLight.range = 7f;
            pointLight.intensity = 3.5f;

            return obj.transform;
        }

        private Transform CreateNeonBlock(string name, Transform parent, Vector3 pos, Vector3 scale, Material bodyMat, Material trimMat)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = bodyMat;

            GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "NeonTrim";
            trim.transform.SetParent(obj.transform, false);
            trim.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            trim.transform.localScale = new Vector3(1.01f, 0.06f, 1.01f);
            Destroy(trim.GetComponent<Collider>());
            trim.GetComponent<Renderer>().sharedMaterial = trimMat;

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
                Transform wp = new GameObject($"Waypoint_{i + 1}").transform;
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

            IntruderController controller = obj.AddComponent<IntruderController>();
            controller.AutoWander = false;
            return controller;
        }

        private TacticalGoapAgent CreateAgent(
            string id,
            AgentArchetype archetype,
            Vector3 pos,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            List<Transform> covers,
            List<Transform> waypoints)
        {
            GameObject obj;
            if (archetype == AgentArchetype.DroneScout)
            {
                obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                obj.transform.localScale = new Vector3(0.9f, 0.55f, 0.9f);
                obj.GetComponent<Renderer>().material = CreateMaterial(new Color(1f, 0.72f, 0.12f), emissionIntensity: 2.0f);

                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "DroneRing";
                ring.transform.SetParent(obj.transform, false);
                ring.transform.localScale = new Vector3(1.45f, 0.08f, 1.45f);
                Destroy(ring.GetComponent<Collider>());
                ring.GetComponent<Renderer>().sharedMaterial = _droneRingMat;
            }
            else if (archetype == AgentArchetype.HeavyEnforcer)
            {
                obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                obj.transform.localScale = new Vector3(1.25f, 1.15f, 1.25f);
                obj.GetComponent<Renderer>().material = CreateMaterial(new Color(0.22f, 0.25f, 0.36f), emissionIntensity: 0.9f);

                GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "Visor";
                visor.transform.SetParent(obj.transform, false);
                visor.transform.localPosition = new Vector3(0f, 0.35f, 0.42f);
                visor.transform.localScale = new Vector3(0.7f, 0.2f, 0.25f);
                Destroy(visor.GetComponent<Collider>());
                visor.GetComponent<Renderer>().sharedMaterial = _heavyVisorMat;
            }
            else
            {
                obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                obj.GetComponent<Renderer>().material = CreateMaterial(new Color(0.05f, 0.85f, 0.95f), emissionIntensity: 1.4f);

                GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "Visor";
                visor.transform.SetParent(obj.transform, false);
                visor.transform.localPosition = new Vector3(0f, 0.35f, 0.4f);
                visor.transform.localScale = new Vector3(0.6f, 0.18f, 0.25f);
                Destroy(visor.GetComponent<Collider>());
                visor.GetComponent<Renderer>().sharedMaterial = _guardVisorMat;
            }

            obj.name = id;
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = pos;

            TacticalGoapAgent agent = obj.AddComponent<TacticalGoapAgent>();
            obj.AddComponent<VisionConeVisualizer>();
            agent.Configure(id, archetype, target, ammo, shield, med, covers, waypoints);
            return agent;
        }

        private Material CreateMaterial(Color baseColor, float emissionIntensity = 0f)
        {
            Material mat = new Material(_urpLit);
            mat.color = baseColor;
            if (emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseColor * emissionIntensity);
            }
            _cachedMaterials.Add(mat);
            return mat;
        }

        private static Texture2D CreateCyberpunkGridTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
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
