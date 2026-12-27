using System;
using System.Collections;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Departure: the map door swings open, then the client reports that it is ready to load.</summary>
    public sealed class LobbyDeparture : MonoBehaviour
    {
        public Transform Leaf;
        public float OpenAngle = -100;
        public float Seconds = 1.2f;

        public void PlayDeparture(Action done)
        {
            if (!isActiveAndEnabled) { done?.Invoke(); return; }
            if (running) return;
            running = true;
            StartCoroutine(Run(done));
        }

        private bool running;

        private IEnumerator Run(Action done)
        {
            if (Leaf != null)
            {
                var rig = UI.Hud.World?.Camera;
                var eye = rig != null && rig.Output != null ? rig.Output.transform : null;
                var start = eye != null ? eye.position : Vector3.zero;
                var rotation = eye != null ? eye.rotation : Quaternion.identity;
                bool following = rig != null && rig.Brain != null && rig.Brain.enabled;
                if (following) rig.Brain.enabled = false;
                var threshold = Leaf.TransformPoint(0, 1.48f, .55f);
                var forward = Leaf.right;
                var from = Leaf.localRotation;
                var to = from * Quaternion.Euler(0, OpenAngle, 0);
                for (float elapsed = 0; elapsed < Seconds; elapsed += Time.unscaledDeltaTime)
                {
                    float t = elapsed / Seconds;
                    Leaf.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t * 1.6f));
                    if (eye != null)
                    {
                        var approach = Vector3.Lerp(start, threshold - forward * 1.15f, Mathf.SmoothStep(0, 1, t * 2));
                        eye.SetPositionAndRotation(Vector3.Lerp(approach, threshold + forward * .65f,
                            Mathf.SmoothStep(0, 1, t * 2 - 1)), Quaternion.Slerp(rotation,
                            Quaternion.LookRotation(forward), Mathf.SmoothStep(0, 1, t * 2)));
                    }
                    yield return null;
                }
                Leaf.localRotation = to;
                if (following && rig != null) rig.Brain.enabled = true;
            }
            UI.RoomLoading.Show();
            yield return null;
            done?.Invoke();
            running = false;
        }
    }
}
