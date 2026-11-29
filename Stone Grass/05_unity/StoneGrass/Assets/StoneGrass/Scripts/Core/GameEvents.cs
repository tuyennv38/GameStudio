// Port of src/core/EventBus.js: one typed C# event per bus.emit name (docs/EVENTS.md), raised in the same order as the JS build.
using System;

namespace StoneGrass
{
    public sealed class GameEvents
    {
        public event Action Reset;
        public event Action<string> State;
        public event Action<int> BlockLaunched;        // slot
        public event Action<int> GaugeChanged;         // count
        public event Action<int> GaugeFull;            // count
        public event Action<int> SellStart;            // count
        public event Action<int, int> SellBlocks;      // n, count
        public event Action<int, int> SellPaid;        // gain, coins
        public event Action<int, int> SellDone;        // sold, coins
        public event Action SellCancel;

        public void EmitReset() { Reset?.Invoke(); }
        public void EmitState(string state) { State?.Invoke(state); }
        public void EmitBlockLaunched(int slot) { BlockLaunched?.Invoke(slot); }
        public void EmitGaugeChanged(int count) { GaugeChanged?.Invoke(count); }
        public void EmitGaugeFull(int count) { GaugeFull?.Invoke(count); }
        public void EmitSellStart(int count) { SellStart?.Invoke(count); }
        public void EmitSellBlocks(int n, int count) { SellBlocks?.Invoke(n, count); }
        public void EmitSellPaid(int gain, int coins) { SellPaid?.Invoke(gain, coins); }
        public void EmitSellDone(int sold, int coins) { SellDone?.Invoke(sold, coins); }
        public void EmitSellCancel() { SellCancel?.Invoke(); }
    }
}
