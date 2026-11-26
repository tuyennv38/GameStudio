// BitmapFont: lays out loose glyph PNGs (no metrics file exists, BUILD_SPEC GAP-09).
// Rules (INF): baseline = glyph bottom, gap 6% of cap height, space 35%, '+' centred on cap height,
// outline = tinted copies of the glyph (BUILD_SPEC suggested a 1.15x copy; offsets look cleaner).
// Unity: a small `BitmapText` component building child SpriteRenderers, or bake to a TMP font asset.
import { GLYPH_FILES } from '../config/GameConfig.js';
import { tintedCanvas } from './Assets.js';

const CAP = 90;

export class BitmapFont {
  constructor(assets) { this.assets = assets; this._tint = new Map(); }

  _glyph(ch, color) {
    const f = GLYPH_FILES[ch];
    if (!f) return null;
    const key = ch + color;
    let c = this._tint.get(key);
    if (!c) { c = tintedCanvas(this.assets.image(`Font/f1_${f}.png`), color); this._tint.set(key, c); }
    return c;
  }

  // returns a canvas; height = cap height in px of the output
  render(text, { height = 90, fill = '#fff', outline = null, outlinePx = 5, gap = 0.06, space = 0.35 } = {}) {
    const s = height / CAP;
    const pad = outline ? Math.ceil(outlinePx * s) + 1 : 1;
    const items = [];
    let x = 0;
    for (const ch of text) {
      if (ch === ' ') { x += CAP * space * s; continue; }
      const g = this._glyph(ch, fill);
      if (!g) continue;
      const w = g.width * s, h = g.height * s;
      let y = CAP * s - h; // bottom aligned
      if (ch === '+') y = (CAP * s - h) / 2;
      items.push({ ch, x, y, w, h });
      x += w + CAP * gap * s;
    }
    const W = Math.max(2, Math.ceil(x - CAP * gap * s) + pad * 2);
    const H = Math.ceil(CAP * s * 1.12) + pad * 2;
    const c = document.createElement('canvas'); c.width = W; c.height = H;
    const g2 = c.getContext('2d');
    g2.imageSmoothingQuality = 'high';
    if (outline) {
      const steps = 16, r = outlinePx * s;
      for (const it of items) {
        const og = this._glyph(it.ch, outline);
        for (let i = 0; i < steps; i++) {
          const a = (i / steps) * Math.PI * 2;
          g2.drawImage(og, pad + it.x + Math.cos(a) * r, pad + it.y + Math.sin(a) * r, it.w, it.h);
        }
      }
    }
    for (const it of items) g2.drawImage(this._glyph(it.ch, fill), pad + it.x, pad + it.y, it.w, it.h);
    return c;
  }
}
