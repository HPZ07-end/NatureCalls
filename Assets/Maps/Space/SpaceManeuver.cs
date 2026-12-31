using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Map
{
    internal readonly struct SpaceLeakPull
    {
        private readonly Vector3 center;
        internal readonly bool Active;
        internal SpaceLeakPull(SpaceWallRepair wall)
        {
            Active = wall && wall.Leaking;
            center = Active ? wall.AimPoint : default;
        }

        internal static float Speed(float distance) =>
            distance >= 5f ? 0 : Mathf.Min(1.6f, (5f - distance) * .6f);

        private Vector3 Step(Rigidbody body, float clearance)
        {
            var delta = center - body.position;
            float distance = delta.magnitude;
            if (distance <= clearance || distance >= 5f) return default;
            var direction = delta / distance;
            float step = Mathf.Min(distance - clearance, Speed(distance) * Time.fixedDeltaTime);
            if (body.SweepTest(direction, out _, step, QueryTriggerInteraction.Ignore)) return default;
            return direction * step;
        }

        internal void Pull(Item item)
        {
            if (!Active || !item || item.Stored || item.IsPickedUp || !item.isActiveAndEnabled ||
                !item.TryGetComponent<Rigidbody>(out var body)) return;
            var step = Step(body, .85f);
            if (step != Vector3.zero && SpaceRepairItem.CanRestAt(item, body.position + step, body.rotation))
                body.position += step;
        }

        internal void Pull(SpaceWasteBounce piece)
        {
            if (!Active || !piece || piece.Attached || !piece.TryGetComponent<Rigidbody>(out var body) ||
                body.isKinematic) return;
            var step = Step(body, .28f);
            if (step != Vector3.zero) body.position += step;
        }
    }

    // All participants derive the same phase and world-space direction from the round clock.
    internal readonly struct SpaceManeuver
    {
        private const int Warning = 10, Duration = 3;
        private static readonly (int start, Vector3 direction)[] Slots =
        {
            (45, Vector3.right), (185, Vector3.back), (325, Vector3.left)
        };
        internal static System.Collections.Generic.IEnumerable<float> EventTimes => System.Array.ConvertAll(Slots, slot => (float)slot.start);
        internal readonly Vector3 Direction;
        internal readonly int Seconds;
        internal readonly float Elapsed;
        internal float Speed => Mathf.Min(7f, Elapsed * 14f);
        internal const float Damage = 5f;
        internal readonly bool Active;
        internal bool VoiceDue => Pending && Seconds <= 5;
        internal bool Pending => Seconds > 0 && !Active;
        private SpaceManeuver(Vector3 direction, double offset)
        {
            Direction = direction;
            Active = offset >= 0;
            Elapsed = Mathf.Max(0f, (float)offset);
            Seconds = (int)System.Math.Ceiling((Active ? Duration : 0) - offset);
        }

        internal static SpaceManeuver At(double remaining)
        {
            double elapsed = SpacePracticeRound.Duration - remaining;
            foreach (var slot in Slots)
            {
                double offset = elapsed - slot.start;
                if (offset >= -Warning && offset < Duration) return new SpaceManeuver(slot.direction, offset);
            }
            return default;
        }

        internal string Message(bool secured)
        {
            if (Seconds == 0) return "";
            string status = secured ? "已固定" : "对准扶手按 E 抓紧，或进入胶囊";
            return Active ? $"空间站变轨中 · 剩余 {Seconds} 秒 · {status}" : $"空间站将在 {Seconds} 秒后变轨 · {status}";
        }

        internal void PushTool(Item item, float dt)
        {
            if (!Active || !item || item.IsPickedUp || item.Stored || !item.isActiveAndEnabled ||
                !item.TryGetComponent<Rigidbody>(out var body)) return;
            if (!body.isKinematic)
            {
                body.AddForce(Direction * 2f, ForceMode.Acceleration);
                return;
            }
            var target = body.position + Direction * (Mathf.Min(4f, Speed) * dt);
            if (SpaceRepairItem.CanRestAt(item, target, body.rotation)) body.position = target;
        }
    }
}
