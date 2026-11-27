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
        public int MaxSectors => 4;
        public MatchState State { get; private set; } = MatchState.MainMenu;
        public int HackedCount { get; private set; }
        public int TotalTerminals => _terminals.Count;
        public bool ExtractionUnlocked => _extraction != null && _extraction.IsUnlocked;

        public float ElapsedTime { get; private set; }
        public int TimesDetected { get; private set; }
        public int TakedownsCount { get; private set; }
        public int TurretsHackedCount { get; private set; }
        public float DamageTaken { get; private set; }
        public int FinalScore { get; private set; }
        public string FinalRank { get; private set; } = "A";

        public event Action<int> OnLoadSectorRequested;
        public event Action OnReturnToMenuRequested;
        public event Action<MatchState> OnStateChanged;

        private readonly List<HackTerminal> _terminals = new List<HackTerminal>();
        private readonly List<TacticalGoapAgent> _agents = new List<TacticalGoapAgent>();
        private readonly List<SecurityTurret> _turrets = new List<SecurityTurret>();
        private ExtractionZone _extraction;
        private IntruderController _intruder;

        public void EnterMainMenuShowcase()
        {
            UnsubscribeAll();
            _terminals.Clear();
            _agents.Clear();
            _turrets.Clear();
            _extraction = null;
            _intruder = null;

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
            List<SecurityTurret> turrets)
        {
            UnsubscribeAll();

            CurrentSector = sectorNumber;
            State = MatchState.Playing;
            IsMatchActive = true;
            IsMenuShowcase = false;
            HackedCount = 0;
            ElapsedTime = 0f;
            TimesDetected = 0;
            TakedownsCount = 0;
            TurretsHackedCount = 0;
            DamageTaken = 0f;
            FinalScore = 0;
            FinalRank = "A";

            _terminals.Clear();
            if (terminals != null) _terminals.AddRange(terminals);
            _agents.Clear();
            if (agents != null) _agents.AddRange(agents);
            _turrets.Clear();
            if (turrets != null) _turrets.AddRange(turrets);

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

        public void StartSector(int sector) => OnLoadSectorRequested?.Invoke(Mathf.Clamp(sector, 1, MaxSectors));

        public void RetrySector() => OnLoadSectorRequested?.Invoke(CurrentSector);

        public void NextSector()
        {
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
            if (State == MatchState.Playing) TimesDetected++;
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

        private void HandleExtracted()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.Victory;
            IsMatchActive = false;
            ComputeScoreAndRank();
            GameSettings.RecordSectorResult(CurrentSector, FinalScore, FinalRank);
            CyberpunkAudioSynth.Instance?.PlayVictory();
            OnStateChanged?.Invoke(State);
        }

        private void HandleIntruderDefeated()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.GameOver;
            IsMatchActive = false;
            ComputeScoreAndRank();
            CyberpunkAudioSynth.Instance?.PlayDefeat();
            OnStateChanged?.Invoke(State);
        }

        private void ComputeScoreAndRank()
        {
            if (State == MatchState.GameOver)
            {
                FinalScore = Mathf.Max(0, HackedCount * 150 + TakedownsCount * 80 + TurretsHackedCount * 100 - TimesDetected * 60);
                FinalRank = "C";
                return;
            }

            int timePenalty = Mathf.Max(0, Mathf.RoundToInt((ElapsedTime - 30f) * 3f));
            int raw = 1000
                - TimesDetected * 120
                - Mathf.RoundToInt(DamageTaken * 2f)
                - timePenalty
                + TakedownsCount * 80
                + TurretsHackedCount * 100;

            FinalScore = Mathf.Max(100, raw);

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
