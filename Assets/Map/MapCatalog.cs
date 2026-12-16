using System;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>
    /// Maps the host can choose after a game starts. Each entry is a scene with a <see cref="Playground"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "NatureCalls/Map Catalog", fileName = "MapCatalog")]
    public sealed class MapCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public MapRules Rules;
            public string DisplayName;
            public string ScenePath;
            [Min(1)] public float RoundSeconds = Core.RoundClock.DefaultSeconds;
        }

        public const string SpaceScene = "Assets/Scenes/SpaceMapV2Prototype.unity";

        // Keep the movement preview opt-in even when more maps are appended.
        public int ResolveChoice(int choice, Func<int, int> nextRandom)
        {
            if (choice != Core.MapSelection.Random)
                return Core.MapSelection.Resolve(choice, Count, nextRandom);
            int preview = Array.FindIndex(maps, entry => entry.ScenePath == SpaceScene);
            int index = Core.MapSelection.Resolve(choice, preview < 0 ? Count : Count - 1, nextRandom);
            return preview >= 0 && index >= preview ? index + 1 : index;
        }

        public const string RandomName = "随机地图";

        [SerializeField] private Entry[] maps = Array.Empty<Entry>();

        public MapRules Default, DressingRoom;
        public MapRules Resolve(string path)
        {
            if (path == "Assets/Scenes/DressingRoom.unity") return DressingRoom;
            foreach (var map in maps)
                if (map.ScenePath == path && map.Rules) return map.Rules;
            return Default;
        }

        public int Count => maps.Length;
        public Entry this[int index] => maps[index];

        public void SetMaps(Entry[] value) => maps = value ?? Array.Empty<Entry>();
    }
}
