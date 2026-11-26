// LevelModel: runtime wrapper over Data/level.json (the ONLY place level numbers live).
// Unity: LevelData ScriptableObject / TextAsset parsed with MiniJson (doubles) + this runtime copy.
// Rules: keep derived state (done flags, hp...) here and re-create it in reset(); never mutate the raw JSON.
export class LevelModel {
  constructor(data) {
    this.data = data;
    this.id = data.id;
    this.reset();
  }

  reset() {
    // TODO: build runtime copies of gates/hazards/boss/finish from this.data
  }
}
