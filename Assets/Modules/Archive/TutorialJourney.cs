using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Archive
{
    // Exists only between an explicit offline entry and the restored reader.
    internal sealed class TutorialJourney : MonoBehaviour
    {
        internal static TutorialJourney Current;
        internal static bool Playing=>Current && Current.inMap;
        internal static bool For(Scene scene)=>Playing && scene.path==Current.expected;
        static bool Capture=>!Application.isBatchMode && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
        Vector3 originalRack;
        float offset;
        internal static bool Busy=>Current && Current.loading;
        internal static bool Offline=>!LobbyRoom.Current && Match.Mode!=MatchMode.Networked &&
            (!Session.Instance || !Session.Instance.Active) && !(Unity.Netcode.NetworkManager.Singleton && Unity.Netcode.NetworkManager.Singleton.IsListening);
        internal Lesson lesson;
        internal int checkpoint;
        internal bool missed;
        bool inMap,loading,abort,skip,returning;
        Texture moving;
        Texture2D image;
        Rect frame,source;
        float opacity;
        string expected;
        internal static void Enter(Lesson lesson,Rect rect,Texture picture,bool restart)
        {
            if(Current || !Offline || !ArchiveController.Reading)return;
            var j=new GameObject("Paper journey").AddComponent<TutorialJourney>();
            Current=j;DontDestroyOnLoad(j.gameObject);
            j.lesson=lesson;j.source=rect;
            var p=lesson.Progress;
            j.checkpoint=restart?0:Mathf.Max(0,System.Array.IndexOf(lesson.keys,p.checkpoint));
            j.missed=j.checkpoint>0 && System.Array.Exists(lesson.keys,k=>System.Array.IndexOf(lesson.keys,k)<j.checkpoint&&!p.done.Contains(k));
            j.originalRack=ArchiveController.Active.RackPosition;
            j.offset=ArchiveController.Active.LessonOffset(lesson.chapter);
            j.moving=picture;
            if(Capture)
            {
            j.image=new Texture2D(picture.width,picture.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            RenderTexture.active=(RenderTexture)picture;
            j.image.ReadPixels(new Rect(0,0,picture.width,picture.height),0,0);j.image.Apply();RenderTexture.active=old;
            }
            j.StartCoroutine(j.Travel(false,false,true));
        }
        internal void Back(bool room=false){if(!loading)StartCoroutine(Travel(true,room,false));}
        internal void Retry(int index)
        {
            if(loading)return;
            checkpoint=index;
            if(index==0)missed=false;
            StartCoroutine(Travel(false,false,false));
        }
        void Update()
        {
            if(!loading)return;
            var k=Keyboard.current;
            if(k?.spaceKey.wasPressedThisFrame==true)skip=true;
            if(!returning && k?.escapeKey.wasPressedThisFrame==true)abort=true;
        }
        Rect ScreenRect=>new(0,0,Screen.width,Screen.height);
        IEnumerator Travel(bool back,bool room,bool first)
        {
            loading=true;returning=back;skip=abort=false;
            if(first)
            {
                for(float t=0;t<1&&!skip&&!abort;t+=Time.unscaledDeltaTime/1.12f)
                {
                    float v=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.98f,t));
                    frame=Tween(source,ScreenRect,v);opacity=Mathf.Min(1,t*6);
                    yield return null;
                }
                if(abort || !Offline || !ArchiveController.Reading){Dispose();yield break;}
                lesson.Progress.visits++;
            }
            else if(Capture)
            {
                yield return new WaitForEndOfFrame();
                Destroy(image);image=ScreenCapture.CaptureScreenshotAsTexture();
            }
            moving=null;frame=ScreenRect;opacity=1;
            if(!back)lesson.Progress.checkpoint=lesson.keys[checkpoint];
            ArchiveSaveService.Save();
            inMap=!back;
            Match.End();
            expected=back?Match.DressingRoomScenePath:lesson.chapter==3?MapCatalog.SpaceScene:
                lesson.chapter==2?"Assets/Scenes/Prison.unity":"Assets/Scenes/Palace.unity";
            yield return SceneManager.LoadSceneAsync(expected);
            yield return null;
            if(SceneManager.GetActiveScene().path!=expected){Dispose();yield break;}
            if(abort && !back){loading=false;Back();yield break;}
            if(back&&!room)
            {
                var view=FindFirstObjectByType<ArchiveController>();
                var world=FindFirstObjectByType<Playground>();
                var rack=FindObjectsByType<ToiletRollInteraction>(FindObjectsSortMode.None).OrderBy(x=>(x.transform.position-originalRack).sqrMagnitude).FirstOrDefault();
                float until=Time.realtimeSinceStartup+4;
                while(view && world && rack && Offline && Time.realtimeSinceStartup<until)
                {
                    if(view.Open(rack,world.OfflinePlayer)){source=view.ResumeLesson(lesson,offset);break;}
                    yield return null;
                }
            }
            for(float t=0;t<1&&!skip;t+=Time.unscaledDeltaTime/(back?.84f:.46f))
            {
                if(back&&!room)frame=Tween(ScreenRect,source,Mathf.SmoothStep(0,1,t));
                opacity=Mathf.Clamp01((1-t)*(back?4:1));yield return null;
            }
            opacity=0;loading=false;
            if(back)Dispose();
            else if(abort)Back();
        }
        static Rect Tween(Rect a,Rect b,float v)=>new(Vector2.Lerp(a.position,b.position,v),Vector2.Lerp(a.size,b.size,v));
        void LateUpdate()
        {
            if(!loading && SceneManager.GetActiveScene().path!=expected)Dispose();
        }
        void OnGUI()
        {
            if(!loading||!image||opacity<=0)return;
            GUI.depth=-5000;
            GUI.DrawTexture(ScreenRect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(0,0,0,.64f*opacity),0,0);
            GUI.DrawTexture(frame,moving?moving:image,ScaleMode.ScaleAndCrop,true,0,new Color(1,1,1,opacity),0,0);
            GUI.Label(new Rect(30,Screen.height-56,320,44),"SPACE   /   SKIP       ·       "+lesson.id.ToUpperInvariant()+"   ...");
        }
        void Dispose(){if(Current==this)Current=null;Destroy(gameObject);}
        void OnDestroy(){if(Current==this)Current=null;if(image)Destroy(image);}
    }
}
