// LevelModel: runtime wrapper over Data/level.json (the ONLY place level layout numbers live).
// Unity: LevelData (TextAsset parsed with a double-safe JSON reader) + this runtime copy.
// Rules: derived state (the grass grid) is re-created in reset(); the raw JSON is never mutated.
import { Field } from './Field.js';

export class LevelModel {
  constructor(data) {
    this.data = data;
    this.id = data.id;
    this.bounds = data.bounds;
    this.start = data.start;
    this.pad = data.sellPad;
    this.trolleyBack = data.trolley.back;
    this.field = new Field(data.field);
    this.reset();
  }

  reset() { this.field.reset(); }

  inPad(x, z) { const p = this.pad; return x >= p.xMin && x <= p.xMax && z >= p.zMin && z <= p.zMax; }
  get padCenterX() { return (this.pad.xMin + this.pad.xMax) / 2; }
  get padCenterZ() { return (this.pad.zMin + this.pad.zMax) / 2; }
}
