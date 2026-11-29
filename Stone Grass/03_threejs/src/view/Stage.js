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
    this.scene.background = new THREE.Color(GameConfig.colors.sky);
    const cc = GameConfig.camera;
    this.camera = new THREE.PerspectiveCamera(cc.fov, 0.45, 0.1, 300);
    this.fx = 0; this.fz = 0; this.shift = 0; // followed point and the sideways shift that reveals the factory (FX-05)
    this.resize();
    new ResizeObserver(() => this.resize()).observe(container);
    this._v = new THREE.Vector3();
  }

  resize() {
    const w = Math.max(1, this.container.clientWidth), h = Math.max(1, this.container.clientHeight);
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
  }

  // follow the mower (gameplay x,z) with a lag; slide sideways while selling (FX-05)
  update(dt, game, snap = false) {
    const cc = GameConfig.camera;
    const k = snap ? 1 : 1 - Math.exp(-dt / cc.followLag);
    this.fx += (game.x - this.fx) * k; this.fz += (game.z - this.fz) * k;
    const ts = game.state === 'Selling' ? cc.sellShiftX : 0;
    this.shift += (ts - this.shift) * (snap ? 1 : 1 - Math.exp(-dt / (cc.sellShiftTime / 3)));
    const cx = this.fx + this.shift;
    setThree(this.camera, cx + cc.offset.x, cc.offset.y, this.fz + cc.offset.z);
    this.camera.lookAt(cx, 0, -(this.fz + cc.lookAhead));
  }

  // gameplay point -> position in % of the stage (for the HUD floating texts)
  project(x, y, z, out) {
    this.camera.updateMatrixWorld();
    this._v.set(x, y, -z).project(this.camera);
    out.x = (this._v.x * 0.5 + 0.5) * 100; out.y = (1 - (this._v.y * 0.5 + 0.5)) * 100;
  }

  render() { this.renderer.render(this.scene, this.camera); }
}
