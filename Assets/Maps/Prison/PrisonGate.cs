using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>A barred door that swings on its hinge. The collider switches at once, the bars follow.</summary>
    public sealed class PrisonGate : MonoBehaviour
    {
        public BoxCollider Solid;
        public Transform Leaf;
        public float OpenYaw, ClosedYaw;
        public bool Open { get; private set; } = true;
        /// <summary>Opens or closes for everybody.</summary>
        public void Set(bool open)
        {
            Solid.enabled = !open;
            Show(open);
        }
        /// <summary>Only moves the bars. Who may pass is decided per player.</summary>
        public void Show(bool open) => Open = open;
        void Update() => Leaf.localRotation = Quaternion.RotateTowards(Leaf.localRotation,
            Quaternion.Euler(0, Open ? OpenYaw : ClosedYaw, 0), 260 * Time.deltaTime);
    }
}
