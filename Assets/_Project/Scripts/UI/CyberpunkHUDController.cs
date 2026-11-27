using System;
using System.Collections.Generic;
using System.Text;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.Core;
using GoapSandbox.Gameplay;
using GoapSandbox.GOAP;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace GoapSandbox.UI
{
    /// <summary>
    /// Full uGUI Cyberpunk HUD: Mission Banner, Netrunner HP/Energy & Abilities Bar,
    /// Collapsible GOAP A* Inspector, In-Game Benchmark Modal, World-Space Overlays, and Rank End-Screen.
    /// </summary>
    public sealed class CyberpunkHUDController : MonoBehaviour
    {
        private sealed class AgentCardUI
        {
            public GameObject Root;
            public UnityEngine.UI.Text Header;
            public UnityEngine.UI.Text Status;
            public UnityEngine.UI.Text PlanText;
            public TacticalGoapAgent Agent;
        }

        private sealed class FloatingLabel
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Text Label;
        }

        private sealed class AbilitySlotUI
        {
            public UnityEngine.UI.Image Background;
            public UnityEngine.UI.Image TopAccent;
            public UnityEngine.UI.Image CooldownFill;
            public UnityEngine.UI.RawImage Icon;
            public UnityEngine.UI.Text TitleText;
            public UnityEngine.UI.Text StatusText;
        }

        private static readonly Color BgDark = new Color(0.03f, 0.05f, 0.09f, 0.94f);
        private static readonly Color BgCard = new Color(0.07f, 0.10f, 0.17f, 0.94f);
        private static readonly Color SlotBgReady = new Color(0.08f, 0.16f, 0.25f, 0.96f);
        private static readonly Color SlotBgCooldown = new Color(0.06f, 0.07f, 0.11f, 0.85f);
        private static readonly Color SlotBgActive = new Color(0.07f, 0.34f, 0.20f, 0.98f);
        private static readonly Color SlotBgAlert = new Color(0.38f, 0.22f, 0.04f, 0.98f);
        private static readonly Color NeonCyan = new Color(0.05f, 0.90f, 1.0f, 1f);
        private static readonly Color NeonMagenta = new Color(1.0f, 0.16f, 0.52f, 1f);
        private static readonly Color NeonGreen = new Color(0.15f, 1.0f, 0.53f, 1f);
        private static readonly Color NeonAmber = new Color(1.0f, 0.68f, 0.12f, 1f);
        private static readonly Color TextLight = new Color(0.92f, 0.96f, 1.0f, 1f);
        private static readonly Color TextMuted = new Color(0.62f, 0.72f, 0.84f, 1f);

        private readonly List<TacticalGoapAgent> _agents = new List<TacticalGoapAgent>();
        private readonly List<AgentSensors> _agentSensors = new List<AgentSensors>();
        private readonly List<HackTerminal> _terminals = new List<HackTerminal>();
        private readonly List<SecurityTurret> _turrets = new List<SecurityTurret>();
        private readonly List<LaserSecurityDoor> _doors = new List<LaserSecurityDoor>();
        private readonly List<SecurityCamera> _cameras = new List<SecurityCamera>();
        private readonly List<CyberVent> _vents = new List<CyberVent>();
        private readonly List<AgentCardUI> _agentCards = new List<AgentCardUI>();
        private readonly List<FloatingLabel> _agentLabels = new List<FloatingLabel>();
        private readonly List<FloatingLabel> _worldPromptLabels = new List<FloatingLabel>();
        private readonly StringBuilder _planSb = new StringBuilder(128);

        private IntruderController _intruder;
        private LevelManager _levelManager;
        private SectorBlueprint _currentBlueprint;
        private Action<AgentArchetype> _onSpawnUnit;
        private TacticalMinimapUI _minimap;
        private GoapSearchGraphUI _searchGraph;
        private BreachProtocolUI _breachUi;

        // Boss Bar UI
        private GameObject _bossBarRoot;
        private UnityEngine.UI.Text _bossBarTitle;
        private UnityEngine.UI.Image _bossShieldFill;
        private UnityEngine.UI.Image _bossHpFill;

        // AI Sandbox Lab UI
        private GameObject _aiLabPanel;
        private UnityEngine.UI.Slider _surviveSlider;
        private UnityEngine.UI.Slider _combatSlider;
        private UnityEngine.UI.Slider _investigateSlider;
        private UnityEngine.UI.Text _surviveValTxt;
        private UnityEngine.UI.Text _combatValTxt;
        private UnityEngine.UI.Text _investigateValTxt;
        private List<BenchmarkTierResult> _lastBenchResults;
        private UnityEngine.UI.Text _benchStatusText;
        private Camera _mainCam;
        private Font _font;
        private Canvas _canvas;
        private RectTransform _canvasRect;

        // Mission Banner UI
        private UnityEngine.UI.Text _missionHeader;
        private UnityEngine.UI.Text _missionDetails;
        private UnityEngine.UI.Image _extractionBadge;
        private UnityEngine.UI.Text _extractionBadgeText;

        // Bottom Netrunner Bar UI
        private UnityEngine.UI.Image _hpFill;
        private UnityEngine.UI.Text _hpText;
        private UnityEngine.UI.Image _energyFill;
        private UnityEngine.UI.Text _energyText;
        private AbilitySlotUI _dashSlot;
        private AbilitySlotUI _empSlot;
        private AbilitySlotUI _cloakSlot;
        private AbilitySlotUI _takedownSlot;
        private AbilitySlotUI _interactSlot;

        // Left GOAP Inspector UI
        private GameObject _inspectorPanel;
        private GameObject _inspectorShowBtn;
        private UnityEngine.UI.Text _autoWanderBtnText;
        private bool _inspectorVisible = true;

        // Benchmark Modal UI
        private GameObject _benchmarkModal;
        private UnityEngine.UI.Text _benchmarkBodyText;

        // End Screen Modal UI
        private GameObject _endModal;
        private UnityEngine.UI.Text _endTitleText;
        private UnityEngine.UI.Text _endRankText;
        private UnityEngine.UI.Text _endStatsText;
        private GameObject _nextSectorBtn;
        private UnityEngine.UI.Text _nextSectorBtnText;

        private GameObject _pingMarker;
        private Material _pingMarkerMat;
        private float _pingMarkerTimer;
        private float _textRefreshTimer;
        private const float TextRefreshInterval = 0.1f;
        private const float TextSupersample = 2f;

        public void Initialize(
            List<TacticalGoapAgent> agents,
            IntruderController intruder,
            LevelManager levelManager,
            List<HackTerminal> terminals,
            List<SecurityTurret> turrets,
            List<LaserSecurityDoor> doors = null,
            List<SecurityCamera> cameras = null,
            List<CyberVent> vents = null,
            SectorBlueprint blueprint = null,
            Action<AgentArchetype> onSpawnUnit = null)
        {
            _agents.Clear();
            _agentSensors.Clear();
            if (agents != null)
            {
                _agents.AddRange(agents);
                for (int i = 0; i < _agents.Count; i++)
                {
                    _agentSensors.Add(_agents[i] != null ? _agents[i].GetComponent<AgentSensors>() : null);
                }
            }
            _terminals.Clear();
            if (terminals != null) _terminals.AddRange(terminals);
            _turrets.Clear();
            if (turrets != null) _turrets.AddRange(turrets);
            _doors.Clear();
            if (doors != null) _doors.AddRange(doors);
            _cameras.Clear();
            if (cameras != null) _cameras.AddRange(cameras);
            _vents.Clear();
            if (vents != null) _vents.AddRange(vents);

            _intruder = intruder;
            _levelManager = levelManager;
            _currentBlueprint = blueprint;
            _onSpawnUnit = onSpawnUnit;
            _mainCam = Camera.main;
            _textRefreshTimer = 0f;

            EnsurePingMarker();
            EnsureEventSystem();
            EnsureCanvasBuilt();
            _canvas.enabled = true;
            RebuildInspectorAgentCards();
            EnsureFloatingLabelPools();
            ToggleInspector(GameSettings.ShowInspectorOnStart);

            _minimap?.PopulateSector(_currentBlueprint, _intruder, _levelManager, _agents, _terminals, _doors, _cameras, _vents);
            _searchGraph?.SetAgents(_agents);
            _searchGraph?.SetOpen(false);
            _breachUi?.Close();
            if (_aiLabPanel != null) _aiLabPanel.SetActive(false);

            if (_endModal != null) _endModal.SetActive(false);
        }

        public void RegisterDynamicAgent(TacticalGoapAgent agent)
        {
            if (agent == null || _agents.Contains(agent)) return;
            _agents.Add(agent);
            _agentSensors.Add(agent.GetComponent<AgentSensors>());
            RebuildInspectorAgentCards();
            EnsureFloatingLabelPools();
            _minimap?.AddDynamicAgent(agent);
            _searchGraph?.SetAgents(_agents);
        }

        public void SetHudVisible(bool visible)
        {
            if (_canvas != null) _canvas.enabled = visible;
            if (!visible)
            {
                _agents.Clear();
                _agentSensors.Clear();
                _terminals.Clear();
                _turrets.Clear();
                _doors.Clear();
                _cameras.Clear();
                _vents.Clear();
                _breachUi?.Close();
                _searchGraph?.SetOpen(false);
                if (_aiLabPanel != null) _aiLabPanel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_pingMarkerMat != null) Destroy(_pingMarkerMat);
        }

        private void Update()
        {
            if (_canvas == null || !_canvas.enabled) return;
            if (_pingMarkerTimer > 0f)
            {
                _pingMarkerTimer -= Time.deltaTime;
                if (_pingMarkerTimer <= 0f && _pingMarker != null) _pingMarker.SetActive(false);
            }

            Keyboard kb = Keyboard.current;
            bool playing = _levelManager != null && _levelManager.State == MatchState.Playing;
            bool breaching = _breachUi != null && _breachUi.IsOpen;

            if (kb != null && playing && !breaching)
            {
                if (kb.tabKey.wasPressedThisFrame) ToggleInspector(!_inspectorVisible);
                if (kb.mKey.wasPressedThisFrame) _minimap?.ToggleVisible();
                if (kb.hKey.wasPressedThisFrame) _searchGraph?.Toggle();
                if (kb.lKey.wasPressedThisFrame && _aiLabPanel != null) _aiLabPanel.SetActive(!_aiLabPanel.activeSelf);

                if (kb.rKey.wasPressedThisFrame)
                {
                    for (int i = 0; i < _terminals.Count; i++)
                    {
                        HackTerminal t = _terminals[i];
                        if (t != null && !t.IsHacked && t.IsPlayerInRange)
                        {
                            _breachUi?.Open(t, _intruder, _levelManager, _agents);
                            break;
                        }
                    }
                }
            }

            if (playing && !breaching)
            {
                HandleMousePing();
            }

            RefreshHudText();
            RefreshFloatingWorldLabels();
        }

        private void HandleMousePing()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit, 120f))
            {
                EmitPingAt(hit.point);
            }
        }

        private void EmitPingAt(Vector3 point)
        {
            Vector3 flatPoint = new Vector3(point.x, 0.06f, point.z);
            if (_pingMarker != null)
            {
                _pingMarker.transform.position = flatPoint;
                _pingMarker.SetActive(true);
                _pingMarkerTimer = 2.2f;
            }

            CyberpunkAudioSynth.Instance?.PlayPing();
            CyberpunkVFXManager.Instance?.SpawnShockwave(flatPoint, NeonAmber, 6.5f, 0.55f);

            for (int i = 0; i < _agentSensors.Count; i++)
            {
                if (_agents[i] == null || _agents[i].IsNeutralized || _agentSensors[i] == null) continue;
                _agentSensors[i].ReceiveAcousticPing(flatPoint);
            }
        }

        private void RefreshHudText()
        {
            if (_levelManager == null) return;

            if (_intruder != null)
            {
                float hpPct = Mathf.Clamp01(_intruder.Health / Mathf.Max(1f, _intruder.MaxHealth));
                _hpFill.rectTransform.anchorMax = new Vector2(hpPct, 1f);

                float enPct = Mathf.Clamp01(_intruder.Energy / Mathf.Max(1f, _intruder.MaxEnergy));
                _energyFill.rectTransform.anchorMax = new Vector2(enPct, 1f);

                _dashSlot.CooldownFill.rectTransform.anchorMax = new Vector2(1f - _intruder.DashCooldownNormalized, 1f);
                _empSlot.CooldownFill.rectTransform.anchorMax = new Vector2(1f - _intruder.EmpCooldownNormalized, 1f);
                _cloakSlot.CooldownFill.rectTransform.anchorMax = new Vector2(_intruder.IsCloaked ? enPct : 1f - _intruder.CloakCooldownNormalized, 1f);
                _interactSlot.CooldownFill.rectTransform.anchorMax = new Vector2(1f - _intruder.MineCooldownNormalized, 1f);
            }

            UpdateBossBar();

            if (_levelManager.State != MatchState.Playing && _endModal != null && !_endModal.activeSelf)
            {
                ShowEndScreen(_levelManager.State == MatchState.Victory);
            }

            _textRefreshTimer -= Time.deltaTime;
            if (_textRefreshTimer > 0f) return;
            _textRefreshTimer = TextRefreshInterval;

            int mins = Mathf.FloorToInt(_levelManager.ElapsedTime / 60f);
            int secs = Mathf.FloorToInt(_levelManager.ElapsedTime % 60f);
            string timeStr = GameSettings.MutatorSpeedrun
                ? string.Format("{0:00}:{1:00}.{2:000}", mins, secs, Mathf.FloorToInt((_levelManager.ElapsedTime * 1000f) % 1000f))
                : string.Format("{0:00}:{1:00}", mins, secs);

            if (_levelManager.IsEndlessMode)
            {
                _missionHeader.text = string.Format("ENDLESS WAVE {0:00}  //  TIME {1}", _levelManager.EndlessWave, timeStr);
            }
            else
            {
                float pb = GameSettings.MutatorSpeedrun ? GameSettings.GetBestTime(_levelManager.CurrentSector) : 0f;
                string pbTag = pb > 0f ? string.Format(" (PB {0:0.0}s)", pb) : string.Empty;
                _missionHeader.text = string.Format("SECTOR {0:00} / {1:00}  //  TIME {2}{3}",
                    _levelManager.CurrentSector, _levelManager.MaxSectors, timeStr, pbTag);
            }

            string mutTag = string.Empty;
            if (GameSettings.MutatorBlackout) mutTag += " [BLACKOUT]";
            if (GameSettings.MutatorGhostProtocol) mutTag += " [GHOST]";
            _missionDetails.text = string.Format("TERMINALS: {0} / {1}   |   DETECT: {2}   |   [LMB] PING{3}",
                _levelManager.HackedCount, _levelManager.TotalTerminals, _levelManager.TimesDetected, mutTag);

            bool unlocked = _levelManager.ExtractionUnlocked;
            _extractionBadge.color = unlocked ? new Color(0.08f, 0.36f, 0.2f, 0.95f) : new Color(0.32f, 0.10f, 0.14f, 0.95f);
            _extractionBadgeText.color = unlocked ? NeonGreen : NeonMagenta;
            _extractionBadgeText.text = unlocked ? "EXTRACTION OPEN — REACH GREEN PAD" : "EXTRACTION LOCKED — HACK ALL ORANGE TERMINALS";

            if (_intruder != null)
            {
                _hpText.text = string.Format("HP   {0:0} / {1:0}", _intruder.Health, _intruder.MaxHealth);
                _energyText.text = string.Format("NRG  {0:0} / {1:0}", _intruder.Energy, _intruder.MaxEnergy);

                UpdateSlotVisual(
                    _dashSlot,
                    _intruder.IsDashReady,
                    false,
                    _intruder.IsDashReady ? "READY" : string.Format("{0:0.0}s", _intruder.DashCooldownRemaining),
                    NeonCyan);

                string empStatus = _intruder.IsEmpReady
                    ? "READY (35 NRG)"
                    : (_intruder.EmpCooldownRemaining > 0f
                        ? string.Format("{0:0.0}s", _intruder.EmpCooldownRemaining)
                        : "LOW ENERGY");
                UpdateSlotVisual(_empSlot, _intruder.IsEmpReady, false, empStatus, NeonCyan);

                string cloakStatus = _intruder.IsCloaked
                    ? "ACTIVE"
                    : (_intruder.IsCloakReady
                        ? "READY"
                        : string.Format("{0:0.0}s", _intruder.CloakCooldownRemaining));
                UpdateSlotVisual(_cloakSlot, _intruder.IsCloakReady, _intruder.IsCloaked, cloakStatus, _intruder.IsCloaked ? NeonGreen : NeonCyan);

                bool hasTakedown = _intruder.TakedownCandidate != null;
                _takedownSlot.Background.color = hasTakedown ? SlotBgAlert : SlotBgCooldown;
                _takedownSlot.TopAccent.color = hasTakedown ? NeonAmber : TextMuted;
                _takedownSlot.CooldownFill.color = hasTakedown ? NeonAmber : new Color(0.3f, 0.35f, 0.42f, 0.5f);
                _takedownSlot.CooldownFill.rectTransform.anchorMax = new Vector2(hasTakedown ? 1f : 0f, 1f);
                _takedownSlot.TitleText.color = hasTakedown ? Color.white : TextLight;
                _takedownSlot.StatusText.color = hasTakedown ? NeonAmber : TextMuted;
                _takedownSlot.StatusText.text = hasTakedown ? "EXECUTE NOW!" : "BEHIND / EMP";

                string mineStatus = _intruder.IsMineReady
                    ? "READY (25 NRG)"
                    : (_intruder.MineCooldownRemaining > 0f
                        ? string.Format("{0:0.0}s", _intruder.MineCooldownRemaining)
                        : "LOW ENERGY");
                UpdateSlotVisual(_interactSlot, _intruder.IsMineReady, _intruder.ActiveMine != null, mineStatus, _intruder.ActiveMine != null ? NeonAmber : TextLight);

                if (_autoWanderBtnText != null)
                {
                    _autoWanderBtnText.text = _intruder.AutoWander ? "MANUAL WASD" : "AUTO-WANDER";
                }
            }

            if (_inspectorVisible)
            {
                for (int i = 0; i < _agentCards.Count; i++)
                {
                    AgentCardUI card = _agentCards[i];
                    TacticalGoapAgent agent = card.Agent;
                    if (agent == null) continue;

                    string arch = GetArchetypeShort(agent.Archetype);
                    string stateTag = agent.IsNeutralized ? " [OFFLINE]" : (agent.IsEmpStunned ? " [EMP]" : "");
                    card.Header.text = string.Format("{0} [{1}]{2}  |  HP:{3:0} SHD:{4:0} AMMO:{5}",
                        agent.AgentId, arch, stateTag, agent.Health, agent.Shield, agent.Ammo);

                    PlanResult plan = agent.LastPlan;
                    string goalName = plan != null && plan.Goal != null ? plan.Goal.Name : "None";
                    string actName = agent.CurrentAction != null ? agent.CurrentAction.Name : (agent.IsEmpStunned ? "EMP Stunned" : "Idle");
                    string metrics = plan != null ? string.Format("{0}n / {1:0.000}ms", plan.NodesExpanded, plan.ElapsedMilliseconds) : "-";
                    card.Status.text = string.Format("Goal: {0}  |  Act: {1}  ({2})", goalName, actName, metrics);

                    _planSb.Clear();
                    _planSb.Append("Plan: ");
                    if (agent.IsNeutralized)
                    {
                        _planSb.Append("NEUTRALIZED");
                    }
                    else
                    {
                        if (agent.CurrentAction != null) _planSb.Append("[").Append(agent.CurrentAction.Name).Append("]");
                        foreach (GoapAction queued in agent.RemainingPlan)
                        {
                            _planSb.Append(" -> ").Append(queued.Name);
                        }
                    }
                    card.PlanText.text = _planSb.ToString();
                }
            }
        }

        private void RefreshFloatingWorldLabels()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null || _canvasRect == null) return;

            for (int i = 0; i < _agentLabels.Count; i++)
            {
                FloatingLabel lbl = _agentLabels[i];
                if (i >= _agents.Count || _agents[i] == null)
                {
                    lbl.Rect.gameObject.SetActive(false);
                    continue;
                }

                TacticalGoapAgent agent = _agents[i];
                Vector3 worldPos = agent.transform.position + Vector3.up * (agent.IsNeutralized ? 0.9f : 1.95f);
                if (!TryWorldToCanvas(worldPos, out Vector2 canvasPos))
                {
                    lbl.Rect.gameObject.SetActive(false);
                    continue;
                }

                lbl.Rect.gameObject.SetActive(true);
                lbl.Rect.anchoredPosition = canvasPos;

                bool isTakedownTarget = _intruder != null && _intruder.TakedownCandidate == agent;
                if (agent.IsNeutralized)
                {
                    lbl.Background.color = new Color(0.15f, 0.16f, 0.2f, 0.78f);
                    lbl.Label.color = TextMuted;
                    lbl.Label.text = string.Format("{0} [NEUTRALIZED]", agent.AgentId);
                }
                else if (isTakedownTarget)
                {
                    lbl.Background.color = new Color(0.42f, 0.24f, 0.04f, 0.95f);
                    lbl.Label.color = NeonAmber;
                    lbl.Label.text = agent.Archetype == AgentArchetype.OmegaWardenBoss
                        ? string.Format("[F] BACKDOOR STRIKE ({0})", agent.AgentId)
                        : string.Format("[F] STEALTH TAKEDOWN ({0})", agent.AgentId);
                }
                else if (agent.IsEmpStunned)
                {
                    lbl.Background.color = new Color(0.04f, 0.24f, 0.42f, 0.92f);
                    lbl.Label.color = NeonCyan;
                    lbl.Label.text = string.Format("{0} [EMP STUNNED {1:0.0}s]", agent.AgentId, agent.EmpStunRemaining);
                }
                else
                {
                    string act = agent.CurrentAction != null ? agent.CurrentAction.Name : "Idle";
                    lbl.Background.color = BgDark;
                    lbl.Label.color = agent.CanSeeIntruder ? NeonMagenta : TextLight;
                    lbl.Label.text = string.Format("{0} [{1}]  {2}\nHP:{3:0}  SHD:{4:0}",
                        agent.AgentId, GetArchetypeShort(agent.Archetype), act, agent.Health, agent.Shield);
                }
            }

            int promptIdx = 0;
            for (int i = 0; i < _terminals.Count && promptIdx < _worldPromptLabels.Count; i++)
            {
                HackTerminal t = _terminals[i];
                if (t == null || t.IsHacked || (!t.IsPlayerInRange && t.ProgressNormalized <= 0.01f)) continue;

                if (TryWorldToCanvas(t.transform.position + Vector3.up * 1.65f, out Vector2 pos))
                {
                    FloatingLabel lbl = _worldPromptLabels[promptIdx++];
                    lbl.Rect.gameObject.SetActive(true);
                    lbl.Rect.anchoredPosition = pos;
                    lbl.Background.color = new Color(0.06f, 0.24f, 0.16f, 0.92f);
                    lbl.Label.color = NeonGreen;
                    int pct = Mathf.RoundToInt(t.ProgressNormalized * 100f);
                    lbl.Label.text = t.IsPlayerInRange
                        ? string.Format("HACK {0}%  |  [R] BREACH", pct)
                        : string.Format("HACKING TERMINAL {0}%", pct);
                }
            }

            for (int i = 0; i < _turrets.Count && promptIdx < _worldPromptLabels.Count; i++)
            {
                SecurityTurret turret = _turrets[i];
                if (turret == null) continue;

                bool showPrompt = turret.State != TurretState.AlliedHacked && (turret.IsPlayerInHackRange || turret.State == TurretState.EmpDisabled);
                if (!showPrompt) continue;

                if (TryWorldToCanvas(turret.transform.position + Vector3.up * 1.9f, out Vector2 pos))
                {
                    FloatingLabel lbl = _worldPromptLabels[promptIdx++];
                    lbl.Rect.gameObject.SetActive(true);
                    lbl.Rect.anchoredPosition = pos;

                    if (turret.IsPlayerInHackRange)
                    {
                        int pct = Mathf.RoundToInt(turret.HackProgressNormalized * 100f);
                        lbl.Background.color = new Color(0.08f, 0.25f, 0.20f, 0.94f);
                        lbl.Label.color = NeonGreen;
                        lbl.Label.text = pct > 0 ? string.Format("HACKING TURRET {0}%", pct) : "HOLD [E] TO HACK TURRET";
                    }
                    else
                    {
                        lbl.Background.color = new Color(0.05f, 0.22f, 0.36f, 0.9f);
                        lbl.Label.color = NeonCyan;
                        lbl.Label.text = "TURRET [EMP DISABLED]";
                    }
                }
            }

            for (int i = 0; i < _doors.Count && promptIdx < _worldPromptLabels.Count; i++)
            {
                LaserSecurityDoor door = _doors[i];
                if (door == null || door.IsOpen) continue;

                bool showPrompt = door.IsPlayerInHackRange || door.IsEmpDisabled;
                if (!showPrompt) continue;

                if (TryWorldToCanvas(door.transform.position + Vector3.up * 2.35f, out Vector2 pos))
                {
                    FloatingLabel lbl = _worldPromptLabels[promptIdx++];
                    lbl.Rect.gameObject.SetActive(true);
                    lbl.Rect.anchoredPosition = pos;

                    if (door.IsPlayerInHackRange)
                    {
                        int pct = Mathf.RoundToInt(door.HackProgressNormalized * 100f);
                        lbl.Background.color = new Color(0.08f, 0.25f, 0.20f, 0.94f);
                        lbl.Label.color = NeonGreen;
                        lbl.Label.text = pct > 0 ? string.Format("HACKING DOOR {0}%", pct) : "HOLD [E] HACK LASER DOOR";
                    }
                    else
                    {
                        lbl.Background.color = new Color(0.05f, 0.22f, 0.36f, 0.92f);
                        lbl.Label.color = NeonCyan;
                        lbl.Label.text = string.Format("DOOR [EMP DISABLED {0:0.0}s]", door.EmpRemaining);
                    }
                }
            }

            for (int i = 0; i < _cameras.Count && promptIdx < _worldPromptLabels.Count; i++)
            {
                SecurityCamera cam = _cameras[i];
                if (cam == null || cam.IsHacked) continue;
                if (!cam.IsPlayerInHackRange && !cam.IsEmpDisabled) continue;

                if (TryWorldToCanvas(cam.transform.position + Vector3.up * 2.65f, out Vector2 pos))
                {
                    FloatingLabel lbl = _worldPromptLabels[promptIdx++];
                    lbl.Rect.gameObject.SetActive(true);
                    lbl.Rect.anchoredPosition = pos;
                    if (cam.IsPlayerInHackRange)
                    {
                        int pct = Mathf.RoundToInt(cam.HackProgressNormalized * 100f);
                        lbl.Background.color = new Color(0.08f, 0.25f, 0.20f, 0.94f);
                        lbl.Label.color = NeonGreen;
                        lbl.Label.text = pct > 0 ? string.Format("HACKING CAM {0}%", pct) : "HOLD [E] HACK CAMERA";
                    }
                    else
                    {
                        lbl.Background.color = new Color(0.05f, 0.22f, 0.36f, 0.92f);
                        lbl.Label.color = NeonCyan;
                        lbl.Label.text = string.Format("CAM [EMP {0:0.0}s]", cam.EmpRemaining);
                    }
                }
            }

            for (int i = 0; i < _vents.Count && promptIdx < _worldPromptLabels.Count; i++)
            {
                CyberVent vent = _vents[i];
                if (vent == null || !vent.IsPlayerInRange) continue;

                if (TryWorldToCanvas(vent.transform.position + Vector3.up * 1.15f, out Vector2 pos))
                {
                    FloatingLabel lbl = _worldPromptLabels[promptIdx++];
                    lbl.Rect.gameObject.SetActive(true);
                    lbl.Rect.anchoredPosition = pos;
                    lbl.Background.color = new Color(0.04f, 0.20f, 0.32f, 0.92f);
                    lbl.Label.color = NeonCyan;
                    lbl.Label.text = vent.IsOnCooldown
                        ? string.Format("VENT COOLDOWN ({0:0.0}s)", vent.CooldownRemaining)
                        : "[V] ENTER CYBER-VENT";
                }
            }

            for (int i = promptIdx; i < _worldPromptLabels.Count; i++)
            {
                _worldPromptLabels[i].Rect.gameObject.SetActive(false);
            }
        }

        private void UpdateBossBar()
        {
            if (_bossBarRoot == null) return;

            TacticalGoapAgent boss = null;
            for (int i = 0; i < _agents.Count; i++)
            {
                TacticalGoapAgent ag = _agents[i];
                if (ag != null && !ag.IsNeutralized && ag.Archetype == AgentArchetype.OmegaWardenBoss)
                {
                    boss = ag;
                    break;
                }
            }

            if (boss == null)
            {
                _bossBarRoot.SetActive(false);
                return;
            }

            _bossBarRoot.SetActive(true);
            _bossBarTitle.text = boss.IsBossPhaseTwo
                ? string.Format("{0}  //  PHASE 2 OVERDRIVE", boss.AgentId)
                : string.Format("{0}  //  CITADEL WARDEN", boss.AgentId);
            _bossShieldFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(boss.Shield / Mathf.Max(1f, boss.MaxShield)), 1f);
            _bossHpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(boss.Health / Mathf.Max(1f, boss.MaxHealth)), 1f);
        }

        private bool TryWorldToCanvas(Vector3 worldPos, out Vector2 anchoredPos)
        {
            anchoredPos = Vector2.zero;
            Vector3 screenPos = _mainCam.WorldToScreenPoint(worldPos);
            if (screenPos.z <= 0f) return false;

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect,
                new Vector2(screenPos.x, screenPos.y),
                null,
                out anchoredPos);
        }

        private void ShowEndScreen(bool victory)
        {
            _endModal.SetActive(true);
            _endTitleText.text = _levelManager.IsEndlessMode
                ? (victory ? string.Format("ENDLESS WAVE {0:00} CLEARED", _levelManager.EndlessWave) : "ENDLESS RUN TERMINATED")
                : (victory ? "SECTOR CLEARED" : "MISSION FAILED");
            _endTitleText.color = victory ? NeonGreen : NeonMagenta;
            _endRankText.text = string.Format("RANK {0}", _levelManager.FinalRank);
            _endRankText.color = _levelManager.FinalRank == "S" ? NeonCyan : (victory ? NeonGreen : NeonMagenta);

            string medals = _levelManager.EarnedMedals.Count > 0
                ? string.Join(" · ", _levelManager.EarnedMedals)
                : "NONE";

            string endlessLine = _levelManager.IsEndlessMode
                ? string.Format("   |   RUN TOTAL: {0}", _levelManager.EndlessTotalScore)
                : string.Empty;

            _endStatsText.text = string.Format(
                "SCORE: {0}{6}\nTIME: {1:0.0}s   |   DETECTIONS: {2}   |   TAKEDOWNS: {3}\nTURRETS/CAMS/DOORS: {4}/{5}/{7}   |   BREACHES: {8}\nMEDALS: {9}",
                _levelManager.FinalScore,
                _levelManager.ElapsedTime,
                _levelManager.TimesDetected,
                _levelManager.TakedownsCount,
                _levelManager.TurretsHackedCount,
                _levelManager.CamerasHackedCount,
                endlessLine,
                _levelManager.DoorsHackedCount,
                _levelManager.BreachWinsCount,
                medals);

            _nextSectorBtn.SetActive(victory);
            if (victory)
            {
                _nextSectorBtnText.text = _levelManager.IsEndlessMode
                    ? "NEXT WAVE"
                    : (_levelManager.CurrentSector < _levelManager.MaxSectors ? "NEXT SECTOR" : "RESTART CAMPAIGN");
            }
        }

        private void RunBenchmarkAndShowModal()
        {
            _lastBenchResults = GoapBenchmarkRunner.RunSuite(new int[] { 5, 10, 25, 50 }, 50);
            _benchmarkBodyText.text =
                "Pure C# A* Planner Benchmark (50 ticks/agent across Guard, Drone & Heavy archetypes):\n\n" +
                GoapBenchmarkRunner.FormatCompactSummary(_lastBenchResults);
            if (_benchStatusText != null) _benchStatusText.text = "Ready to export CSV or JSON telemetry.";
            _benchmarkModal.SetActive(true);
        }

        private void ExportModalTelemetry(bool csv)
        {
            if (_lastBenchResults == null || _lastBenchResults.Count == 0)
            {
                _lastBenchResults = GoapBenchmarkRunner.RunSuite(new int[] { 5, 10, 25, 50 }, 50);
            }

            string payload = csv ? GoapBenchmarkRunner.ExportCsv(_lastBenchResults) : GoapBenchmarkRunner.ExportJson(_lastBenchResults);
            GUIUtility.systemCopyBuffer = payload;
            string savedMsg = "Copied " + (csv ? "CSV" : "JSON") + " to clipboard.";

#if !UNITY_WEBGL
            try
            {
                string fileName = csv ? "goap_benchmark.csv" : "goap_benchmark.json";
                string path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
                System.IO.File.WriteAllText(path, payload);
                savedMsg = (csv ? "CSV" : "JSON") + " copied & saved: " + path;
            }
            catch (Exception ex)
            {
                savedMsg = "Clipboard ok; file write failed: " + ex.Message;
            }
#endif
            if (_benchStatusText != null) _benchStatusText.text = savedMsg;
        }

        private void ToggleInspector(bool visible)
        {
            _inspectorVisible = visible;
            if (_inspectorPanel != null) _inspectorPanel.SetActive(visible);
            if (_inspectorShowBtn != null) _inspectorShowBtn.SetActive(!visible);
        }

        private void EnsurePingMarker()
        {
            if (_pingMarker != null) return;
            _pingMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _pingMarker.name = "AcousticPingMarker";
            _pingMarker.transform.localScale = new Vector3(1.4f, 0.05f, 1.4f);
            Destroy(_pingMarker.GetComponent<Collider>());
            _pingMarkerMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            _pingMarkerMat.color = NeonAmber;
            _pingMarkerMat.EnableKeyword("_EMISSION");
            _pingMarkerMat.SetColor("_EmissionColor", NeonAmber * 2.5f);
            _pingMarker.GetComponent<Renderer>().sharedMaterial = _pingMarkerMat;
            _pingMarker.SetActive(false);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        private void EnsureCanvasBuilt()
        {
            if (_canvas != null) return;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasObj = new GameObject("CyberpunkHUDCanvas");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.dynamicPixelsPerUnit = 2f;

            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            _canvasRect = canvasObj.GetComponent<RectTransform>();

            // Layer 0 container for world-space labels (drawn behind HUD panels)
            GameObject worldLayer = new GameObject("WorldOverlays");
            worldLayer.transform.SetParent(canvasObj.transform, false);
            RectTransform wlRect = worldLayer.AddComponent<RectTransform>();
            wlRect.anchorMin = Vector2.zero;
            wlRect.anchorMax = Vector2.one;
            wlRect.offsetMin = Vector2.zero;
            wlRect.offsetMax = Vector2.zero;

            BuildMissionBanner(canvasObj.transform);
            BuildBossBar(canvasObj.transform);
            BuildNetrunnerBar(canvasObj.transform);
            BuildInspectorPanel(canvasObj.transform);
            BuildAiLabPanel(canvasObj.transform);
            BuildBenchmarkModal(canvasObj.transform);
            BuildEndScreenModal(canvasObj.transform);

            _minimap = gameObject.AddComponent<TacticalMinimapUI>();
            _minimap.Build(canvasObj.transform, _font);

            _searchGraph = gameObject.AddComponent<GoapSearchGraphUI>();
            _searchGraph.Build(canvasObj.transform, _font);

            _breachUi = gameObject.AddComponent<BreachProtocolUI>();
            _breachUi.Build(canvasObj.transform, _font);
        }

        private void BuildBossBar(Transform parent)
        {
            _bossBarRoot = CreatePanel("BossBar", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(520f, 64f), BgDark, NeonMagenta);
            _bossBarTitle = CreateText("BossTitle", _bossBarRoot.transform, new Vector2(16f, -6f), new Vector2(488f, 22f), 14, FontStyle.Bold, NeonMagenta, TextAnchor.MiddleCenter);
            CreateFillBar(_bossBarRoot.transform, new Vector2(16f, -30f), new Vector2(488f, 11f), new Color(0.04f, 0.14f, 0.22f, 1f), NeonCyan, out _bossShieldFill, out UnityEngine.UI.Text _);
            CreateFillBar(_bossBarRoot.transform, new Vector2(16f, -44f), new Vector2(488f, 12f), new Color(0.24f, 0.05f, 0.12f, 1f), NeonMagenta, out _bossHpFill, out UnityEngine.UI.Text _);
            _bossBarRoot.SetActive(false);
        }

        private void BuildMissionBanner(Transform parent)
        {
            GameObject panel = CreatePanel("MissionBanner", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(560f, 128f), BgDark, NeonCyan);
            _missionHeader = CreateText("Header", panel.transform, new Vector2(16f, -12f), new Vector2(410f, 28f), 20, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
            CreateButton("PauseHudBtn", panel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(114f, 30f), "[ESC] PAUSE", BgCard, NeonAmber, () => _levelManager?.PauseGame());
            _missionDetails = CreateText("Details", panel.transform, new Vector2(16f, -44f), new Vector2(528f, 26f), 15, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft);

            GameObject badge = CreatePanel("ExtractionBadge", panel.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(-28f, 34f), new Color(0.3f, 0.1f, 0.14f, 0.95f), null);
            _extractionBadge = badge.GetComponent<UnityEngine.UI.Image>();
            _extractionBadgeText = CreateText("BadgeText", badge.transform, Vector2.zero, Vector2.zero, 14, FontStyle.Bold, NeonMagenta, TextAnchor.MiddleCenter, stretch: true);
        }

        private void BuildNetrunnerBar(Transform parent)
        {
            GameObject panel = CreatePanel("NetrunnerBar", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(920f, 154f), BgDark, NeonMagenta);

            // High-contrast HP & Energy Bars
            CreateFillBar(panel.transform, new Vector2(20f, -14f), new Vector2(432f, 30f), new Color(0.20f, 0.06f, 0.11f, 1f), new Color(0.84f, 0.10f, 0.36f, 1f), out _hpFill, out _hpText);
            CreateFillBar(panel.transform, new Vector2(468f, -14f), new Vector2(432f, 30f), new Color(0.04f, 0.13f, 0.20f, 1f), new Color(0.00f, 0.56f, 0.78f, 1f), out _energyFill, out _energyText);

            // 5 Spacious Ability Cards (168x88, 10px gap) with AI-generated skill icons
            _dashSlot = CreateAbilitySlot(panel.transform, 20f, "[SHIFT] DASH", "READY", NeonCyan, Resources.Load<Texture2D>("Art/icon_dash"));
            _empSlot = CreateAbilitySlot(panel.transform, 198f, "[Q] EMP", "READY (35 NRG)", NeonCyan, Resources.Load<Texture2D>("Art/icon_emp"));
            _cloakSlot = CreateAbilitySlot(panel.transform, 376f, "[C] CLOAK", "READY", NeonCyan, Resources.Load<Texture2D>("Art/icon_cloak"));
            _takedownSlot = CreateAbilitySlot(panel.transform, 554f, "[F] CUT", "BEHIND / EMP", NeonAmber, Resources.Load<Texture2D>("Art/icon_takedown"));
            _interactSlot = CreateAbilitySlot(panel.transform, 732f, "[G] EMP MINE", "READY (25 NRG)", TextLight, Resources.Load<Texture2D>("Art/icon_ping"));
        }

        private static void UpdateSlotVisual(AbilitySlotUI slot, bool isReady, bool isActive, string status, Color accentColor)
        {
            slot.Background.color = isActive ? SlotBgActive : (isReady ? SlotBgReady : SlotBgCooldown);
            slot.TopAccent.color = (isReady || isActive) ? accentColor : TextMuted;
            slot.CooldownFill.color = (isReady || isActive) ? accentColor : new Color(0.32f, 0.42f, 0.52f, 0.7f);
            if (slot.Icon != null)
            {
                slot.Icon.color = (isReady || isActive) ? Color.white : new Color(0.45f, 0.52f, 0.62f, 0.65f);
            }
            slot.TitleText.color = (isReady || isActive) ? Color.white : TextMuted;
            slot.StatusText.color = isActive ? NeonGreen : (isReady ? accentColor : TextMuted);
            slot.StatusText.text = status;
        }

        private void BuildInspectorPanel(Transform parent)
        {
            _inspectorShowBtn = CreateButton("ShowInspectorBtn", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(230f, 36f), "SHOW GOAP INSPECTOR [TAB]", BgDark, NeonCyan, () => ToggleInspector(true));
            _inspectorShowBtn.SetActive(false);

            _inspectorPanel = CreatePanel("GoapInspectorPanel", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(455f, 750f), BgDark, NeonCyan);
            CreateText("InspectorTitle", _inspectorPanel.transform, new Vector2(14f, -10f), new Vector2(320f, 28f), 18, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text = "GOAP A* LIVE INSPECTOR";

            CreateButton("HideBtn", _inspectorPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(92f, 28f), "HIDE [TAB]", BgCard, TextLight, () => ToggleInspector(false));

            GameObject autoBtn = CreateButton("AutoWanderBtn", _inspectorPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -46f), new Vector2(190f, 30f), "AUTO-WANDER", BgCard, NeonAmber, () =>
            {
                if (_intruder != null) _intruder.AutoWander = !_intruder.AutoWander;
            });
            _autoWanderBtnText = autoBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            CreateButton("BenchmarkBtn", _inspectorPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(214f, -46f), new Vector2(226f, 30f), "RUN A* BENCHMARK", new Color(0.08f, 0.24f, 0.30f, 1f), NeonCyan, RunBenchmarkAndShowModal);

            CreateButton("GraphBtn", _inspectorPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -82f), new Vector2(208f, 28f), "A* SEARCH TREE [H]", new Color(0.07f, 0.22f, 0.16f, 1f), NeonGreen, () => _searchGraph?.Toggle());
            CreateButton("AiLabBtn", _inspectorPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(232f, -82f), new Vector2(208f, 28f), "AI SANDBOX LAB [L]", new Color(0.24f, 0.12f, 0.22f, 1f), NeonMagenta, () =>
            {
                if (_aiLabPanel != null) _aiLabPanel.SetActive(!_aiLabPanel.activeSelf);
            });
        }

        private void RebuildInspectorAgentCards()
        {
            for (int i = 0; i < _agentCards.Count; i++)
            {
                if (_agentCards[i].Root != null) Destroy(_agentCards[i].Root);
            }
            _agentCards.Clear();

            float y = -118f;
            for (int i = 0; i < _agents.Count && i < 4; i++)
            {
                TacticalGoapAgent agent = _agents[i];
                if (agent == null) continue;

                GameObject cardObj = CreatePanel("Card_" + agent.AgentId, _inspectorPanel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-24f, 134f), BgCard, null);

                UnityEngine.UI.Text header = CreateText("Header", cardObj.transform, new Vector2(10f, -6f), new Vector2(410f, 22f), 14, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
                UnityEngine.UI.Text status = CreateText("Status", cardObj.transform, new Vector2(10f, -30f), new Vector2(410f, 22f), 13, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft);
                UnityEngine.UI.Text planText = CreateText("Plan", cardObj.transform, new Vector2(10f, -54f), new Vector2(410f, 36f), 12, FontStyle.Normal, NeonAmber, TextAnchor.UpperLeft);

                TacticalGoapAgent captured = agent;
                CreateButton("DmgBtn", cardObj.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 8f), new Vector2(124f, 26f), "-45 DMG", new Color(0.28f, 0.10f, 0.16f, 1f), TextLight, () => captured.ApplyDamage(45f));
                CreateButton("AmmoBtn", cardObj.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(142f, 8f), new Vector2(124f, 26f), "0 AMMO", new Color(0.24f, 0.18f, 0.08f, 1f), TextLight, () => captured.DrainAmmo());
                CreateButton("ReplanBtn", cardObj.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(274f, 8f), new Vector2(124f, 26f), "REPLAN", new Color(0.08f, 0.22f, 0.28f, 1f), TextLight, () => captured.ForceReplan());

                _agentCards.Add(new AgentCardUI { Root = cardObj, Header = header, Status = status, PlanText = planText, Agent = agent });
                y -= 142f;
            }
        }

        private void EnsureFloatingLabelPools()
        {
            Transform worldLayer = _canvas.transform.Find("WorldOverlays");
            while (_agentLabels.Count < _agents.Count)
            {
                _agentLabels.Add(CreateFloatingLabel("AgentLabel_" + _agentLabels.Count, worldLayer, new Vector2(210f, 40f), 12));
            }
            while (_worldPromptLabels.Count < 14)
            {
                _worldPromptLabels.Add(CreateFloatingLabel("PromptLabel_" + _worldPromptLabels.Count, worldLayer, new Vector2(236f, 28f), 12));
            }
        }

        private FloatingLabel CreateFloatingLabel(string name, Transform parent, Vector2 size, int fontSize)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.sizeDelta = size;

            UnityEngine.UI.Image bg = obj.AddComponent<UnityEngine.UI.Image>();
            bg.color = BgDark;
            bg.raycastTarget = false;

            UnityEngine.UI.Text text = CreateText("Txt", obj.transform, Vector2.zero, Vector2.zero, fontSize, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter, stretch: true);
            obj.SetActive(false);
            return new FloatingLabel { Rect = rect, Background = bg, Label = text };
        }

        private void BuildAiLabPanel(Transform parent)
        {
            _aiLabPanel = CreatePanel("AiSandboxLab", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -160f), new Vector2(420f, 340f), BgDark, NeonMagenta);
            CreateText("LabTitle", _aiLabPanel.transform, new Vector2(14f, -10f), new Vector2(290f, 26f), 16, FontStyle.Bold, NeonMagenta, TextAnchor.MiddleLeft).text = "AI SANDBOX LAB [L]";
            CreateButton("CloseLab", _aiLabPanel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(82f, 26f), "CLOSE", BgCard, TextLight, () => _aiLabPanel.SetActive(false));

            CreateText("SpawnHdr", _aiLabPanel.transform, new Vector2(14f, -44f), new Vector2(390f, 20f), 12, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft).text = "SPAWN LIVE UNIT INTO ARENA:";
            CreateButton("SpGuard", _aiLabPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -68f), new Vector2(92f, 30f), "+ GUARD", BgCard, NeonCyan, () => _onSpawnUnit?.Invoke(AgentArchetype.StandardGuard));
            CreateButton("SpDrone", _aiLabPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -68f), new Vector2(92f, 30f), "+ DRONE", BgCard, NeonAmber, () => _onSpawnUnit?.Invoke(AgentArchetype.DroneScout));
            CreateButton("SpHeavy", _aiLabPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(214f, -68f), new Vector2(92f, 30f), "+ HEAVY", BgCard, TextLight, () => _onSpawnUnit?.Invoke(AgentArchetype.HeavyEnforcer));
            CreateButton("SpBoss", _aiLabPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(314f, -68f), new Vector2(92f, 30f), "+ BOSS", new Color(0.30f, 0.08f, 0.20f, 1f), NeonMagenta, () => _onSpawnUnit?.Invoke(AgentArchetype.OmegaWardenBoss));

            CreateText("WeightsHdr", _aiLabPanel.transform, new Vector2(14f, -112f), new Vector2(390f, 20f), 12, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft).text = "LIVE GOAP GOAL PRIORITY WEIGHTS:";

            _surviveSlider = CreateLabSlider(_aiLabPanel.transform, -140f, "Survive", GoapWeightConfig.SurviveWeight, out _surviveValTxt, v =>
            {
                GoapWeightConfig.SurviveWeight = v;
                _surviveValTxt.text = v.ToString("0.0x");
            });
            _combatSlider = CreateLabSlider(_aiLabPanel.transform, -186f, "Combat/Alarm", GoapWeightConfig.CombatWeight, out _combatValTxt, v =>
            {
                GoapWeightConfig.CombatWeight = v;
                _combatValTxt.text = v.ToString("0.0x");
            });
            _investigateSlider = CreateLabSlider(_aiLabPanel.transform, -232f, "Investigate", GoapWeightConfig.InvestigateWeight, out _investigateValTxt, v =>
            {
                GoapWeightConfig.InvestigateWeight = v;
                _investigateValTxt.text = v.ToString("0.0x");
            });

            CreateButton("ResetWBtn", _aiLabPanel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 14f), new Vector2(188f, 34f), "RESET WEIGHTS", BgCard, TextLight, () =>
            {
                GoapWeightConfig.Reset();
                _surviveSlider.SetValueWithoutNotify(1f);
                _combatSlider.SetValueWithoutNotify(1f);
                _investigateSlider.SetValueWithoutNotify(1f);
                _surviveValTxt.text = "1.0x";
                _combatValTxt.text = "1.0x";
                _investigateValTxt.text = "1.0x";
                ReplanAllActiveAgents();
            });

            CreateButton("ReplanAllBtn", _aiLabPanel.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(188f, 34f), "REPLAN ALL AGENTS", new Color(0.08f, 0.28f, 0.22f, 1f), NeonGreen, ReplanAllActiveAgents);
            _aiLabPanel.SetActive(false);
        }

        private void ReplanAllActiveAgents()
        {
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i] != null && !_agents[i].IsNeutralized) _agents[i].ForceReplan();
            }
        }

        private UnityEngine.UI.Slider CreateLabSlider(Transform parent, float y, string label, float initialVal, out UnityEngine.UI.Text valTxt, UnityEngine.Events.UnityAction<float> onChanged)
        {
            CreateText("Lbl_" + label, parent, new Vector2(14f, y), new Vector2(124f, 28f), 13, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft).text = label;
            valTxt = CreateText("Val_" + label, parent, new Vector2(348f, y), new Vector2(58f, 28f), 13, FontStyle.Bold, NeonCyan, TextAnchor.MiddleRight);
            valTxt.text = initialVal.ToString("0.0x");

            GameObject root = new GameObject("Slider_" + label);
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(142f, y - 2f);
            rt.sizeDelta = new Vector2(196f, 24f);

            GameObject bg = new GameObject("Bg");
            bg.transform.SetParent(root.transform, false);
            RectTransform bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.3f);
            bgRt.anchorMax = new Vector2(1f, 0.7f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bg.AddComponent<UnityEngine.UI.Image>().color = new Color(0.04f, 0.10f, 0.16f, 1f);

            GameObject fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(root.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.3f);
            faRt.anchorMax = new Vector2(1f, 0.7f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fill.AddComponent<UnityEngine.UI.Image>().color = NeonCyan;

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(root.transform, false);
            RectTransform hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(14f, 22f);
            UnityEngine.UI.Image hImg = handle.AddComponent<UnityEngine.UI.Image>();
            hImg.color = Color.white;

            UnityEngine.UI.Slider s = root.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = fRt;
            s.handleRect = hRt;
            s.targetGraphic = hImg;
            s.minValue = 0.2f;
            s.maxValue = 2.5f;
            s.value = initialVal;
            s.onValueChanged.AddListener(onChanged);
            return s;
        }

        private void BuildBenchmarkModal(Transform parent)
        {
            _benchmarkModal = CreatePanel("BenchmarkModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 380f), new Color(0.03f, 0.05f, 0.10f, 0.96f), NeonCyan);
            CreateText("BenchTitle", _benchmarkModal.transform, new Vector2(20f, -14f), new Vector2(600f, 32f), 22, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text = "GOAP A* PLANNER — EMPIRICAL BENCHMARK SUITE";
            _benchmarkBodyText = CreateText("BenchBody", _benchmarkModal.transform, new Vector2(20f, -58f), new Vector2(740f, 200f), 16, FontStyle.Normal, TextLight, TextAnchor.UpperLeft);
            _benchStatusText = CreateText("BenchStatus", _benchmarkModal.transform, new Vector2(20f, -270f), new Vector2(740f, 30f), 13, FontStyle.Bold, NeonGreen, TextAnchor.MiddleLeft);
            CreateButton("ExportCsvBtn", _benchmarkModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-200f, 18f), new Vector2(180f, 38f), "EXPORT CSV", BgCard, NeonAmber, () => ExportModalTelemetry(true));
            CreateButton("ExportJsonBtn", _benchmarkModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(180f, 38f), "EXPORT JSON", BgCard, NeonGreen, () => ExportModalTelemetry(false));
            CreateButton("CloseBenchBtn", _benchmarkModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(200f, 18f), new Vector2(180f, 38f), "CLOSE", BgCard, NeonCyan, () => _benchmarkModal.SetActive(false));
            _benchmarkModal.SetActive(false);
        }

        private void BuildEndScreenModal(Transform parent)
        {
            _endModal = CreatePanel("EndScreenModal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 390f), new Color(0.03f, 0.05f, 0.10f, 0.96f), NeonGreen);
            _endTitleText = CreateText("EndTitle", _endModal.transform, new Vector2(20f, -20f), new Vector2(640f, 40f), 28, FontStyle.Bold, NeonGreen, TextAnchor.MiddleCenter);
            _endRankText = CreateText("EndRank", _endModal.transform, new Vector2(20f, -72f), new Vector2(640f, 54f), 42, FontStyle.Bold, NeonCyan, TextAnchor.MiddleCenter);
            _endStatsText = CreateText("EndStats", _endModal.transform, new Vector2(24f, -140f), new Vector2(632f, 140f), 16, FontStyle.Normal, TextLight, TextAnchor.MiddleCenter);

            CreateButton("MainMenuBtn", _endModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-210f, 26f), new Vector2(180f, 44f), "MAIN MENU", BgCard, NeonCyan, () => _levelManager?.ReturnToMainMenu());
            CreateButton("RetryBtn", _endModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(180f, 44f), "RETRY SECTOR", BgCard, TextLight, () => _levelManager?.RetrySector());
            _nextSectorBtn = CreateButton("NextBtn", _endModal.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(210f, 26f), new Vector2(180f, 44f), "NEXT SECTOR", new Color(0.08f, 0.30f, 0.18f, 1f), NeonGreen, () => _levelManager?.NextSector());
            _nextSectorBtnText = _nextSectorBtn.GetComponentInChildren<UnityEngine.UI.Text>();
            _endModal.SetActive(false);
        }

        private GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color bgColor, Color? accentColor)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = obj.AddComponent<UnityEngine.UI.Image>();
            img.color = bgColor;

            if (accentColor.HasValue)
            {
                GameObject accent = new GameObject("TopAccent");
                accent.transform.SetParent(obj.transform, false);
                RectTransform art = accent.AddComponent<RectTransform>();
                art.anchorMin = new Vector2(0f, 1f);
                art.anchorMax = new Vector2(1f, 1f);
                art.pivot = new Vector2(0.5f, 1f);
                art.anchoredPosition = Vector2.zero;
                art.sizeDelta = new Vector2(0f, 3f);
                UnityEngine.UI.Image aImg = accent.AddComponent<UnityEngine.UI.Image>();
                aImg.color = accentColor.Value;
                aImg.raycastTarget = false;
            }

            return obj;
        }

        private UnityEngine.UI.Text CreateText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor align, bool stretch = false)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();

            if (stretch)
            {
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchorMin = new Vector2(-0.5f, -0.5f);
                rt.anchorMax = new Vector2(1.5f, 1.5f);
                rt.offsetMin = new Vector2(6f * TextSupersample, 2f * TextSupersample);
                rt.offsetMax = new Vector2(-6f * TextSupersample, -2f * TextSupersample);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size * TextSupersample;
            }
            rt.localScale = new Vector3(1f / TextSupersample, 1f / TextSupersample, 1f);

            UnityEngine.UI.Text text = obj.AddComponent<UnityEngine.UI.Text>();
            text.font = _font;
            text.fontSize = Mathf.Clamp(Mathf.RoundToInt(fontSize * TextSupersample), 16, 140);
            text.fontStyle = style;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        private GameObject CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, string label, Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = obj.AddComponent<UnityEngine.UI.Image>();
            img.color = bgColor;

            UnityEngine.UI.Button btn = obj.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            UnityEngine.UI.Text txt = CreateText("Label", obj.transform, Vector2.zero, Vector2.zero, 13, FontStyle.Bold, textColor, TextAnchor.MiddleCenter, stretch: true);
            txt.text = label;
            return obj;
        }

        private void CreateFillBar(Transform parent, Vector2 pos, Vector2 size, Color trackColor, Color fillColor, out UnityEngine.UI.Image fillImg, out UnityEngine.UI.Text label)
        {
            GameObject track = new GameObject("BarTrack");
            track.transform.SetParent(parent, false);
            RectTransform rt = track.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            UnityEngine.UI.Image trackImg = track.AddComponent<UnityEngine.UI.Image>();
            trackImg.color = trackColor;
            trackImg.raycastTarget = false;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(track.transform, false);
            RectTransform frt = fill.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            fillImg = fill.AddComponent<UnityEngine.UI.Image>();
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;

            label = CreateText("BarLabel", track.transform, Vector2.zero, Vector2.zero, 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, stretch: true);
            AddTextShadow(label);
        }

        private AbilitySlotUI CreateAbilitySlot(Transform parent, float x, string title, string initialStatus, Color accentColor, Texture2D iconTex = null)
        {
            GameObject slot = CreatePanel("AbilitySlot_" + title, parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x, 14f), new Vector2(168f, 88f), SlotBgReady, accentColor);
            UnityEngine.UI.Image bg = slot.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = false;

            Transform topAccentTf = slot.transform.Find("TopAccent");
            UnityEngine.UI.Image topAccent = topAccentTf != null ? topAccentTf.GetComponent<UnityEngine.UI.Image>() : null;
            if (topAccent != null)
            {
                topAccent.rectTransform.sizeDelta = new Vector2(0f, 4f);
            }

            UnityEngine.UI.RawImage iconImg = null;
            float textX = 6f;
            float textW = 156f;
            TextAnchor align = TextAnchor.MiddleCenter;
            int titleSize = 15;
            if (iconTex != null)
            {
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(slot.transform, false);
                RectTransform irt = iconObj.AddComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 1f);
                irt.anchorMax = new Vector2(0f, 1f);
                irt.pivot = new Vector2(0f, 1f);
                irt.anchoredPosition = new Vector2(8f, -20f);
                irt.sizeDelta = new Vector2(44f, 44f);
                iconImg = iconObj.AddComponent<UnityEngine.UI.RawImage>();
                iconImg.texture = iconTex;
                iconImg.raycastTarget = false;

                textX = 58f;
                textW = 104f;
                align = TextAnchor.MiddleLeft;
                titleSize = 13;
            }

            UnityEngine.UI.Text titleTxt = CreateText("Title", slot.transform, new Vector2(textX, -12f), new Vector2(textW, 28f), titleSize, FontStyle.Bold, Color.white, align);
            titleTxt.text = title;
            AddTextShadow(titleTxt);

            UnityEngine.UI.Text statusTxt = CreateText("Status", slot.transform, new Vector2(textX, -42f), new Vector2(textW, 28f), 12, FontStyle.Bold, accentColor, align);
            statusTxt.text = initialStatus;
            AddTextShadow(statusTxt);

            GameObject cdTrack = new GameObject("CooldownTrack");
            cdTrack.transform.SetParent(slot.transform, false);
            RectTransform cdRt = cdTrack.AddComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0f, 0f);
            cdRt.anchorMax = new Vector2(1f, 0f);
            cdRt.pivot = new Vector2(0.5f, 0f);
            cdRt.anchoredPosition = Vector2.zero;
            cdRt.sizeDelta = new Vector2(0f, 6f);
            UnityEngine.UI.Image cdTrackImg = cdTrack.AddComponent<UnityEngine.UI.Image>();
            cdTrackImg.color = new Color(0.02f, 0.03f, 0.06f, 0.95f);
            cdTrackImg.raycastTarget = false;

            GameObject cdFillObj = new GameObject("CooldownFill");
            cdFillObj.transform.SetParent(cdTrack.transform, false);
            RectTransform fillRt = cdFillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image cdFill = cdFillObj.AddComponent<UnityEngine.UI.Image>();
            cdFill.color = accentColor;
            cdFill.raycastTarget = false;

            return new AbilitySlotUI
            {
                Background = bg,
                TopAccent = topAccent,
                CooldownFill = cdFill,
                Icon = iconImg,
                TitleText = titleTxt,
                StatusText = statusTxt
            };
        }

        private static void AddTextShadow(UnityEngine.UI.Text text)
        {
            UnityEngine.UI.Shadow shadow = text.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static string GetArchetypeShort(AgentArchetype arch)
        {
            switch (arch)
            {
                case AgentArchetype.DroneScout: return "DRONE";
                case AgentArchetype.HeavyEnforcer: return "HEAVY";
                case AgentArchetype.OmegaWardenBoss: return "BOSS";
                default: return "GUARD";
            }
        }
    }
}
