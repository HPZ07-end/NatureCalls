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
            StopAllCoroutines();
            StartCoroutine(Run(done));
        }

        private IEnumerator Run(Action done)
        {
            if (Leaf != null)
            {
                var from = Leaf.localRotation;
                var to = from * Quaternion.Euler(0, OpenAngle, 0);
                for (float elapsed = 0; elapsed < Seconds; elapsed += Time.deltaTime)
                {
                    Leaf.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, elapsed / Seconds));
                    yield return null;
                }
                Leaf.localRotation = to;
            }
            done?.Invoke();
        }
    }
}
