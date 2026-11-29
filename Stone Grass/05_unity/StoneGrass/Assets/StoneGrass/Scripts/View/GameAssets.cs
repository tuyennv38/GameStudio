// Asset table: sprites ("UI/Star") and GLB meshes ("Models/Mower") -> objects, plus level.json. Built by the Editor setup
// (ProjectSetup) so builds do not depend on Resources paths. Port of src/view/Assets.js (models/sprites keys = GameConfig.Models/Sprites).
using System.Collections.Generic;
using UnityEngine;

namespace StoneGrass
{
    [CreateAssetMenu(menuName = "StoneGrass/Assets Table")]
    public sealed class GameAssets : ScriptableObject
    {
        public List<string> Keys = new List<string>();
        public List<Sprite> Sprites = new List<Sprite>();
        public List<string> MeshKeys = new List<string>();
        public List<Mesh> Meshes = new List<Mesh>();
        public TextAsset LevelJson;

        private Dictionary<string, Sprite> _map; private Dictionary<string, Mesh> _meshes;

        private static string Path(string[][] table, string key)
        {
            for (int i = 0; i < table.Length; i++) if (table[i][0] == key) { string p = table[i][1]; return p.Substring(0, p.LastIndexOf('.')); }
            throw new KeyNotFoundException("StoneGrass config key not found: " + key);
        }

        // sprite by GameConfig.sprites key (e.g. "joystickRing")
        public Sprite GetSprite(string key)
        {
            if (_map == null) { _map = new Dictionary<string, Sprite>(); for (int i = 0; i < Keys.Count; i++) _map[Keys[i]] = Sprites[i]; }
            Sprite s;
            if (!_map.TryGetValue(Path(GameConfig.Sprites, key), out s)) throw new KeyNotFoundException("sprite not loaded: " + key);
            return s;
        }

        // mesh by GameConfig.models key (e.g. "mower"); the GLB importer already mirrored it into gameplay axes
        public Mesh GetMesh(string key)
        {
            if (_meshes == null) { _meshes = new Dictionary<string, Mesh>(); for (int i = 0; i < MeshKeys.Count; i++) _meshes[MeshKeys[i]] = Meshes[i]; }
            Mesh m;
            if (!_meshes.TryGetValue(Path(GameConfig.Models, key), out m)) throw new KeyNotFoundException("model not loaded: " + key);
            return m;
        }

        // GLB without COLOR_0 (GrassBlade, Factory): the importer marks the mesh name
        public bool HasColor(string key) { return !GetMesh(key).name.EndsWith(":nocolor"); }
    }
}
