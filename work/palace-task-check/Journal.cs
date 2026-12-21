using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;
using NatureCalls.Tasks;
using NatureCalls.Facility;
namespace UnityEngine {
 public class MinAttribute:Attribute{public MinAttribute(float f){}}
 public class Component{public Transform transform=new(); public T GetComponent<T>() where T:class=>new MeshRenderer() as T;} public class Renderer{public bool forceRenderingOff;}public class MeshRenderer:Renderer{public Bounds bounds=new();}public class Bounds{public Vector3 min;}public class GameObject{public T GetComponent<T>() where T:class=>null;public bool activeSelf; public void SetActive(bool a)=>activeSelf=a;}
 public static class Time{public static float deltaTime=>.02f;}
 public static class Mathf{public static float Abs(float x)=>Math.Abs(x);public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);public static float Min(float a,float b)=>Math.Min(a,b);}
 public record struct Vector3(float x,float y,float z){
 public static Vector3 Scale(Vector3 a,Vector3 b)=>a;public static Vector3 up=>new(0,1,0);public static Vector3 forward=>new(0,0,1);
 public static float Distance(Vector3 a,Vector3 b)=>MathF.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z));
 public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
 public static Vector3 operator *(Vector3 a,float s)=>new(a.x*s,a.y*s,a.z*s);
 public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
 public float sqrMagnitude=>x*x+y*y+z*z; public Vector3 normalized=>this;public static Vector3 ProjectOnPlane(Vector3 a,Vector3 b)=>a;
 public static float SignedAngle(Vector3 a,Vector3 b,Vector3 up)=>MathF.Atan2(b.x,b.z)*57.29578f-MathF.Atan2(a.x,a.z)*57.29578f;
 }
 public class Transform{public Vector3 lossyScale=new(1,1,1);public bool TryGetComponent<T>(out T t){t=default;return false;}public Vector3 position,forward=Vector3.forward,right=new(1,0,0);}
 public class BoxCollider:Collider{public Vector3 size;} public class Collider{public bool enabled;public Vector3 ClosestPoint(Vector3 p)=>p;}
 public struct Quaternion{public static Vector3 operator *(Quaternion a,Vector3 v)=>v;}
}
namespace NatureCalls.Facility {
 public class Player {public T GetComponent<T>() where T:class=>null;public Transform transform=new();public int ActiveHand;public Vector3 ViewOrigin=>transform.position+new Vector3(0,1.4f,0);public Item[] slots=new Item[2];}
 public class Plunger:Item{}public class Mop:Item{}public class Wrench:Item{}public class PlaceableItem:Item{} public class Item:Component{public string name;public bool Stored;public bool IsPickedUp=>PickedUpBy!=null;public bool isActiveAndEnabled=true;public void Drop(Player p,Vector3 pos){transform.position=pos;Release();}public Player PickedUpBy;public static Item FindInSlot(Player p,int i)=>p.slots[i];public void Release(){var p=PickedUpBy;p.slots[p.ActiveHand]=null;PickedUpBy=null;}}
 public class InteractionContext{public bool Online;public Player Player=new(); public bool Busy;}
 public interface IHoldInteractable{}
 public abstract class InteractableComponent:Component{public bool TryGetComponent<T>(out T t){t=default;return false;}public T[] GetComponentsInChildren<T>(bool b)=>Array.Empty<T>();protected virtual void OnEnable(){} public abstract string Prompt(InteractionContext c);public abstract bool CanInteract(InteractionContext c);public abstract bool Perform(InteractionContext c);}
}
namespace NatureCalls.Network{public class ItemSync{public void RequestDrop(Item i,Vector3 p){}}}
namespace NatureCalls.Tasks{
 public class PalaceTaskTool:Item{public Vector3 HomePosition;public float FloorY;public float low; public new T GetComponent<T>()where T:class=>new MeshRenderer{bounds=new Bounds{min=new(0,low,0)}} as T;public string[] OwnerTaskIds;public string ToolId,DisplayName;public bool Installed;public bool insideBin;public void RevealBag(){insideBin=false;}public bool OwnedBy(string t)=>OwnerTaskIds.Contains(t); public void InstallInto(Transform t){Installed=true;Release();}public void ReleaseTo(Vector3 v){transform.position=v;Release();}}
 public class PalaceTaskMovable:Item{public string ObjectId,DisplayName;public Quaternion TargetRotation;public Vector3 TargetPosition;public float PlacementDistance,FloorY;public float RotationTolerance,PositionTolerance;
 public bool TryReadTaskField(string f,out float v){float d=Vector3.Distance(transform.position,TargetPosition);v=f=="Distance"?d:f=="InPlace"?(d<=PositionTolerance?1:0):f=="FoldLevel"&&d>PositionTolerance?60:0;return true;}}
 public class PalaceTaskManager{
 public class Rt{public bool Completed=>Current.Done();public Player Owner;} public Rt LocalAssignment=new();public Rt GetTask(string id)=>LocalAssignment; public static PalaceTaskManager Current;public TaskDefinitionData task;public Dictionary<string,object> map=new();
 public object GetObject(string k)=>map[k];public TaskDefinitionData GetDefinition(string k)=>task;
 public bool TryRead(string k,string f,out float v)=>map[k] is PalaceTaskObject o?o.TryReadTaskField(f,out v):((PalaceTaskMovable)map[k]).TryReadTaskField(f,out v);
 public bool Done()=>task.Conditions.All(c=>TryRead(c.ObjectId,c.Field,out float x)&&TaskCompareOps.Test(x,c.Compare,c.Value));
 public void OnWorldChanged(){}

        public Item[] mapItems;public PalaceTaskTool[] supplies;

        public Item Supply(string taskId, string toolId)
        {
            var source = supplies.FirstOrDefault(t => t != null && t.OwnedBy(taskId) && t.ToolId == toolId && !t.Installed);
            if (source == null) return null;
            var existing = mapItems.Where(item => item != null && !item.Stored && item.isActiveAndEnabled &&
                    PalaceTaskObject.Matches(toolId, item) && (!item.IsPickedUp || item.PickedUpBy == LocalAssignment?.Owner))
                .OrderBy(item => (item.transform.position - source.HomePosition).sqrMagnitude).FirstOrDefault();
            return existing != null ? existing : source;
        }


 }
}
class Run {
 static JsonSerializerOptions opt=new(){IncludeFields=true};
 static Vector3 V(JsonElement e,string key){var a=e.GetProperty(key).Deserialize<float[]>();return new(a[0],a[1],a[2]);}
 static void Main(){
 var data=JsonDocument.Parse(System.IO.File.ReadAllText("work/palace-task-check/scene.json")).RootElement;
 foreach(var d in data[0].Deserialize<TaskDefinitionData[]>(opt)){
 var mgr=PalaceTaskManager.Current=new(){task=d};var tools=new List<PalaceTaskTool>();var c=new InteractionContext();var p=c.Player;
 foreach(var e in data[1].EnumerateArray()){
 if(e.GetProperty("OwnerTaskIds")[0].GetString()!=d.TaskId)continue;
 var pos=V(e,"pos");
 if(e.TryGetProperty("ToolId",out _)){var t=e.Deserialize<PalaceTaskTool>(opt);t.FloorY=e.GetProperty("FloorY").GetSingle(); t.low=t.FloorY;t.transform.position=pos;tools.Add(t);}
 else if(e.TryGetProperty("dest",out _)){var m=e.Deserialize<PalaceTaskMovable>(opt);m.transform.position=pos;m.TargetPosition=V(e,"dest");mgr.map[m.ObjectId]=m;}
 else{var f=e.Deserialize<PalaceTaskObject>(opt);f.transform.position=pos;f.ResetTaskState();mgr.map[f.ObjectId]=f;}
 }

 var placement=new Placement{TaskId=d.TaskId};foreach(var t in tools)placement.Stow(t);
 void Anchor(PalaceTaskObject fixture,string name,float x,float z,float h,float w=.34f){fixture.Reuse(new Transform(),new Vector3(x,1.8f+h,z),new(w,.32f,.28f));}
foreach(var fixture in mgr.map.Values.OfType<PalaceTaskObject>()){                    switch (fixture.ObjectId)
                    {
                        case "ba01_toilet": Anchor(fixture,"Toilet",7.04f,24.94f,.64f,.26f); break;
                        case "ba02_toilet": Anchor(fixture,"Toilet",7.04f,24.54f,.64f,.26f); break;
                        case "ba04_bucket": Anchor(fixture,"Bucket",7.35f,20,.54f); break;
                        case "ba05_faucet": Anchor(fixture,"Sink",.45f,20.50f,1.08f); break;
                        case "ba07_mirror": Anchor(fixture,"Mirror",-.64f,20.50f,1.63f); break;
                        case "ba09_tub": Anchor(fixture,"Bath",.75f,25.90f,.8f); break;
                        case "ba10_tap": Anchor(fixture,"Sink",.44f,20.84f,1.02f,.24f); break;
                        case "ki01_sink": Anchor(fixture,"Sink",17.04f,26.78f,1.03f); break;
                        case "ki04_sink": Anchor(fixture,"Sink",17.04f,27.24f,.64f); break;
                        case "be01_bed": Anchor(fixture,"Bed",-13.76f,23,.96f,.5f); break;
                        case "be02_wardrobe": Anchor(fixture,"Wardrobe",-5.97f,25.85f,1.3f); break;
                        case "be03_mirror": Anchor(fixture,"Mirror",-1.4f,19.5f,1.32f); break;
                        case "ba08_disposal": fixture.transform.position = new Vector3(4.31f,2.15f,27.31f); break;
                        case "ha07_waste": fixture.transform.position = new Vector3(-5.28f,2.1f,16.50f); break;
                    }
}
 bool busy=Environment.GetEnvironmentVariable("PALACE_CHECK")=="busy";
 mgr.LocalAssignment.Owner=p;
 mgr.supplies=tools.ToArray();
 mgr.mapItems=busy?Array.Empty<Item>():new Item[]{new Mop{transform=new(){position=new(7.75f,1.8f,20)}},new Wrench{transform=new(){position=new(3.78f,2.1f,20.1f)}},new Plunger{transform=new(){position=new(-2.15f,2.1f,19.5f)}},new PlaceableItem{name="Cookware",transform=new(){position=new(12.91f,2.76f,24.27f)}},new PlaceableItem{name="Service",transform=new(){position=new(14.11f,2.69f,13.21f)}},new PlaceableItem{name="Service",transform=new(){position=new(-17.01f,2.69f,38.15f)}}};
 foreach(var t in tools)t.insideBin=t.ToolId=="bag_full"; foreach(var supply in tools)if(mgr.Supply(d.TaskId,supply.ToolId) is not PalaceTaskTool)supply.Stored=true;
 if(busy){p.slots[0]=new Item{PickedUpBy=p};p.slots[1]=new Item{PickedUpBy=p};Array.Reverse(mgr.supplies);}
 var trace=new List<string>();
 var records=new List<object>();
 foreach(var tool in tools)records.Add(new {k=tool.ToolId,p=new[]{tool.HomePosition.x,tool.HomePosition.y,tool.HomePosition.z},hidden=tool.Stored});
 foreach(var item in mgr.map.Values)records.Add(new {k=item is PalaceTaskObject a?a.ObjectId:((PalaceTaskMovable)item).ObjectId,p=new[]{((Component)item).transform.position.x,((Component)item).transform.position.y,((Component)item).transform.position.z},hidden=false});
 File.WriteAllText("work/palace-task-check/"+d.TaskId+".json",JsonSerializer.Serialize(records,opt));
 try{
 var groups=PalaceTaskHint.Goals(d.TaskId);
 if(groups.Length==0||groups[^1].End!=d.Steps.Length)throw new Exception("boundaries");
 int last=0,goals=0;
 for(int j=0;j<80&&!mgr.Done();j++){
 int i=Array.FindIndex(d.Steps,x=>!PalaceTaskHint.Done(mgr,d.Steps,Array.IndexOf(d.Steps,x)));
 if(i<last||i<0)throw new Exception("progress");
 last=i;goals=groups.Count(g=>g.End<=i);
 var step=d.Steps[i];var a=p.slots[p.ActiveHand];var b=p.slots[1-p.ActiveHand];
 var hint=PalaceTaskHint.Describe(mgr,d,i,a,b,out var pt);
 if(hint.Contains("按住")||hint.Contains("短按")||hint=="")throw new Exception("explicit hint");
 trace.Add(hint);
 if(step.Kind==TaskStepKind.Wait){foreach(var obj in mgr.map.Values.OfType<PalaceTaskObject>())obj.AdvanceAuto(busy?30:3);continue;}
 var target=mgr.map[step.ObjectId];var moving=target as PalaceTaskMovable;
 var tool=moving as Item ?? (string.IsNullOrEmpty(step.ToolId)?null:mgr.Supply(d.TaskId,step.ToolId));
 if(tool!=a){
 if(tool==b){p.ActiveHand=1-p.ActiveHand;continue;}
 if(a!=null&&b!=null||tool==null&&a!=null){a.transform.position=p.transform.position+new Vector3(.5f,.1f,0);a.Release();continue;}
 if(tool==null||tool.Stored||tool is PalaceTaskTool locked&&locked.insideBin)throw new Exception("missing tool");
 var spot=tool.transform.position;if(spot==pt&&moving==null)throw new Exception("tool at station");
 p.transform.position=new(spot.x-.55f,spot.y>=1.8f?1.8f:0,spot.z);
 if(Vector3.Distance(p.ViewOrigin,spot)>2.1f)throw new Exception("out of reach");
 if(a!=null)p.ActiveHand=1-p.ActiveHand;
 p.slots[p.ActiveHand]=tool;tool.PickedUpBy=p;continue;
 }
 if(moving!=null){
 if(hint.Contains("旧印")&&!hint.Contains("对齐")){p.transform.position=pt;p.transform.forward=new(1,0,0);continue;}
 if(hint.Contains("偏向")){p.transform.forward=Vector3.forward;continue;}
 var release=p.transform.position+p.transform.forward*moving.PlacementDistance;release.y=moving.TargetPosition.y+.006f;a.transform.position=release;a.Release();continue;}
 var f=(PalaceTaskObject)target;
 p.transform.position=new(pt.x,pt.y<1.8f?0:1.8f,pt.z-.65f);
 if(!f.Perform(c)||!PalaceTaskHint.Done(mgr,d.Steps,i))throw new Exception("interaction "+step.RuleId);
 }
 if(!mgr.Done())throw new Exception("loop");
 int n=d.Steps.Length;
 if(!Enumerable.Range(0,n).All(i=>PalaceTaskHint.Done(mgr,d.Steps,i)))throw new Exception("incomplete step");
 Console.WriteLine(d.TaskId+" OK "+trace.Count+" "+groups.Length+" "+string.Join(" → ",trace));
 }catch(Exception ex){Console.WriteLine(d.TaskId+" FAIL "+ex.Message+" "+string.Join("/",trace.TakeLast(3)));}
 }
 }
}
