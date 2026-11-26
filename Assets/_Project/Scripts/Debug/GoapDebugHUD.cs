using System.Collections.Generic;
using System.Text;
using GoapSandbox.Agents;
using GoapSandbox.Gameplay;
using GoapSandbox.GOAP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.DebugTools
{
    /// <summary>
    /// Live runtime HUD: mission objectives, sector status, Victory/GameOver screens,
    /// and a collapsible GOAP A* Inspector for real-time debugging.
    /// </summary>
    public sealed class GoapDebugHUD : MonoBehaviour
    {
        private readonly List<TacticalGoapAgent> _agents = new List<TacticalGoapAgent>();
        private readonly List<HackTerminal> _terminals = new List<HackTerminal>();
        private IntruderController _intruder;
        private LevelManager _levelManager;
        private Camera _mainCam;
        private GameObject _pingMarker;
        private float _pingMarkerTimer;
        private bool _showAiInspector = true;

        public void Initialize(
            List<TacticalGoapAgent> agents,
            IntruderController intruder,
            LevelManager levelManager,
            List<HackTerminal> terminals)
        {
            _agents.Clear();
            _agents.AddRange(agents);
            _terminals.Clear();
            _terminals.AddRange(terminals);
            _intruder = intruder;
            _levelManager = levelManager;
            _mainCam = Camera.main;

            if (_pingMarker == null)
            {
                _pingMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _pingMarker.name = "AcousticPingMarker";
                _pingMarker.transform.localScale = new Vector3(1.4f, 0.05f, 1.4f);
                Destroy(_pingMarker.GetComponent<Collider>());
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mat.color = new Color(1f, 0.85f, 0.1f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.1f) * 2.5f);
                _pingMarker.GetComponent<Renderer>().material = mat;
                _pingMarker.SetActive(false);
            }
        }

        private void Update()
        {
            if (_pingMarkerTimer > 0f)
            {
                _pingMarkerTimer -= Time.deltaTime;
                if (_pingMarkerTimer <= 0f && _pingMarker != null)
                {
                    _pingMarker.SetActive(false);
                }
            }

            if (_levelManager != null && _levelManager.State == MatchState.Playing)
            {
                HandleMousePing();
            }
        }

        private void HandleMousePing()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            if (_showAiInspector && mousePos.x < 360f) return;

            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
                EmitPingAt(hit.point);
            }
        }

        private void EmitPingAt(Vector3 point)
        {
            Vector3 flatPoint = new Vector3(point.x, 0.05f, point.z);
            if (_pingMarker != null)
            {
                _pingMarker.transform.position = flatPoint;
                _pingMarker.SetActive(true);
                _pingMarkerTimer = 2.5f;
            }

            foreach (TacticalGoapAgent agent in _agents)
            {
                if (agent == null) continue;
                agent.GetComponent<AgentSensors>()?.ReceiveAcousticPing(flatPoint);
            }
        }

        private void OnGUI()
        {
            DrawWorldSpaceOverlays();
            DrawMissionBanner();
            DrawAiInspector();
            DrawEndScreenOverlay();
        }

        private void DrawWorldSpaceOverlays()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            // Floating GOAP state tags above every security agent
            foreach (TacticalGoapAgent agent in _agents)
            {
                if (agent == null) continue;
                Vector3 screenPos = _mainCam.WorldToScreenPoint(agent.transform.position + Vector3.up * 1.9f);
                if (screenPos.z <= 0f) continue;

                float guiY = Screen.height - screenPos.y;
                string actionName = agent.CurrentAction != null ? agent.CurrentAction.Name : "Idle";
                string goalName = agent.LastPlan?.Goal != null ? agent.LastPlan.Goal.Name : "-";

                Rect tagRect = new Rect(screenPos.x - 85f, guiY - 38f, 170f, 36f);
                GUI.Box(tagRect, $"{agent.AgentId}: {actionName}\nGoal: {goalName} | HP:{agent.Health:0} SHD:{agent.Shield:0}");
            }

            // Floating hack progress above active terminals
            foreach (HackTerminal terminal in _terminals)
            {
                if (terminal == null || terminal.IsHacked || terminal.ProgressNormalized <= 0.01f) continue;
                Vector3 screenPos = _mainCam.WorldToScreenPoint(terminal.transform.position + Vector3.up * 1.6f);
                if (screenPos.z <= 0f) continue;

                float guiY = Screen.height - screenPos.y;
                int pct = Mathf.RoundToInt(terminal.ProgressNormalized * 100f);
                GUI.Box(new Rect(screenPos.x - 55f, guiY - 24f, 110f, 24f), $"HACKING {pct}%");
            }
        }

        private void DrawMissionBanner()
        {
            if (_levelManager == null) return;

            float width = 420f;
            GUI.Box(new Rect(Screen.width - width - 12f, 12f, width, 115f), $"SECTOR {_levelManager.CurrentSector:00} / {_levelManager.MaxSectors:00} — INFILTRATION");
            GUILayout.BeginArea(new Rect(Screen.width - width - 2f, 38f, width - 20f, 85f));

            string extractText = _levelManager.ExtractionUnlocked ? "OPEN (Go to Green Pad)" : "LOCKED (Hack all Orange Terminals)";
            GUILayout.Label($"Terminals Hacked: {_levelManager.HackedCount} / {_levelManager.TotalTerminals}");
            GUILayout.Label($"Extraction: {extractText}");
            if (_intruder != null)
            {
                string dashStatus = _intruder.IsDashReady ? "READY" : $"{Mathf.CeilToInt(_intruder.DashCooldownNormalized * 100f)}%";
                GUILayout.Label($"HP: {_intruder.Health:0}/{_intruder.MaxHealth:0} | Dash (Shift): {dashStatus}");
                GUILayout.Label("WASD: Move | Shift: Dash | Hold E: Fast Hack | Click: Ping");
            }

            GUILayout.EndArea();
        }

        private void DrawAiInspector()
        {
            if (!_showAiInspector)
            {
                if (GUI.Button(new Rect(12, 12, 160, 28), "Show GOAP Inspector"))
                {
                    _showAiInspector = true;
                }
                return;
            }

            float panelHeight = Mathf.Min(Screen.height - 24f, 130f + _agents.Count * 118f);
            GUI.Box(new Rect(12, 12, 340, panelHeight), "GOAP AI — LIVE INSPECTOR");

            GUILayout.BeginArea(new Rect(22, 38, 320, panelHeight - 36f));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hide Inspector")) _showAiInspector = false;
            if (_intruder != null && GUILayout.Button(_intruder.AutoWander ? "Manual WASD" : "Auto-Wander"))
            {
                _intruder.AutoWander = !_intruder.AutoWander;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            foreach (TacticalGoapAgent agent in _agents)
            {
                if (agent == null) continue;

                GUILayout.BeginVertical("box");
                GUILayout.Label($"<b>{agent.AgentId}</b>  |  HP:{agent.Health:0}  SHD:{agent.Shield:0}  AMMO:{agent.Ammo}/{agent.MaxAmmo}");

                PlanResult plan = agent.LastPlan;
                string goalName = plan?.Goal != null ? plan.Goal.Name : "None";
                string actionName = agent.CurrentAction != null ? agent.CurrentAction.Name : "Idle";
                GUILayout.Label($"Goal: {goalName}  |  Action: {actionName}");

                if (plan != null)
                {
                    GUILayout.Label($"A*: {plan.NodesExpanded} nodes | {plan.ElapsedMilliseconds:0.000} ms");
                    var sb = new StringBuilder("Plan: ");
                    if (agent.CurrentAction != null) sb.Append($"[{agent.CurrentAction.Name}]");
                    foreach (GoapAction queued in agent.RemainingPlan)
                    {
                        sb.Append($" -> {queued.Name}");
                    }
                    GUILayout.Label(sb.ToString());
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("-45 Dmg")) agent.ApplyDamage(45f);
                if (GUILayout.Button("0 Ammo")) agent.DrainAmmo();
                if (GUILayout.Button("Replan")) agent.ForceReplan();
                GUILayout.EndHorizontal();

                GUILayout.EndVertical();
                GUILayout.Space(3);
            }

            GUILayout.EndArea();
        }

        private void DrawEndScreenOverlay()
        {
            if (_levelManager == null || _levelManager.State == MatchState.Playing) return;

            bool victory = _levelManager.State == MatchState.Victory;
            float w = 340f;
            float h = 150f;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.Box(box, victory ? "SECTOR CLEARED" : "MISSION FAILED");
            GUILayout.BeginArea(new Rect(box.x + 20f, box.y + 40f, w - 40f, h - 50f));

            GUILayout.Label(victory
                ? $"Sector {_levelManager.CurrentSector:00} data extracted successfully."
                : "Your cyber-intruder was neutralized by security.");

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Retry Sector"))
            {
                _levelManager.RetrySector();
            }
            if (victory && GUILayout.Button(_levelManager.CurrentSector < _levelManager.MaxSectors ? "Next Sector" : "Restart Campaign"))
            {
                _levelManager.NextSector();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
