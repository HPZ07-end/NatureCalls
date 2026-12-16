using UnityEngine;

namespace NatureCalls.Tasks
{
    /// <summary>Authoring marker for a task's scene station and its floor elevation.</summary>
    public sealed class PalaceTaskStation : MonoBehaviour
    {
        public string TaskId;
        public string Room;
        public float FloorY;
    }
}
