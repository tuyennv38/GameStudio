// Asset table: keys like "Characters/burger_unit_c" -> Sprite. Built by the Editor setup (ProjectSetup) so
// builds do not depend on Resources paths. Port of src/view/Assets.js.
using System.Collections.Generic;
using UnityEngine;

namespace __NS__
{
    [CreateAssetMenu(menuName = "__NS__/Assets Table")]
    public sealed class GameAssets : ScriptableObject
    {
        public List<string> Keys = new List<string>();
        public List<Sprite> Sprites = new List<Sprite>();
        public TextAsset LevelJson;

        private Dictionary<string, Sprite> _map;

        public Sprite Get(string key)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, Sprite>();
                for (int i = 0; i < Keys.Count; i++) _map[Keys[i]] = Sprites[i];
            }
            Sprite s;
            if (!_map.TryGetValue(key, out s)) throw new KeyNotFoundException("__NS__ asset not found: " + key);
            return s;
        }
    }
}
