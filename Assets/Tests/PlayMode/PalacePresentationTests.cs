#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Audio;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace NatureCalls.Tests
{
    public sealed class PalacePresentationTests
    {
        [UnityTearDown]public IEnumerator Cleanup(){Match.End();yield return null;}
        private IEnumerator Load(){Match.End();yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));yield return null;}
        private static void Place(Movement p,Vector3 at){var cc=p.GetComponent<CharacterController>();cc.enabled=false;p.transform.position=at;cc.enabled=true;Physics.SyncTransforms();}
        [UnityTest]public IEnumerator CrawlEntranceCameraFollowsActualEyeAfterLookingDown()
        {
            yield return Load();var world=Object.FindFirstObjectByType<Playground>();var p=world.OfflinePlayer;p.GetComponent<NatureCalls.Input.PlayerInput>().enabled=false;
            p.GetComponent<PlayerAppearance>().SetBodyType(PlayerBodyType.Swift);var access=Object.FindObjectsByType<PalaceMaintenanceAccess>(FindObjectsSortMode.None).Single(a=>a.ManualPanel);
            Place(p,access.Upper.position);p.SetPitch(75);yield return new WaitForSeconds(.35f);access.SetOpen(true);
            Assert.That(access.TraverseGranted(p),Is.True);
            int frames=0;float deadline=Time.unscaledTime+5;while(p.IsTraversing && Time.unscaledTime<deadline)
            {yield return null;frames++;world.Camera.UpdateTargets();if(frames>3)Assert.That(Vector3.Distance(world.Camera.Eye.position,p.ViewOrigin),Is.LessThan(.01f));}
            Assert.That(p.IsTraversing,Is.False);yield return null;yield return null;
            Assert.That(p.IsCrawling,Is.True);Assert.That(world.Camera.Eye.position.y,Is.LessThan(1.4f));
            Assert.That(Vector3.Distance(world.Camera.Output.transform.position,p.ViewOrigin),Is.LessThan(.15f),"The actual output camera must be inside the maintenance layer.");
            Assert.That(access.TraverseGranted(p),Is.True);yield return new WaitForSeconds(1.3f);
            Assert.That(Vector3.Distance(world.Camera.Output.transform.position,p.ViewOrigin),Is.LessThan(.2f));
        }
        [UnityTest]public IEnumerator HandwritingAndSelectedOnlyToiletDetailsDoNotCapturePaper()
        {
            yield return Load();HandwritingFont.ApplyAll();Assert.That(HandwritingFont.Shared,Is.Not.Null);
            foreach(char c in "宫殿维修憋尿膀胱厕纸ABC012")Assert.That(HandwritingFont.Shared.HasCharacter(c),Is.True,c.ToString());
            Assert.That(Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None).All(t=>t.font==HandwritingFont.Shared),Is.True);
            var p=Object.FindFirstObjectByType<Playground>().OfflinePlayer;p.GetComponent<NatureCalls.Input.PlayerInput>().enabled=false;
            var toilet=Object.FindFirstObjectByType<Toilet>();var inspect=toilet.Plumbing.GetComponentsInChildren<PalacePipeControl>().Single(c=>c.Action==PalacePipeAction.Inspect);
            Place(p,toilet.transform.position+toilet.transform.forward*.85f+Vector3.up*.04f);var context=new InteractionContext(p,0,false,null);
            Assert.That(PalaceToiletDetails.IsSelected(toilet,p),Is.False);
            Assert.That(toilet.Plumbing.GetComponentsInChildren<PalacePipeControl>().Where(c=>c.Action!=PalacePipeAction.Inspect).All(c=>!c.CanInteract(context)),Is.True);
            Assert.That(inspect.Perform(context),Is.True);Assert.That(PalaceToiletDetails.IsSelected(toilet,p),Is.True);
            var paper=Object.FindFirstObjectByType<PaperRoll>();paper.Take(p);yield return null;
            Assert.That(PalaceToiletDetails.IsSelected(toilet,p),Is.False);
            Assert.That(toilet.Plumbing.GetComponentsInChildren<PalacePipeControl>().All(c=>!c.CanInteract(context)),Is.True,"Paper handling must not select toilet status controls.");
        }
        [UnityTest]public IEnumerator ObserverArrivesWithQuietNonverbalMurmursOnce()
        {
            yield return Load();var sound=Object.FindFirstObjectByType<PalaceInteractionAudio>();var round=PalaceRound.Current;
            int initial=sound.Count(PalaceInteractionAudio.Cue.Murmur);round.Advance(round.ObserverStarts[0]+1);sound.Poll();sound.Poll();
            Assert.That(sound.Count(PalaceInteractionAudio.Cue.Murmur),Is.EqualTo(initial+1));
            var clip=sound.Clip(PalaceInteractionAudio.Cue.Murmur);Assert.That(clip.length,Is.InRange(3,6));var samples=new float[clip.samples];clip.GetData(samples,0);
            Assert.That(samples.Sum(v=>(double)v*v)/samples.Length,Is.GreaterThan(.0001));
        }
    }
}
#endif
