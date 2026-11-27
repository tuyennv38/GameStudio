// Stage: renderer + camera rig. Unity: Main Camera + CameraFollow MonoBehaviour (Cinemachine optional).
import * as THREE from 'three';
import { GameConfig } from '../config/GameConfig.js';
import { setThree } from '../core/Coords.js';

export class Stage {
  constructor(container, canvas) {
    this.container = container;
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, preserveDrawingBuffer: true });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.scene = new THREE.Scene();
    const cc = GameConfig.camera;
    this.camera = new THREE.PerspectiveCamera(cc.fov, 0.45, 0.1, 400);
    this.camScale = 1; this._camScale = 1;
    this.camZ = 0; this.dolly = { y: 0, z: 0, t: 1, from: { y: 0, z: 0 }, dur: 1 };
    this.resize();
    new ResizeObserver(() => this.resize()).observe(container);
  }

  resize() {
    const w = Math.max(1, this.container.clientWidth), h = Math.max(1, this.container.clientHeight);
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
  }

  startDolly(duration) { this.dolly.from = { y: this.dolly.y, z: this.dolly.z }; this.dolly.t = 0; this.dolly.dur = duration; }
  resetDolly() { this.dolly = { y: 0, z: 0, t: 1, from: { y: 0, z: 0 }, dur: 1 }; }

  // follow group z (FX-02) and dolly up at the finish (FX-11)
  update(dt, groupZ, snap = false) {
    const cc = GameConfig.camera;
    if (snap) this.camZ = groupZ; else this.camZ += (groupZ - this.camZ) * (1 - Math.exp(-dt / cc.followLag));
    this._camScale += (this.camScale - this._camScale) * (snap ? 1 : 1 - Math.exp(-dt / 0.4)); const cs = this._camScale; // eases when the level changes
    const d = this.dolly;
    if (d.t < 1) {
      d.t = Math.min(1, d.t + dt / d.dur);
      const e = d.t * d.t * (3 - 2 * d.t);
      d.y = d.from.y + (cc.dolly.y - d.from.y) * e;
      d.z = d.from.z + (cc.dolly.z - d.from.z) * e;
    }
    setThree(this.camera, cc.offset.x, (cc.offset.y + d.y) * cs, this.camZ + (cc.offset.z + d.z) * cs);
    this.camera.lookAt(0, 0, -(this.camZ + cc.lookAhead * cs));
  }

  render() { this.renderer.render(this.scene, this.camera); }
}
