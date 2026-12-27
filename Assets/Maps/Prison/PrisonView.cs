using System.Linq;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class PrisonView : MonoBehaviour
    {
        Transform beam;
        AudioSource speaker;
        AudioClip bell;
        bool ringing;
        Quaternion rest;

        void Start()
        {
            var roots = gameObject.scene.GetRootGameObjects();
            var booth = roots.First(g => g.name == "GuardBooth").transform;
            beam = booth.Find("Searchlight");
            rest = beam.localRotation;
            beam.GetComponentInChildren<Light>().intensity = 2;
            speaker = booth.Find("Speaker").gameObject.AddComponent<AudioSource>();
            var samples = new float[44100];
            for (int i=0;i<samples.Length;i++)
            {
                float t = i/22050f;
                samples[i] = .23f*Mathf.Sin(t*(t<1 ? 5530 : 4150))*Mathf.Exp(-4*(t%.5f));
            }
            bell = AudioClip.Create("Roll call",samples.Length,1,22050,false);
            bell.SetData(samples,0);
        }
        void Update()
        {
            bool calling = Prison.Current.State.Calling;
            if (calling && !ringing) speaker.PlayOneShot(bell);
            ringing = calling;
            beam.localRotation = rest * Quaternion.Euler(0,calling ? Mathf.Sin(Time.time*2)*32 : 0,0);
        }
        void OnDestroy() { if (bell) Destroy(bell); }
    }
}
