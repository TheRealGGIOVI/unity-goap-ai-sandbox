using System;
using System.Collections.Generic;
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
    /// AAA-styled Cyberpunk Pre-Game Main Menu & In-Game Pause Menu:
    /// 4-Sector Select with saved Ranks, Difficulty Selector, Interactive A* Benchmark Lab,
    /// Controls & AI Codex, Persistent Settings, and ESC Pause Overlay.
    /// </summary>
    public sealed class CyberpunkMenuController : MonoBehaviour
    {
        private enum MenuTab
        {
            Sectors,
            Benchmark,
            Codex,
            Settings
        }

        private sealed class SectorCardUI
        {
            public int Sector;
            public UnityEngine.UI.Text RankBadge;
            public UnityEngine.UI.Text BestScoreText;
        }

        private sealed class BenchmarkRowUI
        {
            public UnityEngine.UI.Text Label;
            public UnityEngine.UI.Image BarFill;
            public UnityEngine.UI.Text Metrics;
        }

        private static readonly Color BgRail = new Color(0.02f, 0.04f, 0.08f, 0.90f);
        private static readonly Color BgGlass = new Color(0.03f, 0.05f, 0.10f, 0.86f);
        private static readonly Color BgCard = new Color(0.06f, 0.10f, 0.17f, 0.94f);
        private static readonly Color BgBtnNormal = new Color(0.07f, 0.12f, 0.21f, 0.94f);
        private static readonly Color BgBtnHover = new Color(0.12f, 0.24f, 0.38f, 0.98f);
        private static readonly Color NeonCyan = new Color(0.05f, 0.90f, 1.0f, 1f);
        private static readonly Color NeonMagenta = new Color(1.0f, 0.16f, 0.52f, 1f);
        private static readonly Color NeonGreen = new Color(0.15f, 1.0f, 0.53f, 1f);
        private static readonly Color NeonAmber = new Color(1.0f, 0.68f, 0.12f, 1f);
        private static readonly Color TextLight = new Color(0.92f, 0.96f, 1.0f, 1f);
        private static readonly Color TextMuted = new Color(0.60f, 0.72f, 0.84f, 1f);
        private const float TextSupersample = 2f;

        private LevelManager _levelManager;
        private CyberpunkVFXManager _vfx;
        private Font _font;
        private Canvas _menuCanvas;

        // Main Menu Roots & Tabs
        private GameObject _mainMenuRoot;
        private UnityEngine.UI.Image _titlePulseLine;
        private GameObject _tabSectors;
        private GameObject _tabBenchmark;
        private GameObject _tabCodex;
        private GameObject _tabSettings;
        private UnityEngine.UI.Text _toastText;
        private float _toastTimer;

        // Difficulty, Mutators & Sector Cards
        private readonly UnityEngine.UI.Image[] _diffBtnBgs = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Image[] _mutBtnBgs = new UnityEngine.UI.Image[3];
        private UnityEngine.UI.Text _diffDescText;
        private readonly List<SectorCardUI> _sectorCards = new List<SectorCardUI>();
        private UnityEngine.UI.Text _endlessBestText;

        // Benchmark Lab
        private readonly List<BenchmarkRowUI> _benchRows = new List<BenchmarkRowUI>();
        private UnityEngine.UI.Text _benchSummaryText;
        private List<BenchmarkTierResult> _lastBenchResults;

        // Main Menu Settings Controls
        private UnityEngine.UI.Slider _sfxSlider;
        private UnityEngine.UI.Text _sfxValueText;
        private UnityEngine.UI.Text _ambientBtnText;
        private UnityEngine.UI.Text _bloomBtnText;
        private UnityEngine.UI.Text _shakeBtnText;
        private UnityEngine.UI.Text _inspectorBtnText;

        // Pause Menu UI
        private GameObject _pauseRoot;
        private GameObject _pauseMainSub;
        private GameObject _pauseSettingsSub;
        private GameObject _pauseCodexSub;
        private UnityEngine.UI.Text _pauseHeaderInfo;
        private UnityEngine.UI.Slider _pauseSfxSlider;
        private UnityEngine.UI.Text _pauseSfxValueText;
        private UnityEngine.UI.Text _pauseAmbientText;
        private UnityEngine.UI.Text _pauseBloomText;
        private UnityEngine.UI.Text _pauseShakeText;

        public void Initialize(LevelManager levelManager, CyberpunkVFXManager vfx)
        {
            _levelManager = levelManager;
            _vfx = vfx;

            EnsureEventSystem();
            EnsureCanvasBuilt();

            _levelManager.OnStateChanged -= HandleMatchStateChanged;
            _levelManager.OnStateChanged += HandleMatchStateChanged;

            SyncSettingsVisuals();
            RefreshSectorCards();
            ShowMainMenu();
        }

        private void OnDestroy()
        {
            if (_levelManager != null)
            {
                _levelManager.OnStateChanged -= HandleMatchStateChanged;
            }
        }

        public void ShowMainMenu()
        {
            if (_mainMenuRoot != null) _mainMenuRoot.SetActive(true);
            if (_pauseRoot != null) _pauseRoot.SetActive(false);
            SwitchTab(MenuTab.Sectors);
            RefreshSectorCards();
            SyncSettingsVisuals();
        }

        public void HideAllMenus()
        {
            if (_mainMenuRoot != null) _mainMenuRoot.SetActive(false);
            if (_pauseRoot != null) _pauseRoot.SetActive(false);
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastText != null) _toastText.text = "";
            }

            if (_titlePulseLine != null && _mainMenuRoot != null && _mainMenuRoot.activeSelf)
            {
                float alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.2f);
                _titlePulseLine.color = new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, alpha);
            }

            if (_levelManager != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_levelManager.State == MatchState.Playing)
                {
                    _levelManager.PauseGame();
                }
                else if (_levelManager.State == MatchState.Paused)
                {
                    _levelManager.ResumeGame();
                }
            }
        }

        private void HandleMatchStateChanged(MatchState state)
        {
            if (state == MatchState.MainMenu)
            {
                ShowMainMenu();
            }
            else if (state == MatchState.Paused)
            {
                if (_mainMenuRoot != null) _mainMenuRoot.SetActive(false);
                if (_pauseRoot != null)
                {
                    _pauseRoot.SetActive(true);
                    ShowPauseSubPanel(0);
                    SyncSettingsVisuals();
                    if (_pauseHeaderInfo != null && _levelManager != null)
                    {
                        _pauseHeaderInfo.text = string.Format("SECTOR {0:00}  //  TIME {1:0.0}s  //  TERMINALS {2}/{3}",
                            _levelManager.CurrentSector, _levelManager.ElapsedTime, _levelManager.HackedCount, _levelManager.TotalTerminals);
                    }
                }
            }
            else
            {
                HideAllMenus();
            }
        }

        private void SwitchTab(MenuTab tab)
        {
            if (_tabSectors != null) _tabSectors.SetActive(tab == MenuTab.Sectors);
            if (_tabBenchmark != null) _tabBenchmark.SetActive(tab == MenuTab.Benchmark);
            if (_tabCodex != null) _tabCodex.SetActive(tab == MenuTab.Codex);
            if (_tabSettings != null) _tabSettings.SetActive(tab == MenuTab.Settings);

            if (tab == MenuTab.Sectors) RefreshSectorCards();
            if (tab == MenuTab.Settings) SyncSettingsVisuals();
        }

        private void RefreshSectorCards()
        {
            for (int i = 0; i < _sectorCards.Count; i++)
            {
                SectorCardUI card = _sectorCards[i];
                string rank = GameSettings.GetBestRank(card.Sector);
                int score = GameSettings.GetBestScore(card.Sector);
                float bestTime = GameSettings.GetBestTime(card.Sector);

                card.RankBadge.text = rank;
                card.RankBadge.color = rank == "S" ? NeonCyan : (rank == "A" ? NeonGreen : (rank == "B" ? NeonAmber : (rank == "C" ? NeonMagenta : TextMuted)));
                card.BestScoreText.text = score > 0
                    ? (bestTime > 0f ? string.Format("BEST: {0} PTS   |   PB: {1:0.0}s", score, bestTime) : string.Format("BEST: {0} PTS", score))
                    : "NOT CLEARED";
            }

            if (_endlessBestText != null)
            {
                _endlessBestText.text = GameSettings.EndlessBestWave > 0
                    ? string.Format("ENDLESS RECORD: WAVE {0:00}  |  BEST SCORE: {1}", GameSettings.EndlessBestWave, GameSettings.EndlessBestScore)
                    : "ENDLESS RECORD: NO RUNS YET  —  BOSS SURGE EVERY 3 WAVES";
            }

            RefreshDifficultyVisuals();
            RefreshMutatorVisuals();
        }

        private void RefreshMutatorVisuals()
        {
            bool[] active = new bool[]
            {
                GameSettings.MutatorBlackout,
                GameSettings.MutatorGhostProtocol,
                GameSettings.MutatorSpeedrun
            };
            Color[] activeCols = new Color[]
            {
                new Color(0.10f, 0.28f, 0.42f, 1f),
                new Color(0.38f, 0.10f, 0.20f, 1f),
                new Color(0.10f, 0.32f, 0.20f, 1f)
            };
            for (int i = 0; i < _mutBtnBgs.Length; i++)
            {
                if (_mutBtnBgs[i] == null) continue;
                _mutBtnBgs[i].color = active[i] ? activeCols[i] : BgBtnNormal;
            }
        }

        private void RefreshDifficultyVisuals()
        {
            int active = (int)GameSettings.Difficulty;
            for (int i = 0; i < _diffBtnBgs.Length; i++)
            {
                if (_diffBtnBgs[i] == null) continue;
                _diffBtnBgs[i].color = i == active ? new Color(0.10f, 0.30f, 0.44f, 1f) : BgBtnNormal;
            }

            if (_diffDescText != null)
            {
                switch (GameSettings.Difficulty)
                {
                    case DifficultyLevel.Scout:
                        _diffDescText.text = "SCOUT: 0.72x Enemy DMG  |  0.85x Patrol Speed  |  0.55s Detection Grace";
                        _diffDescText.color = NeonGreen;
                        break;
                    case DifficultyLevel.Netrunner:
                        _diffDescText.text = "NETRUNNER: 1.28x Enemy DMG  |  1.15x Patrol Speed  |  0.22s Detection Grace";
                        _diffDescText.color = NeonMagenta;
                        break;
                    default:
                        _diffDescText.text = "OPERATIVE: 1.0x Standard Tactical Balance  |  0.35s Detection Grace";
                        _diffDescText.color = NeonCyan;
                        break;
                }
            }
        }

        private void SyncSettingsVisuals()
        {
            float vol = GameSettings.SfxVolume;
            bool amb = GameSettings.AmbientEnabled;
            int bloom = GameSettings.BloomPreset;
            bool shake = GameSettings.CameraShakeEnabled;
            bool insp = GameSettings.ShowInspectorOnStart;

            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(vol);
            if (_sfxValueText != null) _sfxValueText.text = string.Format("{0}%", Mathf.RoundToInt(vol * 100f));
            if (_ambientBtnText != null) _ambientBtnText.text = amb ? "AMBIENT SYNTH: ON" : "AMBIENT SYNTH: OFF";
            if (_bloomBtnText != null) _bloomBtnText.text = "URP BLOOM: " + (bloom == 0 ? "OFF" : (bloom == 2 ? "OVERDRIVE" : "NORMAL"));
            if (_shakeBtnText != null) _shakeBtnText.text = shake ? "CAMERA SHAKE: ON" : "CAMERA SHAKE: OFF";
            if (_inspectorBtnText != null) _inspectorBtnText.text = insp ? "AI INSPECTOR ON START: ON" : "AI INSPECTOR ON START: OFF";

            if (_pauseSfxSlider != null) _pauseSfxSlider.SetValueWithoutNotify(vol);
            if (_pauseSfxValueText != null) _pauseSfxValueText.text = string.Format("{0}%", Mathf.RoundToInt(vol * 100f));
            if (_pauseAmbientText != null) _pauseAmbientText.text = amb ? "AMBIENT SYNTH: ON" : "AMBIENT SYNTH: OFF";
            if (_pauseBloomText != null) _pauseBloomText.text = "URP BLOOM: " + (bloom == 0 ? "OFF" : (bloom == 2 ? "OVERDRIVE" : "NORMAL"));
            if (_pauseShakeText != null) _pauseShakeText.text = shake ? "CAMERA SHAKE: ON" : "CAMERA SHAKE: OFF";

            ApplyAudioAndVfx();
        }

        private void ApplyAudioAndVfx()
        {
            CyberpunkAudioSynth.Instance?.ApplySettings(GameSettings.SfxVolume, GameSettings.AmbientEnabled);
            _vfx?.ApplySettings(GameSettings.BloomPreset, GameSettings.CameraShakeEnabled);
        }

        private void RunMenuBenchmark()
        {
            List<BenchmarkTierResult> results = GoapBenchmarkRunner.RunSuite(new int[] { 5, 10, 25, 50 }, 50);
            _lastBenchResults = results;
            double maxThroughput = 1.0;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].PlansPerSecond > maxThroughput) maxThroughput = results[i].PlansPerSecond;
            }

            for (int i = 0; i < _benchRows.Count && i < results.Count; i++)
            {
                BenchmarkTierResult r = results[i];
                BenchmarkRowUI row = _benchRows[i];
                row.Label.text = string.Format("{0,2} AGENTS", r.AgentCount);
                float fill = Mathf.Clamp((float)(r.PlansPerSecond / maxThroughput), 0.12f, 1f);
                row.BarFill.rectTransform.anchorMax = new Vector2(fill, 1f);
                row.Metrics.text = string.Format("Avg {0:0.0000} ms  |  P95 {1:0.0000} ms  |  {2:0.0} nodes  |  {3:0} plans/s",
                    r.AvgMs, r.P95Ms, r.AvgNodesExpanded, r.PlansPerSecond);
            }

            if (_benchSummaryText != null)
            {
                _benchSummaryText.text = "STATUS: Binary Min-Heap A* verified. Ready to export CSV or JSON telemetry.";
                _benchSummaryText.color = NeonGreen;
            }
        }

        private void ExportMenuTelemetry(bool csv)
        {
            if (_lastBenchResults == null || _lastBenchResults.Count == 0)
            {
                RunMenuBenchmark();
            }

            string payload = csv ? GoapBenchmarkRunner.ExportCsv(_lastBenchResults) : GoapBenchmarkRunner.ExportJson(_lastBenchResults);
            GUIUtility.systemCopyBuffer = payload;
            string msg = "Copied " + (csv ? "CSV" : "JSON") + " benchmark telemetry to clipboard.";

#if !UNITY_WEBGL
            try
            {
                string fileName = csv ? "goap_benchmark.csv" : "goap_benchmark.json";
                string path = System.IO.Path.Combine(Application.persistentDataPath, fileName);
                System.IO.File.WriteAllText(path, payload);
                msg = (csv ? "CSV" : "JSON") + " saved to " + path + " (and copied to clipboard)";
            }
            catch (Exception ex)
            {
                msg = "Clipboard ok; save failed: " + ex.Message;
            }
#endif
            if (_benchSummaryText != null)
            {
                _benchSummaryText.text = msg;
                _benchSummaryText.color = NeonCyan;
            }
            ShowToast(msg);
        }

        private void ShowToast(string msg)
        {
            if (_toastText != null)
            {
                _toastText.text = msg;
                _toastTimer = 3.0f;
            }
        }

        private void ShowPauseSubPanel(int idx)
        {
            if (_pauseMainSub != null) _pauseMainSub.SetActive(idx == 0);
            if (_pauseSettingsSub != null) _pauseSettingsSub.SetActive(idx == 1);
            if (_pauseCodexSub != null) _pauseCodexSub.SetActive(idx == 2);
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
            if (_menuCanvas != null) return;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasObj = new GameObject("CyberpunkMenuCanvas");
            canvasObj.transform.SetParent(transform, false);
            _menuCanvas = canvasObj.AddComponent<Canvas>();
            _menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _menuCanvas.sortingOrder = 100;

            UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.dynamicPixelsPerUnit = 2f;

            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            BuildMainMenu(canvasObj.transform);
            BuildPauseMenu(canvasObj.transform);
        }

        private void BuildMainMenu(Transform parent)
        {
            _mainMenuRoot = new GameObject("MainMenuRoot");
            _mainMenuRoot.transform.SetParent(parent, false);
            RectTransform rootRt = _mainMenuRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Left Navigation Rail (660px) keeping live 3D arena visible on right!
            GameObject leftRail = CreatePanel("LeftRail", _mainMenuRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(660f, 0f), BgRail, null);

            GameObject leftEdgeGlow = new GameObject("RightBorderGlow");
            leftEdgeGlow.transform.SetParent(leftRail.transform, false);
            RectTransform glowRt = leftEdgeGlow.AddComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(1f, 0f);
            glowRt.anchorMax = new Vector2(1f, 1f);
            glowRt.pivot = new Vector2(1f, 0.5f);
            glowRt.sizeDelta = new Vector2(3f, 0f);
            UnityEngine.UI.Image glowImg = leftEdgeGlow.AddComponent<UnityEngine.UI.Image>();
            glowImg.color = new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, 0.65f);
            glowImg.raycastTarget = false;

            // Title Block
            CreateText("Eyebrow", leftRail.transform, new Vector2(48f, -54f), new Vector2(560f, 24f), 14, FontStyle.Bold, NeonAmber, TextAnchor.MiddleLeft).text =
                "// AUTONOMOUS TACTICAL AI ENGINE  ·  UNITY 6 URP";

            UnityEngine.UI.Text hero = CreateText("HeroTitle", leftRail.transform, new Vector2(46f, -84f), new Vector2(570f, 66f), 54, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
            hero.text = "NEON PROTOCOL";
            AddShadow(hero);

            UnityEngine.UI.Text sub = CreateText("Subtitle", leftRail.transform, new Vector2(48f, -152f), new Vector2(570f, 30f), 20, FontStyle.Bold, NeonMagenta, TextAnchor.MiddleLeft);
            sub.text = "GOAP A* INFILTRATION SANDBOX";
            AddShadow(sub);

            Texture2D heroTex = Resources.Load<Texture2D>("Art/menu_hero");
            if (heroTex != null)
            {
                GameObject heroObj = new GameObject("HeroBackdrop");
                heroObj.transform.SetParent(leftRail.transform, false);
                RectTransform hrt = heroObj.AddComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0f, 0f);
                hrt.anchorMax = new Vector2(1f, 0f);
                hrt.pivot = new Vector2(0.5f, 0f);
                hrt.anchoredPosition = new Vector2(0f, 84f);
                hrt.sizeDelta = new Vector2(-36f, 220f);

                UnityEngine.UI.RawImage heroImg = heroObj.AddComponent<UnityEngine.UI.RawImage>();
                heroImg.texture = heroTex;
                heroImg.uvRect = new Rect(0f, 0.08f, 1f, 0.84f);
                heroImg.color = new Color(0.85f, 0.95f, 1f, 0.30f);
                heroImg.raycastTarget = false;
                heroObj.transform.SetAsFirstSibling();
            }

            GameObject pulseLineObj = new GameObject("PulseLine");
            pulseLineObj.transform.SetParent(leftRail.transform, false);
            RectTransform plRt = pulseLineObj.AddComponent<RectTransform>();
            plRt.anchorMin = new Vector2(0f, 1f);
            plRt.anchorMax = new Vector2(0f, 1f);
            plRt.pivot = new Vector2(0f, 1f);
            plRt.anchoredPosition = new Vector2(48f, -190f);
            plRt.sizeDelta = new Vector2(540f, 3f);
            _titlePulseLine = pulseLineObj.AddComponent<UnityEngine.UI.Image>();
            _titlePulseLine.color = NeonCyan;
            _titlePulseLine.raycastTarget = false;

            CreateText("StatusPill", leftRail.transform, new Vector2(48f, -204f), new Vector2(560f, 26f), 13, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft).text =
                "● PLANNER: MIN-HEAP A*   |   5 SECTORS + ENDLESS   |   BOSS AI";

            // 7 Navigation Buttons
            float btnY = -248f;
            float btnStep = 66f;
            CreateCyberButton("BtnDeploy", leftRail.transform, new Vector2(48f, btnY), new Vector2(540f, 54f), "▶  DEPLOY MISSION (SECTOR 01)", NeonGreen, new Color(0.06f, 0.24f, 0.16f, 0.96f), new Color(0.10f, 0.36f, 0.24f, 1f), () => _levelManager?.StartSector(1), 17);
            CreateCyberButton("BtnSectors", leftRail.transform, new Vector2(48f, btnY - btnStep), new Vector2(540f, 54f), "◈  CAMPAIGN & MUTATORS (5 SECTORS)", NeonCyan, BgBtnNormal, BgBtnHover, () => SwitchTab(MenuTab.Sectors), 16);
            CreateCyberButton("BtnEndless", leftRail.transform, new Vector2(48f, btnY - btnStep * 2), new Vector2(540f, 54f), "∞  ENDLESS GRID MODE", NeonMagenta, new Color(0.18f, 0.06f, 0.16f, 0.94f), new Color(0.32f, 0.10f, 0.26f, 1f), () => _levelManager?.StartEndlessMode(), 16);
            CreateCyberButton("BtnBench", leftRail.transform, new Vector2(48f, btnY - btnStep * 3), new Vector2(540f, 54f), "⚡  A* BENCHMARK & TELEMETRY", NeonAmber, BgBtnNormal, BgBtnHover, () => SwitchTab(MenuTab.Benchmark), 16);
            CreateCyberButton("BtnCodex", leftRail.transform, new Vector2(48f, btnY - btnStep * 4), new Vector2(540f, 54f), "◉  CONTROLS & AI CODEX", NeonCyan, BgBtnNormal, BgBtnHover, () => SwitchTab(MenuTab.Codex), 16);
            CreateCyberButton("BtnSettings", leftRail.transform, new Vector2(48f, btnY - btnStep * 5), new Vector2(540f, 54f), "⚙  SETTINGS", NeonCyan, BgBtnNormal, BgBtnHover, () => SwitchTab(MenuTab.Settings), 16);
            CreateCyberButton("BtnExit", leftRail.transform, new Vector2(48f, btnY - btnStep * 6), new Vector2(540f, 50f), "✕  EXIT", NeonMagenta, new Color(0.18f, 0.06f, 0.10f, 0.92f), new Color(0.32f, 0.10f, 0.16f, 0.98f), () =>
            {
                Application.Quit();
                ShowToast("Session active in Unity Editor / WebGL — stop Play or close tab to exit.");
            }, 15);

            _toastText = CreateText("ToastText", leftRail.transform, new Vector2(48f, -722f), new Vector2(560f, 44f), 14, FontStyle.Bold, NeonAmber, TextAnchor.MiddleLeft);
            CreateText("FooterCredit", leftRail.transform, new Vector2(48f, -1010f), new Vector2(560f, 28f), 13, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft).text =
                "Giovanni Giove (GGIOVI)  ·  GOAP Tactical AI Sandbox  ·  BSc AI & Computing";

            // Right Content Showcase Area (anchored right, leaves live 3D arena shining behind!)
            GameObject rightHost = CreatePanel("RightShowcaseHost", _mainMenuRoot.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(705f, 0f), new Vector2(1160f, 880f), BgGlass, NeonCyan);

            _tabSectors = BuildSectorsTab(rightHost.transform);
            _tabBenchmark = BuildBenchmarkTab(rightHost.transform);
            _tabCodex = BuildCodexTab(rightHost.transform);
            _tabSettings = BuildSettingsTab(rightHost.transform);
        }

        private GameObject BuildSectorsTab(Transform parent)
        {
            GameObject root = CreateTabContainer("TabSectors", parent);

            CreateText("Heading", root.transform, new Vector2(32f, -20f), new Vector2(900f, 34f), 24, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text =
                "MISSION DOSSIER  //  SECTORS, DIFFICULTY & MUTATORS";

            // Difficulty Selector + Mutator Toggles Bar
            CreateText("DiffLabel", root.transform, new Vector2(32f, -68f), new Vector2(124f, 32f), 14, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft).text = "DIFFICULTY:";
            string[] diffNames = new string[] { "SCOUT", "OPERATIVE", "NETRUNNER" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                GameObject dBtn = CreateCyberButton("Diff_" + diffNames[i], root.transform, new Vector2(158f + i * 144f, -64f), new Vector2(136f, 38f), diffNames[i], i == 2 ? NeonMagenta : (i == 0 ? NeonGreen : NeonCyan), BgBtnNormal, BgBtnHover, () =>
                {
                    GameSettings.Difficulty = (DifficultyLevel)idx;
                    RefreshDifficultyVisuals();
                }, 13);
                _diffBtnBgs[i] = dBtn.GetComponent<UnityEngine.UI.Image>();
            }

            CreateText("MutLabel", root.transform, new Vector2(604f, -68f), new Vector2(102f, 32f), 14, FontStyle.Bold, NeonAmber, TextAnchor.MiddleLeft).text = "MUTATORS:";
            GameObject mut0 = CreateCyberButton("Mut_Blackout", root.transform, new Vector2(708f, -64f), new Vector2(132f, 38f), "BLACKOUT", NeonCyan, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.MutatorBlackout = !GameSettings.MutatorBlackout;
                RefreshMutatorVisuals();
            }, 12);
            GameObject mut1 = CreateCyberButton("Mut_Ghost", root.transform, new Vector2(848f, -64f), new Vector2(132f, 38f), "GHOST 1-HIT", NeonMagenta, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.MutatorGhostProtocol = !GameSettings.MutatorGhostProtocol;
                RefreshMutatorVisuals();
            }, 12);
            GameObject mut2 = CreateCyberButton("Mut_Speedrun", root.transform, new Vector2(988f, -64f), new Vector2(136f, 38f), "SPEEDRUN", NeonGreen, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.MutatorSpeedrun = !GameSettings.MutatorSpeedrun;
                RefreshMutatorVisuals();
            }, 12);
            _mutBtnBgs[0] = mut0.GetComponent<UnityEngine.UI.Image>();
            _mutBtnBgs[1] = mut1.GetComponent<UnityEngine.UI.Image>();
            _mutBtnBgs[2] = mut2.GetComponent<UnityEngine.UI.Image>();

            _diffDescText = CreateText("DiffDesc", root.transform, new Vector2(32f, -110f), new Vector2(1090f, 24f), 13, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);

            // 5 Campaign Sector Cards
            string[] titles = new string[]
            {
                "SECTOR 01  //  RECON GRID",
                "SECTOR 02  //  FIREWALL NEXUS",
                "SECTOR 03  //  CORE LOCKDOWN",
                "SECTOR 04  //  OMEGA VAULT",
                "SECTOR 05  //  OMEGA CITADEL (BOSS)"
            };
            string[] briefs = new string[]
            {
                "2 Guards · 1 Turret · 1 Camera · 1 Laser Door · Cyber-Vent shortcut · 2 Terminals",
                "2 Guards · 1 Drone Scout · 2 Turrets · 1 Camera · Firewall Laser Gate · 3 Terminals",
                "2 Guards · 1 Drone · 1 Heavy Enforcer · 3 Turrets · 2 Cameras · Twin Doors · 3 Terminals",
                "2 Guards · 2 Drones · 1 Heavy · 3 Turrets · 2 Cameras · Dual Vault Doors · 4 Terminals",
                "BOSS: OMEGA-WARDEN (Multi-Phase GOAP + Drone Summon) + 2 Guards · 2 Turrets · 2 Cameras"
            };
            Color[] accents = new Color[] { NeonCyan, NeonAmber, NeonMagenta, NeonGreen, NeonMagenta };

            _sectorCards.Clear();
            float cardY = -146f;
            for (int s = 0; s < 5; s++)
            {
                int sectorNum = s + 1;
                GameObject card = CreatePanel("SectorCard_" + sectorNum, root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, cardY), new Vector2(-64f, 100f), BgCard, accents[s]);

                CreateText("Title", card.transform, new Vector2(20f, -10f), new Vector2(720f, 26f), 18, FontStyle.Bold, accents[s], TextAnchor.MiddleLeft).text = titles[s];
                CreateText("Brief", card.transform, new Vector2(20f, -38f), new Vector2(730f, 26f), 13, FontStyle.Normal, TextLight, TextAnchor.MiddleLeft).text = briefs[s];

                UnityEngine.UI.Text bestScore = CreateText("BestScore", card.transform, new Vector2(20f, -68f), new Vector2(560f, 22f), 13, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);

                GameObject rankBox = CreatePanel("RankBox", card.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-196f, 0f), new Vector2(78f, 78f), BgRail, null);
                CreateText("RankCap", rankBox.transform, new Vector2(0f, -4f), new Vector2(78f, 16f), 10, FontStyle.Bold, TextMuted, TextAnchor.MiddleCenter).text = "RANK";
                UnityEngine.UI.Text rankVal = CreateText("RankVal", rankBox.transform, new Vector2(0f, -22f), new Vector2(78f, 48f), 32, FontStyle.Bold, NeonCyan, TextAnchor.MiddleCenter);

                CreateCyberButton("LaunchBtn", card.transform, new Vector2(912f, -24f), new Vector2(162f, 52f), "LAUNCH ▶", accents[s], new Color(0.08f, 0.22f, 0.30f, 1f), BgBtnHover, () => _levelManager?.StartSector(sectorNum), 15);

                _sectorCards.Add(new SectorCardUI { Sector = sectorNum, RankBadge = rankVal, BestScoreText = bestScore });
                cardY -= 110f;
            }

            // Endless Grid Launch Card
            GameObject endlessCard = CreatePanel("EndlessCard", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, cardY), new Vector2(-64f, 140f), new Color(0.10f, 0.06f, 0.16f, 0.95f), NeonAmber);
            CreateText("EndlessTitle", endlessCard.transform, new Vector2(20f, -14f), new Vector2(740f, 30f), 21, FontStyle.Bold, NeonAmber, TextAnchor.MiddleLeft).text =
                "∞  ENDLESS GRID  //  PROCEDURAL INFINITE INFILTRATION";
            CreateText("EndlessDesc", endlessCard.transform, new Vector2(20f, -48f), new Vector2(760f, 42f), 14, FontStyle.Normal, TextLight, TextAnchor.UpperLeft).text =
                "Random architectural templates every wave with escalating Drone Scouts, Heavy Enforcers, Turrets & Cameras. Boss Surge triggers every 3rd wave!";
            _endlessBestText = CreateText("EndlessRecord", endlessCard.transform, new Vector2(20f, -98f), new Vector2(740f, 26f), 14, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
            CreateCyberButton("EndlessLaunchBtn", endlessCard.transform, new Vector2(886f, -40f), new Vector2(188f, 60f), "ENTER GRID ∞", NeonAmber, new Color(0.28f, 0.16f, 0.04f, 1f), new Color(0.42f, 0.24f, 0.06f, 1f), () => _levelManager?.StartEndlessMode(), 16);

            return root;
        }

        private GameObject BuildBenchmarkTab(Transform parent)
        {
            GameObject root = CreateTabContainer("TabBenchmark", parent);

            CreateText("Heading", root.transform, new Vector2(32f, -24f), new Vector2(950f, 36f), 26, FontStyle.Bold, NeonAmber, TextAnchor.MiddleLeft).text =
                "GOAP A* BENCHMARK LAB  //  EMPIRICAL SCALING";
            CreateText("Desc", root.transform, new Vector2(32f, -68f), new Vector2(1060f, 44f), 15, FontStyle.Normal, TextLight, TextAnchor.UpperLeft).text =
                "Executes the pure C# Forward A* Planner (Binary Min-Heap) across 50 planning ticks per agent using mixed StandardGuard, DroneScout, and HeavyEnforcer world-state snapshots.";

            CreateCyberButton("RunBenchBtn", root.transform, new Vector2(32f, -126f), new Vector2(460f, 54f), "⚡  RUN LIVE A* BENCHMARK (5 / 10 / 25 / 50)", NeonAmber, new Color(0.24f, 0.16f, 0.04f, 1f), new Color(0.38f, 0.24f, 0.06f, 1f), RunMenuBenchmark, 16);
            CreateCyberButton("ExportCsvBtn", root.transform, new Vector2(512f, -126f), new Vector2(260f, 54f), "⬇  EXPORT CSV", NeonCyan, BgBtnNormal, BgBtnHover, () => ExportMenuTelemetry(true), 15);
            CreateCyberButton("ExportJsonBtn", root.transform, new Vector2(788f, -126f), new Vector2(260f, 54f), "⬇  EXPORT JSON", NeonGreen, BgBtnNormal, BgBtnHover, () => ExportMenuTelemetry(false), 15);

            _benchRows.Clear();
            float y = -210f;
            int[] tiers = new int[] { 5, 10, 25, 50 };
            for (int i = 0; i < tiers.Length; i++)
            {
                GameObject row = CreatePanel("BenchRow_" + tiers[i], root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-64f, 118f), BgCard, null);
                UnityEngine.UI.Text lbl = CreateText("TierLbl", row.transform, new Vector2(20f, -14f), new Vector2(220f, 30f), 20, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
                lbl.text = string.Format("{0,2} AGENTS", tiers[i]);

                UnityEngine.UI.Text metrics = CreateText("Metrics", row.transform, new Vector2(250f, -14f), new Vector2(810f, 30f), 16, FontStyle.Bold, TextLight, TextAnchor.MiddleRight);
                metrics.text = "Click RUN LIVE A* BENCHMARK to measure hardware latency";

                CreateFillBar(row.transform, new Vector2(20f, -60f), new Vector2(1056f, 32f), new Color(0.03f, 0.08f, 0.14f, 1f), NeonCyan, out UnityEngine.UI.Image fill);
                fill.rectTransform.anchorMax = new Vector2(0f, 1f);

                _benchRows.Add(new BenchmarkRowUI { Label = lbl, BarFill = fill, Metrics = metrics });
                y -= 134f;
            }

            _benchSummaryText = CreateText("Summary", root.transform, new Vector2(32f, -760f), new Vector2(1080f, 36f), 15, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);
            _benchSummaryText.text = "Ready to benchmark on current CPU / runtime.";

            return root;
        }

        private GameObject BuildCodexTab(Transform parent)
        {
            GameObject root = CreateTabContainer("TabCodex", parent);
            CreateText("Heading", root.transform, new Vector2(32f, -24f), new Vector2(950f, 36f), 26, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text =
                "CONTROLS & AI ARCHITECTURE CODEX";

            PopulateCodexContent(root.transform, 1080f);
            return root;
        }

        private void PopulateCodexContent(Transform container, float totalWidth)
        {
            float colW = (totalWidth - 88f) * 0.5f;

            GameObject leftCol = CreatePanel("ControlsCard", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -84f), new Vector2(colW, 690f), BgCard, NeonMagenta);
            CreateText("ColTitle", leftCol.transform, new Vector2(20f, -16f), new Vector2(colW - 40f, 32f), 20, FontStyle.Bold, NeonMagenta, TextAnchor.MiddleLeft).text = "NETRUNNER FIELD CONTROLS";

            string[] iconKeys = { "Art/icon_dash", "Art/icon_emp", "Art/icon_cloak", "Art/icon_takedown", "Art/icon_ping" };
            string[] iconTags = { "SHIFT:DASH", "Q:EMP", "C:CLOAK", "F:CUT", "LMB:PING" };
            float slotStep = (colW - 40f) / 5f;
            for (int i = 0; i < iconKeys.Length; i++)
            {
                float bx = 20f + i * slotStep;
                Texture2D tex = Resources.Load<Texture2D>(iconKeys[i]);
                if (tex != null)
                {
                    GameObject iconObj = new GameObject("CodexIcon_" + i);
                    iconObj.transform.SetParent(leftCol.transform, false);
                    RectTransform irt = iconObj.AddComponent<RectTransform>();
                    irt.anchorMin = new Vector2(0f, 1f);
                    irt.anchorMax = new Vector2(0f, 1f);
                    irt.pivot = new Vector2(0f, 1f);
                    irt.anchoredPosition = new Vector2(bx + (slotStep - 44f) * 0.5f, -56f);
                    irt.sizeDelta = new Vector2(44f, 44f);
                    UnityEngine.UI.RawImage rimg = iconObj.AddComponent<UnityEngine.UI.RawImage>();
                    rimg.texture = tex;
                    rimg.raycastTarget = false;
                }
                CreateText("CodexLbl_" + i, leftCol.transform, new Vector2(bx, -104f), new Vector2(slotStep, 20f), 11, FontStyle.Bold, NeonCyan, TextAnchor.MiddleCenter).text = iconTags[i];
            }

            CreateText("Body", leftCol.transform, new Vector2(20f, -138f), new Vector2(colW - 40f, 530f), 14, FontStyle.Normal, TextLight, TextAnchor.UpperLeft).text =
                "WASD / ARROWS  —  Move Cyber-Intruder\n" +
                "LEFT SHIFT  —  Cyber-Dash burst (2.0s cooldown)\n" +
                "Q  —  EMP Blast (35 NRG): Stuns Units, Turrets, Cameras & Laser Doors\n" +
                "C  —  Optical Cloak: Holographic stealth (hides from vision cones)\n" +
                "F  —  Stealth Takedown / EMP'd Boss Backdoor Strike (-120 HP)\n" +
                "G  —  Deploy EMP Decoy Mine (25 NRG): Lures & stuns patrolling units\n" +
                "HOLD E  —  Hack Terminals, Flip Turrets, Disable Cameras & Doors\n" +
                "R (NEAR TERMINAL)  —  Breach Protocol 4-Key Instant Hack (+150 PTS)\n" +
                "V (ON VENT)  —  Teleport through paired Cyber-Vent grate\n" +
                "LEFT CLICK (ARENA)  —  Acoustic Decoy Ping  |  [M] Radar\n" +
                "TAB  —  Inspector  |  [H] Live A* Graph  |  [L] AI Lab  |  [ESC] Pause";

            GameObject rightCol = CreatePanel("CodexCard", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f + colW, -84f), new Vector2(colW, 690f), BgCard, NeonCyan);
            CreateText("ColTitle", rightCol.transform, new Vector2(20f, -16f), new Vector2(colW - 40f, 32f), 20, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text = "GOAP AI & SECURITY UNITS";
            CreateText("Body", rightCol.transform, new Vector2(20f, -62f), new Vector2(colW - 40f, 600f), 14, FontStyle.Normal, TextLight, TextAnchor.UpperLeft).text =
                "FORWARD A* PLANNER (MIN-HEAP) & LIVE SEARCH GRAPH [H]\n" +
                "Agents synthesize minimum-cost plans from WorldState beliefs. Inspect expanded SearchTrace nodes & tune goal weights in real time via AI Lab [L].\n\n" +
                "STANDARD GUARD & HEAVY ENFORCER\n" +
                "Guards sweep cover & radio allies; Heavy Enforcers must TakeCover before recharging.\n\n" +
                "CYBER-DRONE SCOUT & SECURITY CAMERAS\n" +
                "Drones & sweeping wall Cameras dispatch sector alerts (hackable via [E] or EMP [Q]).\n\n" +
                "OMEGA-WARDEN BOSS [SECTOR 05 & WAVE 3x]\n" +
                "Multi-phase GOAP Boss: below 55% HP or 0 Shield enters Phase 2 Overdrive, plans DeployReinforcements -> SummonScoutDrones, and is vulnerable to EMP + [F] Backdoor Strike!";
        }

        private GameObject BuildSettingsTab(Transform parent)
        {
            GameObject root = CreateTabContainer("TabSettings", parent);
            CreateText("Heading", root.transform, new Vector2(32f, -24f), new Vector2(950f, 36f), 26, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text =
                "SYSTEM SETTINGS  //  AUDIO, VISUALS & PROGRESSION";

            GameObject card = CreatePanel("SettingsCard", root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(-64f, 660f), BgCard, NeonCyan);

            CreateText("SfxLbl", card.transform, new Vector2(30f, -34f), new Vector2(260f, 32f), 18, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft).text = "SFX MASTER VOLUME";
            _sfxSlider = CreateSlider("SfxSlider", card.transform, new Vector2(310f, -38f), new Vector2(430f, 26f), val =>
            {
                GameSettings.SfxVolume = val;
                SyncSettingsVisuals();
            });
            _sfxValueText = CreateText("SfxVal", card.transform, new Vector2(760f, -34f), new Vector2(80f, 32f), 18, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);
            CreateCyberButton("TestSfxBtn", card.transform, new Vector2(860f, -26f), new Vector2(190f, 46f), "🔊 TEST SFX", NeonCyan, BgBtnNormal, BgBtnHover, () => CyberpunkAudioSynth.Instance?.PlayExtractionOpen(), 15);

            _ambientBtnText = CreateCyberButton("AmbientBtn", card.transform, new Vector2(30f, -104f), new Vector2(490f, 56f), "AMBIENT SYNTH: ON", NeonCyan, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.AmbientEnabled = !GameSettings.AmbientEnabled;
                SyncSettingsVisuals();
            }, 16).GetComponentInChildren<UnityEngine.UI.Text>();

            _bloomBtnText = CreateCyberButton("BloomBtn", card.transform, new Vector2(550f, -104f), new Vector2(500f, 56f), "URP BLOOM: NORMAL", NeonAmber, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.BloomPreset = (GameSettings.BloomPreset + 1) % 3;
                SyncSettingsVisuals();
            }, 16).GetComponentInChildren<UnityEngine.UI.Text>();

            _shakeBtnText = CreateCyberButton("ShakeBtn", card.transform, new Vector2(30f, -184f), new Vector2(490f, 56f), "CAMERA SHAKE: ON", NeonCyan, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.CameraShakeEnabled = !GameSettings.CameraShakeEnabled;
                SyncSettingsVisuals();
            }, 16).GetComponentInChildren<UnityEngine.UI.Text>();

            _inspectorBtnText = CreateCyberButton("InspectorBtn", card.transform, new Vector2(550f, -184f), new Vector2(500f, 56f), "AI INSPECTOR ON START: ON", NeonGreen, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.ShowInspectorOnStart = !GameSettings.ShowInspectorOnStart;
                SyncSettingsVisuals();
            }, 16).GetComponentInChildren<UnityEngine.UI.Text>();

            CreateCyberButton("ResetProgBtn", card.transform, new Vector2(30f, -290f), new Vector2(490f, 56f), "🗑  RESET SAVED RANKS & SCORES", NeonMagenta, new Color(0.24f, 0.08f, 0.12f, 1f), new Color(0.36f, 0.10f, 0.18f, 1f), () =>
            {
                GameSettings.ResetProgression();
                RefreshSectorCards();
                ShowToast("All saved sector ranks and scores cleared.");
            }, 15);

            return root;
        }

        private void BuildPauseMenu(Transform parent)
        {
            _pauseRoot = CreatePanel("PauseOverlay", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.01f, 0.02f, 0.05f, 0.78f), null);
            RectTransform rt = _pauseRoot.GetComponent<RectTransform>();
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            GameObject modal = CreatePanel("PauseModal", _pauseRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 560f), BgRail, NeonCyan);
            CreateText("PauseTitle", modal.transform, new Vector2(28f, -20f), new Vector2(400f, 36f), 28, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft).text = "SYSTEM PAUSED";
            _pauseHeaderInfo = CreateText("PauseInfo", modal.transform, new Vector2(28f, -60f), new Vector2(720f, 24f), 14, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);

            // Pause Main Buttons
            _pauseMainSub = CreateTabContainer("PauseMainSub", modal.transform);
            CreateCyberButton("PResume", _pauseMainSub.transform, new Vector2(140f, -120f), new Vector2(500f, 60f), "▶  RESUME MISSION [ESC]", NeonGreen, new Color(0.06f, 0.24f, 0.16f, 1f), new Color(0.10f, 0.36f, 0.24f, 1f), () => _levelManager?.ResumeGame(), 17);
            CreateCyberButton("PRestart", _pauseMainSub.transform, new Vector2(140f, -196f), new Vector2(500f, 54f), "↻  RESTART SECTOR", NeonAmber, BgBtnNormal, BgBtnHover, () => _levelManager?.RetrySector(), 16);
            CreateCyberButton("PSettings", _pauseMainSub.transform, new Vector2(140f, -266f), new Vector2(500f, 54f), "⚙  SETTINGS", NeonCyan, BgBtnNormal, BgBtnHover, () => ShowPauseSubPanel(1), 16);
            CreateCyberButton("PCodex", _pauseMainSub.transform, new Vector2(140f, -336f), new Vector2(500f, 54f), "◉  CONTROLS & AI CODEX", NeonCyan, BgBtnNormal, BgBtnHover, () => ShowPauseSubPanel(2), 16);
            CreateCyberButton("PMenu", _pauseMainSub.transform, new Vector2(140f, -412f), new Vector2(500f, 54f), "⌂  RETURN TO MAIN MENU", NeonMagenta, new Color(0.22f, 0.08f, 0.12f, 1f), new Color(0.36f, 0.10f, 0.18f, 1f), () => _levelManager?.ReturnToMainMenu(), 16);

            // Pause Settings Sub-panel
            _pauseSettingsSub = CreateTabContainer("PauseSettingsSub", modal.transform);
            CreateText("PSfxLbl", _pauseSettingsSub.transform, new Vector2(40f, -118f), new Vector2(220f, 30f), 16, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft).text = "SFX VOLUME";
            _pauseSfxSlider = CreateSlider("PSfxSlider", _pauseSettingsSub.transform, new Vector2(260f, -122f), new Vector2(360f, 24f), val =>
            {
                GameSettings.SfxVolume = val;
                SyncSettingsVisuals();
            });
            _pauseSfxValueText = CreateText("PSfxVal", _pauseSettingsSub.transform, new Vector2(640f, -118f), new Vector2(90f, 30f), 16, FontStyle.Bold, NeonCyan, TextAnchor.MiddleLeft);

            _pauseAmbientText = CreateCyberButton("PAmbBtn", _pauseSettingsSub.transform, new Vector2(40f, -180f), new Vector2(335f, 54f), "AMBIENT SYNTH: ON", NeonCyan, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.AmbientEnabled = !GameSettings.AmbientEnabled;
                SyncSettingsVisuals();
            }, 15).GetComponentInChildren<UnityEngine.UI.Text>();

            _pauseBloomText = CreateCyberButton("PBloomBtn", _pauseSettingsSub.transform, new Vector2(405f, -180f), new Vector2(335f, 54f), "URP BLOOM: NORMAL", NeonAmber, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.BloomPreset = (GameSettings.BloomPreset + 1) % 3;
                SyncSettingsVisuals();
            }, 15).GetComponentInChildren<UnityEngine.UI.Text>();

            _pauseShakeText = CreateCyberButton("PShakeBtn", _pauseSettingsSub.transform, new Vector2(40f, -252f), new Vector2(335f, 54f), "CAMERA SHAKE: ON", NeonCyan, BgBtnNormal, BgBtnHover, () =>
            {
                GameSettings.CameraShakeEnabled = !GameSettings.CameraShakeEnabled;
                SyncSettingsVisuals();
            }, 15).GetComponentInChildren<UnityEngine.UI.Text>();

            CreateCyberButton("PBack1", _pauseSettingsSub.transform, new Vector2(240f, -450f), new Vector2(300f, 50f), "←  BACK", NeonCyan, BgBtnNormal, BgBtnHover, () => ShowPauseSubPanel(0), 16);

            // Pause Codex Sub-panel
            _pauseCodexSub = CreateTabContainer("PauseCodexSub", modal.transform);
            CreateText("PCodexTxt", _pauseCodexSub.transform, new Vector2(36f, -108f), new Vector2(708f, 330f), 15, FontStyle.Normal, TextLight, TextAnchor.UpperLeft).text =
                "WASD / Arrows: Move   |   Left Shift: Dash   |   Hold E: Fast Hack / Flip Turret\n" +
                "Q: EMP Blast (35 NRG, stuns Guards, Drones & Turrets for 4.5s)\n" +
                "C: Optical Cloak (holographic invisibility, drains Energy)\n" +
                "F: Stealth Takedown (silent neutralize from behind or on EMP'd unit)\n" +
                "Left Click: Acoustic Decoy Ping   |   Tab: Toggle Live GOAP Inspector\n\n" +
                "GOAP ARCHETYPES:\n" +
                "• Standard Guard: Patrols, sweeps behind cover, radios squad, resupplies.\n" +
                "• Cyber-Drone Scout: Fast aerial scout; broadcasts sector-wide alarm.\n" +
                "• Heavy Enforcer: Must TakeCover behind blocks before recharging shields.";
            CreateCyberButton("PBack2", _pauseCodexSub.transform, new Vector2(240f, -450f), new Vector2(300f, 50f), "←  BACK", NeonCyan, BgBtnNormal, BgBtnHover, () => ShowPauseSubPanel(0), 16);

            _pauseRoot.SetActive(false);
        }

        private GameObject CreateTabContainer(string name, Transform parent)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return obj;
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
                rt.offsetMin = new Vector2(10f * TextSupersample, 4f * TextSupersample);
                rt.offsetMax = new Vector2(-10f * TextSupersample, -4f * TextSupersample);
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

        private GameObject CreateCyberButton(
            string name,
            Transform parent,
            Vector2 pos,
            Vector2 size,
            string label,
            Color accentColor,
            Color normalBg,
            Color hoverBg,
            UnityEngine.Events.UnityAction onClick,
            int fontSize)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            UnityEngine.UI.Image img = obj.AddComponent<UnityEngine.UI.Image>();
            img.color = normalBg;

            GameObject leftBar = new GameObject("LeftBar");
            leftBar.transform.SetParent(obj.transform, false);
            RectTransform barRt = leftBar.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.sizeDelta = new Vector2(5f, 0f);
            UnityEngine.UI.Image barImg = leftBar.AddComponent<UnityEngine.UI.Image>();
            barImg.color = accentColor;
            barImg.raycastTarget = false;

            UnityEngine.UI.Button btn = obj.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            CyberpunkButtonFX fx = obj.AddComponent<CyberpunkButtonFX>();
            fx.Init(img, normalBg, hoverBg, barImg, accentColor);

            UnityEngine.UI.Text txt = CreateText("Label", obj.transform, Vector2.zero, Vector2.zero, fontSize, FontStyle.Bold, TextLight, TextAnchor.MiddleCenter, stretch: true);
            txt.text = label;
            AddShadow(txt);

            return obj;
        }

        private void CreateFillBar(Transform parent, Vector2 pos, Vector2 size, Color trackColor, Color fillColor, out UnityEngine.UI.Image fillImg)
        {
            GameObject track = new GameObject("Track");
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
        }

        private UnityEngine.UI.Slider CreateSlider(string name, Transform parent, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction<float> onChanged)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            GameObject bg = new GameObject("Background");
            bg.transform.SetParent(root.transform, false);
            RectTransform bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image bgImg = bg.AddComponent<UnityEngine.UI.Image>();
            bgImg.color = new Color(0.03f, 0.08f, 0.14f, 1f);

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(root.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fill.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image fillImg = fill.AddComponent<UnityEngine.UI.Image>();
            fillImg.color = NeonCyan;

            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(root.transform, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f);
            haRt.offsetMax = new Vector2(-8f, 0f);

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 26f);
            UnityEngine.UI.Image hImg = handle.AddComponent<UnityEngine.UI.Image>();
            hImg.color = Color.white;

            UnityEngine.UI.Slider slider = root.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private static void AddShadow(UnityEngine.UI.Text text)
        {
            UnityEngine.UI.Shadow shadow = text.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
    }
}
