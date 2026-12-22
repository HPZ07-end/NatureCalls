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
        private readonly Dictionary<Toilet,bool> backflow=new();
        private readonly Dictionary<FixtureSwitch,bool> switches=new();
        private readonly Dictionary<StallDoor,StallDoorState> stalls=new();
        private FixtureSwitch[] switchKeys=System.Array.Empty<FixtureSwitch>();
        private StallDoor[] stallKeys=System.Array.Empty<StallDoor>();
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
            switchKeys=SceneComponents<FixtureSwitch>(true);
            stallKeys=SceneComponents<StallDoor>(true);
            foreach(var s in switchKeys)switches[s]=s.IsOn;
            foreach(var s in stallKeys)stalls[s]=s.State;
            foreach(var t in toiletKeys){toilets[t]=t.FlushCount;backflow[t]=t.IsBackflow;}
            foreach(var item in itemKeys)items[item]=item.PickedUpBy;
        }
        private void LateUpdate()=>Poll();
        public int Count(Cue cue)=>counts[(int)cue];
        public void Poll()
        {
            foreach(var c in cabinetKeys)if(c!=null && cabinets[c]!=c.IsOpen){cabinets[c]=c.IsOpen;Play(Cue.Cabinet,c.transform.position);}
            foreach(var d in doorKeys)if(d!=null && doors[d]!=d.IsOpen){doors[d]=d.IsOpen;Play(Cue.Door,d.transform.position);}
            foreach(var s in switchKeys)
            {
                if(!s || switches[s]==s.IsOn)continue;
                switches[s]=s.IsOn;
                GameAudio.Play(s.Sink && s.IsOn ? Sound.Splash : Sound.Switch,s.transform.position);
            }
            foreach(var s in stallKeys)
            {
                if(!s || stalls[s]==s.State)continue;
                stalls[s]=s.State;
                GameAudio.Play(Sound.Door,s.transform.position);
            }
            foreach(var t in toiletKeys)
            {
                if(!t)continue;
                if(toilets[t]!=t.FlushCount){toilets[t]=t.FlushCount;Play(Cue.Flush,t.transform.position);}
                if(!backflow[t] && t.IsBackflow)GameAudio.Play(Sound.Jam,t.transform.position);
                backflow[t]=t.IsBackflow;
            }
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
            GameAudio.Play((Sound)cue, at);
        }
        public AudioClip Clip(Cue cue) => Resources.Load<AudioClip>("Audio/Orchestra/" + cue);
    }
}
