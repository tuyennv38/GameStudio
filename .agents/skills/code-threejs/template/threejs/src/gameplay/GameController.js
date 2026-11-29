// GameController: the whole rule set as a state machine. NO rendering, NO three.js, NO DOM, NO Math.random, NO wall-clock.
// Unity: GameController (plain C# class or MonoBehaviour whose Update calls Tick(dt)); events -> C# events.
//
// Contract with the rest of the game (keep these names, the Unity port and the parity trace depend on them):
//   constructor({ config, level, bus, input, rng })   input = { update(dt), normX, consumeTouchStart() }
//   tick(dt)            advance one step; dt is clamped; ALL timing derives from dt
//   reset()/restart()   back to the initial state, emits 'reset'
//   state               'Idle' | ... | 'Win' | 'Lose'      (add your own states between Idle and Win/Lose)
// Events (bus.emit(name, payload)): reset, state {state}, count {count}, result:win {...}, result:lose {}
//   add game specific ones as '<noun>:<verb>' (e.g. 'gate:applied', 'unit:killed') and list them in docs/EVENTS.md.

export class GameController {
  constructor({ config, level, bus, input, rng = Math.random }) {
    this.cfg = config; this.level = level; this.bus = bus; this.input = input; this.rng = rng;
    this.reset();
  }

  reset() {
    this.level.reset();
    this.state = 'Idle';
    this.time = 0;          // seconds since the first input
    this.x = 0; this.z = 0; // player position (gameplay axes)
    this.bus.emit('reset', {});
    this.bus.emit('state', { state: this.state });
  }

  _setState(s) { this.state = s; this.bus.emit('state', { state: s }); }

  tick(dt) {
    dt = Math.min(dt, 0.05);
    this.input.update(dt);
    switch (this.state) {
      case 'Idle': if (this.input.consumeTouchStart()) this._setState('Running'); break;
      case 'Running': this._tickRunning(dt); break;
      default: break;
    }
  }

  _tickRunning(dt) {
    this.time += dt;
    this.z += this.cfg.run.speed * dt;
    // TODO: port the rules of gameplay_spec.md here, one system per method (gates, hazards, boss, finish...).
    //       Each system: fixed tick or per-step check, emits events, never touches the view.
  }

  restart() { this.reset(); }
}
