#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class MapOutfitTests
    {
        private int color;
        private PlayerBodyType body;
        private Playground world;

        private IEnumerator Load(string scene)
        {
            color=LocalProfile.OutfitIndex;
            body=LocalProfile.BodyType;
            LocalProfile.SetAppearance(PlayerBodyType.Balanced,1);
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/"+scene+".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world=Object.FindFirstObjectByType<Playground>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            LocalProfile.SetAppearance(body,color);
            Match.End();
            if(!world) yield break;
            var scene=world.gameObject.scene;
            SceneManager.CreateScene("Outfit cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] public IEnumerator PalaceColors() => Check("Palace","Court coat");
        [UnityTest] public IEnumerator SpaceColors() => Check("SpaceMapV2Prototype","Flight suit");
        [UnityTest] public IEnumerator PrisonColors() => Check("Prison",null);

        private static void AssertTint(Renderer renderer,Color expected)
        {
            var block=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block,1);
            Assert.That(block.GetColor("_BaseColor"),Is.EqualTo(expected),renderer.name);
        }

        private IEnumerator Check(string scene,string theme)
        {
            yield return Load(scene);
            var player=world.OfflinePlayer;
            player.GetComponent<PlayerInput>().enabled=false;
            var appearance=player.GetComponent<PlayerAppearance>();
            Assert.That(appearance.OutfitIndex,Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<DressingMirror>(FindObjectsSortMode.None),Is.Empty);
            foreach(var type in new[]{ PlayerBodyType.Swift,PlayerBodyType.Balanced,PlayerBodyType.Tall })
            {
                appearance.SetBodyType(type);
                for(int i=0;i<appearance.Catalog.Count;i++)
                {
                    appearance.ApplyOutfit(i);
                    yield return null;
                    yield return null;
                    AssertTint(appearance.OutfitRenderer,appearance.Catalog[i].Color);
                    if(appearance.Arms) AssertTint(appearance.Arms,appearance.Catalog[i].Color);
                    if(theme==null)
                    {
                        Assert.That(player.GetComponent<Uniform>(),Is.Not.Null);
                        Assert.That(appearance.OutfitRenderer.sharedMaterials[1].name,Does.StartWith(type.ToString()));
                    }
                    else
                    {
                        var coat=player.transform.Find(theme);
                        Assert.That(coat && coat.gameObject.activeInHierarchy,Is.True,scene);
                        Assert.That(coat.localScale.x,Is.GreaterThan(.1f));
                        Assert.That(coat.GetComponentInChildren<Renderer>().gameObject.layer,
                            Is.EqualTo(appearance.OutfitRenderer.gameObject.layer));
                    }
                    if(i==1) Capture(appearance,scene+"-"+type);
                }
            }
        }

        private static void Capture(PlayerAppearance appearance,string name)
        {
            var cam=new GameObject("Outfit preview").AddComponent<UnityEngine.Camera>();
            cam.enabled=false;
            var rt=new RenderTexture(480,600,24);
            var old=RenderTexture.active;
            int armsLayer=appearance.Arms ? appearance.Arms.gameObject.layer : 0;
            if(appearance.Arms)appearance.Arms.gameObject.layer=appearance.OutfitRenderer.gameObject.layer;
            var image=new Texture2D(480,600,TextureFormat.RGB24,false);
            try
            {
                var t=appearance.transform;
                var head=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Head);
                var hips=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Hips);
                var target=Vector3.Lerp(hips.position,head.position,.58f);
                cam.transform.SetPositionAndRotation(target+t.forward*1.7f,Quaternion.LookRotation(-t.forward));
                cam.targetTexture=rt;
                cam.nearClipPlane=.04f;
                cam.fieldOfView=57;
                cam.cullingMask=1<<appearance.OutfitRenderer.gameObject.layer;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.36f,.4f,.42f);
                cam.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,480,600),0,0);
                image.Apply();
                Directory.CreateDirectory("Artifacts/OutfitPreview");
                File.WriteAllBytes("Artifacts/OutfitPreview/"+name+".png",image.EncodeToPNG());
            }
            finally
            {
                if(appearance.Arms)appearance.Arms.gameObject.layer=armsLayer;
                RenderTexture.active=old;
                cam.targetTexture=null;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(image);
                Object.Destroy(cam.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator BothMirrorsPreviewOncePerTouchAndRespectConfirm()
        {
            yield return Load("DressingRoom");
            var player=world.OfflinePlayer;
            var input=player.GetComponent<PlayerInput>();
            var outfits=player.GetComponent<PlayerOutfitController>();
            var lobby=Object.FindFirstObjectByType<LobbyController>();
            var mirrors=Object.FindObjectsByType<DressingMirror>(FindObjectsSortMode.None);
            Assert.That(mirrors.Length,Is.EqualTo(2));
            var settings=InputSystem.settings;
            var mode=settings.updateMode;
            var editor=settings.editorInputBehaviorInPlayMode;
            var mouse=InputSystem.AddDevice<Mouse>();
            settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            input.CaptureMouse=false;
            void Send(bool down,float dy,bool left)
            {
                InputSystem.Update();
                InputState.Change(mouse,new MouseState{delta=new Vector2(0,dy)}.WithButton(left?MouseButton.Left:MouseButton.Right,down));
                mouse.MakeCurrent();
            }
            try
            {
                foreach (var type in new[]{PlayerBodyType.Swift,PlayerBodyType.Tall,PlayerBodyType.Balanced})
                for(int i=0;i<2;i++)
                {
                    var mirror=mirrors[i];
                    lobby.OpenOutfitPanel();
                    outfits.PreviewByBodyType(type);
                    outfits.Preview(1);
                    lobby.ConfirmOutfit();
                    var controller=player.GetComponent<CharacterController>();
                    controller.enabled=false;
                    player.transform.position=mirror.StandingPoint.position;
                    controller.enabled=true;
                    player.LookAt(mirror.AimPoint);
                    Physics.SyncTransforms();
                    Send(false,0,i==0);
                    yield return null;
                    input.RefreshFocus();
                    Assert.That(input.Focus,Is.SameAs(mirror),"Focus before touch");
                    Assert.That(input.enabled && outfits.enabled && player.Controlled,Is.True,"Player control");
                    Send(true,0,i==0);
                    yield return null;
                    Send(true,Mathf.Max(80,Screen.height*.19f)*(i==0?.55f:1.1f),i==0);
                    yield return null;
                    for(float end=Time.unscaledTime+(type==PlayerBodyType.Swift?0:.3f);Time.unscaledTime<end;)
                    {
                        Send(true,0,i==0);
                        yield return null;
                    }
                    Assert.That(outfits.ConfirmedIndex,Is.EqualTo(1));
                    Send(false,0,i==0);
                    yield return null;
                    for(float end=Time.unscaledTime+.4f;!lobby.IsOutfitPanelOpen && Time.unscaledTime<end;)
                    {
                        Send(false,0,i==0);
                        yield return null;
                    }
                    Assert.That(lobby.IsOutfitPanelOpen,Is.True,type+" station "+i);
                    Assert.That(outfits.PreviewIndex,Is.EqualTo(2));
                    Assert.That(LocalProfile.OutfitIndex,Is.EqualTo(1));
                    if(i==0)lobby.CancelOutfit(); else lobby.ConfirmOutfit();
                    Assert.That(LocalProfile.OutfitIndex,Is.EqualTo(i==0?1:2));
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                settings.updateMode=mode;
                settings.editorInputBehaviorInPlayMode=editor;
            }
        }
    }
}
#endif
