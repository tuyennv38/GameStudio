// BossView: far = cluster of small apples with label "20"; near = one big apple that changes face.
// States come from gameplay: smile -> angry (anticipation, FX-06) -> panic (fight, FX-07) -> dead (FX-08).
// Unity: BossView MonoBehaviour (SpriteRenderer + Animator/tween for squash) + CountBadge child.
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

const C = GameConfig.colors;
const S = GameConfig.sprites;

export class BossView {
  constructor({ stage, assets, labels, game, bus, fx }) {
    this.stage = stage; this.assets = assets; this.labels = labels; this.game = game; this.fx = fx;
    this.root = new THREE.Group(); stage.scene.add(this.root);
    const mk = (path) => { const m = new THREE.SpriteMaterial({ map: assets.texture(path), transparent: true, depthWrite: false }); return m; };
    this.mats = { smile: mk(S.bossSmile), angry: mk(S.bossAngry), panic: mk(S.bossPanic), open: mk(S.bossOpen) };
    this.big = new THREE.Sprite(this.mats.smile); this.big.center.set(0.5, 0); this.root.add(this.big);
    // far cluster (E10): 7 mini apples
    this.cluster = new THREE.Group(); this.root.add(this.cluster);
    const off = [[0, 0], [-0.55, 0.25], [0.55, 0.25], [-0.3, -0.35], [0.3, -0.35], [-0.9, -0.2], [0.9, -0.2]];
    this.minis = off.map(([ox, oz]) => {
      const s = new THREE.Sprite(this.mats.smile); s.center.set(0.5, 0); this.cluster.add(s); s.userData = { ox, oz }; return s;
    });
    this.badge = labels.makeSprite(labels.badge('20', C.enemyRed), 0.9);
    this.badge.material.depthTest = false; this.badge.renderOrder = 10; this.root.add(this.badge);
    this.badgeText = ''; this.shownCount = 20; this.targetCount = 20;
    this.squash = 1; this.dead = false; this.deadT = 0; this.state = 'smile';
    bus.on('boss:state', (e) => this.setState(e.state));
    bus.on('boss:count', (e) => { this.hp = e.count; });
    this.hitT = 1; this.shownHp = this.game.level.boss.count;
    bus.on('boss:hit', () => { this.hitT = 0; });
    bus.on('reset', () => this.onReset());
    this.hp = this.game.level.boss.count;
  }

  get boss() { return this.game.level.boss; } // levels differ (position, hp), and reset() re-creates the object

  onReset() {
    this.dead = false; this.deadT = 0; this.squash = 1; this.state = 'smile'; this.hp = this.game.level.boss.count; this.shownHp = this.hp;
    this.shownCount = 20; this.targetCount = 20; this.big.material = this.mats.smile; this.big.visible = true;
  }

  setState(s) {
    this.state = s;
    if (s === 'dead') { this.dead = true; this.deadT = 0; return; }
    this.big.material = this.mats[s === 'angry' ? 'angry' : s === 'panic' ? 'panic' : 'smile'];
  }

  update(dt) {
    const g = this.game, b = this.boss, bz = b.z;
    const dist = bz - g.z;
    // label 20 -> 40 as the cluster "eats" the gate in front (INF, spec 6): ramps when we get close
    this.targetCount = dist < 70 ? b.count : 20;
    this.shownCount += (this.targetCount - this.shownCount) * Math.min(1, dt * 4);
    const near = dist < 38 || this.state !== 'smile' || this.dead;
    this.cluster.visible = !near && !this.dead;
    const bigH = 2.6;
    if (this.dead) {
      this.deadT += dt;
      // FX-08: squash flat quickly, then shatter
      const t = Math.min(1, this.deadT / 0.18);
      this.squash = 1 - 0.85 * t;
      if (!this._shattered && t >= 1) { this._shattered = true; this.fx.shatter(0, bigH * 0.45, bz); this.big.visible = false; }
      this.badge.visible = false;
    } else {
      this._shattered = false;
      this.big.visible = near;
      const hpRatio = Math.max(0, this.hp) / b.count;
      const target = this.state === 'panic' ? 0.4 + 0.6 * hpRatio : 1;
      this.squash += (target - this.squash) * Math.min(1, dt * 14);
    }
    const aspect = 214 / 240;
    // hit reaction: a quick squeeze (wider, shorter) and a little shake each time a wave of units slams into the apple
    let hk = 0;
    if (this.hitT < 1) { this.hitT = Math.min(1, this.hitT + dt / 0.16); hk = Math.sin(Math.PI * this.hitT); }
    this.big.scale.set(bigH * aspect * (1 + (1 - this.squash) * 0.45) * (1 + 0.09 * hk), bigH * this.squash * (1 - 0.1 * hk), 1);
    setThree(this.big, hk * 0.06 * (this.hitT < 0.5 ? 1 : -1), 0, bz + 0.25 * hk);
    // cluster
    const mh = 0.8;
    for (const s of this.minis) { s.scale.set(mh * 0.85, mh, 1); setThree(s, s.userData.ox, 0, bz + s.userData.oz); }
    // badge
    if (!this.dead) {
      this.badge.visible = true;
      this.shownHp += (this.hp - this.shownHp) * Math.min(1, dt * 10); if (Math.abs(this.hp - this.shownHp) < 0.5) this.shownHp = this.hp; // follows the units that land
      const txt = String(Math.max(0, Math.round(this.state === 'panic' ? this.shownHp : this.shownCount)));
      if (txt !== this.badgeText) { this.labels.setSpriteTexture(this.badge, this.labels.badge(txt, C.enemyRed), near ? 0.9 : 0.7); this.badgeText = txt; }
      setThree(this.badge, 0, near ? bigH * this.squash + 0.7 : 1.45, bz);
    }
  }
}
