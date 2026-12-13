using System.Linq;
using UnityEngine;

namespace NatureCalls.Facility
{
    // Scene-local progress projection. Each point's server-owned completion count is the source of truth.
    public sealed class RepairManager : MonoBehaviour
    {
        private RepairPoint[] points;
        private void Start() => points = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<RepairPoint>(true)).ToArray();
        public int CompletedRepairs => points == null ? 0 : points.Sum(p => (int)p.CompletionCount);
        public int FaultsRemaining => points == null ? 0 : points.Count(p => p.State != RepairState.Normal);
    }
}
