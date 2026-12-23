using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Audio
{
    /// <summary>Sound follows committed shared state. Repeated snapshots and initial state are silent.</summary>
    public sealed class InteractionAudio : MonoBehaviour
    {
        private readonly int[] counts = new int[Enum.GetValues(typeof(Sound)).Length];
        private readonly List<Action> watches = new();

        private void Start()
        {
            if (!MapRules.Current.InteractionAudio || Core.RuntimeMode.Dedicated) { enabled = false; return; }
            Watch<HingedContainer, bool>(c => c.IsOpen, (c, _) => Play(Sound.Cabinet, c.transform.position));
            Watch<Door, bool>(d => d.IsOpen, (d, _) => Play(Sound.Door, d.transform.position));
            Watch<StallDoor, StallDoorState>(d => d.State, (d, _) => Play(Sound.Door, d.transform.position));
            Watch<FixtureSwitch, bool>(s => s.IsOn,
                (s, on) => Play(on && s.Sink ? Sound.Splash : Sound.Switch, s.transform.position));
            Watch<Toilet, int>(t => t.FlushCount, (t, _) => Play(Sound.Flush, t.transform.position));
            Watch<Toilet, bool>(t => t.IsBackflow, (t, on) => { if (on) Play(Sound.Jam, t.transform.position); });
            Watch<Item, Movement>(i => i.PickedUpBy, Carried);
        }

        private void Carried(Item item, Movement holder)
        {
            if (holder) Play(Sound.Pickup, holder.transform.position);
            else if (!item.Stored)
            {
                bool flying = item.IsFollowing || item.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic;
                Play(flying ? Sound.Throw : Sound.Release, item.transform.position);
            }
        }

        /// <summary>Remembers every scene instance's current state and reports later changes on each poll.</summary>
        private void Watch<T, TState>(Func<T, TState> read, Action<T, TState> changed) where T : Component
        {
            var sources = gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
            var last = sources.Select(read).ToArray();
            watches.Add(() =>
            {
                for (int i = 0; i < sources.Length; i++)
                {
                    if (!sources[i]) continue;
                    var now = read(sources[i]);
                    if (Same(last[i], now)) continue;
                    last[i] = now;
                    changed(sources[i], now);
                }
            });
        }

        // Unity treats a destroyed object as null, so a despawned holder is not a second change.
        private static bool Same<TState>(TState a, TState b) =>
            typeof(UnityEngine.Object).IsAssignableFrom(typeof(TState))
                ? (a as UnityEngine.Object) == (b as UnityEngine.Object)
                : EqualityComparer<TState>.Default.Equals(a, b);

        private void LateUpdate() => Poll();
        public void Poll() { foreach (var watch in watches) watch(); }
        internal int Count(Sound sound) => counts[(int)sound];
        public void PlayFeedback(Vector3 at) => Play(Sound.Feedback, at);

        private void Play(Sound sound, Vector3 at)
        {
            counts[(int)sound]++;
            GameAudio.Play(sound, at);
        }
    }
}
