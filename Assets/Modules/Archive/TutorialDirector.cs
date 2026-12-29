using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Tasks;
using NatureCalls.UI;
using UnityEngine.InputSystem;
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Archive
{
    [DefaultExecutionOrder(2200)]
    internal sealed partial class TutorialDirector : MonoBehaviour
    {

        internal static TutorialDirector Active;
        TutorialJourney trip;
        Lesson lesson;
        Playground world;
        Movement actor;
        PlayerInput input;
        PlayerNeeds needs;
        internal int Step {get;private set;}
        internal int Part {get;private set;}
        internal string Hint {get;private set;}="";
        internal Vector3? Goal;
        internal IInteractable Highlight {get;private set;}
        int panelClosed=-1;
        internal static void ClosedPanel()
        {
            if(Active)Active.panelClosed=Time.frameCount;
        }
        float since, idle, lastTick=-10, finish;
        int lastDone=-1;
        bool folded, ending, initialized;
        string feedback="";
        Vector3 At=>actor.transform.position;
        string Id=>lesson.id;
        int Chapter=>lesson.chapter;
        readonly HashSet<string> facts=new();
        internal static void Result(Movement player,string id)
        {
            if(Active && Active.actor==player)Active.facts.Add(id);
        }
        System.Collections.IEnumerator Start()
        {
            trip=TutorialJourney.Current;
            if(!trip)yield break;
            Active=this;world=GetComponent<Playground>();lesson=trip.lesson;
            yield return null;
            if(!world.OfflinePlayer || !trip)yield break;
            actor=world.OfflinePlayer;input=actor.GetComponent<PlayerInput>();needs=actor.GetComponent<PlayerNeeds>();
            actor.SetControl(false);
            if(!needs.Ticking)needs.BeginRound(0);
            Step=trip.checkpoint;
            if(Chapter<=1)SetupPalace();
            if(Chapter==2)SetupPrison();
            if(Chapter==3)SetupOrbit();
            yield return new WaitUntil(()=>!TutorialJourney.Busy);
            if(!trip)yield break;
            actor.SetControl(true);
            if(input.CaptureMouse && Application.isFocused){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
            initialized=true;BeginStep();
        }
        void OnDestroy()
        {
            if(Active==this)Active=null;
            photo?.Dispose();
        }
        void BeginStep()
        {
            Part=0;since=idle=0;Goal=null;Hint="";facts.Clear();
            if(Chapter<=1)PreparePalace();
            if(Chapter==2)PreparePrison();
            if(Chapter==3)PrepareOrbit();
        }
        void LateUpdate()
        {
            if(!initialized || !trip || TutorialJourney.Busy)return;
            var k=Keyboard.current;
            if(k?.f4Key.wasPressedThisFrame==true){trip.Back(true);return;}
            if(k?.escapeKey.wasPressedThisFrame==true && input.Rescue==null && panelClosed!=Time.frameCount){trip.Back();return;}
            if(ending){if(Time.unscaledTime>finish)trip.Back();return;}
            if(k?.hKey.wasPressedThisFrame==true)folded=!folded;
            if(k?.f2Key.wasPressedThisFrame==true){trip.Retry(Checkpoint());return;}
            if(k?.f3Key.wasPressedThisFrame==true)
            {
                lesson.Progress.Mark(lesson.keys[Step],true);trip.missed=true;
                // Skip the current exercise, never synthesize its missing world state.
                trip.Back();return;
            }
            since+=Time.deltaTime;idle+=Time.deltaTime;
            Goal=null;
            bool ok=Chapter switch{0=>Call(),1=>Court(),2=>Inside(),_=>Orbit()};
            Highlight=null;
            if(ok)Complete();
            else if(Goal.HasValue && input.Rescue==null)Highlight=Objective(Goal.Value);
        }
        // Only consider the current exercise's cached fixtures. Ordinary aim takes priority.
        IInteractable Objective(Vector3 at)
        {
            bool AtPoint(IInteractable x)=>x is Component c && c && (x.AimPoint-at).sqrMagnitude<.001f;
            if(AtPoint(mop) && !mop.PickedUpBy)return mop;
            if(AtPoint(tool) && !tool.PickedUpBy)return tool;
            if(AtPoint(gift) && !gift.PickedUpBy)return gift;
            if(AtPoint(button))return button;
            if(AtPoint(door))return door;
            if(AtPoint(fault))return fault;
            if(AtPoint(valve))return valve;
            if(AtPoint(rail))return rail;
            if(AtPoint(station))return station;
            if(AtPoint(vacuum) && !vacuum.PickedUpBy)return vacuum;
            if(AtPoint(brush) && !brush.PickedUpBy)return brush;
            if(AtPoint(aed) && !aed.PickedUpBy)return aed;
            if(AtPoint(breach))return breach;
            if(AtPoint(rope))return rope;
            if(AtPoint(dig))return dig;
            if(seat && (seat.TargetCenter-at).sqrMagnitude<.001f)return seat;
            return null;
        }
        int Checkpoint()
        {
            if(Id=="call")return Step;
            if(Id=="life")return Step<2?0:Step;
            if(Id=="orbit")return Step;
            if(Id=="court")return Step>=3?3:0;
            return 0;
        }
        void Complete()
        {
            var p=lesson.Progress;
            p.Mark(lesson.keys[Step],false);
            lastDone=Step++;lastTick=Time.unscaledTime;
            Audio.GameAudio.Play(Audio.Sound.Click);
            if(Step>=lesson.keys.Length)
            {
                ending=true;finish=lastTick+3.2f;
                if(!trip.missed)p.completions++;
                p.checkpoint="";Goal=null;
                if(feedback=="")feedback=trip.missed?"练习结束":"已亲历  ·  "+lesson.title;
            }
            else
            {
                BeginStep();p.checkpoint=lesson.keys[Checkpoint()];
            }
            ArchiveSaveService.Save();
        }
        bool Guide(string line,bool result,Vector3? point=null)
        {
            Hint=line;Goal=point;return result;
        }
        bool Next(string line,bool result,Vector3? point=null)
        {
            if(Guide(line,result,point)){Part++;idle=0;return true;}
            return false;
        }
        void Place(Vector3 pos,Vector3 aim)
        {
            var cc=actor.GetComponent<CharacterController>();
            bool old=cc.enabled;cc.enabled=false;actor.transform.position=pos;
            cc.enabled=old;actor.LookAt(aim);Physics.SyncTransforms();
        }
        void Ready()
        {
            if(!needs.Ticking)needs.BeginRound(0);
            for(int n=0;n<4000&&!needs.CanRelease;n++)needs.Advance(.05f);
        }
        T Near<T>(Vector3 point,Func<T,bool> test=null) where T:Component =>
            FindObjectsByType<T>(FindObjectsSortMode.None).Where(x=>test==null || test(x))
            .OrderBy(x=>(x.transform.position-point).sqrMagnitude).FirstOrDefault();
        void Put(Item item,Vector3 point)
        {
            if(item && !item.PickedUpBy)
            {
                if(Chapter==3)item.ApplySharedRest(point,item.transform.rotation);
                else item.ReleaseAt(point,item.transform.rotation);
            }
        }
        Movement Peer(Vector3 point)
        {
            var other=Instantiate(world.PlayerPrefab,point,Quaternion.identity).GetComponent<Movement>();
            other.GetComponent<PlayerInput>().enabled=false;other.SetControl(true);
            other.GetComponent<PlayerNeeds>().BeginRound(0);
            Physics.SyncTransforms();return other;
        }
        Mess Drop(Vector3 pos,bool dry=false,bool other=false)
        {
            var author=other?new Author(777):StoolOutput.AuthorOf(actor);
            int i=world.AddPortion(MessKind.Dropping,pos,-1,other?null:actor,new Portion(author,StoolKind.Soft,40));
            if(i<0)return null;
            if(dry)world.ChangeMess(i,world.Messes[i].Portion,Mess.Now-Portion.DrySeconds-1);
            return world.Messes[i];
        }
        double Area()
        {
            var rows=new List<Standing>{new(){Author=StoolOutput.AuthorOf(actor)}};
            return Standings.Calculate(world.Messes,rows)[0].Tiles*Footprint.TileArea;
        }
    }
}
