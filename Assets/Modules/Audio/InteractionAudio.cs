using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Audio
{
    /// <summary>Sound follows committed shared state. Repeated snapshots and initial state are silent.</summary>
    public sealed class InteractionAudio : MonoBehaviour
    {
        public enum Cue { Cabinet, Flush, Pickup, Door, Release, Throw, Feedback }
        private readonly Dictionary<HingedContainer,bool> cabinets=new();
        private readonly Dictionary<Door,bool> doors=new();
        private readonly Dictionary<Toilet,int> toilets=new();
        private readonly Dictionary<Item,Movement> items=new();
        private readonly Dictionary<Cue,AudioClip> clips=new();
        private readonly int[] counts=new int[System.Enum.GetValues(typeof(Cue)).Length];
        private HingedContainer[] cabinetKeys=System.Array.Empty<HingedContainer>();
        private Door[] doorKeys=System.Array.Empty<Door>();
        private Toilet[] toiletKeys=System.Array.Empty<Toilet>();
        private Item[] itemKeys=System.Array.Empty<Item>();
        private T[] SceneComponents<T>(bool inactive) where T : Component =>
            gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(inactive)).ToArray();

        private void Start()
        {
            if(!MapRules.Current.InteractionAudio || Core.RuntimeMode.Dedicated){enabled=false;return;}
            cabinetKeys=SceneComponents<HingedContainer>(true);doorKeys=SceneComponents<Door>(true);toiletKeys=SceneComponents<Toilet>(true);itemKeys=SceneComponents<Item>(true);
            foreach(var c in cabinetKeys)cabinets[c]=c.IsOpen;
            foreach(var d in doorKeys)doors[d]=d.IsOpen;
            foreach(var t in toiletKeys)toilets[t]=t.FlushCount;
            foreach(var item in itemKeys)items[item]=item.PickedUpBy;
        }
        private void LateUpdate()=>Poll();
        public int Count(Cue cue)=>counts[(int)cue];
        public void Poll()
        {
            foreach(var c in cabinetKeys)if(c!=null && cabinets[c]!=c.IsOpen){cabinets[c]=c.IsOpen;Play(Cue.Cabinet,c.transform.position);}
            foreach(var d in doorKeys)if(d!=null && doors[d]!=d.IsOpen){doors[d]=d.IsOpen;Play(Cue.Door,d.transform.position);}
            foreach(var t in toiletKeys)if(t!=null && toilets[t]!=t.FlushCount){toilets[t]=t.FlushCount;Play(Cue.Flush,t.transform.position);}
            foreach (var item in itemKeys)
            {
                if (item == null || items[item] == item.PickedUpBy) continue;
                items[item] = item.PickedUpBy;
                if (item.PickedUpBy != null) Play(Cue.Pickup, item.PickedUpBy.transform.position);
                else if (!item.Stored)
                {
                    bool flying = item.IsFollowing || item.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic;
                    Play(flying ? Cue.Throw : Cue.Release, item.transform.position);
                }
            }
        }
        public void PlayFeedback(Vector3 at) => Play(Cue.Feedback, at);
        private void Play(Cue cue,Vector3 at)
        {
            if(!MapRules.Current.InteractionAudio || Core.RuntimeMode.Dedicated)return;
            counts[(int)cue]++;
            var go=new GameObject("Palace sound "+cue);go.transform.position=at;
            var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=1;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1;source.maxDistance=12;source.volume=cue==Cue.Flush?.45f:.3f;
            source.clip=Clip(cue);source.Play();Destroy(go,source.clip.length+.1f);
        }
        public AudioClip Clip(Cue cue)
        {
            if(clips.TryGetValue(cue,out var cached))return cached;
            const int rate=22050;float duration=cue==Cue.Flush?3.2f:cue==Cue.Pickup?.23f:.6f;
            var data=new float[Mathf.CeilToInt(rate*duration)];uint seed=37;float low=0,peak=.001f;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate,u=t/duration;
                seed=unchecked(seed*1664525+1013904223);float noise=(seed&65535)/32768f-1;low=Mathf.Lerp(low,noise,.075f);
                float sample=cue switch{
                    Cue.Flush => (low*1.8f+noise*.11f+Mathf.Sin(t*91+Mathf.Sin(t*17)*3)*.12f)*Mathf.Sin(Mathf.PI*u)*(.75f+.25f*Mathf.Sin(t*6)),
                    Cue.Throw => low * Mathf.Sin(Mathf.PI*u) * (1-u),
                    Cue.Release => (low + noise*.15f) * Mathf.Exp(-t*21),
                    Cue.Feedback => noise * Mathf.Exp(-t*65),
                    Cue.Pickup => (Mathf.Sin(t*2800)+.4f*Mathf.Sin(t*4370)+noise*.2f)*Mathf.Exp(-t*26),
                    _ => (Mathf.Sin(t*(650+Mathf.Sin(t*21)*70))*.18f+low*.8f+noise*.08f)*Mathf.Sin(Mathf.PI*u)+noise*.5f*Mathf.Exp(-t*65)};
                data[i]=sample;peak=Mathf.Max(peak,Mathf.Abs(sample));
            }
            for(int i=0;i<data.Length;i++)data[i]=data[i]/peak*.7f;
            var clip=AudioClip.Create("NatureCalls original "+cue,data.Length,1,rate,false);clip.SetData(data,0);clips[cue]=clip;return clip;
        }
        private void OnDestroy(){foreach(var clip in clips.Values)if(clip!=null)Destroy(clip);}
    }
}
