using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Core;
using GoapSandbox.Gameplay;
using UnityEngine;

namespace GoapSandbox.UI
{
    /// <summary>
    /// Live top-down tactical holographic radar [M] displaying walls, doors, vents,
    /// terminals, cameras, active EMP mines, agents, and the Netrunner intruder.
    /// </summary>
    public sealed class TacticalMinimapUI : MonoBehaviour
    {
        private sealed class AgentBlip
        {
            public TacticalGoapAgent Agent;
            public RectTransform Rect;
            public UnityEngine.UI.Image Img;
        }

        private GameObject _root;
        private RectTransform _mapArea;
        private readonly List<GameObject> _staticNodes = new List<GameObject>();
        private readonly List<AgentBlip> _agentBlips = new List<AgentBlip>();
        private readonly List<(HackTerminal term, UnityEngine.UI.Image img)> _termBlips = new List<(HackTerminal, UnityEngine.UI.Image)>();
        private readonly List<(LaserSecurityDoor door, UnityEngine.UI.Image img)> _doorBlips = new List<(LaserSecurityDoor, UnityEngine.UI.Image)>();
        private readonly List<(SecurityCamera cam, UnityEngine.UI.Image img)> _camBlips = new List<(SecurityCamera, UnityEngine.UI.Image)>();
        private RectTransform _playerBlip;
        private RectTransform _mineBlip;
        private UnityEngine.UI.Image _extractionBlip;

        private Transform _intruderTransform;
        private IntruderController _intruderCtrl;
        private LevelManager _levelManager;
        private bool _visible = true;

        private const float ArenaHalfExtent = 14.5f;
        private const float MapHalfPx = 88f;

        public bool IsVisible => _visible;

        public void Build(Transform canvasTransform, Font font)
        {
            if (_root != null) return;

            _root = new GameObject("TacticalMinimap");
            _root.transform.SetParent(canvasTransform, false);
            RectTransform rt = _root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-20f, 18f);
            rt.sizeDelta = new Vector2(204f, 224f);

            UnityEngine.UI.Image bg = _root.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.02f, 0.04f, 0.08f, 0.92f);
            bg.raycastTarget = false;

            GameObject border = new GameObject("TopAccent");
            border.transform.SetParent(_root.transform, false);
            RectTransform brt = border.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.sizeDelta = new Vector2(0f, 3f);
            UnityEngine.UI.Image bImg = border.AddComponent<UnityEngine.UI.Image>();
            bImg.color = new Color(0.05f, 0.90f, 1f, 1f);
            bImg.raycastTarget = false;

            GameObject titleObj = new GameObject("RadarTitle");
            titleObj.transform.SetParent(_root.transform, false);
            RectTransform trt = titleObj.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(0f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(10f, -6f);
            trt.sizeDelta = new Vector2(368f, 36f);
            trt.localScale = new Vector3(0.5f, 0.5f, 1f);
            UnityEngine.UI.Text title = titleObj.AddComponent<UnityEngine.UI.Text>();
            title.font = font;
            title.fontSize = 22;
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.05f, 0.90f, 1f, 1f);
            title.text = "TACTICAL RADAR [M]";
            title.raycastTarget = false;

            GameObject areaObj = new GameObject("MapArea");
            areaObj.transform.SetParent(_root.transform, false);
            _mapArea = areaObj.AddComponent<RectTransform>();
            _mapArea.anchorMin = new Vector2(0.5f, 0f);
            _mapArea.anchorMax = new Vector2(0.5f, 0f);
            _mapArea.pivot = new Vector2(0.5f, 0f);
            _mapArea.anchoredPosition = new Vector2(0f, 10f);
            _mapArea.sizeDelta = new Vector2(MapHalfPx * 2f, MapHalfPx * 2f);
            UnityEngine.UI.Image areaBg = areaObj.AddComponent<UnityEngine.UI.Image>();
            areaBg.color = new Color(0.04f, 0.08f, 0.14f, 0.95f);
            areaBg.raycastTarget = false;
        }

        public void ToggleVisible()
        {
            _visible = !_visible;
            if (_root != null) _root.SetActive(_visible);
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null) _root.SetActive(_visible);
        }

        public void PopulateSector(
            SectorBlueprint blueprint,
            IntruderController intruder,
            LevelManager levelManager,
            IReadOnlyList<TacticalGoapAgent> agents,
            IReadOnlyList<HackTerminal> terminals,
            IReadOnlyList<LaserSecurityDoor> doors,
            IReadOnlyList<SecurityCamera> cameras,
            IReadOnlyList<CyberVent> vents)
        {
            if (_mapArea == null) return;

            for (int i = 0; i < _staticNodes.Count; i++)
            {
                if (_staticNodes[i] != null) Destroy(_staticNodes[i]);
            }
            _staticNodes.Clear();
            _agentBlips.Clear();
            _termBlips.Clear();
            _doorBlips.Clear();
            _camBlips.Clear();

            _intruderCtrl = intruder;
            _intruderTransform = intruder != null ? intruder.transform : null;
            _levelManager = levelManager;

            if (blueprint != null)
            {
                for (int i = 0; i < blueprint.Walls.Count; i++)
                {
                    WallDef w = blueprint.Walls[i];
                    RectTransform wrt = CreateBlip("Wall_" + i, WorldToMap(w.Position), WorldScaleToMap(w.Scale.x, w.Scale.z),
                        w.IsMagenta ? new Color(0.52f, 0.14f, 0.34f, 0.85f) : new Color(0.22f, 0.34f, 0.48f, 0.85f), out _);
                    _staticNodes.Add(wrt.gameObject);
                }
            }

            if (vents != null)
            {
                for (int i = 0; i < vents.Count; i++)
                {
                    if (vents[i] == null) continue;
                    RectTransform vrt = CreateBlip("Vent_" + i, WorldToMap(vents[i].transform.position), new Vector2(7f, 7f),
                        new Color(0.10f, 0.85f, 0.98f, 0.9f), out _);
                    vrt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    _staticNodes.Add(vrt.gameObject);
                }
            }

            RectTransform extRt = CreateBlip("Extraction", WorldToMap(new Vector3(0f, 0f, -12f)), new Vector2(14f, 14f),
                new Color(0.35f, 0.14f, 0.22f, 0.9f), out _extractionBlip);
            _staticNodes.Add(extRt.gameObject);

            if (doors != null)
            {
                for (int i = 0; i < doors.Count; i++)
                {
                    if (doors[i] == null) continue;
                    RectTransform drt = CreateBlip("Door_" + i, WorldToMap(doors[i].transform.position), new Vector2(18f, 4f),
                        new Color(1f, 0.18f, 0.32f, 0.95f), out UnityEngine.UI.Image img);
                    _doorBlips.Add((doors[i], img));
                    _staticNodes.Add(drt.gameObject);
                }
            }

            if (terminals != null)
            {
                for (int i = 0; i < terminals.Count; i++)
                {
                    if (terminals[i] == null) continue;
                    RectTransform trt = CreateBlip("Term_" + i, WorldToMap(terminals[i].transform.position), new Vector2(9f, 9f),
                        new Color(1f, 0.65f, 0.10f, 1f), out UnityEngine.UI.Image img);
                    _termBlips.Add((terminals[i], img));
                    _staticNodes.Add(trt.gameObject);
                }
            }

            if (cameras != null)
            {
                for (int i = 0; i < cameras.Count; i++)
                {
                    if (cameras[i] == null) continue;
                    RectTransform crt = CreateBlip("Cam_" + i, WorldToMap(cameras[i].transform.position), new Vector2(7f, 7f),
                        new Color(1f, 0.42f, 0.15f, 0.95f), out UnityEngine.UI.Image img);
                    _camBlips.Add((cameras[i], img));
                    _staticNodes.Add(crt.gameObject);
                }
            }

            if (agents != null)
            {
                for (int i = 0; i < agents.Count; i++)
                {
                    AddDynamicAgent(agents[i]);
                }
            }

            _mineBlip = CreateBlip("Mine", Vector2.zero, new Vector2(7f, 7f), new Color(1f, 0.72f, 0.14f, 1f), out _);
            _mineBlip.gameObject.SetActive(false);
            _staticNodes.Add(_mineBlip.gameObject);

            _playerBlip = CreateBlip("Player", Vector2.zero, new Vector2(10f, 10f), Color.white, out _);
            _staticNodes.Add(_playerBlip.gameObject);
        }

        public void AddDynamicAgent(TacticalGoapAgent agent)
        {
            if (agent == null || _mapArea == null) return;
            for (int i = 0; i < _agentBlips.Count; i++)
            {
                if (_agentBlips[i].Agent == agent) return;
            }

            Color c = agent.Archetype == AgentArchetype.OmegaWardenBoss
                ? new Color(1f, 0.16f, 0.56f, 1f)
                : (agent.Archetype == AgentArchetype.DroneScout
                    ? new Color(1f, 0.82f, 0.15f, 1f)
                    : (agent.Archetype == AgentArchetype.HeavyEnforcer
                        ? new Color(1f, 0.48f, 0.25f, 1f)
                        : new Color(0.15f, 0.92f, 1f, 1f)));

            float sz = agent.Archetype == AgentArchetype.OmegaWardenBoss ? 12f : 8f;
            RectTransform rt = CreateBlip("Agent_" + agent.AgentId, WorldToMap(agent.transform.position), new Vector2(sz, sz), c, out UnityEngine.UI.Image img);
            _agentBlips.Add(new AgentBlip { Agent = agent, Rect = rt, Img = img });
            _staticNodes.Add(rt.gameObject);
        }

        private void Update()
        {
            if (!_visible || _root == null || !_root.activeInHierarchy) return;

            if (_extractionBlip != null && _levelManager != null)
            {
                _extractionBlip.color = _levelManager.ExtractionUnlocked
                    ? new Color(0.15f, 1f, 0.52f, 1f)
                    : new Color(0.40f, 0.12f, 0.20f, 0.85f);
            }

            for (int i = 0; i < _termBlips.Count; i++)
            {
                var entry = _termBlips[i];
                if (entry.term == null) continue;
                entry.img.color = entry.term.IsHacked
                    ? new Color(0.15f, 1f, 0.52f, 1f)
                    : new Color(1f, 0.65f, 0.10f, 1f);
            }

            for (int i = 0; i < _doorBlips.Count; i++)
            {
                var entry = _doorBlips[i];
                if (entry.door == null) continue;
                entry.img.color = entry.door.IsOpen
                    ? new Color(0.15f, 1f, 0.52f, 0.5f)
                    : (entry.door.IsEmpDisabled ? new Color(0.15f, 0.90f, 1f, 0.8f) : new Color(1f, 0.16f, 0.34f, 0.95f));
            }

            for (int i = 0; i < _camBlips.Count; i++)
            {
                var entry = _camBlips[i];
                if (entry.cam == null) continue;
                entry.img.color = entry.cam.IsHacked
                    ? new Color(0.15f, 1f, 0.52f, 0.45f)
                    : (entry.cam.IsEmpDisabled ? new Color(0.15f, 0.90f, 1f, 0.8f) : new Color(1f, 0.42f, 0.15f, 0.95f));
            }

            for (int i = 0; i < _agentBlips.Count; i++)
            {
                AgentBlip blip = _agentBlips[i];
                if (blip.Agent == null || blip.Agent.IsNeutralized)
                {
                    blip.Rect.gameObject.SetActive(false);
                    continue;
                }
                blip.Rect.gameObject.SetActive(true);
                blip.Rect.anchoredPosition = WorldToMap(blip.Agent.transform.position);
            }

            if (_mineBlip != null)
            {
                bool hasMine = _intruderCtrl != null && _intruderCtrl.ActiveMine != null;
                _mineBlip.gameObject.SetActive(hasMine);
                if (hasMine)
                {
                    _mineBlip.anchoredPosition = WorldToMap(_intruderCtrl.ActiveMine.transform.position);
                }
            }

            if (_playerBlip != null && _intruderTransform != null)
            {
                _playerBlip.anchoredPosition = WorldToMap(_intruderTransform.position);
            }
        }

        private RectTransform CreateBlip(string name, Vector2 pos, Vector2 size, Color c, out UnityEngine.UI.Image img)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(_mapArea, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            img = obj.AddComponent<UnityEngine.UI.Image>();
            img.color = c;
            img.raycastTarget = false;
            return rt;
        }

        private static Vector2 WorldToMap(Vector3 worldPos) =>
            new Vector2(
                Mathf.Clamp(worldPos.x / ArenaHalfExtent, -1f, 1f) * MapHalfPx,
                Mathf.Clamp(worldPos.z / ArenaHalfExtent, -1f, 1f) * MapHalfPx);

        private static Vector2 WorldScaleToMap(float sx, float sz) =>
            new Vector2(
                Mathf.Max(3f, (sx / (ArenaHalfExtent * 2f)) * (MapHalfPx * 2f)),
                Mathf.Max(3f, (sz / (ArenaHalfExtent * 2f)) * (MapHalfPx * 2f)));
    }
}
