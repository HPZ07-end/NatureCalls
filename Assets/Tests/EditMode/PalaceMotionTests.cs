using NatureCalls.Facility;
using NUnit.Framework;
using UnityEngine;

namespace NatureCalls.Tests
{
    public sealed class PalaceMotionTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void ReversalRetainsSpeedAndSettlesAtTheSamePose(int fps)
        {
            var step=new PalaceSpring();
            var reference=new PalaceSpring();
            float dt=1f/fps;
            for(int i=0;i<fps/6;i++)step.Advance(1,dt,10,9);
            reference.Advance(1,(fps/6)*dt,10,9);
            Assert.That(step.Position,Is.EqualTo(reference.Position).Within(.00001f));
            Assert.That(step.Velocity,Is.Positive);
            float before=step.Position;
            Assert.That(step.Advance(0,.001f,10,9),Is.GreaterThan(before));
            for(int i=0;i<fps;i++)
                Assert.That(step.Advance(0,dt,10,9),Is.InRange(-.04f,1.04f));
            Assert.That(step.Position,Is.EqualTo(0).Within(.0002f));
        }

        [TestCase(11f)]
        [TestCase(16f)]
        public void DoorComesToRestWithinOneDegreeOfTheStop(float frequency)
        {
            var motion=new PalaceSpring();
            motion.Advance(1,.34f,17,frequency);
            Assert.That(90*Mathf.Abs(1-motion.Position),Is.LessThan(1));
        }

        [Test]
        public void OffCentreContactUsesTheMovingLeafAndLimitsTheImpulse()
        {
            var prop=new GameObject("Touch sample");
            try
            {
                prop.transform.rotation=Quaternion.Euler(0,83,0);
                var panel=prop.AddComponent<BoxCollider>();
                panel.center=Vector3.right*.55f;
                panel.size=new Vector3(1.1f,2,.1f);
                var door=prop.AddComponent<Door>();
                door.Leaf=prop.transform;
                door.Panel=panel;
                var light=PalaceTouch.Measure(door,prop.transform.TransformPoint(.1f,0,0),.13f,.035f);
                var hard=PalaceTouch.Measure(door,prop.transform.TransformPoint(1,0,0),8,.22f);
                Assert.That(light.Side,Is.LessThan(-.7f));
                Assert.That(hard.Side,Is.GreaterThan(.7f));
                Assert.That(light.Strength,Is.LessThan(.2f));
                Assert.That(hard.Strength,Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(prop); }
        }

        [Test]
        public void HarderGripProducesLargerDeflectionWithoutPersistentVibration()
        {
            var tap=new PalaceSpring();
            var lift=new PalaceSpring();
            tap.Reset(0,140);
            lift.Reset(0,280);
            Assert.That(lift.Advance(0,.05f,7.5f,22),Is.GreaterThan(tap.Advance(0,.05f,7.5f,22)));
            Assert.That(Mathf.Abs(lift.Advance(0,.9f,7.5f,22)),Is.LessThan(.15f));
        }
    }
}
