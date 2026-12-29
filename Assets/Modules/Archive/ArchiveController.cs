using System.Linq;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.Archive
{
    [DefaultExecutionOrder(2300)]
    public sealed partial class ArchiveController : MonoBehaviour
    {
        internal static Color Accent(int chapter)=>chapter switch
        {
            1=>new Color32(236,202,128,255),2=>new Color32(255,173,83,255),3=>new Color32(121,226,206,255),_=>new Color32(244,211,157,255)
        };
        public static ArchiveController Active {get;private set;}
        public static bool Reading => Active;
        public const float OpenSeconds=.68f, CloseSeconds=.5f;
        ToiletLobby lobby;
        Movement reader;
        ToiletRollInteraction rack;
        LobbyRoom room;
        LobbyPhase phase;
        bool networked, controlled, brain, cursor, closing;
        CursorLockMode locked;
        Vector3 original;
        Quaternion rotation;
        float fov, progress;
        UnityEngine.Camera eye;
        static ArchiveProgress Data=>ArchiveSaveService.Data;
        internal void Install(ToiletLobby owner)
        {
            lobby=owner;
            for(int i=0;i<4;i++)
            {
                var point=LobbySpawnPoint.ForSlot(i);
                if(!point) continue;
                var toilet=point.transform.parent.Find("Toilet "+(i+1));
                if(toilet) ToiletRollInteraction.Mount(this,toilet);
            }
        }
        internal bool Available(Movement actor)=>!Reading && actor && actor.Controlled && lobby && !lobby.Focused &&
            !lobby.Transitioning && !lobby.Departing && lobby.Lobby && !lobby.Lobby.IsLobbyOpen && !lobby.Lobby.IsOutfitPanelOpen &&
            lobby.World.Camera.Target==actor && !DressingRoomStool.CarriedBy(actor);
        internal bool Open(ToiletRollInteraction roll, Movement actor)
        {
            if(!Available(actor)) return false;
            reader=actor; rack=roll; room=LobbyRoom.Current;networked=room;
            phase=room?room.Phase.Value:LobbyPhase.Waiting;
            eye=lobby.World.Camera.Output;
            original=eye.transform.position;rotation=eye.transform.rotation;fov=eye.fieldOfView;
            brain=lobby.World.Camera.Brain.enabled;
            controlled=reader.Controlled; locked=Cursor.lockState; cursor=Cursor.visible;
            Active=this;
            reader.SetControl(false);
            lobby.World.Camera.Brain.enabled=false;
            Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
            progress=0;closing=false;
            Prepare();
            Audio.GameAudio.Play(Audio.Sound.Click);
            return true;
        }
        public void Close()
        {
            if(Active!=this || closing) return;
            closing=true;
            Audio.GameAudio.Play(Audio.Sound.Back);
        }
        void LateUpdate()
        {
            if(Active!=this) return;
            if(!eye || !reader || !rack || !lobby || !lobby.World || lobby.World.Camera.Target!=reader ||
                lobby.Departing || lobby.Focused || !lobby.Lobby || lobby.Lobby.IsLobbyOpen || lobby.Lobby.IsOutfitPanelOpen ||
                networked && (!room || !room.IsSpawned || room.Phase.Value!=phase) || !networked && LobbyRoom.Current)
            { Restore();return; }
            if(!closing && !TutorialJourney.Busy) Navigate();
            UpdatePrint();
            progress=Mathf.MoveTowards(progress,closing?0:1,Time.unscaledDeltaTime/(closing?CloseSeconds:OpenSeconds));
            if(closing && progress<=0){Restore();return;}
            float t=Mathf.SmoothStep(0,1,progress);
            eye.transform.SetPositionAndRotation(Vector3.Lerp(original,rack.transform.position+new Vector3(0,-.13f,-.56f),t),
                Quaternion.Slerp(rotation,Quaternion.identity,t));
            eye.fieldOfView=Mathf.Lerp(fov,42,t);
            rack.Wind(t,scroll);
        }
        void Restore()
        {
            if(Active!=this)return;
            Active=null;
            if(rack)rack.Wind(0,0);
            if(lobby && lobby.World && lobby.World.Camera && lobby.World.Camera.Target==reader && reader && eye &&
                !lobby.Focused && !lobby.Departing)
            {
                eye.transform.SetPositionAndRotation(original,rotation);
                eye.fieldOfView=fov;
                lobby.World.Camera.Brain.enabled=brain;
                bool panel=lobby.Lobby && (lobby.Lobby.IsLobbyOpen || lobby.Lobby.IsOutfitPanelOpen);
                reader.SetControl(controlled && !panel && (!room || room.Phase.Value is not (LobbyPhase.Departing or LobbyPhase.InGame)));
                if(!panel){ Cursor.lockState=locked; Cursor.visible=cursor; }
            }
            ReleasePaper();
            ArchiveSaveService.Save();
            foreach(var r in FindObjectsByType<ToiletRollInteraction>(FindObjectsSortMode.None)) r.Refresh();
        }
        void OnDisable()=>Restore();
    }
}
