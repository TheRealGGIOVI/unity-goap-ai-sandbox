using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.Gameplay;
using GoapSandbox.VFX;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoapSandbox.UI
{
    /// <summary>
    /// Fast directional Breach Protocol minigame [R] near an unhacked Data Terminal:
    /// enter a 4-key sequence (WASD / Arrows) for instant hack completion (+150 bonus score).
    /// </summary>
    public sealed class BreachProtocolUI : MonoBehaviour
    {
        private const int SequenceLength = 4;
        private const float TextSupersample = 2f;

        private GameObject _root;
        private readonly UnityEngine.UI.Image[] _slotBgs = new UnityEngine.UI.Image[SequenceLength];
        private readonly UnityEngine.UI.Text[] _slotLabels = new UnityEngine.UI.Text[SequenceLength];
        private UnityEngine.UI.Text _statusText;

        private readonly int[] _sequence = new int[SequenceLength]; // 0=Up, 1=Down, 2=Left, 3=Right
        private int _stepIndex;
        private float _errorFlashTimer;

        private HackTerminal _targetTerminal;
        private IntruderController _intruder;
        private LevelManager _levelManager;
        private IReadOnlyList<TacticalGoapAgent> _agents;

        private static readonly string[] Symbols = { "^ [W]", "v [S]", "< [A]", "> [D]" };
        private static readonly Color NeonCyan = new Color(0.05f, 0.90f, 1f, 1f);
        private static readonly Color NeonGreen = new Color(0.15f, 1f, 0.53f, 1f);
        private static readonly Color NeonMagenta = new Color(1f, 0.16f, 0.52f, 1f);

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform canvasTransform, Font font)
        {
            if (_root != null) return;

            _root = new GameObject("BreachProtocolOverlay");
            _root.transform.SetParent(canvasTransform, false);
            RectTransform rt = _root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            rt.sizeDelta = new Vector2(460f, 168f);

            UnityEngine.UI.Image bg = _root.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.03f, 0.05f, 0.10f, 0.96f);

            GameObject bar = new GameObject("TopAccent");
            bar.transform.SetParent(_root.transform, false);
            RectTransform brt = bar.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.sizeDelta = new Vector2(0f, 4f);
            UnityEngine.UI.Image bImg = bar.AddComponent<UnityEngine.UI.Image>();
            bImg.color = NeonCyan;
            bImg.raycastTarget = false;

            CreateText("Title", _root.transform, font, new Vector2(20f, -12f), new Vector2(420f, 26f), 16, NeonCyan, "BREACH PROTOCOL  //  ENTER CODE (ESC CANCEL)");

            for (int i = 0; i < SequenceLength; i++)
            {
                GameObject slot = new GameObject("Slot_" + i);
                slot.transform.SetParent(_root.transform, false);
                RectTransform srt = slot.AddComponent<RectTransform>();
                srt.anchorMin = new Vector2(0f, 1f);
                srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0f, 1f);
                srt.anchoredPosition = new Vector2(26f + i * 104f, -48f);
                srt.sizeDelta = new Vector2(92f, 68f);
                _slotBgs[i] = slot.AddComponent<UnityEngine.UI.Image>();
                _slotBgs[i].color = new Color(0.08f, 0.14f, 0.24f, 1f);
                _slotBgs[i].raycastTarget = false;

                _slotLabels[i] = CreateText("Txt", slot.transform, font, new Vector2(4f, -6f), new Vector2(84f, 56f), 18, Color.white, "");
            }

            _statusText = CreateText("Status", _root.transform, font, new Vector2(20f, -128f), new Vector2(420f, 24f), 13, new Color(0.72f, 0.82f, 0.92f, 1f), "INPUT SEQUENCE WITH WASD OR ARROW KEYS");
            _root.SetActive(false);
        }

        public void Open(
            HackTerminal terminal,
            IntruderController intruder,
            LevelManager levelManager,
            IReadOnlyList<TacticalGoapAgent> agents)
        {
            if (_root == null || terminal == null || terminal.IsHacked || intruder == null) return;

            _targetTerminal = terminal;
            _intruder = intruder;
            _levelManager = levelManager;
            _agents = agents;
            _stepIndex = 0;
            _errorFlashTimer = 0f;

            for (int i = 0; i < SequenceLength; i++)
            {
                _sequence[i] = Random.Range(0, 4);
            }

            _intruder.IsBreaching = true;
            _root.SetActive(true);
            RefreshSlots();
            CyberpunkAudioSynth.Instance?.PlayHackTick();
        }

        public void Close()
        {
            if (_intruder != null) _intruder.IsBreaching = false;
            if (_root != null) _root.SetActive(false);
            _targetTerminal = null;
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (!LevelManager.IsMatchActive || _targetTerminal == null || _targetTerminal.IsHacked)
            {
                Close();
                return;
            }

            if (_errorFlashTimer > 0f)
            {
                _errorFlashTimer -= Time.deltaTime;
                if (_errorFlashTimer <= 0f) RefreshSlots();
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            int inputDir = -1;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) inputDir = 0;
            else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) inputDir = 1;
            else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) inputDir = 2;
            else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) inputDir = 3;

            if (inputDir < 0) return;

            if (inputDir == _sequence[_stepIndex])
            {
                _stepIndex++;
                CyberpunkAudioSynth.Instance?.PlayHackTick();
                RefreshSlots();

                if (_stepIndex >= SequenceLength)
                {
                    _targetTerminal.CompleteInstantHack();
                    _levelManager?.RecordBreachSuccess();
                    Close();
                }
            }
            else
            {
                _stepIndex = 0;
                _errorFlashTimer = 0.25f;
                CyberpunkAudioSynth.Instance?.PlayAlert();
                AlertNearestGuard();
                RefreshSlots();
            }
        }

        private void AlertNearestGuard()
        {
            if (_agents == null || _intruder == null) return;
            TacticalGoapAgent nearest = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _agents.Count; i++)
            {
                TacticalGoapAgent ag = _agents[i];
                if (ag == null || ag.IsNeutralized) continue;
                float d = Vector3.Distance(ag.transform.position, _intruder.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = ag;
                }
            }
            if (nearest != null)
            {
                nearest.GetComponent<AgentSensors>()?.ReceiveAcousticPing(_intruder.transform.position);
                CyberpunkVFXManager.Instance?.SpawnShockwave(_intruder.transform.position, NeonMagenta, 4.5f, 0.4f);
            }
        }

        private void RefreshSlots()
        {
            bool err = _errorFlashTimer > 0f;
            for (int i = 0; i < SequenceLength; i++)
            {
                _slotLabels[i].text = Symbols[_sequence[i]];
                if (err)
                {
                    _slotBgs[i].color = new Color(0.45f, 0.08f, 0.14f, 1f);
                }
                else if (i < _stepIndex)
                {
                    _slotBgs[i].color = new Color(0.08f, 0.36f, 0.22f, 1f);
                    _slotLabels[i].color = NeonGreen;
                }
                else if (i == _stepIndex)
                {
                    _slotBgs[i].color = new Color(0.08f, 0.28f, 0.42f, 1f);
                    _slotLabels[i].color = NeonCyan;
                }
                else
                {
                    _slotBgs[i].color = new Color(0.08f, 0.12f, 0.20f, 1f);
                    _slotLabels[i].color = Color.white;
                }
            }
        }

        private static UnityEngine.UI.Text CreateText(string name, Transform parent, Font font, Vector2 pos, Vector2 size, int fontSize, Color color, string initialText)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size * TextSupersample;
            rt.localScale = new Vector3(1f / TextSupersample, 1f / TextSupersample, 1f);
            UnityEngine.UI.Text txt = obj.AddComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.fontSize = Mathf.Clamp(Mathf.RoundToInt(fontSize * TextSupersample), 16, 120);
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = initialText;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
