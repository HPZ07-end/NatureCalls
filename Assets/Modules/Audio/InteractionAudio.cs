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
        public enum Cue { Cabinet, Flush, Pickup, Observer, Door, Murmur }
        private readonly Dictionary<HingedContainer,bool> cabinets=new();
        private readonly Dictionary<Door,bool> doors=new();
        private readonly Dictionary<Toilet,int> toilets=new();
        private readonly Dictionary<Item,Movement> items=new();
        private readonly Dictionary<Cue,AudioClip> clips=new();
        private readonly int[] counts=new int[6];
        private HingedContainer[] cabinetKeys=System.Array.Empty<HingedContainer>();
        private Door[] doorKeys=System.Array.Empty<Door>();
        private Toilet[] toiletKeys=System.Array.Empty<Toilet>();
        private Item[] itemKeys=System.Array.Empty<Item>();
        private PalaceRound round;
        private int visits;
        private T[] SceneComponents<T>(bool inactive) where T : Component =>
            gameObject.scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(inactive)).ToArray();

        private void Start()
        {
            if(!MapRules.Current.InteractionAudio || Core.RuntimeMode.Dedicated){enabled=false;return;}
            round=GetComponent<PalaceRound>();visits=round!=null?round.VisitsStarted:0;
            cabinetKeys=SceneComponents<HingedContainer>(true);doorKeys=SceneComponents<Door>(true);toiletKeys=SceneComponents<Toilet>(true);itemKeys=SceneComponents<Item>(true);
            foreach(var c in cabinetKeys)cabinets[c]=c.IsOpen;
            foreach(var d in doorKeys)doors[d]=d.IsOpen;
            foreach(var t in toiletKeys)toilets[t]=t.FlushCount;
            foreach(var item in itemKeys)items[item]=item.PickedUpBy;
            Clip(Cue.Murmur);
        }
        private void LateUpdate()=>Poll();
        public int Count(Cue cue)=>counts[(int)cue];
        public void Poll()
        {
            foreach(var c in cabinetKeys)if(c!=null && cabinets[c]!=c.IsOpen){cabinets[c]=c.IsOpen;Play(Cue.Cabinet,c.transform.position);}
            foreach(var d in doorKeys)if(d!=null && doors[d]!=d.IsOpen){doors[d]=d.IsOpen;Play(Cue.Door,d.transform.position);}
            foreach(var t in toiletKeys)if(t!=null && toilets[t]!=t.FlushCount){toilets[t]=t.FlushCount;Play(Cue.Flush,t.transform.position);}
            foreach(var item in itemKeys)if(item!=null && items[item]!=item.PickedUpBy){items[item]=item.PickedUpBy;if(item.PickedUpBy!=null)Play(Cue.Pickup,item.PickedUpBy.transform.position);}
            if(round!=null && round.VisitsStarted!=visits){if(round.VisitsStarted>visits){Play(Cue.Observer,transform.position);Play(Cue.Murmur,transform.position);}visits=round.VisitsStarted;}
        }
        private void Play(Cue cue,Vector3 at)
        {
            if(!MapRules.Current.InteractionAudio || Core.RuntimeMode.Dedicated)return;
            counts[(int)cue]++;
            var go=new GameObject("Palace sound "+cue);go.transform.position=at;
            var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=cue==Cue.Observer || cue==Cue.Murmur?0:1;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=1;source.maxDistance=12;source.volume=cue==Cue.Murmur?.14f:cue==Cue.Flush?.45f:.3f;
            source.clip=Clip(cue);float delay=cue==Cue.Murmur?.4f:0;source.PlayDelayed(delay);Destroy(go,source.clip.length+delay+.1f);
        }
        public AudioClip Clip(Cue cue)
        {
            if(clips.TryGetValue(cue,out var cached))return cached;
            if(cue==Cue.Murmur){var murmur=CreateMurmur();clips[cue]=murmur;return murmur;}
            const int rate=22050;float duration=cue==Cue.Flush?3.2f:cue==Cue.Observer?1.8f:cue==Cue.Pickup?.23f:.6f;
            var data=new float[Mathf.CeilToInt(rate*duration)];uint seed=37;float low=0,peak=.001f;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate,u=t/duration;
                seed=unchecked(seed*1664525+1013904223);float noise=(seed&65535)/32768f-1;low=Mathf.Lerp(low,noise,.075f);
                float sample=cue switch{
                    Cue.Flush => (low*1.8f+noise*.11f+Mathf.Sin(t*91+Mathf.Sin(t*17)*3)*.12f)*Mathf.Sin(Mathf.PI*u)*(.75f+.25f*Mathf.Sin(t*6)),
                    Cue.Pickup => (Mathf.Sin(t*2800)+.4f*Mathf.Sin(t*4370)+noise*.2f)*Mathf.Exp(-t*26),
                    Cue.Observer => (Mathf.Sin(t*(240+u*70))*.45f+Mathf.Sin(t*359)*.2f+low*.9f)*Mathf.Pow(Mathf.Sin(Mathf.PI*u),.7f),
                    _ => (Mathf.Sin(t*(650+Mathf.Sin(t*21)*70))*.18f+low*.8f+noise*.08f)*Mathf.Sin(Mathf.PI*u)+noise*.5f*Mathf.Exp(-t*65)};
                data[i]=sample;peak=Mathf.Max(peak,Mathf.Abs(sample));
            }
            for(int i=0;i<data.Length;i++)data[i]=data[i]/peak*.7f;
            var clip=AudioClip.Create("NatureCalls original "+cue,data.Length,1,rate,false);clip.SetData(data,0);clips[cue]=clip;return clip;
        }
        private static AudioClip CreateMurmur()
        {
            // Original non-verbal voiced syllables, with changing vowel formants and pauses.
            const int rate=22050;const float length=4.2f;var data=new float[(int)(rate*length)];
            var weights=new float[7,18];float[] first={300,460,620,360,540,410,300},second={1000,1500,1200,900,1700,1300,1000};
            for(int v=0;v<7;v++)for(int h=1;h<=18;h++){float f=h*110;weights[v,h-1]=.12f/h+.5f*Mathf.Exp(-Mathf.Pow((f-first[v])/130,2))+.2f*Mathf.Exp(-Mathf.Pow((f-second[v])/220,2));}
            float phase=0,peak=.001f;uint seed=73;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;int syllable=(int)(t/.23f),v=syllable%7;phase+=(108+5*Mathf.Sin(t*7))/rate;
                float envelope=Mathf.Pow(Mathf.Sin(Mathf.PI*(t% .23f)/.23f),2)*(v==3 || v==6?.06f:1)*Mathf.Sin(Mathf.PI*t/length);
                float voiced=0;for(int h=1;h<=18;h++)voiced+=Mathf.Sin(2*Mathf.PI*h*phase)*weights[v,h-1];
                seed=unchecked(seed*1664525+1013904223);float breath=((seed&65535)/32768f-1)*.035f;
                data[i]=(voiced+breath)*envelope;peak=Mathf.Max(peak,Mathf.Abs(data[i]));
            }
            for(int i=0;i<data.Length;i++)data[i]=data[i]/peak*.65f;
            var clip=AudioClip.Create("NatureCalls original observer murmurs",data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        private void OnDestroy(){foreach(var clip in clips.Values)if(clip!=null)Destroy(clip);}
    }
}
