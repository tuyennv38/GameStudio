// Event contract between gameplay and views/UI (same names as the three.js EventBus, see UNITY_PORTING.md).
using System;

namespace FoodRun
{
    public sealed class GameEvents
    {
        public event Action Reset;
        public event Action<int, LevelModel> LevelLoaded;               // index, level (views rebuild)
        public event Action<string> State;                              // Idle|Running|Fighting|Finished|Win|Lose
        public event Action<int> Count;
        public event Action<GateAppliedArgs> GateApplied;
        public event Action<int, string> UnitKilled;                     // id, cause: saw|boss|fall|barrier
        public event Action CrowdSquash;
        public event Action CrowdWiped;
        public event Action PadBounce;
        public event Action<string> BossState;                           // smile|angry|panic|dead
        public event Action<int, int> BossCount;                         // count, max
        public event Action WinFinish;
        public event Action<int, string, int> BarrierBreak;              // index, label, cost
        public event Action<int, string> BarrierBlocked;
        public event Action WinFries;
        public event Action<int> WinCoin;                                // coins
        public event Action<int, int> ResultWin;                         // coins, gauge percent
        public event Action ResultLose;

        public void EmitReset() { Reset?.Invoke(); }
        public void EmitLevelLoaded(int i, LevelModel l) { LevelLoaded?.Invoke(i, l); }
        public void EmitState(string s) { State?.Invoke(s); }
        public void EmitCount(int n) { Count?.Invoke(n); }
        public void EmitGateApplied(GateAppliedArgs a) { GateApplied?.Invoke(a); }
        public void EmitUnitKilled(int id, string cause) { UnitKilled?.Invoke(id, cause); }
        public void EmitCrowdSquash() { CrowdSquash?.Invoke(); }
        public void EmitCrowdWiped() { CrowdWiped?.Invoke(); }
        public void EmitPadBounce() { PadBounce?.Invoke(); }
        public void EmitBossState(string s) { BossState?.Invoke(s); }
        public void EmitBossCount(int c, int max) { BossCount?.Invoke(c, max); }
        public void EmitWinFinish() { WinFinish?.Invoke(); }
        public void EmitBarrierBreak(int i, string label, int cost) { BarrierBreak?.Invoke(i, label, cost); }
        public void EmitBarrierBlocked(int i, string label) { BarrierBlocked?.Invoke(i, label); }
        public void EmitWinFries() { WinFries?.Invoke(); }
        public void EmitWinCoin(int coins) { WinCoin?.Invoke(coins); }
        public void EmitResultWin(int coins, int gauge) { ResultWin?.Invoke(coins, gauge); }
        public void EmitResultLose() { ResultLose?.Invoke(); }
    }

    public sealed class GateAppliedArgs
    {
        public int GateIndex;
        public string Side;      // left|right
        public string Op;        // add|mul
        public double Value;
        public int Before, After;
        public int[] Ids;
    }
}
