using UnityEngine;

namespace NatureCalls.Facility
{
    // Local tactile feedback. The ordinary interaction still decides whether the action succeeds.
    public readonly struct PalaceTouch
    {
        private readonly float time;
        private readonly bool sampled;
        public readonly float Strength;
        public readonly Vector3 Offset;

        public PalaceTouch(Vector3 offset, float speed, float seconds)
        {
            time=Time.unscaledTime;
            sampled=true;
            Offset=Vector3.ClampMagnitude(offset,1);
            Strength=Mathf.Clamp01(.64f*speed/2.6f+.36f*seconds/.24f);
        }

        public static PalaceTouch Measure(IInteractable target, Vector3 point, float speed, float seconds)
        {
            var t=target.Target;
            var shape=target switch
            {
                Door door => door.Panel,
                HingedContainer cabinet => cabinet.Shape,
                FixtureSwitch toggle => toggle.Shape,
                _ => t.GetComponent<Collider>()
            };
            var center=shape ? shape.bounds.center : target.AimPoint;
            var scale=shape ? Mathf.Max(.04f,shape.bounds.extents.magnitude) : .45f;
            var offset=t.InverseTransformDirection(point-center)/scale;
            if(shape is BoxCollider box)
            {
                var p=box.transform.InverseTransformPoint(point)-box.center;
                var half=box.size*.5f;
                offset=new Vector3(p.x/Mathf.Max(half.x,.01f),p.y/Mathf.Max(half.y,.01f),p.z/Mathf.Max(half.z,.01f));
            }
            return new PalaceTouch(offset,speed,seconds);
        }

        public bool Fresh => sampled && Time.unscaledTime-time<.65f;
        public float Force => Fresh?Strength:.45f;
        public float Side => Fresh?Offset.x:0;
    }

    // Closed-form underdamped oscillator, including the carried velocity when the goal reverses.
    public struct PalaceSpring
    {
        public float Position { get; private set; }
        public float Velocity { get; private set; }
        public void Reset(float value, float speed=0) { Position=value; Velocity=speed; }
        public float Advance(float target,float seconds,float decay,float frequency)
        {
            if(seconds<=0)return Position;
            float x=Position-target;
            float phase=frequency*seconds;
            float weight=Mathf.Exp(-decay*seconds);
            float a=weight*Mathf.Cos(phase), b=weight*Mathf.Sin(phase)/frequency;
            Position=target+x*a+(Velocity+decay*x)*b;
            Velocity=Velocity*a-(decay*Velocity+(decay*decay+frequency*frequency)*x)*b;
            if(Mathf.Abs(Position-target)<.0002f && Mathf.Abs(Velocity)<.002f) Reset(target);
            return Position;
        }
    }
}
