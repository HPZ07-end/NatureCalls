#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NatureCalls.Audio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput=NatureCalls.Input.PlayerInput;
namespace NatureCalls.Tests
{
    public sealed class PalaceInteractionFeedbackTests
    {
        [UnityTearDown]public IEnumerator Cleanup(){Match.End();yield return null;}
        private IEnumerator Load(){Match.End();yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));yield return null;}
        private static void Place(Movement p,Vector3 at){var cc=p.GetComponent<CharacterController>();cc.enabled=false;p.transform.position=at;cc.enabled=true;Physics.SyncTransforms();}
        [UnityTest]public IEnumerator CrouchingCabinetUsersCanStandAndMoveUnderAnObstruction()
        {
            yield return Load();var p=Object.FindFirstObjectByType<Playground>().OfflinePlayer;var input=p.GetComponent<PlayerInput>();input.CaptureMouse=false;
            var keyboard=InputSystem.AddDevice<Keyboard>();var before=InputSystem.settings.backgroundBehavior;var mode=InputSystem.settings.updateMode;var editor=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Keys(params Key[] keys){InputSystem.Update();InputState.Change(keyboard,new KeyboardState(keys));keyboard.MakeCurrent();}
            input.enabled=true;
            GameObject roof=null;
            try
            {
                var cabinet=Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None).First(c=>c.transform.parent.name=="Wardrobe");
                foreach(var type in new[]{PlayerBodyType.Swift,PlayerBodyType.Balanced,PlayerBodyType.Tall})
                {
                    p.GetComponent<PlayerAppearance>().SetBodyType(type);var at=cabinet.transform.TransformPoint(new Vector3(0,0,1.1f));at.y=1.84f;Place(p,at);
                    Keys(Key.LeftCtrl);yield return null;yield return null;
                    Assert.That(p.GetComponent<Posture>().IsSquatting,Is.True);
                    Assert.That(cabinet.Perform(new InteractionContext(p,0,false,null)),Is.True);
                    yield return new WaitForSeconds(.5f);
                    Keys();yield return null;yield return null;
                    Assert.That(p.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing),type.ToString());
                }
                p.GetComponent<PlayerAppearance>().SetBodyType(PlayerBodyType.Swift);Place(p,new Vector3(0,1.84f,12));
                Keys(Key.LeftCtrl);yield return null;yield return null;
                roof=GameObject.CreatePrimitive(PrimitiveType.Cube);roof.transform.position=p.transform.position+Vector3.up*1.3f;roof.transform.localScale=new Vector3(1,.15f,1);Physics.SyncTransforms();
                Keys();yield return null;Assert.That(p.GetComponent<Posture>().IsSquatting,Is.True);
                var start=p.transform.position;Keys(Key.W,Key.A);yield return new WaitForSeconds(.3f);
                Assert.That(Vector3.ProjectOnPlane(p.transform.position-start,Vector3.up).magnitude,Is.GreaterThan(.03f),"Crouched players can move out from under furniture.");
                Object.Destroy(roof);Keys();yield return new WaitForSeconds(.3f);
                Assert.That(p.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing));
            }
            finally{if(roof!=null)Object.Destroy(roof);input.enabled=false;InputSystem.RemoveDevice(keyboard);InputSystem.settings.backgroundBehavior=before;InputSystem.settings.updateMode=mode;InputSystem.settings.editorInputBehaviorInPlayMode=editor;}
        }
        [UnityTest]public IEnumerator InvisibleTargetsHaveSelectableTextAndSharedStateSoundsPlayOnce()
        {
            yield return Load();var p=Object.FindFirstObjectByType<Playground>().OfflinePlayer;p.GetComponent<PlayerInput>().enabled=false;
            var controls=Object.FindObjectsByType<PipeControl>(FindObjectsSortMode.None);
            Assert.That(controls.All(c=>c.GetComponentsInChildren<Renderer>(true).Length==0),Is.True,"No physical interaction markers.");
            var target=controls.First(c=>c.Action==PipeAction.Valve && !c.Internal && c.Pipe.Sink!=null);
            Place(p,target.AimPoint+Vector3.back*.5f-Vector3.up*.65f);
            var menu=p.gameObject.AddComponent<InteractionChoices>();var context=new InteractionContext(p,0,false,null);
            var first=menu.Resolve(target,context,0);var next=menu.Resolve(target,context,120);Assert.That(next,Is.Not.SameAs(first),"Wheel changes the manually selected action.");
            var sink=Object.FindObjectsByType<Sink>(FindObjectsSortMode.None).First(s=>s.Plumbing!=null);
            sink.Plumbing.InletRepair.Break();sink.Plumbing.ValveOpen=false;Object.FindFirstObjectByType<Wrench>().Take(p);
            var inlet=sink.Plumbing.GetComponentsInChildren<PipeControl>().First(c=>c.Action==PipeAction.Inlet);
            Place(p,inlet.AimPoint+Vector3.back*.5f-Vector3.up*.65f);
            var selected=menu.Resolve(inlet,context,0);
            for(int i=0;i<12 && selected is PipeControl c && c.Action!=PipeAction.Inlet;i++){yield return null;selected=menu.Resolve(inlet,context,-120);}
            Assert.That(selected,Is.SameAs(inlet));Assert.That(selected.Perform(context),Is.True);sink.Plumbing.Advance(6);Assert.That(sink.Plumbing.InletFault,Is.False,"Text-selected repair completes the actual shared facility fault.");
            Item.FindCarriedBy(p)?.ApplySharedRest(p.transform.position+Vector3.right,Quaternion.identity);
            var audio=Object.FindFirstObjectByType<InteractionAudio>();
            var cabinet=Object.FindFirstObjectByType<HingedContainer>();int count=audio.Count(InteractionAudio.Cue.Cabinet);
            cabinet.ApplyShared(0,new SharedFacilityValue((ushort)(cabinet.IsOpen?0:1)));audio.Poll();audio.Poll();
            Assert.That(audio.Count(InteractionAudio.Cue.Cabinet),Is.EqualTo(count+1));
            var item=Object.FindFirstObjectByType<Wrench>();count=audio.Count(InteractionAudio.Cue.Pickup);item.Take(p);audio.Poll();item.ApplySharedPickup(p);audio.Poll();Assert.That(audio.Count(InteractionAudio.Cue.Pickup),Is.EqualTo(count+1));
            var toilet=Object.FindFirstObjectByType<Toilet>();count=audio.Count(InteractionAudio.Cue.Flush);Assert.That(toilet.Flush(.6f),Is.True);audio.Poll();audio.Poll();Assert.That(audio.Count(InteractionAudio.Cue.Flush),Is.EqualTo(count+1));
            count = audio.Count(InteractionAudio.Cue.Release);
            item.ApplySharedRest(p.transform.position + Vector3.right, Quaternion.identity);
            audio.Poll(); audio.Poll();
            Assert.That(audio.Count(InteractionAudio.Cue.Release), Is.EqualTo(count + 1));
            item.Take(p);
            audio.Poll();
            count = audio.Count(InteractionAudio.Cue.Throw);
            Assert.That(item.Throw(p, Vector3.forward), Is.True);
            audio.Poll(); audio.Poll();
            Assert.That(audio.Count(InteractionAudio.Cue.Throw), Is.EqualTo(count + 1));
            count = audio.Count(InteractionAudio.Cue.Feedback);
            audio.PlayFeedback(p.transform.position);
            Assert.That(audio.Count(InteractionAudio.Cue.Feedback), Is.EqualTo(count + 1));
            foreach(InteractionAudio.Cue cue in System.Enum.GetValues(typeof(InteractionAudio.Cue)))
            {var clip=audio.Clip(cue);var data=new float[clip.samples];clip.GetData(data,0);Assert.That(data.Sum(v=>(double)v*v)/data.Length,Is.GreaterThan(.0001),cue+" contains audible PCM.");}
        }
    }
}
#endif
