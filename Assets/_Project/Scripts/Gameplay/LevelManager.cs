using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using GoapSandbox.Audio;
using GoapSandbox.Core;
using GoapSandbox.VFX;
using UnityEngine;

namespace GoapSandbox.Gameplay
{
    public enum MatchState
    {
        MainMenu,
        Playing,
        Paused,
        Victory,
        GameOver
    }

    /// <summary>
    /// Coordinates sector objectives, match/pause/menu states, stealth telemetry,
    /// S/A/B/C rank calculation, and 4-sector campaign progression.
    /// </summary>
    public sealed class LevelManager : MonoBehaviour
    {
        public static bool IsMatchActive { get; private set; }
        public static bool IsMenuShowcase { get; private set; }

        public int CurrentSector { get; private set; } = 1;
        public int MaxSectors => GameSettings.MaxCampaignSectors;
        public bool IsEndlessMode { get; private set; }
        public int EndlessWave { get; private set; }
        public int EndlessTotalScore { get; private set; }
        public MatchState State { get; private set; } = MatchState.MainMenu;
        public int HackedCount { get; private set; }
        public int TotalTerminals => _terminals.Count;
        public bool ExtractionUnlocked => _extraction != null && _extraction.IsUnlocked;

        public float ElapsedTime { get; private set; }
        public int TimesDetected { get; private set; }
        public int TakedownsCount { get; private set; }
        public int TurretsHackedCount { get; private set; }
        public int CamerasHackedCount { get; private set; }
        public int DoorsHackedCount { get; private set; }
        public int BreachWinsCount { get; private set; }
        public float DamageTaken { get; private set; }
        public int FinalScore { get; private set; }
        public string FinalRank { get; private set; } = "A";
        public List<string> EarnedMedals { get; } = new List<string>();

        public event Action<int> OnLoadSectorRequested;
        public event Action<int> OnStartEndlessRequested;
        public event Action OnReturnToMenuRequested;
        public event Action<MatchState> OnStateChanged;

        private readonly List<HackTerminal> _terminals = new List<HackTerminal>();
        private readonly List<TacticalGoapAgent> _agents = new List<TacticalGoapAgent>();
        private readonly List<SecurityTurret> _turrets = new List<SecurityTurret>();
        private readonly List<LaserSecurityDoor> _doors = new List<LaserSecurityDoor>();
        private readonly List<SecurityCamera> _cameras = new List<SecurityCamera>();
        private ExtractionZone _extraction;
        private IntruderController _intruder;

        public void EnterMainMenuShowcase()
        {
            UnsubscribeAll();
            _terminals.Clear();
            _agents.Clear();
            _turrets.Clear();
            _doors.Clear();
            _cameras.Clear();
            _extraction = null;
            _intruder = null;

            IsEndlessMode = false;
            State = MatchState.MainMenu;
            IsMatchActive = false;
            IsMenuShowcase = true;
            OnStateChanged?.Invoke(State);
        }

        public void BeginSector(
            int sectorNumber,
            List<HackTerminal> terminals,
            ExtractionZone extraction,
            IntruderController intruder,
            List<TacticalGoapAgent> agents,
            List<SecurityTurret> turrets,
            List<LaserSecurityDoor> doors = null,
            List<SecurityCamera> cameras = null,
            bool endlessMode = false,
            int endlessWave = 0)
        {
            UnsubscribeAll();

            CurrentSector = sectorNumber;
            IsEndlessMode = endlessMode;
            if (endlessMode)
            {
                EndlessWave = endlessWave;
                if (endlessWave <= 1) EndlessTotalScore = 0;
            }
            else
            {
                EndlessWave = 0;
            }

            State = MatchState.Playing;
            IsMatchActive = true;
            IsMenuShowcase = false;
            HackedCount = 0;
            ElapsedTime = 0f;
            TimesDetected = 0;
            TakedownsCount = 0;
            TurretsHackedCount = 0;
            CamerasHackedCount = 0;
            DoorsHackedCount = 0;
            BreachWinsCount = 0;
            DamageTaken = 0f;
            FinalScore = 0;
            FinalRank = "A";
            EarnedMedals.Clear();

            _terminals.Clear();
            if (terminals != null) _terminals.AddRange(terminals);
            _agents.Clear();
            if (agents != null) _agents.AddRange(agents);
            _turrets.Clear();
            if (turrets != null) _turrets.AddRange(turrets);
            _doors.Clear();
            if (doors != null) _doors.AddRange(doors);
            _cameras.Clear();
            if (cameras != null) _cameras.AddRange(cameras);

            _extraction = extraction;
            _intruder = intruder;

            for (int i = 0; i < _terminals.Count; i++)
            {
                _terminals[i].OnHacked += HandleTerminalHacked;
            }

            for (int i = 0; i < _agents.Count; i++)
            {
                _agents[i].OnIntruderDetected += HandleIntruderDetected;
            }

            for (int i = 0; i < _turrets.Count; i++)
            {
                _turrets[i].OnHacked += HandleTurretHacked;
            }

            for (int i = 0; i < _doors.Count; i++)
            {
                _doors[i].OnOpened += HandleDoorOpened;
            }

            for (int i = 0; i < _cameras.Count; i++)
            {
                _cameras[i].OnHacked += HandleCameraHacked;
                _cameras[i].OnIntruderSpotted += HandleIntruderDetected;
            }

            if (_extraction != null)
            {
                _extraction.OnExtracted += HandleExtracted;
            }

            if (_intruder != null)
            {
                _intruder.OnDefeated += HandleIntruderDefeated;
                _intruder.OnDamageTaken += HandleDamageTaken;
                _intruder.OnTakedownPerformed += HandleTakedown;
            }

            OnStateChanged?.Invoke(State);
        }

        public void RegisterDynamicAgent(TacticalGoapAgent agent)
        {
            if (agent == null || _agents.Contains(agent)) return;
            _agents.Add(agent);
            agent.OnIntruderDetected += HandleIntruderDetected;
        }

        public void RecordBreachSuccess()
        {
            if (State == MatchState.Playing) BreachWinsCount++;
        }

        private void Update()
        {
            if (State == MatchState.Playing)
            {
                ElapsedTime += Time.deltaTime;
            }
        }

        private void OnDestroy()
        {
            IsMatchActive = false;
            IsMenuShowcase = false;
            UnsubscribeAll();
        }

        public void StartSector(int sector)
        {
            IsEndlessMode = false;
            OnLoadSectorRequested?.Invoke(Mathf.Clamp(sector, 1, MaxSectors));
        }

        public void StartEndlessMode()
        {
            IsEndlessMode = true;
            EndlessWave = 1;
            EndlessTotalScore = 0;
            OnStartEndlessRequested?.Invoke(1);
        }

        public void RetrySector()
        {
            if (IsEndlessMode)
            {
                StartEndlessMode();
            }
            else
            {
                OnLoadSectorRequested?.Invoke(CurrentSector);
            }
        }

        public void NextSector()
        {
            if (IsEndlessMode)
            {
                EndlessWave++;
                OnStartEndlessRequested?.Invoke(EndlessWave);
                return;
            }

            int next = CurrentSector < MaxSectors ? CurrentSector + 1 : 1;
            OnLoadSectorRequested?.Invoke(next);
        }

        public void PauseGame()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.Paused;
            IsMatchActive = false;
            OnStateChanged?.Invoke(State);
        }

        public void ResumeGame()
        {
            if (State != MatchState.Paused) return;
            State = MatchState.Playing;
            IsMatchActive = true;
            OnStateChanged?.Invoke(State);
        }

        public void ReturnToMainMenu()
        {
            OnReturnToMenuRequested?.Invoke();
        }

        private void HandleTerminalHacked(HackTerminal terminal)
        {
            HackedCount++;
            if (HackedCount >= _terminals.Count && _extraction != null)
            {
                _extraction.SetUnlocked(true);
                CyberpunkAudioSynth.Instance?.PlayExtractionOpen();
                CyberpunkVFXManager.Instance?.SpawnShockwave(_extraction.transform.position, new Color(0.1f, 1f, 0.55f), 8f, 0.7f);
            }
        }

        private void HandleIntruderDetected()
        {
            if (State != MatchState.Playing) return;
            TimesDetected++;
            if (GameSettings.MutatorGhostProtocol)
            {
                HandleIntruderDefeated();
            }
        }

        private void HandleDamageTaken(float amount)
        {
            if (State == MatchState.Playing) DamageTaken += amount;
        }

        private void HandleTakedown()
        {
            if (State == MatchState.Playing) TakedownsCount++;
        }

        private void HandleTurretHacked(SecurityTurret turret)
        {
            if (State == MatchState.Playing) TurretsHackedCount++;
        }

        private void HandleCameraHacked(SecurityCamera cam)
        {
            if (State == MatchState.Playing) CamerasHackedCount++;
        }

        private void HandleDoorOpened()
        {
            if (State == MatchState.Playing) DoorsHackedCount++;
        }

        private void HandleExtracted()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.Victory;
            IsMatchActive = false;
            ComputeScoreAndRank();
            if (IsEndlessMode)
            {
                EndlessTotalScore += FinalScore;
                GameSettings.RecordEndlessResult(EndlessWave, EndlessTotalScore);
            }
            else
            {
                GameSettings.RecordSectorResult(CurrentSector, FinalScore, FinalRank, ElapsedTime);
            }
            CyberpunkAudioSynth.Instance?.PlayVictory();
            OnStateChanged?.Invoke(State);
        }

        private void HandleIntruderDefeated()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.GameOver;
            IsMatchActive = false;
            ComputeScoreAndRank();
            if (IsEndlessMode)
            {
                GameSettings.RecordEndlessResult(Mathf.Max(0, EndlessWave - 1), EndlessTotalScore);
            }
            CyberpunkAudioSynth.Instance?.PlayDefeat();
            OnStateChanged?.Invoke(State);
        }

        private void ComputeScoreAndRank()
        {
            EarnedMedals.Clear();
            if (State == MatchState.GameOver)
            {
                FinalScore = Mathf.Max(0, HackedCount * 150 + TakedownsCount * 80 + TurretsHackedCount * 100 + CamerasHackedCount * 80 - TimesDetected * 60);
                FinalRank = "C";
                return;
            }

            int timePenalty = Mathf.Max(0, Mathf.RoundToInt((ElapsedTime - 30f) * 3f));
            int raw = 1000
                - TimesDetected * 120
                - Mathf.RoundToInt(DamageTaken * 2f)
                - timePenalty
                + TakedownsCount * 80
                + TurretsHackedCount * 100
                + CamerasHackedCount * 100
                + DoorsHackedCount * 60
                + BreachWinsCount * 150;

            float mult = 1.0f;
            if (GameSettings.MutatorGhostProtocol) mult += 0.35f;
            if (GameSettings.MutatorBlackout) mult += 0.20f;
            FinalScore = Mathf.Max(100, Mathf.RoundToInt(raw * mult));

            if (TimesDetected == 0) EarnedMedals.Add("GHOST");
            if (TakedownsCount == 0) EarnedMedals.Add("PACIFIST");
            if (DamageTaken <= 0.1f) EarnedMedals.Add("UNTOUCHABLE");
            if (TurretsHackedCount + CamerasHackedCount + DoorsHackedCount >= 1) EarnedMedals.Add("SABOTEUR");
            if (BreachWinsCount >= 1) EarnedMedals.Add("NETRUNNER ACE");
            if (ElapsedTime <= 35f) EarnedMedals.Add("SPEED DEMON");

            if (FinalScore >= 900 && TimesDetected == 0)
                FinalRank = "S";
            else if (FinalScore >= 700)
                FinalRank = "A";
            else if (FinalScore >= 450)
                FinalRank = "B";
            else
                FinalRank = "C";
        }

        private void UnsubscribeAll()
        {
            for (int i = 0; i < _terminals.Count; i++)
            {
                if (_terminals[i] != null) _terminals[i].OnHacked -= HandleTerminalHacked;
            }
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i] != null) _agents[i].OnIntruderDetected -= HandleIntruderDetected;
            }
            for (int i = 0; i < _turrets.Count; i++)
            {
                if (_turrets[i] != null) _turrets[i].OnHacked -= HandleTurretHacked;
            }
            for (int i = 0; i < _doors.Count; i++)
            {
                if (_doors[i] != null) _doors[i].OnOpened -= HandleDoorOpened;
            }
            for (int i = 0; i < _cameras.Count; i++)
            {
                if (_cameras[i] != null)
                {
                    _cameras[i].OnHacked -= HandleCameraHacked;
                    _cameras[i].OnIntruderSpotted -= HandleIntruderDetected;
                }
            }
            if (_extraction != null) _extraction.OnExtracted -= HandleExtracted;
            if (_intruder != null)
            {
                _intruder.OnDefeated -= HandleIntruderDefeated;
                _intruder.OnDamageTaken -= HandleDamageTaken;
                _intruder.OnTakedownPerformed -= HandleTakedown;
            }
        }
    }
}
