// GameController: port of src/gameplay/GameController.js. Plain C# (no UnityEngine) so it also runs in EditMode tests.
// Port rules (what keeps it bit-identical to the three.js build):
//   - use double everywhere, port formulas line by line, same order of operations
//   - stable sorts only (LINQ OrderBy / ThenBy, never List.Sort) because JS Array.sort is stable
//   - the only randomness is Rng (mulberry32) with the same call order as the JS code
//   - events are raised in the same order as bus.emit in JS
using System;

namespace __NS__
{
    public interface IGameInput
    {
        void Update(double dt);
        double NormX { get; }            // 0 = left edge of the screen, 1 = right edge
        bool ConsumeTouchStart();
        void Reset();                    // a new run starts: the (relative) finger position is back in the middle
        void Sync(double normX);         // the game reports the reachable position (road limit), so there is no dead zone
    }

    public sealed class GameEvents
    {
        public event Action Reset;
        public event Action<string> State;
        public event Action<int> Count;
        public void EmitReset() { Reset?.Invoke(); }
        public void EmitState(string s) { State?.Invoke(s); }
        public void EmitCount(int n) { Count?.Invoke(n); }
        // TODO: one typed event per bus.emit name of the JS build (see docs/EVENTS.md), same names in PascalCase
    }

    public sealed class GameController
    {
        public readonly GameEvents Events; public IGameInput Input;
        public string State; public double Time, X, Z;
        private readonly Rng _rng;

        public GameController(GameEvents events, IGameInput input, Rng rng)
        { Events = events; Input = input; _rng = rng; Reset(); }

        public void Reset()
        {
            State = "Idle"; Time = 0; X = 0; Z = 0;
            Events.EmitReset(); Events.EmitState(State);
        }

        private void SetState(string s) { State = s; Events.EmitState(s); }

        public void Tick(double dt)
        {
            dt = Math.Min(dt, 0.05);
            Input.Update(dt);
            switch (State)
            {
                case "Idle": if (Input.ConsumeTouchStart()) SetState("Running"); break;
                case "Running": TickRunning(dt); break;
            }
        }

        private void TickRunning(double dt)
        {
            Time += dt;
            Z += GameConfig.RunSpeed * dt;
            // TODO: port the systems of the JS controller here
        }

        public void Restart() { Reset(); }
    }
}
