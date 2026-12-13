using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Map
{
    internal sealed class Observer
    {
        internal float[] visits = System.Array.Empty<float>();
        internal float[] visitDurations = System.Array.Empty<float>();
        internal void Schedule(System.Random random, float Duration)
        {
            var starts=new List<float>();var durations=new List<float>();float next=0;
            while(true)
            {
                next+=25+(float)random.NextDouble()*15;
                if(next>=Duration)break;
                float open=6+(float)random.NextDouble()*4;
                starts.Add(next);durations.Add(open);next+=open;
            }
            visits=starts.ToArray();visitDurations=durations.ToArray();
        }
        internal float Sample(float Elapsed, out int VisitsStarted)
        {
            float EyeAlpha = 0;
            VisitsStarted = 0;
            for(int i=0;i<visits.Length;i++)
            {
                float start=visits[i],duration=visitDurations[i];
                if(Elapsed>=start)VisitsStarted++;
                float age=Elapsed-start;
                if(age>=0 && age<duration)EyeAlpha=Mathf.Max(EyeAlpha,Mathf.SmoothStep(0,1,Mathf.Min(age/2,(duration-age)/2)));
            }
            return EyeAlpha;
        }
    }
}
