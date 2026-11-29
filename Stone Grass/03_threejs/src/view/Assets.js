// Asset loading. Unity: Addressables/Resources + model/sprite importers (see UNITY_PORTING.md).
// GLB: one mesh per file (verified); we keep geometry + whether it has vertex colours and build the materials in the view.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { GameConfig } from '../config/GameConfig.js';

const ART = '/assets/StoneGrass/Art/';

function loadImage(url) {
  return new Promise((res, rej) => {
    const im = new Image();
    im.onload = () => res(im);
    im.onerror = () => rej(new Error('failed ' + url));
    im.src = url;
  });
}

export class Assets {
  constructor() { this.images = new Map(); this.textures = new Map(); this.meshes = new Map(); }

  async loadAll() {
    const loader = new GLTFLoader();
    await Promise.all([
      ...Object.entries(GameConfig.models).map(async ([key, path]) => {
        const gltf = await loader.loadAsync(ART + path);
        let mesh = null;
        gltf.scene.traverse((o) => { if (o.isMesh && !mesh) mesh = o; });
        if (!mesh) throw new Error('no mesh in ' + path);
        const geometry = mesh.geometry.clone();
        mesh.updateMatrix(); geometry.applyMatrix4(mesh.matrix); // bake the node transform, if any
        this.meshes.set(key, { geometry, hasColor: !!geometry.attributes.color });
      }),
      ...Object.entries(GameConfig.sprites).map(async ([key, path]) => this.images.set(key, await loadImage(ART + path))),
    ]);
    this.levelData = await (await fetch('/assets/StoneGrass/Data/level.json')).json();
  }

  mesh(key) { const m = this.meshes.get(key); if (!m) throw new Error('model not loaded: ' + key); return m; }
  image(key) { const i = this.images.get(key); if (!i) throw new Error('sprite not loaded: ' + key); return i; }

  texture(key) {
    let t = this.textures.get(key);
    if (!t) {
      t = new THREE.Texture(this.image(key));
      t.colorSpace = THREE.SRGBColorSpace;
      t.needsUpdate = true;
      this.textures.set(key, t);
    }
    return t;
  }
}
