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

        // IMGUI is drawn independently of Canvas sorting. Both paths must follow
        // the local camera owner, including offline Space where Round is None.
        internal static bool ControlsOpen
        {
            get
            {
                var player = World && World.Camera ? World.Camera.Target : null;
                if (!player || !player.Controlled || !player.TryGetComponent<Input.PlayerInput>(out var input) ||
                    !input.ShowingControls || Match.Frozen) return false;
                return !SpaceEnded;
            }
        }

        // Space reports its ending through its own result, in practice and online, not through Match.
        internal static bool SpaceEnded => World && World.SpacePractice
            ? World.TryGetComponent<SpacePracticeRound>(out var round) && round.Result.Ended
            : MapRules.Current.Space && Network.Facilities.Current && Network.Facilities.Current.Result.Ended;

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
