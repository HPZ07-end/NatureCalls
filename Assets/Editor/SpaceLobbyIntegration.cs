using System.Linq;
using NatureCalls.Map;
using UnityEditor;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static class SpaceLobbyIntegration
    {
        [MenuItem("NatureCalls/Space/Register lobby map")]
        public static void Register()
        {
            const string path = "Assets/Map/Rules/Space.asset";
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(MapCatalog.SpaceScene))
                throw new System.InvalidOperationException("Space scene missing");
            var rules = AssetDatabase.LoadAssetAtPath<MapRules>(path);
            if (!rules)
            {
                rules = ScriptableObject.CreateInstance<MapRules>();
                rules.BodyControl = BodyControl.Classic;
                rules.Roles = rules.UrgeWaves = rules.RandomEvents = false;
                AssetDatabase.CreateAsset(rules, path);
            }
            if (rules.Round != RoundMode.Space || !rules.Clothing || !rules.OverviewCamera)
            {
                rules.Clothing = rules.OverviewCamera = true;
                rules.Round = RoundMode.Space;
                EditorUtility.SetDirty(rules);
                AssetDatabase.SaveAssetIfDirty(rules);
            }
            var catalog = AssetDatabase.LoadAssetAtPath<MapCatalog>("Assets/Resources/MapCatalog.asset");
            var entries = Enumerable.Range(0, catalog.Count).Select(i => catalog[i]).ToList();
            var entry = entries.SingleOrDefault(e => e.ScenePath == MapCatalog.SpaceScene);
            if (entry == null)
            {
                entry = new MapCatalog.Entry { ScenePath = MapCatalog.SpaceScene, Rules = rules, RoundSeconds = NatureCalls.Core.RoundClock.MapSeconds };
                entries.Add(entry);
            }
            if (entry.DisplayName != "太空" || entry.RoundSeconds != NatureCalls.Core.RoundClock.MapSeconds || entry.Rules != rules)
            {
                entry.DisplayName = "太空";
                entry.RoundSeconds = NatureCalls.Core.RoundClock.MapSeconds;
                entry.Rules = rules;
                catalog.SetMaps(entries.ToArray());
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            var scenes = EditorBuildSettings.scenes.ToList();
            var existing = scenes.SingleOrDefault(s => s.path == MapCatalog.SpaceScene);
            if (existing == null) scenes.Add(new EditorBuildSettingsScene(MapCatalog.SpaceScene, true));
            else existing.enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
