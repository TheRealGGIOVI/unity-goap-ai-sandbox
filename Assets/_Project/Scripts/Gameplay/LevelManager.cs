using System;
using System.Collections.Generic;
using GoapSandbox.Agents;
using UnityEngine;

namespace GoapSandbox.Gameplay
{
    public enum MatchState
    {
        Playing,
        Victory,
        GameOver
    }

    /// <summary>
    /// Coordinates sector objectives (terminals hacked, extraction unlock, win/lose states, and sector progression).
    /// </summary>
    public sealed class LevelManager : MonoBehaviour
    {
        public int CurrentSector { get; private set; } = 1;
        public int MaxSectors => 3;
        public MatchState State { get; private set; } = MatchState.Playing;
        public int HackedCount { get; private set; }
        public int TotalTerminals => _terminals.Count;
        public bool ExtractionUnlocked => _extraction != null && _extraction.IsUnlocked;

        public event Action<int> OnLoadSectorRequested;

        private readonly List<HackTerminal> _terminals = new List<HackTerminal>();
        private ExtractionZone _extraction;
        private IntruderController _intruder;

        public void BeginSector(int sectorNumber, List<HackTerminal> terminals, ExtractionZone extraction, IntruderController intruder)
        {
            CurrentSector = sectorNumber;
            State = MatchState.Playing;
            HackedCount = 0;

            _terminals.Clear();
            _terminals.AddRange(terminals);
            _extraction = extraction;
            _intruder = intruder;

            foreach (HackTerminal terminal in _terminals)
            {
                terminal.OnHacked += HandleTerminalHacked;
            }

            if (_extraction != null)
            {
                _extraction.OnExtracted += HandleExtracted;
            }

            if (_intruder != null)
            {
                _intruder.OnDefeated += HandleIntruderDefeated;
            }
        }

        public void RetrySector() => OnLoadSectorRequested?.Invoke(CurrentSector);

        public void NextSector()
        {
            int next = CurrentSector < MaxSectors ? CurrentSector + 1 : 1;
            OnLoadSectorRequested?.Invoke(next);
        }

        private void HandleTerminalHacked(HackTerminal terminal)
        {
            HackedCount++;
            if (HackedCount >= _terminals.Count && _extraction != null)
            {
                _extraction.SetUnlocked(true);
            }
        }

        private void HandleExtracted()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.Victory;
        }

        private void HandleIntruderDefeated()
        {
            if (State != MatchState.Playing) return;
            State = MatchState.GameOver;
        }
    }
}
