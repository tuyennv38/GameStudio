// Minimal event bus. Unity: C# events / UnityEvent / a static GameEvents class.
export class EventBus {
  constructor() { this._h = new Map(); }
  on(name, fn) {
    if (!this._h.has(name)) this._h.set(name, new Set());
    this._h.get(name).add(fn);
    return () => this._h.get(name).delete(fn);
  }
  emit(name, payload) {
    const s = this._h.get(name);
    if (s) for (const fn of [...s]) fn(payload);
  }
}
