using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.DebugTools;
using GoapSandbox.Gameplay;
using GoapSandbox.UI;
using GoapSandbox.VFX;
using GoapSandbox.Visuals;
using UnityEngine;
using UnityEngine.AI;

namespace GoapSandbox.Core
{
    /// <summary>
    /// Procedurally builds a 4-sector Cyberpunk Tactical Arena with runtime-baked NavMesh,
    /// custom URP HLSL shaders, multi-part stylized Cyber-Rigs, laser doors, and GOAP archetypes.
    /// </summary>
    public sealed class CyberpunkArenaBootstrapper : MonoBehaviour
    {
        [SerializeField] private int agentCount = 2;

        [Header("Optional Custom 3D Model Prefabs")]
        [SerializeField] private GameObject intruderPrefab = null;
        [SerializeField] private GameObject guardPrefab = null;
        [SerializeField] private GameObject dronePrefab = null;
        [SerializeField] private GameObject heavyPrefab = null;
        [SerializeField] private GameObject bossPrefab = null;

        private Shader _urpLit;
        private Shader _gridShader;
        private Shader _holoShader;
        private GameObject _levelRoot;
        private RuntimeNavMeshBaker _navBaker;
        private LevelManager _levelManager;
        private CyberpunkHUDController _hud;
        private CyberpunkMenuController _menu;
        private CyberpunkVFXManager _vfx;
        private Texture2D _gridTexture;
        private Transform _intruderTransform;
        private IntruderController _intruderController;
        private Camera _mainCam;
        private Vector3 _baseCameraPos = new Vector3(0f, 23f, -18f);
        private Quaternion _baseCameraRot;
        private Vector3 _cameraCurrentOffset;
        private float _orbitAngleDeg = 22f;
        private int _endlessRunSeed = 4242;
        private Light _dirLight;
        private float _baseDirLightIntensity = -1f;

        private Transform _activeAmmoStation;
        private Transform _activeShieldStation;
        private Transform _activeMedStation;
        private List<Transform> _activeCovers = new List<Transform>();
        private List<Transform> _activeWaypoints = new List<Transform>();
        private List<TacticalGoapAgent> _activeAgents = new List<TacticalGoapAgent>();
        private int _dynamicSpawnSeq;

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
        private Material _doorPylonMat;
        private Material _holoCyanMat;
        private Material _holoGreenMat;
        private Material _intruderBodyMat;
        private Material _intruderAccentMat;
        private Material _intruderVisorMat;
        private Material _guardBodyMat;
        private Material _guardArmorMat;
        private Material _heavyBodyMat;
        private Material _heavyDarkMat;
        private Material _bossChassisMat;
        private Material _bossAccentMat;
        private Material _bossCoreMat;

        private void Awake()
        {
            Application.targetFrameRate = -1;
            _urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _gridShader = Resources.Load<Shader>("Shaders/CyberpunkGridFloor");
            _holoShader = Resources.Load<Shader>("Shaders/CyberpunkHologram");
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
            _levelManager.OnStartEndlessRequested += StartEndlessWave;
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
            if (_gridShader != null)
            {
                _floorMat = new Material(_gridShader);
                _floorMat.SetColor("_BgColor", new Color(0.03f, 0.045f, 0.085f, 1f));
                _floorMat.SetColor("_MinorGridColor", new Color(0.05f, 0.22f, 0.36f, 1f));
                _floorMat.SetColor("_MajorGridColor", new Color(0.08f, 0.72f, 0.94f, 1f));
                _floorMat.SetColor("_PulseColor", new Color(0.95f, 0.16f, 0.55f, 1f));
                _floorMat.SetFloat("_GridScale", 0.5f);
                _floorMat.SetFloat("_PulseSpeed", 1.25f);
                _cachedMaterials.Add(_floorMat);
            }
            else
            {
                _floorMat = new Material(_urpLit);
                _floorMat.mainTexture = _gridTexture;
                _floorMat.mainTextureScale = new Vector2(15f, 15f);
                _floorMat.color = Color.white;
                _cachedMaterials.Add(_floorMat);
            }

            _wallMat = CreateMaterial(new Color(0.09f, 0.11f, 0.17f));
            _wallTrimMat = CreateMaterial(new Color(0.2f, 0.45f, 0.9f), 2.0f);
            _coverMat = CreateMaterial(new Color(0.14f, 0.16f, 0.24f));
            _cyanTrimMat = CreateMaterial(new Color(0.05f, 0.8f, 1f), 2.0f);
            _magentaTrimMat = CreateMaterial(new Color(0.95f, 0.15f, 0.55f), 2.0f);
            _pedestalMat = CreateMaterial(new Color(0.14f, 0.16f, 0.22f));
            _droneRingMat = CreateMaterial(new Color(0.15f, 0.9f, 1f), 2.0f);
            _heavyVisorMat = CreateMaterial(new Color(1f, 0.2f, 0.32f), 2.8f);
            _guardVisorMat = CreateMaterial(new Color(1f, 0.9f, 0.2f), 2.5f);
            _doorPylonMat = CreateMaterial(new Color(0.11f, 0.14f, 0.22f), 0.35f);
            _holoCyanMat = CreateHologramMaterial(new Color(0.05f, 0.90f, 1.0f, 1f), 0.45f);
            _holoGreenMat = CreateHologramMaterial(new Color(0.15f, 1.0f, 0.55f, 1f), 0.55f);

            _intruderBodyMat = CreateMaterial(new Color(0.08f, 0.14f, 0.24f));
            _intruderAccentMat = CreateMaterial(new Color(0.05f, 0.85f, 0.98f), 1.6f);
            _intruderVisorMat = CreateMaterial(new Color(0.95f, 0.25f, 0.65f), 2.4f);
            _guardBodyMat = CreateMaterial(new Color(0.07f, 0.30f, 0.44f), 0.4f);
            _guardArmorMat = CreateMaterial(new Color(0.05f, 0.82f, 0.95f), 1.35f);
            _heavyBodyMat = CreateMaterial(new Color(0.18f, 0.20f, 0.28f), 0.45f);
            _heavyDarkMat = CreateMaterial(new Color(0.10f, 0.11f, 0.16f));
            _bossChassisMat = CreateMaterial(new Color(0.14f, 0.10f, 0.20f), 0.55f);
            _bossAccentMat = CreateMaterial(new Color(0.24f, 0.08f, 0.22f), 0.85f);
            _bossCoreMat = CreateMaterial(new Color(1.0f, 0.12f, 0.45f), 2.8f);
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
            BuildSectorInternal(sector, showcaseMode: false, isEndless: false);
        }

        private void StartEndlessWave(int wave)
        {
            if (wave <= 1)
            {
                _endlessRunSeed = System.Environment.TickCount & 0x7FFFFFFF;
            }
            _menu.HideAllMenus();
            _hud.SetHudVisible(true);
            BuildSectorInternal(wave, showcaseMode: false, isEndless: true);
        }

        private void BuildSectorInternal(int sector, bool showcaseMode, bool isEndless = false)
        {
            if (_levelRoot != null)
            {
                // Disable synchronously so old colliders & ActiveAgents clear before NavMesh bake & spawn.
                _levelRoot.SetActive(false);
                Destroy(_levelRoot);
            }

            _dynamicSpawnSeq = 0;
            _levelRoot = new GameObject(isEndless ? $"EndlessWave_{sector:00}" : $"Sector_{sector:00}");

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

            SectorBlueprint blueprint = isEndless
                ? SectorLayouts.BuildEndlessWave(sector, _endlessRunSeed)
                : SectorLayouts.GetSector(sector);
            BuildLayoutObstacles(blueprint, navRoot.transform, obstacles, coverBlocks);

            // Bake runtime NavMesh BEFORE spawning NavMeshAgents
            _navBaker.Bake(navRoot.transform, obstacles);

            IntruderController intruder = CreateIntruder(new Vector3(0f, 1f, -12f));
            _intruderController = intruder;
            _intruderTransform = intruder.transform;
            if (showcaseMode)
            {
                intruder.gameObject.SetActive(false);
            }

            bool blackout = !showcaseMode && GameSettings.MutatorBlackout;
            ApplyAtmosphereSettings(blackout, intruder.transform);

            List<LaserSecurityDoor> doors = SpawnLayoutDoors(blueprint, intruder.transform);
            List<CyberVent> vents = SpawnLayoutVents(blueprint, intruder.transform);
            List<HackTerminal> terminals = BuildLayoutTerminals(blueprint, intruder.transform);
            ExtractionZone extraction = CreateExtractionZone(new Vector3(0f, 0.08f, -12f), intruder.transform);

            List<Transform> waypoints = CreateLayoutWaypoints(blueprint);
            List<TacticalGoapAgent> agents = SpawnLayoutAgents(blueprint, intruder.transform, ammoStation, shieldStation, medStation, coverBlocks, waypoints);
            List<SecurityTurret> turrets = SpawnLayoutTurrets(blueprint, intruder.transform, agents);
            List<SecurityCamera> cameras = SpawnLayoutCameras(blueprint, intruder.transform, agents);

            _activeAmmoStation = ammoStation;
            _activeShieldStation = shieldStation;
            _activeMedStation = medStation;
            _activeCovers = coverBlocks;
            _activeWaypoints = waypoints;
            _activeAgents = agents;

            intruder.SetSectorEntities(agents, turrets, doors, cameras);

            if (!showcaseMode)
            {
                _levelManager.BeginSector(sector, terminals, extraction, intruder, agents, turrets, doors, cameras, isEndless, isEndless ? sector : 0);
                _hud.Initialize(agents, intruder, _levelManager, terminals, turrets, doors, cameras, vents, blueprint, arch => SpawnRuntimeAgent(arch));
            }
        }

        private void ApplyAtmosphereSettings(bool blackout, Transform intruderTransform)
        {
            if (_dirLight == null)
            {
                Light[] lights = FindObjectsByType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        _dirLight = lights[i];
                        _baseDirLightIntensity = _dirLight.intensity;
                        break;
                    }
                }
            }

            if (_dirLight != null && _baseDirLightIntensity >= 0f)
            {
                _dirLight.intensity = blackout ? Mathf.Min(0.14f, _baseDirLightIntensity * 0.2f) : _baseDirLightIntensity;
            }

            RenderSettings.fogDensity = blackout ? 0.022f : 0.011f;

            if (blackout && intruderTransform != null)
            {
                GameObject torch = new GameObject("NetrunnerVisorLight");
                torch.transform.SetParent(intruderTransform, false);
                torch.transform.localPosition = new Vector3(0f, 1.4f, 0.4f);
                Light pt = torch.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(0.18f, 0.90f, 1f);
                pt.range = 10.5f;
                pt.intensity = 4.6f;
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

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.07f, 1f);
            RenderSettings.fogDensity = 0.011f;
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

        private void BuildLayoutObstacles(SectorBlueprint bp, Transform navRoot, List<Transform> obstacles, List<Transform> coverBlocks)
        {
            for (int i = 0; i < bp.Walls.Count; i++)
            {
                WallDef w = bp.Walls[i];
                Material trim = w.IsMagenta ? _magentaTrimMat : _cyanTrimMat;
                Transform block = CreateNeonBlock(w.Name, navRoot, w.Position, w.Scale, _coverMat, trim);
                obstacles.Add(block);
                if (w.IsCoverBlock)
                {
                    coverBlocks.Add(block);
                }
            }
        }

        private List<LaserSecurityDoor> SpawnLayoutDoors(SectorBlueprint bp, Transform intruder)
        {
            var doors = new List<LaserSecurityDoor>(bp.Doors.Count);
            for (int i = 0; i < bp.Doors.Count; i++)
            {
                DoorDef d = bp.Doors[i];
                GameObject obj = new GameObject($"LaserSecurityDoor_{i + 1}");
                obj.transform.SetParent(_levelRoot.transform, false);
                obj.transform.position = d.Position;
                obj.transform.rotation = Quaternion.Euler(0f, d.Yaw, 0f);

                LaserSecurityDoor door = obj.AddComponent<LaserSecurityDoor>();
                door.Initialize(intruder, d.Width, _doorPylonMat);
                doors.Add(door);
            }
            return doors;
        }

        private List<HackTerminal> BuildLayoutTerminals(SectorBlueprint bp, Transform intruder)
        {
            var list = new List<HackTerminal>(bp.TerminalPositions.Count);
            for (int i = 0; i < bp.TerminalPositions.Count; i++)
            {
                GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                obj.name = $"HackTerminal_{i + 1}";
                obj.transform.SetParent(_levelRoot.transform, false);
                obj.transform.position = bp.TerminalPositions[i];
                obj.transform.localScale = new Vector3(1.1f, 0.75f, 1.1f);

                GameObject holoHalo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                holoHalo.name = "HoloHalo";
                holoHalo.transform.SetParent(_levelRoot.transform, false);
                holoHalo.transform.position = bp.TerminalPositions[i] + new Vector3(0f, 0.45f, 0f);
                holoHalo.transform.localScale = new Vector3(1.65f, 0.04f, 1.65f);
                Destroy(holoHalo.GetComponent<Collider>());
                holoHalo.GetComponent<Renderer>().sharedMaterial = _holoCyanMat;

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

            GameObject holoBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            holoBeacon.name = "ExtractionHoloRing";
            holoBeacon.transform.SetParent(_levelRoot.transform, false);
            holoBeacon.transform.position = pos + new Vector3(0f, 0.14f, 0f);
            holoBeacon.transform.localScale = new Vector3(3.15f, 0.10f, 3.15f);
            Destroy(holoBeacon.GetComponent<Collider>());
            holoBeacon.GetComponent<Renderer>().sharedMaterial = _holoGreenMat;

            ExtractionZone zone = pad.AddComponent<ExtractionZone>();
            zone.Initialize(intruder);
            return zone;
        }

        private List<TacticalGoapAgent> SpawnLayoutAgents(
            SectorBlueprint bp,
            Transform target,
            Transform ammo,
            Transform shield,
            Transform med,
            List<Transform> covers,
            List<Transform> waypoints)
        {
            var agents = new List<TacticalGoapAgent>(bp.Agents.Count);
            for (int i = 0; i < bp.Agents.Count; i++)
            {
                AgentSpawnDef def = bp.Agents[i];
                agents.Add(CreateAgent(def.Id, def.Archetype, def.Position, target, ammo, shield, med, covers, waypoints));
            }

            if (bp.SectorNumber == 1 && agentCount > bp.Agents.Count)
            {
                for (int i = bp.Agents.Count; i < agentCount; i++)
                {
                    float x = (i % 2 == 0) ? -4f : 4f;
                    agents.Add(CreateAgent($"SEC-UNIT-0{i + 1}", AgentArchetype.StandardGuard, new Vector3(x, 1f, 8.2f), target, ammo, shield, med, covers, waypoints));
                }
            }

            return agents;
        }

        private List<SecurityTurret> SpawnLayoutTurrets(SectorBlueprint bp, Transform intruder, List<TacticalGoapAgent> agents)
        {
            var turrets = new List<SecurityTurret>(bp.Turrets.Count);
            for (int i = 0; i < bp.Turrets.Count; i++)
            {
                TurretDef def = bp.Turrets[i];
                GameObject root = new GameObject($"SecurityTurret_{i + 1}");
                root.transform.SetParent(_levelRoot.transform, false);
                root.transform.position = def.Position;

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
                turret.Initialize(head.transform, intruder, agents, def.Yaw);
                turrets.Add(turret);
            }

            return turrets;
        }

        private List<SecurityCamera> SpawnLayoutCameras(SectorBlueprint bp, Transform intruder, List<TacticalGoapAgent> agents)
        {
            var cams = new List<SecurityCamera>(bp.Cameras.Count);
            for (int i = 0; i < bp.Cameras.Count; i++)
            {
                CameraDef c = bp.Cameras[i];
                GameObject obj = new GameObject($"SecurityCamera_{i + 1}");
                obj.transform.SetParent(_levelRoot.transform, false);
                obj.transform.position = c.Position;

                SecurityCamera cam = obj.AddComponent<SecurityCamera>();
                cam.Initialize(intruder, agents, c.BaseYaw, c.SweepAngle, c.Range);
                cams.Add(cam);
            }
            return cams;
        }

        private List<CyberVent> SpawnLayoutVents(SectorBlueprint bp, Transform intruder)
        {
            var vents = new List<CyberVent>(bp.Vents.Count * 2);
            for (int i = 0; i < bp.Vents.Count; i++)
            {
                VentPairDef vp = bp.Vents[i];
                GameObject objA = new GameObject($"CyberVent_{i + 1}A");
                objA.transform.SetParent(_levelRoot.transform, false);
                objA.transform.position = vp.PointA;
                CyberVent ventA = objA.AddComponent<CyberVent>();

                GameObject objB = new GameObject($"CyberVent_{i + 1}B");
                objB.transform.SetParent(_levelRoot.transform, false);
                objB.transform.position = vp.PointB;
                CyberVent ventB = objB.AddComponent<CyberVent>();

                ventA.Initialize(intruder, ventB);
                ventB.Initialize(intruder, ventA);
                vents.Add(ventA);
                vents.Add(ventB);
            }
            return vents;
        }

        private void HandleBossSummonDrones(TacticalGoapAgent boss)
        {
            if (boss == null || _levelRoot == null) return;

            CyberpunkVFXManager.Instance?.SpawnShockwave(boss.transform.position, new Color(1f, 0.16f, 0.56f), 7.5f, 0.55f);
            Vector3[] offsets = new Vector3[] { new Vector3(-2.4f, 0f, 1.2f), new Vector3(2.4f, 0f, 1.2f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 raw = boss.transform.position + offsets[i];
                Vector3 spawnPos = new Vector3(Mathf.Clamp(raw.x, -12.5f, 12.5f), 1f, Mathf.Clamp(raw.z, -12.5f, 12.5f));
                SpawnRuntimeAgentAt(AgentArchetype.DroneScout, spawnPos, $"BOSS-DRONE-{++_dynamicSpawnSeq:00}");
            }
        }

        public TacticalGoapAgent SpawnRuntimeAgent(AgentArchetype archetype)
        {
            Vector3 spawnPos = new Vector3(UnityEngine.Random.Range(-8.5f, 8.5f), 1f, UnityEngine.Random.Range(1.5f, 9.5f));
            string prefix = archetype == AgentArchetype.OmegaWardenBoss
                ? "LAB-BOSS"
                : (archetype == AgentArchetype.DroneScout
                    ? "LAB-DRONE"
                    : (archetype == AgentArchetype.HeavyEnforcer ? "LAB-HEAVY" : "LAB-GUARD"));
            return SpawnRuntimeAgentAt(archetype, spawnPos, $"{prefix}-{++_dynamicSpawnSeq:00}");
        }

        private TacticalGoapAgent SpawnRuntimeAgentAt(AgentArchetype archetype, Vector3 spawnPos, string id)
        {
            if (_levelRoot == null || _intruderTransform == null) return null;

            TacticalGoapAgent agent = CreateAgent(
                id,
                archetype,
                spawnPos,
                _intruderTransform,
                _activeAmmoStation,
                _activeShieldStation,
                _activeMedStation,
                _activeCovers,
                _activeWaypoints);

            if (archetype == AgentArchetype.OmegaWardenBoss)
            {
                agent.OnBossSummonDrones += HandleBossSummonDrones;
            }

            if (!_activeAgents.Contains(agent)) _activeAgents.Add(agent);
            _levelManager?.RegisterDynamicAgent(agent);
            _intruderController?.RegisterDynamicAgent(agent);
            _hud?.RegisterDynamicAgent(agent);
            CyberpunkVFXManager.Instance?.SpawnShockwave(spawnPos, new Color(0.05f, 0.90f, 1f), 4.0f, 0.4f);
            return agent;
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

        private List<Transform> CreateLayoutWaypoints(SectorBlueprint bp)
        {
            var list = new List<Transform>(bp.PatrolWaypoints.Count);
            for (int i = 0; i < bp.PatrolWaypoints.Count; i++)
            {
                Transform wp = new GameObject($"Waypoint_{i + 1}").transform;
                wp.SetParent(_levelRoot.transform, false);
                wp.position = bp.PatrolWaypoints[i];
                list.Add(wp);
            }
            return list;
        }

        private IntruderController CreateIntruder(Vector3 spawnPos)
        {
            GameObject obj = new GameObject("CyberIntruder");
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = spawnPos;

            CapsuleCollider col = obj.AddComponent<CapsuleCollider>();
            col.radius = 0.42f;
            col.height = 1.8f;

            Renderer[] cloakRenderers;
            if (intruderPrefab != null)
            {
                GameObject custom = Instantiate(intruderPrefab, obj.transform, false);
                cloakRenderers = custom.GetComponentsInChildren<Renderer>();
            }
            else
            {
                CyberCharacterBuilder.BuildIntruderVisual(obj.transform, _intruderBodyMat, _intruderAccentMat, _intruderVisorMat, out cloakRenderers);
            }

            IntruderController controller = obj.AddComponent<IntruderController>();
            controller.AutoWander = false;
            controller.SetVisualRenderers(cloakRenderers);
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
            GameObject obj = new GameObject(id);
            obj.transform.SetParent(_levelRoot.transform, false);
            obj.transform.position = pos;

            CapsuleCollider col = obj.AddComponent<CapsuleCollider>();
            Transform muzzlePoint = null;

            if (archetype == AgentArchetype.DroneScout)
            {
                col.radius = 0.45f;
                col.height = 1.2f;
                if (dronePrefab != null)
                {
                    Instantiate(dronePrefab, obj.transform, false);
                }
                else
                {
                    CyberCharacterBuilder.BuildDroneVisual(obj.transform, CreateMaterial(new Color(1f, 0.72f, 0.12f), 1.8f), _droneRingMat, _guardVisorMat);
                }
            }
            else if (archetype == AgentArchetype.HeavyEnforcer)
            {
                col.radius = 0.55f;
                col.height = 2.1f;
                if (heavyPrefab != null)
                {
                    Instantiate(heavyPrefab, obj.transform, false);
                }
                else
                {
                    CyberCharacterBuilder.BuildHeavyVisual(obj.transform, _heavyBodyMat, _heavyDarkMat, _heavyVisorMat, out muzzlePoint);
                }
            }
            else if (archetype == AgentArchetype.OmegaWardenBoss)
            {
                col.radius = 0.72f;
                col.height = 2.4f;
                if (bossPrefab != null)
                {
                    Instantiate(bossPrefab, obj.transform, false);
                }
                else
                {
                    CyberCharacterBuilder.BuildBossVisual(obj.transform, _bossChassisMat, _bossAccentMat, _bossCoreMat, out muzzlePoint);
                }
            }
            else
            {
                col.radius = 0.42f;
                col.height = 1.8f;
                if (guardPrefab != null)
                {
                    Instantiate(guardPrefab, obj.transform, false);
                }
                else
                {
                    CyberCharacterBuilder.BuildGuardVisual(obj.transform, _guardBodyMat, _guardArmorMat, _guardVisorMat, out muzzlePoint);
                }
            }

            TacticalGoapAgent agent = obj.AddComponent<TacticalGoapAgent>();
            obj.AddComponent<VisionConeVisualizer>();
            agent.Configure(id, archetype, target, ammo, shield, med, covers, waypoints, muzzlePoint);
            if (archetype == AgentArchetype.OmegaWardenBoss)
            {
                agent.OnBossSummonDrones += HandleBossSummonDrones;
            }
            return agent;
        }

        private Material CreateHologramMaterial(Color baseColor, float alpha)
        {
            if (_holoShader != null)
            {
                Material mat = new Material(_holoShader);
                mat.SetColor("_BaseColor", baseColor);
                mat.SetColor("_RimColor", baseColor * 1.4f);
                mat.SetFloat("_Alpha", alpha);
                mat.SetFloat("_FresnelPower", 2.4f);
                _cachedMaterials.Add(mat);
                return mat;
            }
            return CreateMaterial(baseColor, 1.6f);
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
