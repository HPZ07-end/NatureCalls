using UnityEngine;
namespace NatureCalls.Facility
{
    // Legacy scene plumbing only. Keep serialized pipe links until the scene artwork is replaced.
    public sealed class Urinal : MonoBehaviour, IWaterFixture
    {
        public Vector3 Center;
        public Vector3 Front;
        public Vector3 TargetCenter => transform.TransformPoint(Center);
        public Vector3 FrontPosition => transform.TransformPoint(Front);
        [SerializeField] private Pipe pipe;
        public Pipe ConnectedPipe => pipe;
        public void SetPipe(Pipe value) => pipe = value;
        public void Backflow() => MessSinkRegistry.Current?.AddMess(Core.MessKind.Puddle, FrontPosition);
    }
}
