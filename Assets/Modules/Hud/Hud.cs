using System;
using System.Collections.Generic;
using NatureCalls.Map;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.UI
{
    internal static class Hud
    {
        private static readonly Dictionary<Type, Action<Playground>> installers = new();
        internal static Playground World { get; private set; }

        internal static void Register<T>(string name, Func<MapRules, bool> visible) where T : MonoBehaviour
        {
            installers[typeof(T)] = world =>
            {
                if (!visible(MapRules.Current)) return;
                var go = new GameObject(name, typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(go, world.gameObject.scene);
                go.AddComponent<T>();
            };
        }

        internal static void Attach(Playground world)
        {
            World = world;
            if (Core.RuntimeMode.Dedicated || !Application.isEditor && Application.isBatchMode) return;
            foreach (var install in installers.Values) install(world);
            if (MapRules.Current.Prison || MapRules.Current.Space || world.SpacePractice)
                MatchExit.Ensure(world);
        }

        internal static void Detach(Playground world)
        {
            if (World == world) World = null;
        }

        // Prefab views keep their serialized UI bindings and register only their visibility.
        private static readonly Dictionary<Type, Func<MapRules, bool>> visibility = new();
        internal static void Register<T>(Func<MapRules, bool> visible) => visibility[typeof(T)] = visible;
        internal static bool Visible<T>() => visibility.TryGetValue(typeof(T), out var test) && test(MapRules.Current);
        internal static bool ShowBars => Player.MatchContext.Phase == Player.MatchPhase.None;
    }
}
