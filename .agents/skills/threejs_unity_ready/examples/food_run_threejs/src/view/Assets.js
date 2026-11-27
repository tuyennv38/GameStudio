// Asset loading. Unity: Addressables/Resources + Sprite importer settings (see BUILD_SPEC 4.1).
import * as THREE from 'three';
import { GameConfig, GLYPH_FILES } from '../config/GameConfig.js';
import { LEVEL_FILES } from '../config/Levels.js';

const ART = '/assets/FoodRun/Art/';

function loadImage(url) {
  return new Promise((res, rej) => {
    const im = new Image();
    im.onload = () => res(im);
    im.onerror = () => rej(new Error('failed ' + url));
    im.src = url;
  });
}

export class Assets {
  constructor() { this.images = new Map(); this.textures = new Map(); }

  async loadAll() {
    const rel = new Set(Object.values(GameConfig.sprites));
    for (const f of new Set(Object.values(GLYPH_FILES))) rel.add(`Font/f1_${f}.png`);
    await Promise.all([...rel].map(async (p) => this.images.set(p, await loadImage(ART + p))));
    this.levelsData = await Promise.all(LEVEL_FILES.map(async (f) => (await fetch('/assets/FoodRun/Data/' + f)).json()));
    this.levelData = this.levelsData[0];
  }

  image(path) { const i = this.images.get(path); if (!i) throw new Error('asset not loaded: ' + path); return i; }

  texture(path) {
    let t = this.textures.get(path);
    if (!t) {
      t = new THREE.Texture(this.image(path));
      t.colorSpace = THREE.SRGBColorSpace;
      t.anisotropy = 4;
      t.generateMipmaps = true;
      t.minFilter = THREE.LinearMipmapLinearFilter;
      t.needsUpdate = true;
      this.textures.set(path, t);
    }
    return t;
  }
}

// Canvas helpers shared by world sprites and DOM UI.
export function tintedCanvas(img, color, w = img.width, h = img.height) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  const g = c.getContext('2d');
  g.drawImage(img, 0, 0, w, h);
  g.globalCompositeOperation = 'source-in';
  g.fillStyle = color; g.fillRect(0, 0, w, h);
  return c;
}

export function canvasTexture(canvas) {
  const t = new THREE.CanvasTexture(canvas);
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 4;
  return t;
}
