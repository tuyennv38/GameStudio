// Asset table: keys like "Characters/burger_unit_c" -> Sprite. Built by the Editor setup (FoodRunSetup) so
// builds do not depend on Resources paths. Port of src/view/Assets.js.
using System.Collections.Generic;
using UnityEngine;

namespace FoodRun
{
    [CreateAssetMenu(menuName = "FoodRun/Assets Table")]
    public sealed class FoodRunAssets : ScriptableObject
    {
        public List<string> Keys = new List<string>();
        public List<Sprite> Sprites = new List<Sprite>();
        public TextAsset LevelJson;                              // level 1
        public List<TextAsset> MoreLevels = new List<TextAsset>(); // level 2, 3, ... (played in order, NEXT LEVEL cycles)

        private Dictionary<string, Sprite> _map;

        public Sprite Get(string key)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, Sprite>();
                for (int i = 0; i < Keys.Count; i++) _map[Keys[i]] = Sprites[i];
            }
            Sprite s;
            if (!_map.TryGetValue(key, out s)) throw new KeyNotFoundException("FoodRun asset not found: " + key);
            return s;
        }
    }
}
