// World-space labels built from bitmap glyphs. Unity: prefab "CountBadge" (Sprite + BitmapText).
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { tintedCanvas, canvasTexture } from './Assets.js';

export class Labels {
  constructor(assets, font) { this.assets = assets; this.font = font; this._cache = new Map(); }

  // coin / count disc: white ring + coloured disc + white digits (E03, E11, E22)
  badgeCanvas(text, color) {
    const circle = this.assets.image(GameConfig.sprites.circle);
    const digits = this.font.render(String(text), { height: 70, fill: '#fff' });
    const W = Math.max(150, digits.width + 70), H = 150;
    const c = document.createElement('canvas'); c.width = W; c.height = H;
    const g = c.getContext('2d');
    const ring = tintedCanvas(circle, '#ffffff'), disc = tintedCanvas(circle, color);
    g.drawImage(ring, 0, 0, W, H);
    g.drawImage(disc, 9, 9, W - 18, H - 18);
    g.drawImage(digits, (W - digits.width) / 2, (H - digits.height) / 2 + 2);
    return c;
  }

  _tex(key, make) {
    let e = this._cache.get(key);
    if (!e) {
      if (this._cache.size > 300) {
        const first = this._cache.keys().next().value; this._cache.get(first).tex.dispose(); this._cache.delete(first);
      }
      const canvas = make(); e = { tex: canvasTexture(canvas), aspect: canvas.width / canvas.height }; this._cache.set(key, e);
    }
    return e;
  }

  badge(text, color) { return this._tex('b' + color + text, () => this.badgeCanvas(text, color)); }

  gateValue(text) {
    return this._tex('g' + text, () => this.font.render(text, { height: 120, fill: '#fff', outline: GameConfig.colors.navy, outlinePx: 9 }));
  }
  outlined(text, fill, outline, height = 110, px = 8) {
    return this._tex(`o${fill}${outline}${height}${text}`, () => this.font.render(text, { height, fill, outline, outlinePx: px }));
  }

  makeSprite(entry, worldHeight) {
    const m = new THREE.SpriteMaterial({ map: entry.tex, transparent: true, depthWrite: false });
    const s = new THREE.Sprite(m);
    s.scale.set(worldHeight * entry.aspect, worldHeight, 1);
    return s;
  }
  setSpriteTexture(sprite, entry, worldHeight) {
    sprite.material.map = entry.tex; sprite.material.needsUpdate = true;
    sprite.scale.set(worldHeight * entry.aspect, worldHeight, 1);
  }
}
